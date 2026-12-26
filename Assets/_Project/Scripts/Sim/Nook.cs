using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Nook, PLAN §12.202): under fire each man looks after himself, as well as doing what his squad does.
    ///
    /// - He takes the cover by him. The mind sends a squad to a piece of cover with room for it, or has it hold in the open; and in
    ///   the open its men lay where they were, with a place free in a shell hole or behind a bank a pace or two off.
    /// - Down, he gets up when he can go: not while the fire is on him, nor with his half's turn as good as over, nor with a man of
    ///   his own in his way. A third of the times a man got up in a fight he was down again within a foot of where he was.
    /// - Pinned on his feet, he gets down. He does not move while he is pinned, and stood there upright for up to fifteen seconds.
    /// - Fired at from the side, he fires back. He fired up his own lane as long as there was an enemy in it, whoever was firing at him
    ///   from the next; and turned to that side with his squad (Refuse) he lay where he was, behind the bank, and could not see over it.
    ///
    /// And his squad does not get up to fall back with nowhere to fall back to (Mind.Decide).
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
                bool may = fight && !m.Held && !m.Lone && !Refuse.Turned(m) && !Skirt.On(st, m);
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
                double near = stays ? Tune.NookStay : Tune.NookNear;
                if (!m.Nook && !(here && Find(st, live, sq, m, dir, m.X, m.Z, near, stays ? m.X : x, stays ? m.Z : z))
                    && (stays || !Find(st, live, sq, m, dir, x, z, near, x, z)))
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

        internal static double Side(int place) => (place % 2 == 0 ? -1 : 1) * Tune.MindSide;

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

        /// <summary>The nearest free place in cover within <paramref name="near"/> of (x, z), near enough his place on the line (<paramref name="lx"/>, <paramref name="lz"/>), taken as his.</summary>
        private static bool Find(SimState st, IReadOnlyList<Man> live, Squad sq, Man m, double dir, double x, double z, double near, double lx, double lz)
        {
            double best = near;
            int bc = -1, bk = -1;
            for (int ci = 0; ci < st.Cover.Count; ci++)
            {
                var c = st.Cover[ci];
                if (Math.Abs(c.X - x) > c.Length * 0.5 + best || !Good(st, sq, c, dir)) continue;
                if (Theirs(st, sq, c)) continue;
                for (int k = 0; k < c.Capacity; k++)
                {
                    var at = Fieldcraft.PlaceOf(c, k, dir, Side(k));
                    if (Math.Abs(at.X - x) > near - Tune.NookAlong) continue;
                    // (On his feet and on his way, he does not turn back for it.)
                    if (m.Rest == 0 && m.Pin < Tune.PinDrop && (at.X - m.X) * dir < -Tune.NookTurn) continue;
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
        internal static bool Full(SimState st, Man m, double x, double z)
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

        /// <summary>
        /// Is he on his way to it now, near it: bent double, or on his belly if he is pinned? (And pinned in the open, to the place
        /// his squad's cover has for him, near enough to crawl to.)
        /// </summary>
        public static bool Goes(SimState st, Man m, double away)
            => st.Nook && (m.GoKind == Own ? away <= Tune.NookNear + Tune.NookKeep
                                           : m.GoKind is 2 or 3 && m.Cover < 0 && m.Pin >= Tune.PinDrop && away <= Tune.NookNear);

        /// <summary>How he goes the last few metres to it: on in if he is up and running, bent double if he was down, flat if he is pinned.</summary>
        public static Posture Carry(Man m)
            => m.Pin >= Tune.PinDrop ? Posture.Prone : m.Posture == Posture.Standing && m.Rest == 0 ? Posture.Standing : Posture.Crouched;

        /// <summary>
        /// Down, with a place to get up and go to (<paramref name="tx"/>, <paramref name="tz"/>): does he stay down for now, and why?
        /// While the fire that put him down has not let up; with too little of his half's turn left to get anywhere in; and while
        /// a man of his own bars his way. (Bearing had it so, WhyDown, until the mind took over how a man carries himself.) Not when
        /// his squad runs for it, nor when it goes over the river, all together or not at all.
        /// </summary>
        public static Idle Waits(SimState st, Squad sq, Man m, double tx, double tz)
        {
            if (!st.Nook || m.Posture == Posture.Standing || sq.Order == Order.Fallback || sq.Way == Way.Cross) return Idle.No;
            double away = JsMath.Hypot(tx - m.X, tz - m.Z);
            if (away <= Tune.GetUpBeyond || Mind.Crawls(st, m, sq, away)) return Idle.No;
            if (m.Pin >= Tune.NookRise) return Idle.UnderFire;
            // (Going in by rushes or on by halves, he has to have the time left to be on his feet and get somewhere.)
            int turn = sq.Way == Way.Assault ? st.Overwatch && sq.Men >= Tune.LeapMen ? Tune.LeapTicks : 0
                     : sq.Way == Way.Bound || sq.Way == Way.Withdraw ? Tune.MindBoundMost : 0;
            if (turn > 0 && turn - (st.Tick - sq.BoundSince) < Gunnery.RiseTicks(m.Posture) + Tune.NookWorth) return Idle.TurnEnding;
            return !Settle.Squeezes(st, m) && Fieldcraft.Barred(st, m, tx, tz, Gunnery.Pace(sq)) ? Idle.Blocked : Idle.No;
        }

        /// <summary>Has <paramref name="by"/> fired at him in the last few seconds?</summary>
        public static bool FiredOn(SimState st, Man by, Man m) => by.On == m.Id && st.Tick - by.FiredAt <= Tune.RefuseFired;

        /// <summary>
        /// Turned to his squad's flank (Refuse) and lying in the open: he is flat (<paramref name="want"/>) unless flat he cannot see
        /// the enemy there and on a knee he can, with the bank between the lanes in his way. Once on a knee for it he stays on it.
        /// </summary>
        public static Posture Knee(SimState st, Squad sq, Man m, Posture want)
        {
            if (!st.Nook || want != Posture.Prone || m.Posture == Posture.Standing || !Refuse.Turned(m) || sq.FlankMan < 0 || m.Pin >= Tune.PinDrop) return want;
            var e = st.Men[sq.FlankMan];
            var was = m.Posture;
            m.Posture = Posture.Prone;
            bool flat = Senses.Open(st, m, e);
            m.Posture = Posture.Crouched;
            bool knee = was == Posture.Crouched || Senses.Open(st, m, e);
            m.Posture = was;
            return !flat && knee ? Posture.Crouched : want;
        }

        /// <summary>
        /// How he carries himself, given what the rules before this one wanted (<paramref name="want"/>). On his feet he gets down
        /// if he is pinned, for he goes nowhere: flat in the open, on a knee in cover. He takes a knee if he has been barred for a
        /// second (by a carrier, say); and, his squad falling back, while his half covers the other, or at his place.
        /// </summary>
        public static Posture Low(SimState st, Squad sq, Man m, Posture want, double away)
        {
            if (!st.Nook || want != Posture.Standing) return want;
            if (sq.Order == Order.Fallback)
                return Senses.InContact(sq) && m.Rest >= Tune.RestToKneel && (Mind.Stays(st, sq, m) || away <= Tune.SetOff) ? Posture.Crouched : want;
            if (m.Pin >= Tune.PinDrop) return m.Cover >= 0 ? Posture.Crouched : Posture.Prone;
            return m.Jam != 0 && m.Rest >= Tune.TickHz && m.Posture == Posture.Standing && m.Dwell >= Tune.RiseFromProne + Tune.TickHz ? Posture.Crouched : want;
        }
    }
}
