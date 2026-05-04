using EditSystem.WorkbenchEditMode;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class Furniture : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        public FurnitureDefinitionScrObj Definition { get; private set; }

        public void Init(FurnitureDefinitionScrObj definition, Vector3 position, int rotation, bool mirrored, Sprite sprite)
        {
            Definition = definition;
            
            gameObject.SetActive(true);
            transform.position = position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, -rotation * 60f);
            gameObject.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            spriteRenderer.sprite = sprite;
            
            Collider2D[] workbenchesInRange = Physics2D.OverlapCircleAll(position, definition.buffRange, LayerMask.GetMask("Workbench"));

            foreach (Collider2D w in workbenchesInRange)
            {
                w.gameObject.GetComponent<Workbench>()?.ProductionSpeed.AddModifier(definition.productionSpeedPercentageBuff, ModifierType.Percentage);
            }
        }
    }
}