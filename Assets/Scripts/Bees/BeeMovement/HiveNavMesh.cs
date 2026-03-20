using System.Collections;
using System.Linq;
using Building;
using NavMeshPlus.Components;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.Tilemaps;
using NavMeshModifier = NavMeshPlus.Components.NavMeshModifier;
using NavMeshSurface = NavMeshPlus.Components.NavMeshSurface;

namespace Bees
{
    /// <summary>
    /// Manages the NavMesh for the hive.
    ///
    /// Responsibilities:
    ///   - Listens to BuildingSystem.OnHiveChanged and triggers an async NavMesh
    ///     rebake so bees always navigate the current hive layout.
    ///   - Ensures every room Tilemap has a NavigationModifier so it is included
    ///     in the bake — new rooms added at runtime are handled automatically.
    ///   - Exposes SampleRandomPosition() so BeeWander can pick random walkable
    ///     points anywhere on the NavMesh without knowing NavMesh internals.
    ///
    /// Scene setup:
    ///   - Assign the NavigationSurface component (on NavMeshSurface GameObject)
    ///     to the navMeshSurface field in the Inspector.
    ///   - Assign BuildingSystem to the buildingSystem field.
    ///   - The NavigationSurface should already be configured with
    ///     NavigationCollectSources2d (Rotate Surface to XY checked),
    ///     Default Area = Not Walkable, and Override By Grid checked.
    ///
    /// Script Execution Order: set to -25 (after BuildingSystem at -50).
    /// </summary>
    public class HiveNavMesh : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private BuildingSystem buildingSystem;
        [Tooltip("The main Grid that contains all room Tilemaps as children.")]
        [SerializeField] private Grid grid;

        // World-space bounds of the current hive, updated on every hive change.
        // Used to constrain random position sampling to the actual hive footprint.
        private Bounds _hiveBounds;

        // ─── Unity lifecycle ───────────────────────────────────────────────

        private void OnEnable()  => buildingSystem.OnHiveChanged += HandleHiveChanged;
        private void OnDisable() => buildingSystem.OnHiveChanged -= HandleHiveChanged;

        // ─── Event handler ─────────────────────────────────────────────────

        private void HandleHiveChanged()
        {
            EnsureAllRoomsHaveModifier();
            UpdateHiveBounds();
            StartCoroutine(RebakeAsync());
        }

        // ─── Bounds ────────────────────────────────────────────────────────

        private void UpdateHiveBounds()
        {
            var occupied = buildingSystem.OccupiedCells;
            if (occupied.Count == 0) { _hiveBounds = new Bounds(); return; }

            _hiveBounds = new Bounds(grid.GetCellCenterWorld(
                System.Linq.Enumerable.First(occupied)), Vector3.zero);

            foreach (Vector3Int cell in occupied)
                _hiveBounds.Encapsulate(grid.GetCellCenterWorld(cell));

            // Expand by one cell size so the bounds cover tile edges not just centres.
            _hiveBounds.Expand(grid.cellSize);
        }

        // ─── Public API ────────────────────────────────────────────────────

        /// <summary>
        /// Returns a random walkable position near the centre of a random occupied cell.
        /// Sampling from cell centres rather than arbitrary world space ensures bees
        /// target the interior of tiles rather than always snapping to hive edges.
        /// Returns Vector3.zero if the hive is empty or the NavMesh is not yet baked.
        /// </summary>
        public Vector3 SampleRandomPosition()
        {
            // Pick a random point within the hive's approximate bounds and ask
            // the NavMesh for the nearest walkable surface. Since the NavMesh now
            // correctly matches the hex tile shapes, this naturally lands anywhere
            // inside the hive — edges, centres, or anywhere in between.
            Vector3 randomPoint = new Vector3(
                Random.Range(_hiveBounds.min.x, _hiveBounds.max.x),
                Random.Range(_hiveBounds.min.y, _hiveBounds.max.y),
                0f
            );

            if (UnityEngine.AI.NavMesh.SamplePosition(
                    randomPoint,
                    out UnityEngine.AI.NavMeshHit hit,
                    _hiveBounds.size.magnitude,
                    UnityEngine.AI.NavMesh.AllAreas))
            {
                return hit.position;
            }

            return Vector3.zero;
        }

        // ─── Internals ─────────────────────────────────────────────────────

        /// <summary>
        /// Ensures every room Tilemap under the Grid has a NavigationModifier
        /// with Override Area set to Walkable. New rooms built at runtime get
        /// this added automatically so they are included in the next bake.
        /// </summary>
        private void EnsureAllRoomsHaveModifier()
        {
            foreach (Tilemap tm in grid.GetComponentsInChildren<Tilemap>())
            {
                // Skip internal utility tilemaps (_Available, _Preview, _Deletion).
                if (tm.gameObject.name.StartsWith("_")) continue;

                EnsureNavMeshModifier(tm);
                EnsurePhysicsCollider(tm);
            }
        }

        // Adds NavMeshModifier (walkable) if not already present.
        private static void EnsureNavMeshModifier(Tilemap tm)
        {
            if (tm.GetComponent<NavMeshModifier>() != null) return;

            var modifier          = tm.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area         = 0; // 0 = Walkable
        }

        // Adds TilemapCollider2D + static Rigidbody2D + CompositeCollider2D (Polygons)
        // so the NavigationSurface can bake from Physics Colliders mode.
        // CompositeCollider2D merges all tile polygons into one clean hex outline,
        // preventing the NavMesh from bleeding outside tile boundaries.
        private static void EnsurePhysicsCollider(Tilemap tm)
        {
            if (tm.GetComponent<CompositeCollider2D>() != null) return;

            // Rigidbody2D is required by CompositeCollider2D — set Static so it
            // has zero simulation cost and never moves.
            var rb      = tm.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;

            // TilemapCollider2D generates per-tile polygons.
            // Composite Operation = Merge feeds them into the CompositeCollider2D.
            var tileCol                   = tm.gameObject.AddComponent<TilemapCollider2D>();
            tileCol.compositeOperation    = Collider2D.CompositeOperation.Merge;

            // CompositeCollider2D merges all tile polygons into one clean outline.
            // Polygons mode (not Outlines) is required for NavMesh baking.
            var composite          = tm.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        }

        /// <summary>
        /// Waits one frame (so Physics2D transforms are synced) then triggers
        /// an async NavMesh bake. The async bake does not block the main thread,
        /// keeping the game fully interactive during the rebuild.
        /// </summary>
        private IEnumerator RebakeAsync()
        {
            // NavMeshPlus requires Physics2D transforms to be synced before baking.
            Physics2D.SyncTransforms();
            yield return null; // wait one frame for LateUpdate to propagate bounds

            yield return navMeshSurface.BuildNavMeshAsync();
        }
    }
}