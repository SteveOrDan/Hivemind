using System.Collections.Generic;
using Bee;
using UnityEngine;

namespace EditSystem.NurseryEditMode
{
    public class NurseriesRegistry : MonoBehaviour
    {
        [SerializeField] private NurseriesRegistryScrObj registry;

        public static NurseriesRegistry Instance { get; private set; }

        public List<Nursery> PlacedNurseries { get; } = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            registry.Init();
        }

        public NurseryDefinitionScrObj Get(string id)
        {
            return registry.Get(id);
        }

        public List<NurseryDefinitionScrObj> GetAll()
        {
            return registry.nurseries;
        }
    }
}