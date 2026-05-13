using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Rappresenta una singola larva che matura e poi si trasforma in una nuova ape.
public class Larva : MonoBehaviour
{
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int DaysToMature = 3;
    private const int TicksToMature = TicksPerGameHour * HoursPerDay * DaysToMature;

    private readonly List<BeeSpecies> dna = new List<BeeSpecies>(4);
    private int ticksUntilHatch = TicksToMature;
    private bool selected;
    private Nurcery ownerNurcery;

    public IReadOnlyList<BeeSpecies> Dna => dna;
    public int TicksUntilHatch => ticksUntilHatch;

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
    }

    private void Awake()
    {
        if (dna.Count == 0)
            dna.Add(BeeSpecies.HoneyBee);
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;

        if (selected)
            LarvaClickHandler.ClearSelection();
    }

    public void SetNurceryOwner(Nurcery nurcery)
    {
        ownerNurcery = nurcery;
    }

    public void ReceiveSpeciesGenes(IEnumerable<BeeSpecies> speciesGenes)
    {
        if (speciesGenes == null)
            return;

        dna.AddRange(speciesGenes);
    }

    public void ReceiveSpeciesGenes(BeeSpecies firstSpecies, BeeSpecies secondSpecies, BeeSpecies thirdSpecies)
    {
        dna.Add(firstSpecies);
        dna.Add(secondSpecies);
        dna.Add(thirdSpecies);
    }

    public bool IsSelected()
    {
        return selected;
    }

    public void SetSelected(bool isSelected)
    {
        selected = isSelected;

        if (selected)
            RefreshSelectedLarvaInfoPanel();
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder();
        builder.AppendLine("Larva");
        builder.AppendLine("{");
        builder.AppendLine($"  Selected: {selected}");
        builder.AppendLine($"  TicksUntilHatch: {ticksUntilHatch}");
        builder.AppendLine("  DNA:");

        if (dna.Count == 0)
        {
            builder.AppendLine("    None");
        }
        else
        {
            var groupedSpecies = dna
                .GroupBy(species => species)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key.ToString());

            foreach (var speciesGroup in groupedSpecies)
            {
                float percentage = (speciesGroup.Count() / (float)dna.Count) * 100f;
                builder.AppendLine($"    {speciesGroup.Key} {percentage:0.#}%");
            }
        }

        builder.Append("}");
        return builder.ToString();
    }

    private void HandleTickPassed(int currentTick)
    {
        if (ticksUntilHatch <= 0)
            return;

        ticksUntilHatch--;

        if (ticksUntilHatch <= 0)
        {
            Hatch();
            return;
        }

        if (selected)
            RefreshSelectedLarvaInfoPanel();
    }

    private void Hatch()
    {
        BeeSpecies headSpecies = RollSpeciesFromDnaDistribution();
        BeeSpecies bodySpecies = RollSpeciesFromDnaDistribution();
        BeeSpecies stingerSpecies = RollSpeciesFromDnaDistribution();
        GameObject spawnedBee = null;

        if (ownerNurcery != null)
        {
            spawnedBee = ownerNurcery.RequestBeeSpawnFromLarva(
                transform.position,
                headSpecies,
                bodySpecies,
                stingerSpecies);
        }
        else
        {
            Debug.LogWarning("[Larva] Nursery owner mancante. La schiusa e stata annullata.");
            return;
        }

        if (spawnedBee == null)
        {
            Debug.LogWarning("[Larva] La nuova ape non e stata creata. La larva resta in attesa.");
            return;
        }

        Destroy(gameObject);
    }

    private BeeSpecies RollSpeciesFromDnaDistribution()
    {
        if (dna.Count == 0)
            return BeeSpecies.HoneyBee;

        int randomIndex = Random.Range(0, dna.Count);
        return dna[randomIndex];
    }

    private void RefreshSelectedLarvaInfoPanel()
    {
        if (!selected || BeeInfoPanelManager.Instance == null)
            return;

        BeeInfoPanelManager.Instance.ShowLarvaInfo(this);
    }
}
