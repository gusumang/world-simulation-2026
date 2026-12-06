using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Interventions;
using Earth.Contracts.Providers;
using Earth.Contracts.World;

namespace Earth.Core.Interventions
{
    /// <summary>
    /// The default (rule based) interpreter: effect table x strength x stage factor x the target's defense. It can be
    /// replaced later by an AI interpreter behind the same interface.
    /// </summary>
    public sealed class EffectTableInterpreter : IInterventionInterpreter
    {
        private const string Path = "EffectTableInterpreter";

        private readonly EffectTable _table;

        public EffectTableInterpreter(EffectTable? table = null)
        {
            _table = table ?? EffectTable.Default();
        }

        public IReadOnlyList<Pressure> Interpret(Intervention i, InterventionDef def, IWorldView world)
        {
            InterventionEngine.ValidateStrength(i);

            string? region = null;
            string? civ = null;
            switch (i.Target)
            {
                case TargetKind.Region:
                    region = i.TargetId ?? throw new ContractException(Path, "a region target needs a TargetId");
                    break;
                case TargetKind.Civ:
                    civ = i.TargetId ?? throw new ContractException(Path, "a civilization target needs a TargetId");
                    break;
                case TargetKind.World:
                    break;
                default:
                    // Person and Event targets have no direct pressure yet (people have no location in the contract).
                    return new List<Pressure>();
            }

            var pressures = new List<Pressure>();
            var spec = _table.Spec(def.Id);
            if (spec == null || spec.Mode == EffectMode.Inert || spec.Instant.Count == 0)
            {
                return pressures;
            }

            if (region == null && civ == null && NeedsCells(spec))
            {
                // A world target whose effect depends on each cell's civ: the view cannot list cells, so
                // InterventionExtras applies it cell by cell.
                return pressures;
            }

            var stage = region != null ? OwnerStage(world, region) : (civ != null ? world.Civ(civ)?.Stage : null);
            Add(pressures, spec, def, i, world, region, civ, stage);
            return pressures;
        }

        private void Add(List<Pressure> pressures, EffectSpec spec, InterventionDef def, Intervention i, IWorldView world, string? region, string? civ, CivStage? stage)
        {
            var defense = 1.0;
            if (region != null)
            {
                var target = world.Region(region);
                defense = Defense(def, target != null && target.Variables.TryGetValue(CoreVariable.Technology, out var level) ? level : 0.5);
            }

            var factor = stage != null && spec.EraFactor.TryGetValue(stage.Value, out var f) ? f : 1.0;
            foreach (var e in spec.Instant)
            {
                if (e.MaxStage != null && (stage ?? CivStage.Prehistory) > e.MaxStage.Value)
                {
                    continue;
                }

                pressures.Add(new Pressure
                {
                    Variable = e.Variable,
                    RegionId = region,
                    CivId = civ,
                    Delta = _table.Delta(e) * i.Strength * factor * defense,
                });
            }
        }

        /// <summary>Whether the effect depends on each cell's civ (stage filter or factor).</summary>
        internal static bool NeedsCells(EffectSpec spec)
        {
            if (spec.EraFactor.Count > 0)
            {
                return true;
            }

            foreach (var e in spec.Instant)
            {
                if (e.MaxStage != null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Disasters and diseases hurt less where technology is high; other interventions are not defended against.</summary>
        internal static double Defense(InterventionDef def, double technology) =>
            !def.ExtinctionClass && (def.Category == InterventionCategory.NaturalDisaster || def.Category == InterventionCategory.DiseaseBio)
                ? 1.0 - 0.5 * technology
                : 1.0;

        /// <summary>The stage of the cell's owner civ; unowned cells count as Prehistory.</summary>
        internal static CivStage OwnerStage(IWorldView world, string regionId)
        {
            var owner = world.Region(regionId)?.OwnerCivId;
            var civ = owner != null ? world.Civ(owner) : null;
            return civ?.Stage ?? CivStage.Prehistory;
        }
    }
}
