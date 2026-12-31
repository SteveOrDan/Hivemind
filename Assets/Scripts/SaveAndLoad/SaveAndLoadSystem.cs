using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SaveAndLoad
{
    public class SaveAndLoadSystem : MonoBehaviour, IHiveService
    {
        [SerializeField] private List<RoomTemplate> startingRooms;
        [SerializeField] private PlayerResources startingResources;

        [Header("Autosave")] [SerializeField] private bool autosaveEnabled;

        [SerializeField] private float autosaveIntervalSeconds = 120f;

        public bool continueAutosaving = true; // To change when interrupting autosave

        private GameData _activeGameData;

        private Coroutine _autosaveCoroutine;

        private string _hivesDirectory;
        private string _manifestPath;
        public static IHiveService Service { get; private set; }

        private void Awake()
        {
            if (Service != null)
            {
                Destroy(gameObject);
                return;
            }

            Service = this;
            DontDestroyOnLoad(gameObject);

#if UNITY_WEBGL && !UNITY_EDITOR
            // persistentDataPath depends on the page address, which itch.io changes with every upload.
            // Never rename this folder: players would lose their saves.
            _hivesDirectory = "/idbfs/hivemind-3a872195/hives";
#else
            _hivesDirectory = Path.Combine(Application.persistentDataPath, "hives");
#endif
            _manifestPath = Path.Combine(_hivesDirectory, "manifest.json");

            EnsureDirectoryExists();

            Debug.Log($"[SaveAndLoadSystem] Hives directory: {_hivesDirectory}");
        }

        public List<HiveSummary> GetAllSummaries()
        {
            try
            {
                if (File.Exists(_manifestPath))
                {
                    var wrapper = JsonUtility.FromJson<ManifestWrapper>(File.ReadAllText(_manifestPath));
                    if (wrapper?.summaries != null) return wrapper.summaries;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to read manifest: {e.Message}");
            }

            return RebuildSummaries();
        }

        // The manifest is missing or unreadable. Returning an empty list would make the next
        // write drop every existing hive, so list the hive files themselves instead.
        private List<HiveSummary> RebuildSummaries()
        {
            var summaries = new List<HiveSummary>();

            foreach (var filePath in Directory.GetFiles(_hivesDirectory, "hive_*.json"))
                try
                {
                    var data = JsonUtility.FromJson<GameData>(File.ReadAllText(filePath));
                    if (data == null) continue;

                    summaries.Add(new HiveSummary
                    {
                        id = data.id,
                        name = data.name,
                        createdAt = File.GetCreationTimeUtc(filePath).ToString("o")
                    });
                }
                catch (Exception e)
                {
                    Debug.LogError($"[SaveAndLoadSystem] Skipping unreadable {filePath}: {e.Message}");
                }

            return summaries;
        }

        public HiveSummary CreateHive(string hiveName)
        {
            // Read before writing the hive file: a rebuilt list would already contain it
            var summaries = GetAllSummaries();
            var summary = HiveSummary.CreateNew(hiveName);

            // Create starting rooms
            List<HiveRoomData> hiveRoomsData = new();
            foreach (var roomTemplate in startingRooms) hiveRoomsData.Add(HiveRoomData.Create(roomTemplate));

            // Write an empty HiveData file for this hive
            var newHiveData = new HiveData(hiveRoomsData);

            var newGameData = GameData.Create(summary.id, hiveName, newHiveData, startingResources);

            WriteGameDataFile(newGameData);

            // Add the summary to the manifest
            summaries.Add(summary);
            WriteManifest(summaries);

            return summary;
        }

        public void UpdateSummary(HiveSummary updated)
        {
            var summaries = GetAllSummaries();
            var index = summaries.FindIndex(s => s.id == updated.id);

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
            var filePath = GameDataFilePath(id);
            if (File.Exists(filePath))
                File.Delete(filePath);
        }

        public GameData LoadGameData(string id)
        {
            var filePath = GameDataFilePath(id);

            if (!File.Exists(filePath))
            {
                Debug.LogError($"[SaveAndLoadSystem] Hive file not found for id {id}.");
                return null;
            }

            try
            {
                var json = File.ReadAllText(filePath);
                var data = JsonUtility.FromJson<GameData>(json);
                if (data == null) throw new InvalidDataException("the file is empty");

                _activeGameData = data;

                if (autosaveEnabled) StartAutosave();

                return _activeGameData;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to load hive {id}: {e.Message}");
                return null;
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
                var json = JsonUtility.ToJson(wrapper, true);
                WriteFileSafely(_manifestPath, json);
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
                var json = JsonUtility.ToJson(data, true);
                var filePath = GameDataFilePath(data.id);
                WriteFileSafely(filePath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveAndLoadSystem] Failed to write hive data {data.id}: {e.Message}");
            }
        }

        // A crash while writing only damages the temporary file, never the existing save.
        private static void WriteFileSafely(string path, string content)
        {
            var tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content);

            if (File.Exists(path)) File.Replace(tempPath, path, null);
            else File.Move(tempPath, path);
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