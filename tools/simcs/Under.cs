using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `underfire [id] [seeds=N] [from=N] [list] [words]`: what men do for themselves where an enemy they know of can reach them (PLAN
    /// §12.202): whether they lie in the open with a free place in cover by them, stand there upright with nowhere to go, or get
    /// up only to get down again. (`list`: each one who stood there upright for eight seconds or more, for `follow`.)
    /// </summary>
    public static class Under
    {
        /// <summary>A man on his feet since he got up: from where, and how far he has got from it.</summary>
        private sealed class Up { public double X, Z, Far; }

        public static int Run(string[] a)
        {
            var ids = Scenarios.All.Where(x => a.Skip(1).Contains(x.Id)).ToList();
            if (ids.Count == 0) ids = Scenarios.All.ToList();
            int Arg(string key, int def) => a.Where(x => x.StartsWith(key + "=")).Select(x => int.Parse(x.Substring(key.Length + 1))).DefaultIfEmpty(def).First();
            int seeds = Arg("seeds", 12), from = Arg("from", 1);
            foreach (var sc in ids) One(sc, seeds, from, a);
            return 0;
        }

        private static void One(Scenario sc, int seeds, int from, string[] a)
        {
            double minutes = 0, reached = 0, open = 0, lying = 0, by = 0, upright = 0, longest = 0;
            int rose = 0, foot = 0, metre = 0, inCover = 0, inOpen = 0, atRest = 0, standing = 0;
            var why = new Dictionary<Idle, double>();
            for (int seed = from; seed < from + seeds; seed++)
            {
                var o = sc.Options(seed, null, Difficulty.Veteran);
                Program.Rules(o, a);
                var m = new LiveMatch(o);
                var st = m.State;
                var up = new Dictionary<int, Up>();
                var was = new Dictionary<int, (Posture how, bool cover, bool rest, bool stood)>();
                var stood = new Dictionary<int, int>();
                while (!st.Over)
                {
                    m.Step();
                    if (st.Phase != Phase.Fight) continue;
                    minutes += Tune.Dt / 60;
                    foreach (var x in st.Men)
                    {
                        if (x.High > 0 || x.Climb != 0) { up.Remove(x.Id); was.Remove(x.Id); continue; }
                        var sq = st.Squads[x.Squad];
                        bool had = was.TryGetValue(x.Id, out var before);
                        if (!x.Alive)
                        {
                            if (!had) continue;
                            if (before.cover) inCover++; else { inOpen++; if (before.rest) atRest++; }
                            if (before.stood) standing++;
                            up.Remove(x.Id); was.Remove(x.Id);
                            continue;
                        }
                        bool known = Reached(st, sq, x), still = false;
                        if (known)
                        {
                            reached += Tune.Dt;
                            if (x.Cover < 0) { open += Tune.Dt; if (x.Rest > 0) { lying += Tune.Dt; if (Place(st, sq, x)) by += Tune.Dt; } }
                            still = x.Posture == Posture.Standing && x.Rest >= Tune.TickHz;
                        }
                        if (!still && stood.GetValueOrDefault(x.Id) >= 8 * Tune.TickHz && a.Contains("list"))
                            Console.WriteLine($"    {sc.Id} seed {seed} t{st.Tick - stood[x.Id]} to {st.Tick}: man {x.Id} of squad {x.Squad} ({x.Side}, {sq.Way}, {sq.Order}) stood there, {x.Idle}");
                        stood[x.Id] = still ? stood.GetValueOrDefault(x.Id) + 1 : 0;
                        if (still)
                        {
                            upright += Tune.Dt;
                            longest = Math.Max(longest, stood[x.Id] * Tune.Dt);
                            why[x.Idle] = why.GetValueOrDefault(x.Idle) + Tune.Dt;
                        }
                        if (up.TryGetValue(x.Id, out var u)) u.Far = Math.Max(u.Far, JsMath.Hypot(x.X - u.X, x.Z - u.Z));
                        if (had && before.how != Posture.Standing && x.Posture == Posture.Standing) up[x.Id] = new Up { X = x.X, Z = x.Z };
                        else if (had && before.how == Posture.Standing && x.Posture != Posture.Standing && u != null)
                        {
                            if (Senses.InContact(sq) || sq.Task != SquadTask.March) { rose++; if (u.Far < 0.3) foot++; else if (u.Far < 1) metre++; }
                            up.Remove(x.Id);
                        }
                        was[x.Id] = (x.Posture, x.Cover >= 0, x.Rest > 0, still);
                    }
                }
            }
            string per(double v) => (v / minutes).ToString("F1");
            string share(double v, double of) => $"{100 * v / Math.Max(1, of):F0}%";
            Console.WriteLine($"  {sc.Id}, {seeds} seeds, {minutes:F0} minutes; a minute, where an enemy they know of can reach them ({reached / minutes:F0} man-seconds):");
            Console.WriteLine($"    in the open              {per(open)} man-seconds ({share(open, reached)}), at rest {per(lying)}, of it with a free place in cover within 5 m {per(by)} ({share(by, reached)})");
            Console.WriteLine($"    on their feet, at rest   {per(upright)} man-seconds past the first ({share(upright, reached)}), {longest:F1} s the longest; {string.Join(", ", why.OrderByDescending(k => k.Value).Take(4).Select(k => $"{k.Key} {per(k.Value)}"))}");
            Console.WriteLine($"    got up in a fight        {per(rose)} times, and was down again within a foot of where he was {share(foot, rose)}, a metre {share(foot + metre, rose)}");
            Console.WriteLine($"    killed                   {per(inCover + inOpen)}: in cover {per(inCover)}, in the open {per(inOpen)} (at rest {per(atRest)}); on their feet at rest {per(standing)}");
        }

        /// <summary>Is there an enemy his squad knows of who can reach him, with a clear line to him?</summary>
        private static bool Reached(SimState st, Squad sq, Man x)
        {
            foreach (var e in st.Men)
                if (e.Alive && e.Side != x.Side && Combat.Dist(x, e) <= Arms.Of(st, e).Range * 1.15 && Senses.Knows(st, sq, e) && Gunnery.Sightline(st, e, x)) return true;
            return false;
        }

        /// <summary>Is there a place in cover within 5 m of him that he could have: in his lane, no enemy at it, nobody's, and nobody lying in it?</summary>
        private static bool Place(SimState st, Squad sq, Man x)
        {
            double dir = Combat.Advance(st, x.Side);
            foreach (var c in st.Cover)
            {
                if (c.Wrecked || Math.Abs(c.X - x.X) > c.Length * 0.5 + 5 || Math.Abs(c.Z - st.Lanes[sq.Lane]) > 5.5 || !Senses.Clear(st, sq, c, dir)) continue;
                for (int k = 0; k < c.Capacity; k++)
                {
                    if (Fieldcraft.Taken(st, c, x.Side, k, x)) continue;
                    var p = Fieldcraft.PlaceOf(c, k, dir);
                    if (JsMath.Hypot(p.X - x.X, p.Z - x.Z) >= 5) continue;
                    if (!st.Men.Any(o => o != x && o.Alive && o.Side == x.Side && o.Rest > 0 && JsMath.Hypot(o.X - p.X, o.Z - p.Z) < Tune.SettleRoom)) return true;
                }
            }
            return false;
        }
    }
}
