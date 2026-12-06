using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Engine;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Exploration
{
    /// <summary>
    /// Neighbouring regions that do not know each other yet may find each other. Whether a first meeting between two
    /// civilizations is friendly, wary or hostile is not decided beforehand: it is drawn when they meet.
    /// </summary>
    public static class ExplorationEngine
    {
        private const string Path = "ExplorationEngine";

        public static string Key(string regionA, string regionB)
        {
            return string.CompareOrdinal(regionA, regionB) <= 0 ? regionA + "|" + regionB : regionB + "|" + regionA;
        }

        public static bool InContact(SimWorld world, string regionA, string regionB)
        {
            return world.Contacts.ContainsKey(Key(regionA, regionB));
        }

        /// <summary>Starts the world with the given contacts (idempotent). Both regions must exist.</summary>
        public static void SeedInitial(SimWorld world, IEnumerable<(string, string)> pairs)
        {
            foreach (var (a, b) in pairs)
            {
                if (world.Region(a) == null || world.Region(b) == null)
                {
                    throw new ContractException(Path, "initial contact names unknown region '" + (world.Region(a) == null ? a : b) + "'");
                }

                var key = Key(a, b);
                if (a == b || world.Contacts.ContainsKey(key))
                {
                    continue;
                }

                var ordered = string.CompareOrdinal(a, b) <= 0;
                world.Contacts[key] = new Contact { RegionA = ordered ? a : b, RegionB = ordered ? b : a, Year = world.Year };
            }
        }

        /// <summary>One tick of exploration. Returns the contacts found this tick.</summary>
        public static List<Contact> Tick(SimWorld world, SimOptions options, double years)
        {
            var found = new List<Contact>();
            var adjacency = options.Adjacency;
            if (adjacency == null || years <= 0)
            {
                return found;
            }

            var cfg = options.Exploration;
            foreach (var region in world.Regions.Values)
            {
                foreach (var other in adjacency.NeighborsOf(region.Id))
                {
                    if (string.CompareOrdinal(region.Id, other) >= 0 || world.Region(other) == null)
                    {
                        continue;
                    }

                    var key = Key(region.Id, other);
                    if (world.Contacts.ContainsKey(key))
                    {
                        continue;
                    }

                    var u = world.Rng.Get("explore:" + key).NextDouble();
                    var otherRegion = world.Regions[other];
                    var explorer = otherRegion.Population > region.Population ? otherRegion : region;
                    if (explorer.Population < cfg.MinPopulation)
                    {
                        continue;
                    }

                    if (u >= 1 - Math.Exp(-cfg.RatePerYear * years * Drive(explorer, cfg) * ClimateEngine.ExploreFactor(explorer, options.ClimateRules, options.Climate)
                        * Civilization.TraitEngine.ExploreFactor(explorer.OwnerCivId == null ? null : world.Civ(explorer.OwnerCivId), options.TraitRules)))
                    {
                        continue;
                    }

                    var target = explorer == region ? otherRegion : region;
                    found.Add(Discover(world, cfg, explorer, target));
                }
            }

            return found;
        }

        private static double Drive(RegionState explorer, ExplorationConfig cfg)
        {
            var tech = WarEngine.Var(explorer, CoreVariable.Technology);
            var scarcity = Math.Max(0, 0.5 - WarEngine.Var(explorer, CoreVariable.Food)) * 2;
            return Math.Max(0, 1 + cfg.TechWeight * (tech - 0.5) + cfg.PressureWeight * scarcity);
        }

        private static Contact Discover(SimWorld world, ExplorationConfig cfg, RegionState explorer, RegionState target)
        {
            var ev = new CausalEvent { Kind = "explore.discovered", Time = world.Year, RegionId = explorer.Id, SummaryKey = "explore.discovered" };
            world.Causality.AppendNew("explore", ev);
            var key = Key(explorer.Id, target.Id);
            var ordered = string.CompareOrdinal(explorer.Id, target.Id) <= 0;
            var contact = new Contact
            {
                RegionA = ordered ? explorer.Id : target.Id,
                RegionB = ordered ? target.Id : explorer.Id,
                Year = world.Year,
                CausalId = ev.Id,
            };

            var a = explorer.OwnerCivId;
            var b = target.OwnerCivId;
            var firstMeeting = a != null && b != null && a != b && !world.Relations.ContainsKey(PairKey.Of(a, b)) && !CivsInContact(world, a, b);
            world.Contacts[key] = contact;
            if (firstMeeting)
            {
                FirstContact(world, cfg, a!, b!, ev.Id);
            }

            return contact;
        }

        private static bool CivsInContact(SimWorld world, string civA, string civB)
        {
            foreach (var c in world.Contacts.Values)
            {
                var x = world.Region(c.RegionA)?.OwnerCivId;
                var y = world.Region(c.RegionB)?.OwnerCivId;
                if ((x == civA && y == civB) || (x == civB && y == civA))
                {
                    return true;
                }
            }

            return false;
        }

        private static void FirstContact(SimWorld world, ExplorationConfig cfg, string explorerCiv, string otherCiv, string discoveredId)
        {
            var cultureA = world.Civ(explorerCiv)?.Culture ?? "";
            var cultureB = world.Civ(otherCiv)?.Culture ?? "";
            var culture = cultureA.Length > 0 && cultureB.Length > 0 && cultureA != cultureB ? 1.0 : 0.0;
            var faith = Math.Abs(MeanOf(world, explorerCiv, CoreVariable.Faith) - MeanOf(world, otherCiv, CoreVariable.Faith));
            var sa = WarEngine.Strength(world, explorerCiv);
            var sb = WarEngine.Strength(world, otherCiv);
            var fear = sa > 0 && sb > 0 ? Math.Min(1, Math.Abs(Math.Log(sa / sb))) : 0;

            var roll = world.Rng.Get("firstcontact:" + PairKey.Of(explorerCiv, otherCiv)).NextDouble();
            var penalty = cfg.CultureWeight * culture + cfg.FaithWeight * faith + cfg.FearWeight * fear;
            var x = roll + (cfg.FriendlyBase - 0.5) - penalty;

            var ev = new CausalEvent { Kind = "explore.firstcontact", Time = world.Year, SummaryKey = "explore.firstcontact" };
            ev.CauseIds.Add(discoveredId);
            ev.TopInputs.Add(new CausalInput { Name = "culture", Contribution = -cfg.CultureWeight * culture });
            ev.TopInputs.Add(new CausalInput { Name = "faith", Contribution = -cfg.FaithWeight * faith });
            ev.TopInputs.Add(new CausalInput { Name = "fear", Contribution = -cfg.FearWeight * fear });
            ev.TopInputs.Add(new CausalInput { Name = "roll", Contribution = roll - 0.5 });
            CivTags.Append(ev, explorerCiv, otherCiv);
            world.Causality.AppendNew("firstcontact", ev);

            if (x > 0.5 + cfg.WaryBand)
            {
                DiplomacyEngine.Record(world, explorerCiv, otherCiv, RelationEventKind.Aid, cfg.FriendlyAidMagnitude, new[] { ev.Id });
            }
            else if (x < 0.5 - cfg.WaryBand)
            {
                DiplomacyEngine.Record(world, explorerCiv, otherCiv, RelationEventKind.Insult, cfg.HostileInsultMagnitude, new[] { ev.Id });
            }
        }

        private static double MeanOf(SimWorld world, string civ, CoreVariable v)
        {
            double sum = 0;
            var n = 0;
            foreach (var r in world.Regions.Values)
            {
                if (r.OwnerCivId == civ)
                {
                    sum += WarEngine.Var(r, v);
                    n++;
                }
            }

            return n == 0 ? 0.5 : sum / n;
        }
    }
}
