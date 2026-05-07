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
    
    public void UpdateUI(GameResource resource, int amount)
    {
        // Update text
        UpdateResourceText(resource, amount);
        
        // TODO: Update other UI?
        
    }
    
    private void UpdateResourceText(GameResource resource, int amount)
    {
        GetText(resource).text = amount.ToString();
    }
}