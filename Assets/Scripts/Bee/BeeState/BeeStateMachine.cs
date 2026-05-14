using System;

namespace Bee.BeeState
{
    /// <summary>
    ///     Tracks and transitions between bee behavioural states.
    ///     Designed to grow: adding a new state means adding an enum value and a
    ///     case in BeeAgent.Update, nothing else needs to change.
    ///     States:
    ///     Idle           - bee remains ferma in attesa di un'azione che richieda movimento
    ///     Wander         - no explicit goal; bee roams the hive autonomously
    ///     MovingToTarget - bee navigates to an externally assigned destination
    /// </summary>
    public enum BeeState
    {
        Idle,
        Wander,
        MovingToTarget
    }

    public class BeeStateMachine
    {
        public BeeState Current { get; private set; } = BeeState.Idle;

        /// <summary>Fired when a transition occurs. Args: (previousState, newState).</summary>
        public event Action<BeeState, BeeState> OnTransition;

        /// <summary>
        ///     Transitions to <paramref name="newState" />.
        ///     No-op if already in that state.
        /// </summary>
        public void TransitionTo(BeeState newState)
        {
            if (newState == Current) return;
            var previous = Current;
            Current = newState;
            OnTransition?.Invoke(previous, newState);
        }
    }
}