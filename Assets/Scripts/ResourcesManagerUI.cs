using TMPro;
using UnityEngine;

public class ResourcesManagerUI : MonoBehaviour
{
    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI honeyText;
    [SerializeField] private TextMeshProUGUI resinText;
    [SerializeField] private TextMeshProUGUI waterText;
    [SerializeField] private TextMeshProUGUI glueText;
    [SerializeField] private TextMeshProUGUI pollenText;
    [SerializeField] private TextMeshProUGUI nectarText;
    [SerializeField] private TextMeshProUGUI foodText;
    
    private TextMeshProUGUI GetText(GameResource resource)
    {
        return resource switch
        {
            GameResource.Honey => honeyText,
            GameResource.Resin => resinText,
            GameResource.Water => waterText,
            GameResource.Glue => glueText,
            GameResource.Pollen => pollenText,
            GameResource.Nectar => nectarText,
            GameResource.Food => foodText,
            _ => null
        };
    }

    public void UpdateAllResourcesUI(PlayerResources resources)
    {
        UpdateUI(GameResource.Honey, resources.honey);
        UpdateUI(GameResource.Resin, resources.resin);
        UpdateUI(GameResource.Water, resources.water);
        UpdateUI(GameResource.Glue, resources.glue);
        UpdateUI(GameResource.Pollen, resources.pollen);
        UpdateUI(GameResource.Nectar, resources.nectar);
        UpdateUI(GameResource.Food, resources.food);
    }
    
    public void UpdateUI(GameResource resource, float amount)
    {
        // Update text
        UpdateResourceText(resource, amount);
        
        // Update other UI components?
        
    }
    
    private void UpdateResourceText(GameResource resource, float amount)
    {
        GetText(resource).text = Mathf.FloorToInt(amount).ToString();
    }
}