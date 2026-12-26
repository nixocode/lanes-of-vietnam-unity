using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Skirt, PLAN §12.204): men go round a carrier, and nobody's place is under one.
    ///
    /// A carrier drives down the middle of its lane to the front of the cover its squad goes to, and stands there, on the front places
    /// of it. Nobody is let into its hull (Armour.Keep): a man whose step would take him into it stops at its end, or goes along its
    /// side. But nothing sent him round it. A man coming up the lane behind it walked on the spot against it for as long as it stood
    /// there, for more than three minutes at the worst, and those who came after him stood in the open behind him; and so did a man
    /// whose place in the cover was one of those it stood on.
    ///
    ///   round it   with a carrier on the straight way to where he is making for, a man goes by the corner of it that makes the
    ///              shortest way: his own side's, the enemy's, or a burnt-out one
    ///   under it   a place in cover that a carrier has stopped on is nobody's, and its own squad leaves the front of the cover to it on
    ///              the way there. Nobody stops there who has no place in cover either: he stops by its side or behind it, whichever is
    ///              nearer, and not in front of it
    ///   on it      the man at its gun is on it: he takes no place in the cover, and none in the file
    ///
    /// The same for both sides. No random draws. Off, the match is what it was to the bit.
    /// </summary>
    public static class Skirt
    {
        /// <summary>
        /// After the men have moved, and the carriers: how long each has stood where it is. (Its squad's anchor drifts a hand's breadth
        /// or two as its men come and go, and the carrier after it: that is not driving off.)
        /// </summary>
        internal static void Tick(Vehicle v)
        {
            if (Math.Abs(v.X - v.StoodX) > Tune.SkirtDrift) { v.StoodX = v.X; v.Stood = 0; }
            else v.Stood++;
        }

        /// <summary>Is it standing: stopped for a second or more, or for good?</summary>
        private static bool Stands(Vehicle v) => v.Disabled || v.Destroyed || v.Stood >= Tune.SkirtStands;

        /// <summary>Is he the man at a carrier's gun?</summary>
        internal static bool On(SimState st, Man m) => st.Skirt && Armour.Mount(st, m) != null;

        /// <summary>Is that point under a carrier that is standing, or up against it?</summary>
        public static bool Under(SimState st, double x, double z)
        {
            if (!st.Skirt) return false;
            for (int i = 0; i < st.Vehicles.Count; i++)
                if (Stands(st.Vehicles[i]) && Armour.FromHull(st.Vehicles[i], x, z) < Tune.SkirtClear) return true;
            return false;
        }

        /// <summary>
        /// Is that place in cover, as the side has them, under a carrier that is standing on it? (Or, asked for its own squad, going
        /// there with it.)
        /// </summary>
        public static bool Under(SimState st, Cover c, Side side, int k, int squad)
        {
            if (!st.Skirt || st.Vehicles.Count == 0) return false;
            var at = Fieldcraft.PlaceOf(c, k, Combat.Advance(st, side), Nook.Side(k));
            for (int i = 0; i < st.Vehicles.Count; i++)
            {
                var v = st.Vehicles[i];
                double x = v.X;
                if (!Stands(v))
                {
                    if (v.Squad != squad || st.Squads[squad].GoalCover != c.Id && st.Squads[squad].BoundCover != c.Id) continue;
                    x = Fieldcraft.StopX(c, Combat.Advance(st, v.Side));
                }
                if (Math.Abs(at.X - x) < Tune.HullHalfLength + Tune.SkirtClear && Math.Abs(at.Z - v.Z) < Tune.HullHalfWidth + Tune.SkirtClear) return true;
            }
            return false;
        }

        /// <summary>How many of that cover's places are lost to the squad under one, besides those another squad of its side has (Fieldcraft.FreePlaces has left those out).</summary>
        internal static int Lost(SimState st, Cover c, Side side, int squad)
        {
            if (!st.Skirt || st.Vehicles.Count == 0) return 0;
            int n = 0;
            for (int k = 0; k < c.Capacity; k++)
            {
                if (!Under(st, c, side, k, squad)) continue;
                bool taken = false;
                for (int i = 0; i < st.Men.Count && !taken; i++)
                {
                    var o = st.Men[i];
                    taken = o.Alive && o.Side == side && o.Squad != squad && o.PlaceCover == c.Id && o.Place == k;
                }
                if (!taken) n++;
            }
            return n;
        }

        /// <summary>The men of a squad whose places in cover are under one give them up, and so does the man at its gun.</summary>
        public static void Leave(SimState st, IReadOnlyList<Man> live)
        {
            if (!st.Skirt || st.Vehicles.Count == 0) return;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                if (m.Place < 0 || m.PlaceCover < 0 || !On(st, m) && !Under(st, st.Cover[m.PlaceCover], m.Side, m.Place, m.Squad)) continue;
                m.Place = -1; m.PlaceCover = -1; m.Nook = false;
            }
        }

        /// <summary>
        /// Where he is to stop, if that is under a carrier that is standing, or under one of the enemy's at all (his own he goes on
        /// with): out from under it, by its side or behind it, whichever is nearer (behind it from his own end of the map: the enemy's
        /// too).
        /// </summary>
        public static void Out(SimState st, Man m, double dir, ref double tx, ref double tz)
        {
            for (int i = 0; i < st.Vehicles.Count; i++)
            {
                var v = st.Vehicles[i];
                if (!Stands(v) && v.Side == m.Side || Armour.FromHull(v, tx, tz) >= Tune.SkirtClear) continue;
                var h = Hull(st, v);
                double back = dir > 0 ? h.X0 - Tune.SkirtRoom : h.X1 + Tune.SkirtRoom;
                double side = tz > v.Z || tz == v.Z && m.Id % 2 == 0 ? h.Z1 + Tune.SkirtRoom : h.Z0 - Tune.SkirtRoom;
                if (Math.Abs(side - tz) <= Math.Abs(back - tx)) tz = side; else tx = back;
                return;
            }
        }

        /// <summary>
        /// The way to where he is making for (tx, tz), if a carrier is on it: by the corner of it that makes the shortest way round, as
        /// far off in that direction as the whole of that way is long (how he goes, and whether he sets off at all, is by how far it is).
        /// Unchanged with none in his way, and if where he is making for is under it: it is driving on, and he with it.
        /// </summary>
        public static void Round(SimState st, Man m, ref double tx, ref double tz)
        {
            Box hull = default;
            double near = double.PositiveInfinity;
            for (int i = 0; i < st.Vehicles.Count; i++)
            {
                var v = st.Vehicles[i];
                if (v.Gunner == m.Id && !v.Destroyed) return;
                var h = Hull(st, v);
                if (Inside(h, tx, tz) || !Crosses(h, m.X, m.Z, tx, tz, out double at) || at >= near) continue;
                near = at; hull = h;
            }
            if (double.IsPositiveInfinity(near)) return;
            // (Its corners in turn: the two at the end toward his own side first, and of those the one on the side his number says.)
            double dir = Combat.Advance(st, m.Side), way = double.PositiveInfinity, cx = 0, cz = 0;
            for (int k = 0; k < 4; k++)
            {
                Corner(hull, dir, m.Id, k, out double x, out double z);
                double to = JsMath.Hypot(x - m.X, z - m.Z);
                if (to < 0.02 || Crosses(hull, m.X, m.Z, x, z, out _)) continue;
                double on = double.PositiveInfinity;
                if (!Crosses(hull, x, z, tx, tz, out _)) on = JsMath.Hypot(tx - x, tz - z);
                else
                    for (int j = 1; j <= 2; j++)
                    {
                        // (On by the corner next to it, on the same side of the carrier or at the same end.)
                        Corner(hull, dir, m.Id, k ^ j, out double nx, out double nz);
                        if (Crosses(hull, nx, nz, tx, tz, out _)) continue;
                        on = Math.Min(on, JsMath.Hypot(nx - x, nz - z) + JsMath.Hypot(tx - nx, tz - nz));
                    }
                if (to + on >= way - 1e-9) continue;
                way = to + on;
                cx = (x - m.X) / to; cz = (z - m.Z) / to;
            }
            if (double.IsPositiveInfinity(way)) return;
            tx = m.X + cx * way;
            tz = m.Z + cz * way;
        }

        /// <summary>Is a carrier on the straight way between these two points?</summary>
        internal static bool Between(SimState st, double ax, double az, double bx, double bz)
        {
            if (!st.Skirt) return false;
            for (int i = 0; i < st.Vehicles.Count; i++)
                if (Crosses(Hull(st, st.Vehicles[i]), ax, az, bx, bz, out _)) return true;
            return false;
        }

        // --- a hull on the ground -----------------------------------------------------------------

        private struct Box
        {
            public double X0, X1, Z0, Z1;

            /// <summary>How far out from it, along the lane or across it, the edge of a bigger box is that has the point on it (0: on the hull or in it).</summary>
            public double Off(double x, double z) => Math.Max(0, Math.Max(Math.Max(X0 - x, x - X1), Math.Max(Z0 - z, z - Z1)));
        }

        private static bool Inside(Box h, double x, double z) => x > h.X0 && x < h.X1 && z > h.Z0 && z < h.Z1;

        /// <summary>A carrier's hull, with any other in its lane too close to it for a man to go between them.</summary>
        private static Box Hull(SimState st, Vehicle v)
        {
            var h = new Box { X0 = v.X - Tune.HullHalfLength, X1 = v.X + Tune.HullHalfLength, Z0 = v.Z - Tune.HullHalfWidth, Z1 = v.Z + Tune.HullHalfWidth };
            for (int turn = 1; turn < st.Vehicles.Count; turn++)
                for (int i = 0; i < st.Vehicles.Count; i++)
                {
                    var o = st.Vehicles[i];
                    double x0 = o.X - Tune.HullHalfLength, x1 = o.X + Tune.HullHalfLength;
                    if (o.Lane != v.Lane || x0 > h.X1 + Tune.SkirtRoom * 2 || x1 < h.X0 - Tune.SkirtRoom * 2) continue;
                    h.X0 = Math.Min(h.X0, x0); h.X1 = Math.Max(h.X1, x1);
                }
            return h;
        }

        /// <summary>One of its corners, SkirtRoom off it: 0 and 1 at the end toward his own side, 2 and 3 at the far end; 0 and 2 on one side of it, by his number, 1 and 3 on the other.</summary>
        private static void Corner(Box h, double dir, int id, int k, out double x, out double z)
        {
            bool west = (k & 2) == 0 ? dir > 0 : dir < 0;
            x = west ? h.X0 - Tune.SkirtRoom : h.X1 + Tune.SkirtRoom;
            z = ((k & 1) + id) % 2 == 0 ? h.Z1 + Tune.SkirtRoom : h.Z0 - Tune.SkirtRoom;
        }

        /// <summary>
        /// Does the straight way from a to b come within SkirtClear of it (or, with a or b nearer it than that, nearer than they are)?
        /// And how far along the way that is, 0 to 1.
        /// </summary>
        private static bool Crosses(Box h, double ax, double az, double bx, double bz, out double at)
        {
            double off = Math.Min(Tune.SkirtClear, Math.Min(h.Off(ax, az), h.Off(bx, bz))), to = 1;
            at = 0;
            return Slab(ax, bx - ax, h.X0 - off, h.X1 + off, ref at, ref to) && Slab(az, bz - az, h.Z0 - off, h.Z1 + off, ref at, ref to);
        }

        private static bool Slab(double a, double d, double lo, double hi, ref double from, ref double to)
        {
            if (Math.Abs(d) < 1e-9) return a > lo + 1e-9 && a < hi - 1e-9;
            double s = (lo - a) / d, t = (hi - a) / d;
            from = Math.Max(from, Math.Min(s, t)); to = Math.Min(to, Math.Max(s, t));
            // (Touching it at a corner or going along its edge is not through it.)
            return to - from > 1e-9;
        }
    }
}
