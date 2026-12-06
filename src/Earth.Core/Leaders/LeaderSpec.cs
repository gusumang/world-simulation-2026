using System;
using System.Collections.Generic;
using Earth.Core.Decisions;

namespace Earth.Core.Leaders
{
    public enum LeaderDecisionKind
    {
        Stance,
        Migration,
        Order,
    }

    /// <summary>Fixed input names and outputs of the leader networks (plan 4d). New own inputs go right before the four trait inputs; new outputs at the end.</summary>
    public static class LeaderSpec
    {
        public static readonly string[] TraitInputs = { "leader_ambition", "leader_fear", "leader_caution", "leader_knowledge" };

        public static readonly string[] OrderActions = { "gather", "farm", "build", "fight", "worship", "trade", "rest", "patrol" };

        private static readonly string[] StanceIn = Concat(
            "self_strength", "other_strength", "strength_ratio", "self_food", "self_stability", "other_stability", "border_share",
            "opinion", "trust", "fear", "grudge", "at_war_count", "ally_count", "recent_war_years", "same_religion",
            "self_unrest", "self_food_price",
            "self_expansionism", "self_participation", "self_legitimacy", "self_war_trauma", "self_humiliation", "self_openness");

        private static readonly string[] MigrationIn = Concat("pop_pressure", "food", "stability", "neighbour_food", "neighbour_pop_room", "at_war", "unrest", "food_price", "centralization", "tolerance");

        private static readonly string[] OrderIn = Concat("food", "stability", "at_war", "pop_pressure", "tech", "unrest", "food_price", "centralization", "hierarchy", "legitimacy");

        private static readonly string[] StanceOut = { "wait", "declare_war", "ally", "break_alliance" };

        private static readonly string[] MigrationOut = { "stay", "encourage_migration" };

        private static readonly string[] OrderOut = Prepend("none", OrderActions);

        private static readonly string[] ZeroNeutral = { "at_war_count", "ally_count", "recent_war_years", "at_war", "self_war_trauma", "self_humiliation" };

        public static string[] InputNames(LeaderDecisionKind k)
        {
            return (string[])(k == LeaderDecisionKind.Stance ? StanceIn : k == LeaderDecisionKind.Migration ? MigrationIn : OrderIn).Clone();
        }

        public static string[] Outputs(LeaderDecisionKind k)
        {
            return (string[])(k == LeaderDecisionKind.Stance ? StanceOut : k == LeaderDecisionKind.Migration ? MigrationOut : OrderOut).Clone();
        }

        public static double NeutralValue(string input)
        {
            return Array.IndexOf(ZeroNeutral, input) >= 0 ? 0.0 : 0.5;
        }

        public static MlpShape DefaultShape(LeaderDecisionKind k)
        {
            return new MlpShape { Inputs = InputNames(k).Length, Hidden = new[] { 16, 16, 16 }, Outputs = Outputs(k).Length };
        }

        private static string[] Concat(params string[] own)
        {
            var l = new List<string>(own);
            l.AddRange(TraitInputs);
            return l.ToArray();
        }

        private static string[] Prepend(string first, string[] rest)
        {
            var l = new List<string> { first };
            l.AddRange(rest);
            return l.ToArray();
        }
    }

    /// <summary>A civilization's leader keeps no stored personality: it comes from a stable hash of (world seed, civ id).</summary>
    public static class LeaderTraits
    {
        public static double Ambition(long seed, string civId) { return Unit(seed, civId, "ambition"); }

        public static double Fear(long seed, string civId) { return Unit(seed, civId, "fear"); }

        public static double Caution(long seed, string civId) { return Unit(seed, civId, "caution"); }

        public static double Knowledge(long seed, string civId) { return Unit(seed, civId, "knowledge"); }

        /// <summary>The four inputs from the civ's living leader (ambition, fear = 1 - courage, caution = 1 - impulse, knowledge = learning); the old hashed values when there is none.</summary>
        public static double[] Of(World.SimWorld world, string civId)
        {
            var leader = Dynasties.DynastyEffects.LeaderOf(world, civId);
            if (leader == null)
            {
                return All(world.Seed, civId);
            }

            return new[]
            {
                leader.Ambition,
                1 - Dynasties.DynastyEffects.Trait(leader, 0),
                1 - Dynasties.DynastyEffects.Trait(leader, 6),
                Dynasties.PersonFactory.EffectiveAbility(leader, leader.Abilities.Learning, world.Year, Dynasties.DynastyEngine.Fixed),
            };
        }

        public static double[] All(long seed, string civId)
        {
            return new[] { Ambition(seed, civId), Fear(seed, civId), Caution(seed, civId), Knowledge(seed, civId) };
        }

        private static double Unit(long seed, string civId, string trait)
        {
            return Social.ResidentTraits.Unit("leader:" + seed + ":" + civId + ":" + trait);
        }
    }
}
