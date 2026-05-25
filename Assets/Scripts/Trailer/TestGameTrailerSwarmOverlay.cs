using System.Collections.Generic;
using Bee;
using Bee.Species;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TestGameTrailerSwarmOverlay : MonoBehaviour
    {
        public event System.Action PeakReached;

        [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float swarmStartDelay = 14f;
        [SerializeField] private float initialSpawnRate = 24f;
        [SerializeField] private float peakSpawnRate = 480f;
        [SerializeField] private float growthDuration = 6.2f;
        [SerializeField] private float peakHoldDuration = 1.8f;
        [SerializeField] private float revealDuration = 3.2f;
        [SerializeField] private float tailDuration = 1.8f;
        [SerializeField] private float tailSpawnRate = 45f;
        [SerializeField] private float minScale = 4.4f;
        [SerializeField] private float maxScale = 6.8f;
        [SerializeField] private float minSpeed = 6.2f;
        [SerializeField] private float maxSpeed = 10.2f;
        [SerializeField] private float horizontalSpawnMargin = 1.5f;
        [SerializeField] private float verticalSpawnMargin = 1.4f;
        [SerializeField] private int baseSortingOrder = 1100;
        [SerializeField, Range(0f, 1f)] private float monoSpeciesChance = 0.4f;
        [SerializeField, Range(0f, 1f)] private float honeyBeeDominanceChance = 0.8f;
        [SerializeField, Range(0f, 1f)] private float giantBeeChance = 0.35f;
        [SerializeField] private float giantMinScaleMultiplier = 1.15f;
        [SerializeField] private float giantMaxScaleMultiplier = 1.45f;
        [SerializeField] private float giantSpeedMultiplier = 0.95f;

        private readonly List<BeeSpeciesDefinitionScrObj> _availableSpecies = new();
        private readonly List<BeeSpeciesDefinitionScrObj> _nonHoneySpecies = new();
        private readonly HashSet<TestGameTrailerSwarmBee> _activeBees = new();
        private BeeSpeciesDefinitionScrObj _honeyBeeDefinition;
        private float _elapsed;
        private float _spawnAccumulator;
        private bool _hasLoggedSwarmStart;
        private bool _hasRaisedPeakReached;

        public float TotalSuggestedDuration => swarmStartDelay + growthDuration + peakHoldDuration + revealDuration + tailDuration;
        public bool IsFinished => _hasRaisedPeakReached && _elapsed >= swarmStartDelay + growthDuration + peakHoldDuration + revealDuration + tailDuration && _activeBees.Count == 0;
        public bool IsInFinalHalfSecond => _elapsed >= TotalSuggestedDuration - 0.5f;

        public void Configure(BeeSpeciesRegistryScrObj runtimeSpeciesRegistry, Camera runtimeCamera)
        {
            speciesRegistry = runtimeSpeciesRegistry;
            targetCamera = runtimeCamera;
            BuildSpeciesPool();
        }

        private void Awake()
        {
            BuildSpeciesPool();
        }

        private void Update()
        {
            if (targetCamera == null || _availableSpecies.Count == 0)
                return;

            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < swarmStartDelay)
                return;

            if (!_hasLoggedSwarmStart)
            {
                _hasLoggedSwarmStart = true;
                Debug.Log("[INTRO SCIAME] LO SCIAME STA PARTENDO.");
            }

            float swarmElapsed = _elapsed - swarmStartDelay;
            if (!_hasRaisedPeakReached && swarmElapsed >= growthDuration + peakHoldDuration)
            {
                _hasRaisedPeakReached = true;
                PeakReached?.Invoke();
            }

            float rate = GetCurrentSpawnRate(swarmElapsed);
            if (rate <= 0f)
                return;

            _spawnAccumulator += rate * Time.unscaledDeltaTime;

            while (_spawnAccumulator >= 1f)
            {
                _spawnAccumulator -= 1f;
                SpawnSingleBee();
            }
        }

        private void BuildSpeciesPool()
        {
            _availableSpecies.Clear();
            _nonHoneySpecies.Clear();
            _honeyBeeDefinition = null;

            if (speciesRegistry == null)
                return;

            speciesRegistry.Init();

            foreach (BeeSpeciesDefinitionScrObj definition in speciesRegistry.speciesDefinitions)
            {
                if (definition == null)
                    continue;

                if (definition.headSprite == null || definition.bodySprite == null || definition.stingerSprite == null)
                    continue;

                _availableSpecies.Add(definition);
                if (definition.species == BeeSpecies.HoneyBee)
                    _honeyBeeDefinition = definition;
                else
                    _nonHoneySpecies.Add(definition);
            }
        }

        private float GetCurrentSpawnRate(float swarmElapsed)
        {
            if (swarmElapsed <= 0f)
                return 0f;

            if (swarmElapsed < growthDuration)
            {
                float progress = Mathf.Clamp01(swarmElapsed / Mathf.Max(0.001f, growthDuration));
                progress = Mathf.Pow(progress, 0.65f);
                float ratio = peakSpawnRate / Mathf.Max(initialSpawnRate, 0.001f);
                return initialSpawnRate * Mathf.Pow(ratio, progress);
            }

            float peakEndTime = growthDuration + peakHoldDuration;
            if (swarmElapsed < peakEndTime)
                return peakSpawnRate;

            float revealElapsed = swarmElapsed - peakEndTime;
            if (revealElapsed < revealDuration)
            {
                float revealT = Mathf.Clamp01(revealElapsed / Mathf.Max(0.001f, revealDuration));
                float eased = 1f - (revealT * revealT);
                return peakSpawnRate * eased;
            }

            float tailElapsed = revealElapsed - revealDuration;
            if (tailElapsed < tailDuration)
            {
                float tailT = Mathf.Clamp01(tailElapsed / Mathf.Max(0.001f, tailDuration));
                return Mathf.Lerp(tailSpawnRate, 0f, tailT);
            }

            return 0f;
        }

        private void SpawnSingleBee()
        {
            Vector3 spawnPosition = GetSpawnPosition();
            float scale = Random.Range(minScale, maxScale);
            float speedJitter = Random.Range(0.92f, 1.08f);
            bool isGiantBee = Random.value < giantBeeChance;

            if (isGiantBee)
                scale *= Random.Range(giantMinScaleMultiplier, giantMaxScaleMultiplier);

            float scaleT = Mathf.InverseLerp(minScale, maxScale * giantMaxScaleMultiplier, scale);
            float speed = Mathf.Lerp(maxSpeed, minSpeed, scaleT) * speedJitter;
            if (isGiantBee)
                speed *= giantSpeedMultiplier;

            int sortingOrder = baseSortingOrder + Mathf.RoundToInt((10f - spawnPosition.y) * 10f);
            if (isGiantBee)
                sortingOrder -= 30;

            BeeSpeciesDefinitionScrObj head;
            BeeSpeciesDefinitionScrObj body;
            BeeSpeciesDefinitionScrObj stinger;

            if (_honeyBeeDefinition != null && Random.value < honeyBeeDominanceChance)
            {
                head = _honeyBeeDefinition;
                body = _honeyBeeDefinition;
                stinger = _honeyBeeDefinition;
            }
            else if (Random.value < monoSpeciesChance)
            {
                BeeSpeciesDefinitionScrObj monoSpecies = GetRandomNonHoneyDefinition();
                head = monoSpecies;
                body = monoSpecies;
                stinger = monoSpecies;
            }
            else
            {
                head = GetRandomNonHoneyDefinition();
                body = GetRandomNonHoneyDefinition();
                stinger = GetRandomNonHoneyDefinition();
            }

            GameObject beeObject = new("IntroSwarmBee");
            beeObject.transform.SetParent(transform, false);
            TestGameTrailerSwarmBee swarmBee = beeObject.AddComponent<TestGameTrailerSwarmBee>();
            swarmBee.Initialize(this, targetCamera, head, body, stinger, spawnPosition, scale, speed, sortingOrder);
            _activeBees.Add(swarmBee);
        }

        private Vector3 GetSpawnPosition()
        {
            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;
            Vector3 cameraPosition = targetCamera.transform.position;
            float y = Random.Range(
                cameraPosition.y - halfHeight - verticalSpawnMargin,
                cameraPosition.y + halfHeight + verticalSpawnMargin);

            return new Vector3(
                cameraPosition.x + halfWidth + horizontalSpawnMargin + Random.Range(0f, 2f),
                y,
                0f);
        }

        private BeeSpeciesDefinitionScrObj GetRandomDefinition()
        {
            return _availableSpecies[Random.Range(0, _availableSpecies.Count)];
        }

        private BeeSpeciesDefinitionScrObj GetRandomNonHoneyDefinition()
        {
            if (_nonHoneySpecies.Count > 0)
                return _nonHoneySpecies[Random.Range(0, _nonHoneySpecies.Count)];

            return GetRandomDefinition();
        }

        public void NotifyBeeExited(TestGameTrailerSwarmBee swarmBee)
        {
            if (swarmBee != null)
                _activeBees.Remove(swarmBee);
        }
    }
}
