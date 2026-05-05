using System.Collections.Generic;
using TMPro;
using UnityEngine;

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

    // Riferimento all'ape che il pannello sta mostrando in questo momento.
    private Bee currentBee;

    // Istanze UI attualmente spawnate per rappresentare currentAction e coda.
    private readonly List<GameObject> spawnedActionVisuals = new List<GameObject>();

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
            HideBeeInfo();
            return;
        }

        if (beeInfoText == null)
            return;

        beeInfoText.text = currentBee.ToString();
    }

    // Mostra il pannello e lo collega all'ape selezionata.
    public void ShowBeeInfo(Bee bee)
    {
        currentBee = bee;
        panelRoot.SetActive(true);
        RefreshPanel();
    }

    // Nasconde il pannello e rimuove il riferimento all'ape precedente.
    public void HideBeeInfo()
    {
        currentBee = null;
        ClearActionVisuals();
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

        // currentActionDuration e currentActionProgress sono gia ricevuti qui per preparare
        // l'integrazione di una progress bar perimetrale dell'esagono corrente.
        // La parte grafica non e ancora disegnata, ma i dati necessari ora arrivano al pannello.
    }

    // Aggiorna immediatamente il contenuto testuale del pannello.
    private void RefreshPanel()
    {
        if (beeInfoText == null)
            return;

        beeInfoText.text = currentBee != null ? currentBee.ToString() : string.Empty;
    }

    // Istanzia il prefab corretto per l'azione passata nello slot specificato.
    private void SpawnActionVisual(BeeAction action, GameObject slot)
    {
        if (action == null || slot == null)
            return;

        GameObject actionPrefab = GetActionPrefab(action.GetActionType());

        if (actionPrefab == null)
            return;

        GameObject actionInstance = Instantiate(actionPrefab, slot.transform);
        actionInstance.transform.localPosition = Vector3.zero;
        actionInstance.transform.localRotation = Quaternion.identity;
        actionInstance.transform.localScale = Vector3.one;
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
}
