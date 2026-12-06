using System.Collections.Generic;

namespace Earth.Stage
{
    public enum Tier
    {
        Hamlet,
        Town,
        City,
    }

    public enum RoadKind
    {
        Main,
        Lane,
        Street,
    }

    /// <summary>A building of a settlement. Id never changes; ModelId follows the stage and group.</summary>
    public sealed record StageBuilding(string Id, string Kind, string ModelId, GeoPoint At, double Radius, double TurnDeg, string CellId);

    /// <summary>
    /// A flat patch on the ground. Lengths and AngleDeg (east toward north) are on the tangent plane at its centre. Fields are
    /// rectangles; a yard is a disc of radius HalfWidth.
    /// </summary>
    public sealed record GeoPatch(GroundKind Kind, GeoPoint At, double HalfWidth, double HalfLength, double AngleDeg);

    /// <summary>One settlement, keyed by the cell it stands in.</summary>
    public sealed record Settlement(string Id, Tier Tier, int Houses, GeoPoint Centre, double Radius, double FullRadius,
        IReadOnlyList<StageBuilding> Buildings, IReadOnlyList<GeoPatch> Ground);

    public sealed record Road(string Id, RoadKind Kind, string From, string To, IReadOnlyList<GeoPoint> Points);

    public sealed record Gate(string Id, string CellId, string ForeignCivId, GeoPoint At, string? ModelId);

    public sealed record Port(string Id, string SettlementId, GeoPoint At, string? ModelId);

    /// <summary>The settlements and roads of the stage civ, all in latitude and longitude.</summary>
    public sealed record StageNet(string? CivId, IReadOnlyList<Settlement> Settlements, IReadOnlyList<Road> Roads,
        IReadOnlyList<Gate> Gates, IReadOnlyList<Port> Ports);
}
