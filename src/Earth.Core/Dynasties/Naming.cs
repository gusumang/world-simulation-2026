using System.Collections.Generic;

namespace Earth.Core.Dynasties
{
    /// <summary>Supplied by the host: which culture a place belongs to (the same rule the screen uses).</summary>
    public interface ICultureMap
    {
        string? CultureOf(string? civId, string regionId, double year);

        /// <summary>Rail region to the cells inside it; empty when unknown.</summary>
        IReadOnlyList<string> RegionsOf(string railRegion);
    }

    /// <summary>Supplied by the host: names that fit a culture and an era. Never touches the simulation's random streams.</summary>
    public interface IPersonNamer
    {
        /// <summary>Null for cultures and eras that do not use surnames.</summary>
        string? Surname(string? cultureId, double year, ulong hash);

        /// <summary>True where a wife keeps the surname she was born with instead of taking her husband's house surname.</summary>
        bool WifeKeepsOwnSurname(string? cultureId, double year);

        /// <summary>A full name, never empty.</summary>
        string Name(string? cultureId, double year, bool female, string? surname, ulong hash);
    }
}
