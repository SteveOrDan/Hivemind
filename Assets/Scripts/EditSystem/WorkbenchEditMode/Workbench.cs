using EditSystem.FurnitureEditMode;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class Workbench : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform buffsParent;
        [SerializeField] private BuffIconUI buffPrefab;
        
        public WorkbenchDefinitionScrObj Definition { get; private set; }

        private Stat _productionSpeed;

        public void Init(WorkbenchDefinitionScrObj definition, Vector3 position, int rotation, bool mirrored, Sprite sprite)
        {
            Definition = definition;
            _productionSpeed = new Stat(definition.productionPerSecond);
            
            WorkbenchesRegistry.Instance.PlacedWorkbenches.Add(this);
            
            gameObject.SetActive(true);
            transform.position = position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, -rotation * 60f);
            gameObject.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            spriteRenderer.sprite = sprite;

            foreach (var furniture in FurnitureRegistry.Instance.PlacedFurniture)
            {
                if (Vector3.Distance(furniture.gameObject.transform.position, gameObject.transform.position) <= furniture.Definition.buffRange)
                {
                    AddModifier(furniture.Definition.productionSpeedPercentageBuff, ModifierType.Percentage);
                }
            }
        }

        public void AddModifier(float value, ModifierType type)
        {
            _productionSpeed.AddModifier(value, type);
            
            // Add icon?
            BuffIconUI buff = Instantiate(buffPrefab, buffsParent);
            // buff.Init();
        }
    }
}