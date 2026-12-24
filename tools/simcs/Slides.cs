using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `slides [scenario] [seeds=N]` (PLAN §12.172): how fast the simulation moves its men, a tick at a time, by posture,
    /// as man-seconds in bands of speed, with nobody playing. The view plays each gait's clip at most ScaleFloor to its
    /// ceiling (0.5 to 1.8 on his feet, to 2.4 flat) of its own speed: a man moved faster than that slides over the ground
    /// whatever his legs do, and one moved in jerks (a tick fast, a tick still) slides on the fast ticks.
    /// </summary>
    public static class Slides
    {
        static readonly double[] Bands = { 0.05, 0.25, 0.5, 0.75, 1.0, 1.35, 1.8, 2.6, 3.5, 5, 8, 1e9 };

        public static int Run(string[] a)
        {
            var sc = Scenarios.ById(a.Skip(1).FirstOrDefault(x => Scenarios.ById(x) != null) ?? "razorback");
            int seeds = a.Where(x => x.StartsWith("seeds=")).Select(x => int.Parse(x.Substring(6))).DefaultIfEmpty(4).First();
            var sec = new double[3, Bands.Length];
            var jerk = new double[3];
            double secs = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var m = new LiveMatch(sc.Options(seed, null, Difficulty.Veteran));
                var st = m.State;
                var last = new Dictionary<int, (double x, double z, double v)>();
                while (!st.Over && st.Tick < 6000)
                {
                    m.Step();
                    foreach (var man in st.Men)
                    {
                        if (!man.Alive || man.Climb != 0) { last.Remove(man.Id); continue; }
                        if (last.TryGetValue(man.Id, out var w))
                        {
                            double v = Math.Sqrt((man.X - w.x) * (man.X - w.x) + (man.Z - w.z) * (man.Z - w.z)) / Tune.Dt;
                            int p = (int)man.Posture;
                            int b = 0; while (v >= Bands[b]) b++;
                            sec[p, b] += Tune.Dt;
                            // A jerk: moving this tick after a still one, or still after moving (the view's legs, which
                            // follow the speed within a tenth of a second, are a step behind either way).
                            if ((v > 0.3) != (w.v > 0.3)) jerk[p] += Tune.Dt;
                            last[man.Id] = (man.X, man.Z, v);
                        }
                        else last[man.Id] = (man.X, man.Z, 0);
                    }
                    secs += Tune.Dt;
                }
            }
            Console.WriteLine($"{sc.Id}, {seeds} seeds, {secs:F0} s of match: man-seconds by speed (m/s) a tick");
            Console.Write("  posture   ");
            for (int b = 0; b < Bands.Length; b++) Console.Write($"{(b == 0 ? "<0.05" : "<" + (Bands[b] > 1e8 ? "inf" : Bands[b].ToString())),8}");
            Console.WriteLine("   moving   jerks");
            string[] names = { "standing", "crouched", "prone" };
            for (int p = 0; p < 3; p++)
            {
                Console.Write($"  {names[p],-10}");
                double moving = 0;
                for (int b = 0; b < Bands.Length; b++) { Console.Write($"{sec[p, b],8:F0}"); if (b > 0) moving += sec[p, b]; }
                Console.WriteLine($"{moving,9:F0}{jerk[p],8:F0}");
            }
            return 0;
        }
    }
}
