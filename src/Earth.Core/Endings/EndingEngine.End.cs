using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Civilization;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;
using Newtonsoft.Json;

namespace Earth.Core.Endings
{
    public static partial class EndingEngine
    {
        /// <summary>
        /// Ends a civ: archives it, clears its wars, leader and uprising, gives each cell to the living rail owner or to a
        /// fragment civ (design 5-6); an emergent civ's cells that no living rail civ takes are freed instead. Returns the civ.ended event, or null when a Dynastic end was averted by a regime change.
        /// </summary>
        public static CausalEvent? End(SimWorld world, SimOptions options, RailData rail, string civId, EndMode mode, bool enforced, IEnumerable<string> causeIds)
        {
            var civ = world.Civ(civId);
            if (civ == null)
            {
                return null;
            }

            var own = Own(world, civId);
            var successor = mode == EndMode.Dynastic ? FoundDynastic(world, options, rail, civ, own, causeIds) : null;
            if (mode == EndMode.Dynastic && successor == null)
            {
                Avert(world, options, civ, own, mode, causeIds);
                return null;
            }

            ClearLinks(world, options, civ);
            world.Civs.Remove(civId);
            world.EndedCivs[civId] = civ;
            world.EmergentEnds.Remove(civId);
            var emergent = FoundingEngine.IsEmergent(civId);

            var recipients = new SortedSet<string>(StringComparer.Ordinal);
            var orphans = new List<string>();
            foreach (var id in own)
            {
                var receiver = RailOwnership.HolderAt(world, rail, id) ?? RailOwnership.OwnerAt(rail, id, world.Year);
                if (receiver != null && receiver != civId && world.Civ(receiver) != null)
                {
                    world.OwnerOverrides.Remove(id);
                    world.Regions[id].OwnerCivId = receiver;
                    recipients.Add(receiver);
                }
                else if (emergent)
                {
                    world.Regions[id].OwnerCivId = null;
                }
                else
                {
                    orphans.Add(id);
                }
            }

            var groups = Group(options, orphans);
            var fragmentIds = new List<string>();
            foreach (var _ in groups)
            {
                fragmentIds.Add(NewSplitId(world, civId, fragmentIds));
            }

            var ev = TraitEngine.CivEvent(world, "civ.ended", civ, own);
            ev.TopInputs.Add(new CausalInput { Name = "mode:" + mode, Contribution = 1 });
            var causes = emergent ? options.EndingRules.EmergentCauses : RailOwnership.EndingOf(rail, civId)?.Causes ?? new List<EndCause>();
            foreach (var cause in causes)
            {
                ev.TopInputs.Add(new CausalInput { Name = "cause:" + cause, Contribution = 1 });
            }

            ev.TopInputs.Add(new CausalInput { Name = "enforced", Contribution = enforced ? 1 : 0 });
            foreach (var to in recipients.Concat(fragmentIds))
            {
                ev.TopInputs.Add(new CausalInput { Name = "to:" + to, Contribution = 1 });
            }

            ev.CauseIds.AddRange(causeIds);
            world.Causality.AppendNew("civ", ev);

            if (!world.Endings.TryGetValue(civId, out var ending))
            {
                ending = new CivEnding { CivId = civId, StartYear = world.Year };
                world.Endings[civId] = ending;
            }

            ending.Phase = EndingPhase.Ended;
            ending.EndedYear = world.Year;
            ending.Mode = mode;
            ending.CausalId = ev.Id;

            for (var i = 0; i < groups.Count; i++)
            {
                MakeFragment(world, options, rail, civ, fragmentIds[i], groups[i], ev);
            }

            return ev;
        }

        private static CivState Copy(CivState civ, string id)
        {
            var copy = JsonConvert.DeserializeObject<CivState>(JsonConvert.SerializeObject(civ))!;
            copy.Id = id;
            copy.Name = id;
            return copy;
        }

        /// <summary>Cells that touch each other form one group (ordinal order); without adjacency every cell is alone.</summary>
        private static List<List<string>> Group(SimOptions options, List<string> cells)
        {
            var groups = new List<List<string>>();
            var left = new SortedSet<string>(cells, StringComparer.Ordinal);
            while (left.Count > 0)
            {
                var start = left.Min!;
                var group = new List<string>();
                var queue = new Queue<string>();
                queue.Enqueue(start);
                left.Remove(start);
                while (queue.Count > 0)
                {
                    var id = queue.Dequeue();
                    group.Add(id);
                    if (options.Adjacency == null)
                    {
                        continue;
                    }

                    foreach (var n in options.Adjacency.NeighborsOf(id))
                    {
                        if (left.Remove(n))
                        {
                            queue.Enqueue(n);
                        }
                    }
                }

                group.Sort(StringComparer.Ordinal);
                groups.Add(group);
            }

            return groups;
        }

        private static void MakeFragment(SimWorld world, SimOptions options, RailData rail, CivState parent, string id, List<string> cells, CausalEvent ended)
        {
            var frag = Copy(parent, id);
            frag.PoliticalSystem.Legitimacy = options.EndingRules.FragmentLegitimacy;
            world.Civs[id] = frag;
            foreach (var cell in cells)
            {
                world.Regions[cell].OwnerCivId = id;
                world.OwnerOverrides[cell] = new OwnerOverride
                {
                    Kind = OverrideKind.Settlement,
                    RegionId = cell,
                    CivId = id,
                    RailOwnerId = RailOwnership.OwnerAt(rail, cell, world.Year) ?? "",
                    ConqueredYear = world.Year,
                    ConquestCausalId = ended.Id,
                };
            }

            var ev = TraitEngine.CivEvent(world, "civ.seceded", frag, cells);
            ev.CauseIds.Add(ended.Id);
            CivTags.Append(ev, parent.Id);
            world.Causality.AppendNew("civ", ev);
        }

