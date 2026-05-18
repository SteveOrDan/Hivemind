using System;
using System.Collections.Generic;
using Bee;
using UnityEngine;

namespace EditSystem.NurseryEditMode
{
    public class Nursery : MonoBehaviour
    {
        private const int MaxLarvaeCapacity = 4;

        [SerializeField] private string id;
        [SerializeField] private Transform larvaSpawnRoot;
        [SerializeField] private GameObject larvaPrefab;
        [SerializeField] private Vector2 larvaSlotOffset = new(0.2f, 0.2f);
        [SerializeField] private Vector3 larvaLocalScale = new(0.35f, 0.35f, 1f);

        private readonly List<Larva> _larvae = new(MaxLarvaeCapacity);
        [SerializeField] private SpriteRenderer spriteRenderer;

        // Sentinel: nursery has no associated player (single-player / pre-merge /
        // template default). Use ulong.MaxValue rather than 0, because Netcode's
        // host client id is 0 and we don't want it to collide with a real player.
        public const ulong UnassignedOwnerPlayerId = ulong.MaxValue;

        // Owner of this nursery in the merged world. Set by HiveLoader when the
        // nursery is placed, based on which player's hive it came from. Used by
        // queens to only lay eggs in their own nursery. Any bee can still
        // *fertilize* larvae in any nursery — that's a separate code path that
        // doesn't read this field.
        private ulong _ownerPlayerId = UnassignedOwnerPlayerId;

        public String Id => id;
        public ulong OwnerPlayerId => _ownerPlayerId;
        public bool HasOwner => _ownerPlayerId != UnassignedOwnerPlayerId;

        // Called by HiveLoader right after Init to tag the nursery with its
        // owning player. May be called multiple times; always overwrites.
        public void SetOwnerPlayerId(ulong ownerPlayerId)
        {
            _ownerPlayerId = ownerPlayerId;
        }

        public void Init(NurseryDefinitionScrObj definition, Vector3 position, Sprite sprite)
        {
            id = definition.id;
            transform.position = position;
            spriteRenderer.sprite = sprite;
            
            NurseriesManager.Instance.Nurseries.Add(this);
        }

        public bool HasFreeSlots()
        {
            CleanupNullLarvaeReferences();
            return _larvae.Count < MaxLarvaeCapacity;
        }

        public List<Larva> GetCurrentLarvae()
        {
            CleanupNullLarvaeReferences();
            return new List<Larva>(_larvae);
        }

        public bool TryCreateLarva()
        {
            CleanupNullLarvaeReferences();

            if (!HasFreeSlots())
                // Debug.Log($"[Nurcery] {name} (ID: {id}) is full. Cannot create a new larva.");
                return false;

            var parentTransform = larvaSpawnRoot != null ? larvaSpawnRoot : transform;
            GameObject larvaObject;
            Larva larvaComponent;

            if (larvaPrefab != null)
            {
                larvaObject = Instantiate(larvaPrefab, parentTransform);
                larvaObject.transform.localPosition = GetLarvaLocalPosition(_larvae.Count);
                larvaObject.transform.localRotation = Quaternion.identity;
                larvaObject.transform.localScale = larvaLocalScale;
                larvaComponent = larvaObject.GetComponent<Larva>();

                if (larvaComponent == null)
                    larvaComponent = larvaObject.AddComponent<Larva>();
            }
            else
            {
                larvaObject = new GameObject($"Larva_{_larvae.Count + 1}");
                larvaObject.transform.SetParent(parentTransform, false);
                larvaObject.transform.localPosition = GetLarvaLocalPosition(_larvae.Count);
                larvaObject.transform.localRotation = Quaternion.identity;
                larvaObject.transform.localScale = larvaLocalScale;
                larvaComponent = larvaObject.AddComponent<Larva>();
            }

            larvaComponent.SetNurceryOwner(this);
            EnsureLarvaClickSupport(larvaObject);
            EnsureLarvaRendersAboveNurcery(larvaObject);
            _larvae.Add(larvaComponent);
            RepositionLarvae();

            Debug.Log("[Nursery] Una larva e stata deposta.");
            return true;
        }

        // Alla schiusa la nursery inoltra la richiesta al ministero,
        // che a sua volta delega al BeeManager la nascita effettiva dell'ape.
        public GameObject RequestBeeSpawnFromLarva(Vector3 worldPosition, BeeSpecies headSpecies,
            BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
        {
            if (NurseriesManager.Instance == null)
            {
                Debug.LogWarning("[Nurcery] Ministero della natalita non trovato. Impossibile completare la schiusa.");
                return null;
            }

            return NurseriesManager.Instance.RequestBeeSpawnFromNursery(
                this,
                worldPosition,
                headSpecies,
                bodySpecies,
                stingerSpecies);
        }

        private void CleanupNullLarvaeReferences()
        {
            var previousCount = _larvae.Count;
            _larvae.RemoveAll(larva => larva == null);

            if (_larvae.Count != previousCount)
                RepositionLarvae();
        }

        private void RepositionLarvae()
        {
            for (var i = 0; i < _larvae.Count; i++)
            {
                var larva = _larvae[i];
                if (larva == null)
                    continue;

                larva.transform.localPosition = GetLarvaLocalPosition(i);
                EnsureLarvaRendersAboveNurcery(larva.gameObject);
            }
        }

        private Vector3 GetLarvaLocalPosition(int slotIndex)
        {
            var normalizedIndex = Mathf.Clamp(slotIndex, 0, MaxLarvaeCapacity - 1);
            var offsetX = larvaSlotOffset.x;
            var offsetY = larvaSlotOffset.y;

            switch (normalizedIndex)
            {
                case 0: return new Vector3(-offsetX, offsetY, 0f);
                case 1: return new Vector3(offsetX, offsetY, 0f);
                case 2: return new Vector3(-offsetX, -offsetY, 0f);
                default: return new Vector3(offsetX, -offsetY, 0f);
            }
        }

        private void EnsureLarvaClickSupport(GameObject larvaObject)
        {
            if (larvaObject.GetComponent<LarvaClickHandler>() == null)
                larvaObject.AddComponent<LarvaClickHandler>();

            if (larvaObject.GetComponent<Collider2D>() == null)
                larvaObject.AddComponent<CircleCollider2D>();
        }

        private void EnsureLarvaRendersAboveNurcery(GameObject larvaObject)
        {
            var nurcerySpriteRenderer = GetComponent<SpriteRenderer>();
            var larvaSpriteRenderer = larvaObject.GetComponent<SpriteRenderer>();

            if (larvaSpriteRenderer != null && nurcerySpriteRenderer != null)
            {
                larvaSpriteRenderer.sortingLayerID = nurcerySpriteRenderer.sortingLayerID;
                larvaSpriteRenderer.sortingOrder = nurcerySpriteRenderer.sortingOrder + 1;
            }

            var localPosition = larvaObject.transform.localPosition;
            larvaObject.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -0.2f);
        }
    }
}