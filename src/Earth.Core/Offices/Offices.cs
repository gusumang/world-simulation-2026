using Earth.Contracts.World;

namespace Earth.Core.Offices
{
    /// <summary>Office ids and the seats of each stage (§6-2). The ruler is the civ's leader record, not a seat here.</summary>
    public static class Offices
    {
        public const string General = "general", Chancellor = "chancellor", Treasurer = "treasurer", Scholar = "scholar", Priest = "priest", Notable = "notable", Ruler = "ruler";

        /// <summary>The offices the yearly appointment fills, in order (notables are real people only).</summary>
        internal static readonly string[] Appointed = { General, Chancellor, Treasurer, Scholar, Priest };

        public static int Seats(string office, CivStage stage)
        {
            switch (office)
            {
                case General:
                    return stage == CivStage.EarlyModern ? 2 : 1;
                case Chancellor:
                case Treasurer:
                case Scholar:
                    return stage == CivStage.Prehistory ? 0 : 1;
                case Priest:
                    return 1;
                case Notable:
                    return stage == CivStage.Prehistory ? 0 : int.MaxValue;
                default:
                    return 0;
            }
        }
    }
}
