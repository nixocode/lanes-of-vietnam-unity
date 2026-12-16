using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>A cave mouth a side musters from (The Razorback's PAVN, PLAN §12.151): whose, which lane it opens on, and where.</summary>
    public sealed class Cave
    {
        public Side Side;
        public int Lane;
        public double X;
        /// <summary>
        /// Across the lanes, where its mouth is (PLAN §12.155): a squad raised at it comes on there and walks out to its lane, as
        /// a cave's men come out of it. NaN: on the lane's middle, as the first musters did (5.5 m out on the trail in front of the
        /// mouth, the Mac's captures of 2026-12-16).
        /// </summary>
        public double Z = double.NaN;
        public Cave Clone() => (Cave)MemberwiseClone();
    }

    /// <summary>
    /// Part 2 rule (MatchOptions.Rally; on a map that musters forward, MapDef.Rally): a squad comes into the fight where its
    /// side holds ground, not at the map's end (The Razorback, PLAN §12.151; the owner, 2026-12-12: "quicker respawns").
    ///
    ///   a rally      in a lane, the position of its side's furthest forward that a man of the side is in, with no enemy
    ///                within RallyClear of it: the squad musters RallyBack behind it
    ///   a cave       a mouth of the side's own (MapDef.Caves) with no enemy within RallyClear of it: the squad comes out
    ///                of it. Take the ground in front of a cave and it is shut
    ///   otherwise    the map's end, as always
    ///
    /// The furthest forward of them is the one. It is the computer's musters and the player's cards alike. No random
    /// draws, no state of its own: on a map without it every muster is where it was, to the bit.
    /// </summary>
    public static class Rally
    {
        /// <summary>Where a squad of the side raised now in the lane comes on: x along the lane.</summary>
        public static double EntryX(SimState st, Side side, int lane)
        {
            double dir = Combat.Advance(st, side);
            double edge = dir == 1 ? -st.HalfLength * 0.92 : st.HalfLength * 0.92;
            if (!st.Rally) return edge;
            double best = edge;
            double laneZ = st.Lanes[lane];
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (Terraces.LaneAt(st, c.Z) != lane) continue;
                double x = c.X - dir * Tune.RallyBack;
                if ((x - best) * dir <= 0 || !Held(st, side, c.Id) || !Clear(st, side, c.X, c.Z)) continue;
                best = x;
            }
            for (int i = 0; i < st.Caves.Count; i++)
            {
                var k = st.Caves[i];
                if (k.Side != side || k.Lane != lane || (k.X - best) * dir <= 0 || !Clear(st, side, k.X, laneZ)) continue;
                best = k.X;
            }
            return best;
        }

        /// <summary>
        /// A squad just raised at the x where it came on: if that is one of its side's caves in its lane with a mouth (Cave.Z), its men
        /// come on in the mouth, drawn in to it, and walk out to the lane from there. Nothing on a map without such a cave.
        /// </summary>
        public static void OutOfCave(SimState st, Squad sq, double x)
        {
            if (!st.Rally) return;
            for (int i = 0; i < st.Caves.Count; i++)
            {
                var k = st.Caves[i];
                if (k.Side != sq.Side || k.Lane != sq.Lane || k.X != x || double.IsNaN(k.Z)) continue;
                double laneZ = st.Lanes[sq.Lane];
                foreach (var m in Squads.Roster(st, sq.Id))
                {
                    // (Along the lane too: a file 1.3 m apart came on trailing 4 m past a mouth 4.4 m wide, into the rock.)
                    m.Z = k.Z + (m.Z - laneZ) * Tune.CaveFile;
                    m.X = k.X + (m.X - k.X) * Tune.CaveFile;
                }
                return;
            }
        }

        /// <summary>Is a man of the side in the position, alive?</summary>
        public static bool Held(SimState st, Side side, int cover)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (m.Alive && m.Side == side && m.Cover == cover) return true;
            }
            return false;
        }

        /// <summary>Is no enemy alive within RallyClear of (x, z)?</summary>
        public static bool Clear(SimState st, Side side, double x, double z)
        {
            double r2 = Tune.RallyClear * Tune.RallyClear;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Side == side) continue;
                double dx = m.X - x, dz = m.Z - z;
                if (dx * dx + dz * dz < r2) return false;
            }
            return true;
        }
    }
}
