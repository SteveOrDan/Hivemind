using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gestisce il pannello UI che mostra le informazioni dell'ape attualmente selezionata.
// Il pannello resta nascosto finche non esiste una selezione attiva.
namespace Bee
{
    public class BeeInfoPanelManager : MonoBehaviour
    {
        // Spessore di default del bordo di avanzamento.
        private const float DefaultCurrentActionProgressThickness = 12f;

        // Minima percentuale visiva del bordo progresso, cosi il caricamento non parte da zero assoluto.
        private const float MinimumVisibleProgress = 0.035f;

        // Colore ocra/oro usato per il bordo di avanzamento dell'azione corrente.
        private static readonly Color DefaultCurrentActionProgressColor = new(0.82f, 0.65f, 0.16f, 1f);

        // Colori usati per l'effetto glow animato del bordo di avanzamento.
        private static readonly Color ProgressGlowLightYellow = new(1f, 0.95f, 0.55f, 1f);
        private static readonly Color ProgressGlowGold = new(0.96f, 0.74f, 0.19f, 1f);
        private static readonly Color ProgressGlowLightOrange = new(1f, 0.72f, 0.36f, 1f);

        // Colore della traccia base sempre visibile lungo tutto il perimetro dell'esagono.
        private static readonly Color DefaultCurrentActionTrackColor = new(0.32f, 0.32f, 0.32f, 0.95f);

        // Sprite circolare generato a runtime per creare estremi arrotondati sui segmenti.
        private static Sprite _progressRoundCapSprite;

        // GameObject radice del pannello da mostrare/nascondere.
        [SerializeField] private GameObject panelRoot;

        // Campo TextMeshPro in cui viene scritto il ToString() dell'ape selezionata.
        [SerializeField] private TextMeshProUGUI beeInfoText;

        // Placeholder invisibili che definiscono le posizioni fisse delle azioni nella UI.
        // Il primo e dedicato alla currentAction; gli altri quattro alle azioni in coda.
        [SerializeField] private GameObject currentActionSlot;
        [SerializeField] private GameObject queuedActionSlot1;
        [SerializeField] private GameObject queuedActionSlot2;
        [SerializeField] private GameObject queuedActionSlot3;
        [SerializeField] private GameObject queuedActionSlot4;

        // Prefab visivi da usare per ciascun tipo di azione.
        [SerializeField] private GameObject wanderingActionPrefab;
        [SerializeField] private GameObject sleepingActionPrefab;
        [SerializeField] private GameObject workingAtBenchActionPrefab;
        [SerializeField] private GameObject onExpeditionActionPrefab;
        [SerializeField] private GameObject fertilizingActionPrefab;

        // Colore e spessore della progress bar che percorre il bordo dell'esagono dell'azione corrente.
        [SerializeField] private Color currentActionProgressColor = new(0.82f, 0.65f, 0.16f, 1f);
        [SerializeField] private float currentActionProgressThickness = 8f;
        [SerializeField] private Color currentActionTrackColor = new(0.32f, 0.32f, 0.32f, 0.95f);

        // Istanze UI attualmente spawnate per rappresentare currentAction e coda.
        private readonly List<GameObject> _spawnedActionVisuals = new();

        // Segmenti UI che compongono il bordo-progress dell'azione corrente.
        private readonly List<GameObject> _spawnedProgressSegments = new();

        // Segmenti UI che compongono la traccia base scura del perimetro.
        private readonly List<GameObject> _spawnedTrackSegments = new();

        // Riferimento all'ape che il pannello sta mostrando in questo momento.
        private Bee _currentBee;

        // Riferimento alla larva quando il pannello sta mostrando le info di una Larva.
        private Larva _currentLarva;

        // Riferimento alla regina quando il pannello sta mostrando le info della QueenBee.
        private QueenBee _currentQueenBee;

        // Singleton comodo per permettere agli altri script di mostrare/nascondere il pannello.
        public static BeeInfoPanelManager Instance { get; private set; }

        // Registra il singleton e nasconde il pannello all'avvio.
        private void Awake()
        {
            Instance = this;

            // Forza i valori visuali del bordo anche se il componente aveva ancora
            // vecchi valori serializzati nella scena/prefab.
            currentActionProgressColor = DefaultCurrentActionProgressColor;
            currentActionTrackColor = DefaultCurrentActionTrackColor;
            currentActionProgressThickness = DefaultCurrentActionProgressThickness;

            if (panelRoot == null)
                panelRoot = gameObject;

            panelRoot.SetActive(false);
        }

