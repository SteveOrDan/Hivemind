using System.Collections;
using System.Linq;
using NavMeshPlus.Components;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;
using NavMeshModifier = NavMeshPlus.Components.NavMeshModifier;
using NavMeshSurface = NavMeshPlus.Components.NavMeshSurface;
using EditSystem.CellEditMode;

namespace Bees
{
    /// <summary>
    /// Manages the NavMesh for the hive.
    ///
    /// Responsibilities:
    ///   - Listens to CellEditModeManager.onHiveChanged and triggers an async
    ///     NavMesh rebake so bees always navigate the current hive layout.
    ///     This event fires on BOTH the initial bootstrap load AND on every
    ///     player edit (paint/delete) — see CellEditModeManager.OnHivesLoaded
    ///     and CellEditModeManager.ConfirmPlacement.
    ///   - Ensures every room Tilemap has a NavMeshModifier so it is included
    ///     in the bake — new rooms added at runtime are handled automatically.
    ///   - Exposes SampleRandomPosition() so BeeWander can pick random walkable
    ///     points anywhere on the NavMesh without knowing NavMesh internals.
    ///   - Fires onBakeComplete when the async rebake finishes, so spawners
    ///     can wait for the NavMesh to be ready before placing bees on it.
    ///
    /// Scene setup:
    ///   - Assign the NavMeshSurface component (on its own GameObject)
    ///     to the navMeshSurface field in the Inspector.
    ///   - Assign CellEditModeManager to the cellEditModeManager field.
    ///   - Assign the main Grid (the parent of all room Tilemaps) to the grid field.
    ///   - The NavMeshSurface should already be configured with
    ///     NavMeshCollectSources2d (Rotate Surface to XY checked),
    ///     Default Area = Not Walkable, and Override By Grid checked.
    ///
    /// Script Execution Order: set to -25 (after CellEditModeManager).
    /// </summary>
    public class HiveNavMesh : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private CellEditModeManager cellEditModeManager;
        [Tooltip("The main Grid that contains all room Tilemaps as children.")]
        [SerializeField] private Grid grid;

        [Header("Debug")]
        [Tooltip("Logs every step of the bake pipeline. Turn on while wiring up " +
                 "the scene so you can confirm bakes fire on initial load and on edits.")]
        [SerializeField] private bool verbose;

        /// <summary>
        /// Fired after BuildNavMeshAsync finishes. Subscribe to know when the
        /// NavMesh is safe to query (e.g. spawning bees on it).
        /// Fires on every rebake, so listeners that only want the *first* bake
        /// should remove themselves after handling the first invocation.
        /// </summary>
        [HideInInspector] public UnityEvent onBakeComplete = new();

        /// <summary>True once the first bake has completed at least once.</summary>
        public bool HasBakedAtLeastOnce { get; private set; }

        // World-space bounds of the current hive, updated on every hive change.
        // Used to constrain random position sampling to the actual hive footprint.
        private Bounds _hiveBounds;

        // ─── Unity lifecycle ───────────────────────────────────────────────

        private void OnEnable()
        {
            if (cellEditModeManager == null)
            {
                Debug.LogError("[HiveNavMesh] cellEditModeManager reference is not assigned. " +
                               "Drag your scene's CellEditModeManager into the field on this component.");
                return;
            }
            cellEditModeManager.onHiveChanged.AddListener(HandleHiveChanged);
        }

        private void OnDisable()
        {
            if (cellEditModeManager != null)
                cellEditModeManager.onHiveChanged.RemoveListener(HandleHiveChanged);
        }

        // ─── Event handler ─────────────────────────────────────────────────

        private void HandleHiveChanged()
        {
            Log("onHiveChanged received → preparing rebake.");
            EnsureAllRoomsHaveModifier();
            UpdateHiveBounds();
            StartCoroutine(RebakeAsync());
        }

        // ─── Bounds ────────────────────────────────────────────────────────

