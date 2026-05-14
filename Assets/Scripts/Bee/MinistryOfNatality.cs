using System.Collections.Generic;
using UnityEngine;

// Gestisce centralmente nursery, larve e la richiesta di nascita di nuove api.
// Il flusso corretto e: Larva -> Nurcery -> MinistryOfNatality -> BeeManager.
namespace Bee
{
    public class MinistryOfNatality : MonoBehaviour
    {
        private static readonly Vector3 FirstNurcerySpawnPosition = new(-2f, -1.7f, 0f);
        private static readonly Vector3 SecondNurcerySpawnPosition = new(0.227039993f, 0.491290003f, 0f);

        [SerializeField] private GameObject nurceryPrefab;

        private readonly List<Nurcery> _nurceries = new();
        private int _nextNurceryId = 1;

        public static MinistryOfNatality Instance { get; private set; }

        public IReadOnlyList<Nurcery> Nurceries => _nurceries;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            InitializeNurceries();
        }

        private void InitializeNurceries()
        {
            SpawnNurceryAtPosition(FirstNurcerySpawnPosition);
            SpawnNurceryAtPosition(SecondNurcerySpawnPosition);
        }

        public Nurcery SpawnNurceryAtPosition(Vector3 worldPosition)
        {
            if (nurceryPrefab == null)
            {
                Debug.LogWarning("[MinistryOfNatality] Nurcery prefab is not assigned. Cannot spawn nursery.");
                return null;
            }

            var nurceryObject = Instantiate(nurceryPrefab, worldPosition, Quaternion.identity);
            var nurcery = nurceryObject.GetComponent<Nurcery>();

            if (nurcery == null)
                nurcery = nurceryObject.AddComponent<Nurcery>();

            nurcery.SetId(_nextNurceryId++);
            _nurceries.Add(nurcery);

            Debug.Log("[Natalita] Una nursery e stata preparata.");
            return nurcery;
        }

        public Nurcery GetFirstAvailableNurcery()
        {
            for (var i = 0; i < _nurceries.Count; i++)
            {
                if (_nurceries[i] == null)
                    continue;

                if (_nurceries[i].HasFreeSlots())
                    return _nurceries[i];
            }

            return null;
        }

        public List<Larva> GetAllCurrentLarvae()
        {
            var allLarvae = new List<Larva>();

            for (var i = 0; i < _nurceries.Count; i++)
            {
                if (_nurceries[i] == null)
                    continue;

                allLarvae.AddRange(_nurceries[i].GetCurrentLarvae());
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

        public GameObject RequestBeeSpawnFromNurcery(Nurcery sourceNurcery, Vector3 worldPosition,
            BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
        {
            if (sourceNurcery == null)
            {
                Debug.LogWarning("[MinistryOfNatality] Nursery non valida. Impossibile far nascere una nuova ape.");
                return null;
            }

            if (BeeManager.Instance == null)
            {
                Debug.LogWarning("[MinistryOfNatality] BeeManager non trovato. Impossibile far nascere una nuova ape.");
                return null;
            }

            return BeeManager.Instance.SpawnBeeAt(worldPosition, headSpecies, bodySpecies, stingerSpecies);
        }
    }
}