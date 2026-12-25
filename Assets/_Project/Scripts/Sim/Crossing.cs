using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Crossing, PLAN §12.190): the man the player walks changes lanes. The owner, 2026-12-25: "work
    /// on switching lanes in third person as well".
    ///
    /// He could always walk over (but at The Razorback's walls, where he has to find the stairs); the match did not follow him.
    /// He went on being in his squad's lane wherever he stood: the men beside him took him for a man of the next lane and shot
    /// at anyone else first, the river he waded was his old lane's, and his squad, brought over "on me", walked back the moment
    /// he let go of it or gave it an order.
    ///
    ///   his lane      is the one he stands in, once he is a good way nearer it than the last (a LaneCrossed event says so)
    ///   his squad     "on me", it is in that lane when most of it is, or when he gives it an order or lets go of it there: it
    ///                 looks for its cover there, and fights there
    ///   the walls     a man whose place is on another terrace goes round by the stair that makes his way shortest
    ///
    /// Only for a man taken, his squad, and a man with a wall between him and his place. No random draws. Off, the match is
    /// what it was to the bit.
    /// </summary>
    public static class Crossing
    {
        /// <summary>The lane a man is in: his squad's, but for the man the player walks (and one let go on his own, till he is back), who is in the one he stands in.</summary>
        public static int Lane(SimState st, Man m) => m.InLane >= 0 ? m.InLane : st.Squads[m.Squad].Lane;

        /// <summary>The tick's lanes, before anyone looks: the walked man's, by where he stands, and his squad's, by where most of it does.</summary>
        internal static void Step(SimState st)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || !(m.Held || m.Lone)) { m.InLane = -1; continue; }
                var sq = st.Squads[m.Squad];
                int was = Lane(st, m), at = Terraces.LaneAt(st, m.Z);
                m.InLane = was;
                if (at != was && Math.Abs(m.Z - st.Lanes[at]) + Tune.LaneNearer <= Math.Abs(m.Z - st.Lanes[was]))
                {
                    m.InLane = at;
                    if (m.Held) Say(st, m, sq);
                }
                if (!m.Held || !sq.OnMe || m.InLane == sq.Lane) continue;
                int over = 0, men = 0;
                for (int k = 0; k < st.Men.Count; k++)
                {
                    var o = st.Men[k];
                    if (!o.Alive || o.Squad != sq.Id) continue;
                    men++;
                    if (Terraces.LaneAt(st, o.Z) == m.InLane) over++;
                }
                if (over * 2 > men) { Over(st, sq, m.InLane); Say(st, m, sq); }
            }
        }

        private static void Say(SimState st, Man m, Squad sq)
            => st.Events.Add(new SimEvent
            {
                Kind = EventKind.LaneCrossed, Tick = st.Tick, Side = m.Side, Id = m.Id, Rounds = m.InLane,
                Target = sq.Lane == m.InLane ? sq.Id : (int?)null, X = m.X, Z = m.Z,
            });

        /// <summary>
        /// The player lets go of his squad (an order to it, "on me" off, its man given back): it is his to place, and he has
        /// placed it in the lane he is in.
        /// </summary>
        internal static void Leave(SimState st, Squad sq)
        {
            if (!st.Crossing || !sq.OnMe) return;
            int id = Possess.HeldBy(st, sq.Side);
            if (id < 0 || !st.Men[id].Alive || st.Men[id].Squad != sq.Id || st.Men[id].InLane < 0) return;
            Over(st, sq, st.Men[id].InLane);
        }

        /// <summary>The squad is in this lane now: what it meant to do in the one it has left is over, and it thinks again.</summary>
        private static void Over(SimState st, Squad sq, int lane)
        {
            if (sq.Lane == lane) return;
            sq.Lane = lane;
            for (int i = 0; i < st.Men.Count; i++)
                if (st.Men[i].Squad == sq.Id) { st.Men[i].Place = -1; st.Men[i].PlaceCover = -1; }
            sq.Target = -1; sq.Held = 0;
            sq.GoalCover = -1; sq.GoalKind = -1; sq.GoalSince = Senses.Never;
            sq.BoundCover = -2;
        }

        /// <summary>
        /// The way to his place (tx, tz) with a terrace's wall between: to the foot of the stair that makes it shortest, then up it.
        /// Unchanged with no wall in the way, or a stair where he would cross it.
        /// </summary>
        internal static void Round(SimState st, Man m, ref double tx, ref double tz)
        {
            TerraceWall wall = null;
            double near = double.PositiveInfinity;
            for (int i = 0; i < st.Walls.Count; i++)
            {
                var w = st.Walls[i];
                double za = m.Z - w.Z, zb = tz - w.Z;
                if (za * zb >= 0 || Math.Abs(za) >= near) continue;
                wall = w; near = Math.Abs(za);
            }
            if (wall == null || wall.Stairs.Length == 0) return;
            double a = m.Z - wall.Z, b = tz - wall.Z;
            if (Terraces.AtStair(wall, m.X + (tx - m.X) * (a / (a - b)))) return;
            double stair = 0, way = double.PositiveInfinity;
            foreach (double s in wall.Stairs)
            {
                double d = Math.Abs(m.X - s) + Math.Abs(tx - s);
                if (d < way) { way = d; stair = s; }
            }
            double side = a > 0 ? 1 : -1;
            // (At its foot he goes up it; before that, to its foot.)
            tz = wall.Z + (Math.Abs(m.X - stair) <= Tune.StairHalf * 0.5 ? -side : side) * Tune.StairFoot;
            tx = stair;
        }

        /// <summary>
        /// For the view: where the walked man can get to that lane from here, if a terrace's wall is in his way: the foot of the
        /// nearest stair through the first wall between. False if nothing is.
        /// </summary>
        public static bool Stair(SimState st, Man m, int lane, out double x, out double z)
        {
            x = m.X; z = lane >= 0 && lane < st.Lanes.Length ? st.Lanes[lane] : m.Z;
            double tx = x, tz = z;
            Round(st, m, ref tx, ref tz);
            bool walled = tx != x || tz != z;
            x = tx; z = tz;
            return walled;
        }
    }
}
