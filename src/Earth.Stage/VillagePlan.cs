using System;
using Earth.Core.Rng;

namespace Earth.Stage
{
    /// <summary>
    /// House-size units and a cell's settlement centre: <see cref="Anchor"/> is a seeded spot in the cell, not its centre,
    /// so settlements of neighbouring cells do not line up. <see cref="Houses"/> grows by three per tenfold people, since
    /// cell populations differ by orders of magnitude between eras.
    /// </summary>
    public static class VillagePlan
    {
        public const double HouseSize = 0.006;
        /// <summary>A cell this populous gets one house; every tenfold more adds HousesPerTenfold.</summary>
        public const double OneHouse = 100;
        public const double HousesPerTenfold = 3;
        public const int MaxHouses = 12;

        /// <summary>How far from the cell's centre a village may sit.</summary>
        public const double MaxShift = 6 * HouseSize;

        /// <summary>The village's centre: a seeded point within MaxShift of the cell's centre with room around it, else the centre.</summary>
        public static (double East, double North) Anchor(long seed, string cellId, Func<double, double, bool> inside)
        {
            var random = new Random((int)StableHash.Fnv1a64($"{seed}:{cellId}:anchor"));
            for (var t = 0; t < 20; t++)
            {
                var angle = random.NextDouble() * 2 * Math.PI;
                var r = MaxShift * Math.Sqrt(random.NextDouble());
                var (e, n) = (r * Math.Cos(angle), r * Math.Sin(angle));
                if (inside(e, n) && inside(e + 2 * HouseSize, n) && inside(e - 2 * HouseSize, n) && inside(e, n + 2 * HouseSize) && inside(e, n - 2 * HouseSize))
                {
                    return (e, n);
                }
            }

            return (0, 0);
        }

        public static int Houses(double population) =>
            Math.Max(1, Math.Min(MaxHouses, 1 + (int)Math.Round(HousesPerTenfold * Math.Log10(Math.Max(population, 1) / OneHouse))));
    }
}
