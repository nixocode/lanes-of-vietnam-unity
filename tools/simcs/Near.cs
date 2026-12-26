using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `near [id] [seeds=N] [from=N] [r=25] [list] [words]`: what a man does about an enemy close by, whom his squad knows of, with
    /// nothing between them and a fair shot (PLAN §12.205): fires at him, or past him at another, or does nothing. (`list`: the longest
    /// spells of firing at one much further off, and of nothing done, for `follow`.)
    /// </summary>
    public static class Near
    {
        /// <summary>A fair shot; how much further off than the near one is much further; and how long he has had him there before it counts.</summary>
        private const double Fair = 0.04, Past = 1.5;
        private const int Took = 2 * Tune.TickHz, Lately = 3 * Tune.TickHz;

        private enum Does { AtHim, AtAnother, PastHimInLane, PastHimAcross, Busy, Nothing }

        /// <summary>What he has been doing, and since when.</summary>
        private sealed class Spell { public int Since; public string Who; }

        public static int Run(string[] a)
        {
            var ids = Scenarios.All.Where(x => a.Skip(1).Contains(x.Id)).ToList();
            if (ids.Count == 0) ids = Scenarios.All.ToList();
            int Arg(string key, int def) => a.Where(x => x.StartsWith(key + "=")).Select(x => int.Parse(x.Substring(key.Length + 1))).DefaultIfEmpty(def).First();
            int seeds = Arg("seeds", 12), from = Arg("from", 1), r = Arg("r", 25);
            foreach (var sc in ids) One(sc, seeds, from, r, a);
            return 0;
        }

        private static void One(Scenario sc, int seeds, int from, double r, string[] a)
        {
            double minutes = 0, all = 0, at = 0, near = 0, past = 0;
            var does = new double[6];
            var spells = new Dictionary<Does, List<(double s, string who)>> { [Does.PastHimAcross] = new(), [Does.PastHimInLane] = new(), [Does.Nothing] = new() };
            for (int seed = from; seed < from + seeds; seed++)
            {
                var o = sc.Options(seed, null, Difficulty.Veteran);
                Program.Rules(o, a);
                var m = new LiveMatch(o);
                var st = m.State;
                var since = new Dictionary<int, int>();
                var now = new Dictionary<(int man, Does what), Spell>();
                while (!st.Over)
                {
                    m.Step();
                    if (st.Phase != Phase.Fight) continue;
                    minutes += Tune.Dt / 60;
                    foreach (var x in st.Men)
                    {
                        var him = Nearest(st, x, r);
                        if (him == null) since.Remove(x.Id);
                        else since.TryAdd(x.Id, st.Tick);
                        Does? d = him == null || st.Tick - since[x.Id] < Took ? null : What(st, x, him);
                        foreach (var k in spells.Keys)
                        {
                            if (d == k)
                            {
                                if (!now.ContainsKey((x.Id, k))) now[(x.Id, k)] = new Spell { Since = st.Tick, Who = Say(st, sc, seed, x, him) };
                            }
                            else if (now.Remove((x.Id, k), out var s)) spells[k].Add(((st.Tick - s.Since) * Tune.Dt, s.Who));
                        }
                        if (d == null) continue;
                        all += Tune.Dt;
                        does[(int)d] += Tune.Dt;
                        if (d != Does.PastHimAcross) continue;
                        past += Tune.Dt;
                        near += Tune.Dt * Combat.HitChance(st, x, him);
                        at += Tune.Dt * (st.Men[x.On].Alive ? Combat.HitChance(st, x, st.Men[x.On]) : 0);
                    }
                }
            }
            string share(Does d) => $"{100 * does[(int)d] / Math.Max(1e-6, all),5:F1}%";
            string longer(Does d, int s) => $"for {s} seconds and more {spells[d].Count(x => x.s >= s) / minutes:F2} times a minute";
            Console.WriteLine($"  {sc.Id}, {seeds} seeds, {minutes:F0} minutes; {all / minutes:F1} man-seconds a minute with an enemy in sight within {r:F0} m and a fair shot at him, past the first two:");
            Console.WriteLine($"    fires at him                                   {share(Does.AtHim)}");
            Console.WriteLine($"    at another about as near                       {share(Does.AtAnother)}");
            Console.WriteLine($"    past him, in his own lane, at one further off  {share(Does.PastHimInLane)}, {longer(Does.PastHimInLane, 3)}");
            Console.WriteLine($"    past him, in the next, at one further off      {share(Does.PastHimAcross)}, {longer(Does.PastHimAcross, 3)}" + (past > 0 ? $"; his chance there {at / past:F2}, at the near one {near / past:F2}" : ""));
            Console.WriteLine($"    reloads, or gets away from a grenade           {share(Does.Busy)}");
            Console.WriteLine($"    nothing                                        {share(Does.Nothing)}, {longer(Does.Nothing, 4)}");
            if (a.Contains("list"))
                foreach (var k in spells.Keys)
                    foreach (var s in spells[k].OrderByDescending(x => x.s).Take(8)) Console.WriteLine($"    {k}, {s.s:F0} s: {s.who}");
        }

        /// <summary>The nearest enemy within r metres whom his squad knows of, nothing between them and a fair shot; none for one with his head down.</summary>
        private static Man Nearest(SimState st, Man x, double r)
        {
            if (!x.Alive || x.Climb != 0 || x.Pin >= Tune.PinDrop) return null;
            Man him = null;
            foreach (var e in st.Men)
            {
                if (!e.Alive || e.Side == x.Side) continue;
                double d = Combat.Dist(x, e);
                if (d >= r || !Senses.Knows(st, st.Squads[x.Squad], e) || !Senses.Open(st, x, e) || Combat.HitChance(st, x, e) < Fair) continue;
                r = d; him = e;
            }
            return him;
        }

        private static Does What(SimState st, Man x, Man him)
        {
            if (st.Tick - x.FiredAt <= Lately && x.On >= 0)
            {
                if (x.On == him.Id) return Does.AtHim;
                if (Combat.Dist(x, st.Men[x.On]) <= Past * Combat.Dist(x, him)) return Does.AtAnother;
                return Crossing.Lane(st, him) == st.Squads[x.Squad].Lane ? Does.PastHimInLane : Does.PastHimAcross;
            }
            return x.Reloading > 0 || x.Dodge >= 0 ? Does.Busy : Does.Nothing;
        }

        private static string Say(SimState st, Scenario sc, int seed, Man x, Man him)
        {
            var sq = st.Squads[x.Squad];
            string on = x.On >= 0 ? $", on {x.On} {Combat.Dist(x, st.Men[x.On]):F0} m off" : "";
            return $"{sc.Id} seed {seed} t{st.Tick}: man {x.Id} of squad {x.Squad} ({x.Side}, {sq.Way}, {x.Posture}, {x.Idle}) at ({x.X:F0}, {x.Z:F0}), man {him.Id} {Combat.Dist(x, him):F0} m off at ({him.X:F0}, {him.Z:F0}){on}";
        }
    }
}
