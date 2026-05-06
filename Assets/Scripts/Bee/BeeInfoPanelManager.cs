using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gestisce il pannello UI che mostra le informazioni dell'ape attualmente selezionata.
// Il pannello resta nascosto finche non esiste una selezione attiva.
public class BeeInfoPanelManager : MonoBehaviour
{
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
    [SerializeField] private GameObject workingAtBenchActionPrefab;
    [SerializeField] private GameObject onExpeditionActionPrefab;
    [SerializeField] private GameObject fertilizingActionPrefab;

    // Colore e spessore della progress bar che percorre il bordo dell'esagono dell'azione corrente.
    [SerializeField] private Color currentActionProgressColor = Color.green;
    [SerializeField] private float currentActionProgressThickness = 6f;

    // Riferimento all'ape che il pannello sta mostrando in questo momento.
    private Bee currentBee;

    // Riferimento alla regina quando il pannello sta mostrando le info della QueenBee.
    private QueenBee currentQueenBee;

    // Istanze UI attualmente spawnate per rappresentare currentAction e coda.
    private readonly List<GameObject> spawnedActionVisuals = new List<GameObject>();

    // Segmenti UI che compongono il bordo-progress dell'azione corrente.
    private readonly List<GameObject> spawnedProgressSegments = new List<GameObject>();

    // Registra il singleton e nasconde il pannello all'avvio.
    private void Awake()
    {
        Instance = this;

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
            if (currentQueenBee == null)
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
    }

    // Mostra il pannello e lo collega all'ape selezionata.
    public void ShowBeeInfo(Bee bee)
    {
        currentBee = bee;
        currentQueenBee = null;
        panelRoot.SetActive(true);
        RefreshPanel();
    }

    // Mostra il pannello e lo collega alla regina selezionata.
    // Per la regina non viene mostrata la UI delle azioni a esagoni.
    public void ShowQueenBeeInfo(QueenBee queenBee)
    {
        currentQueenBee = queenBee;
        currentBee = null;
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

        float normalizedProgress = Mathf.Clamp01((float)currentActionProgress / currentActionDuration);
        if (normalizedProgress <= 0f)
            return;

        Vector2[] hexPoints = GetFlatTopHexPoints(slotRectTransform);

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
    private void CreateProgressSegment(RectTransform slotRectTransform, Vector2 localStart, Vector2 localEnd)
    {
        Transform parentTransform = panelRoot != null ? panelRoot.transform : transform;
        GameObject segmentObject = new GameObject("CurrentActionProgressSegment", typeof(RectTransform), typeof(Image));
        segmentObject.transform.SetParent(parentTransform, false);

        RectTransform segmentRectTransform = segmentObject.GetComponent<RectTransform>();
        Image segmentImage = segmentObject.GetComponent<Image>();

        segmentImage.color = currentActionProgressColor;
        segmentImage.raycastTarget = false;

        Vector2 localMidPoint = (localStart + localEnd) * 0.5f;
        Vector3 worldMidPoint = slotRectTransform.TransformPoint(localMidPoint);

        segmentRectTransform.anchorMin = slotRectTransform.anchorMin;
        segmentRectTransform.anchorMax = slotRectTransform.anchorMax;
        segmentRectTransform.pivot = new Vector2(0.5f, 0.5f);
        segmentRectTransform.position = worldMidPoint;
        segmentRectTransform.sizeDelta = new Vector2(Vector2.Distance(localStart, localEnd), currentActionProgressThickness);
        segmentRectTransform.rotation = slotRectTransform.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(localEnd.y - localStart.y, localEnd.x - localStart.x) * Mathf.Rad2Deg);
        segmentRectTransform.localScale = Vector3.one;

        spawnedProgressSegments.Add(segmentObject);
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
    }
}
