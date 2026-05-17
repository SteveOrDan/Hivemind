using System.Collections.Generic;
using System.Linq;
using System.Text;
using EditSystem.NurseryEditMode;
using UnityEngine;

// Rappresenta una singola larva che matura e poi si trasforma in una nuova ape.
namespace Bee
{
    public class Larva : MonoBehaviour
    {
        private const int TicksPerGameHour = 6;
        private const int HoursPerDay = 24;
        private const int DaysToMature = 3;
        private const int TicksToMature = TicksPerGameHour * HoursPerDay * DaysToMature;

        private readonly List<BeeSpecies> _dna = new(4);
        private Nursery _ownerNursery;
        private bool _selected;

        public IReadOnlyList<BeeSpecies> Dna => _dna;
        public int TicksUntilHatch { get; private set; } = TicksToMature;

        private void Awake()
        {
            if (_dna.Count == 0)
                _dna.Add(BeeSpecies.HoneyBee);
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed += HandleTickPassed;
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed -= HandleTickPassed;

            if (_selected)
                LarvaClickHandler.ClearSelection();
        }

        public void SetNurceryOwner(Nursery nursery)
        {
            _ownerNursery = nursery;
        }

        public void ReceiveSpeciesGenes(IEnumerable<BeeSpecies> speciesGenes)
        {
            if (speciesGenes == null)
                return;

            _dna.AddRange(speciesGenes);
        }

        public void ReceiveSpeciesGenes(BeeSpecies firstSpecies, BeeSpecies secondSpecies, BeeSpecies thirdSpecies)
        {
            _dna.Add(firstSpecies);
            _dna.Add(secondSpecies);
            _dna.Add(thirdSpecies);
        }

        public bool IsSelected()
        {
            return _selected;
        }

        public void SetSelected(bool isSelected)
        {
            _selected = isSelected;

            if (_selected)
                RefreshSelectedLarvaInfoPanel();
        }

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Larva");
            builder.AppendLine("{");
            builder.AppendLine($"  Selected: {_selected}");
            builder.AppendLine($"  TicksUntilHatch: {TicksUntilHatch}");
            builder.AppendLine("  DNA:");

            if (_dna.Count == 0)
            {
                builder.AppendLine("    None");
            }
            else
            {
                var groupedSpecies = _dna
                    .GroupBy(species => species)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key.ToString());

                foreach (var speciesGroup in groupedSpecies)
                {
                    var percentage = speciesGroup.Count() / (float)_dna.Count * 100f;
                    builder.AppendLine($"    {speciesGroup.Key} {percentage:0.#}%");
                }
            }

            builder.Append("}");
            return builder.ToString();
        }

        // Restituisce le voci info della larva come coppie (etichetta, valore),
        // pronte per essere ripartite tra le colonne del BeeInfoPanelManager.
        public List<(string Label, string Value)> GetInfoEntries()
        {
            var entries = new List<(string Label, string Value)>
            {
                ("Selected", _selected.ToString()),
                ("TicksUntilHatch", TicksUntilHatch.ToString()),
                ("OwnerNursery", _ownerNursery != null ? _ownerNursery.Id.ToString() : "None"),
                ("DnaSize", _dna.Count.ToString())
            };

            if (_dna.Count > 0)
            {
                var grouped = _dna
                    .GroupBy(species => species)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key.ToString());

                foreach (var group in grouped)
                {
                    var percentage = group.Count() / (float)_dna.Count * 100f;
                    entries.Add(($"DNA {group.Key}", $"{percentage:0.#}%"));
                }
            }

            return entries;
        }

        private void HandleTickPassed(int currentTick)
        {
            if (TicksUntilHatch <= 0)
                return;

            TicksUntilHatch--;

            if (TicksUntilHatch <= 0)
            {
                Hatch();
                return;
            }

            if (_selected)
                RefreshSelectedLarvaInfoPanel();
        }

        private void Hatch()
        {
            var headSpecies = RollSpeciesFromDnaDistribution();
            var bodySpecies = RollSpeciesFromDnaDistribution();
            var stingerSpecies = RollSpeciesFromDnaDistribution();
            GameObject spawnedBee = null;

            if (_ownerNursery != null)
            {
                spawnedBee = _ownerNursery.RequestBeeSpawnFromLarva(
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
            if (_dna.Count == 0)
                return BeeSpecies.HoneyBee;

            var randomIndex = Random.Range(0, _dna.Count);
            return _dna[randomIndex];
        }

        private void RefreshSelectedLarvaInfoPanel()
        {
            if (!_selected || BeeInfoPanelManager.Instance == null)
                return;

            BeeInfoPanelManager.Instance.ShowLarvaInfo(this);
        }
    }
}