using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Offices;
using Earth.Core.World;
using OfficeIds = Earth.Core.Offices.Offices;

namespace Earth.Core.Dynasties
{
    /// <summary>What a leader's personality and abilities do to the civ. Without a leader every effect is neutral (factor 1, push 0). Office holders add a smaller share.</summary>
    public static class DynastyEffects
    {
        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        private const int Greed = 1;
        internal const int Sociability = 4;
        private const int Faith = 2;
        internal const int Fairness = 7;

        /// <summary>The civ's living leader, or null.</summary>
        public static Person? LeaderOf(SimWorld w, string civId)
        {
            return w.Leaders.TryGetValue(civId, out var rec) && w.People.TryGetValue(rec.PersonId, out var p) && p.DeathYear == null ? p : null;
        }

        public static double Trait(Person p, int i)
        {
            return i < p.Traits.Length ? p.Traits[i] : 0.5;
        }

        /// <summary>Adds the yearly pushes of each leader (and, with <paramref name="offices"/>, of the office holders) to the regions of their civ (indexed by (int)CoreVariable).</summary>
        public static void AddPushes(SimWorld w, DynastyConfig cfg, Dictionary<string, double[]> pushes, OfficeConfig? offices = null)
        {
            if (w.Leaders.Count == 0)
            {
                return;
            }

            var byCiv = new Dictionary<string, (double Stability, double Unrest, double Technology, double Trade, double Faith)>(StringComparer.Ordinal);
            foreach (var region in w.Regions.Values)
            {
                if (region.OwnerCivId == null)
                {
                    continue;
                }

                if (!byCiv.TryGetValue(region.OwnerCivId, out var effect))
                {
                    var leader = LeaderOf(w, region.OwnerCivId);
                    effect = leader == null
                        ? (0, 0, 0, 0, 0)
                        : (cfg.AdminStability * (PersonFactory.EffectiveAbility(leader, leader.Abilities.Administration, w.Year, cfg) - 0.5),
                            cfg.GreedUnrest * (Trait(leader, Greed) - 0.5) + cfg.CrueltyUnrest * (0.5 - Trait(leader, Fairness)),
                            cfg.LearningTech * (PersonFactory.EffectiveAbility(leader, leader.Abilities.Learning, w.Year, cfg) - 0.5), 0, 0);
                    if (offices != null)
                    {
                        var k = offices.PushScale;
                        var civId = region.OwnerCivId;
                        effect.Stability += k * cfg.AdminStability * Mean(w, civId, OfficeIds.Chancellor, p => p.Abilities.Administration, cfg);
                        effect.Trade += k * cfg.AdminStability * Mean(w, civId, OfficeIds.Treasurer, p => p.Abilities.Administration, cfg);
                        effect.Technology += k * cfg.LearningTech * Mean(w, civId, OfficeIds.Scholar, p => p.Abilities.Learning, cfg);
                        effect.Faith += k * cfg.AdminStability * Mean(w, civId, OfficeIds.Priest, p => Trait(p, Faith), cfg);
                    }

                    byCiv[region.OwnerCivId] = effect;
                }

                if (effect == (0, 0, 0, 0, 0))
                {
                    continue;
                }

                if (!pushes.TryGetValue(region.Id, out var push))
                {
                    push = new double[VariableCount];
                    pushes[region.Id] = push;
                }

                push[(int)CoreVariable.Stability] += effect.Stability;
                push[(int)CoreVariable.Unrest] += effect.Unrest;
                push[(int)CoreVariable.Technology] += effect.Technology;
                if (offices != null)
                {
                    push[(int)CoreVariable.Trade] += effect.Trade;
                    push[(int)CoreVariable.Faith] += effect.Faith;
                }
            }
        }

        /// <summary>Mean effective value minus 0.5 over the living holders of an office (0 when nobody holds it).</summary>
        private static double Mean(SimWorld w, string civId, string office, Func<Person, double> value, DynastyConfig cfg)
        {
            var holders = Living(w, civId, office);
            return holders.Count == 0 ? 0 : holders.Average(p => PersonFactory.EffectiveAbility(p, value(p), w.Year, cfg)) - 0.5;
        }

        private static List<Person> Living(SimWorld w, string civId, string office)
        {
            return OfficeEngine.Holders(w, civId, office).Where(p => p.DeathYear == null).ToList();
        }

        /// <summary>Army strength factor of the civ's leader, mixed with the generals' when it has any (a static path, so it uses the default settings).</summary>
        public static double StrengthFactor(SimWorld w, string civId)
        {
            if (w.Leaders.Count == 0)
            {
                return 1;
            }

            var cfg = DynastyEngine.Fixed;
            var leader = LeaderOf(w, civId);
            double LeaderOnly() => leader == null ? 1 : 1 + cfg.MilitaryStrength * (PersonFactory.EffectiveAbility(leader, leader.Abilities.Military, w.Year, cfg) - 0.5);
            if (w.Offices.Count == 0)
            {
                return LeaderOnly();
            }

            var generals = Living(w, civId, OfficeIds.General);
            if (generals.Count == 0)
            {
                return LeaderOnly();
            }

            var ruler = leader == null ? 0.5 : PersonFactory.EffectiveAbility(leader, leader.Abilities.Military, w.Year, cfg);
            var general = generals.Average(g => PersonFactory.EffectiveAbility(g, g.Abilities.Military, w.Year, cfg));
            var weight = OfficeEngine.Fixed.GeneralWeight;
            return 1 + cfg.MilitaryStrength * ((1 - weight) * ruler + weight * general - 0.5);
        }

        /// <summary>Diplomatic skill of the two leaders (a missing leader counts as average, a chancellor is averaged in) scales the chance of an alliance.</summary>
        public static double DiplomacyFactor(SimWorld w, string a, string b)
        {
            var la = LeaderOf(w, a);
            var lb = LeaderOf(w, b);
            if (la == null && lb == null)
            {
                return 1;
            }

            double Ability(Person p) => PersonFactory.EffectiveAbility(p, p.Abilities.Diplomacy, w.Year, DynastyEngine.Fixed);

            double Skill(string civId, Person? p)
            {
                var skill = p == null ? 0.5 : Ability(p);
                if (w.Offices.Count == 0)
                {
                    return skill;
                }

                var chancellors = Living(w, civId, OfficeIds.Chancellor);
                return chancellors.Count == 0 ? skill : (skill + Ability(chancellors[0])) / 2;
            }

            return 1 + DynastyEngine.Fixed.DiplomacyRate * ((Skill(a, la) + Skill(b, lb)) / 2 - 0.5);
        }
    }
}
