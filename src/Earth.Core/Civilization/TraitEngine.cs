using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.Social;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Civilization
{
    /// <summary>
    /// Civilization traits (plan 4f-3b): start values for civs without a form, drift toward what the stage and form
    /// expect, natural form shifts when the stage changes, fading memories, regime change. Only civs with a political
    /// form are touched; forms are only filled in when SimOptions.Traits is on.
    /// </summary>
    public static partial class TraitEngine
    {
        /// <summary>Default rules used by static paths that have no options (strength, war score).</summary>
        public static readonly TraitConfig Fixed = new TraitConfig();

        public static bool Has(CivState? civ)
        {
            return civ != null && civ.PoliticalSystem.Form.Length > 0;
        }

        public static void Tick(SimWorld world, SimOptions options, double years)
        {
            if (years <= 0)
            {
                return;
            }

            if (!options.Traits && !world.Civs.Values.Any(Has))
            {
                return;
            }

            var cfg = options.TraitRules;
            var owners = new OwnerIndex(world);
            if (options.Uprisings)
            {
                Uprisings.UprisingEngine.Prune(world);
            }

            foreach (var civ in world.Civs.Values)
            {
                if (!Has(civ))
                {
                    if (!options.Traits)
                    {
                        continue;
                    }

                    Initialize(world, cfg, civ);
                }

                var own = owners.RegionsOf(civ.Id);
                var unrest = WarEngine.Average(world, own, CoreVariable.Unrest);
                var trade = WarEngine.Average(world, own, CoreVariable.Trade);
                var good = (WarEngine.Average(world, own, CoreVariable.Food) + WarEngine.Average(world, own, CoreVariable.Stability) + trade) / 3;
                Shift(world, cfg, civ, own);
                var ideo = options.Ideology ? Ideology.IdeologyEngine.Targets(world, options, civ, own, trade, WarEngine.Average(world, own, CoreVariable.FoodPrice)) : null;
                Drift(world, cfg, civ, unrest, trade, years, ideo);
                Remember(cfg, civ, good, years);
                if (options.Uprisings)
                {
                    Uprisings.UprisingEngine.Step(world, options, civ, own, unrest, years);
                }
                else
                {
                    RegimeChange(world, options, civ, own, unrest, years);
                }
            }
        }

        public static void Initialize(SimWorld world, TraitConfig cfg, CivState civ)
        {
            double U(string name) => ResidentTraits.Unit("civtrait:" + world.Seed + ":" + civ.Id + ":" + name);
            double Around(double v, double spread, string name) => Clamp01(v + (U(name) * 2 - 1) * spread);

            var pol = Pick(cfg.Forms.PoliticalAt(civ.Stage), U("political"));
            civ.PoliticalSystem.Form = pol.Id;
            civ.PoliticalSystem.Centralization = Around(pol.Centralization, cfg.FormSpread, "centralization");
            civ.PoliticalSystem.Participation = Around(pol.Participation, cfg.FormSpread, "participation");
            civ.PoliticalSystem.Legitimacy = cfg.InitialLegitimacy;

            var mil = Pick(cfg.Forms.MilitaryAt(civ.Stage), U("military"));
            civ.Military.Form = mil.Id;
            civ.Military.Professionalism = Around(mil.Professionalism, cfg.FormSpread, "professionalism");
            civ.Military.Mobilization = Around(mil.Mobilization, cfg.FormSpread, "mobilization");

            var t = cfg.StageTargets[(int)civ.Stage];
            civ.Society.Hierarchy = Around(t.Hierarchy, cfg.SocietySpread, "hierarchy");
            civ.Society.RuleOfLaw = Around(t.RuleOfLaw, cfg.SocietySpread, "ruleoflaw");
            civ.Society.Tolerance = Around(t.Tolerance, cfg.SocietySpread, "tolerance");
            civ.Economy.Agrarian = Around(t.Agrarian, cfg.SocietySpread, "agrarian");
            civ.Economy.Commerce = Around(t.Commerce, cfg.SocietySpread, "commerce");
            civ.Economy.Industry = Around(t.Industry, cfg.SocietySpread, "industry");
            Normalize(civ.Economy);

            civ.Outlook.Expansionism = Around(0.5, cfg.OutlookSpread, "expansionism");
            civ.Outlook.Openness = Around(0.5, cfg.OutlookSpread, "openness");
            civ.Memory = new CivMemory();
        }

        /// <summary>When the stage no longer offers the current form, move to the nearest form it does offer.</summary>
        private static void Shift(SimWorld world, TraitConfig cfg, CivState civ, IReadOnlyList<string> own)
        {
            var p = civ.PoliticalSystem;
            var political = cfg.Forms.PoliticalAt(civ.Stage);
            var polShift = political.All(f => f.Id != p.Form);
            if (polShift)
            {
                p.Form = Nearest(political, f => Sq(f.Centralization - p.Centralization) + Sq(f.Participation - p.Participation)).Id;
            }

            var m = civ.Military;
            var military = cfg.Forms.MilitaryAt(civ.Stage);
            var milShift = military.All(f => f.Id != m.Form);
            if (milShift)
            {
                m.Form = Nearest(military, f => Sq(f.Professionalism - m.Professionalism) + Sq(f.Mobilization - m.Mobilization)).Id;
            }

            if (!polShift && !milShift)
            {
                return;
            }

            var ev = CivEvent(world, "civ.form_shift", civ, own);
            if (polShift)
            {
                ev.TopInputs.Add(new CausalInput { Name = "political", Contribution = 1 });
            }

            if (milShift)
            {
                ev.TopInputs.Add(new CausalInput { Name = "military", Contribution = 1 });
            }

            var stage = LatestOf(world, "civ.stage", civ.Id);
            if (stage != null)
            {
                ev.CauseIds.Add(stage);
            }

            world.Causality.AppendNew("civ", ev);
        }

        private static void Drift(SimWorld world, TraitConfig cfg, CivState civ, double unrest, double trade, double years, Ideology.IdeologyTargets? ideo)
        {
            var k = Math.Min(1, cfg.DriftPerYear * years);
            var ko = Math.Min(1, cfg.OutlookDriftPerYear * years);
            double Toward(double x, double target, double f) => Clamp01(x + f * (target - x));
            bool Field(string field, out double v)
            {
                v = 0;
                return ideo != null && ideo.Fields.TryGetValue(field, out v);
            }

            double Official(string field, double fallback) => Field(field, out var v) ? v : fallback;
            double Mixed(string field, double form) => Field(field, out var v) ? (form + v) / 2 : form;

            var p = civ.PoliticalSystem;
            var pol = cfg.Forms.PoliticalById(p.Form)!;
            p.Centralization = Toward(p.Centralization, Mixed("centralization", pol.Centralization), k);
            p.Participation = Toward(p.Participation, Mixed("participation", pol.Participation), k);
            var legitimacy = Clamp01(0.5 + cfg.LegitimacyProsperity * civ.Memory.Prosperity - cfg.LegitimacyUnrest * Math.Max(0, unrest - 0.5) * 2 - (ideo?.LegitimacyCut ?? 0));
            p.Legitimacy = Toward(p.Legitimacy, legitimacy, k);

            var m = civ.Military;
            var mil = cfg.Forms.MilitaryById(m.Form)!;
            var atWar = world.Wars.Values.Any(w => w.AttackerSide.Contains(civ.Id) || w.DefenderSide.Contains(civ.Id));
            m.Professionalism = Toward(m.Professionalism, mil.Professionalism, k);
            m.Mobilization = Toward(m.Mobilization, Clamp01(mil.Mobilization + (atWar ? cfg.WarMobilization : 0)), k);

            var t = cfg.StageTargets[(int)civ.Stage];
            civ.Society.Hierarchy = Toward(civ.Society.Hierarchy, Official("hierarchy", t.Hierarchy), k);
            civ.Society.RuleOfLaw = Toward(civ.Society.RuleOfLaw, Official("ruleOfLaw", t.RuleOfLaw), k);
            civ.Society.Tolerance = Toward(civ.Society.Tolerance, Official("tolerance", t.Tolerance), k);

            var shift = cfg.CommerceTrade * (trade - 0.5);
            var e = civ.Economy;
            e.Agrarian = Toward(e.Agrarian, Clamp01(Official("agrarian", t.Agrarian) - shift), k);
            e.Commerce = Toward(e.Commerce, Clamp01(Official("commerce", t.Commerce) + shift), k);
            e.Industry = Toward(e.Industry, Official("industry", t.Industry), k);
            Normalize(e);
            if (ideo != null)
            {
                e.StateControl = Toward(e.StateControl, ideo.Fields["stateControl"], k);
            }

            civ.Outlook.Expansionism = Toward(civ.Outlook.Expansionism, Official("expansionism", 0.5), ko);
            civ.Outlook.Openness = Toward(civ.Outlook.Openness, Official("openness", 0.5), ko);
        }

        private static void Remember(TraitConfig cfg, CivState civ, double good, double years)
        {
            var fade = Math.Pow(0.5, years / cfg.MemoryHalfLifeYears);
            var mem = civ.Memory;
            mem.WarTrauma *= fade;
            mem.Humiliation *= fade;
            mem.Prosperity = Clamp01(mem.Prosperity * fade + cfg.ProsperityGain * Math.Max(0, good - 0.55) / 0.45 * years);
        }

        /// <summary>Low legitimacy together with high unrest can overturn the regime: a different form of the same stage.</summary>
        private static void RegimeChange(SimWorld world, SimOptions options, CivState civ, IReadOnlyList<string> own, double unrest, double years)
        {
            var cfg = options.TraitRules;
            var p = civ.PoliticalSystem;
            var pressure = Clamp01(2 * (unrest - 0.5)) * Clamp01(2 * (0.5 - p.Legitimacy));
            if (own.Count == 0 || pressure <= 0)
            {
                return;
            }

            var rng = world.Rng.Get("regime:" + civ.Id);
            if (rng.NextDouble() >= 1 - Math.Exp(-cfg.RegimeChangeRatePerYear * pressure * years))
            {
                return;
            }

            var next = RandomForm(cfg, civ, rng);
            if (next == null)
            {
                return;
            }

            var inputs = new List<CausalInput>
            {
                new CausalInput { Name = "unrest", Contribution = unrest },
                new CausalInput { Name = "legitimacy", Contribution = p.Legitimacy },
            };
            ChangeRegime(world, options, civ, own, next, null, null, inputs, RecentDroughts(world, cfg, own));
        }

        /// <summary>Another form of the civ's stage, drawn by revolution weight; null when no form has weight.</summary>
        internal static PoliticalForm? RandomForm(TraitConfig cfg, CivState civ, Rng.RngStream rng)
        {
            var candidates = cfg.Forms.PoliticalAt(civ.Stage).Where(f => f.Id != civ.PoliticalSystem.Form).ToList();
            var total = candidates.Sum(f => f.RevolutionWeight);
            if (total <= 0)
            {
                return null;
            }

            var pick = rng.NextDouble() * total;
            var next = candidates[candidates.Count - 1];
            foreach (var f in candidates)
            {
                pick -= f.RevolutionWeight;
                if (pick < 0)
                {
                    next = f;
                    break;
                }
            }

            return next;
        }

        /// <summary>
        /// The regime falls: the form becomes <paramref name="next"/>, the official ideologies are reclassified from <paramref name="basis"/>
        /// (the civ's regions on average when null), legitimacy resets, and with dynasties <paramref name="rebel"/> (or a new man) takes power.
        /// </summary>
        internal static CausalEvent ChangeRegime(SimWorld world, SimOptions options, CivState civ, IReadOnlyList<string> own, PoliticalForm next,
            double[]? basis, Person? rebel, IReadOnlyList<CausalInput> inputs, IEnumerable<string> causeIds)
        {
            var cfg = options.TraitRules;
            var p = civ.PoliticalSystem;
            var ev = CivEvent(world, "civ.regime_change", civ, own);
            ev.TopInputs.AddRange(inputs);
            ev.TopInputs.Add(new CausalInput { Name = "from:" + p.Form, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "to:" + next.Id, Contribution = 1 });
            ev.CauseIds.AddRange(causeIds);
            world.Causality.AppendNew("civ", ev);

            var oldForm = p.Form;
            p.Form = next.Id;
            if (options.Ideology)
            {
                Ideology.IdeologyEngine.Reclassify(world, options.IdeologyRules, civ, own, basis ?? Ideology.IdeologyEngine.RegionAverage(world, own), ev.Id);
            }

            p.Legitimacy = cfg.NewRegimeLegitimacy;
            Policies.PolicyEngine.Unlock(world, civ, "regime");
            if (options.Dynasties)
            {
                Dynasties.DynastyEngine.OnRegimeChange(world, options, civ, oldForm, ev.Id, rebel);
            }

            var pressures = new List<Pressure>();
            foreach (var id in own)
            {
                pressures.Add(new Pressure { Variable = CoreVariable.Unrest, RegionId = id, Delta = cfg.RegimeUnrest });
                pressures.Add(new Pressure { Variable = CoreVariable.Stability, RegionId = id, Delta = cfg.RegimeStability });
            }

            Engine.PressureApplier.Apply(world, pressures, options.Layers);
            return ev;
        }

        internal static List<string> RecentDroughts(SimWorld world, TraitConfig cfg, IReadOnlyList<string> own)
        {
            var ids = new HashSet<string>(own, StringComparer.Ordinal);
            var found = new List<string>();
            var all = world.Causality.All;
            for (var i = all.Count - 1; i >= 0 && found.Count < 3; i--)
            {
                var e = all[i];
                if (e.Time < world.Year - cfg.RegimeCauseYears)
                {
                    break;
                }

                if (e.Kind == "nature.drought" && e.RegionId != null && ids.Contains(e.RegionId))
                {
                    found.Add(e.Id);
                }
            }

            return found;
        }

        /// <summary>A war ended: the loser is humiliated and loses legitimacy, the winner gains; heavy losses leave trauma.</summary>
        public static void OnWarEnded(SimWorld world, TraitConfig cfg, War war, string outcome, string? winner, string? loser)
        {
            void Trauma(string id)
            {
                var civ = world.Civ(id);
                var start = id == war.AttackerId ? war.AttackerStartStrength : war.DefenderStartStrength;
                if (Has(civ) && start > 0)
                {
                    civ!.Memory.WarTrauma = Clamp01(civ.Memory.WarTrauma + cfg.TraumaPerLoss * Math.Max(0, 1 - WarEngine.Strength(world, id) / start));
                }
            }

            if (outcome == "Stalemate")
            {
                Trauma(war.AttackerId);
                Trauma(war.DefenderId);
                return;
            }

            var won = winner == null ? null : world.Civ(winner);
            if (Has(won))
            {
                won!.PoliticalSystem.Legitimacy = Clamp01(won.PoliticalSystem.Legitimacy + cfg.VictoryLegitimacy);
                won.Outlook.Expansionism = Clamp01(won.Outlook.Expansionism + cfg.VictoryExpansion);
            }

            var lost = loser == null ? null : world.Civ(loser);
            if (Has(lost))
            {
                lost!.Memory.Humiliation = Clamp01(lost.Memory.Humiliation + cfg.DefeatHumiliation);
                lost.PoliticalSystem.Legitimacy = Clamp01(lost.PoliticalSystem.Legitimacy - cfg.DefeatLegitimacy);
                Trauma(loser!);
            }
        }

        public static void OnConquered(SimWorld world, TraitConfig cfg, string loserCivId)
        {
            var civ = world.Civ(loserCivId);
            if (Has(civ))
            {
                civ!.Memory.Humiliation = Clamp01(civ.Memory.Humiliation + cfg.ConquestHumiliation);
            }
        }

        public static void OnDrought(SimWorld world, TraitConfig cfg, string regionId)
        {
            var owner = world.Region(regionId)?.OwnerCivId;
            var civ = owner == null ? null : world.Civ(owner);
            if (Has(civ))
            {
                civ!.PoliticalSystem.Legitimacy = Clamp01(civ.PoliticalSystem.Legitimacy - cfg.DroughtLegitimacy);
            }
        }

        /// <summary>A civ-level causal record: tagged "civ:&lt;id&gt;", placed on the civ's most populous region.</summary>
        internal static CausalEvent CivEvent(SimWorld world, string kind, CivState civ, IReadOnlyList<string> own)
        {
            var capital = own.OrderByDescending(id => world.Regions[id].Population).FirstOrDefault();
            var ev = new CausalEvent { Kind = kind, Time = world.Year, RegionId = capital, SummaryKey = kind };
            ev.TopInputs.Add(new CausalInput { Name = CivTag(civ.Id), Contribution = 1 });
            return ev;
        }

        internal static string CivTag(string civId)
        {
            return Causality.CivTags.Of(civId);
        }

        private static string? LatestOf(SimWorld world, string kind, string civId)
        {
            var tag = CivTag(civId);
            var all = world.Causality.All;
            for (var i = all.Count - 1; i >= 0; i--)
            {
                if (all[i].Kind == kind && all[i].TopInputs.Any(x => x.Name == tag))
                {
                    return all[i].Id;
                }
            }

            return null;
        }

        private static T Pick<T>(IReadOnlyList<T> list, double u)
        {
            return list[Math.Min(list.Count - 1, (int)Math.Floor(u * list.Count))];
        }

        private static T Nearest<T>(IReadOnlyList<T> list, Func<T, double> distance)
        {
            var best = list[0];
            foreach (var f in list)
            {
                if (distance(f) < distance(best))
                {
                    best = f;
                }
            }

            return best;
        }

        private static void Normalize(CivEconomy e)
        {
            var sum = e.Agrarian + e.Commerce + e.Industry;
            if (sum <= 0)
            {
                e.Agrarian = e.Commerce = e.Industry = 1.0 / 3;
                return;
            }

            e.Agrarian /= sum;
            e.Commerce /= sum;
            e.Industry /= sum;
        }

        private static double Sq(double x)
        {
            return x * x;
        }

        private static double Clamp01(double x)
        {
            return Leaders.LeaderEngine.Clamp01(x);
        }
    }
}
