using System.Collections.Generic;
using UnityEngine;

// Registry ScriptableObject che raccoglie tutte le definizioni specie e le rende ricercabili per enum.
[CreateAssetMenu(menuName = "Scriptable Objects/Bee Species Registry")]
public class BeeSpeciesRegistryScrObj : ScriptableObject
{
    // Elenco assegnabile da Inspector di tutte le specie disponibili nel gioco.
    public List<BeeSpeciesDefinitionScrObj> speciesDefinitions = new();

    // Lookup runtime per accesso rapido per tipo di specie.
    private Dictionary<BeeSpecies, BeeSpeciesDefinitionScrObj> lookup;

    // Costruisce o ricostruisce il dizionario di lookup partendo dalla lista serializzata.
    public void Init()
    {
        lookup = new Dictionary<BeeSpecies, BeeSpeciesDefinitionScrObj>();

        foreach (BeeSpeciesDefinitionScrObj definition in speciesDefinitions)
        {
            if (definition == null || lookup.ContainsKey(definition.species))
                continue;

            lookup.Add(definition.species, definition);
        }
    }

    // Restituisce la definizione ScriptableObject associata alla specie richiesta.
    public BeeSpeciesDefinitionScrObj Get(BeeSpecies species)
    {
        if (lookup == null || lookup.Count != speciesDefinitions.Count)
        {
            Init();
        }

        return lookup.TryGetValue(species, out BeeSpeciesDefinitionScrObj definition)
            ? definition
            : null;
    }
}
