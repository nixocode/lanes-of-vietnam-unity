using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `climb [scenario] [seed]` (PLAN §12.156): a man the player has taken, steered the way a player walks him over The
    /// Razorback: along the paddy trail, up a stair to the trench terrace, along it, up a stair to the cliff path, along it
    /// up the steps, and then straight at a wall away from a stair, to see that he stops at it and does not shake. Each leg's
    /// ticks, how far he got, the ground under him, and every reversal of his step across the lanes (a man jittering at a
    /// wall turns back and forth). `trace` and `every=<leg>` print where he is as he goes.
    /// </summary>
    public static class Climb
    {
        public static int Run(string[] a)
        {
            var sc = Scenarios.ById(a.Skip(1).FirstOrDefault(x => Scenarios.ById(x) != null) ?? "razorback");
            int seed = a.Skip(1).Where(x => int.TryParse(x, out _)).Select(int.Parse).DefaultIfEmpty(1).First();
            var m = new LiveMatch(sc.Options(seed, null, Difficulty.Veteran));
            var st = m.State;
            while (!st.Over && !st.Men.Any(x => x.Alive && x.Side == Side.Us)) m.Step();
            var man = st.Men.Where(x => x.Alive && x.Side == Side.Us).OrderBy(x => x.X).First();
            m.Issue(Command.Take(Side.Us, man.Id));
            m.Step();
            double near = st.Lanes[0], far = st.Lanes[1], back = st.Lanes.Length > 2 ? st.Lanes[2] : st.Lanes[1];
            // (`from=<x>`: set him down on the paddy trail at that x first, to walk the stairs nearest it.)
            var from = a.FirstOrDefault(x => x.StartsWith("from="));
            if (from != null) { man.X = double.Parse(from.Substring(5), System.Globalization.CultureInfo.InvariantCulture); man.Z = near; }
            var w0 = st.Walls.Count > 0 ? st.Walls[0] : null;
            double s0 = w0 != null ? w0.Stairs.OrderBy(s => Math.Abs(s - man.X)).First() : man.X;
            var w1 = st.Walls.Count > 1 ? st.Walls[1] : null;
            double s1 = w1 != null ? w1.Stairs.OrderBy(s => Math.Abs(s - s0)).First() : s0;
            Console.WriteLine($"{sc.Id} seed {seed}: man {man.Id} taken at tick {st.Tick}, ({man.X:F2},{man.Z:F2}); lanes {near}/{far}/{back}; stairs at x {s0} and {s1}");
            var legs = new List<(string name, double x, double z, int ticks)>
            {
                ("to the stair on the paddy trail", s0, near, 600),
                ("up the stair to the trench terrace", s0, far, 300),
                ("along it to the next stair", s1, far, 400),
                ("up the stair to the cliff path", s1, back, 300),
                ("along the cliff path, up its steps", 10, back, 900),
                ("at the wall, away from a stair", 10, far, 120),
                ("back along the wall, pressing on it", -2, far, 300),
            };
            // (`trace`: where he is every 40 ticks; `every=<leg>`: every tick of that leg, with his state and the friend nearest him.)
            int every = a.Where(x => x.StartsWith("every=")).Select(x => int.Parse(x.Substring(6))).DefaultIfEmpty(-1).First(), leg = 0;
            foreach (var (name, tx, tz, ticks) in legs)
            {
                leg++;
                double x0 = man.X, z0 = man.Z, lastDz = 0; int flips = 0, t = 0, still = 0;
                double minZ = man.Z, maxZ = man.Z;
                for (; t < ticks && man.Alive && !st.Over; t++)
                {
                    double dx = tx - man.X, dz = tz - man.Z;
                    if (Math.Abs(dx) < 0.4 && Math.Abs(dz) < 0.4 && name.IndexOf("pressing") < 0) break;
                    // (Pressing on the wall: along it, and into it at once, as a player holding two keys.)
                    if (name.IndexOf("pressing") >= 0) dz = tz - man.Z > 0 ? 1 : -1;
                    m.Issue(Command.Steer(Side.Us, Math.Sign(dx) * Math.Min(1, Math.Abs(dx)), Math.Sign(dz) * Math.Min(1, Math.Abs(dz)), false, Posture.Standing));
                    double wx = man.X, wz = man.Z;
                    m.Step();
                    double stepZ = man.Z - wz;
                    if (Math.Abs(stepZ) > 1e-4) { if (lastDz != 0 && Math.Sign(stepZ) != Math.Sign(lastDz)) flips++; lastDz = stepZ; }
                    if (Math.Abs(man.X - wx) + Math.Abs(stepZ) < 1e-4) still++;
                    minZ = Math.Min(minZ, man.Z); maxZ = Math.Max(maxZ, man.Z);
                    if ((t % 40 == 0 && a.Contains("trace")) || leg == every)
                        Console.WriteLine($"    t{st.Tick} ({man.X:F2},{man.Z:F2}) ground {Terraces.Ground(st, man.X, man.Z):F2} {man.Posture} idle {man.Idle} vault {man.Vault} pin {man.Pin:F2} cover {man.Cover} place {man.Place}@{man.PlaceCover} | nearest friend " + string.Join(",", st.Men.Where(f => f.Alive && f != man && f.Side == man.Side).OrderBy(f => Math.Abs(f.X - man.X) + Math.Abs(f.Z - man.Z)).Take(1).Select(f => $"{f.Id} ({f.X:F2},{f.Z:F2}) place {f.Place}@{f.PlaceCover} rest {f.Rest}")));
                }
                Console.WriteLine($"  {name}: {t} ticks, ({x0:F2},{z0:F2}) -> ({man.X:F2},{man.Z:F2}), ground {Terraces.Ground(st, man.X, man.Z):F2}; " +
                                  $"z {minZ:F2}..{maxZ:F2}, {flips} reversals across the lanes, {still} ticks without a step{(man.Alive ? "" : "; KILLED")}");
                if (!man.Alive || st.Over) break;
            }
            return 0;
        }
    }
}