        private void UpdateHiveBounds()
        {
            var occupied = cellEditModeManager.OccupiedCells;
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
        /// Returns a random walkable position somewhere inside the hive footprint.
        /// Picks a random point in the hive's world-space bounds and asks the
        /// NavMesh for the nearest walkable surface — since the NavMesh matches
        /// the hex tile shapes, this lands anywhere inside the hive.
        /// Returns Vector3.zero if the hive is empty or the NavMesh is not yet baked.
        /// </summary>
        public Vector3 SampleRandomPosition()
        {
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

        /// <summary>
        /// Snaps <paramref name="worldPosition"/> to the nearest walkable point
        /// within <paramref name="maxDistance"/>. Returns true and writes the
        /// snapped position to <paramref name="result"/> on success.
        /// Useful for spawners that want to drop a bee at the mouse cursor.
        /// </summary>
        public bool TrySnapToNavMesh(Vector3 worldPosition, float maxDistance, out Vector3 result)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(
                    worldPosition,
                    out UnityEngine.AI.NavMeshHit hit,
                    maxDistance,
                    UnityEngine.AI.NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }
            result = Vector3.zero;
            return false;
        }

        // ─── Internals ─────────────────────────────────────────────────────

        /// <summary>
        /// Ensures every room Tilemap under the Grid has a NavMeshModifier
        /// with Override Area set to Walkable. New rooms built at runtime get
        /// this added automatically so they are included in the next bake.
        /// </summary>
        private void EnsureAllRoomsHaveModifier()
        {
            int newModifiers = 0;
            int newColliders = 0;

            foreach (Tilemap tm in grid.GetComponentsInChildren<Tilemap>())
            {
                // Skip internal utility tilemaps (_Available, _Preview, _Deletion).
                if (tm.gameObject.name.StartsWith("_")) continue;

                if (EnsureNavMeshModifier(tm)) newModifiers++;
                if (EnsurePhysicsCollider(tm)) newColliders++;
            }

            if (verbose && (newModifiers > 0 || newColliders > 0))
            {
                // Debug.Log($"[HiveNavMesh] Tilemap setup: +{newModifiers} NavMeshModifier(s), +{newColliders} CompositeCollider2D(s).");
            }
        }

        // Adds NavMeshModifier (walkable) if not already present. Returns true if added.
        private static bool EnsureNavMeshModifier(Tilemap tm)
        {
            if (tm.GetComponent<NavMeshModifier>() != null) return false;

            var modifier          = tm.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area         = 0; // 0 = Walkable
            return true;
        }

        // Adds TilemapCollider2D + static Rigidbody2D + CompositeCollider2D (Polygons)
        // so the NavMeshSurface can bake from Physics Colliders mode.
        // CompositeCollider2D merges all tile polygons into one clean hex outline,
        // preventing the NavMesh from bleeding outside tile boundaries.
        // Returns true if any of the three components were added.
        private static bool EnsurePhysicsCollider(Tilemap tm)
        {
            if (tm.GetComponent<CompositeCollider2D>() != null) return false;

            // Rigidbody2D is required by CompositeCollider2D — set Static so it
            // has zero simulation cost and never moves.
            var rb      = tm.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;

            // TilemapCollider2D generates per-tile polygons.
            // Composite Operation = Merge feeds them into the CompositeCollider2D.
            var tileCol                = tm.gameObject.AddComponent<TilemapCollider2D>();
            tileCol.compositeOperation = Collider2D.CompositeOperation.Merge;

            // CompositeCollider2D merges all tile polygons into one clean outline.
            // Polygons mode (not Outlines) is required for NavMesh baking.
            var composite          = tm.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

            return true;
        }

        /// <summary>
        /// Waits one frame (so Physics2D transforms are synced) then triggers
        /// an async NavMesh bake. The async bake does not block the main thread,
        /// keeping the game fully interactive during the rebuild.
        /// Fires onBakeComplete when finished.
        /// </summary>
        private IEnumerator RebakeAsync()
        {
            // NavMeshPlus requires Physics2D transforms to be synced before baking.
            Physics2D.SyncTransforms();
            yield return null; // wait one frame for LateUpdate to propagate bounds

            Log("Starting async NavMesh bake.");
            yield return navMeshSurface.BuildNavMeshAsync();

            HasBakedAtLeastOnce = true;
            Log("Async NavMesh bake complete.");
            onBakeComplete?.Invoke();
        }

        private void Log(string msg)
        {
            // if (verbose) Debug.Log($"[HiveNavMesh] {msg}");
        }
    }
}
