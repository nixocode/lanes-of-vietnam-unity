using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Spread): a man with no place in a trench does not pile at its end (PLAN §12.104).
    ///
    /// A trench is dug along the lane and its places run down it in single file, front first. A squad that comes to one
    /// that is full, or whose men are more than its places, had its extras wait in a file behind its rear end, or (holding
    /// beside it) go down where they stood; either way at the trench's end, where the view puts a man lying across the
    /// hole's end wall and the next man on top of him (§12.101: four men within two metres of the end of B Company's
    /// foxhole line on LZ X-Ray). With this rule a man who is to stay where his squad put him, with no place in the trench,
    /// and whose place to be is within <see cref="Tune.SpreadEnd"/> of either of its ends (or in its end place), is spread
    /// along it:
    ///
    ///   in the hole     a man whose place to be was in the hole stays in it, between two of its places (the rear first),
    ///                   and on a knee, there and on his way there, not flat: lying, he was as long as a place and lay
    ///                   into the men in them. He was in cover and still is; only where he is along the hole changes
    ///   on its lip      a man whose place to be was outside the hole, behind its end, goes on its lip instead:
    ///                   <see cref="Tune.SpreadBank"/> to its open side, <see cref="Tune.SpreadParapet"/> to the side its
    ///                   parapet is on, level with one of its places, the rear places first and the side he is on first;
    ///                   never on a position or its wall, nor where a man of his side is or is going. He was out of the
    ///                   hole and still is
    ///
    /// When there is nowhere left he stays where he was put. Nothing is drawn from the random streams and no state is
    /// added: the hash moves only by where men go and how they carry themselves.
    /// </summary>
    public static class Spread
    {
        /// <summary>The man's formation (Man.GoKind, the measures'): on a trench's lip, and in its hole between two places.</summary>
        public const byte Lip = 8, Hole = 9;

        [ThreadStatic] private static List<int> _used;

        /// <summary>Spread along a trench each man of the squad whose place to be is at its end without a place in it.</summary>
        public static void Bank(SimState st, Squad sq, IReadOnlyList<Man> live, List<Slot> into, double dir, double laneZ)
        {
            var used = _used ??= new List<int>(16);
            used.Clear();
            for (int i = 0; i < live.Count && i < into.Count; i++)
            {
                var m = live[i];
                var at = into[i];
                int had = m.Spot;
                m.Spot = -1;
                // (Only a man who is to stay there: waiting behind a full trench, or in his squad's line while it holds. A
                // file marching past a trench goes past it.)
                if (at.InCover || !(m.GoKind == 4 || m.GoKind == 7 || (m.GoKind == 6 && sq.Way == Way.Hold))) continue;
                var c = EndOf(st, at.X, at.Z, m);
                if (c == null) continue;
                if (st.Settle) { Nearest(st, m, into, i, c, had, dir, laneZ, used); continue; }
                double pitch = c.Length / c.Capacity;
                if (Fieldcraft.In(at.X, at.Z, c))
                {
                    // In the hole: between two places, the rear first.
                    for (int j = c.Capacity - 2; j >= 0; j--)
                    {
                        int key = c.Id * 64 + 32 + j;
                        double x = c.X + dir * (c.Length * 0.5 - (j + 1) * pitch);
                        if (used.Contains(key) || Near(st, m, into, i, x, c.Z)) continue;
                        used.Add(key);
                        into[i] = new Slot { X = x, Z = c.Z };
                        m.GoKind = Hole;
                        break;
                    }
                    continue;
                }
                // Out of it: on its lip, level with a place; the side he is on first, the rear place first.
                int first = at.Z > c.Z ? 1 : at.Z < c.Z ? 0 : (used.Count & 1);
                bool found = false;
                for (int k = c.Capacity - 1; k >= 0 && !found; k--)
                    for (int s = 0; s < 2 && !found; s++)
                    {
                        int side = s == 0 ? first : 1 - first;
                        int key = c.Id * 64 + k * 2 + side;
                        // (The side behind its parapet, -z, further out: the parapet is there.)
                        double z = c.Z + (side == 1 ? Tune.SpreadBank : -Tune.SpreadParapet);
                        double x = Fieldcraft.PlaceOf(c, k, dir).X;
                        if (used.Contains(key) || Math.Abs(z - laneZ) > Tune.MindWide || Near(st, m, into, i, x, z) || NoLip(st, x, z)) continue;
                        used.Add(key);
                        into[i] = new Slot { X = x, Z = z };
                        m.GoKind = Lip;
                        found = true;
                    }
            }
        }

        /// <summary>
        /// Settle (PLAN §12.201): the spot he had at the last tick, as long as it is free, and else the one nearest his place to
        /// be. The rear of the trench first, a man whose place was at its front was sent the length of it back, his squad's
        /// anchor after him, and on again; and with two spots as good he went from one to the other as others passed.
        /// </summary>
        private static void Nearest(SimState st, Man m, List<Slot> into, int i, Cover c, int had, double dir, double laneZ, List<int> used)
        {
            var at = into[i];
            bool hole = Fieldcraft.In(at.X, at.Z, c);
            double pitch = c.Length / c.Capacity, best = double.PositiveInfinity;
            var to = at;
            // (In the hole, between two of its places; out of it, level with one, on either side: the side behind its parapet, -z, further out.)
            for (int k = hole ? c.Capacity - 2 : c.Capacity * 2 - 1; k >= 0; k--)
            {
                double x = hole ? c.X + dir * (c.Length * 0.5 - (k + 1) * pitch) : Fieldcraft.PlaceOf(c, k / 2, dir).X;
                double z = hole ? c.Z : c.Z + (k % 2 == 1 ? Tune.SpreadBank : -Tune.SpreadParapet);
                int key = c.Id * 64 + (hole ? 32 : 0) + k;
                double d = key == had ? -1 : JsMath.Hypot(x - at.X, z - at.Z);
                if (d >= best || used.Contains(key) || Near(st, m, into, i, x, z) || Skirt.Under(st, x, z)) continue;
                if (!hole && (Math.Abs(z - laneZ) > Tune.MindWide || NoLip(st, x, z))) continue;
                best = d; m.Spot = key; to = new Slot { X = x, Z = z };
            }
            if (m.Spot < 0) return;
            used.Add(m.Spot);
            into[i] = to;
            m.GoKind = hole ? Hole : Lip;
        }

        /// <summary>
        /// Put between two places, a man is on a knee, there and on his way there: flat, he lies into the men in the places,
        /// or across the hole's end wall. (It asked that he be in the hole, by his cover; a man still at its end, pinned
        /// there, has none, and lay across the wall: PLAN §12.104, the Mac's check.)
        /// </summary>
        public static Posture Kneel(SimState st, Man m, Posture want)
            => want == Posture.Prone && m.GoKind == Hole ? Posture.Crouched : want;

        /// <summary>Is he at the end of a trench he has no place in, where he would be spread along it if he stayed there?</summary>
        internal static bool AtEnd(SimState st, Man m) => EndOf(st, m.X, m.Z, m) != null;

        /// <summary>The trench this point is at the end of, or in, for a man without a place in it; null if none.</summary>
        private static Cover EndOf(SimState st, double x, double z, Man m)
        {
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (!Fieldcraft.Dug(c) || c.Wrecked) continue;
                if (m.PlaceCover == c.Id && m.Place >= 0) continue;
                if (Math.Abs(z - c.Z) >= Tune.SpreadBank) continue;
                double along = Math.Abs(x - c.X);
                if (along > c.Length * 0.5 + Tune.SpreadEnd) continue;
                // (In the hole and short of its end places, he is not piled at its end.)
                if (Fieldcraft.In(x, z, c) && along < c.Length * 0.5 - c.Length / c.Capacity) continue;
                return c;
            }
            return null;
        }

        /// <summary>
        /// Is this point no lip: in a position (the next hole over, a sandbagged one beside it), or on the wall a position
        /// has standing behind it (a trench's parapet 1.05 m behind its line; a sandbag wall's or a bunker's 1.3 m behind it,
        /// or further back toward the lane's middle; on a landing zone the earth or the mound in their place), with a man's
        /// room either side? Where the view stands those walls (CoverView), so a man is not put on one.
        /// </summary>
        internal static bool NoLip(SimState st, double x, double z)
        {
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (st.Strike && c.Wrecked) continue;
                if (Fieldcraft.In(x, z, c)) return true;
                if (c.Kind == CoverKind.Crater || c.Kind == CoverKind.Berm) continue;
                if (Math.Abs(x - c.X) > c.Length * 0.5 + Tune.SpreadWallRoom) continue;
                bool dug = Fieldcraft.Dug(c);
                double lane = st.Lanes[0];
                for (int l = 1; l < st.Lanes.Length; l++) if (Math.Abs(st.Lanes[l] - c.Z) < Math.Abs(lane - c.Z)) lane = st.Lanes[l];
                double wall = dug ? c.Z - Tune.ParapetBehind : Math.Min(c.Z - Tune.WallBehind, lane - Tune.WallBehindLane);
                double half = dug ? Tune.ParapetHalf : Tune.WallHalf;
                if (Math.Abs(z - wall) < half + Tune.SpreadWallRoom) return true;
            }
            return false;
        }

        /// <summary>
        /// Is a man of his side there, or going there: another squad's man where he is or where he is making for, or a
        /// man of his own squad's place to be (into, as laid out this tick)? "There" is a lying man's room: SpreadLong
        /// along the lane, SpreadWide across it. (A man put on a lip lay into the men of his own squad's line beside it,
        /// and into the man on the next lip where a trench's places are closer than a man is long: PLAN §12.104.)
        /// </summary>
        private static bool Near(SimState st, Man m, List<Slot> into, int self, double x, double z)
        {
            for (int j = 0; j < into.Count; j++)
                if (j != self && Math.Abs(into[j].X - x) < Tune.SpreadLong && Math.Abs(into[j].Z - z) < Tune.SpreadWide) return true;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o.Side != m.Side || o.Squad == m.Squad) continue;
                // (Settle: not a man who is only going by.)
                if (Math.Abs(o.X - x) < Tune.SpreadLong && Math.Abs(o.Z - z) < Tune.SpreadWide && !(st.Settle && o.Rest == 0)) return true;
                if (Math.Abs(o.GoX - x) < Tune.SpreadLong && Math.Abs(o.GoZ - z) < Tune.SpreadWide) return true;
            }
            return false;
        }
    }
}
