using System.Collections.Generic;
using Bee;
using EditSystem.WorkbenchEditMode;
using UnityEngine;

namespace EditSystem.NurseryEditMode
{
    public class NurseriesManager : MonoBehaviour
    {
        public static NurseriesManager Instance { get; private set; }
        
        private readonly List<Nursery> _nurseries = new();
        public List<Nursery> Nurseries => _nurseries;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }
        
        public Nursery GetFirstAvailableNursery()
        {
            for (var i = 0; i < _nurseries.Count; i++)
            {
                if (_nurseries[i] == null)
                    continue;

                if (_nurseries[i].HasFreeSlots())
                    return _nurseries[i];
            }

            return null;
        }

        // Returns the first available nursery owned by the given player. Used by
        // queens to find one of THEIR OWN nurseries to lay eggs in. If
        // requireOwnership is false (or no nursery has the requested owner),
        // falls back to GetFirstAvailableNursery — useful as a safety net so a
        // queen never refuses to lay eggs just because of an unset owner.
        public Nursery GetFirstAvailableNurseryFor(ulong ownerPlayerId, bool fallbackToAny = true)
        {
            for (var i = 0; i < _nurseries.Count; i++)
            {
                var nursery = _nurseries[i];
                if (nursery == null) continue;
                if (nursery.OwnerPlayerId != ownerPlayerId) continue;
                if (!nursery.HasFreeSlots()) continue;
                return nursery;
            }

            return fallbackToAny ? GetFirstAvailableNursery() : null;
        }

        public List<Larva> GetAllCurrentLarvae()
        {
            var allLarvae = new List<Larva>();

            for (var i = 0; i < _nurseries.Count; i++)
            {
                if (_nurseries[i] == null)
                    continue;

                allLarvae.AddRange(_nurseries[i].GetCurrentLarvae());
            }

            return allLarvae;
        }

        public Larva GetRandomLarvaToFertilize()
        {
            var allLarvae = GetAllCurrentLarvae();
            if (allLarvae.Count == 0)
                return null;

            var randomIndex = Random.Range(0, allLarvae.Count);
            return allLarvae[randomIndex];
        }

        public GameObject RequestBeeSpawnFromNursery(Nursery sourceNursery, Vector3 worldPosition,
            BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
        {
            if (sourceNursery == null)
            {
                Debug.LogWarning("[MinistryOfNatality] Nursery non valida. Impossibile far nascere una nuova ape.");
                return null;
            }

            if (BeeManager.Instance == null)
            {
                Debug.LogWarning("[MinistryOfNatality] BeeManager non trovato. Impossibile far nascere una nuova ape.");
                return null;
            }

            var beeObject = BeeManager.Instance.SpawnBeeAt(worldPosition, headSpecies, bodySpecies, stingerSpecies);

            // Propaga l'owner della nursery all'ape appena nata: cosi solo il suo
            // proprietario potra' metterla tra i preferiti
            if (beeObject != null)
            {
                var spawnedBee = beeObject.GetComponent<Bee.Bee>();
                if (spawnedBee != null)
                    spawnedBee.SetOwnerPlayerId(sourceNursery.OwnerPlayerId);
            }

            return beeObject;
        }
        
        public List<Vector3Int> GetFootprintSubCells(string workbenchId, Vector3Int pivot)
        {
            var result = new List<Vector3Int>();
            var workbenchDef = NurseriesRegistry.Instance.Get(workbenchId);

            if (workbenchDef == null) return result;

            var axialPivot = HexGrid.OddQToAxial((Vector2Int)pivot);

            foreach (var offset in workbenchDef.footprint)
            {
                result.Add((Vector3Int)HexGrid.AxialToOddQ(new Vector2Int(axialPivot.x + offset.x, axialPivot.y + offset.y)));
            }

            return result;
        }
    }
}