        // Aggiorna continuamente il testo mentre il pannello e visibile,
        // cosi i valori dinamici dell'ape restano sincronizzati.
        private void Update()
        {
            if (_currentBee == null)
                if (_currentQueenBee == null && _currentLarva == null)
                {
                    HideBeeInfo();
                    return;
                }

            if (beeInfoText == null)
                return;

            if (_currentBee != null)
                beeInfoText.text = _currentBee.ToString();
            else if (_currentQueenBee != null)
                beeInfoText.text = _currentQueenBee.ToString();
            else if (_currentLarva != null)
                beeInfoText.text = _currentLarva.ToString();

            UpdateCurrentActionProgressGlow();
        }

        // Mostra il pannello e lo collega all'ape selezionata.
        public void ShowBeeInfo(Bee bee)
        {
            _currentBee = bee;
            _currentQueenBee = null;
            _currentLarva = null;
            panelRoot.SetActive(true);
            RefreshPanel();
        }

        // Mostra il pannello e lo collega alla regina selezionata.
        // Per la regina non viene mostrata la UI delle azioni a esagoni.
        public void ShowQueenBeeInfo(QueenBee queenBee)
        {
            _currentQueenBee = queenBee;
            _currentBee = null;
            _currentLarva = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            panelRoot.SetActive(true);
            RefreshPanel();
        }

        // Mostra il pannello e lo collega alla larva selezionata.
        // Per la larva non viene mostrata la UI delle azioni a esagoni.
        public void ShowLarvaInfo(Larva larva)
        {
            _currentLarva = larva;
            _currentBee = null;
            _currentQueenBee = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            panelRoot.SetActive(true);
            RefreshPanel();
        }

        // Nasconde il pannello e rimuove il riferimento all'ape precedente.
        public void HideBeeInfo()
        {
            _currentBee = null;
            _currentQueenBee = null;
            _currentLarva = null;
            ClearActionVisuals();
            ClearCurrentActionProgressVisual();
            panelRoot.SetActive(false);
        }

        // Aggiorna la visualizzazione di currentAction e delle successive quattro azioni in coda.
        // La funzione fa cleanup delle icone precedenti e respawna i prefab coerenti nei rispettivi slot.
        public void UpdateActionVisuals(BeeAction currentAction, List<BeeAction> pendingActions,
            int currentActionDuration, int currentActionProgress)
        {
            ClearActionVisuals();

            SpawnActionVisual(currentAction, currentActionSlot);

            if (pendingActions == null)
                return;

            GameObject[] queueSlots =
            {
                queuedActionSlot1,
                queuedActionSlot2,
                queuedActionSlot3,
                queuedActionSlot4
            };

            var actionsToShow = Mathf.Min(queueSlots.Length, pendingActions.Count);

            for (var i = 0; i < actionsToShow; i++)
                SpawnActionVisual(pendingActions[i], queueSlots[i]);

            UpdateCurrentActionProgressVisual(currentActionDuration, currentActionProgress);
        }

        // Aggiorna immediatamente il contenuto testuale del pannello.
        private void RefreshPanel()
        {
            if (beeInfoText == null)
                return;

            if (_currentBee != null)
                beeInfoText.text = _currentBee.ToString();
            else if (_currentQueenBee != null)
                beeInfoText.text = _currentQueenBee.ToString();
            else if (_currentLarva != null)
                beeInfoText.text = _currentLarva.ToString();
            else
                beeInfoText.text = string.Empty;
        }

        // Istanzia il prefab corretto per l'azione passata nello slot specificato.
        private void SpawnActionVisual(BeeAction action, GameObject slot)
        {
            if (action == null || slot == null)
                return;

            var actionPrefab = GetActionPrefab(action.GetActionType());

            if (actionPrefab == null)
                return;

            var parentTransform = panelRoot != null ? panelRoot.transform : transform;
            var actionInstance = Instantiate(actionPrefab, parentTransform);

            var slotRectTransform = slot.GetComponent<RectTransform>();
            var actionRectTransform = actionInstance.GetComponent<RectTransform>();

            // Se placeholder e prefab sono elementi UI, copia posizione, rotazione, scala e dimensione
            // del placeholder cosi il prefab finale ne eredita il layout esatto.
            if (slotRectTransform != null && actionRectTransform != null)
            {
                actionRectTransform.anchorMin = slotRectTransform.anchorMin;
                actionRectTransform.anchorMax = slotRectTransform.anchorMax;
                actionRectTransform.pivot = slotRectTransform.pivot;
                actionRectTransform.anchoredPosition = slotRectTransform.anchoredPosition;
                actionRectTransform.sizeDelta = slotRectTransform.sizeDelta;
                actionRectTransform.localRotation = slotRectTransform.localRotation;
                actionRectTransform.localScale = slotRectTransform.localScale;
            }
            else
            {
                actionInstance.transform.position = slot.transform.position;
                actionInstance.transform.rotation = slot.transform.rotation;
                actionInstance.transform.localScale = slot.transform.localScale;
            }

            _spawnedActionVisuals.Add(actionInstance);
        }

