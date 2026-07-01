using System.Collections.Generic;
using System.Linq;
using Bee.Species;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gestisce il pannello UI in stile Sims 4 (bottom-right) che mostra le informazioni
// dell'ape / regina / larva attualmente selezionata.
//
// Struttura del pannello:
//   - In cima: header con i tre tratti dell'ape (Head, Body, Stinger).
//   - Sotto: tutte le altre informazioni distribuite automaticamente fra
//     una o piu colonne configurate in editor (per default 2).
//
// Sopra il pannello, impilata verticalmente, sta la coda delle azioni:
//   - L'azione corrente sta in basso, attaccata al pannello, ed e la piu grande.
//   - Le 4 azioni in coda stanno sopra, sempre piu piccole salendo
//     (current > posizione 0 > 1 > 2 > 3).
namespace Bee
{
    public enum BeeInfoPanelType
    {
        Bee,
        QueenBee,
        Larva
    }
    
    public class BeeInfoPanelManager : MonoBehaviour
    {
        [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;
        
        // ============================================================
        //  Costanti
        // ============================================================

        // Numero massimo di azioni in coda mostrate, oltre a quella corrente.
        private const int MaxQueuedActionsShown = 4;

        // Spessore di default del bordo di avanzamento attorno all'azione corrente.
        private const float DefaultCurrentActionProgressThickness = 12f;

        // Minima frazione visibile del bordo progresso (cosi non parte da zero assoluto).
        private const float MinimumVisibleProgress = 0.035f;

        // Palette del bordo di avanzamento e della traccia base.
        private static readonly Color DefaultCurrentActionProgressColor = new(0.82f, 0.65f, 0.16f, 1f);
        private static readonly Color ProgressGlowLightYellow = new(1f, 0.95f, 0.55f, 1f);
        private static readonly Color ProgressGlowGold = new(0.96f, 0.74f, 0.19f, 1f);
        private static readonly Color ProgressGlowLightOrange = new(1f, 0.72f, 0.36f, 1f);
        private static readonly Color DefaultCurrentActionTrackColor = new(0.2352941f, 0.0627451f, 0.05882353f, 0.95f);

        // Sprite circolare condivisa, generata a runtime, per gli estremi dei segmenti.
        private static Sprite _progressRoundCapSprite;

        // ============================================================
        //  Riferimenti UI (da collegare in editor)
        // ============================================================

        [Header("Coda delle azioni (sopra il pannello)")]
        [Tooltip("Contenitore in cui spawnare verticalmente l'azione corrente e quelle in coda. " +
                 "Posizionalo in editor appena sopra il pannello, con pivot/anchor sul bottom-center: " +
                 "le icone cresceranno verso l'alto. Larghezza consigliata >= currentActionSize.")]
        [SerializeField] private RectTransform actionQueueContainer;

        [Tooltip("Dimensione in pixel dell'icona dell'azione corrente (la piu grande, attaccata al pannello).")]
        [SerializeField] private float currentActionSize = 140f;

        [Tooltip("Fattore di riduzione applicato in DUE gradini: current -> queue 0 -> queue 1, " +
                 "poi plateau (queue 1/2/3 hanno tutte la stessa dimensione). " +
                 "Es. con factor 0.7 e current 160: queue 0 = 112, queue 1/2/3 = 78.")]
        [SerializeField] private float queuedActionSizeFactor = 0.7f;

        [Tooltip("Dimensione minima delle icone in coda (clamp inferiore).")]
        [SerializeField] private float queuedActionMinSize = 45f;

        [Tooltip("Spazio verticale tra un'azione e quella successiva nella pila.")]
        [SerializeField] private float actionStackSpacing = 6f;

        [Header("Prefab visivi delle azioni")]
        [SerializeField] private GameObject wanderingActionPrefab;
        [SerializeField] private GameObject sleepingActionPrefab;
        [SerializeField] private GameObject workingAtBenchActionPrefab;
        [SerializeField] private GameObject onExpeditionActionPrefab;
        [SerializeField] private GameObject fertilizingActionPrefab;

        [Header("Bordo progressivo dell'azione corrente")]
        [SerializeField] private Color currentActionProgressColor = new(0.82f, 0.65f, 0.16f, 1f);
        [SerializeField] private float currentActionProgressThickness = 8f;
        [SerializeField] private Color currentActionTrackColor = new(0.32f, 0.32f, 0.32f, 0.95f);

        // ============================================================
        //  Stato interno
        // ============================================================

        private readonly List<GameObject> _spawnedActionVisuals = new();
        private readonly List<GameObject> _spawnedProgressSegments = new();
        private readonly List<GameObject> _spawnedTrackSegments = new();

        // Riferimento all'istanza dell'azione corrente attualmente in scena:
        // serve per disegnarci attorno il bordo esagonale di avanzamento.
        private GameObject _currentActionInstance;

        // Soggetto attualmente visualizzato (uno solo dei tre per volta).
        private Bee _currentBee;
        private Larva _currentLarva;
        private QueenBee _currentQueenBee;

        // Singleton per accesso comodo dagli altri script (Bee, QueenBee, Larva, click handlers).
        public static BeeInfoPanelManager Instance { get; private set; }
        
        // NEW VERSION ==================================================================

        #region Bee Info Panel

        [Header("Bee Info Panel")] 
        [SerializeField] private GameObject beeInfoPanelObj;
        [Space]
        [SerializeField] private TextMeshProUGUI beeNameText;
        [Space]
        [SerializeField] private TextMeshProUGUI lifespanText;
        [SerializeField] private TextMeshProUGUI hungerText;
        [SerializeField] private TextMeshProUGUI speedText;
        [SerializeField] private TextMeshProUGUI sizeText;
        [SerializeField] private TextMeshProUGUI energyText;
        [SerializeField] private TextMeshProUGUI resourceGatheringText;
        [SerializeField] private TextMeshProUGUI workSpeedText;
        [SerializeField] private TextMeshProUGUI aggressionText;
        [SerializeField] private TextMeshProUGUI sweetnessText;
        [SerializeField] private TextMeshProUGUI luckText;
        [Space] 
        [SerializeField] private Image beeHeadImage;
        [SerializeField] private Image beeBodyImage;
        [SerializeField] private Image beeStingerImage;
        [Space] 
        [SerializeField] private TextMeshProUGUI beeHeadSpecieText;
        [SerializeField] private TextMeshProUGUI beeBodySpecieText;
        [SerializeField] private TextMeshProUGUI beeStingerSpecieText;
        [Space]
        [SerializeField] private Button favouriteButton;
        [SerializeField] private Image favouriteIcon;
        [SerializeField] private Sprite favouriteOnSprite;
        [SerializeField] private Sprite favouriteOffSprite;
        
        #endregion

        #region Queen Bee Info Panel

        [Header("Queen Bee Info Panel")]
        [SerializeField] private GameObject queenBeeInfoPanelObj;

        #endregion

        #region Larva Info Panel

        [Header("Larva Info Panel")]
        [SerializeField] private GameObject larvaInfoPanelObj;
        [SerializeField] private Transform larvaGenesContent;
        [Space] 
        [SerializeField] private TextMeshProUGUI larvaTimerText;
        [Space] 
        [SerializeField] private LarvaGenesUI larvaGenesUIPrefab;

        #endregion
        

        private void Awake()
        {
            Instance = this;

            currentActionProgressColor = DefaultCurrentActionProgressColor;
            currentActionTrackColor = DefaultCurrentActionTrackColor;
            currentActionProgressThickness = DefaultCurrentActionProgressThickness;
            if (favouriteButton != null)
                favouriteButton.onClick.AddListener(OnFavouriteButtonClicked);
            DisableAllPanels();
        }
        
        private void Update()
        {
            if (_currentBee == null && _currentQueenBee == null && _currentLarva == null)
            {
                HideBeeInfo();
                return;
            }

            PopulatePanelContent();
            UpdateCurrentActionProgressGlow();
        }

        private void DisableAllPanels()
        {
            beeInfoPanelObj.SetActive(false);
            queenBeeInfoPanelObj.SetActive(false);
            larvaInfoPanelObj.SetActive(false);
        }

        private void SetInfoPanelActive(BeeInfoPanelType type)
        {
            DisableAllPanels();
            
            switch (type)
            {
                case BeeInfoPanelType.Bee:
                    beeInfoPanelObj.SetActive(true);
                    break;
                case BeeInfoPanelType.QueenBee:
                    queenBeeInfoPanelObj.SetActive(true);
                    break;
                case BeeInfoPanelType.Larva:
                    larvaInfoPanelObj.SetActive(true);
                    break;
            }
        }

        public void ShowBeeInfo(Bee bee)
        {
            _currentBee = bee;
            _currentQueenBee = null;
            _currentLarva = null;
            SetInfoPanelActive(BeeInfoPanelType.Bee);
            PopulatePanelContent();
        }

        public void ShowQueenBeeInfo(QueenBee queenBee)
        {
            _currentQueenBee = queenBee;
            _currentBee = null;
            _currentLarva = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            SetInfoPanelActive(BeeInfoPanelType.QueenBee);
            PopulatePanelContent();
        }

        public void ShowLarvaInfo(Larva larva)
        {
            _currentLarva = larva;
            _currentBee = null;
            _currentQueenBee = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            SetInfoPanelActive(BeeInfoPanelType.Larva);
            PopulatePanelContent();
        }

        public void HideBeeInfo()
        {
            _currentBee = null;
            _currentQueenBee = null;
            _currentLarva = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            DisableAllPanels();
        }

        // Ricostruisce la pila verticale delle azioni:
        //   indice 0 = azione corrente (piu grande, in basso, attaccata al pannello)
        //   indice 1..4 = azioni in coda, sempre piu piccole salendo
        public void UpdateActionVisuals(BeeAction currentAction, List<BeeAction> pendingActions,
            int currentActionDuration, int currentActionProgress)
        {
            ClearActionVisuals();

            if (actionQueueContainer == null)
                return;

            var yCenter = 0f;

            // L'azione corrente sta sempre in basso (indice 0 = la piu grande).
            _currentActionInstance = SpawnActionAtStackIndex(currentAction, 0, ref yCenter);

            // Sopra di essa, fino a 4 azioni in coda, ognuna piu piccola della precedente.
            if (pendingActions != null)
            {
                var actionsToShow = Mathf.Min(MaxQueuedActionsShown, pendingActions.Count);
                for (var i = 0; i < actionsToShow; i++)
                    SpawnActionAtStackIndex(pendingActions[i], i + 1, ref yCenter);
            }

            UpdateCurrentActionProgressVisual(currentActionDuration, currentActionProgress);
        }

        private void PopulatePanelContent()
        {
            if (_currentBee != null)
                FillPanelForBee(_currentBee);
            // else if (_currentQueenBee != null)
                // FillPanelForQueen(_currentQueenBee);
            else if (_currentLarva != null)
                FillPanelForLarva(_currentLarva);
        }

        private void FillPanelForBee(Bee bee)
        {
            // Header name
            beeNameText.text = bee.beeName;
            
            // Stats
            lifespanText.text = bee.LifeSpan.ToString("F2");
            hungerText.text = bee.Hunger.ToString("F2");
            speedText.text = bee.MovementSpeed.ToString("F2");
            sizeText.text = bee.Size.ToString("F2");
            energyText.text = bee.Energy.ToString("F2");
            resourceGatheringText.text = bee.ResourceGathering.ToString("F2");
            workSpeedText.text = bee.WorkSpeed.ToString("F2");
            aggressionText.text = bee.Aggression.ToString("F2");
            sweetnessText.text = bee.Sweetness.ToString("F2");
            luckText.text = bee.Luck.ToString("F2");
            
            // Specie info
            var species = bee.GetSpeciesGenes();
            
            var headDef = speciesRegistry.Get(species[0]);
            var bodyDef = speciesRegistry.Get(species[1]);
            var stingerDef = speciesRegistry.Get(species[2]);
            
            beeHeadImage.sprite = headDef.headSprite;
            beeBodyImage.sprite = bodyDef.bodySprite;
            beeStingerImage.sprite = stingerDef.stingerSprite;

            beeHeadSpecieText.text = StringFromBeeSpecie(species[0]);
            beeBodySpecieText.text = StringFromBeeSpecie(species[1]);
            beeStingerSpecieText.text = StringFromBeeSpecie(species[2]);
            UpdateFavouriteButtonVisual(bee);
        }

        private void OnFavouriteButtonClicked()
        {
            if (_currentBee == null) return;
            _currentBee.RequestToggleFavourite();
            // Feedback immediato sull'icona; il server confermera' via NetworkVariable.
            UpdateFavouriteButtonVisual(_currentBee);
        }

        private void UpdateFavouriteButtonVisual(Bee bee)
        {
            if (bee == null) return;

            if (favouriteIcon != null)
                favouriteIcon.sprite = bee.IsFavourite ? favouriteOnSprite : favouriteOffSprite;

            // Non puoi marcare come preferita un'ape di un altro giocatore:
            // in quel caso il bottone resta visibile ma non cliccabile.
            if (favouriteButton != null)
                favouriteButton.interactable = bee.CanLocalPlayerFavourite();
        }
        
        private string StringFromBeeSpecie(BeeSpecies specie)
        {
            string ret = specie.ToString();

            if (ret.Substring(ret.Length - 3, 3).ToLower() == "bee")
            {
                ret = ret.Substring(0, ret.Length - 3);
            }
            
            return ret;
        }

        private void FillPanelForLarva(Larva larva)
        {
            foreach (Transform child in larvaGenesContent)
            {
                Destroy(child.gameObject);
            }

            larvaTimerText.text = SecondsToTimeString(larva.TicksUntilHatch * TimeManager.Instance.BaseRealSecondsPerTick) + " min";
            
            var groupedSpecies = larva.Dna
                .GroupBy(species => species)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key.ToString());

            foreach (var speciesGroup in groupedSpecies)
            {
                var percentage = speciesGroup.Count() / (float)larva.Dna.Count * 100f;
            
                var specie = speciesRegistry.Get(speciesGroup.Key);
                
                LarvaGenesUI newGene = Instantiate(larvaGenesUIPrefab, larvaGenesContent);
                newGene.SetLarvaGene(specie.headSprite, specie.bodySprite, specie.stingerSprite, percentage);
            }
        }

