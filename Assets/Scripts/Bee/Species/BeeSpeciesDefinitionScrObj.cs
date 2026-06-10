using System;
using UnityEngine;

namespace Bee.Species
{
    // Tipi di operazione applicabili a un modificatore di stat di una specie.
    public enum BeeSpeciesModifierOperation
    {
        Default,
        Sum,
        Multiply,
        Set
    }

// Rappresenta un singolo modificatore di stat con valore e tipo di operazione.
    [Serializable]
    public struct BeeSpeciesStatModifier
    {
        public BeeSpeciesModifierOperation operation;
        public float modifier;
    }

// Contiene tutti i dati statici di una specie di ape in formato ScriptableObject.
    [CreateAssetMenu(fileName = "BeeSpeciesDefinition", menuName = "Scriptable Objects/Bee Species Definition")]
    public class BeeSpeciesDefinitionScrObj : ScriptableObject
    {
        // Identificazione della specie e dati generali.
        [Header("Identification")] public BeeSpecies species;

        public int amountToEat;

        // Sprite dei tre body parts associati a questa specie. Vengono pescati
        // dal Bee a runtime per comporre l'aspetto: l'ape ha 3 SpriteRenderer
        // figli (head/body/stinger), ognuno dei quali prende lo sprite dalla
        // *propria* specie genica corrispondente. Cosi un'ape con geni
        // (Killer, Honey, Japanese) avra' la testa Killer, il corpo Honey
        // e il pungiglione Japanese.
        [Header("Body Part Sprites")] public Sprite headSprite;

        public Sprite bodySprite;
        public Sprite stingerSprite;
        
        [Header("Body Animation")]
        public AnimationClip bodyAnimationClip;   // 3-frame flap; leave empty to use a static body sprite

        // Modificatori applicabili alle stat base di una Bee.
        [Header("Stat Modifiers")] public BeeSpeciesStatModifier lifeSpan;

        public BeeSpeciesStatModifier hunger;
        public BeeSpeciesStatModifier speed;
        public BeeSpeciesStatModifier movementSpeed;
        public BeeSpeciesStatModifier size;
        public BeeSpeciesStatModifier energy;
        public BeeSpeciesStatModifier resourceGathering;
        public BeeSpeciesStatModifier workSpeed;
        public BeeSpeciesStatModifier agression;
        public BeeSpeciesStatModifier sweetness;
        public BeeSpeciesStatModifier larvaSpeed;
        public BeeSpeciesStatModifier luck;
    }
}