using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.People;
using Earth.Core.Diplomacy;
using Earth.Core.Dynasties;
using Earth.Core.World;

namespace Earth.Core.Bonds
{
    /// <summary>Personal bonds between key people: records of what happened that fade with time, scars that stay (plan 4f-3d).</summary>
    public static partial class BondEngine
    {
        private const string Path = "Bonds";

        /// <summary>Settings for rules that run where no options are at hand (the opinion between civs).</summary>
        public static readonly BondConfig Fixed = new BondConfig();

        /// <summary>Records something one person did to another.</summary>
        public static void Record(SimWorld w, string actorId, string receiverId, BondKind kind, double magnitude, string causalId = "")
        {
            if (actorId == receiverId)
            {
                throw new ContractException(Path, "a person cannot have a bond with themselves ('" + actorId + "')");
            }

            foreach (var id in new[] { actorId, receiverId })
            {
                if (!w.People.ContainsKey(id))
                {
                    throw new ContractException(Path, "unknown person '" + id + "'");
                }
            }

            var key = PairKey.Of(actorId, receiverId);
            if (!w.Bonds.TryGetValue(key, out var bond))
            {
                var first = string.CompareOrdinal(actorId, receiverId) <= 0;
                bond = new PersonalBond { A = first ? actorId : receiverId, B = first ? receiverId : actorId };
                w.Bonds[key] = bond;
            }

            bond.Records.Add(new BondRecord
            {
                CausalId = causalId,
                ActorId = actorId,
                ReceiverId = receiverId,
                Kind = kind,
                Year = w.Year,
                Magnitude = magnitude,
            });
        }

        /// <summary>How person <paramref name="from"/> sees person <paramref name="to"/>, computed from the records.</summary>
        public static BondAxes Axes(SimWorld w, BondConfig cfg, string from, string to)
        {
            if (!w.Bonds.TryGetValue(PairKey.Of(from, to), out var bond))
            {
                return default;
            }

            w.People.TryGetValue(from, out var viewer);
            w.People.TryGetValue(to, out var viewed);
            return Sum(w, cfg, bond, from, to, viewer, viewed);
        }

        private static BondAxes Sum(SimWorld w, BondConfig cfg, PersonalBond bond, string from, string to, Person? viewer, Person? viewed)
        {
            var vengeful = Specials.Is(viewer, Specials.Vengeful);
            double trust = 0, grudge = 0;
            foreach (var r in bond.Records)
            {
                var effect = cfg.Effects[r.Kind];
                double share;
                if (r.ReceiverId == from && r.ActorId == to)
                {
                    share = 1;
                }
                else if (r.ActorId == from && r.ReceiverId == to)
                {
                    share = effect.ReverseFactor;
                }
                else
                {
                    continue;
                }

                var k = share * r.Magnitude * Weight(w, effect, r, vengeful && effect.Hostile && r.ReceiverId == from ? cfg.VengefulHalfLifeFactor : 1);
                trust += effect.Trust * k;
                grudge += effect.Grudge * k;
            }

            if (trust > 0 && Specials.Is(viewer, Specials.Paranoid))
            {
                trust *= cfg.ParanoidTrustFactor;
            }

            if (trust > 0 && Specials.Is(viewed, Specials.Charismatic))
            {
                trust *= cfg.CharismaticTrustFactor;
            }

            return new BondAxes(Math.Max(-1, Math.Min(1, trust)), Math.Max(0, Math.Min(1, grudge)));
        }

        /// <summary>Overall attitude of <paramref name="from"/> towards <paramref name="to"/> in [-1,1]. 0 if either is dead or unknown.</summary>
        public static double Opinion(SimWorld w, BondConfig cfg, string from, string to)
        {
            return w.People.TryGetValue(from, out var a) && w.People.TryGetValue(to, out var b) && PersonFactory.Alive(a) && PersonFactory.Alive(b)
                ? RegardOf(w, cfg, a, b)
                : 0;
        }

        /// <summary>Like <see cref="Opinion"/> but also for the dead: what <paramref name="from"/> thought of <paramref name="to"/>, as far as the records and family ties say. 0 if either is unknown.</summary>
        public static double Regard(SimWorld w, BondConfig cfg, string from, string to)
        {
            return w.People.TryGetValue(from, out var a) && w.People.TryGetValue(to, out var b) ? RegardOf(w, cfg, a, b) : 0;
        }

        private static double RegardOf(SimWorld w, BondConfig cfg, Person a, Person b)
        {
            var axes = w.Bonds.TryGetValue(PairKey.Of(a.Id, b.Id), out var bond) ? Sum(w, cfg, bond, a.Id, b.Id, a, b) : default;
            return Math.Max(-1, Math.Min(1, axes.Trust - cfg.GrudgeOpinionWeight * axes.Grudge + (Specials.Is(a, Specials.Psychopath) ? 0 : Kin(cfg, a, b))));
        }

        /// <summary>What the leader of <paramref name="fromCiv"/> thinks of the leader of <paramref name="toCiv"/> adds to the opinion between the civs. 0 without bonds or leaders.</summary>
        public static double NationalBonus(SimWorld w, string fromCiv, string toCiv)
        {
            if (w.Bonds.Count == 0)
            {
                return 0;
            }

            var a = DynastyEffects.LeaderOf(w, fromCiv);
            var b = DynastyEffects.LeaderOf(w, toCiv);
            return a == null || b == null ? 0 : Fixed.NationalOpinionWeight * RegardOf(w, Fixed, a, b);
        }

        /// <summary>Removes pairs where a person is dead, and ordinary records that have faded away for good (scarred ones stay).</summary>
        public static void Prune(SimWorld w, BondConfig cfg)
        {
            var expires = new double[Enum.GetValues(typeof(BondKind)).Length];
            foreach (var effect in cfg.Effects)
            {
                expires[(int)effect.Key] = effect.Value.Scar == 0 ? cfg.PruneHalfLives * effect.Value.HalfLifeYears : double.PositiveInfinity;
            }

            var gone = new List<string>();
            foreach (var pair in w.Bonds)
            {
                var bond = pair.Value;
                if (!w.Living.ContainsKey(bond.A) || !w.Living.ContainsKey(bond.B))
                {
                    gone.Add(pair.Key);
                    continue;
                }

                if (bond.Records.Exists(r => w.Year - r.Year > expires[(int)r.Kind]))
                {
                    bond.Records.RemoveAll(r => w.Year - r.Year > expires[(int)r.Kind]);
                }

                if (bond.Records.Count == 0)
                {
                    gone.Add(pair.Key);
                }
            }

            foreach (var key in gone)
            {
                w.Bonds.Remove(key);
            }
        }

        private static double Weight(SimWorld w, BondEffect effect, BondRecord r, double halfLifeScale)
        {
            var age = Math.Max(0, w.Year - r.Year);
            return effect.Scar + (1 - effect.Scar) * Math.Pow(0.5, age / (effect.HalfLifeYears * halfLifeScale));
        }

        /// <summary>Bonus from family ties: spouse, then parent or child, then sibling.</summary>
        private static double Kin(BondConfig cfg, Person a, Person b)
        {
            if (a.SpouseIds.Contains(b.Id))
            {
                return cfg.KinSpouse;
            }

            if (a.FatherId == b.Id || a.MotherId == b.Id || b.FatherId == a.Id || b.MotherId == a.Id)
            {
                return cfg.KinParentChild;
            }

            return (a.FatherId != null && a.FatherId == b.FatherId) || (a.MotherId != null && a.MotherId == b.MotherId) ? cfg.KinSibling : 0;
        }
    }
}
