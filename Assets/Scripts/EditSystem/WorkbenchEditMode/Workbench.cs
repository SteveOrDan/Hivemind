using EditSystem.FurnitureEditMode;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class Workbench : MonoBehaviour
    {
        private const int MaxWorkers = 2;
        private const int DefaultWorkDurationTicks = 10;

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform buffsParent;
        [SerializeField] private BuffIconUI buffPrefab;
        [SerializeField] private int defaultWorkDurationTicks = DefaultWorkDurationTicks;
        
        public WorkbenchDefinitionScrObj Definition { get; private set; }

        private Stat _productionSpeed;
        private readonly Bee[] _workerSlots = new Bee[MaxWorkers];
        private readonly int[] _remainingWorkTicks = new int[MaxWorkers];

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            EnsureClickSupport();
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed += HandleTickPassed;
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed -= HandleTickPassed;
        }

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
            EnsureClickSupport();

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

        public bool HasFreeSlots()
        {
            CleanupWorkerSlots();

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == null)
                    return true;
            }

            return false;
        }

        public int GetDefaultWorkTime()
        {
            return defaultWorkDurationTicks;
        }

        public bool TryReserveSlot(Bee bee)
        {
            if (bee == null)
                return false;

            CleanupWorkerSlots();

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == bee)
                    return true;
            }

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == null)
                {
                    _workerSlots[i] = bee;
                    _remainingWorkTicks[i] = 0;
                    Debug.Log("[Workbench] Un posto di lavoro e stato riservato.");
                    return true;
                }
            }

            return false;
        }

        public bool StartWork(Bee bee, int workTicks)
        {
            if (bee == null)
                return false;

            int clampedTicks = Mathf.Max(1, workTicks);

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == bee)
                {
                    _remainingWorkTicks[i] = clampedTicks;
                    Debug.Log($"[Workbench] Un'ape ha iniziato a lavorare per {clampedTicks} tick.");
                    return true;
                }
            }

            if (!TryReserveSlot(bee))
                return false;

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == bee)
                {
                    _remainingWorkTicks[i] = clampedTicks;
                    Debug.Log($"[Workbench] Un'ape ha iniziato a lavorare per {clampedTicks} tick.");
                    return true;
                }
            }

            return false;
        }

        public void ReleaseSlot(Bee bee)
        {
            if (bee == null)
                return;

            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == bee)
                {
                    _workerSlots[i] = null;
                    _remainingWorkTicks[i] = 0;
                }
            }
        }

        public Vector3 GetInteractionWorldPosition(float zValue)
        {
            Vector3 position = transform.position;
            return new Vector3(position.x, position.y, zValue);
        }

        private void HandleTickPassed(int currentTick)
        {
            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == null || _remainingWorkTicks[i] <= 0)
                    continue;

                _remainingWorkTicks[i]--;
            }
        }

        private void CleanupWorkerSlots()
        {
            for (int i = 0; i < _workerSlots.Length; i++)
            {
                if (_workerSlots[i] == null)
                    _remainingWorkTicks[i] = 0;
            }
        }

        private void EnsureClickSupport()
        {
            Collider2D collider2D = GetComponent<Collider2D>();
            BoxCollider2D boxCollider = collider2D as BoxCollider2D;

            if (boxCollider == null)
                boxCollider = gameObject.AddComponent<BoxCollider2D>();

            boxCollider.isTrigger = true;

            if (spriteRenderer == null || spriteRenderer.sprite == null)
                return;

            Bounds spriteBounds = spriteRenderer.sprite.bounds;
            boxCollider.size = spriteBounds.size;
            boxCollider.offset = spriteBounds.center;
        }
    }
}
