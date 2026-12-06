using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Dynasties;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Uprisings
{
    /// <summary>
    /// Regime change as a multi-year uprising (plan 4e-4a): it starts in the angriest regions, its strength rises and falls each year,
    /// and it ends in victory (the regime falls toward the rebels' ideas), defeat (the leader is executed) or fades. A revolution — a victory
    /// that changes the official ideology — makes uprisings likelier in the civs it reaches.
    /// </summary>
    public static class UprisingEngine
    {
        /// <summary>Drops uprisings of civs that are gone and waves that have ended.</summary>
        public static void Prune(SimWorld w)
        {
            if (w.Uprisings.Count == 0 && w.RevolutionWaves.Count == 0)
            {
                return;
            }

            foreach (var id in w.Uprisings.Keys.ToList())
            {
                if (!w.Civs.TryGetValue(id, out var civ) || !TraitEngine.Has(civ))
                {
                    w.Uprisings.Remove(id);
                }
            }

            w.RevolutionWaves.RemoveAll(x => x.EndYear < w.Year);
        }

        /// <summary>Plays one tick of the civ's uprising, or rolls for a new one.</summary>
        public static void Step(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, double unrest, double years)
        {
            if (w.Uprisings.TryGetValue(civ.Id, out var running))
            {
                Progress(w, o, civ, own, running, years);
                return;
            }

            if (own.Count == 0)
            {
                return;
            }

            var cfg = o.UprisingRules;
            var pol = civ.PoliticalSystem;
            var basePressure = Clamp01(2 * (unrest - 0.5)) * Clamp01(2 * (0.5 - pol.Legitimacy));
            var wavePressure = WavePressure(w, o, civ, own, unrest, out var wave);
            var pressure = basePressure + wavePressure;
            if (pressure <= 0 || w.Rng.Get(Key(civ)).NextDouble() >= StartProbability(cfg, pressure, pol.Participation, years))
            {
                return;
            }

            var byWave = wave != null && wavePressure > basePressure ? wave : null;
            var causes = new List<string>();
            if (byWave != null)
            {
                causes.Add(byWave.EventId);
            }

            causes.AddRange(TraitEngine.RecentDroughts(w, o.TraitRules, own));
            Start(w, o, civ, own, cfg.StartStrength, byWave, causes, pressure, wavePressure);
        }

        /// <summary>Chance that an uprising starts within <paramref name="years"/>; democracies (high participation) rise less.</summary>
        public static double StartProbability(UprisingConfig cfg, double pressure, double participation, double years)
        {
            return 1 - Math.Exp(-cfg.StartRate * pressure * Math.Max(0, cfg.DemocracyBase - participation) * years);
        }

        internal static void Start(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, double strength, RevolutionWave? wave,
            IEnumerable<string> causeIds, double pressure, double wavePressure)
        {
            var mean = WarEngine.Average(w, own, CoreVariable.Unrest);
            var seat = own.Where(id => WarEngine.Var(w.Regions[id], CoreVariable.Unrest) >= mean).OrderBy(id => id, StringComparer.Ordinal).ToList();
            if (seat.Count == 0)
            {
                seat.Add(own.OrderByDescending(id => WarEngine.Var(w.Regions[id], CoreVariable.Unrest)).ThenBy(id => id, StringComparer.Ordinal).First());
            }

            var def = wave == null ? null : o.IdeologyRules.Catalog.ById(wave.IdeologyId);
            if (def != null)
            {
                foreach (var id in seat)
                {
                    Pull(w.Regions[id], def, o.UprisingRules.WaveLeaning);
                }
            }

            var leader = o.Dynasties ? PickLeader(w, o, civ, w.Year) : null;
            var ev = TraitEngine.CivEvent(w, "civ.uprising", civ, seat);
            ev.TopInputs.Add(new CausalInput { Name = "pressure", Contribution = pressure });
            ev.TopInputs.Add(new CausalInput { Name = "wave", Contribution = wavePressure });
            if (leader != null)
            {
                ev.PersonIds.Add(leader.Id);
            }

            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("civ", ev);

            var u = new Uprising
            {
                CivId = civ.Id, StartEventId = ev.Id, StartYear = w.Year, SeatRegionIds = seat, LeaderId = leader?.Id,
                Strength = strength, WaveEventId = wave?.EventId,
            };
            w.Uprisings[civ.Id] = u;
        }

        private static void Pull(RegionState region, IdeologyDef def, double step)
        {
            if (region.Leanings.Length == 0)
            {
                return;
            }

            for (var i = 0; i < IdeologyAxes.Names.Length; i++)
            {
                if (def.Shape.TryGetValue(IdeologyAxes.Names[i], out var target))
                {
                    region.Leanings[i] = Clamp01(region.Leanings[i] + step * (target - region.Leanings[i]));
                }
            }
        }

        private static void Progress(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, Uprising u, double years)
        {
            var cfg = o.UprisingRules;
            u.SeatRegionIds.RemoveAll(id => w.Region(id)?.OwnerCivId != civ.Id);
            if (u.SeatRegionIds.Count == 0)
            {
                End(w, civ, u, "faded");
                return;
            }

            if (o.Dynasties && (u.LeaderId == null || !w.People.TryGetValue(u.LeaderId, out var current) || !Alive(current) || !current.Active
                || current.CivId != civ.Id || (w.Leaders.TryGetValue(civ.Id, out var ruler) && ruler.PersonId == current.Id)))
            {
                u.LeaderId = PickLeader(w, o, civ, w.Year)?.Id;
            }

            var pol = civ.PoliticalSystem;
            var support = WarEngine.Average(w, u.SeatRegionIds, CoreVariable.Unrest);
            if (o.Ideology)
            {
                support += cfg.IdeaWeight * IdeologyEngine.Mismatch(w, o, civ, IdeologyEngine.RegionAverage(w, u.SeatRegionIds));
            }

            var hold = (pol.Legitimacy + civ.Military.Professionalism) / 2;
            u.Strength += cfg.Momentum * (support - hold) * years + cfg.Noise * Math.Sqrt(years) * Gaussian(w.Rng.Get(Key(civ)));
            pol.Legitimacy = Clamp01(pol.Legitimacy - cfg.LegitimacyDrain * years);
            if (u.Strength >= 1)
            {
                Succeed(w, o, civ, own, u);
            }
            else if (u.Strength <= 0)
            {
                Crush(w, o, civ, u);
            }
            else if (w.Year - u.StartYear >= cfg.MaxYears)
            {
                End(w, civ, u, "faded");
            }
        }

        private static CausalEvent End(SimWorld w, CivState civ, Uprising u, string outcome)
        {
            var ev = TraitEngine.CivEvent(w, "civ.uprising_end", civ, u.SeatRegionIds);
            ev.TopInputs.Add(new CausalInput { Name = "outcome:" + outcome, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "strength", Contribution = u.Strength });
            ev.CauseIds.Add(u.StartEventId);
            w.Causality.AppendNew("civ", ev);
            w.Uprisings.Remove(civ.Id);
            return ev;
        }

        private static void Crush(SimWorld w, SimOptions o, CivState civ, Uprising u)
        {
            var cfg = o.UprisingRules;
            var ev = End(w, civ, u, "crushed");
            if (u.LeaderId != null && w.People.TryGetValue(u.LeaderId, out var rebel) && Alive(rebel))
            {
                var ruler = w.Leaders.TryGetValue(civ.Id, out var rec) && w.People.TryGetValue(rec.PersonId, out var lp) ? lp : null;
                var death = DynastyEngine.Kill(w, rebel, w.Year, "execution", new[] { ev.Id });
                Bonds.BondEngine.OnKilled(w, o, ruler, rebel, death.Id);
            }

            civ.PoliticalSystem.Legitimacy = Clamp01(civ.PoliticalSystem.Legitimacy + cfg.CrushLegitimacy);
            var pressures = new List<Pressure>();
            foreach (var id in u.SeatRegionIds)
            {
                pressures.Add(new Pressure { Variable = CoreVariable.Unrest, RegionId = id, Delta = -cfg.CrushUnrest });
                pressures.Add(new Pressure { Variable = CoreVariable.Stability, RegionId = id, Delta = -cfg.CrushStability });
            }

            Engine.PressureApplier.Apply(w, pressures, o.Layers);
        }

        /// <summary>The rebels win: the regime falls toward their ideas, their leader takes power; a changed official ideology starts a wave.</summary>
        private static void Succeed(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, Uprising u)
        {
            var basis = o.Ideology ? IdeologyEngine.RegionAverage(w, u.SeatRegionIds) : null;
            var next = basis != null ? FormFor(o.TraitRules, civ, basis) : TraitEngine.RandomForm(o.TraitRules, civ, w.Rng.Get(Key(civ)));
            if (next == null)
            {
                End(w, civ, u, "faded");
                return;
            }

            var before = o.Ideology ? IdeologyEngine.OfficialOf(o.IdeologyRules, civ) : null;
            var rebel = u.LeaderId != null && w.People.TryGetValue(u.LeaderId, out var p) && Alive(p) ? p : null;
            var inputs = new List<CausalInput> { new CausalInput { Name = "uprising", Contribution = u.Strength } };
            var ev = TraitEngine.ChangeRegime(w, o, civ, own, next, basis, rebel, inputs, new[] { u.StartEventId });
            End(w, civ, u, "success");

            var after = o.Ideology ? IdeologyEngine.OfficialOf(o.IdeologyRules, civ) : null;
            if (after != null && after.Id != before?.Id)
            {
                w.RevolutionWaves.Add(new RevolutionWave
                {
                    SourceCivId = civ.Id, EventId = ev.Id, IdeologyId = after.Id, EndYear = w.Year + o.UprisingRules.WaveYears,
                });
            }
        }

        /// <summary>Another form of the stage whose centralization and participation are closest to the leanings (ties: revolution weight, then id).</summary>
        public static PoliticalForm? FormFor(TraitConfig cfg, CivState civ, double[] basis)
        {
            return cfg.Forms.PoliticalAt(civ.Stage).Where(f => f.Id != civ.PoliticalSystem.Form)
                .OrderBy(f => Math.Abs(f.Centralization - basis[IdeologyAxes.CentralizationIndex]) + Math.Abs(f.Participation - basis[IdeologyAxes.ParticipationIndex]))
                .ThenByDescending(f => f.RevolutionWeight).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        }

        /// <summary>The most ambitious, famous and (with ideology) disaffected active adult of the civ who is not its leader.</summary>
        public static Person? PickLeader(SimWorld w, SimOptions o, CivState civ, double now)
        {
            var leaderId = w.Leaders.TryGetValue(civ.Id, out var rec) ? rec.PersonId : null;
            Person? best = null;
            var bestScore = double.NegativeInfinity;
            foreach (var p in w.Living.Values)
            {
                if (p.CivId != civ.Id || !p.Active || p.Id == leaderId || Age(p, now) < o.DynastyRules.MinorAge)
                {
                    continue;
                }

                var score = p.Ambition * (0.5 + p.Fame);
                var leanings = o.Ideology ? IdeologyEngine.LeaningsOf(p) : null;
                if (leanings != null)
                {
                    score *= 1 + o.IdeologyRules.PlotterDistance * IdeologyEngine.Mismatch(w, o, civ, leanings);
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return best;
        }

        /// <summary>
        /// Extra start pressure from revolutions that reach the civ (a neighbour or a trade partner of the revolution), scaled by literacy and by how
        /// close the civ's people already are to the revolution's ideology. <paramref name="wave"/> is the strongest wave (ties: event id).
        /// </summary>
        public static double WavePressure(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, double unrest, out RevolutionWave? wave)
        {
            wave = null;
            if (!o.Ideology || w.RevolutionWaves.Count == 0 || own.Count == 0 || unrest <= o.UprisingRules.WaveUnrestFloor)
            {
                return 0;
            }

            var cfg = o.UprisingRules;
            var adjacency = o.EffectiveAdjacency(w);
            var leanings = IdeologyEngine.RegionAverage(w, own);
            var best = 0.0;
            foreach (var x in w.RevolutionWaves.OrderBy(x => x.EventId, StringComparer.Ordinal))
            {
                var def = o.IdeologyRules.Catalog.ById(x.IdeologyId);
                if (x.SourceCivId == civ.Id || def == null
                    || !(w.TradeRoutes.ContainsKey(PairKey.Of(civ.Id, x.SourceCivId)) || (adjacency != null && adjacency.CivsTouch(w, civ.Id, x.SourceCivId))))
                {
                    continue;
                }

                var distance = IdeologyCatalog.Distance(def, leanings);
                var strength = distance == null ? 0 : (0.5 + 0.5 * civ.Society.Literacy) * Math.Max(0, 1 - distance.Value / cfg.WaveReach);
                if (strength > best)
                {
                    best = strength;
                    wave = x;
                }
            }

            return cfg.WavePressure * best * Clamp01(2 * (unrest - cfg.WaveUnrestFloor));
        }

        /// <summary>Checks a rebellion_coup aimed at a civ before anything changes.</summary>
        public static void Validate(SimWorld w, Intervention i)
        {
            var civ = i.TargetId == null ? null : w.Civ(i.TargetId);
            if (civ == null || !TraitEngine.Has(civ) || new OwnerIndex(w).RegionsOf(civ.Id).Count == 0)
            {
                throw new Earth.Contracts.ContractException("UprisingEngine", "rebellion_coup needs a civilization with traits and land, got '" + i.TargetId + "'");
            }
        }

        /// <summary>rebellion_coup: strengthens the civ's uprising, or starts one at once (no roll).</summary>
        public static void Incite(SimWorld w, SimOptions o, Intervention i, string causeId)
        {
            var civ = w.Civ(i.TargetId!)!;
            var add = o.UprisingRules.InterventionStrength * i.Strength;
            if (w.Uprisings.TryGetValue(civ.Id, out var u))
            {
                u.Strength += add;
                return;
            }

            Start(w, o, civ, new OwnerIndex(w).RegionsOf(civ.Id), o.UprisingRules.StartStrength + add, null, new[] { causeId }, 0, 0);
        }

        /// <summary>Yearly costs of the fighting in the regions that rose.</summary>
        public static void AddPushes(SimWorld w, UprisingConfig cfg, Dictionary<string, double[]> pushes)
        {
            foreach (var u in w.Uprisings.Values)
            {
                foreach (var id in u.SeatRegionIds)
                {
                    var push = Policies.PolicyEffects.PushFor(pushes, id);
                    push[(int)CoreVariable.Stability] -= cfg.CostStability;
                    push[(int)CoreVariable.Food] -= cfg.CostFood;
                    push[(int)CoreVariable.Trade] -= cfg.CostTrade;
                }
            }
        }

        private static string Key(CivState civ) => "uprising:" + civ.Id;
    }
}
