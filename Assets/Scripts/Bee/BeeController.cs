using Bee.BeeState;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.U2D.Animation;

namespace Bee
{
    /// <summary>
    ///     Sits on the Bee prefab. Holds the live BeeData reference and applies it
    ///     to the Sprite Resolvers and movement system on initialization.
    ///     Position is written back to BeeData each frame so the save system always
    ///     has the latest location.
    /// </summary>
    [RequireComponent(typeof(BeeMovement.BeeMovement))]
    [RequireComponent(typeof(BeeAgent))]
    public class BeeController : MonoBehaviour
    {
        [Header("Sprite Resolvers")] [SerializeField]
        private SpriteResolver headResolver;

        [SerializeField] private SpriteResolver midResolver;
        [SerializeField] private SpriteResolver rearResolver;

        private BeeMovement.BeeMovement _movement;
        
        private Bee _bee;

        public BeeData Data { get; private set; }

        private void Awake()
        {
            _movement = GetComponent<BeeMovement.BeeMovement>();
            _bee = GetComponent<Bee>();
        }

        private void Update()
        {
            // Keep saved position in sync with actual position so autosave is always current
            if (Data != null)
            {
                Data.position = transform.position;

                // Rispecchia lo stato di preferito live nel BeeData, cosi l'autosave
                if (_bee != null)
                    Data.isFavourite = _bee.IsFavourite;
            }
        }

        /// <summary>
        ///     Call this immediately after instantiating the prefab.
        ///     Applies species sprites, positions the bee, and applies stat modifiers.
        ///     Must be called after Awake() so BeeMovement's base speed is already set.
        /// </summary>
        public void Initialize(BeeData data)
        {
            Data = data;

            transform.position = data.position;

            ApplySprites();
            _movement.ApplySpeedMultiplier(data.speedMultiplier);

            // TODO: Pass hungerRate, sleepiness, gatheringEfficiency to their
            //       respective systems once those components exist.
            
            if (_bee != null)
                _bee.LoadFavouriteState(data.isFavourite);
        }

        private void ApplySprites()
        {
            SetResolver(headResolver, "Head", Data.body.headSpeciesKey);
            SetResolver(midResolver, "Mid", Data.body.midSpeciesKey);
            SetResolver(rearResolver, "Rear", Data.body.rearSpeciesKey);
        }

        private void SetResolver(SpriteResolver resolver, string category, string label)
        {
            if (resolver == null)
            {
                Debug.LogWarning(
                    $"[BeeController] SpriteResolver for category '{category}' is not assigned on {gameObject.name}.");
                return;
            }

            if (string.IsNullOrEmpty(label))
            {
                Debug.LogWarning(
                    $"[BeeController] Species key for '{category}' is empty on bee '{Data?.name}'. Sprite won't be set.");
                return;
            }

            resolver.SetCategoryAndLabel(category, label);
        }
    }
}