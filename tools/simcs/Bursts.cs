using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `grenades [id] [seeds=N] [from=N] [words]`: what men do about a hand grenade that comes down by them (PLAN §12.203): how
    /// many of those within its reach when it lands have moved off, are flat or stand there when it goes off, and how many it kills.
    /// </summary>
    public static class Bursts
    {
        /// <summary>Ticks after it is thrown that it is about to land (the view has it in the air a second and a half).</summary>
        private const int Lands = 15;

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
            double minutes = 0;
            int bursts = 0, by = 0, off = 0, flat = 0, standing = 0, near = 0, killed = 0, own = 0, all = 0, shot = 0;
            for (int seed = from; seed < from + seeds; seed++)
            {
                var o = sc.Options(seed, null, Difficulty.Veteran);
                Program.Rules(o, a);
                var m = new LiveMatch(o);
                var st = m.State;
                var landed = new Dictionary<int, List<(int man, double x, double z)>>();
                while (!st.Over)
                {
                    var due = new List<Grenade>();
                    foreach (var g in st.Grenades)
                    {
                        if (g.Satchel || g.By != default || g.High > 0) continue;
                        if (g.Ticks == Tune.FragFuse - Lands) landed[g.Id] = st.Men.Where(x => x.Alive && x.High <= 0 && Off(x, g) < g.Radius).Select(x => (x.Id, x.X, x.Z)).ToList();
                        if (g.Ticks == 1) due.Add(g);
                    }
                    var reach = new Dictionary<int, Side>();
                    foreach (var g in due)
                    {
                        bursts++;
                        if (landed.TryGetValue(g.Id, out var them))
                            foreach (var (id, x0, z0) in them)
                            {
                                var x = st.Men[id];
                                by++;
                                if (!x.Alive) continue;
                                if (JsMath.Hypot(x.X - x0, x.Z - z0) > 0.4) off++;
                                else if (x.Posture == Posture.Prone) flat++;
                                else if (x.Posture == Posture.Standing) standing++;
                            }
                        foreach (var x in st.Men)
                        {
                            if (!x.Alive || x.High > 0 || Off(x, g) >= g.Radius) continue;
                            if (Off(x, g) < 2) near++;
                            reach[x.Id] = g.Side;
                        }
                    }
                    var going = st.Men.Where(x => x.Alive && x.Dodge >= 0).Select(x => x.Id).ToList();
                    int before = st.Events.Count;
                    m.Step();
                    if (st.Phase == Phase.Fight) minutes += Tune.Dt / 60;
                    for (int e = before; e < st.Events.Count; e++) if (st.Events[e].Kind == EventKind.Kill) all++;
                    foreach (var r in reach) if (!st.Men[r.Key].Alive) { killed++; if (r.Value == st.Men[r.Key].Side) own++; }
                    foreach (int id in going) if (!st.Men[id].Alive && !reach.ContainsKey(id)) shot++;
                }
            }
            string per(double v, double of) => (v / Math.Max(1, of)).ToString("F2");
            string share(double v) => $"{100 * v / Math.Max(1, by):F0}%";
            Console.WriteLine($"  {sc.Id}, {seeds} seeds, {minutes:F0} minutes: {bursts / minutes:F1} hand grenades a minute, {per(by, bursts)} men within 5 m of each as it lands;");
            Console.WriteLine($"    of those, when it goes off   {share(off)} have moved off, {share(flat)} are flat where they were, {share(standing)} stand there");
            Console.WriteLine($"    each kills                   {per(killed, bursts)} ({per(near, bursts)} men within 2 m of it); {killed / minutes:F2} a minute of {all / minutes:F1} killed, {own / minutes:F2} of its own side; {shot / minutes:F2} shot getting away from one");
        }

        private static double Off(Man x, Grenade g) => JsMath.Hypot(x.X - g.X, x.Z - g.Z);
    }
}
