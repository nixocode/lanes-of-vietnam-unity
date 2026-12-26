using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// What stands in the way of the eye on a map (The Razorback, PLAN §12.151): a box on the ground, x0 to x1 along the
    /// lanes and z0 to z1 across them. A rock (karst boulders, Rock) stops sight and rounds; a bamboo stand stops sight
    /// alone, past BambooSeen metres of it.
    /// </summary>
    public sealed class SightScreen
    {
        public double X0, X1, Z0, Z1;
        public bool Rock;
        /// <summary>A belt of tall grass, bush and young bamboo across a lane at the jungle's end (MatchOptions.Belts, PLAN
        /// §12.190): it stops sight as bamboo does past Tune.BeltNear, and a man up on a post sees over it.</summary>
        public bool Belt;
        public SightScreen Clone() => (SightScreen)MemberwiseClone();
    }

    /// <summary>
    /// Part 2 rule (MatchOptions.Screens): rocks and bamboo cut a map's sightlines short (The Razorback, PLAN §12.151; the
    /// owner, 2026-12-12: "cant see players from miles away").
    ///
    ///   a rock      nobody sees through it, and no round goes through it: it is a wall for the eye and the rifle alike
    ///               (Combat.SmokeBlocks, which every shot asks)
    ///   bamboo      a line through more than BambooSeen metres of a stand is not seen along (Senses.Sees). A round fired
    ///               at a man the squad still knows of goes through it as it would through grass
    ///
    /// A map without screens has nothing for it to do: nothing moves, to the bit. No random draws; plain arithmetic.
    /// </summary>
    public static class SightScreens
    {
        /// <summary>How many metres of the segment from (ax, az) to (bx, bz) lie inside the box (the slab test).</summary>
        public static double Through(SightScreen s, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az;
            double t0 = 0, t1 = 1;
            if (!Slab(ax, dx, s.X0, s.X1, ref t0, ref t1)) return 0;
            if (!Slab(az, dz, s.Z0, s.Z1, ref t0, ref t1)) return 0;
            return (t1 - t0) * Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Narrows [t0, t1] to where a + d t lies between lo and hi; false if nothing is left.</summary>
        private static bool Slab(double a, double d, double lo, double hi, ref double t0, ref double t1)
        {
            if (Math.Abs(d) < 1e-12) return a >= lo && a <= hi;
            double u = (lo - a) / d, v = (hi - a) / d;
            if (u > v) (u, v) = (v, u);
            if (u > t0) t0 = u;
            if (v < t1) t1 = v;
            return t0 < t1;
        }

        /// <summary>Does a rock stand between the two points?</summary>
        public static bool Rock(SimState st, double ax, double az, double bx, double bz)
        {
            for (int i = 0; i < st.Screens.Count; i++)
            {
                var s = st.Screens[i];
                if (s.Rock && Through(s, ax, az, bx, bz) > 1e-6) return true;
            }
            return false;
        }

        /// <summary>Does bamboo hide one point from the other: more than BambooSeen metres of a stand between them?</summary>
        public static bool Bamboo(SimState st, double ax, double az, double bx, double bz, bool over = false)
        {
            for (int i = 0; i < st.Screens.Count; i++)
            {
                var s = st.Screens[i];
                if (s.Rock || (over && s.Belt)) continue;
                // (A belt hides the far end of a lane, not the man across it: a line shorter than BeltNear sees through.)
                if (s.Belt && (bx - ax) * (bx - ax) + (bz - az) * (bz - az) < Tune.BeltNear * Tune.BeltNear) continue;
                if (Through(s, ax, az, bx, bz) > Tune.BambooSeen) return true;
            }
            return false;
        }
    }
}
