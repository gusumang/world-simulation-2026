using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Bonds
{
    /// <summary>The two bond interventions: induce a betrayal, and make two people meet or quarrel (plan 4f-3d).</summary>
    public static class BondInterventions
    {
        private const string Path = "BondInterventions";

        private enum BetrayalKind
        {
            Coup,
            Nations,
            Fame,
        }

        public static bool Handles(string defId) => defId == "betrayal_induce" || defId == "meeting_or_conflict";

        /// <summary>Throws <see cref="ContractException"/> for a bad request before anything has been changed.</summary>
        public static void Validate(SimWorld w, SimOptions o, Intervention i, string defId)
        {
            if (!o.Dynasties || !o.Bonds)
            {
                throw new ContractException(Path, "'" + defId + "' needs the Dynasties and Bonds options");
            }

            if (double.IsNaN(i.Strength) || i.Strength < 0 || i.Strength > 1)
            {
                throw new ContractException(Path, "strength must be between 0 and 1, got " + i.Strength);
            }

            if (defId == "betrayal_induce")
            {
                Plan(w, i);
            }
            else
            {
                Meeting(w, i);
            }
        }

        public static void Apply(SimWorld w, SimOptions o, Intervention i, string defId, string causeId)
        {
            if (defId == "betrayal_induce")
            {
                Betray(w, o, i, causeId);
            }
            else
            {
                Meet(w, o, i, causeId);
            }
        }

        private static Person Alive(SimWorld w, string? id)
        {
            if (id == null || !w.People.TryGetValue(id, out var p) || !PersonFactory.Alive(p))
            {
                throw new ContractException(Path, "no living person '" + id + "'");
            }

            return p;
        }

        private static Person? LeaderOfCiv(SimWorld w, Person p) => p.CivId == null ? null : DynastyEffects.LeaderOf(w, p.CivId);

        /// <summary>The betrayer, the one betrayed and what kind of betrayal it is.</summary>
        private static (Person Betrayer, Person Target, BetrayalKind Kind) Plan(SimWorld w, Intervention i)
        {
            if (i.ExtraTargetIds.Count > 1)
            {
                throw new ContractException(Path, "betrayal_induce takes at most one extra target, the one betrayed");
            }

            var betrayer = Alive(w, i.TargetId);
            var leaderOfCiv = LeaderOfCiv(w, betrayer);
            var target = i.ExtraTargetIds.Count == 0
                ? leaderOfCiv ?? throw new ContractException(Path, "'" + betrayer.Id + "' has no leader to betray")
                : Alive(w, i.ExtraTargetIds[0]);
            if (target.Id == betrayer.Id)
            {
                throw new ContractException(Path, "'" + betrayer.Id + "' cannot betray themselves");
            }

            if (leaderOfCiv != null && leaderOfCiv.Id == target.Id)
            {
                if (!TraitEngine.Has(w.Civ(betrayer.CivId!)))
                {
                    throw new ContractException(Path, "civilization '" + betrayer.CivId + "' has no political form");
                }

                return (betrayer, target, BetrayalKind.Coup);
            }

            var twoLeaders = leaderOfCiv?.Id == betrayer.Id && LeaderOfCiv(w, target)?.Id == target.Id && betrayer.CivId != target.CivId;
            return (betrayer, target, twoLeaders ? BetrayalKind.Nations : BetrayalKind.Fame);
        }

        private static void Betray(SimWorld w, SimOptions o, Intervention i, string causeId)
        {
            var cfg = o.BondRules;
            var (betrayer, target, kind) = Plan(w, i);
            var ev = new CausalEvent { Kind = "person.betrayal", Time = w.Year, RegionId = betrayer.RegionId, SummaryKey = "person.betrayal" };
            ev.PersonIds.Add(betrayer.Id);
            ev.PersonIds.Add(target.Id);
            ev.CauseIds.Add(causeId);

            string outcome;
            if (Specials.Is(betrayer, Specials.Loyal) && BondEngine.Opinion(w, cfg, betrayer.Id, target.Id) >= 0)
            {
                BondEngine.Record(w, betrayer.Id, target.Id, BondKind.Favor, i.Strength, causeId);
                outcome = "refused";
            }
            else
            {
                var success = true;
                string? coupId = null;
                switch (kind)
                {
                    case BetrayalKind.Coup:
                        var civ = w.Civ(betrayer.CivId!)!;
                        var people = DynastyEngine.Roster(w, civ.Id);
                        var coup = DynastyEngine.ResolveCoup(w, o, civ, target, betrayer, people, 0, 0, cfg.BetrayalCoupBonus * i.Strength, new[] { causeId },
                            new Dictionary<string, string>(StringComparer.Ordinal), w.Year, w.Rng.Get("bond-intervention:" + betrayer.Id));
                        coupId = coup.Id;
                        success = coup.TopInputs.Any(t => t.Name == "success");
                        break;
                    case BetrayalKind.Nations:
                        DiplomacyEngine.Record(w, betrayer.CivId!, target.CivId!, RelationEventKind.Betrayal, i.Strength, new[] { causeId });
                        if (DiplomacyEngine.AreAllied(w, betrayer.CivId!, target.CivId!))
                        {
                            DiplomacyEngine.SetAlliance(w, betrayer.CivId!, target.CivId!, false, i.Strength, new[] { causeId });
                        }

                        break;
                    default:
                        target.Fame = PersonFactory.Clamp01(target.Fame - cfg.BetrayalFameLoss * i.Strength);
                        break;
                }

                if (PersonFactory.Alive(target) && PersonFactory.Alive(betrayer) && !RecordedByCoup(w, betrayer, target, coupId))
                {
                    BondEngine.Record(w, betrayer.Id, target.Id, BondKind.Betrayal, i.Strength, causeId);
                }

                outcome = success ? "success" : "failed";
            }

            ev.TopInputs.Add(new CausalInput { Name = outcome, Contribution = 1 });
            w.Causality.AppendNew("person", ev);
        }

        /// <summary>A coup against a leader who trusted the betrayer has already recorded the betrayal.</summary>
        private static bool RecordedByCoup(SimWorld w, Person betrayer, Person target, string? coupId)
        {
            return coupId != null && w.Bonds.TryGetValue(PairKey.Of(betrayer.Id, target.Id), out var bond)
                && bond.Records.Any(r => r.Kind == BondKind.Betrayal && r.CausalId == coupId);
        }

        /// <summary>The two people to bring together and whether it ends in a quarrel.</summary>
        private static (Person A, Person B, bool Conflict) Meeting(SimWorld w, Intervention i)
        {
            if (i.ExtraTargetIds.Count < 1 || i.ExtraTargetIds.Count > 2)
            {
                throw new ContractException(Path, "meeting_or_conflict takes the other person and optionally 'meeting' or 'conflict'");
            }

            var a = Alive(w, i.TargetId);
            var b = Alive(w, i.ExtraTargetIds[0]);
            if (a.Id == b.Id)
            {
                throw new ContractException(Path, "'" + a.Id + "' cannot meet themselves");
            }

            var mode = i.ExtraTargetIds.Count == 2 ? i.ExtraTargetIds[1] : "meeting";
            if (mode != "meeting" && mode != "conflict")
            {
                throw new ContractException(Path, "unknown mode '" + mode + "', expected 'meeting' or 'conflict'");
            }

            return (a, b, mode == "conflict");
        }

        private static void Meet(SimWorld w, SimOptions o, Intervention i, string causeId)
        {
            var (a, b, conflict) = Meeting(w, i);
            BondEngine.Record(w, a.Id, b.Id, conflict ? BondKind.Quarrel : BondKind.Friendship, i.Strength, causeId);
            var married = !conflict && TryMarry(w, o, i, a, b, causeId);
            var ev = new CausalEvent { Kind = "person.met", Time = w.Year, RegionId = a.RegionId, SummaryKey = "person.met" };
            ev.PersonIds.Add(a.Id);
            ev.PersonIds.Add(b.Id);
            ev.TopInputs.Add(new CausalInput { Name = conflict ? "conflict" : "meeting", Contribution = 1 });
            if (married)
            {
                ev.TopInputs.Add(new CausalInput { Name = "married", Contribution = 1 });
            }

            ev.CauseIds.Add(causeId);
            w.Causality.AppendNew("person", ev);
        }

        /// <summary>Two people who meet may wed, with the strength of the intervention as the chance. Returns whether they did.</summary>
        private static bool TryMarry(SimWorld w, SimOptions o, Intervention i, Person a, Person b, string causeId)
        {
            var cfg = o.DynastyRules;
            var civA = a.CivId == null ? null : w.Civ(a.CivId);
            var civB = b.CivId == null ? null : w.Civ(b.CivId);
            if (civA == null || civB == null || !DynastyEngine.CanMarry(w, a, b, w.Year, cfg)
                || w.Rng.Get("bond-intervention:" + a.Id).NextDouble() >= i.Strength)
            {
                return false;
            }

            if (civA.Id == civB.Id)
            {
                PersonFactory.Marry(w, a, b);
                DynastyEngine.Married(w, cfg, civA, a, b, w.Year, new[] { causeId });
                return true;
            }

            bool Ruling(Person p) => p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h) && h.Kind == HouseKind.Ruling;
            DynastyEngine.Wed(w, o, civA, civB, a, b, "diplomatic", Ruling(a) && Ruling(b) ? 1 : cfg.NobleMarriageScale, w.Year, new[] { causeId });
            return true;
        }
    }
}
