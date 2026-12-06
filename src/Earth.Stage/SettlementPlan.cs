using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Rng;

namespace Earth.Stage
{
    /// <summary>
    /// A settlement's buildings from its fixed slots: the first slots in the civ's own cells until the houses are shown
    /// (a hamlet: the first farm–house pairs of the farmstead; a prehistoric town or city: its camp). What stands in a slot
    /// follows the town's size: the palace and first temple always, other special buildings only once the town has the
    /// houses they need (see <see cref="Needs"/>), the rest houses; props at most one per three houses. The model is picked by
    /// the building id and each building faces its slot's way, so growth adds at the edge and a new stage swaps models in place.
    /// </summary>
    public static class SettlementPlan
    {
        private const double H = VillagePlan.HouseSize;

        /// <summary>
        /// Special buildings by stage: the kind, the houses the town needs before it has one, and the houses more for each
        /// further one (0: never another), tried in this order. The first entry also takes a town's first core slot.
        /// </summary>
        private static readonly (string Kind, int From, int Each)[] PrehistoryNeeds =
            { ("shrine", 0, 0), ("granary", 4, 0), ("workshop", 6, 0), ("longhouse", 8, 0) };

        private static readonly (string Kind, int From, int Each)[] MedievalNeeds =
            { ("temple", 0, 0), ("market", 6, 0), ("blacksmith", 8, 0), ("mill", 10, 0), ("barracks", 15, 0), ("tower", 20, 0), ("farm", 12, 0) };

        private static readonly (string Kind, int From, int Each)[] LaterNeeds =
            { ("temple", 0, 40), ("market", 4, 30), ("workshop", 6, 25), ("townhouse", 8, 6), ("mill", 10, 0), ("farm", 12, 0), ("school", 14, 0) };

        private static readonly (string Kind, int From, int Each)[] ModernNeeds =
        {
            ("temple", 0, 0), ("market", 4, 30), ("workshop", 6, 20), ("townhouse", 7, 5), ("school", 8, 30), ("hospital", 10, 0),
            ("station", 14, 0), ("skyscraper", 18, 8), ("stadium", 24, 0), ("power", 28, 0), ("airport", 32, 0), ("datacenter", 36, 0),
        };

        /// <summary>From the Middle Ages on a hamlet is a village laid out like a small town; a farm first, so it has fields.</summary>
        private static readonly (string Kind, int From, int Each)[] VillageNeeds = { ("farm", 0, 4), ("temple", 6, 0) };

        private static readonly string[] PrehistoryProps = { "campfire", "palisade" };
        private static readonly string[] LaterProps = { "well", "haystack", "woodpile", "cart", "barrels" };

        public static (string Kind, int From, int Each)[] Needs(CivStage stage) =>
            stage == CivStage.Prehistory ? PrehistoryNeeds : stage == CivStage.Medieval ? MedievalNeeds
            : stage == CivStage.EarlyModern ? LaterNeeds : ModernNeeds;

