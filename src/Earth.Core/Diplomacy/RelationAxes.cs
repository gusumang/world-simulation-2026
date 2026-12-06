namespace Earth.Core.Diplomacy
{
    /// <summary>How one civilization sees another. Trust is in [-1,1], the others in [0,1].</summary>
    public readonly struct RelationAxes
    {
        public RelationAxes(double trust, double fear, double dependence, double grudge)
        {
            Trust = trust;
            Fear = fear;
            Dependence = dependence;
            Grudge = grudge;
        }

        public double Trust { get; }

        public double Fear { get; }

        public double Dependence { get; }

        public double Grudge { get; }
    }
}
