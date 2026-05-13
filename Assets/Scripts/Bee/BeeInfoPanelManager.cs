using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gestisce il pannello UI che mostra le informazioni dell'ape attualmente selezionata.
// Il pannello resta nascosto finche non esiste una selezione attiva.
public class BeeInfoPanelManager : MonoBehaviour
{
    // Colore ocra/oro usato per il bordo di avanzamento dell'azione corrente.
    private static readonly Color DefaultCurrentActionProgressColor = new Color(0.82f, 0.65f, 0.16f, 1f);

    // Spessore di default del bordo di avanzamento.
    private const float DefaultCurrentActionProgressThickness = 12f;

    // Colori usati per l'effetto glow animato del bordo di avanzamento.
    private static readonly Color ProgressGlowLightYellow = new Color(1f, 0.95f, 0.55f, 1f);
    private static readonly Color ProgressGlowGold = new Color(0.96f, 0.74f, 0.19f, 1f);
    private static readonly Color ProgressGlowLightOrange = new Color(1f, 0.72f, 0.36f, 1f);

    // Colore della traccia base sempre visibile lungo tutto il perimetro dell'esagono.
    private static readonly Color DefaultCurrentActionTrackColor = new Color(0.32f, 0.32f, 0.32f, 0.95f);

    // Minima percentuale visiva del bordo progresso, cosi il caricamento non parte da zero assoluto.
    private const float MinimumVisibleProgress = 0.035f;

    // Singleton comodo per permettere agli altri script di mostrare/nascondere il pannello.
    public static BeeInfoPanelManager Instance { get; private set; }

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
    [SerializeField] private Color currentActionProgressColor = new Color(0.82f, 0.65f, 0.16f, 1f);
    [SerializeField] private float currentActionProgressThickness = 8f;
    [SerializeField] private Color currentActionTrackColor = new Color(0.32f, 0.32f, 0.32f, 0.95f);

    // Riferimento all'ape che il pannello sta mostrando in questo momento.
    private Bee currentBee;

    // Riferimento alla regina quando il pannello sta mostrando le info della QueenBee.
    private QueenBee currentQueenBee;

    // Riferimento alla larva quando il pannello sta mostrando le info di una Larva.
    private Larva currentLarva;

    // Istanze UI attualmente spawnate per rappresentare currentAction e coda.
    private readonly List<GameObject> spawnedActionVisuals = new List<GameObject>();

    // Segmenti UI che compongono il bordo-progress dell'azione corrente.
    private readonly List<GameObject> spawnedProgressSegments = new List<GameObject>();

    // Segmenti UI che compongono la traccia base scura del perimetro.
    private readonly List<GameObject> spawnedTrackSegments = new List<GameObject>();

    // Sprite circolare generato a runtime per creare estremi arrotondati sui segmenti.
    private static Sprite progressRoundCapSprite;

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
        if (currentBee == null)
        {
            if (currentQueenBee == null && currentLarva == null)
            {
                HideBeeInfo();
                return;
            }
        }

        if (beeInfoText == null)
            return;

        if (currentBee != null)
            beeInfoText.text = currentBee.ToString();
        else if (currentQueenBee != null)
            beeInfoText.text = currentQueenBee.ToString();
        else if (currentLarva != null)
            beeInfoText.text = currentLarva.ToString();

