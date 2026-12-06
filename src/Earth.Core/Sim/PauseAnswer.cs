using Earth.Contracts;

namespace Earth.Core.Sim
{
    public enum PauseAnswerKind
    {
        /// <summary>History happens as recorded (the only answer a non-decision pause takes).</summary>
        Keep,

        /// <summary>The event does not happen; events that need it are blocked. No effects.</summary>
        Cancel,

        /// <summary>Cancel plus the event's FlipEffects.</summary>
        Reverse,

        /// <summary>The event happens with its Effects times <see cref="PauseAnswer.Strength"/>.</summary>
        Scale,
    }

    /// <summary>The user's answer to a pause (design §7-2: event_cancel, outcome_reverse, magnitude_adjust).</summary>
    public sealed class PauseAnswer
    {
        public static readonly PauseAnswer Keep = new PauseAnswer(PauseAnswerKind.Keep, 1);

        public static readonly PauseAnswer Cancel = new PauseAnswer(PauseAnswerKind.Cancel, 1);

        public static readonly PauseAnswer Reverse = new PauseAnswer(PauseAnswerKind.Reverse, 1);

        private PauseAnswer(PauseAnswerKind kind, double strength)
        {
            Kind = kind;
            Strength = strength;
        }

        public PauseAnswerKind Kind { get; }

        /// <summary>Multiplier of the event's Effects for Scale (0 to 2); 1 otherwise.</summary>
        public double Strength { get; }

        public static PauseAnswer Scaled(double strength)
        {
            if (double.IsNaN(strength) || strength < 0 || strength > 2)
            {
                throw new ContractException("PauseAnswer", "scale strength must be between 0 and 2, got " + strength);
            }

            return new PauseAnswer(PauseAnswerKind.Scale, strength);
        }
    }
}
