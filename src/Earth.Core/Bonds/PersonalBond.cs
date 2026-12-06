using System.Collections.Generic;

namespace Earth.Core.Bonds
{
    /// <summary>Things that happen between two people (plan 4f-3d).</summary>
    public enum BondKind
    {
        Friendship,
        Quarrel,
        Favor,
        Betrayal,
        KinKilled,
        Usurped,
    }

    /// <summary>One thing that happened between two people. The receiver is the one it was done to.</summary>
    public sealed class BondRecord
    {
        /// <summary>Id of the causal event that caused this, or empty for ordinary meetings.</summary>
        public string CausalId { get; set; } = "";

        public string ActorId { get; set; } = "";

        public string ReceiverId { get; set; } = "";

        public BondKind Kind { get; set; }

        public double Year { get; set; }

        /// <summary>0..1, scales the effect of the kind.</summary>
        public double Magnitude { get; set; }
    }

    /// <summary>Everything between two people. A is the ordinal-smaller id.</summary>
    public sealed class PersonalBond
    {
        public string A { get; set; } = "";

        public string B { get; set; } = "";

        public List<BondRecord> Records { get; set; } = new List<BondRecord>();
    }

    /// <summary>How one person sees another: trust in [-1,1], grudge in [0,1].</summary>
    public readonly struct BondAxes
    {
        public BondAxes(double trust, double grudge)
        {
            Trust = trust;
            Grudge = grudge;
        }

        public double Trust { get; }

        public double Grudge { get; }
    }
}
