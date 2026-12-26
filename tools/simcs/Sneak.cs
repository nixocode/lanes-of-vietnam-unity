using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// What men see and hear of a man by himself, and how a squad answers its flank (PLAN §12.200).
    ///
    ///   sneak [scenario] [seeds=N] [by=us|vc] [nohearing norefuse nocrossing]
    ///       one squad in its place and nobody else about; the man the player walks comes at it from in front, from its side and
    ///       from behind it, running, walking, with his rifle up, bent double, crawling, carefully (bent double, flat for the last
    ///       five metres, and still whenever they grow surer of him), by the clock (flat 14 m off till a man has looked round
    ///       and away again, then bent double), and with a stone (carefully till he is `near=` metres off, 8, where he throws one
    ///       that comes down `past=` metres beyond the middle of them, 7, and in, bent double, while they look at it; PLAN §12.207):
    ///       how near he is when a head turns, how near when it has found him, and how often he is at arm's length first.
    ///   sneak ... fire [at=M]
    ///       the same man, on a knee at M metres (12), empties his rifle at the squad over his sights for ten seconds: the
    ///       squad's losses, how long before a man of it fires at him, and how often he is hit.
    ///   sneak ... frag [at=M]
    ///       the same man, on a knee at M metres (12), throws one grenade at the nearest of them: how many of them are still within
    ///       two metres of it when it goes off, and how many it kills (MatchOptions.Scatter, PLAN §12.203).
    ///   sneak ... lure [lie|on] [slow=T]
    ///       the same man comes up behind them on the far side of the bank at a run, goes flat behind it T ticks after they have
    ///       grown wary (10), and crawls four metres back. How often a man of it comes to see, and how near; how often the man lying there is found; how
    ///       often he strikes down the one who comes, from behind, as he looks the other way; and how often two come for that
    ///       one. `lie`: he only lies there. `on`: he creeps on round behind them while the man is out. `stone`: he lies there from
    ///       the first, `at=` metres behind them (5), and throws a stone `past=` metres beyond himself (1; PLAN §12.207).
    ///   flanked [scenario] [seeds=N]
    ///       matches as the game plays them, nobody walking: each time a squad is fired on from more than sixty degrees off its
    ///       front, how long before a man of it fires to that side. `why`, `list`: those that did not in ten seconds.
    /// </summary>
    public static class Sneak
    {
        static readonly string[] Gaits = { "run", "walk", "rifle up", "crouch", "crawl", "careful", "timed", "a stone" };
        static readonly string[] Ways = { "in front", "its side", "behind" };

        static int Arg(string[] a, string key, int or)
            => a.Where(x => x.StartsWith(key + "=")).Select(x => int.Parse(x.Substring(key.Length + 1))).DefaultIfEmpty(or).First();

        /// <summary>
        /// A squad of the other side holding a position in the middle of the map, settled in it, and one man of
        /// <paramref name="by"/>'s, taken; everybody else gone, and nobody else coming. Null if this seed has no such squad.
        /// </summary>
        static (LiveMatch m, Squad sq, Man man)? Scene(Scenario sc, int seed, Side by, string[] a)
        {
            var o = sc.Options(seed, null, Difficulty.Veteran);
            Program.Rules(o, a);
            var m = new LiveMatch(o);
            var st = m.State;
            var them = st.Squads.Where(x => x.Side != by && st.Men.Count(y => y.Alive && y.Squad == x.Id) >= 4).OrderBy(x => (x.Id * 7 + seed) % 5).FirstOrDefault();
            var man = st.Men.FirstOrDefault(x => x.Alive && x.Side == by && x.Weapon == (by == Side.Us ? Weapon.M16 : Weapon.Ak) && x.Rank > 0) ?? st.Men.FirstOrDefault(x => x.Alive && x.Side == by);
            if (them == null || man == null) return null;
            var places = st.Cover.Where(c => Math.Abs(c.Z - st.Lanes[them.Lane]) < 3 && c.Capacity >= 3).OrderBy(c => Math.Abs(c.X)).ThenBy(c => c.Id).Take(4).ToList();
            if (places.Count == 0) return null;
            var at = places[seed % places.Count];
            var keep = new HashSet<int>(st.Men.Where(x => x.Alive && x.Squad == them.Id).Select(x => x.Id)) { man.Id };
            foreach (var x in st.Men) if (!keep.Contains(x.Id)) x.Alive = false;
            foreach (var x in st.Men) if (x.Squad == them.Id) { x.X = at.X - Combat.Advance(st, them.Side) * 3 + (x.Rank - 2) * 0.7; x.Z = at.Z; }
            them.AnchorX = at.X - Combat.Advance(st, them.Side) * 3; them.AnchorZ = at.Z;
            // (Far off, till they have settled.)
            man.X = -Combat.Advance(st, by) * 44; man.Z = -26;
            m.Issue(Command.OrderSquad(them.Side, them.Id, Order.Hold));
            m.Issue(Command.Take(by, man.Id));
            m.Issue(Command.Steer(by, 0, 0, false, Posture.Prone));
            st.Phase = Phase.Fight; st.ContactTick = 0;
            // (And a while longer, another for each seed: its last man looks round by the clock.)
            for (int t = 0; t < 400 + seed * 211 % 960; t++) Tick(m, keep);
            // (Whatever it saw of him on the way there, it has forgotten.)
            them.LoneHeed = 0; them.LoneKnownAt = them.LoneSawAt = Senses.Never; them.Alarmed = false; them.FlankMan = -1;
            foreach (var x in st.Men) x.TurnedAt = Senses.Never;
            return (m, them, man);
        }

        static void Tick(LiveMatch m, HashSet<int> keep)
        {
            var st = m.State;
            st.Cp[0] = st.Cp[1] = 0;
            m.Step();
            foreach (var x in st.Men) if (x.Alive && !keep.Contains(x.Id)) x.Alive = false;
        }

        static double Near(SimState st, Squad sq, Man man, out Man who)
        {
            who = null;
            double best = double.PositiveInfinity;
            foreach (var x in st.Men)
            {
                if (!x.Alive || x.Squad != sq.Id) continue;
                double d = Combat.Dist(x, man);
                if (d < best) { best = d; who = x; }
            }
            return best;
        }

        static double Mid(List<double> v, double q = 0.5)
        {
            if (v.Count == 0) return double.NaN;
            v.Sort();
            return v[(int)Math.Min(v.Count - 1, q * v.Count)];
        }

        static void Put(SimState st, Squad sq, Man man, int way, double off)
        {
            var men = st.Men.Where(x => x.Alive && x.Squad == sq.Id).ToList();
            double cx = men.Average(x => x.X), cz = men.Average(x => x.Z), dir = Combat.Advance(st, sq.Side);
            // (To its side: the side the map has more of.)
            double side = cz > (st.Lanes.Min() + st.Lanes.Max()) * 0.5 ? -1 : 1;
            man.X = cx + (way == 0 ? dir * off : way == 2 ? -dir * off : 0);
            man.Z = cz + (way == 1 ? side * off : 0);
            man.Pin = 0; man.Cooldown = 0; man.Rest = 30; man.Seen = false;
        }

        public static int Run(string[] a)
        {
            var sc = Scenarios.ById(a.Skip(1).FirstOrDefault(x => Scenarios.ById(x) != null) ?? "firebase");
            int seeds = Arg(a, "seeds", 24);
            var by = a.Contains("by=vc") ? Side.Vc : Side.Us;
            return a.Contains("frag") ? Lob(sc, seeds, by, Arg(a, "at", 12), a) : a.Contains("fire") ? Fire(sc, seeds, by, Arg(a, "at", 12), a) : a.Contains("lure") ? Lure(sc, seeds, by, Arg(a, "slow", 10), a) : Walk(sc, seeds, by, a);
        }

        static int Walk(Scenario sc, int seeds, Side by, string[] a)
        {
            double close = Arg(a, "near", 8), past = Arg(a, "past", 7);
            Console.WriteLine($"  {sc.Id}: one man of {Match.Name(by)}'s from 26 m off at a squad holding its place, {seeds} seeds: a head turns at, found at (the middle one, m), at arm's length first");
            Console.WriteLine($"  {"",-10}" + string.Join("", Ways.Select(w => $"{w,30}")));
            for (int g = 0; g < Gaits.Length; g++)
            {
                Console.Write($"  {Gaits[g],-10}");
                for (int w = 0; w < Ways.Length; w++)
                {
                    var wary = new List<double>(); var found = new List<double>();
                    int n = 0, reached = 0;
                    for (int seed = 1; seed <= seeds; seed++)
                    {
                        var s = Scene(sc, seed, by, a);
                        if (s == null) continue;
                        var (m, sq, man) = s.Value;
                        var st = m.State;
                        var keep = new HashSet<int>(st.Men.Where(x => x.Alive).Select(x => x.Id));
                        Put(st, sq, man, w, 26);
                        n++;
                        bool turned = false;
                        double heed = 0;
                        int looked = 0, thrown = -1;
                        for (int t = 0; t < 1800 && !st.Over && man.Alive; t++)
                        {
                            double d = Near(st, sq, man, out var who);
                            if (who == null) break;
                            if (d <= 1.9 && !man.Seen) { reached++; found.Add(0); if (!turned) wary.Add(0); break; }
                            // (Careful: bent double, still while the squad grows surer of him, flat for the last of it.)
                            bool freeze = (g == 5 || g == 7) && sq.LoneHeed > heed, flat = g == 4 || (g == 5 || g == 7) && (d <= 5 || sq.LoneHeed >= 0.2);
                            heed = sq.LoneHeed;
                            // (Timed: flat and still 14 m off until a man of it has looked round at him and away again, then bent double.)
                            if (g == 6 && looked < 2)
                            {
                                bool eyes = st.Men.Any(x => x.Alive && x.Squad == sq.Id && Hearing.Cone(st, x, man.X - x.X, man.Z - x.Z, Combat.Dist(x, man)) >= 1);
                                if (looked == 0 && eyes) looked = 1;
                                if (looked == 1 && !eyes) looked = 2;
                                freeze = d <= 14; flat = true;
                            }
                            // (With a stone: flat from 14 m to where he throws it, and till it is down; then at them till their heads turn back.)
                            if (g == 7)
                            {
                                if (d <= close && thrown < 0)
                                {
                                    var men = st.Men.Where(x => x.Alive && x.Squad == sq.Id).ToList();
                                    double cx = men.Average(x => x.X), cz = men.Average(x => x.Z), off = JsMath.Hypot(cx - man.X, cz - man.Z);
                                    m.Issue(Command.Stone(by, cx + (cx - man.X) / off * past, cz + (cz - man.Z) / off * past));
                                    thrown = st.Tick;
                                }
                                int since = thrown < 0 ? -1 : st.Tick - thrown - Tune.StoneFlies;
                                if (thrown < 0) flat |= d <= 14;
                                else if (since < 10) freeze = flat = true;
                                else if (since < Tune.StoneTurn) freeze = flat = false;
                            }
                            m.Issue(Command.Steer(by, freeze ? 0 : who.X - man.X, freeze ? 0 : who.Z - man.Z, g == 0,
                                flat ? Posture.Prone : g >= 3 ? Posture.Crouched : Posture.Standing));
                            m.Issue(Command.Aim(by, who.X, who.Z, g == 2 ? Sight.Sights : Sight.Hip, false));
                            Tick(m, keep);
                            d = Near(st, sq, man, out _);
                            if (!turned && st.Events.Skip(m.TickEventsFrom).Any(e => e.Kind == EventKind.Wary && e.Id == sq.Id)) { turned = true; wary.Add(d); }
                            if (man.Seen) { found.Add(d); if (!turned) wary.Add(d); break; }
                        }
                    }
                    Console.Write($"{$"{Mid(wary):F0}, {Mid(found):F0} m, {100.0 * reached / Math.Max(1, n):F0}% of {n}",30}");
                }
                Console.WriteLine();
            }
            return 0;
        }

        static int Fire(Scenario sc, int seeds, Side by, double off, string[] a)
        {
            Console.WriteLine($"  {sc.Id}: one man of {Match.Name(by)}'s on a knee {off:F0} m from a squad holding its place, ten seconds of fire over his sights, {seeds} seeds");
            for (int w = 0; w < Ways.Length; w++)
            {
                var back = new List<double>(); var first = new List<double>();
                int n = 0, killed = 0, men = 0, hit = 0, rounds = 0, gone = 0;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    var s = Scene(sc, seed, by, a);
                    if (s == null) continue;
                    var (m, sq, man) = s.Value;
                    var st = m.State;
                    var keep = new HashSet<int>(st.Men.Where(x => x.Alive).Select(x => x.Id));
                    Put(st, sq, man, w, off);
                    n++;
                    int start = st.Men.Count(x => x.Alive && x.Squad == sq.Id), t0 = -1;
                    men += start;
                    bool answered = false, fell = false;
                    for (int t = 0; t < 200 && !st.Over; t++)
                    {
                        Near(st, sq, man, out var who);
                        if (who == null) { gone++; break; }
                        m.Issue(Command.Steer(by, 0, 0, false, Posture.Crouched));
                        m.Issue(Command.Aim(by, who.X, who.Z, Sight.Sights, true, who.Id, 0));
                        Tick(m, keep);
                        foreach (var e in st.Events.Skip(m.TickEventsFrom))
                        {
                            if (e.Kind == EventKind.Fire && e.Id == man.Id) { rounds += Math.Max(1, e.Rounds); if (t0 < 0) t0 = st.Tick; }
                            if (e.Kind == EventKind.Kill && e.Side != by && !fell) { fell = true; first.Add((st.Tick - Math.Max(t0, 0)) * Tune.Dt); }
                            if (e.Kind == EventKind.Fire && e.Side != by && e.Target == man.Id && !answered && t0 >= 0) { answered = true; back.Add((st.Tick - t0) * Tune.Dt); }
                        }
                        if (!man.Alive) { hit++; break; }
                    }
                    killed += start - st.Men.Count(x => x.Alive && x.Squad == sq.Id);
                }
                Console.WriteLine($"  {Ways[w],-10} {n} squads of {men / (double)Math.Max(1, n):F1}: {killed / (double)Math.Max(1, n):F1} killed each, the first after {Mid(first):F1} s; it fired at him in {back.Count}, after {Mid(back):F1} s ({Mid(back, 0.9):F1} the slowest tenth); he was hit in {hit}, it was gone in {gone}; {rounds / (double)Math.Max(1, n):F0} rounds");
            }
            return 0;
        }

        static int Lob(Scenario sc, int seeds, Side by, double off, string[] a)
        {
            Console.WriteLine($"  {sc.Id}: one man of {Match.Name(by)}'s on a knee {off:F0} m from a squad holding its place, one grenade at the nearest of them, {seeds} seeds");
            for (int w = 0; w < Ways.Length; w++)
            {
                int n = 0, landed = 0, near = 0, killed = 0;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    var s = Scene(sc, seed, by, a);
                    if (s == null) continue;
                    var (m, sq, man) = s.Value;
                    var st = m.State;
                    var keep = new HashSet<int>(st.Men.Where(x => x.Alive).Select(x => x.Id));
                    Put(st, sq, man, w, off);
                    Near(st, sq, man, out var who);
                    if (who == null) continue;
                    m.Issue(Command.Steer(by, 0, 0, false, Posture.Crouched));
                    m.Issue(Command.Throw(by, who.X, who.Z));
                    Grenade g = null;
                    for (int t = 0; t < Tune.FragFuse + 20 && !st.Over; t++)
                    {
                        g ??= st.Grenades.FirstOrDefault(x => x.Thrower == man.Id);
                        int By(double within) => st.Men.Count(x => x.Alive && x.Squad == sq.Id && JsMath.Hypot(x.X - g.X, x.Z - g.Z) < within);
                        if (g != null && g.Ticks == Tune.FragFuse - Tune.ScatterThrown) landed += By(2);
                        if (g != null && g.Ticks == 1)
                        {
                            n++; near += By(2);
                            Tick(m, keep);
                            killed += st.Events.Skip(m.TickEventsFrom).Count(e => e.Kind == EventKind.Kill && e.Side != by);
                            break;
                        }
                        Tick(m, keep);
                    }
                }
                double each = Math.Max(1, n);
                Console.WriteLine($"  {Ways[w],-10} {n} grenades: {landed / each:F2} men within 2 m of where it comes down as it leaves his hand, {near / each:F2} when it goes off; {killed / each:F2} killed by each");
            }
            return 0;
        }

        static int Lure(Scenario sc, int seeds, Side by, int slow, string[] a)
        {
            bool lie = a.Contains("lie"), on = a.Contains("on"), list = a.Contains("list"), stone = a.Contains("stone");
            double hug = Arg(a, "hug", 6) * 0.1, aside = Arg(a, "aside", 0);
            var came = new List<double>(); var near = new List<double>(); var fell = new List<double>(); var off = new List<double>();
            int n = 0, found = 0, foundFirst = 0, struck = 0, two = 0, reached = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var s = Scene(sc, seed, by, a);
                if (s == null) continue;
                var (m, sq, man) = s.Value;
                var st = m.State;
                var keep = new HashSet<int>(st.Men.Where(x => x.Alive).Select(x => x.Id));
                Put(st, sq, man, 2, 26);
                var banks = new List<double>(st.MoreBanks.Select(b => b.Z));
                if (st.BankHeight > 0) banks.Add(st.BankZ);
                if (banks.Count == 0) continue;
                double bz = banks.OrderBy(z => Math.Abs(z - sq.AnchorZ)).First(), over = Math.Sign(bz - sq.AnchorZ), dir = Combat.Advance(st, sq.Side), best = double.PositiveInfinity;
                man.Z = bz + over * hug;
                // (With a stone: flat behind the bank already, and the stone comes down beyond him, on their side of the bank.)
                if (stone)
                {
                    man.X = st.Men.Where(x => x.Alive && x.Squad == sq.Id).Min(x => x.X * dir) * dir - dir * Arg(a, "at", 5);
                    m.Issue(Command.Steer(by, 0, 0, false, Posture.Prone));
                    for (int t = 0; t < 20; t++) Tick(m, keep);
                    m.Issue(Command.Stone(by, man.X - dir * Arg(a, "past", 1), bz - over * 1.2));
                }
                n++;
                int wary = -1, went = -1;
                bool down = false, seen = false;
                double nx = 0;
                string how = "";
                for (int t = 0; t < 1200 && !st.Over && man.Alive; t++)
                {
                    double d = Near(st, sq, man, out var who);
                    if (who == null) break;
                    var o = went >= 0 && st.Men[went].Alive && Hearing.Out(st.Men[went]) ? st.Men[went] : null;
                    bool run = !stone && (wary < 0 || st.Tick - wary < slow), up = false;
                    // (Flat, and four metres back along the bank from where they heard him.)
                    if (run) nx = man.X;
                    double sx = stone ? 0 : run ? dir : (nx - man.X) * dir < aside ? -dir : 0, sz = 0;
                    if (o != null)
                    {
                        double od = Combat.Dist(o, man);
                        best = Math.Min(best, od);
                        // At the one who has come, while he looks the other way.
                        if (!lie && !on && od < 7 && Hearing.Cone(st, o, man.X - o.X, man.Z - o.Z, od) < 0.4) { sx = o.X - man.X; sz = o.Z - man.Z; up = true; who = o; d = od; }
                    }
                    if (on && went >= 0 && !down)
                    {
                        // On round behind the others, bent double, over the bank five metres behind the last of them.
                        var last = st.Men.Where(x => x.Alive && x.Squad == sq.Id && !Hearing.Out(x)).OrderBy(x => x.X * dir).First();
                        double tx = Math.Abs(man.Z - last.Z) > 2 ? last.X - dir * 5 : last.X;
                        sx = tx - man.X; sz = Math.Abs(man.X - tx) < 1.5 || Math.Abs(man.Z - last.Z) <= 2 ? last.Z - man.Z : 0; up = true;
                        who = last; d = Combat.Dist(last, man);
                    }
                    m.Issue(Command.Steer(by, sx, sz, run, run ? Posture.Standing : up ? Posture.Crouched : Posture.Prone));
                    bool reach = !lie && d <= 1.9 && Hearing.Unawares(st, man, who);
                    m.Issue(Command.Aim(by, who.X, who.Z, Sight.Hip, reach, reach ? who.Id : -1, 0));
                    Tick(m, keep);
                    if (reach && !who.Alive && !down)
                    {
                        down = true; fell.Add((st.Tick - wary) * Tune.Dt); how += $" struck down {who.Id} at {(st.Tick - wary) * Tune.Dt:F1} s";
                        if (who.Id == went) struck++; else reached++;
                    }
                    foreach (var e in st.Events.Skip(m.TickEventsFrom))
                    {
                        if (e.Kind == EventKind.Wary && wary < 0) { wary = st.Tick; off.Add(d); how += $" wary at {d:F0} m"; }
                        if (e.Kind != EventKind.GoesToSee) continue;
                        how += $" {e.Target} goes at {(st.Tick - wary) * Tune.Dt:F1} s";
                        if (went < 0) { went = e.Target.Value; came.Add((st.Tick - wary) * Tune.Dt); }
                        if (e.Rounds == 2 && down) two++;
                    }
                    if (man.Seen && !seen) { seen = true; found++; if (!down) foundFirst++; how += $" found at {(wary < 0 ? 0 : (st.Tick - wary) * Tune.Dt):F1} s, {Near(st, sq, man, out _):F1} m"; }
                    if (seen) break;
                }
                if (went >= 0) near.Add(best);
                if (list) Console.WriteLine($"    seed {seed}:{how}");
            }
            Console.WriteLine($"  {sc.Id}: one man of {Match.Name(by)}'s {(stone ? "flat behind the bank, behind a squad holding its place, and a stone past him" : $"at a run along the far side of the bank behind a squad holding its place, flat {slow * Tune.Dt:F1} s after it is wary")}, {n} seeds, a minute");
            Console.WriteLine($"  wary of him {Mid(off):F0} m off; a man came to see in {came.Count}, {Mid(came):F1} s after, and to {Mid(near):F1} m of him; he was found in {found}{(lie ? "" : $", {foundFirst} of them before he had struck anybody; " + (on ? $"round behind them he struck one of the others down in {reached}" : $"he struck down the one who came in {struck} ({Mid(fell):F0} s after), and two came for that one in {two}"))}");
            return 0;
        }

        /// <summary>
        /// `flanked`: a squad fired on from more than sixty degrees off its front, having fired at nobody to its side in the last
        /// five seconds, and how long before a man of it fires at that squad, or at anyone more than forty-five off; once a squad
        /// in twenty seconds. And the same of those that were where they meant to be or on their way there under arms, and of those on
        /// the run (rushing, going in, crossing a river, falling back), who are not to stop for it.
        /// </summary>
        public static int Flanked(string[] a)
        {
            var sc = Scenarios.ById(a.Skip(1).FirstOrDefault(x => Scenarios.ById(x) != null) ?? "firebase");
            int seeds = Arg(a, "seeds", 12), from = Arg(a, "from", 1);
            const int Wait = 200;
            var took = new List<double>();
            var ran = new (int n, List<double> took)[] { (0, new List<double>()), (0, new List<double>()) };
            int n = 0, never = 0, busy = 0, lost = 0, faced = 0;
            double minutes = 0;
            var why = new Dictionary<string, int>();
            for (int seed = from; seed < from + seeds; seed++)
            {
                var o = sc.Options(seed, null, Difficulty.Veteran);
                Program.Rules(o, a);
                var m = new LiveMatch(o);
                var st = m.State;
                // The squad shot at: since when, by whom, and what it was doing two seconds on; until when it is not counted again;
                // and when it last fired to its flank.
                var open = new Dictionary<int, (int t, int by, string what)>();
                var run = new Dictionary<int, int>();
                var shut = new Dictionary<int, int>();
                var aside = new Dictionary<int, int>();
                // Those of them who have fired at somebody else since: at whom, last, and how far off he was.
                var other = new Dictionary<int, (int n, double at)>();
                while (!st.Over)
                {
                    m.Step();
                    minutes += Tune.Dt / 60;
                    for (int i = m.TickEventsFrom; i < st.Events.Count; i++)
                    {
                        var e = st.Events[i];
                        if (e.Kind == EventKind.FlankFaced) faced++;
                        if (e.Kind == EventKind.Kill && open.ContainsKey(st.Men[e.Id].Squad)) lost++;
                        if (e.Kind != EventKind.Fire || !e.Target.HasValue) continue;
                        var s = st.Men[e.Id]; var t = st.Men[e.Target.Value];
                        bool at = open.TryGetValue(s.Squad, out var was);
                        if (Off(st, s, t, 0.7071) || (at && was.by == t.Squad))
                        {
                            aside[s.Squad] = st.Tick;
                            if (at) { took.Add((st.Tick - was.t) * Tune.Dt); ran[run[s.Squad]].took.Add((st.Tick - was.t) * Tune.Dt); open.Remove(s.Squad); shut[s.Squad] = st.Tick + 400; }
                        }
                        else if (at) other[s.Squad] = (other.GetValueOrDefault(s.Squad).n + 1, Combat.Dist(s, t));
                        if (!Off(st, t, s) || Combat.Dist(s, t) > 40 || st.Squads[t.Squad].Post >= 0) continue;
                        if (open.ContainsKey(t.Squad) || (shut.TryGetValue(t.Squad, out int until) && st.Tick < until)) continue;
                        if (aside.TryGetValue(t.Squad, out int last) && st.Tick - last <= 100) continue;
                        open[t.Squad] = (st.Tick, s.Squad, null); other.Remove(t.Squad); n++;
                        var q = st.Squads[t.Squad];
                        run[t.Squad] = q.Order == Order.Fallback || !(q.Way == Way.March || q.Way == Way.Hold || q.Way == Way.Bound || q.Way == Way.Crawl) ? 1 : 0;
                        ran[run[t.Squad]].n++;
                    }
                    foreach (int k in open.Keys.ToList())
                    {
                        var (t0, by, what) = open[k];
                        if (!st.Men.Any(x => x.Alive && x.Squad == k)) { open.Remove(k); n--; ran[run[k]].n--; continue; }
                        if (st.Tick - t0 == 40) open[k] = (t0, by, Why(st, st.Squads[k], st.Squads[by]));
                        if (st.Tick - t0 < Wait) continue;
                        never++; open.Remove(k); shut[k] = st.Tick + 400;
                        if (other.TryGetValue(k, out var at)) { busy++; what = $"{(at.at < 15 ? "busy with one <15 m" : "busy with others")}; {what}"; }
                        if (what != null) why[what] = why.GetValueOrDefault(what) + 1;
                        if (a.Contains("list")) Console.WriteLine($"    seed {seed} t{t0} squad {k} by {by}: {what}");
                    }
                }
                n -= open.Count;
                foreach (int k in open.Keys) ran[run[k]].n--;
            }
            string within(double s) => $"{100.0 * took.Count(x => x <= s) / Math.Max(1, n):F0}%";
            Console.WriteLine($"  {sc.Id}, {seeds} seeds, {minutes:F0} minutes: fired on from off its front {n} times ({n / minutes:F1} a minute); fired back or to its side within 2 s in {within(2)}, 4 s {within(4)}, 10 s {within(10)}, or was busy with somebody else {100.0 * busy / Math.Max(1, n):F0}%; the middle one {Mid(took):F1} s; {lost / (double)Math.Max(1, n):F2} men lost before it did; turned to a flank {faced / minutes:F1} a minute");
            for (int i = 0; i < 2; i++)
            {
                var (of, took1) = ran[i];
                Console.WriteLine($"    {(i == 0 ? "holding, marching or by halves" : "on the run, or falling back  ")} {of} times: within 2 s in {100.0 * took1.Count(x => x <= 2) / Math.Max(1, of):F0}%, 4 s {100.0 * took1.Count(x => x <= 4) / Math.Max(1, of):F0}%, 10 s {100.0 * took1.Count(x => x <= 10) / Math.Max(1, of):F0}%");
            }
            if (a.Contains("why")) foreach (var kv in why.OrderByDescending(x => x.Value).Take(24)) Console.WriteLine($"      {kv.Value,4}  {kv.Key}");
            return 0;
        }

        /// <summary>Is b more than sixty degrees off a's front, his enemy's end of the lane?</summary>
        static bool Off(SimState st, Man a, Man b, double cos = 0.5) => (b.X - a.X) * Combat.Advance(st, a.Side) < cos * Combat.Dist(a, b);

        /// <summary>Two seconds after a squad was opened on from off its front and has not fired back: what it is doing.</summary>
        static string Why(SimState st, Squad sq, Squad by)
        {
            var men = st.Men.Where(x => x.Alive && x.Squad == sq.Id).ToList();
            var them = st.Men.Where(x => x.Alive && x.Squad == by.Id).ToList();
            if (men.Count == 0 || them.Count == 0) return "gone";
            double near = men.Min(x => them.Min(y => Combat.Dist(x, y)));
            bool line = men.Any(x => them.Any(y => Gunnery.Sightline(st, x, y) && !Combat.SmokeBlocks(st, x.X, x.Z, y.X, y.Z)));
            bool reach = men.Any(x => them.Any(y => Combat.Dist(x, y) <= Tactics.Reach(st, x)));
            string doing = sq.Post >= 0 ? "on a post" : sq.Order == Order.Fallback ? "falling back" : $"{sq.Way}";
            return $"{(Senses.Knows(st, sq, by.Id) ? "knows it" : "does not know it")}, {(reach ? "in reach" : "out of reach")}, {(line ? "a clear line" : "no line")}, {(men.All(x => x.Pin >= Tune.PinDrop) ? "all pinned" : men.All(x => x.Pin >= Tune.PinStop) ? "none can fire" : "")} {doing}{(st.Refuse && sq.FlankMan >= 0 ? ", turned" : "")}{(by.Post >= 0 ? ", from a post" : "")}{(by.Lane == sq.Lane ? ", same lane" : "")} {(near < 15 ? "<15" : near < 25 ? "15-25" : ">25")} m";
        }
    }
}
