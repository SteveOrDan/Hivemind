using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureRegistry : MonoBehaviour
    {
        public static FurnitureRegistry Instance { get; private set; }

        [SerializeField] private FurnitureRegistryScrObj registry;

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

        public FurnitureDefinitionScrObj Get(string id)
        {
            return registry.Get(id);
        }

        public List<FurnitureDefinitionScrObj> GetAll()
        {
            return registry.furnitures;
        }
    }
}