        UpdateCurrentActionProgressGlow();
    }

    // Mostra il pannello e lo collega all'ape selezionata.
    public void ShowBeeInfo(Bee bee)
    {
        currentBee = bee;
        currentQueenBee = null;
        currentLarva = null;
        panelRoot.SetActive(true);
        RefreshPanel();
    }

    // Mostra il pannello e lo collega alla regina selezionata.
    // Per la regina non viene mostrata la UI delle azioni a esagoni.
    public void ShowQueenBeeInfo(QueenBee queenBee)
    {
        currentQueenBee = queenBee;
        currentBee = null;
        currentLarva = null;
        ClearActionVisuals();
        ClearCurrentActionProgressVisual();
        panelRoot.SetActive(true);
        RefreshPanel();
    }

    // Mostra il pannello e lo collega alla larva selezionata.
    // Per la larva non viene mostrata la UI delle azioni a esagoni.
    public void ShowLarvaInfo(Larva larva)
    {
        currentLarva = larva;
        currentBee = null;
        currentQueenBee = null;
        ClearActionVisuals();
        ClearCurrentActionProgressVisual();
        panelRoot.SetActive(true);
        RefreshPanel();
    }

    // Nasconde il pannello e rimuove il riferimento all'ape precedente.
    public void HideBeeInfo()
    {
        currentBee = null;
        currentQueenBee = null;
        currentLarva = null;
        ClearActionVisuals();
        ClearCurrentActionProgressVisual();
        panelRoot.SetActive(false);
    }

    // Aggiorna la visualizzazione di currentAction e delle successive quattro azioni in coda.
    // La funzione fa cleanup delle icone precedenti e respawna i prefab coerenti nei rispettivi slot.
    public void UpdateActionVisuals(BeeAction currentAction, List<BeeAction> pendingActions, int currentActionDuration, int currentActionProgress)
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

        int actionsToShow = Mathf.Min(queueSlots.Length, pendingActions.Count);

        for (int i = 0; i < actionsToShow; i++)
            SpawnActionVisual(pendingActions[i], queueSlots[i]);

        UpdateCurrentActionProgressVisual(currentActionDuration, currentActionProgress);
    }

    // Aggiorna immediatamente il contenuto testuale del pannello.
    private void RefreshPanel()
    {
        if (beeInfoText == null)
            return;

        if (currentBee != null)
            beeInfoText.text = currentBee.ToString();
        else if (currentQueenBee != null)
            beeInfoText.text = currentQueenBee.ToString();
        else if (currentLarva != null)
            beeInfoText.text = currentLarva.ToString();
        else
            beeInfoText.text = string.Empty;
    }

    // Istanzia il prefab corretto per l'azione passata nello slot specificato.
    private void SpawnActionVisual(BeeAction action, GameObject slot)
    {
        if (action == null || slot == null)
            return;

        GameObject actionPrefab = GetActionPrefab(action.GetActionType());

        if (actionPrefab == null)
            return;

        Transform parentTransform = panelRoot != null ? panelRoot.transform : transform;
        GameObject actionInstance = Instantiate(actionPrefab, parentTransform);

        RectTransform slotRectTransform = slot.GetComponent<RectTransform>();
        RectTransform actionRectTransform = actionInstance.GetComponent<RectTransform>();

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

        spawnedActionVisuals.Add(actionInstance);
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
        for (int i = 0; i < spawnedActionVisuals.Count; i++)
        {
            if (spawnedActionVisuals[i] != null)
                Destroy(spawnedActionVisuals[i]);
        }

        spawnedActionVisuals.Clear();
    }

    // Disegna la progress bar dell'azione corrente come una linea che percorre
    // progressivamente i sei lati dell'esagono principale.
    private void UpdateCurrentActionProgressVisual(int currentActionDuration, int currentActionProgress)
    {
        ClearCurrentActionProgressVisual();

        if (currentActionSlot == null || currentActionDuration <= 0)
            return;

        RectTransform slotRectTransform = currentActionSlot.GetComponent<RectTransform>();
        if (slotRectTransform == null)
            return;

        Vector2[] hexPoints = GetFlatTopHexPoints(slotRectTransform);
        DrawCurrentActionTrack(slotRectTransform, hexPoints);

        float normalizedProgress = Mathf.Clamp01((float)currentActionProgress / currentActionDuration);
        if (normalizedProgress <= 0f)
            normalizedProgress = MinimumVisibleProgress;
        else
            normalizedProgress = Mathf.Max(normalizedProgress, MinimumVisibleProgress);

        float totalPerimeter = 0f;
        float[] edgeLengths = new float[hexPoints.Length];

        for (int i = 0; i < hexPoints.Length; i++)
        {
            Vector2 from = hexPoints[i];
            Vector2 to = hexPoints[(i + 1) % hexPoints.Length];
            float edgeLength = Vector2.Distance(from, to);
            edgeLengths[i] = edgeLength;
            totalPerimeter += edgeLength;
        }

        float remainingLengthToDraw = totalPerimeter * normalizedProgress;

        for (int i = 0; i < hexPoints.Length && remainingLengthToDraw > 0f; i++)
        {
            Vector2 from = hexPoints[i];
            Vector2 to = hexPoints[(i + 1) % hexPoints.Length];
            float edgeLength = edgeLengths[i];
            float lengthToDrawOnThisEdge = Mathf.Min(edgeLength, remainingLengthToDraw);
            Vector2 direction = (to - from).normalized;
            Vector2 partialEnd = from + direction * lengthToDrawOnThisEdge;

            CreateProgressSegment(slotRectTransform, from, partialEnd);
            remainingLengthToDraw -= lengthToDrawOnThisEdge;
        }
    }

    // Disegna la traccia base scura su tutto il perimetro dell'esagono, cosi il riempimento
    // giallo/oro si legge come avanzamento sopra una guida sempre visibile.
    private void DrawCurrentActionTrack(RectTransform slotRectTransform, Vector2[] hexPoints)
    {
        for (int i = 0; i < hexPoints.Length; i++)
        {
            Vector2 from = hexPoints[i];
            Vector2 to = hexPoints[(i + 1) % hexPoints.Length];
            CreateTrackSegment(slotRectTransform, from, to);
        }
    }

    // Restituisce i sei vertici di un esagono flat-top centrato nel placeholder dell'azione corrente.
    private Vector2[] GetFlatTopHexPoints(RectTransform slotRectTransform)
    {
        float halfWidth = slotRectTransform.rect.width * 0.5f;
        float halfHeight = slotRectTransform.rect.height * 0.5f;
        float innerTopX = halfWidth * 0.5f;

        return new Vector2[]
        {
            new Vector2(-innerTopX,  halfHeight),
            new Vector2( innerTopX,  halfHeight),
            new Vector2( halfWidth,  0f),
            new Vector2( innerTopX, -halfHeight),
            new Vector2(-innerTopX, -halfHeight),
            new Vector2(-halfWidth,  0f)
        };
    }

    // Crea un singolo segmento UI della progress bar tra due punti locali del placeholder.
    // Il segmento viene creato come figlio diretto dello slot dell'azione corrente,
    // cosi usa lo stesso spazio locale UI del placeholder e segue correttamente
    // tutto il perimetro dell'esagono senza dipendere da conversioni world-space.
    private void CreateProgressSegment(RectTransform slotRectTransform, Vector2 localStart, Vector2 localEnd)
    {
        GameObject segmentObject = new GameObject("CurrentActionProgressSegment", typeof(RectTransform), typeof(Image));
        segmentObject.transform.SetParent(slotRectTransform, false);

        RectTransform segmentRectTransform = segmentObject.GetComponent<RectTransform>();
        Image segmentImage = segmentObject.GetComponent<Image>();

        segmentImage.color = currentActionProgressColor;
        segmentImage.raycastTarget = false;

        Vector2 localMidPoint = (localStart + localEnd) * 0.5f;
        float segmentLength = Vector2.Distance(localStart, localEnd);
        float segmentAngle = Mathf.Atan2(localEnd.y - localStart.y, localEnd.x - localStart.x) * Mathf.Rad2Deg;

        segmentRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        segmentRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        segmentRectTransform.pivot = new Vector2(0.5f, 0.5f);
        segmentRectTransform.anchoredPosition = localMidPoint;
        segmentRectTransform.sizeDelta = new Vector2(segmentLength, currentActionProgressThickness);
        segmentRectTransform.localRotation = Quaternion.Euler(0f, 0f, segmentAngle);
        segmentRectTransform.localScale = Vector3.one;
        segmentRectTransform.SetAsLastSibling();

        spawnedProgressSegments.Add(segmentObject);

        CreateProgressCap(
            slotRectTransform,
            localStart,
            currentActionProgressColor,
            "CurrentActionProgressCap",
            spawnedProgressSegments
        );
        CreateProgressCap(
            slotRectTransform,
            localEnd,
            currentActionProgressColor,
            "CurrentActionProgressCap",
            spawnedProgressSegments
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
        GameObject capObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        capObject.transform.SetParent(slotRectTransform, false);

        RectTransform capRectTransform = capObject.GetComponent<RectTransform>();
        Image capImage = capObject.GetComponent<Image>();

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
        GameObject segmentObject = new GameObject("CurrentActionTrackSegment", typeof(RectTransform), typeof(Image));
        segmentObject.transform.SetParent(slotRectTransform, false);

        RectTransform segmentRectTransform = segmentObject.GetComponent<RectTransform>();
        Image segmentImage = segmentObject.GetComponent<Image>();

        segmentImage.color = currentActionTrackColor;
        segmentImage.raycastTarget = false;

        Vector2 localMidPoint = (localStart + localEnd) * 0.5f;
        float segmentLength = Vector2.Distance(localStart, localEnd);
        float segmentAngle = Mathf.Atan2(localEnd.y - localStart.y, localEnd.x - localStart.x) * Mathf.Rad2Deg;

        segmentRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        segmentRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        segmentRectTransform.pivot = new Vector2(0.5f, 0.5f);
        segmentRectTransform.anchoredPosition = localMidPoint;
        segmentRectTransform.sizeDelta = new Vector2(segmentLength, currentActionProgressThickness);
        segmentRectTransform.localRotation = Quaternion.Euler(0f, 0f, segmentAngle);
        segmentRectTransform.localScale = Vector3.one;
        segmentRectTransform.SetAsFirstSibling();

        spawnedTrackSegments.Add(segmentObject);

        CreateProgressCap(
            slotRectTransform,
            localStart,
            currentActionTrackColor,
            "CurrentActionTrackCap",
            spawnedTrackSegments
        );
        CreateProgressCap(
            slotRectTransform,
            localEnd,
            currentActionTrackColor,
            "CurrentActionTrackCap",
            spawnedTrackSegments
        );
    }

    // Genera una piccola sprite circolare bianca da riusare come cap dei segmenti.
    private Sprite GetOrCreateProgressRoundCapSprite()
    {
        if (progressRoundCapSprite != null)
            return progressRoundCapSprite;

        const int textureSize = 64;
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        texture.name = "CurrentActionProgressRoundCap";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
        float radius = textureSize * 0.5f - 1f;

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                float alpha = distance <= radius ? 1f : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();

        progressRoundCapSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f
        );

        return progressRoundCapSprite;
    }

    // Aggiorna il colore dei segmenti del bordo con un effetto glow ciclico:
    // giallo chiaro -> oro -> arancio chiaro -> giallo chiaro.
    private void UpdateCurrentActionProgressGlow()
    {
        if (spawnedProgressSegments.Count == 0)
            return;

        float glowCycle = Mathf.Repeat(Time.unscaledTime * 1.35f, 3f);

        Color glowColor;
        if (glowCycle < 1f)
        {
            glowColor = Color.Lerp(ProgressGlowLightYellow, ProgressGlowGold, glowCycle);
        }
        else if (glowCycle < 2f)
        {
            glowColor = Color.Lerp(ProgressGlowGold, ProgressGlowLightOrange, glowCycle - 1f);
        }
        else
        {
            glowColor = Color.Lerp(ProgressGlowLightOrange, ProgressGlowLightYellow, glowCycle - 2f);
        }

        for (int i = 0; i < spawnedProgressSegments.Count; i++)
        {
            if (spawnedProgressSegments[i] == null)
                continue;

            Image segmentImage = spawnedProgressSegments[i].GetComponent<Image>();
            if (segmentImage != null)
                segmentImage.color = glowColor;
        }
    }

    // Rimuove tutti i segmenti della progress bar dell'azione corrente.
    private void ClearCurrentActionProgressVisual()
    {
        for (int i = 0; i < spawnedProgressSegments.Count; i++)
        {
            if (spawnedProgressSegments[i] != null)
                Destroy(spawnedProgressSegments[i]);
        }

        spawnedProgressSegments.Clear();

        for (int i = 0; i < spawnedTrackSegments.Count; i++)
        {
            if (spawnedTrackSegments[i] != null)
                Destroy(spawnedTrackSegments[i]);
        }

        spawnedTrackSegments.Clear();
    }
}
