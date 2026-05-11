using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Rappresenta una singola larva.
// La larva:
// - impiega 3 giorni in-game a maturare
// - conserva una lista DNA di specie ricevute dalle api
// - puo essere cliccata e mostrare nel pannello info il proprio DNA e i tick residui
public class Larva : MonoBehaviour
{
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int DaysToMature = 3;
    private const int TicksToMature = TicksPerGameHour * HoursPerDay * DaysToMature;

    private readonly List<BeeSpecies> dna = new List<BeeSpecies>(4);
    private int ticksUntilHatch = TicksToMature;
    private bool selected;

    public IReadOnlyList<BeeSpecies> Dna => dna;
    public int TicksUntilHatch => ticksUntilHatch;

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
    }

    private void Awake()
    {
        // La regina e sempre HoneyBee, quindi ogni larva nasce gia con il suo primo gene.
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

    // Riceve tutti i geni/specie di un'ape e li aggiunge al DNA della larva.
    public void ReceiveSpeciesGenes(IEnumerable<BeeSpecies> speciesGenes)
    {
        if (speciesGenes == null)
            return;

        dna.AddRange(speciesGenes);
    }

    // Overload comodo per aggiungere direttamente tre specie.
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

        if (selected)
            RefreshSelectedLarvaInfoPanel();
    }

    private void RefreshSelectedLarvaInfoPanel()
    {
        if (!selected || BeeInfoPanelManager.Instance == null)
            return;

        BeeInfoPanelManager.Instance.ShowLarvaInfo(this);
    }
}