        /// <summary>
        /// Founds the rail successor of the capital cell on the spot; the living successor when it already exists; null when
        /// there is none or its score is too low. The capital is the most populous cell the rail now gives to another civ, or
        /// the most populous cell if there is none (land a civ absorbed outside the rail must not hide its successor).
        /// </summary>
        private static CivState? FoundDynastic(SimWorld world, SimOptions options, RailData rail, CivState civ, List<string> own, IEnumerable<string> causeIds)
        {
            if (own.Count == 0)
            {
                return null;
            }

            var heirs = own.Where(id => (RailOwnership.OwnerAt(rail, id, world.Year) ?? civ.Id) != civ.Id).ToList();
            var capital = (heirs.Count > 0 ? heirs : own).Aggregate((best, id) => world.Regions[id].Population > world.Regions[best].Population ? id : best);
            var y = RailOwnership.OwnerAt(rail, capital, world.Year);
            if (y != null && y != civ.Id && world.Civ(y) != null)
            {
                return world.Civ(y);
            }

            // The ending civ's own decline wore the capital's stability down; the successor replaces it, so stability is left out (as in FoundingEngine.TickRail).
            var score = FoundingEngine.Score(world.Regions[capital], options.Founding, withStability: false);
            if (y == null || y == civ.Id || world.EndedCivs.ContainsKey(y) || FoundingEngine.IsBlocked(world, capital) || score < options.Founding.MinScore)
            {
                return null;
            }

            var ev = new CausalEvent { Kind = "civ.founded", Time = world.Year, RegionId = capital, SummaryKey = "civ.founded" };
            ev.TopInputs.Add(new CausalInput { Name = "score", Contribution = score });
            ev.TopInputs.Add(new CausalInput { Name = "dynastic", Contribution = 1 });
            ev.CauseIds.AddRange(causeIds);
            CivTags.Append(ev, y);
            world.Causality.AppendNew("founded", ev);

            var next = Copy(civ, y);
            next.PoliticalSystem.Legitimacy = options.TraitRules.NewRegimeLegitimacy;
            world.Civs[y] = next;
            return next;
        }

        /// <summary>A Dynastic end that found no successor: the regime changes instead and the civ lives on.</summary>
        private static void Avert(SimWorld world, SimOptions options, CivState civ, List<string> own, EndMode mode, IEnumerable<string> causeIds)
        {
            var form = TraitEngine.RandomForm(options.TraitRules, civ, world.Rng.Get("ending:regime:" + civ.Id));
            if (form != null)
            {
                TraitEngine.ChangeRegime(world, options, civ, own, form, null, null, new List<CausalInput>(), causeIds);
            }

            if (!world.Endings.TryGetValue(civ.Id, out var ending))
            {
                ending = new CivEnding { CivId = civ.Id, StartYear = world.Year };
                world.Endings[civ.Id] = ending;
            }

            ending.Phase = EndingPhase.Averted;
            ending.Mode = mode;
        }

        /// <summary>Drops what ties a civ that is ending to the living: its conquests, wars, leader and uprising. Relations stay.</summary>
        private static void ClearLinks(SimWorld world, SimOptions options, CivState civ)
        {
            var id = civ.Id;
            foreach (var key in world.OwnerOverrides.Where(p => p.Value.CivId == id).Select(p => p.Key).ToList())
            {
                world.OwnerOverrides.Remove(key);
            }

            foreach (var war in world.Wars.Values.ToList())
            {
                if (war.AttackerId == id || war.DefenderId == id)
                {
                    var other = war.AttackerId == id ? war.DefenderId : war.AttackerId;
                    TraitEngine.OnWarEnded(world, options.TraitRules, war, "Annexed", other, id);
                    if (world.Leaders.Count > 0)
                    {
                        Dynasties.DynastyEngine.OnWarEnded(world, other, id);
                    }

                    if (options.Policies)
                    {
                        Policies.PolicyEngine.OnWarEnded(world, war, id);
                    }

                    var ev = new CausalEvent { Kind = "war.ended", Time = world.Year, SummaryKey = "war.ended" };
                    ev.CauseIds.Add(war.Id);
                    ev.TopInputs.Add(new CausalInput { Name = "Annexed", Contribution = 1 });
                    CivTags.Append(ev, other, id);
                    WarEngine.AppendMembers(ev, war);
                    world.Causality.AppendNew("war.end", ev);
                    world.Wars.Remove(war.Id);
                }
                else
                {
                    war.AttackerSide.Remove(id);
                    war.DefenderSide.Remove(id);
                }
            }

            world.Leaders.Remove(id);
            world.Uprisings.Remove(id);
            world.OpenIdeologies.Remove(id);
            world.PolicyMemory.PeaceOwed.Remove(id);
            world.PolicyMemory.CrimeMarks.Remove(id);
            foreach (var key in world.PolicyMemory.OnSince.Keys.Where(k => k.StartsWith(id + "|", StringComparison.Ordinal)).ToList())
            {
                world.PolicyMemory.OnSince.Remove(key);
            }
        }
    }
}
