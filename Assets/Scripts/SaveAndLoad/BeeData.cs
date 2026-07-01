using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SaveAndLoad
{
    [Serializable]
    public class BeeData
    {
        public string id;
        public string name;
        public Vector2 position;

        public BeeBodyData body;

        // --- Stat modifiers ---
        // Applied on top of the base stats defined in the future BeeScrObj.
        // A multiplier of 1.0 means no change from base.
        public float speedMultiplier; // Range: 0.85 – 1.15
        public float hungerRate; // Range: 0.35 – 0.70  (normalized; 1.0 = hungers instantly)
        public float sleepiness; // Range: 0.35 – 0.70  (normalized; 1.0 = sleepiest)
        public float gatheringEfficiency; // Range: 4 – 8        (resource units gathered per trip)
        public bool isFavourite;  //Boolean to remember if bee was tagged as favourite

        // TODO: Add ownerPlayerId (string) once multiplayer ownership is implemented

        /// <summary>
        ///     Generates a new BeeData with randomized stats within designed ranges.
        ///     Body part keys default to empty — assign them after generation based on
        ///     your species selection logic.
        /// </summary>
        public static BeeData Generate(string name = "", Vector2 position = default)
        {
            return new BeeData
            {
                id = Guid.NewGuid().ToString(),
                name = string.IsNullOrEmpty(name) ? GenerateRandomName() : name,
                position = position,
                body = new BeeBodyData(),

                // TODO: Expose these ranges on BeeScrObj so designers can tweak without code changes
                speedMultiplier = Random.Range(0.85f, 1.15f),
                hungerRate = Random.Range(0.35f, 0.70f),
                sleepiness = Random.Range(0.35f, 0.70f),
                gatheringEfficiency = Random.Range(4f, 8f)
            };
        }

        // TODO: Replace with a name pool pulled from a data asset once that system exists
        private static string GenerateRandomName()
        {
            string[] pool = { "Buzz", "Sting", "Honey", "Pollen", "Clover", "Daisy", "Amber", "Flora" };
            return pool[Random.Range(0, pool.Length)];
        }
    }

    /// <summary>
    ///     Stores which species label each body section uses.
    ///     Category is determined by the part (Head / Mid / Rear).
    ///     Label is the species variant (e.g. "honeybee", "alt_honeybee").
    ///     Both map directly to entries in BeeLibrary (Sprite Library Asset).
    /// </summary>
    [Serializable]
    public class BeeBodyData
    {
        public string headSpeciesKey; // Sprite Library: category "Head",  label = this value
        public string midSpeciesKey; // Sprite Library: category "Mid",   label = this value
        public string rearSpeciesKey; // Sprite Library: category "Rear",  label = this value

        /// <summary>
        ///     True if all three parts belong to the same species (a "pure" bee).
        /// </summary>
        public bool IsPure => headSpeciesKey == midSpeciesKey && midSpeciesKey == rearSpeciesKey;

        public static BeeBodyData FromParts(string head, string mid, string rear)
        {
            return new BeeBodyData
            {
                headSpeciesKey = head,
                midSpeciesKey = mid,
                rearSpeciesKey = rear
            };
        }
    }
}