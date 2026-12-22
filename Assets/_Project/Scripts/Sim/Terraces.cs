using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// A terrace wall between two lanes (The Razorback, PLAN §12.151): where it runs (z), and the x of the middle of each
    /// stair through it, StairHalf either side. The ground above it is the higher lane's; its top stands WallLip over that.
    /// </summary>
    public sealed class TerraceWall
    {
        public double Z;
        public double[] Stairs = new double[0];
        public TerraceWall Clone() => new TerraceWall { Z = Z, Stairs = (double[])Stairs.Clone() };
    }

    /// <summary>
    /// Part 2 rule (MatchOptions.Terraces): a hillside cut into terraces, a lane on each (The Razorback, PLAN §12.151; the
    /// owner, 2026-12-12: "a new map with more hills ... cant see players from miles away, closer quarters combat").
    ///
    ///   its height   each lane's ground stands its own height over the lowest (MapDef.LaneRise), as far as halfway to
    ///                the next lane: a man is as high as the terrace he is on, whichever squad he is in
    ///   its walls    between two terraces a wall of earth and logs, the height of the one over the other and WallLip
    ///                more. Nobody sees through it: a line over its top is seen, as over the bank between the
    ///                firebase's lanes, and a man at its foot is out of sight of anyone not near its edge
    ///   its stairs   a man goes up or down a wall only at its stairs; at a stair it is open ground, seen through and
    ///                walked
    ///
    /// A map without walls or rises (every map but The Razorback) has nothing for it to do: nothing moves, to the bit. No
    /// random draws; plain arithmetic.
    /// </summary>
    public static class Terraces
    {
        /// <summary>The lane whose terrace (x, z) is on: the nearest lane.</summary>
        public static int LaneAt(SimState st, double z)
        {
            int best = 0;
            double bd = double.MaxValue;
            for (int i = 0; i < st.Lanes.Length; i++)
            {
                double d = Math.Abs(z - st.Lanes[i]);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>How high the terrace at z stands over the lowest: its lane's rise.</summary>
        public static double Rise(SimState st, double z)
        {
            if (st.LaneRise == null) return 0;
            int lane = LaneAt(st, z);
            return lane < st.LaneRise.Length ? st.LaneRise[lane] : 0;
        }

        /// <summary>The ground at (x, z) as the terraces have it: the terrace's rise, the steps of its lane passed, its hills.</summary>
        public static double Ground(SimState st, double x, double z)
        {
            int lane = LaneAt(st, z);
            double h = st.LaneRise != null && lane < st.LaneRise.Length ? st.LaneRise[lane] : 0;
            for (int i = 0; i < st.Steps.Count; i++)
            {
                var s = st.Steps[i];
                if (s.Lane == lane && (s.Rise > 0 ? x >= s.X : x <= s.X)) h += Math.Abs(s.Rise);
            }
            if (st.Hills.Count > 0) h += Slopes.At(st.Hills, x, z);
            return h;
        }

        /// <summary>Is x at one of the wall's stairs?</summary>
        public static bool AtStair(TerraceWall w, double x)
        {
            foreach (var s in w.Stairs) if (Math.Abs(x - s) <= Tune.StairHalf) return true;
            return false;
        }

        /// <summary>
        /// Can a see b over every wall between them? Where the line crosses a wall away from its stairs, it has to pass over
        /// the wall's top: the higher terrace's ground there and WallLip more.
        /// </summary>
        public static bool Sightline(SimState st, Man a, Man b)
        {
            for (int i = 0; i < st.Walls.Count; i++)
            {
                var w = st.Walls[i];
                double za = a.Z - w.Z, zb = b.Z - w.Z;
                if (za * zb >= 0) continue;
                double t = za / (za - zb);
                double x = a.X + (b.X - a.X) * t;
                if (AtStair(w, x)) continue;
                double eyes = Ground(st, a.X, a.Z) + Gunnery.Eyes(a.Posture) + a.High;
                double top = Ground(st, b.X, b.Z) + Gunnery.Top(b.Posture) + b.High;
                double line = eyes + (top - eyes) * t;
                double wall = Math.Max(Ground(st, x, w.Z + 0.5), Ground(st, x, w.Z - 0.5)) + Tune.WallLip;
                if (line <= wall) return false;
            }
            return true;
        }

        /// <summary>
        /// A man's step, kept off the walls: a step from (wasX, wasZ) that would take him over a wall away from its stairs
        /// leaves him on his own side of it, his step along it kept.
        /// </summary>
        public static void Keep(SimState st, Man m, double wasX, double wasZ)
        {
            for (int i = 0; i < st.Walls.Count; i++)
            {
                var w = st.Walls[i];
                double za = wasZ - w.Z, zb = m.Z - w.Z;
                if (za == 0) continue;
                if (za * zb > 0)
                {
                    // (Closer to it than the lip away from its stairs: on the lip, or a man pressed to a wall would be
                    // put back on it every other tick and shiver 4 cm.)
                    if (Math.Abs(zb) < 0.05 && Math.Abs(za) >= Math.Abs(zb) && !AtStair(w, m.X)) m.Z = w.Z + (za > 0 ? 0.05 : -0.05);
                    continue;
                }
                // (Crossing it: where along it does he cross?)
                double t = za / (za - zb);
                double x = wasX + (m.X - wasX) * t;
                if (AtStair(w, x)) continue;
                m.Z = w.Z + (za > 0 ? 0.05 : -0.05);
            }
        }
    }
}
