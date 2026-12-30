using System.Collections.Generic;

namespace SaveAndLoad
{
    /// <summary>
    ///     Contract for hive persistence operations.
    ///     Screen controllers depend on this interface, never on SaveAndLoadSystem directly.
    ///     This makes it easy to swap implementations or use a stub during development.
    /// </summary>
    public interface IHiveService
    {
        /// <summary>Returns all hive summaries from the manifest. Cheap to call.</summary>
        List<HiveSummary> GetAllSummaries();

        /// <summary>
        ///     Creates a new hive: adds it to the manifest and writes an empty HiveData file.
        /// </summary>
        HiveSummary CreateHive(string hiveName);

        /// <summary>Updates the summary entry in the manifest (e.g. after a rename).</summary>
        void UpdateSummary(HiveSummary summary);

        /// <summary>Deletes both the manifest entry and the full hive data file.</summary>
        void DeleteHive(string id);

        /// <summary>
        ///     Loads the full HiveData for the given id.
        ///     Returns null if the file is missing or damaged.
        /// </summary>
        GameData LoadGameData(string id);

        /// <summary>Writes the full HiveData to disk. Called explicitly or by autosave.</summary>
        void SaveGameData(GameData data);
    }
}