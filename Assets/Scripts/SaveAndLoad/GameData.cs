using System;
using System.Collections.Generic;

namespace SaveAndLoad
{
    [Serializable]
    public class GameData
    {
        public string id;
        public string name;
        public HiveData hiveData;
        public List<AvailableFurnitureData> availableFurnitureData;
        // TODO: Add any variable to be saved

        public static GameData Create(string id = "NO_ID", string name = "New Game", HiveData hiveData = null)
        {
            return new GameData
            {
                id = id,
                name = string.IsNullOrEmpty(name) ? "New Game" : name,
                hiveData = hiveData ?? new HiveData(),
                availableFurnitureData = new List<AvailableFurnitureData>(),
            };
        }
    }

    [Serializable]
    public class AvailableFurnitureData
    {
        public string id;
        public int count;
    }
}