        private string SecondsToTimeString(float seconds)
        {
            int minutes =  (int)(seconds / 60);
            int secondsLeft = (int)(seconds % 60);
            
            return minutes.ToString("00") + ":" + secondsLeft.ToString("00");
        }

        // ============================================================
        //  Coda delle azioni: dimensionamento e spawn
        // ============================================================

        // Restituisce la dimensione in pixel dell'azione all'indice della pila.
        // Tre fasce di dimensione:
        //   stackIndex == 0  -> azione corrente (massima, currentActionSize)
        //   stackIndex == 1  -> queue 0, intermedia (un solo gradino di riduzione)
        //   stackIndex >= 2  -> queue 1..3, plateau (due gradini di riduzione, poi stessa size)
        // In questo modo l'occhio capisce subito che current e la cosa che sta succedendo,
        // queue 0 e la prossima, e tutto il resto e "roba in coda".
        private float GetActionSizeForStackIndex(int stackIndex)
        {
            if (stackIndex <= 0)
                return currentActionSize;

            var factor = Mathf.Clamp(queuedActionSizeFactor, 0.01f, 1f);
            var clampedSteps = Mathf.Min(stackIndex, 2);
            return Mathf.Max(queuedActionMinSize, currentActionSize * Mathf.Pow(factor, clampedSteps));
        }

