using EditSystem.FurnitureEditMode;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class Workbench : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        public WorkbenchDefinitionScrObj Definition { get; private set; }
        
        public Stat ProductionSpeed { get; private set; }

        public void Init(WorkbenchDefinitionScrObj definition, Vector3 position, int rotation, bool mirrored, Sprite sprite)
        {
            Definition = definition;
            ProductionSpeed = new Stat(definition.productionPerSecond);
            
            gameObject.SetActive(true);
            transform.position = position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, -rotation * 60f);
            gameObject.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            spriteRenderer.sprite = sprite;

            foreach (var furniture in FurnitureRegistry.Instance.PlacedFurniture)
            {
                if (Vector3.Distance(furniture.gameObject.transform.position, position) <= furniture.Definition.buffRange)
                {
                    ProductionSpeed.AddModifier(furniture.Definition.productionSpeedPercentageBuff, ModifierType.Percentage);
                }
            }
        }
    }
}