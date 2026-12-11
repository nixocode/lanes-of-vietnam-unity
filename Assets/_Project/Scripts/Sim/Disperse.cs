using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 (MatchOptions.Disperse, with the mind): men keep their interval, and a squad is not all in one posture.
    ///
    /// The owner, 2026-12-11: "soldiers bunch up too much especially enemy ones, make them disperse and have different
    /// standing, prone etc". Measured with `simcs crowd`: on Rice Fields a VC man had one of his own within 1.5 m 30% of
    /// his time at the fight, on LZ X-Ray either side over a third; a squad of three or more had every man in one posture
    /// about half of its time. A third to a half of the close time was a man of another squad (PLAN §12.143).
    ///
    /// - *Elbow room.* In a squad holding, a man settled at his place, not pinned, with a man of his side numbered below
    ///   him within Tune.ElbowIn, takes the first of a few points nearby, across the lane first, then back, clear of every
    ///   man of his side by Tune.ElbowOut, inside the lane and, at a place in cover, still in that cover. He keeps that
    ///   point while his squad holds and his place stays within Tune.ElbowKeep of it. A man down crawls to it (Mind.Crawls).
    /// - *Habit.* At his place in contact, each man has a habit of his own (from his number): in cover one in three
    ///   lies flat behind it, or in a trench stands to fire over its parapet, the rest kneel; in the open one in three
    ///   kneels while he is not pinned. A pinned man is down as before.
    /// </summary>
    public static class Disperse
    {
        /// <summary>His habit: 0, 1 or 2, fixed by his number.</summary>
        public static int Habit(Man m) => (int)(((uint)m.Id * 2654435761u) >> 16) % 3;

        /// <summary>How a man at his place in contact carries himself, in place of the mind's one posture for all.</summary>
        public static Posture Carry(SimState st, Man m, Squad sq, bool gun, Posture want)
        {
            if (m.Pin >= Tune.PinDrop) return want;
            int h = Habit(m);
            if (m.Cover >= 0)
            {
                if (gun || h != 0) return want;
                // (In a trench he stands to fire over its parapet. Flat behind a wall or a bank was tried and is worse: the
                // firebase's men turned about 58 times a minute against 33, where standing in a trench alone was 23.)
                return Fieldcraft.Dug(st.Cover[m.Cover]) ? Posture.Standing : want;
            }
            if (!gun && h == 1 && m.Pin < Tune.PinDrop * 0.5) return Posture.Crouched;
            return want;
        }

        // (Each a step a still man takes: he lets a place within Tune.SetOff of him be.)
        private static readonly (double back, double across)[] Tries =
        {
            (0, 1.0), (0, -1.0), (0, 1.6), (0, -1.6), (1.0, 0), (1.0, 1.0), (1.0, -1.0), (0, 2.2), (0, -2.2), (1.8, 0),
        };

        public static void Elbow(SimState st, Squad sq, IReadOnlyList<Man> live, List<Slot> into, double dir, double laneZ)
        {
            for (int i = 0; i < live.Count && i < into.Count; i++)
            {
                var m = live[i];
                var s = into[i];
                // (Only a squad holding. A file on the move given a step aside, and a step back, wove and turned back on itself.)
                if (sq.Way != Way.Hold) { m.ElbowOn = false; continue; }
                // His step, once taken, is a point on the ground he keeps while his squad holds and his place is near it.
                // (Chosen afresh as the men about him moved, or dropped when his place was given him another way, the
                // firebase's men turned about 120 to 150 times a minute against 33.)
                if (m.ElbowOn)
                {
                    if (JsMath.Hypot(m.ElbowDx - s.X, m.ElbowDz - s.Z) <= Tune.ElbowKeep)
                    {
                        s.X = m.ElbowDx; s.Z = m.ElbowDz; into[i] = s; m.GoKind = 8;
                        continue;
                    }
                    m.ElbowOn = false;
                }
                // A man settled, not pinned, at his place, with a man of his side too close: of the two, the later-numbered moves.
                if (m.Pin >= Tune.PinDrop || m.Rest < Tune.HabitAfter || JsMath.Hypot(s.X - m.X, s.Z - m.Z) > Tune.SetOff) continue;
                if (!Crowded(st, sq, m, m.X, m.Z, Tune.ElbowIn, true)) continue;
                Cover c = s.InCover ? CoverAt(st, s.X, s.Z) : null;
                for (int k = 0; k < Tries.Length; k++)
                {
                    double x = m.X - dir * Tries[k].back, z = m.Z + Tries[k].across;
                    if (!Fits(c, x, z, laneZ) || Crowded(st, sq, m, x, z, Tune.ElbowOut, false)) continue;
                    m.ElbowOn = true; m.ElbowDx = x; m.ElbowDz = z;
                    s.X = x; s.Z = z; into[i] = s; m.GoKind = 8;
                    break;
                }
            }
        }

        private static bool Fits(Cover c, double x, double z, double laneZ)
            => Math.Abs(z - laneZ) <= Tune.MindWide && (c == null || Fieldcraft.In(x, z, c));

        private static Cover CoverAt(SimState st, double x, double z)
        {
            for (int i = 0; i < st.Cover.Count; i++) if (Fieldcraft.In(x, z, st.Cover[i])) return st.Cover[i];
            return null;
        }

        /// <summary>A man of his side (on the ground) within r of (x, z), where he stands or where his step takes him; with <paramref name="lower"/>, only one numbered below him.</summary>
        private static bool Crowded(SimState st, Squad sq, Man m, double x, double z, double r, bool lower)
        {
            double r2 = r * r;
            for (int j = 0; j < st.Men.Count; j++)
            {
                var o = st.Men[j];
                if (!o.Alive || o == m || o.Side != m.Side || o.High > 0 || (lower && o.Id > m.Id)) continue;
                double dx = o.X - x, dz = o.Z - z;
                if (dx * dx + dz * dz < r2) return true;
                if (!o.ElbowOn) continue;
                dx = o.ElbowDx - x; dz = o.ElbowDz - z;
                if (dx * dx + dz * dz < r2) return true;
            }
            return false;
        }
    }
}