        // Istanzia il prefab visivo dell'azione passata e lo posiziona dentro
        // actionQueueContainer alla posizione calcolata per il suo indice nella pila.
        // yCenter viene aggiornato per il prossimo elemento (incluso spacing).
        private GameObject SpawnActionAtStackIndex(BeeAction action, int stackIndex, ref float yCenter)
        {
            if (action == null)
                return null;

            var prefab = GetActionPrefab(action.GetActionType());
            if (prefab == null)
                return null;

            var size = GetActionSizeForStackIndex(stackIndex);

            // Avanzo yCenter di meta size + (eventuale) spacing dopo l'elemento precedente,
            // cosi questo elemento finisce esattamente sopra il precedente senza sovrapposizioni.
            if (stackIndex > 0)
                yCenter += actionStackSpacing;
            yCenter += size * 0.5f;

            var instance = Instantiate(prefab, actionQueueContainer);
            var rectTransform = instance.GetComponent<RectTransform>();
            if (rectTransform == null)
                rectTransform = instance.AddComponent<RectTransform>();

            // Ancoriamo al bottom-center del container, cosi la pila cresce verso l'alto.
            // Il pivot resta (0.5, 0.5) cosi anchoredPosition rappresenta il centro dell'icona.
            rectTransform.anchorMin = new Vector2(0.5f, 0f);
            rectTransform.anchorMax = new Vector2(0.5f, 0f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(size, size);
            rectTransform.anchoredPosition = new Vector2(0f, yCenter);
            rectTransform.localRotation = Quaternion.identity;
            rectTransform.localScale = Vector3.one;

            // Dopo aver registrato il centro, sposto yCenter sul bordo superiore dello slot.
            yCenter += size * 0.5f;

            _spawnedActionVisuals.Add(instance);
            return instance;
        }

        private GameObject GetActionPrefab(ActionType actionType)
        {
            switch (actionType)
            {
                case ActionType.Wandering:
                    return wanderingActionPrefab;
                case ActionType.Sleeping:
                    return sleepingActionPrefab;
                case ActionType.WorkingAtBench:
                    return workingAtBenchActionPrefab;
                case ActionType.OnExpedition:
                    return onExpeditionActionPrefab;
                case ActionType.Fertilizing:
                    return fertilizingActionPrefab;
                default:
                    return null;
            }
        }

        private void ClearActionVisuals()
        {
            for (var i = 0; i < _spawnedActionVisuals.Count; i++)
                if (_spawnedActionVisuals[i] != null)
                    Destroy(_spawnedActionVisuals[i]);

            _spawnedActionVisuals.Clear();
            _currentActionInstance = null;
        }

        // ============================================================
        //  Bordo progressivo esagonale sull'azione corrente
        //  (Logica identica alla precedente, ma applicata all'istanza dinamica
        //  invece che a uno slot prefissato della scena.)
        // ============================================================

        private void UpdateCurrentActionProgressVisual(int currentActionDuration, int currentActionProgress)
        {
            ClearCurrentActionProgressVisual();

            if (_currentActionInstance == null || currentActionDuration <= 0)
                return;

            var slotRectTransform = _currentActionInstance.GetComponent<RectTransform>();
            if (slotRectTransform == null)
                return;

            var hexPoints = GetFlatTopHexPoints(slotRectTransform);
            DrawCurrentActionTrack(slotRectTransform, hexPoints);

            var normalizedProgress = Mathf.Clamp01((float)currentActionProgress / currentActionDuration);
            normalizedProgress = normalizedProgress <= 0f
                ? MinimumVisibleProgress
                : Mathf.Max(normalizedProgress, MinimumVisibleProgress);

            var totalPerimeter = 0f;
            var edgeLengths = new float[hexPoints.Length];
            for (var i = 0; i < hexPoints.Length; i++)
            {
                edgeLengths[i] = Vector2.Distance(hexPoints[i], hexPoints[(i + 1) % hexPoints.Length]);
                totalPerimeter += edgeLengths[i];
            }

            var remainingLengthToDraw = totalPerimeter * normalizedProgress;
            for (var i = 0; i < hexPoints.Length && remainingLengthToDraw > 0f; i++)
            {
                var from = hexPoints[i];
                var to = hexPoints[(i + 1) % hexPoints.Length];
                var edgeLength = edgeLengths[i];
                var lengthToDrawOnThisEdge = Mathf.Min(edgeLength, remainingLengthToDraw);
                var direction = (to - from).normalized;
                var partialEnd = from + direction * lengthToDrawOnThisEdge;

                CreateProgressSegment(slotRectTransform, from, partialEnd);
                remainingLengthToDraw -= lengthToDrawOnThisEdge;
            }
        }

        private void DrawCurrentActionTrack(RectTransform slotRectTransform, Vector2[] hexPoints)
        {
            for (var i = 0; i < hexPoints.Length; i++)
            {
                var from = hexPoints[i];
                var to = hexPoints[(i + 1) % hexPoints.Length];
                CreateTrackSegment(slotRectTransform, from, to);
            }
        }

        private Vector2[] GetFlatTopHexPoints(RectTransform slotRectTransform)
        {
            var halfWidth = slotRectTransform.rect.width * 0.5f;
            var halfHeight = slotRectTransform.rect.height * 0.5f;
            var innerTopX = halfWidth * 0.5f;

            return new[]
            {
                new Vector2(-innerTopX, halfHeight),
                new Vector2(innerTopX, halfHeight),
                new Vector2(halfWidth, 0f),
                new Vector2(innerTopX, -halfHeight),
                new Vector2(-innerTopX, -halfHeight),
                new Vector2(-halfWidth, 0f)
            };
        }

        private void CreateProgressSegment(RectTransform slotRectTransform, Vector2 localStart, Vector2 localEnd)
        {
            var segmentObject = new GameObject("CurrentActionProgressSegment", typeof(RectTransform), typeof(Image));
            segmentObject.transform.SetParent(slotRectTransform, false);

            var segmentRectTransform = segmentObject.GetComponent<RectTransform>();
            var segmentImage = segmentObject.GetComponent<Image>();

            segmentImage.color = currentActionProgressColor;
            segmentImage.raycastTarget = false;

            var localMidPoint = (localStart + localEnd) * 0.5f;
            var segmentLength = Vector2.Distance(localStart, localEnd);
            var segmentAngle = Mathf.Atan2(localEnd.y - localStart.y, localEnd.x - localStart.x) * Mathf.Rad2Deg;

            segmentRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            segmentRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            segmentRectTransform.pivot = new Vector2(0.5f, 0.5f);
            segmentRectTransform.anchoredPosition = localMidPoint;
            segmentRectTransform.sizeDelta = new Vector2(segmentLength, currentActionProgressThickness);
            segmentRectTransform.localRotation = Quaternion.Euler(0f, 0f, segmentAngle);
            segmentRectTransform.localScale = Vector3.one;
            segmentRectTransform.SetAsLastSibling();

            _spawnedProgressSegments.Add(segmentObject);

            CreateProgressCap(slotRectTransform, localStart, currentActionProgressColor,
                "CurrentActionProgressCap", _spawnedProgressSegments);
            CreateProgressCap(slotRectTransform, localEnd, currentActionProgressColor,
                "CurrentActionProgressCap", _spawnedProgressSegments);
        }

        private void CreateProgressCap(RectTransform slotRectTransform, Vector2 localPosition,
            Color capColor, string objectName, List<GameObject> targetCollection)
        {
            var capObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            capObject.transform.SetParent(slotRectTransform, false);

            var capRectTransform = capObject.GetComponent<RectTransform>();
            var capImage = capObject.GetComponent<Image>();

            capImage.sprite = GetOrCreateProgressRoundCapSprite();
            capImage.type = Image.Type.Simple;
            capImage.raycastTarget = false;
            capImage.color = capColor;

            capRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            capRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            capRectTransform.pivot = new Vector2(0.5f, 0.5f);
            capRectTransform.anchoredPosition = localPosition;
            capRectTransform.sizeDelta = Vector2.one * currentActionProgressThickness;
            capRectTransform.localRotation = Quaternion.identity;
            capRectTransform.localScale = Vector3.one;
            capRectTransform.SetAsLastSibling();

            targetCollection.Add(capObject);
        }

        private void CreateTrackSegment(RectTransform slotRectTransform, Vector2 localStart, Vector2 localEnd)
        {
            var segmentObject = new GameObject("CurrentActionTrackSegment", typeof(RectTransform), typeof(Image));
            segmentObject.transform.SetParent(slotRectTransform, false);

            var segmentRectTransform = segmentObject.GetComponent<RectTransform>();
            var segmentImage = segmentObject.GetComponent<Image>();

            segmentImage.color = currentActionTrackColor;
            segmentImage.raycastTarget = false;

            var localMidPoint = (localStart + localEnd) * 0.5f;
            var segmentLength = Vector2.Distance(localStart, localEnd);
            var segmentAngle = Mathf.Atan2(localEnd.y - localStart.y, localEnd.x - localStart.x) * Mathf.Rad2Deg;

            segmentRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            segmentRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            segmentRectTransform.pivot = new Vector2(0.5f, 0.5f);
            segmentRectTransform.anchoredPosition = localMidPoint;
            segmentRectTransform.sizeDelta = new Vector2(segmentLength, currentActionProgressThickness);
            segmentRectTransform.localRotation = Quaternion.Euler(0f, 0f, segmentAngle);
            segmentRectTransform.localScale = Vector3.one;
            segmentRectTransform.SetAsFirstSibling();

            _spawnedTrackSegments.Add(segmentObject);

            CreateProgressCap(slotRectTransform, localStart, currentActionTrackColor,
                "CurrentActionTrackCap", _spawnedTrackSegments);
            CreateProgressCap(slotRectTransform, localEnd, currentActionTrackColor,
                "CurrentActionTrackCap", _spawnedTrackSegments);
        }

        private Sprite GetOrCreateProgressRoundCapSprite()
        {
            if (_progressRoundCapSprite != null)
                return _progressRoundCapSprite;

            const int textureSize = 64;
            var texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
            texture.name = "CurrentActionProgressRoundCap";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            var center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
            var radius = textureSize * 0.5f - 1f;

            for (var y = 0; y < textureSize; y++)
            for (var x = 0; x < textureSize; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), center);
                var alpha = distance <= radius ? 1f : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }

