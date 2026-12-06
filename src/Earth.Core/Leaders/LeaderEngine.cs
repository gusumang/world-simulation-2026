using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Providers;
using Earth.Contracts.World;
using Earth.Core.Decisions;
using Earth.Core.Diplomacy;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Leaders
{
    /// <summary>
    /// Civilization leaders choose, on a yearly grid, what to do about each neighbour (wait, declare war, ally, break an
    /// alliance), whether to push migration out of a region, and what to order a region's residents to do. Effects go
    /// through the existing engines only.
    /// </summary>
    public static partial class LeaderEngine
    {
        private const string Path = "LeaderEngine";

        /// <summary>One leader step. Returns the wars declared. Does nothing between grid points.</summary>
        public static List<War> Tick(SimWorld world, SimOptions options, double years)
        {
            var started = new List<War>();
            var provider = options.LeaderStanceProvider ?? throw new ContractException(Path, "LeaderAI needs SimOptions.LeaderStanceProvider");
            if (years <= 0 || !OnGrid(world.Year, years, options.Leader.DecisionIntervalYears, out var index))
            {
                return started;
            }

            var adjacency = options.EffectiveAdjacency(world);
            if (adjacency == null)
            {
                return started;
            }

            var owners = new OwnerIndex(world);
            foreach (var key in WarEngine.NeighbourPairs(world, adjacency))
            {
                var bar = key.IndexOf('|');
                var a = key.Substring(0, bar);
                var b = key.Substring(bar + 1);
                DecideStance(world, options, owners, adjacency, provider, a, b, index, started);
                DecideStance(world, options, owners, adjacency, provider, b, a, index, started);
            }

            TickRegions(world, options, adjacency, index);
            return started;
        }

        private static bool OnGrid(double year, double years, double interval, out long index)
        {
            interval = Math.Max(interval, 1e-9);
            index = (long)Math.Floor(year / interval + 1e-9);
            return index > (long)Math.Floor((year - years) / interval + 1e-9);
        }

        public static string[] StanceOptions(SimWorld world, SimOptions options, string civ, string other)
        {
            var list = new List<string> { "wait" };
            var key = PairKey.Of(civ, other);
            var atWar = WarEngine.AtWar(world, civ, other);
            var allied = DiplomacyEngine.AreAllied(world, civ, other);
            if (!atWar && !allied && !WarEngine.InCooldown(world, options.War, options.Diplomacy, key))
            {
                list.Add("declare_war");
            }

            if (!allied && !atWar)
            {
                list.Add("ally");
            }

            if (allied)
            {
                list.Add("break_alliance");
            }

            return list.ToArray();
        }

        public static double[] StanceInputs(SimWorld world, SimOptions options, string civ, string other, long index)
        {
            var adjacency = options.EffectiveAdjacency(world);
            return StanceInputs(world, options, new OwnerIndex(world), adjacency, civ, other, index);
        }

        internal static double[] StanceInputs(SimWorld world, SimOptions options, OwnerIndex owners, WorldAdjacency? adjacency, string civ, string other, long index)
        {
            var mine = owners.RegionsOf(civ);
            var theirs = owners.RegionsOf(other);
            var sa = owners.Strength(civ);
            var sd = owners.Strength(other);
            var traits = LeaderTraits.Of(world, civ);

            var err = (Social.ResidentTraits.Unit("leader-mis:" + world.Seed + ":" + civ + ":" + other + ":" + index) * 2 - 1)
                * options.Leader.MaxMisperception * (1 - traits[3]);
            var seen = sd * (1 + err);
            var total = sa + seen;
            var selfStrength = total > 0 ? sa / total : 0.5;
            var otherStrength = total > 0 ? seen / total : 0.5;
            var ratio = seen > 0 ? Clamp01(sa / (2 * seen)) : (sa > 0 ? 1.0 : 0.5);

            var axes = DiplomacyEngine.Axes(world, options.Diplomacy, civ, other);
            var opinion = DiplomacyEngine.Opinion(world, options.Diplomacy, civ, other);

            var touching = adjacency == null ? 0 : mine.Count(id => adjacency.NeighborsOf(id).Any(n => world.Region(n)?.OwnerCivId == other));
            var wars = WarEngine.WarsOf(world, civ).Count;

            var recent = 0.0;
            if (world.Relations.TryGetValue(PairKey.Of(civ, other), out var pair))
            {
                foreach (var r in pair.Records)
                {
                    if (r.Kind == RelationEventKind.WarDeclared || r.Kind == RelationEventKind.PeaceTreaty || r.Kind == RelationEventKind.Conquered)
                    {
                        recent = Math.Max(recent, 1 - Clamp01((world.Year - r.Year) / Math.Max(1e-9, options.War.CooldownYears)));
                    }
                }
            }

            var faithGap = Math.Abs(WarEngine.Average(world, mine, CoreVariable.Faith) - WarEngine.Average(world, theirs, CoreVariable.Faith));
            var values = new[]
            {
                selfStrength, otherStrength, ratio,
                Clamp01(WarEngine.Average(world, mine, CoreVariable.Food)),
                Clamp01(WarEngine.Average(world, mine, CoreVariable.Stability)),
                Clamp01(WarEngine.Average(world, theirs, CoreVariable.Stability)),
                mine.Count > 0 ? (double)touching / mine.Count : 0,
                Clamp01((opinion + 1) / 2), Clamp01((axes.Trust + 1) / 2), Clamp01(axes.Fear), Clamp01(axes.Grudge),
                Math.Min(1.0, wars / 3.0), Math.Min(1.0, DiplomacyEngine.AlliesOf(world, civ).Count / 3.0), recent, Clamp01(1 - faithGap),
                Clamp01(WarEngine.Average(world, mine, CoreVariable.Unrest)),
                Clamp01(WarEngine.Average(world, mine, CoreVariable.FoodPrice)),
            };
            return Join(Join(values, CivInputs(world.Civ(civ), StanceCivInputs)), traits);
        }

        private static void DecideStance(
            SimWorld world, SimOptions options, OwnerIndex owners, WorldAdjacency adjacency, IDecisionProvider provider,
            string civ, string other, long index, List<War> started)
        {
            var opts = StanceOptions(world, options, civ, other);
            if (opts.Length == 1)
            {
                return;
            }

            var inputs = StanceInputs(world, options, owners, adjacency, civ, other, index);
            var d = Decide(world, options, provider, LeaderDecisionKind.Stance, "leader:" + index + ":" + civ + ">" + other, inputs, opts);

            var key = PairKey.Of(civ, other);
            switch (d.Chosen)
            {
                case "declare_war":
                    var score = WarEngine.ScoreFor(world, owners, options.War, options.Diplomacy, civ, other);
                    started.Add(WarEngine.Declare(world, civ, other, score.Main, WarEngine.RecentHostileCauses(world, options.Diplomacy, key), d.TopInputs));
                    break;
                case "ally":
                    DiplomacyEngine.SetAlliance(world, civ, other, true, 1, null, d.TopInputs);
                    break;
                case "break_alliance":
                    DiplomacyEngine.SetAlliance(world, civ, other, false, 1, null, d.TopInputs);
                    break;
            }
        }

        /// <summary>Asks a provider, records the choice as training data when a log is set, and returns the decision.</summary>
        internal static Decision Decide(SimWorld world, SimOptions options, IDecisionProvider provider, LeaderDecisionKind kind, string personId, double[] inputs, string[] choices)
        {
            var ctx = new DecisionContext { PersonId = personId, InputNames = LeaderSpec.InputNames(kind), Inputs = inputs, Options = choices };
            var d = provider.Decide(ctx);
            options.LeaderLog?.Add(new DecisionRecord
            {
                PersonId = ctx.PersonId,
                Tier = "Leader" + kind,
                Year = world.Year,
                InputNames = ctx.InputNames,
                Inputs = ctx.Inputs,
                Options = ctx.Options,
                Chosen = d.Chosen,
            });
            return d;
        }

        private static readonly string[] StanceCivInputs = { "self_expansionism", "self_participation", "self_legitimacy", "self_war_trauma", "self_humiliation", "self_openness" };

        internal static readonly string[] MigrationCivInputs = { "centralization", "tolerance" };

        internal static readonly string[] OrderCivInputs = { "centralization", "hierarchy", "legitimacy" };

        /// <summary>A civ's trait values for the named leader inputs; the neutral value when the civ has no traits (plan 4f-3b).</summary>
        internal static double[] CivInputs(CivState? civ, string[] names)
        {
            return Array.ConvertAll(names, n =>
            {
                if (!Civilization.TraitEngine.Has(civ))
                {
                    return LeaderSpec.NeutralValue(n);
                }

                switch (n)
                {
                    case "self_expansionism": return civ!.Outlook.Expansionism;
                    case "self_participation": return civ!.PoliticalSystem.Participation;
                    case "self_legitimacy":
                    case "legitimacy": return civ!.PoliticalSystem.Legitimacy;
                    case "self_war_trauma": return civ!.Memory.WarTrauma;
                    case "self_humiliation": return civ!.Memory.Humiliation;
                    case "self_openness": return civ!.Outlook.Openness;
                    case "centralization": return civ!.PoliticalSystem.Centralization;
                    case "tolerance": return civ!.Society.Tolerance;
                    case "hierarchy": return civ!.Society.Hierarchy;
                    default: throw new ArgumentException("not a civ trait input: " + n);
                }
            });
        }

        internal static double Clamp01(double x)
        {
            return double.IsNaN(x) ? 0 : Math.Max(0, Math.Min(1, x));
        }

        internal static double[] Join(double[] a, double[] b)
        {
            var r = new double[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }
    }
}