        /// <summary>houses: City and Town houses, Hamlet farm–house pairs (1–3; a village from the Middle Ages on has 2–4 houses per pair). ownCell: may it stand in that cell. onRoad(point, radius): is it on a road.</summary>
        public static Settlement Build(Site site, Tier tier, int houses, CivStage stage, string group, BuildingManifest manifest, long seed,
            Func<string, bool> ownCell, Func<GeoPoint, double, bool> onRoad, Func<GeoPoint, string?> cellAt)
        {
            var early = stage == CivStage.Prehistory;
            var shown = new List<(Slot Slot, string[] Kinds, bool House)>();
            var village = tier == Tier.Hamlet && !early;
            if (village)
            {
                // Houses per farm–house pair grow with the age.
                houses *= stage == CivStage.Medieval ? 2 : stage == CivStage.EarlyModern ? 3 : 4;
            }

            if (tier == Tier.Hamlet && early)
            {
                shown.AddRange(site.Farmstead.Where(s => s.Index < 2 * houses && ownCell(s.CellId))
                    .Select(s => (s, new[] { s.Role == SlotRole.Farm ? (early ? "hut" : "farm") : (early ? "hut" : "house") }, s.Role == SlotRole.House)));
            }
            else
            {
                var needs = village ? VillageNeeds : Needs(stage);
                var had = new Dictionary<string, int>(StringComparer.Ordinal);
                var count = 0;
                var props = 0;

                // The next special kind the town is big enough for, or null.
                string? Special()
                {
                    foreach (var (kind, from, each) in needs)
                    {
                        had.TryGetValue(kind, out var n);
                        // A kind with no model for this age (a datacenter before the present) takes no slot.
                        if ((n == 0 || each > 0) && houses >= from + n * each && manifest.Pick(kind, stage, group).Count > 0)
                        {
                            had[kind] = n + 1;
                            return kind;
                        }
                    }

                    return null;
                }

                foreach (var slot in early ? site.Camp : site.Slots)
                {
                    if (count == houses)
                    {
                        break;
                    }

                    if (!ownCell(slot.CellId))
                    {
                        continue;
                    }

                    string? kind;
                    switch (slot.Role)
                    {
                        case SlotRole.Core when slot.Index == 0 && tier == Tier.City:
                            shown.Add((slot, early ? new[] { "longhouse" } : new[] { "palace", "castle" }, false));
                            if (early)
                            {
                                had["longhouse"] = 1;
                            }

                            continue;
                        case SlotRole.Core:
                        case SlotRole.Special:
                            kind = Special();
                            break;
                        case SlotRole.Prop:
                            if (3 * (props + 1) > houses)
                            {
                                continue;
                            }

                            var table = early ? PrehistoryProps : LaterProps;
                            shown.Add((slot, new[] { table[props++ % table.Length] }, false));
                            continue;
                        default:
                            kind = null;
                            break;
                    }

                    if (kind != null)
                    {
                        shown.Add((slot, new[] { kind }, kind == "townhouse"));
                    }
                    else
                    {
                        shown.Add((slot, new[] { early ? "hut" : "house" }, true));
                    }

                    if (shown[shown.Count - 1].House)
                    {
                        count++;
                    }
                }
            }

            var prefix = tier == Tier.Hamlet && early ? "h" : early ? "c" : "";
            var buildings = new List<StageBuilding>();
            var standingHouses = 0;
            foreach (var (slot, kinds, house) in shown)
            {
                var id = $"{site.CellId}/{prefix}{slot.Index}";
                var variants = kinds.Select(k => manifest.Pick(k, stage, group)).FirstOrDefault(v => v.Count > 0);
                if (variants == null || onRoad(slot.At, slot.Radius))
                {
                    continue;
                }

                var entry = variants[(int)(StableHash.Fnv1a64($"{seed}:{id}") % (ulong)variants.Count)];
                buildings.Add(new StageBuilding(id, entry.Kind, entry.Id, slot.At, slot.Radius, Turn(slot.FacingDeg), slot.CellId));
                if (house)
                {
                    standingHouses++;
                }
            }

            var radius = tier == Tier.Hamlet && early ? 2 * H : (shown.Count == 0 ? 0 : shown.Max(s => Math.Sqrt(s.Slot.East * s.Slot.East + s.Slot.North * s.Slot.North))) + H;
            return new Settlement(site.CellId, tier, standingHouses, site.Centre, radius, site.FullRadius, buildings,
                VillageGround.Plan(buildings, site.Centre, radius, stage, group, seed, cellAt, onRoad));
        }

        /// <summary>The building's turn (clockwise from north, as the stage stands buildings) for a facing east 0°, north 90°.</summary>
        public static double Turn(double facingDeg) => ((90 - facingDeg) % 360 + 360) % 360;
    }
}
