using System.Collections.Generic;

namespace Earth.Core.Diplomacy
{
    /// <summary>Everything between two civilizations. A is the ordinal-smaller id.</summary>
    public sealed class PairRelation
    {
        public string A { get; set; } = "";

        public string B { get; set; } = "";

        public bool Allied { get; set; }

        public List<RelationRecord> Records { get; set; } = new List<RelationRecord>();
    }
}
