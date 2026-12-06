using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Ideology
{
    /// <summary>The two ideology interventions: inspire a person on one axis, and open a civilization to a revolutionary ideology (plan 4e-1).</summary>
    public static class IdeologyInterventions
    {
        private const string Path = "IdeologyInterventions";

        public static bool Handles(string defId) => defId == "inspiration" || defId == "revolutionary_ideology";

        /// <summary>Throws <see cref="ContractException"/> for a bad request before anything has been changed.</summary>
        public static void Validate(SimWorld w, SimOptions o, Intervention i, string defId)
        {
            if (!o.Ideology)
            {
                throw new ContractException(Path, "'" + defId + "' needs the Ideology option");
            }

            if (defId == "inspiration")
            {
                Inspiration(w, i);
            }
            else
            {
                Revolution(w, o, i);
            }
        }

        public static void Apply(SimWorld w, SimOptions o, Intervention i, string defId, string causeId)
        {
            if (defId == "inspiration")
            {
                Inspire(w, o, i, causeId);
            }
            else
            {
                Seed(w, o, i, causeId);
            }
        }

        private static (Person Person, int Axis, double Direction) Inspiration(SimWorld w, Intervention i)
        {
            if (i.ExtraTargetIds.Count != 2)
            {
                throw new ContractException(Path, "inspiration takes exactly two extra targets, the axis and 'up' or 'down'");
            }

            if (i.TargetId == null || !w.People.TryGetValue(i.TargetId, out var p) || !PersonFactory.Alive(p))
            {
                throw new ContractException(Path, "no living person '" + i.TargetId + "'");
            }

            var axis = Array.IndexOf(IdeologyAxes.Names, i.ExtraTargetIds[0]);
            if (axis < 0)
            {
                throw new ContractException(Path, "unknown axis '" + i.ExtraTargetIds[0] + "'");
            }

            var direction = i.ExtraTargetIds[1];
            if (direction != "up" && direction != "down")
            {
                throw new ContractException(Path, "unknown direction '" + direction + "', expected 'up' or 'down'");
            }

            return (p, axis, direction == "up" ? 1 : -1);
        }

        private static void Inspire(SimWorld w, SimOptions o, Intervention i, string causeId)
        {
            var cfg = o.IdeologyRules;
            var (p, axis, direction) = Inspiration(w, i);
            IdeologyEngine.EnsureLeanings(w, cfg, p);
            var name = IdeologyAxes.Names[axis];
            p.Leanings[axis] = PersonFactory.Clamp01(p.Leanings[axis] + direction * cfg.InspireStep * i.Strength);
            w.IdeaSeeds.Add(new IdeaSeed { PersonId = p.Id, Axis = name, UntilYear = w.Year + cfg.SeedYears, CausalId = causeId });
            var ev = new CausalEvent { Kind = "person.inspired", Time = w.Year, RegionId = p.RegionId, SummaryKey = "person.inspired" };
            ev.PersonIds.Add(p.Id);
            ev.TopInputs.Add(new CausalInput { Name = name, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = direction > 0 ? "up" : "down", Contribution = 1 });
            ev.CauseIds.Add(causeId);
            w.Causality.AppendNew("person", ev);
        }

        private static (CivState Civ, IdeologyDef Def) Revolution(SimWorld w, SimOptions o, Intervention i)
        {
            if (i.ExtraTargetIds.Count != 1)
            {
                throw new ContractException(Path, "revolutionary_ideology takes exactly one extra target, the ideology id");
            }

            var civ = i.Target == TargetKind.Civ && i.TargetId != null ? w.Civ(i.TargetId) : null;
            if (civ == null || !TraitEngine.Has(civ))
            {
                throw new ContractException(Path, "no civilization '" + i.TargetId + "' with a political form");
            }

            var def = o.IdeologyRules.Catalog.ById(i.ExtraTargetIds[0]);
            if (def == null)
            {
                throw new ContractException(Path, "unknown ideology '" + i.ExtraTargetIds[0] + "'");
            }

            return (civ, def);
        }

        private static void Seed(SimWorld w, SimOptions o, Intervention i, string causeId)
        {
            var (civ, def) = Revolution(w, o, i);
            if (!w.OpenIdeologies.TryGetValue(civ.Id, out var open))
            {
                open = new List<string>();
                w.OpenIdeologies[civ.Id] = open;
            }

            if (!open.Contains(def.Id))
            {
                open.Add(def.Id);
                open.Sort(StringComparer.Ordinal);
            }

            var own = new OwnerIndex(w).RegionsOf(civ.Id);
            var values = IdeologyAxes.Of(civ);
            var f = o.IdeologyRules.RevolutionStep * i.Strength;
            foreach (var id in own)
            {
                var region = w.Regions[id];
                IdeologyEngine.SeedLeanings(region, values);

                for (var a = 0; a < IdeologyAxes.Names.Length; a++)
                {
                    if (def.Shape.TryGetValue(IdeologyAxes.Names[a], out var shape))
                    {
                        region.Leanings[a] += f * (shape - region.Leanings[a]);
                    }
                }
            }

            var ev = TraitEngine.CivEvent(w, "civ.ideology_seeded", civ, own);
            ev.TopInputs.Add(new CausalInput { Name = "to:" + def.Id, Contribution = 1 });
            ev.CauseIds.Add(causeId);
            w.Causality.AppendNew("civ", ev);
        }
    }
}
