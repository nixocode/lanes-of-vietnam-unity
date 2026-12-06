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
    ///                   and on a knee there, not flat: lying, he was as long as a place and lay into the men in them. He was
    ///                   in cover and still is; only where he is along the hole changes
    ///   on its lip      a man whose place to be was outside the hole, behind its end, goes on its lip instead:
    ///                   <see cref="Tune.SpreadBank"/> to one side of its line, level with one of its places, the rear places
    ///                   first and the side he is on first. He was out of the hole and still is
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
                // (Only a man who is to stay there: waiting behind a full trench, or in his squad's line while it holds. A
                // file marching past a trench goes past it.)
                if (at.InCover || !(m.GoKind == 4 || m.GoKind == 7 || (m.GoKind == 6 && sq.Way == Way.Hold))) continue;
                var c = EndOf(st, at.X, at.Z, m);
                if (c == null) continue;
                double pitch = c.Length / c.Capacity;
                if (Fieldcraft.In(at.X, at.Z, c))
                {
                    // In the hole: between two places, the rear first.
                    for (int j = c.Capacity - 2; j >= 0; j--)
                    {
                        int key = c.Id * 64 + 32 + j;
                        double x = c.X + dir * (c.Length * 0.5 - (j + 1) * pitch);
                        if (used.Contains(key) || Near(st, sq, x, c.Z)) continue;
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
                        double z = c.Z + (side == 1 ? 1 : -1) * Tune.SpreadBank;
                        double x = Fieldcraft.PlaceOf(c, k, dir).X;
                        if (used.Contains(key) || Math.Abs(z - laneZ) > Tune.MindWide || Near(st, sq, x, z) || InAHole(st, x, z)) continue;
                        used.Add(key);
                        into[i] = new Slot { X = x, Z = z };
                        m.GoKind = Lip;
                        found = true;
                    }
            }
        }

        /// <summary>In the hole between two places, a man is on a knee: flat, he lies into the men in them.</summary>
        public static Posture Kneel(SimState st, Man m, Posture want)
            => want == Posture.Prone && m.GoKind == Hole && m.Cover >= 0 && Fieldcraft.Dug(st.Cover[m.Cover]) ? Posture.Crouched : want;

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

        /// <summary>Is this point in a trench (another one: a lip may be in the next hole over)?</summary>
        private static bool InAHole(SimState st, double x, double z)
        {
            for (int i = 0; i < st.Cover.Count; i++)
                if (Fieldcraft.Dug(st.Cover[i]) && Fieldcraft.In(x, z, st.Cover[i])) return true;
            return false;
        }

        /// <summary>Is a man of another squad of the side there already (as near as a man lying takes)?</summary>
        private static bool Near(SimState st, Squad sq, double x, double z)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o.Side != sq.Side || o.Squad == sq.Id) continue;
                double dx = o.X - x, dz = o.Z - z;
                if (dx * dx + dz * dz < Tune.SpreadClear * Tune.SpreadClear) return true;
            }
            return false;
        }
    }
}
