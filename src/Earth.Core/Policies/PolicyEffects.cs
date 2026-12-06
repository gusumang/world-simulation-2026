using System;
using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Policies
{
    /// <summary>What the policies in force do: yearly pushes on regional variables, a factor on the war score, and the door policy for migrants.</summary>
    public static class PolicyEffects
    {
        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        /// <summary>The region's push array (indexed by (int)CoreVariable), created on first use.</summary>
        internal static double[] PushFor(Dictionary<string, double[]> pushes, string regionId)
        {
            if (!pushes.TryGetValue(regionId, out var push))
            {
                push = new double[VariableCount];
                pushes[regionId] = push;
            }

            return push;
        }

        /// <summary>Adds the yearly pushes of each civ's policies to its regions (indexed by (int)CoreVariable). A civ without effect-bearing policies adds nothing, not even an array.</summary>
        public static void AddPushes(Earth.Core.World.SimWorld w, PolicyConfig cfg, Dictionary<string, double[]> pushes)
        {
            foreach (var region in w.Regions.Values)
            {
                var civ = region.OwnerCivId == null ? null : w.Civ(region.OwnerCivId);
                if (civ == null || civ.Policies.Count == 0)
                {
                    continue;
                }

                double[]? push = null;
                void Add(CoreVariable v, double amount)
                {
                    push ??= PushFor(pushes, region.Id);
                    push[(int)v] += amount;
                }

                foreach (var id in civ.Policies)
                {
                    switch (id)
                    {
                        case "mobilization":
                            Add(CoreVariable.Military, cfg.MobilizationMilitary);
                            Add(CoreVariable.Stability, cfg.MobilizationStability);
                            Add(CoreVariable.Unrest, cfg.MobilizationUnrest);
                            Add(CoreVariable.Trade, cfg.MobilizationTrade);
                            break;
                        case "peace_first":
                            Add(CoreVariable.Stability, cfg.PeaceStability);
                            Add(CoreVariable.Trade, cfg.PeaceTrade);
                            Add(CoreVariable.Military, cfg.PeaceMilitary);
                            break;
                        case "conscription":
                            Add(CoreVariable.Military, cfg.ConscriptionMilitary);
                            Add(CoreVariable.Unrest, cfg.ConscriptionUnrest);
                            break;
                        case "protectionism":
                            Add(CoreVariable.Trade, cfg.ProtectionTrade);
                            Add(CoreVariable.FoodPrice, cfg.ProtectionPrice);
                            break;
                        case "free_trade":
                            Add(CoreVariable.Trade, cfg.FreeTradeTrade);
                            break;
                        case "ration_relief":
                            Add(CoreVariable.Unrest, cfg.RationUnrest);
                            Add(CoreVariable.FoodPrice, cfg.RationPrice);
                            Add(CoreVariable.Food, cfg.RationFood);
                            break;
                        case "crackdown":
                            Add(CoreVariable.Stability, cfg.CrackdownStability);
                            Add(CoreVariable.Unrest, cfg.CrackdownUnrest);
                            break;
                        case "censorship":
                            Add(CoreVariable.Unrest, CensorUnrest(cfg, w.PolicyMemory.OnSince.TryGetValue(civ.Id + "|" + id, out var since) ? w.Year - since : 0));
                            break;
                    }
                }
            }
        }

        /// <summary>Censorship first stirs unrest, then, as only approved news gets through, calms it below where it started.</summary>
        internal static double CensorUnrest(PolicyConfig cfg, double yearsOn)
        {
            var t = yearsOn / cfg.CensorTurnYears;
            return cfg.CensorUp * Math.Max(0, 1 - t) - cfg.CensorDown * Math.Min(1, t);
        }

        /// <summary>The factor on the attacker's war score from its war policies (static path: <see cref="PolicyEngine.Fixed"/>). 1 when none applies.</summary>
        public static double WarFactor(CivState? attacker)
        {
            if (attacker == null || attacker.Policies.Count == 0)
            {
                return 1;
            }

            var cfg = PolicyEngine.Fixed;
            double factor = 1;
            foreach (var id in attacker.Policies)
            {
                switch (id)
                {
                    case "mobilization": factor *= cfg.WarWillMobilization; break;
                    case "conscription": factor *= cfg.WarWillConscription; break;
                    case "peace_first": factor *= cfg.WarWillPeace; break;
                }
            }

            return factor;
        }

        public static bool RefusesRefugees(CivState? receiver)
        {
            return receiver != null && receiver.Policies.Contains("refugee_refusal");
        }

        /// <summary>The extra pull a civ that welcomes refugees gives foreign migrants; 0 when it does not.</summary>
        public static double Welcome(CivState? receiver)
        {
            return receiver != null && receiver.Policies.Contains("refugee_welcome") ? PolicyEngine.Fixed.WelcomePull : 0;
        }
    }
}
