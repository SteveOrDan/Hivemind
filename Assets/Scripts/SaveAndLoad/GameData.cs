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
        public List<AvailableWorkbenchData> availableWorkbenchData;
        public List<BeeData> bees;
        
        public HiveResources hiveResources;
        
        // TODO: Add any variable to be saved

        public static GameData Create(string id = "NO_ID", string name = "New Game", HiveData hiveData = null)
        {
            return new GameData
            {
                id = id,
                name = string.IsNullOrEmpty(name) ? "New Game" : name,
                hiveData = hiveData ?? new HiveData(),
                availableFurnitureData = new List<AvailableFurnitureData>(),
                availableWorkbenchData = new List<AvailableWorkbenchData>()
            };
        }
    }

    [Serializable]
    public class AvailableFurnitureData
    {
        public string id;
        public int count;
    }
    
    [Serializable]
    public class AvailableWorkbenchData
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class HiveResources
    {
        public int honey;
        public int resin;
        public int water;
        public int glue;
        public int pollen;
        public int nectar;
        public int food;
    }
}