            texture.Apply();

            _progressRoundCapSprite = Sprite.Create(
                texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);

            return _progressRoundCapSprite;
        }

        // Effetto glow ciclico sui segmenti del bordo della current action:
        // giallo chiaro -> oro -> arancio chiaro -> giallo chiaro.
        private void UpdateCurrentActionProgressGlow()
        {
            if (_spawnedProgressSegments.Count == 0)
                return;

            var glowCycle = Mathf.Repeat(Time.unscaledTime * 1.35f, 3f);

            Color glowColor;
            if (glowCycle < 1f)
                glowColor = Color.Lerp(ProgressGlowLightYellow, ProgressGlowGold, glowCycle);
            else if (glowCycle < 2f)
                glowColor = Color.Lerp(ProgressGlowGold, ProgressGlowLightOrange, glowCycle - 1f);
            else
                glowColor = Color.Lerp(ProgressGlowLightOrange, ProgressGlowLightYellow, glowCycle - 2f);

            for (var i = 0; i < _spawnedProgressSegments.Count; i++)
            {
                if (_spawnedProgressSegments[i] == null)
                    continue;

                var segmentImage = _spawnedProgressSegments[i].GetComponent<Image>();
                if (segmentImage != null)
                    segmentImage.color = glowColor;
            }
        }

        private void ClearCurrentActionProgressVisual()
        {
            for (var i = 0; i < _spawnedProgressSegments.Count; i++)
                if (_spawnedProgressSegments[i] != null)
                    Destroy(_spawnedProgressSegments[i]);
            _spawnedProgressSegments.Clear();

            for (var i = 0; i < _spawnedTrackSegments.Count; i++)
                if (_spawnedTrackSegments[i] != null)
                    Destroy(_spawnedTrackSegments[i]);
            _spawnedTrackSegments.Clear();
        }
    }
}