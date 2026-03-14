using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SaveAndLoad
{
    public class SaveAndLoadSystem : MonoBehaviour, IHiveService
    {
        public static IHiveService Service { get; private set; }
        
        [SerializeField] private List<Tilemap> startingTilemaps;

        [Header("Autosave")]
        [SerializeField] private bool autosaveEnabled;
        [SerializeField] private float autosaveIntervalSeconds = 120f;

        private string _hivesDirectory;
        private string _manifestPath;

        private HiveData _activeHiveData;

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
            List<HiveRoomData> startingRooms = new();
            foreach (var startingTilemap in startingTilemaps)
            {
                startingRooms.Add(HiveRoomData.Create(startingTilemap));
            }
            
            // Write an empty HiveData file for this hive
            var newHiveData = HiveData.Create(summary.id, summary.name, startingRooms);
            WriteHiveDataFile(newHiveData);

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
            string filePath = HiveFilePath(id);
            if (File.Exists(filePath))
                File.Delete(filePath);
        }

        public HiveData LoadHiveData(string id)
        {
            string filePath = HiveFilePath(id);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[SaveAndLoadSystem] Hive file not found for id {id}. Returning empty data.");
                return new HiveData();
            }

            try
            {
                string json = File.ReadAllText(filePath);
                _activeHiveData = JsonUtility.FromJson<HiveData>(json);
                
                if (autosaveEnabled) StartAutosave();
                
                return _activeHiveData;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to load hive {id}: {e.Message}");
                return new HiveData();
            }
        }

        public void SaveHiveData(HiveData data)
        {
            WriteHiveDataFile(data);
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
            while (true)
            {
                yield return new WaitForSeconds(autosaveIntervalSeconds);

                if (_activeHiveData == null) continue;
            
                SaveHiveData(_activeHiveData);
                Debug.Log($"[SaveAndLoadSystem] Autosaved hive {_activeHiveData.id}");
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

        private void WriteHiveDataFile(HiveData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                string filePath = HiveFilePath(data.id);
                File.WriteAllText(filePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to write hive data {data.id}: {e.Message}");
            }
        }

        private string HiveFilePath(string id)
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