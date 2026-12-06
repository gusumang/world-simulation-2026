using Earth.Contracts.People;
using Earth.Contracts.World;

namespace Earth.Contracts.Providers
{
    /// <summary>Read-only view of the world that providers (interpreters, decision makers) are allowed to see.</summary>
    public interface IWorldView
    {
        double Year { get; }

        /// <summary>World seed. Providers derive their own random streams from it (e.g. seed + a stable key), never from global randomness.</summary>
        long Seed { get; }

        RegionState? Region(string id);

        Person? Person(string id);

        /// <summary>Civilization attributes (belief, technology, politics): an intervention's result depends on them.</summary>
        CivState? Civ(string id);
    }
}
