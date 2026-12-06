using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.World;

namespace Earth.Chronicle
{
    public sealed class FeedCell
    {
        public string RegionId = "";
        public string? CultureId;
        public double Food, Stability, Faith, Military, Trade, Population;
        public bool Coastal, Southern;
    }

    public sealed class FeedSituation
    {
        public CivStage Stage;
        public bool InCountry;
        public bool AtWar;
        public bool HasTrade;
        public double Year;

        /// <summary>Stage clock in minutes (inside a country only). 365-day year from 1 January 00:00 (stage years x 525600).</summary>
        public long ClockMinutes;

        public IReadOnlyList<FeedCell> Cells = Array.Empty<FeedCell>();

        /// <summary>Material for recall lines, newest first.</summary>
        public IReadOnlyList<ChronicleLine> Chronicle = Array.Empty<ChronicleLine>();
    }

    public enum FeedKind { Event, Mood, Recall, Daily }

    public sealed class FeedLine
    {
        public FeedKind Kind;
        public string Speaker = "";
        public string Text = "";

        /// <summary>World year when the line was made (<see cref="FeedSituation.Year"/>; prefilled lines: the year of the situation given to Open).</summary>
        public double Year;

        /// <summary>Event: every grouped event. Recall: the events of that chronicle line.</summary>
        public List<CausalEvent> Events = new List<CausalEvent>();

        public string? RegionId;
        public string? Variable;
        public double Value;

        /// <summary>Daily: for example "중세 · 가을 아침 · 전쟁 중 · region".</summary>
        public string Situation = "";

        /// <summary>Recall: year and text of the chronicle line that was recalled (the hover card shows them).</summary>
        public double RecallYear;
        public string RecallText = "";
    }
}
