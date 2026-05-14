using System.Collections.Generic;
using UnityEngine;

// Registry ScriptableObject che raccoglie tutte le definizioni specie e le rende ricercabili per enum.
namespace Bee.Species
{
    [CreateAssetMenu(menuName = "Scriptable Objects/Bee Species Registry")]
    public class BeeSpeciesRegistryScrObj : ScriptableObject
    {
        // Elenco assegnabile da Inspector di tutte le specie disponibili nel gioco.
        public List<BeeSpeciesDefinitionScrObj> speciesDefinitions = new();

        // Lookup runtime per accesso rapido per tipo di specie.
        private Dictionary<BeeSpecies, BeeSpeciesDefinitionScrObj> _lookup;

        // Costruisce o ricostruisce il dizionario di lookup partendo dalla lista serializzata.
        public void Init()
        {
            _lookup = new Dictionary<BeeSpecies, BeeSpeciesDefinitionScrObj>();

            foreach (var definition in speciesDefinitions)
            {
                if (definition == null || _lookup.ContainsKey(definition.species))
                    continue;

                _lookup.Add(definition.species, definition);
            }
        }

        // Restituisce la definizione ScriptableObject associata alla specie richiesta.
        public BeeSpeciesDefinitionScrObj Get(BeeSpecies species)
        {
            if (_lookup == null || _lookup.Count != speciesDefinitions.Count) Init();

            return _lookup.TryGetValue(species, out var definition)
                ? definition
                : null;
        }
    }
}