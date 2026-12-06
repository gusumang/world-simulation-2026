using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.Time;
using Earth.Contracts.World;

namespace Earth.Contracts.Render
{
    /// <summary>
    /// One immutable snapshot of the world for the screen (docs/graphics-0b-renderview.md). Made only when the host
    /// redraws; never saved. Later fields are only ever added, never renamed or removed.
    /// </summary>
    public interface IRenderView
    {
        /// <summary>Snapshot number, +1 per capture. Smaller than before (load, time machine) = redraw everything.</summary>
        long Seq { get; }

        WorldFrame World { get; }

        /// <summary>Region diorama. Unknown id = null. Copied from the world the first time it is asked for: ask before the simulation steps again.</summary>
        RegionFrame? Region(string regionId);

        /// <summary>Village of a region whose residents are held; otherwise null.</summary>
        VillageFrame? Village(string regionId);

        /// <summary>Chess pieces (armies, caravans, migrants).</summary>
        IReadOnlyList<Marker> Markers { get; }

        /// <summary>Causal events recorded since the previous snapshot, in log order. No previous snapshot (first, load, time machine) = empty. They are the log's own objects: read only.</summary>
        IReadOnlyList<CausalEvent> NewEvents { get; }

        /// <summary>The logged event, or null when it does not exist or was pruned. Ask before the next Step, on the same thread.</summary>
        CausalEvent? Event(string id);

        /// <summary>Every event tagged "civ:&lt;id&gt;" for this civ, in log order (the order of the tags is the role). Ask before the next Step, on the same thread.</summary>
        IReadOnlyList<CausalEvent> CivEvents(string civId);

        /// <summary>Deep copy of the civ's state (traits included), made the first time it is asked for; the same object for the rest of this snapshot. Unknown id = null. Ask before the simulation steps again.</summary>
        CivState? CivDetail(string civId);
    }

    public sealed class WorldFrame
    {
        public double Year { get; init; }

        public Era Era { get; init; }

        /// <summary>For the renderer's deterministic placement.</summary>
        public long Seed { get; init; }

        /// <summary>In region id order.</summary>
        public IReadOnlyList<RegionSummary> Regions { get; init; } = Array.Empty<RegionSummary>();

        /// <summary>In civ id order.</summary>
        public IReadOnlyList<CivFrame> Civs { get; init; } = Array.Empty<CivFrame>();
    }

    /// <summary>One cell of the globe.</summary>
    public sealed class RegionSummary
    {
        public string Id { get; init; } = "";

        /// <summary>Null = no owner.</summary>
        public string? OwnerCivId { get; init; }

        /// <summary>The owner's stage; Prehistory when there is no owner.</summary>
        public CivStage Stage { get; init; }

        public double Population { get; init; }

        /// <summary>RegionClimate.Zone ("" = none).</summary>
        public string Zone { get; init; } = "";

        /// <summary>The Seq at which OwnerCivId, Stage or Zone last changed, to find regions to repaint.</summary>
        public long ChangedSeq { get; init; }
    }

    public sealed class CivFrame
    {
        /// <summary>Also the colour lookup key (the colour table is renderer data; missing = colour from the id hash).</summary>
        public string Id { get; init; } = "";

        /// <summary>CivState.Name (for now the same as the id).</summary>
        public string DisplayName { get; init; } = "";

        /// <summary>CivState.Culture ("" = none → shared building set).</summary>
        public string CultureId { get; init; } = "";

        public CivStage Stage { get; init; }
    }

    /// <summary>Region diorama.</summary>
    public sealed class RegionFrame
    {
        /// <summary>Deep copy (climate, resources and variables included).</summary>
        public RegionState State { get; init; } = new RegionState();

        /// <summary>From the world adjacency.</summary>
        public IReadOnlyList<string> NeighborIds { get; init; } = Array.Empty<string>();

        /// <summary>Causal event ids recorded in this region since the start of the last world tick.</summary>
        public IReadOnlyList<string> RecentEventIds { get; init; } = Array.Empty<string>();
    }

    public sealed class VillageFrame
    {
        public string RegionId { get; init; } = "";

        /// <summary>The sotick time.</summary>
        public double Year { get; init; }

        /// <summary>In resident id order.</summary>
        public IReadOnlyList<ResidentFrame> Residents { get; init; } = Array.Empty<ResidentFrame>();

        /// <summary>Speech bubbles → CausalEventId → cause window. Empty until stage 5.</summary>
        public IReadOnlyList<Interaction> Interactions { get; init; } = Array.Empty<Interaction>();
    }

    public sealed class ResidentFrame
    {
        public string Id { get; init; } = "";

        /// <summary>ActionCatalog id ("" = no action).</summary>
        public string ActionId { get; init; } = "";

        /// <summary>Years.</summary>
        public double Age { get; init; }

        public bool IsFemale { get; init; }
    }

    public enum MarkerKind
    {
        Army,
        Caravan,
        Migrants,
    }

    /// <summary>One chess piece.</summary>
    public sealed class Marker
    {
        public MarkerKind Kind { get; init; }

        public string FromRegionId { get; init; } = "";

        public string ToRegionId { get; init; } = "";

        /// <summary>Army = attacker, caravan = civ A, migrants = null.</summary>
        public string? CivId { get; init; }

        /// <summary>Caravan = trade volume, migrants = people, army = 0 (no troop data).</summary>
        public double Amount { get; init; }

        /// <summary>Click → cause window (war declaration, trade route opening). Migrants = null.</summary>
        public string? CausalEventId { get; init; }
    }
}
