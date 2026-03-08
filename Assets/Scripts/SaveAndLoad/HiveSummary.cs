using System;

namespace SaveAndLoad
{
    [Serializable]
    public class HiveSummary
    {
        public string id;
        public string name;
        public string createdAt;

        public static HiveSummary CreateNew(string name)
        {
            return new HiveSummary
            {
                id = Guid.NewGuid().ToString(),
                name = name,
                createdAt = DateTime.UtcNow.ToString("o")
            };
        }
    }
}