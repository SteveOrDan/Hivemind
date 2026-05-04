using System;

namespace Bees
{
    /// <summary>
    /// Tracks and transitions between bee behavioural states.
    ///
    /// Designed to grow: adding a new state means adding an enum value and a
    /// case in BeeAgent.Update — nothing else needs to change.
    ///
    /// States:
    ///   Wander         — no explicit goal; bee roams the hive autonomously
    ///   MovingToTarget — bee navigates to an externally assigned destination
    ///
    /// Future states to consider: Resting, Working, Feeding, Fleeing, etc.
    /// </summary>
    public enum BeeState
    {
        Wander,
        MovingToTarget,
    }

    public class BeeStateMachine
    {
        public BeeState Current { get; private set; } = BeeState.Wander;

        /// <summary>Fired when a transition occurs. Args: (previousState, newState).</summary>
        public event Action<BeeState, BeeState> OnTransition;

        /// <summary>
        /// Transitions to <paramref name="newState"/>.
        /// No-op if already in that state.
        /// </summary>
        public void TransitionTo(BeeState newState)
        {
            if (newState == Current) return;
            BeeState previous = Current;
            Current = newState;
            OnTransition?.Invoke(previous, newState);
        }
    }
}