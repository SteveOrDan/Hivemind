using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bee
{
    public class LarvaGenesUI : MonoBehaviour
    {
        [SerializeField] private Image beeHeadImage;
        [SerializeField] private Image beeBodyImage;
        [SerializeField] private Image beeStingerImage;
        [Space] 
        [SerializeField] private TextMeshProUGUI percentageText;

        public void SetLarvaGene(Sprite head, Sprite body, Sprite stinger, float percentage)
        {
            beeHeadImage.sprite = head;
            beeBodyImage.sprite = body;
            beeStingerImage.sprite = stinger;
            
            percentageText.text = percentage.ToString("0.#") + "%";
        }
    }
}