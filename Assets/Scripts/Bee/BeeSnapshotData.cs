using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bee
{
    // Stato minimo necessario per ricreare un'ape (worker o regina) nel mondo
    // mergiato dell'host. Una volta che l'host riceve queste snapshot, le
    // spawna come NetworkObject "veri" e Netcode le replica a tutti i client.
    //
    // Convenzione:
    //   - Tutti i campi sono public per essere compatibili con JsonUtility.
    //   - Per le specie usiamo int (il cast da BeeSpecies enum a int e' implicito).
    //   - worldPosition e' nel mondo locale del client (pre-merge): l'host la
    //     traduce con HiveLoader.WorldDeltaForCellAxialOffset(axialOffset)
    //     prima di chiamare SpawnBeeAt.
    [Serializable]
    public class BeeSnapshotData
    {
        public Vector3 worldPosition;
        public int headSpecies;
        public int bodySpecies;
        public int stingerSpecies;
        public bool isQueen;
        public bool hasStats;
        public BeeStatsData stats;
        public int tickLife;
        public string beeName;
        public bool isFavourite;
    }

    // Wrapper necessario perche JsonUtility non sa serializzare una List<T>
    // come root: serve un oggetto con un campo lista dentro.
    [Serializable]
    public class BeeSnapshotListData
    {
        public List<BeeSnapshotData> snapshots = new();
    }
}