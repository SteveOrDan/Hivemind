using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SaveAndLoad
{
    public class SaveAndLoadSystem : MonoBehaviour, IHiveService
    {
        public static IHiveService Service { get; private set; }
        
        [SerializeField] private List<RoomTemplate> startingRooms;
        [SerializeField] private PlayerResources startingResources;

        [Header("Autosave")]
        [SerializeField] private bool autosaveEnabled;
        [SerializeField] private float autosaveIntervalSeconds = 120f;

        public bool continueAutosaving = true; // To change when interrupting autosave

        private string _hivesDirectory;
        private string _manifestPath;

        private GameData _activeGameData;

        private Coroutine _autosaveCoroutine;

        private void Awake()
        {
            if (Service != null)
            {
                Destroy(gameObject);
                return;
            }

            Service = this;
            DontDestroyOnLoad(gameObject);

            _hivesDirectory = Path.Combine(Application.persistentDataPath, "hives");
            _manifestPath = Path.Combine(_hivesDirectory, "manifest.json");

            EnsureDirectoryExists();
        
            Debug.Log($"[SaveAndLoadSystem] Hives directory: {_hivesDirectory}");
        }

        public List<HiveSummary> GetAllSummaries()
        {
            if (!File.Exists(_manifestPath))
                return new List<HiveSummary>();

            try
            {
                string json = File.ReadAllText(_manifestPath);
                var wrapper = JsonUtility.FromJson<ManifestWrapper>(json);
                return wrapper?.summaries ?? new List<HiveSummary>();
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to read manifest: {e.Message}");
                return new List<HiveSummary>();
            }
        }

        public HiveSummary CreateHive(string hiveName)
        {
            var summary = HiveSummary.CreateNew(hiveName);

            // Create starting rooms
            List<HiveRoomData> hiveRoomsData = new();
            foreach (var roomTemplate in startingRooms)
            {
                hiveRoomsData.Add(HiveRoomData.Create(roomTemplate));
            }
            
            // Write an empty HiveData file for this hive
            var newHiveData = new HiveData(hiveRoomsData);

            var newGameData = GameData.Create(summary.id, hiveName, newHiveData, startingResources);
            
            WriteGameDataFile(newGameData);

            // Add the summary to the manifest
            var summaries = GetAllSummaries();
            summaries.Add(summary);
            WriteManifest(summaries);

            return summary;
        }

        public void UpdateSummary(HiveSummary updated)
        {
            var summaries = GetAllSummaries();
            int index = summaries.FindIndex(s => s.id == updated.id);

            if (index < 0)
            {
                Debug.LogWarning($"[SaveAndLoadSystem] UpdateSummary: id {updated.id} not found.");
                return;
            }

            summaries[index] = updated;
            WriteManifest(summaries);
        }

        public void DeleteHive(string id)
        {
            // Remove from manifest
            var summaries = GetAllSummaries();
            summaries.RemoveAll(s => s.id == id);
            WriteManifest(summaries);

            // Delete the data file
            string filePath = GameDataFilePath(id);
            if (File.Exists(filePath))
                File.Delete(filePath);
        }

        public GameData LoadGameData(string id)
        {
            string filePath = GameDataFilePath(id);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[SaveAndLoadSystem] Hive file not found for id {id}. Returning empty data.");
                return GameData.Create();
            }

            try
            {
                string json = File.ReadAllText(filePath);
                _activeGameData = JsonUtility.FromJson<GameData>(json);
                
                if (autosaveEnabled) StartAutosave();
                
                return _activeGameData;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to load hive {id}: {e.Message}");
                return GameData.Create();
            }
        }

        public void SaveGameData(GameData data)
        {
            WriteGameDataFile(data);
        }

        private void StartAutosave()
        {
            StopAutosave();
            _autosaveCoroutine = StartCoroutine(AutosaveCoroutine());
        }

        private void StopAutosave()
        {
            if (_autosaveCoroutine != null)
            {
                StopCoroutine(_autosaveCoroutine);
                _autosaveCoroutine = null;
            }
        }

        private IEnumerator AutosaveCoroutine()
        {
            while (continueAutosaving)
            {
                if (_activeGameData == null) continue;
            
                SaveGameData(_activeGameData);
                Debug.Log($"[SaveAndLoadSystem] Autosaved hive {_activeGameData.id}");
                
                yield return new WaitForSeconds(autosaveIntervalSeconds);
            }
        }

        private void WriteManifest(List<HiveSummary> summaries)
        {
            try
            {
                var wrapper = new ManifestWrapper { summaries = summaries };
                string json = JsonUtility.ToJson(wrapper, prettyPrint: true);
                File.WriteAllText(_manifestPath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to write manifest: {e.Message}");
            }
        }

        private void WriteGameDataFile(GameData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                string filePath = GameDataFilePath(data.id);
                File.WriteAllText(filePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to write hive data {data.id}: {e.Message}");
            }
        }

        private string GameDataFilePath(string id)
        {
            return Path.Combine(_hivesDirectory, $"hive_{id}.json");
        }

        private void EnsureDirectoryExists()
        {
            if (!Directory.Exists(_hivesDirectory))
                Directory.CreateDirectory(_hivesDirectory);
        }

        [Serializable]
        private class ManifestWrapper
        {
            public List<HiveSummary> summaries;
        }
    }
}