        // Restituisce il prefab UI associato al tipo di azione richiesto.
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

        // Rimuove tutte le icone azione attualmente mostrate nel pannello.
        private void ClearActionVisuals()
        {
            for (var i = 0; i < _spawnedActionVisuals.Count; i++)
                if (_spawnedActionVisuals[i] != null)
                    Destroy(_spawnedActionVisuals[i]);

            _spawnedActionVisuals.Clear();
        }

        // Disegna la progress bar dell'azione corrente come una linea che percorre
        // progressivamente i sei lati dell'esagono principale.
        private void UpdateCurrentActionProgressVisual(int currentActionDuration, int currentActionProgress)
        {
            ClearCurrentActionProgressVisual();

            if (currentActionSlot == null || currentActionDuration <= 0)
                return;

            var slotRectTransform = currentActionSlot.GetComponent<RectTransform>();
            if (slotRectTransform == null)
                return;

            var hexPoints = GetFlatTopHexPoints(slotRectTransform);
            DrawCurrentActionTrack(slotRectTransform, hexPoints);

            var normalizedProgress = Mathf.Clamp01((float)currentActionProgress / currentActionDuration);
            if (normalizedProgress <= 0f)
                normalizedProgress = MinimumVisibleProgress;
            else
                normalizedProgress = Mathf.Max(normalizedProgress, MinimumVisibleProgress);

            var totalPerimeter = 0f;
            var edgeLengths = new float[hexPoints.Length];

            for (var i = 0; i < hexPoints.Length; i++)
            {
                var from = hexPoints[i];
                var to = hexPoints[(i + 1) % hexPoints.Length];
                var edgeLength = Vector2.Distance(from, to);
                edgeLengths[i] = edgeLength;
                totalPerimeter += edgeLength;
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

        // Disegna la traccia base scura su tutto il perimetro dell'esagono, cosi il riempimento
        // giallo/oro si legge come avanzamento sopra una guida sempre visibile.
        private void DrawCurrentActionTrack(RectTransform slotRectTransform, Vector2[] hexPoints)
        {
            for (var i = 0; i < hexPoints.Length; i++)
            {
                var from = hexPoints[i];
                var to = hexPoints[(i + 1) % hexPoints.Length];
                CreateTrackSegment(slotRectTransform, from, to);
            }
        }

        // Restituisce i sei vertici di un esagono flat-top centrato nel placeholder dell'azione corrente.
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

        // Crea un singolo segmento UI della progress bar tra due punti locali del placeholder.
        // Il segmento viene creato come figlio diretto dello slot dell'azione corrente,
        // cosi usa lo stesso spazio locale UI del placeholder e segue correttamente
        // tutto il perimetro dell'esagono senza dipendere da conversioni world-space.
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

            CreateProgressCap(
                slotRectTransform,
                localStart,
                currentActionProgressColor,
                "CurrentActionProgressCap",
                _spawnedProgressSegments
            );
            CreateProgressCap(
                slotRectTransform,
                localEnd,
                currentActionProgressColor,
                "CurrentActionProgressCap",
                _spawnedProgressSegments
            );
        }

        // Crea un tappo circolare su un estremo del segmento per raccordare meglio gli angoli
        // e rendere piu pulita la fine della progress bar.
        private void CreateProgressCap(
            RectTransform slotRectTransform,
            Vector2 localPosition,
            Color capColor,
            string objectName,
            List<GameObject> targetCollection)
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

        // Crea un segmento della traccia base scura lungo il perimetro completo dell'esagono.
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

            CreateProgressCap(
                slotRectTransform,
                localStart,
                currentActionTrackColor,
                "CurrentActionTrackCap",
                _spawnedTrackSegments
            );
            CreateProgressCap(
                slotRectTransform,
                localEnd,
                currentActionTrackColor,
                "CurrentActionTrackCap",
                _spawnedTrackSegments
            );
        }

        // Genera una piccola sprite circolare bianca da riusare come cap dei segmenti.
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
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f
            );

            return _progressRoundCapSprite;
        }

        // Aggiorna il colore dei segmenti del bordo con un effetto glow ciclico:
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

        // Rimuove tutti i segmenti della progress bar dell'azione corrente.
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