using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Interventions;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Interventions
{
    public sealed class Availability
    {
        public static readonly Availability Yes = new Availability(true, null);

        private Availability(bool ok, string? reasonKey)
        {
            Ok = ok;
            ReasonKey = reasonKey;
        }

        public bool Ok { get; }

        /// <summary>"intervention.unavailable.&lt;condition&gt;" when not available.</summary>
        public string? ReasonKey { get; }

        public static Availability No(string condition) => new Availability(false, "intervention.unavailable." + condition);
    }

    /// <summary>Whether an intervention can be used now, and why not (design 2026-12-01 §6-4). The toolbar and Simulation.Intervene share it.</summary>
    public static class InterventionAvailability
    {
        /// <summary>Rules only, without a target: greyed-out buttons.</summary>
        public static Availability CheckRules(SimOptions options, EffectTable table, string defId)
        {
            var person = IsPerson(defId);
            if (person && !options.Dynasties)
            {
                return Availability.No("needs_people");
            }

            if (!person && table.Spec(defId)?.Mode == EffectMode.Inert)
            {
                return Availability.No("inert");
            }

            if (defId == "rebellion_coup" && !options.Uprisings)
            {
                return Availability.No("needs_uprisings");
            }

            if (defId == "revolutionary_ideology" && !options.Ideology)
            {
                return Availability.No("needs_ideology");
            }

            return Availability.Yes;
        }

        public static Availability Check(SimWorld world, SimOptions options, EffectTable table, Intervention i)
        {
            var rules = CheckRules(options, table, i.DefId);
            if (!rules.Ok)
            {
                return rules;
            }

            if (!TargetExists(world, i))
            {
                return Availability.No("target_exists");
            }

            // Person interventions use strength as a value (a person's stat), where 0 is valid; everything else needs some strength.
            if (!IsPerson(i.DefId) && !(i.Strength > 0))
            {
                return Availability.No("strength_positive");
            }

            var spec = table.Spec(i.DefId);
            if (spec == null)
            {
                return Availability.Yes;
            }

            var region = i.Target == TargetKind.Region && i.TargetId != null ? world.Region(i.TargetId) : null;
            var civId = TargetCiv(world, i);
            foreach (var condition in spec.Conditions)
            {
                if (!Holds(condition, world, options, table, region, civId))
                {
                    return Availability.No(condition);
                }
            }

            return Availability.Yes;
        }

        private static bool TargetExists(SimWorld world, Intervention i)
        {
            if (i.DefId == "nation_formation_block")
            {
                return true; // it targets a civ the rail has not founded yet; the founding engine validates it
            }

            switch (i.Target)
            {
                case TargetKind.Region:
                    return i.TargetId != null && world.Region(i.TargetId) != null;
                case TargetKind.Civ:
                    return i.TargetId != null && world.Civ(i.TargetId) != null;
                default:
                    return true;
            }
        }

        private static bool Holds(string condition, SimWorld world, SimOptions options, EffectTable table, RegionState? region, string? civId)
        {
            var civ = civId != null ? world.Civ(civId) : null;
            switch (condition)
            {
                case "coast":
                    return region != null && region.Terrain == "coast";
                case "volcano":
                    return region != null && options.VolcanoRegions.Contains(region.Id);
                case "not_desert":
                    return region != null && region.Terrain != "desert";
                case "min_stage_modern":
                    return civ != null && civ.Stage >= CivStage.Modern;
                case "at_war":
                    return civ != null && WarEngine.WarsOf(world, civ.Id).Count > 0;
                case "disease_active":
                    return civ != null && Diseases(world, table, civ.Id).Any();
                default:
                    throw new Earth.Contracts.ContractException("InterventionAvailability", "unknown condition '" + condition + "'");
            }
        }

        /// <summary>The civ an intervention lands on: the civ target, or the owner of the region target.</summary>
        internal static string? TargetCiv(SimWorld world, Intervention i) =>
            i.Target == TargetKind.Civ ? i.TargetId
            : i.Target == TargetKind.Region && i.TargetId != null ? world.Region(i.TargetId)?.OwnerCivId
            : null;

        private static bool IsPerson(string defId) => Dynasties.PersonInterventions.Handles(defId) && defId != "revolutionary_ideology";

        /// <summary>Running sicknesses (lasting effects marked Disease in the table) on any cell the civ owns.</summary>
        internal static IEnumerable<ActiveEffect> Diseases(SimWorld world, EffectTable table, string civId)
        {
            var own = new HashSet<string>(WarEngine.RegionsOf(world, civId));
            return world.ActiveEffects.Where(e =>
                e.Kind == ActiveEffect.PopulationRate && e.EndCivId == null && e.EndYear > world.Year
                && table.Spec(e.DefId)?.Lasting.Any(l => l.Disease) == true
                && e.RegionIds.Any(own.Contains));
        }
    }
}
