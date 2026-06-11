using UnityEngine;

namespace Bee
{
    /// <summary>What a bee is currently emoting about, shown as an icon by its head.</summary>
    public enum BeeEmoteType
    {
        None = 0,
        Eating = 1,
        Breeding = 2,  // wants to / is breeding a larva
        Workbench = 3, // working at a workbench
        Sleeping = 4
    }

    /// <summary>
    ///     Shows an animated icon next to the bee's head while it's eating, wanting
    ///     to breed a larva, working at a workbench, or sleeping. Reads the bee's
    ///     replicated emote, so it appears on every client.
    ///
    ///     Wiring is simple: the icon's Animator just needs one looping state per
    ///     emote, named EXACTLY "Eating", "Breeding", "Workbench", "Sleeping". No
    ///     parameters and no transitions are required - this script calls
    ///     Animator.Play(...) on the matching state by name.
    /// </summary>
    public class BeeEmote : MonoBehaviour
    {
        [SerializeField] private Bee bee;

        [Tooltip("The SpriteRenderer for the emote icon (a child placed next to the head).")]
        [SerializeField] private SpriteRenderer iconRenderer;

        [Tooltip("Animator on the emote icon. Needs one looping state per emote, named " +
                 "exactly Eating / Breeding / Workbench / Sleeping.")]
        [SerializeField] private Animator emoteAnimator;

        private BeeEmoteType _shownEmote = BeeEmoteType.None;

        private void Awake()
        {
            if (bee == null) bee = GetComponentInParent<Bee>();
            if (iconRenderer != null) iconRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (bee == null) return;

            var emote = bee.CurrentEmote;
            if (emote == _shownEmote) return; // only react when it changes
            _shownEmote = emote;

            var show = emote != BeeEmoteType.None;

            if (iconRenderer != null)
                iconRenderer.enabled = show;

            // Play the state whose name matches the emote (Eating/Breeding/Workbench/
            // Sleeping). Restart from the beginning each time it changes.
            if (show && emoteAnimator != null)
                emoteAnimator.Play(emote.ToString(), 0, 0f);
        }
    }
}