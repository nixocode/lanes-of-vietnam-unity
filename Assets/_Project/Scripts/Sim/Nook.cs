using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Nook, PLAN §12.202): each man finds the cover by him. The mind sends a squad to a piece of cover
    /// with room for it, or has it hold in the open; and in the open its men lay where they were, with a shell hole or a bank a
    /// place was free in a pace or two off.
    /// </summary>
    public static class Nook
    {
        /// <summary>The man's formation (Man.GoKind): in a place in cover he found by him, not his squad's.</summary>
        public const byte Own = 10;

        /// <summary>For each man who is to stop in the open, the nearest free place in cover by where he is to stop.</summary>
        public static void Take(SimState st, Squad sq, IReadOnlyList<Man> live, List<Slot> into, double dir)
        {
            bool fight = sq.Order != Order.Fallback && (sq.Task != SquadTask.March || Senses.InContact(sq));
            bool holds = sq.Way == Way.Hold, bounds = sq.Way == Way.Bound && sq.BoundCover == -1;
            for (int i = 0; i < live.Count && i < into.Count; i++)
            {
                var m = live[i];
                var at = into[i];
                double x = at.X, z = at.Z;
                bool may = fight && !m.Held && !m.Lone && !Refuse.Turned(m);
                // Pinned in the open on his way somewhere, whatever his squad is doing: by him, and he keeps it till the worst is over.
                bool pinned = m.Pin >= (m.Nook ? 0.5 : 1) * Tune.PinDrop && (m.Nook || m.Cover < 0), here = pinned;
                switch (m.GoKind)
                {
                    // His squad's cover has a place for him.
                    case 2:
                    case 3:
                        if (may && pinned && JsMath.Hypot(x - m.X, z - m.Z) > Tune.NookStay) break;
                        m.Nook = false;
                        continue;
                    // His half stays, where he is. (In his squad's cover, he has his place.)
                    case 1: may &= m.Nook || m.Place < 0; here = true; break;
                    // Holding in the open, near his place on the line: he lies where he is.
                    case 7: into[i] = new Slot { X = m.X, Z = m.Z }; here = true; break;
                    // Behind a cover that is full: by his place in the file.
                    case 4: here |= holds; break;
                    // On the line: by his place in it; and by halves, by where that will be when his half gets there.
                    case 6:
                        if (bounds) { x += sq.BoundX - sq.AnchorX; z += sq.BoundZ - sq.AnchorZ; }
                        else may &= holds || pinned;
                        here |= holds;
                        break;
                    default: may &= pinned; break;
                }
                if (!may) { Leave(m); continue; }
                bool stays = m.GoKind == 1 || pinned;
                // (He keeps it while his half stays or he is pinned; and else until his place on the line is as far off as he would lie from that, and it from him.)
                if (m.Nook && (m.Place < 0 || m.PlaceCover < 0 || !Good(st, sq, st.Cover[m.PlaceCover], dir)
                               || !stays && Off(st, m, dir, x, z) > Tune.NookNear + Tune.MindHere)) Leave(m);
                // (By where he is, if that is near enough his place; and else by that.)
                double near = stays ? Tune.NookStay : Tune.NookNear, back = stays ? Tune.NookStayBack : Tune.NookBack;
                if (!m.Nook && !(here && Find(st, live, sq, m, dir, m.X, m.Z, near, back, stays ? m.X : x, stays ? m.Z : z))
                    && (stays || !Find(st, live, sq, m, dir, x, z, near, back, x, z)))
                {
                    if (m.GoKind == 2 || m.GoKind == 3) m.Nook = false;
                    continue;
                }
                var c = st.Cover[m.PlaceCover];
                var to = Fieldcraft.PlaceOf(c, m.Place, dir, Side(m.Place));
                to.InCover = true;
                into[i] = to;
                m.GoKind = Own;
            }
        }

        private static double Side(int place) => (place % 2 == 0 ? -1 : 1) * Tune.MindSide;

        private static double Off(SimState st, Man m, double dir, double x, double z)
        {
            var at = Fieldcraft.PlaceOf(st.Cover[m.PlaceCover], m.Place, dir, Side(m.Place));
            return JsMath.Hypot(at.X - x, at.Z - z);
        }

        /// <summary>He gives up the place he found.</summary>
        private static void Leave(Man m)
        {
            if (!m.Nook) return;
            m.Nook = false;
            m.Place = -1; m.PlaceCover = -1;
        }

        /// <summary>Is it cover for his squad: in its lane, standing, not one its lever says to go through, no enemy in it?</summary>
        private static bool Good(SimState st, Squad sq, Cover c, double dir)
            => Math.Abs(c.Z - st.Lanes[sq.Lane]) <= 4.5 && !(st.Strike && c.Wrecked) && Fieldcraft.LeverOf(c, sq.Side) != Lever.Go && Senses.Clear(st, sq, c, dir);

        /// <summary>The nearest free place in cover within <paramref name="best"/> of (x, z), no more than <paramref name="back"/> back, and near enough his place on the line (<paramref name="lx"/>, <paramref name="lz"/>), taken as his.</summary>
        private static bool Find(SimState st, IReadOnlyList<Man> live, Squad sq, Man m, double dir, double x, double z, double best, double back, double lx, double lz)
        {
            int bc = -1, bk = -1;
            for (int ci = 0; ci < st.Cover.Count; ci++)
            {
                var c = st.Cover[ci];
                if (Math.Abs(c.X - x) > c.Length * 0.5 + best || !Good(st, sq, c, dir)) continue;
                if (Theirs(st, sq, c)) continue;
                for (int k = 0; k < c.Capacity; k++)
                {
                    var at = Fieldcraft.PlaceOf(c, k, dir, Side(k));
                    double ahead = (at.X - x) * dir;
                    if (ahead > Tune.NookAhead || ahead < -back) continue;
                    double d = JsMath.Hypot(at.X - x, at.Z - z);
                    if (d >= best || JsMath.Hypot(at.X - lx, at.Z - lz) > Tune.NookNear + Tune.MindHere || Fieldcraft.Taken(st, c, m.Side, k, m)) continue;
                    if (Full(st, m, at.X, at.Z) || Masked(live, m, at.X, at.Z, dir)) continue;
                    if (st.Strike && Strike.Burning(st, at.X, at.Z) != null) continue;
                    best = d; bc = ci; bk = k;
                }
            }
            if (bc < 0) return false;
            m.Place = bk; m.PlaceCover = bc; m.Nook = true;
            return true;
        }

        /// <summary>Is a man of his side at rest there, whether he has the place or not?</summary>
        private static bool Full(SimState st, Man m, double x, double z)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o == m || o.Side != m.Side || o.Rest == 0) continue;
                double dx = o.X - x, dz = o.Z - z;
                if (dx * dx + dz * dz < Tune.SettleRoom * Tune.SettleRoom) return true;
            }
            return false;
        }

        /// <summary>Would he have one of his own squad in the open in his line of fire there? (One in cover is fired over: Formation.Blocked.)</summary>
        private static bool Masked(IReadOnlyList<Man> live, Man m, double x, double z, double dir)
        {
            for (int i = 0; i < live.Count; i++)
            {
                var o = live[i];
                if (o == m || o.Cover >= 0 || o.Place >= 0) continue;
                double ahead = (o.X - x) * dir;
                if (ahead > Tune.MaskNear && ahead < Tune.MaskFar && Math.Abs(o.Z - z) < Tune.CheckFireWide) return true;
            }
            return false;
        }

        /// <summary>Is it another squad's of his side, with no more room in it than its men want?</summary>
        private static bool Theirs(SimState st, Squad sq, Cover c)
        {
            int want = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o.Side != sq.Side || o.Squad == sq.Id || o.Squad < 0 || o.PlaceCover == c.Id) continue;
                if (st.Squads[o.Squad].Target == c.Id || st.Squads[o.Squad].GoalCover == c.Id) want++;
            }
            return want > 0 && Fieldcraft.FreePlaces(st, c, sq.Side, -1) <= want;
        }

        /// <summary>Is he on his way to it now, near it: bent double, or on his belly if he is pinned?</summary>
        public static bool Goes(SimState st, Man m, double away) => st.Nook && m.GoKind == Own && away <= Tune.NookNear + Tune.NookKeep;

        /// <summary>How he goes the last few metres to it: on in if he is up and running, bent double if he was down, flat if he is pinned.</summary>
        public static Posture Carry(Man m)
            => m.Pin >= Tune.PinDrop ? Posture.Prone : m.Posture == Posture.Standing && m.Rest == 0 ? Posture.Standing : Posture.Crouched;
    }
}
