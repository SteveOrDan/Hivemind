using System.Collections;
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

        // ─── Unity lifecycle ───────────────────────────────────────────────

        private void OnEnable()  => buildingSystem.OnHiveChanged += HandleHiveChanged;
        private void OnDisable() => buildingSystem.OnHiveChanged -= HandleHiveChanged;

        // ─── Event handler ─────────────────────────────────────────────────

        private void HandleHiveChanged()
        {
            EnsureAllRoomsHaveModifier();
            StartCoroutine(RebakeAsync());
        }

        // ─── Public API ────────────────────────────────────────────────────

        /// <summary>
        /// Returns a random walkable position anywhere on the current NavMesh.
        /// BeeWander calls this to pick roam targets.
        /// Returns Vector3.zero if the NavMesh is empty or not yet baked.
        /// </summary>
        public Vector3 SampleRandomPosition()
        {
            // NavMesh.SamplePosition needs a starting point — we use a random
            // point in the hive bounds and let it snap to the nearest valid surface.
            // A large search radius ensures we reach across the whole hive.
            Vector3 randomPoint = new Vector3(
                Random.Range(-50f, 50f),
                Random.Range(-50f, 50f),
                0f
            );

            if (UnityEngine.AI.NavMesh.SamplePosition(
                    randomPoint,
                    out UnityEngine.AI.NavMeshHit hit,
                    100f,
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
                // Skip the internal utility tilemaps created by BuildingSystem
                // (_Available, _Preview, _Deletion). Room tilemaps are named Room_N.
                if (tm.gameObject.name.StartsWith("_")) continue;

                // NavMeshModifier is from Unity.AI.Navigation — the correct component
                // for marking tilemaps as walkable areas in the bake.
                if (tm.GetComponent<NavMeshModifier>() != null) continue;

                var modifier          = tm.gameObject.AddComponent<NavMeshModifier>();
                modifier.overrideArea = true;
                modifier.area         = 0; // 0 = Walkable
            }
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