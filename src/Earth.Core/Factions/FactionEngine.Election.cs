using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    public static partial class FactionEngine
    {
        /// <summary>The faction the people back most (ties by id), with support counted now. Null when factions are off, absent or hidden.</summary>
        public static Faction? ElectionWinner(SimWorld w, SimOptions o, CivState civ) => ElectionWinner(w, o, civ, WarEngine.RegionsOf(w, civ.Id));

        internal static Faction? ElectionWinner(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own)
        {
            var cf = On(o) ? Of(w, civ.Id) : null;
            if (cf == null || cf.Hidden || cf.List.Count == 0)
            {
                return null;
            }

            ComputeSupport(w, o.FactionRules, civ, own, cf, SharpnessOf(o, civ));
            return cf.List.OrderByDescending(f => f.Support).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        }

        internal static void RecordElection(SimWorld w, CivState civ, IReadOnlyList<string> own, Faction winner)
        {
            var ev = TraitEngine.CivEvent(w, "civ.election", civ, own);
            ev.TopInputs.Add(new CausalInput { Name = "winner:" + winner.Id, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "share", Contribution = winner.Support });
            w.Causality.AppendNew("civ", ev);
        }
    }
}
