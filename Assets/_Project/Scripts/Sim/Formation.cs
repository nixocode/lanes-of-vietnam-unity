using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Formation (Part 2, behind <see cref="MatchOptions.Formation"/>; with the mind): a squad in contact fights on line,
    /// its two fire teams side by side, and nobody fires through his own man.
    ///
    /// The owner, 2026-12-06: "Gameplay of soldiers looks dumb and un profesional / unmilitary. Look into formations,
    /// squad engagement rules etc and really make it work." Measured on the game as it is (`simcs muddle 3 4800 36
    /// scenario=&lt;id&gt;`, PLAN §12.105): in contact, in the open, a man had one of his own squad in his line of fire,
    /// ahead of him within 10 m and within 0.7 m across, 42% of his time on the firebase, 46% on Rice Fields and 43% on
    /// LZ X-Ray; and one of them within 1.5 m of him 28%, 26% and 33%. Since §12.71 a squad in the open has stood in a
    /// file pointing at the enemy, because a file turned men about least; and the men at the back of it fired through
    /// the men at the front.
    ///
    /// The doctrine (FM 7-15, The Rifle Squad, 1962; the PAVN's three-man cell): a squad of the time is two fire teams.
    /// It moves in file or column where the ground closes it in, at an interval a burst or a grenade will not take two
    /// men at once; on contact it shakes out on line so that every rifle bears; it moves by fire and movement, one
    /// team down and firing while the other goes; it assaults on line, firing; and no man fires with a friend in front
    /// of his muzzle. A squad here is at most six men, two halves of three: a fire team, or a cell.
    ///
    /// The rules:
    ///
    ///   on line    in contact and in the open (holding, closing by bounds or at a rush, crawling, going in, giving
    ///              ground by halves) a squad's men take a line across the lane, LineGap apart where the lane is wide
    ///              enough (closer where it is not, within MindWide of its middle), every other man LineStagger back.
    ///              The first half by rank, the lead team, takes one side of it and the other half the other, so a
    ///              bound is one team going up its own side while the other fires; within a team each man takes the
    ///              place across the lane in the order he already stands in, so nobody crosses another for it. Running
    ///              back, and over a river, it stays in its file
    ///   his place  holding in the open, a man near his place stays where he is (as before) unless one of his own
    ///              is in his line of fire there; then he goes to his place on the line, crawling if he is down and it
    ///              is close
    ///   his file   on the march the file opens to FormationFile between men (a squad halted closes up, as before)
    ///   check fire a man does not fire at an enemy with one of his own side in the way, within CheckFireWide of
    ///              the line and nearer than the enemy: he takes another man, or waits
    ///
    /// No random draws, no transcendentals but square roots, and no state of its own. Off, the match is what it was
    /// to the bit.
    /// </summary>
    public static class Formation
    {
        [ThreadStatic] private static List<Man> _team;
        [ThreadStatic] private static Dictionary<int, int> _slot;

        /// <summary>Does the squad fight on line now, the way it is going?</summary>
        public static bool OnLine(SimState st, Squad sq)
            => st.Formation && sq.Way != Way.March && sq.Way != Way.Run && sq.Way != Way.Cross;

        /// <summary>The interval of a squad's file on the march.</summary>
        public static double MarchGap(SimState st) => st.Formation ? Tune.FormationFile : Tune.FileMarch;

        /// <summary>
        /// Each man's place on the line, by his id: his number across the lane, 0 the lowest z, the lead team's men first.
        /// </summary>
        public static Dictionary<int, int> Deal(IReadOnlyList<Man> live)
        {
            var slot = _slot ??= new Dictionary<int, int>(Tune.SquadMax);
            var team = _team ??= new List<Man>(Tune.SquadMax);
            slot.Clear();
            int n = live.Count, k = 0;
            for (int t = 0; t < 2; t++)
            {
                team.Clear();
                for (int i = 0; i < n; i++) if (Mind.HalfOf(live[i], n) == t) team.Add(live[i]);
                // (In the order each man already stands across the lane: nobody crosses another for his place.)
                team.Sort((a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Id.CompareTo(b.Id));
                for (int i = 0; i < team.Count; i++) slot[team[i].Id] = k++;
            }
            return slot;
        }

        /// <summary>The place on the line of the man numbered <paramref name="k"/> of <paramref name="n"/>, the squad's front at its anchor.</summary>
        public static Slot Place(SimState st, Squad sq, int k, int n, double dir, double fileZ)
        {
            double laneZ = st.Lanes[sq.Lane], half = Tune.MindWide;
            double gap = n > 1 ? Math.Min(Tune.LineGap, 2 * half / (n - 1)) : 0, span = gap * (n - 1);
            double mid = Math.Max(laneZ - half + span / 2, Math.Min(laneZ + half - span / 2, laneZ + fileZ));
            return new Slot
            {
                X = sq.AnchorX - dir * (k % 2 == 1 ? Tune.LineStagger : 0),
                Z = mid - span / 2 + k * gap,
            };
        }

        /// <summary>Would a man at (x, z) have one of his own squad in his line of fire: ahead of him toward the enemy, close across it?</summary>
        public static bool Masked(IReadOnlyList<Man> live, Man m, double x, double z, double dir)
        {
            for (int i = 0; i < live.Count; i++)
            {
                var o = live[i];
                if (o == m) continue;
                double ahead = (o.X - x) * dir;
                if (ahead > Tune.MaskNear && ahead < Tune.MaskFar && Math.Abs(o.Z - z) < Tune.CheckFireWide) return true;
            }
            return false;
        }

        /// <summary>Check fire: is one of his own side between him and <paramref name="b"/>, near the line of the shot?</summary>
        public static bool Blocked(SimState st, Man a, Man b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, d2 = dx * dx + dz * dz;
            if (d2 < 1e-9) return false;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (!o.Alive || o == a || o.Side != a.Side || o.High > 0) continue;
                // (A man down in cover, or flat in front of a man who is not, is fired over.)
                if (o.Cover >= 0 || (o.Posture == Posture.Prone && a.Posture != Posture.Prone)) continue;
                double ox = o.X - a.X, oz = o.Z - a.Z;
                // Along the shot, past his own muzzle and short of the enemy.
                double t = (ox * dx + oz * dz) / d2;
                if (t <= 0 || t >= 1) continue;
                double along = t * Math.Sqrt(d2);
                if (along < Tune.MaskNear) continue;
                double cx = ox - t * dx, cz = oz - t * dz;
                if (cx * cx + cz * cz < Tune.CheckFireWide * Tune.CheckFireWide) return true;
            }
            return false;
        }
    }
}
