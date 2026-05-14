using System.Collections.Generic;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bee
{
    /// <summary>
    ///     Test spawner — press B to spawn a bee at the mouse position.
    ///     Attach this to any GameObject in the test scene.
    ///     Also handles restoring bees from save data when a hive session starts.
    /// </summary>
    public class BeeSpawner : MonoBehaviour
    {
        // Loaded from Assets/Resources/Bee.prefab
        private const string BeePrefabPath = "Bee";

        [Header("Test Settings")]
        [Tooltip("Species key used for all three parts when spawning a test bee.")]
        [SerializeField]
        private string testSpeciesKey = "honeybee";

        private readonly List<BeeController> _activeBees = new();

        private GameObject _beePrefab;
        private GameData _gameData;

        private void Awake()
        {
            _beePrefab = Resources.Load<GameObject>(BeePrefabPath);

            if (_beePrefab == null)
                Debug.LogError(
                    $"[BeeSpawner] Could not load bee prefab from Resources/{BeePrefabPath}. Make sure it exists.");
        }

        private void Update()
        {
            if (Keyboard.current.bKey.wasPressedThisFrame)
                SpawnTestBee();
        }

        /// <summary>
        ///     Call this when a hive session is loaded to restore saved bees.
        /// </summary>
        public void LoadBees(GameData gameData)
        {
            _gameData = gameData;

            foreach (var beeData in gameData.bees)
                SpawnBee(beeData);

            // Debug.Log($"[BeeSpawner] Restored {gameData.bees.Count} bees from save.");
        }

        private void SpawnTestBee()
        {
            if (_gameData == null)
            {
                // No active session — create a temporary one for isolated testing
                _gameData = GameData.Create("TEST", "Test Hive");
                Debug.LogWarning("[BeeSpawner] No active GameData found. Created a temporary one for testing.");
            }

            // Spawn at mouse world position
            var spawnPosition = Camera.main
                ? Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue())
                : Vector3.zero;
            spawnPosition.z = 0f;

            var beeData = BeeData.Generate(position: spawnPosition);
            beeData.body = BeeBodyData.FromParts(testSpeciesKey, testSpeciesKey, testSpeciesKey);

            _gameData.bees.Add(beeData);

            SpawnBee(beeData);

            // Persist immediately so the new bee survives a reload
            SaveAndLoadSystem.Service?.SaveGameData(_gameData);

            // Debug.Log($"[BeeSpawner] Spawned bee '{beeData.name}' at {(Vector2)spawnPosition}. Total bees: {_gameData.bees.Count}");
        }

        private void SpawnBee(BeeData data)
        {
            if (_beePrefab == null) return;

            var go = Instantiate(_beePrefab);
            var controller = go.GetComponent<BeeController>();

            if (controller == null)
            {
                Debug.LogError("[BeeSpawner] Bee prefab is missing a BeeController component.");
                Destroy(go);
                return;
            }

            controller.Initialize(data);
            _activeBees.Add(controller);
        }
    }
}