using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Interventions;
using Earth.Contracts.Providers;
using Earth.Contracts.World;
using Earth.Core.Engine;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Interventions
{
    /// <summary>
    /// What an intervention does beyond the interpreter's instant pressure on its target (design 2026-12-01 §6-3, §6-5):
    /// neighbour spread, cell-by-cell world effects, lasting effects, and the custom actions.
    /// </summary>
    public static class InterventionExtras
    {
        public static void Apply(SimWorld world, SimOptions options, EffectTable table, Intervention i, InterventionDef def, string causalEventId)
        {
            var spec = table.Spec(def.Id);
            if (spec == null || spec.Mode == EffectMode.Inert)
            {
                return;
            }

            var interpreter = new EffectTableInterpreter(table);
            var targets = TargetRegions(world, i);
            if (i.Target == TargetKind.World && EffectTableInterpreter.NeedsCells(spec))
            {
                foreach (var region in targets)
                {
                    Push(world, options, def, interpreter.Interpret(OnRegion(i, region), def, world), 1);
                }
            }

            Spread(world, options, spec, interpreter, i, def, targets);
            StartLasting(world, table, spec, i, def, targets, causalEventId);
            Custom(world, options, table, i, def, causalEventId);
        }

        private static void Spread(SimWorld world, SimOptions options, EffectSpec spec, EffectTableInterpreter interpreter, Intervention i, InterventionDef def, List<string> targets)
        {
            if (spec.Spread <= 0 || options.Adjacency == null || i.Target == TargetKind.World)
            {
                return;
            }

            foreach (var neighbour in Neighbours(options.Adjacency, targets))
            {
                Push(world, options, def, interpreter.Interpret(OnRegion(i, neighbour), def, world), spec.Spread);
            }
        }

        private static void StartLasting(SimWorld world, EffectTable table, EffectSpec spec, Intervention i, InterventionDef def, List<string> targets, string causalEventId)
        {
            var owner = InterventionAvailability.TargetCiv(world, i);
            if (owner == null && spec.Lasting.Any(l => l.EndsCiv))
            {
                return; // a strike on land no civ owns has only its instant effect
            }

            foreach (var l in spec.Lasting)
            {
                var cells = targets.Where(r =>
                {
                    var stage = EffectTableInterpreter.OwnerStage(world, r);
                    return (l.MaxStageExclusive == null || stage < l.MaxStageExclusive.Value)
                        && (l.MinStageExclusive == null || stage > l.MinStageExclusive.Value);
                }).ToList();
                if (cells.Count == 0)
                {
                    continue;
                }

                var mag = table.Magnitude(l.Mag);
                double perYear;
                if (l.Kind == ActiveEffect.PopulationRate)
                {
                    perYear = (l.Sign < 0 ? Math.Log(1 - Math.Min(mag, 0.95)) : Math.Log(1 + mag)) / l.Years;
                }
                else
                {
                    perYear = l.Sign * mag / l.Years;
                }

                world.ActiveEffects.Add(new ActiveEffect
                {
                    Id = "effect:" + (++world.EffectCounter),
                    DefId = def.Id,
                    RegionIds = cells,
                    StartYear = world.Year,
                    EndYear = world.Year + l.Years,
                    Kind = l.Kind,
                    Variable = l.Variable,
                    PerYear = perYear * i.Strength * Defense(world, def, cells),
                    EndCivId = l.EndsCiv ? owner : null,
                    CauseId = causalEventId,
                });
            }
        }

        private static void Custom(SimWorld world, SimOptions options, EffectTable table, Intervention i, InterventionDef def, string causalEventId)
        {
            var civ = InterventionAvailability.TargetCiv(world, i);
            switch (def.Id)
            {
                case "cure_breakthrough":
                    if (civ != null)
                    {
                        foreach (var e in InterventionAvailability.Diseases(world, table, civ).ToList())
                        {
                            e.EndYear = world.Year;
                        }
                    }

                    break;

                case "massacre":
                    if (civ != null && options.Adjacency != null)
                    {
                        var own = WarEngine.RegionsOf(world, civ);
                        var others = new SortedSet<string>(StringComparer.Ordinal);
                        foreach (var n in Neighbours(options.Adjacency, own))
                        {
                            var owner = world.Region(n)?.OwnerCivId;
                            if (owner != null && owner != civ)
                            {
                                others.Add(owner);
                            }
                        }

                        foreach (var other in others)
                        {
                            Diplomacy.DiplomacyEngine.Record(world, civ, other, Diplomacy.RelationEventKind.Massacre, i.Strength, new[] { causalEventId });
                        }
                    }

                    break;

                case "ceasefire":
                    if (civ != null)
                    {
                        WarEngine.EndByIntervention(world, options, civ, causalEventId);
                    }

                    break;

                case "assassination":
                    if (civ != null)
                    {
                        // The instant effect again, times the civ's mean unrest: an angry country is shaken more.
                        var own = WarEngine.RegionsOf(world, civ);
                        var unrest = own.Count == 0 ? 0 : own.Average(r => world.Regions[r].Variables.TryGetValue(CoreVariable.Unrest, out var u) ? u : 0.5);
                        var extra = table.For(def).Select(x => new Pressure { Variable = x.variable, CivId = civ, Delta = x.baseDelta * i.Strength * unrest });
                        Push(world, options, def, extra.ToList(), 1);
                    }

                    break;

                case "region_era_advance":
                    var target = civ != null ? world.Civ(civ) : null;
                    if (target != null && target.Stage < CivStage.Future)
                    {
                        var threshold = options.Stages.Thresholds[(int)target.Stage + 1];
                        foreach (var r in WarEngine.RegionsOf(world, target.Id))
                        {
                            var vars = world.Regions[r].Variables;
                            if (!vars.TryGetValue(CoreVariable.Technology, out var tech) || tech < threshold)
                            {
                                vars[CoreVariable.Technology] = threshold;
                            }
                        }
                    }

                    break;
            }
        }

        private static void Push(SimWorld world, SimOptions options, InterventionDef def, IReadOnlyList<Pressure> raw, double factor)
        {
            if (raw.Count == 0)
            {
                return;
            }

            var scaled = raw.Select(p => new Pressure { Variable = p.Variable, RegionId = p.RegionId, CivId = p.CivId, Delta = p.Delta * factor });
            PressureApplier.Apply(world, ProviderGuard.ClampAll(scaled, def, options.Clamp), options.Layers);
        }

        private static Intervention OnRegion(Intervention i, string region) =>
            new Intervention { DefId = i.DefId, Target = TargetKind.Region, TargetId = region, Strength = i.Strength, Time = i.Time };

        /// <summary>The target's cells in id order: the region, the civ's regions, or every region.</summary>
        private static List<string> TargetRegions(SimWorld world, Intervention i)
        {
            switch (i.Target)
            {
                case TargetKind.Region:
                    return i.TargetId != null && world.Region(i.TargetId) != null ? new List<string> { i.TargetId } : new List<string>();
                case TargetKind.Civ:
                    return i.TargetId != null ? WarEngine.RegionsOf(world, i.TargetId).ToList() : new List<string>();
                case TargetKind.World:
                    return world.Regions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
                default:
                    return new List<string>();
            }
        }

        /// <summary>Cells next to the given cells and not among them, in id order.</summary>
        private static SortedSet<string> Neighbours(WorldAdjacency adjacency, IReadOnlyCollection<string> cells)
        {
            var own = new HashSet<string>(cells);
            var result = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var c in cells)
            {
                foreach (var n in adjacency.NeighborsOf(c))
                {
                    if (!own.Contains(n))
                    {
                        result.Add(n);
                    }
                }
            }

            return result;
        }

        /// <summary>The interpreter's defense at the cells' mean technology.</summary>
        private static double Defense(SimWorld world, InterventionDef def, List<string> cells) =>
            EffectTableInterpreter.Defense(def, cells.Average(r => world.Regions[r].Variables.TryGetValue(CoreVariable.Technology, out var t) ? t : 0.5));
    }
}
