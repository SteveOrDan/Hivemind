using TMPro;
using UnityEngine;

// Visualizza le risorse correnti leggendo i dati dal ResourcesManager.
// Questo componente si occupa solo della UI, non della logica delle risorse.
public class DisplayedResourcesManager : MonoBehaviour
{
    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI honeyText;
    [SerializeField] private TextMeshProUGUI resinText;
    [SerializeField] private TextMeshProUGUI waterText;
    [SerializeField] private TextMeshProUGUI glueText;
    [SerializeField] private TextMeshProUGUI pollenText;
    [SerializeField] private TextMeshProUGUI nectarText;
    [SerializeField] private TextMeshProUGUI foodText;

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;

        RefreshDisplayedResources();
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;
    }

    private void Start()
    {
        RefreshDisplayedResources();
    }

    private void HandleTickPassed(int currentTick)
    {
        RefreshDisplayedResources();
    }

    private void RefreshDisplayedResources()
    {
        if (ResourcesManager.Instance == null)
            return;

        PlayerResources resources = ResourcesManager.Instance.GetTotalResources();

        UpdateResourceText(honeyText, resources.honey);
        UpdateResourceText(resinText, resources.resin);
        UpdateResourceText(waterText, resources.water);
        UpdateResourceText(glueText, resources.glue);
        UpdateResourceText(pollenText, resources.pollen);
        UpdateResourceText(nectarText, resources.nectar);
        UpdateResourceText(foodText, resources.food);
    }

    private void UpdateResourceText(TextMeshProUGUI targetText, float amount)
    {
        if (targetText != null)
            targetText.text = Mathf.FloorToInt(amount).ToString();
    }
}
