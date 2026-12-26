using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Settle, PLAN §12.201): men and squads that dithered, or stood where they were for good, make up
    /// their minds. The owner, 2026-12-25: "ai is very dumb".
    ///
    /// Measured on all thirteen operations (`simcs muddle`), the men of a match turned about 28 times a minute between them on
    /// the firebase and 343 at Broken Arrow, and a squad spent 6 to 14 seconds of every minute going somewhere with none of it
    /// going a metre. Neither was thinking: each was two rules that sent a man opposite ways by turns, or one that could not be
    /// satisfied from where he stood.
    ///
    ///   to and fro    a man by the end of a trench he has no place in, down where he is, was sent back to its lip (Spread); on
    ///                 his way there he was no longer near his place, and went on to it; near it again, he was down where he
    ///                 is. He goes on to his place. And he is given the spot along a trench nearest his place, not the rear one
    ///                 first, and keeps it while it is free. Nobody waits in the river behind a full trench: by its edge he went
    ///                 into the water to his place and, being in it, out again
    ///   on the line   near a cover, in contact, there, going on: each was a distance, and a man's step took his squad over it
    ///                 and back. Once so, it is so until a little further off again. And by halves, both held down, the halves
    ///                 had their turns a tick each: a turn is a second at the least
    ///   going back    a squad's anchor was never let behind its rear man, so a squad whose cover was behind it did not go: its
    ///                 men lay in the open meaning to. It may be behind them if that is the way it is going; nobody waits for
    ///                 the file to come up to him when the file is going back; falling back, nobody turns round for his place
    ///                 in it; and nobody makes for the far side of the map's end
    ///   arriving      a squad whose lead man had the third place in a trench, the first two taken, was never there: it is there
    ///                 when those of its men who have places in it are in them
    ///   in the way    two men of a side who met in a trench waited for each other for good, and whoever came after them: a man
    ///                 barred for SettleJam ticks squeezes past. A file going by a trench its own side is in goes beside it,
    ///                 not through it. And nobody stops on a man of his own side: the one without a place there shifts over,
    ///                 as he is, on a knee or his belly, to the nearest free ground
    ///
    /// The same for both sides. No random draws. Off, the match is what it was to the bit.
    /// </summary>
    public static class Settle
    {
        /// <summary>How far along the way its side fights the place it means to be is.</summary>
        private static double Goal(SimState st, Squad sq, double dir)
            => (sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count ? Fieldcraft.StopX(st.Cover[sq.GoalCover], dir) : sq.GoalX) * dir;

        /// <summary>The furthest back its anchor may be, its rear man at <paramref name="rear"/>: behind him by the leash if that is where it is going.</summary>
        public static double Rear(SimState st, Squad sq, double dir, double rear)
            => sq.GoalSince != Senses.Never && Goal(st, sq, dir) < rear ? rear - Tune.AnchorLeash : rear;

        /// <summary>Is it going back: does it mean to be somewhere behind where it is?</summary>
        internal static bool Back(SimState st, Squad sq, double dir)
            => sq.GoalSince != Senses.Never && sq.Way != Way.Hold && Goal(st, sq, dir) < sq.AnchorX * dir - 0.6;

        /// <summary>
        /// Is the squad at that cover: its anchor at its front, or (going there) its men who have places in it in them, however far
        /// down it those are?
        /// </summary>
        public static bool There(SimState st, Squad sq, IReadOnlyList<Man> live, Cover c, double dir)
        {
            if (Fieldcraft.Arrived(sq, c, dir)) return true;
            if (!st.Settle || sq.GoalCover != c.Id) return false;
            bool any = false;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                if (m.PlaceCover != c.Id || m.Place < 0) continue;
                if (Math.Abs(m.X - Fieldcraft.PlaceOf(c, m.Place, dir).X) > Tune.MindThere) return false;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// Nobody waits in the river: a place in the file behind a full trench that falls in it is on the nearer bank. (By its
        /// edge he went into the water to his place and, being in it, out of it, tick about.) Nor (Nook) off the end of the map,
        /// which he walked on the spot against behind the last trench on it.
        /// </summary>
        public static double Dry(SimState st, int lane, double x)
        {
            if (st.Nook) x = Math.Max(1 - st.HalfLength, Math.Min(st.HalfLength - 1, x));
            if (!st.Water || !Water.Wet(st, lane, x)) return x;
            for (int i = 0; i < st.Fords.Count; i++)
            {
                var f = st.Fords[i];
                if (f.Lane == lane && x > f.X0 && x < f.X1) return x - f.X0 < f.X1 - x ? f.X0 - Tune.SettleBank : f.X1 + Tune.SettleBank;
            }
            return x;
        }

        /// <summary>
        /// A squad going by a trench that men of its side are in goes by beside it, on the side its file is nearer: through it, it
        /// came up against them, one man wide, and stood.
        /// </summary>
        internal static void Past(SimState st, Squad sq, IReadOnlyList<Man> live, List<Slot> into)
        {
            if (sq.Way == Way.Hold) return;
            for (int ci = 0; ci < st.Cover.Count; ci++)
            {
                var c = st.Cover[ci];
                if (!Fieldcraft.Dug(c) || c.Wrecked || Math.Abs(c.Z - st.Lanes[sq.Lane]) > 4.5) continue;
                bool held = false, asked = false;
                for (int i = 0; i < live.Count && i < into.Count; i++)
                {
                    var at = into[i];
                    if (at.InCover || live[i].GoKind != MarchFile && live[i].GoKind != OpenFile) continue;
                    // (Coming up to it, over to that side by degrees.)
                    double off = Math.Abs(at.X - c.X) - c.Length * 0.5, over = Math.Min(1, 2 - off / Tune.SettlePast);
                    double up = c.Z + Tune.SpreadBank, down = c.Z - Tune.SpreadParapet;
                    if (over <= 0 || at.Z <= down || at.Z >= up) continue;
                    if (!asked) { asked = true; held = Held(st, sq, c); }
                    if (!held) break;
                    into[i] = new Slot { X = at.X, Z = at.Z + ((at.Z - down <= up - at.Z ? down : up) - at.Z) * over };
                }
            }
        }

        private const byte MarchFile = 5, OpenFile = 6;

        /// <summary>Is a man of another squad of its side in that trench?</summary>
        private static bool Held(SimState st, Squad sq, Cover c)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (o.Alive && o.Side == sq.Side && o.Squad != sq.Id && o.Cover == c.Id) return true;
            }
            return false;
        }

        /// <summary>
        /// Holding, and near his place in the file: does he go on to it all the same, and not down where he is? At the end of a
        /// trench he has no place in, from where Spread would send him back; and on a man of his own side.
        /// </summary>
        internal static bool GoesOn(SimState st, Man m) => st.Settle && (Spread.AtEnd(st, m) || !Free(st, m, m.X, m.Z));

        /// <summary>
        /// Nobody stops on a man of his own side. As he stops: his place to be is free and where he is is not, he goes all the
        /// way to it; it is not, and he has room where he is, he stops there; and else he shifts over to the nearest room, as he
        /// is, on a knee or his belly. True: he is shifting over.
        /// </summary>
        public static bool Room(SimState st, Squad sq, Man m, double dir, ref double tx, ref double tz)
        {
            // (Barred for the moment, he is still going on. On the march his place goes on: only if he is to stay where he is.)
            if (m.Idle == Idle.Blocked) return false;
            double d = JsMath.Hypot(tx - m.X, tz - m.Z);
            if (d > (sq.Way == Way.March ? 0 : Tune.SettleShift)) { m.Shift = false; return false; }
            // (Shifting over, he goes on to the room he found while there is room there.)
            if (m.Shift && JsMath.Hypot(m.ShiftX - m.X, m.ShiftZ - m.Z) > Tune.Arrive && JsMath.Hypot(tx - m.ShiftX, tz - m.ShiftZ) <= Tune.SettleShift + 1
                && Free(st, m, m.ShiftX, m.ShiftZ)) { tx = m.ShiftX; tz = m.ShiftZ; return true; }
            m.Shift = false;
            bool here = Free(st, m, m.X, m.Z);
            double at = tz;
            if (Free(st, m, tx, tz)) return !here && d > Tune.Arrive && d <= Tune.SetOff && Ground(st, sq, tx, ref at);
            if (here) { tx = m.X; tz = m.Z; return false; }
            double best = double.PositiveInfinity, bx = 0, bz = 0;
            for (int i = -6; i <= 6; i++)
                for (int j = -5; j <= 5; j++)
                {
                    // (Behind him first, of two as near.)
                    double ox = i * 0.4, oz = j * 0.4, o2 = ox * ox + oz * oz;
                    if (o2 >= best) continue;
                    double x = m.X + dir * ox, z = m.Z + oz;
                    if (JsMath.Hypot(tx - x, tz - z) > Tune.SettleShift || !Ground(st, sq, x, ref z) || !Free(st, m, x, z)) continue;
                    best = o2; bx = x; bz = z;
                }
            if (double.IsPositiveInfinity(best)) return false;
            tx = bx; tz = bz;
            m.Shift = true; m.ShiftX = bx; m.ShiftZ = bz;
            return true;
        }

        /// <summary>Has he room there: is no man of his side with a better claim to it on it, at rest, or making for his place in cover there?</summary>
        private static bool Free(SimState st, Man m, double x, double z)
        {
            const double r2 = Tune.SettleRoom * Tune.SettleRoom;
            bool his = Placed(m);
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o == m || o.Side != m.Side) continue;
                bool theirs = Placed(o);
                if (his && !theirs) continue;
                double dx = o.X - x, dz = o.Z - z;
                if (o.Rest > 0 && dx * dx + dz * dz < r2 && (theirs && !his || o.Rest > m.Rest || (o.Rest == m.Rest && o.Id < m.Id))) return false;
                if (!theirs || his) continue;
                dx = o.GoX - x; dz = o.GoZ - z;
                if (dx * dx + dz * dz < r2) return false;
            }
            return true;
        }

        /// <summary>Has he a place in cover, and is he in it or on his way to it?</summary>
        private static bool Placed(Man m) => m.Place >= 0 && m.PlaceCover >= 0 && (m.Cover == m.PlaceCover || m.GoKind == 2 || m.GoKind == 3 || m.GoKind == Sim.Nook.Own);

        /// <summary>
        /// Can a man stop there: in his lane, out of the river and of a fire, not under a carrier, not on a wall or a parapet, and by a trench either
        /// down the middle of it (<paramref name="z"/> is put there) or a pace clear of it?
        /// </summary>
        private static bool Ground(SimState st, Squad sq, double x, ref double z)
        {
            if (Math.Abs(z - st.Lanes[sq.Lane]) > Tune.MindWide || Math.Abs(x) > st.HalfLength) return false;
            if (st.Water && (Water.Wet(st, sq.Lane, x - Tune.SettleBank) || Water.Wet(st, sq.Lane, x + Tune.SettleBank))) return false;
            if (st.Strike && Sim.Strike.Burning(st, x, z) != null || Skirt.Under(st, x, z)) return false;
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (!Fieldcraft.Dug(c) || c.Wrecked) continue;
                double along = Math.Abs(x - c.X), across = Math.Abs(z - c.Z);
                if (along > c.Length * 0.5 + 0.3 || across > 1.2) continue;
                if (along > c.Length * 0.5 - 0.3 || across > 0.4) return false;
                z = c.Z;
                return true;
            }
            return !Spread.NoLip(st, x, z);
        }

        /// <summary>Is he squeezing past the men in his way?</summary>
        public static bool Squeezes(SimState st, Man m) => st.Settle && m.Jam < 0;

        /// <summary>
        /// After his step: how long he has been barred with somewhere to go (<paramref name="barred"/>), and, barred SettleJam
        /// ticks, he squeezes past for SettleSqueeze of them. Getting down and up again meanwhile does not count, nor undo it.
        /// (Skirt: a step to one side of the man in his way and a step back, he is never at rest and is barred as much as one who
        /// is. Between a carrier's corner and a man who stood by it one did that for three minutes, with his squad waiting for him.)
        /// </summary>
        public static void Count(SimState st, Man m, bool barred)
        {
            // (Nor does he stop squeezing past with one of them under him.)
            if (m.Jam < 0) { if (m.Jam < -1 || Fieldcraft.Alone(st, m)) m.Jam++; }
            else if (barred) { if (++m.Jam >= Tune.SettleJam) m.Jam = -Tune.SettleSqueeze; }
            else if (m.Rest == 0) m.Jam = 0;
            if (!st.Skirt) return;
            if (m.Rest > 0 || m.Jam < 0 || Math.Abs(m.X - m.TreadX) > Tune.SkirtTreadIn || Math.Abs(m.Z - m.TreadZ) > Tune.SkirtTreadIn) { m.Tread = 0; m.TreadX = m.X; m.TreadZ = m.Z; }
            else if (++m.Tread >= Tune.SkirtTread) { m.Tread = 0; m.Jam = -Tune.SettleSqueeze; }
        }
    }
}
