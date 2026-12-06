using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Factions;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Diffusion
{
    /// <summary>Literacy of civs and the spread of leanings between them (plan 4e-3b). Runs inside the yearly faction step.</summary>
    public static partial class DiffusionEngine
    {
        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        /// <summary>Diffusion works only where factions work.</summary>
        public static bool On(SimOptions o) => o.Diffusion && FactionEngine.On(o);

        internal static void Year(SimWorld w, SimOptions o, OwnerIndex owners)
        {
            var cfg = o.DiffusionRules;
            foreach (var civ in w.Civs.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                if (!TraitEngine.Has(civ) || owners.RegionsOf(civ.Id).Count == 0)
                {
                    continue;
                }

                var target = LiteracyTarget(cfg, o.Stages, civ, StageEngine.CivTechnology(w, civ.Id));
                var s = civ.Society;
                s.Literacy = Math.Clamp(s.Literacy + Math.Min(1, cfg.LiteracyRate) * (target - s.Literacy), 0, 1);
            }

            Spread(w, o);
        }

        /// <summary>The literacy a civ heads towards: the stage's base, rising to the next stage's base as technology crosses the stage.</summary>
        public static double LiteracyTarget(DiffusionConfig cfg, StageConfig stages, CivState civ, double tech)
        {
            var s = (int)civ.Stage;
            if (civ.Stage == CivStage.Future)
            {
                return cfg.LiteracyBase[s];
            }

            var frac = Math.Clamp((tech - stages.Thresholds[s]) / (stages.Thresholds[s + 1] - stages.Thresholds[s]), 0, 1);
            return cfg.LiteracyBase[s] + frac * (cfg.LiteracyBase[s + 1] - cfg.LiteracyBase[s]);
        }

        /// <summary>Literate civs push their regions' technology up.</summary>
        public static void AddPushes(SimWorld w, DiffusionConfig cfg, Dictionary<string, double[]> pushes)
        {
            var pushByCiv = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var pair in w.Civs)
            {
                if (pair.Value.Society.Literacy > 0)
                {
                    pushByCiv[pair.Key] = cfg.LiteracyTech * pair.Value.Society.Literacy;
                }
            }

            if (pushByCiv.Count == 0)
            {
                return;
            }

            foreach (var region in w.Regions.Values)
            {
                if (region.OwnerCivId == null || !pushByCiv.TryGetValue(region.OwnerCivId, out var techPush))
                {
                    continue;
                }

                if (!pushes.TryGetValue(region.Id, out var push))
                {
                    push = new double[VariableCount];
                    pushes[region.Id] = push;
                }

                push[(int)CoreVariable.Technology] += techPush;
            }
        }
    }
}
