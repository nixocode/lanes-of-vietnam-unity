using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.SimCs
{
    /// <summary>
    /// `stalk [id…] [seeds=N] [from=N] [side=us|vc] [stay|none] [list] [words]`: sneaking in whole matches, where `sneak` has one
    /// squad and nobody else about (PLAN §12.206). The computer commands both sides, and one man of the player's goes round the
    /// enemy's flank again and again, as somebody who has learnt the rules would: from a squad with an enemy in front of it, over
    /// into a lane beside that one with nobody of the enemy's to be seen in it, and up it, at a run only behind his own front, bent
    /// double while they are far off, and flat as he comes by them or as soon as one of them grows surer of him; then in to the
    /// bank behind them, with his grenades and his sights and a human hand on them. How often he gets there before he is found, what
    /// he kills, and how often and by what he is killed. (`stay`: the same man at the same moments, firing from his squad's place,
    /// to set it against; `none`: nobody walked, for the matches won; `stone`: he throws a stone over them to their far side as he
    /// comes near, once each time (PLAN §12.207). `crawl=` and the rest: how he goes, below.)
    /// </summary>
    public static class Stalk
    {
        /// <summary>
        /// How he goes: within how many metres of them, till he is by them, he crawls (`crawl`); how far past them he goes (`past`), and
        /// how wide of the lane's middle, away from them (`wide`); beyond how many metres he runs (`run`); how many seconds he gives it
        /// (`quit`); within how many metres of one who is looking round for him he lies still for a while (`still`: at none he goes
        /// on, flat, which got him there more often, since they come and look); within how many metres he fires at the first of them
        /// who has his back to him, from wherever he is, and does not go on to the bank (`back`); and how steady his hand is, in
        /// degrees (`hand`).
        /// </summary>
        [ThreadStatic] private static double _still, _back, _hand, _crawl, _past, _wide, _run, _quit;
        [ThreadStatic] private static Rng _dice;
        [ThreadStatic] private static bool _stone;

        /// <summary>One go at it.</summary>
        private sealed class Go
        {
            public int Man, Squad, Lane, Began;
            /// <summary>When they had lost him from sight, when he was in place behind them, when they found him; till when he lies still, and flat; when he last saw anybody; and how long he has lain still.</summary>
            public int Hid = -1, Set = -1, Found = -1, Still = -1, Flat, Saw, Lay;
            /// <summary>How sure of him the surest squad was when he last looked.</summary>
            public double Heed;
            /// <summary>Whom he has his sights on and since when, and when he last fired.</summary>
            public int On = -1, OnFrom, Fired = -1000;
            /// <summary>When he threw his stone.</summary>
            public int Stone = -1;
            /// <summary>Where they were when he set out, and how near he was to one of them when they found him.</summary>
            public double X, Off;
            public int Shot, Blown;
            public string By;
            /// <summary>Ticks on the way crawling, bent double and on his feet.</summary>
            public readonly int[] Pace = new int[3];
            public readonly HashSet<int> Thrown = new HashSet<int>();
        }

        private sealed class Tally
        {
            public readonly Dictionary<string, int> By = new Dictionary<string, int>();
            public int Goes, Gone, Found, Set, Dead, DeadThere, Shot, Blown, ShotThere, BlownThere;
            public double Seconds, There;
            public readonly int[] Pace = new int[3];
            public readonly List<double> Off = new List<double>();
        }

        public static int Run(string[] a)
        {
            var ids = Scenarios.All.Where(x => a.Skip(1).Contains(x.Id)).ToList();
            if (ids.Count == 0) ids = Scenarios.All.ToList();
            int Arg(string key, int def) => a.Where(x => x.StartsWith(key + "=")).Select(x => int.Parse(x.Substring(key.Length + 1))).DefaultIfEmpty(def).First();
            int seeds = Arg("seeds", 24), from = Arg("from", 1);
            foreach (var sc in ids)
            {
                var side = a.Contains("side=vc") ? Side.Vc : a.Contains("side=us") ? Side.Us : sc.Plays ?? Side.Us;
                One(sc, side, seeds, from, a);
            }
            return 0;
        }

        private static void One(Scenario sc, Side side, int seeds, int from, string[] a)
        {
            bool stay = a.Contains("stay"), none = a.Contains("none");
            double Try(string key, double def) => a.Where(x => x.StartsWith(key + "=")).Select(x => double.Parse(x.Substring(key.Length + 1), System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(def).First();
            _still = Try("still", 0); _hand = Try("hand", 0.3); _crawl = Try("crawl", 10); _past = Try("past", 4); _wide = Try("wide", 4); _run = Try("run", 30); _quit = Try("quit", 120); _back = Try("back", 0);
            _stone = a.Contains("stone");
            var t = new Tally();
            double minutes = 0;
            int won = 0;
            for (int seed = from; seed < from + seeds; seed++)
            {
                var o = sc.Options(seed, null, Difficulty.Veteran);
                Program.Rules(o, a);
                var m = new LiveMatch(o);
                var st = m.State;
                _dice = new Rng(seed * 7919 + 17);
                Go go = null;
                int next = 0;
                while (!st.Over && st.Tick < m.Cap)
                {
                    if (st.Phase == Phase.Fight)
                    {
                        minutes += Tune.Dt / 60;
                        if (go == null && !none && st.Tick >= next && st.Tick % 10 == 0 && (go = Choose(st, side)) != null)
                        {
                            m.Issue(Command.Take(side, go.Man));
                            if (stay) go.Set = st.Tick;
                        }
                        else if (go != null && st.Tick % 4 == 0 && Over(m, side, go, stay, out string why))
                        {
                            Count(t, st, go, stay);
                            if (a.Contains("list"))
                                Console.WriteLine($"    {sc.Id} seed {seed} t{go.Began}: man {go.Man} at squad {go.Squad} by lane {go.Lane}: {(go.Found >= 0 && go.Set < 0 ? $"found {go.Off:F0} m off after {(go.Found - go.Began) * Tune.Dt:F0} s" : go.Set >= 0 ? $"in place after {(go.Set - go.Began) * Tune.Dt:F0} s" : "not got there")}, {why}; hid after {(go.Hid < 0 ? -1 : (go.Hid - go.Began) * Tune.Dt):F0} s, lay still {go.Lay * Tune.Dt:F0} s; shot {go.Shot}, blown up {go.Blown} with {go.Thrown.Count}{(st.Men[go.Man].Alive ? "" : ", killed")}");
                            m.Issue(Command.Release(side));
                            go = null; next = st.Tick + 5 * Tune.TickHz;
                        }
                    }
                    if (go != null) foreach (var g in st.Grenades) if (g.Thrower == go.Man) go.Thrown.Add(g.Id);
                    m.Step();
                    if (go != null) { Kills(m, go); if (!st.Men[go.Man].Alive && go.By == null) go.By = What(m, go.Man); }
                }
                if (go != null) Count(t, st, go, stay);
                if (st.Winner == side) won++;
            }
            string who = Match.Name(side);
            string each(double v) => (v / Math.Max(1, t.Goes)).ToString("F2");
            string part(int n, int of) => $"{100.0 * n / Math.Max(1, of):F0}%";
            double min = Math.Max(1e-6, t.Seconds / 60);
            if (none) { Console.WriteLine($"  {sc.Id} as the {who}, {seeds} matches, {minutes:F0} minutes, {won} won, with nobody walked"); return; }
            if (stay)
            {
                Console.WriteLine($"  {sc.Id} as the {who}, {seeds} matches, {minutes:F0} minutes, {won} won: a man of the squad fires from its place {t.Goes / (double)seeds:F1} times a match, {t.Seconds / Math.Max(1, t.Goes):F0} s: killed {each(t.Shot + t.Blown)} each time ({(t.Shot + t.Blown) / min:F2} a minute), and was killed {part(t.Dead, t.Goes)} of the time ({t.Dead / min:F2} a minute)");
                return;
            }
            t.Off.Sort();
            int there = t.Set + t.Found;
            Console.WriteLine($"  {sc.Id} as the {who}, {seeds} matches, {minutes:F0} minutes, {won} won: {t.Goes / (double)seeds:F1} goes a match, {t.Seconds / Math.Max(1, t.Goes):F0} s each; the squad had gone, he was shot setting out or it took too long {part(t.Gone, t.Goes)}; found {part(t.Found, t.Goes)}{(t.Off.Count > 0 ? $", {t.Off[t.Off.Count / 2]:F0} m from them (the middle one; {t.Off[t.Off.Count / 4]:F0} to {t.Off[t.Off.Count * 3 / 4]:F0} m the middle half)" : "")}; behind them and not found {part(t.Set, t.Goes)}; after {t.There / Math.Max(1, there):F0} s; on the way {part(t.Pace[0], t.Pace.Sum())} crawling, {part(t.Pace[1], t.Pace.Sum())} bent double, {part(t.Pace[2], t.Pace.Sum())} at a run");
            Console.WriteLine($"    from there killed {t.ShotThere / (double)Math.Max(1, there):F2} with his rifle and {t.BlownThere / (double)Math.Max(1, there):F2} with his grenades, and was killed {part(t.DeadThere, there)}; of all his goes killed {each(t.Shot + t.Blown)} ({(t.Shot + t.Blown) / min:F2} a minute), and was killed {part(t.Dead, t.Goes)} ({t.Dead / min:F2} a minute){(t.By.Count > 0 ? ": " + string.Join(", ", t.By.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")) : "")}");
        }

        private static void Count(Tally t, SimState st, Go go, bool stay)
        {
            bool dead = !st.Men[go.Man].Alive;
            for (int i = 0; i < 3; i++) t.Pace[i] += go.Pace[i];
            if (dead) { string by = go.By ?? "a shot"; if (go.Hid < 0 && !stay) by += " setting out"; t.By.TryGetValue(by, out int had); t.By[by] = had + 1; }
            t.Goes++; t.Shot += go.Shot; t.Blown += go.Blown; if (dead) t.Dead++;
            t.Seconds += (st.Tick - go.Began) * Tune.Dt;
            if (stay) return;
            if (go.Set < 0 && go.Found < 0) { t.Gone++; return; }
            if (go.Set >= 0) t.Set++; else { t.Found++; t.Off.Add(go.Off); }
            t.ShotThere += go.Shot; t.BlownThere += go.Blown; t.There += ((go.Set >= 0 ? go.Set : go.Found) - go.Began) * Tune.Dt;
            if (dead) t.DeadThere++;
        }

        /// <summary>What killed him, this tick: a trap, a blast, or a round.</summary>
        private static string What(LiveMatch m, int man)
        {
            var ev = m.State.Events;
            for (int i = ev.Count - 1; i >= m.TickEventsFrom; i--)
            {
                if (ev[i].Kind != EventKind.Kill || ev[i].Id != man) continue;
                for (int k = i - 1; k >= m.TickEventsFrom; k--)
                    switch (ev[k].Kind)
                    {
                        case EventKind.TrapSprung: return "a trap";
                        case EventKind.GrenadeBlast: case EventKind.SatchelBlast: case EventKind.Shell: return "a blast";
                        case EventKind.Fire: case EventKind.Melee: return "a shot";
                    }
            }
            return "a shot";
        }

        /// <summary>His own kills this tick: with his rifle, and by a grenade of his.</summary>
        private static void Kills(LiveMatch m, Go go)
        {
            var ev = m.State.Events;
            for (int i = m.TickEventsFrom; i < ev.Count; i++)
            {
                bool shot = (ev[i].Kind == EventKind.Fire || ev[i].Kind == EventKind.Melee) && ev[i].Id == go.Man, blast = ev[i].Kind == EventKind.GrenadeBlast && go.Thrown.Contains(ev[i].Id);
                if (!shot && !blast) continue;
                // (What each of them did is written after it, to the next.)
                for (int k = i + 1; k < ev.Count && ev[k].Kind != EventKind.Fire && ev[k].Kind != EventKind.Melee && ev[k].Kind != EventKind.GrenadeBlast; k++)
                {
                    if (ev[k].Kind != EventKind.Kill || ev[k].Side == m.State.Men[go.Man].Side) continue;
                    if (blast) go.Blown++; else if (ev[k].Id == ev[i].Target) go.Shot++;
                }
            }
        }

        /// <summary>An enemy in front of one of his squads, standing where it is, with a lane beside it that has nobody in it to be seen: and the man to go.</summary>
        private static Go Choose(SimState st, Side side)
        {
            if (st.Walls.Count > 0) return null;
            double dir = Combat.Advance(st, side);
            Go best = null;
            double least = double.PositiveInfinity;
            foreach (var them in st.Squads)
            {
                if (them.Side == side || !Middle(st, them, out double ex) || them.Order != Order.Hold) continue;
                foreach (var own in st.Squads)
                {
                    if (own.Side != side || own.Lane != them.Lane || st.Men.Count(x => x.Alive && x.Squad == own.Id) < 3) continue;
                    var man = st.Men.Where(x => x.Alive && x.Squad == own.Id && (x.Weapon == Weapon.M16 || x.Weapon == Weapon.Ak || x.Weapon == Weapon.Rifle) && x.Pin < Tune.PinDrop && x.High <= 0 && x.Climb == 0 && Possess.CanTake(st, side, x.Id))
                                    .OrderBy(x => x.X * dir).FirstOrDefault();
                    if (man == null) continue;
                    double ahead = (ex - man.X) * dir;
                    if (ahead < 12 || ahead > 45 || ahead >= least) continue;
                    for (int l = 0; l < st.Lanes.Length; l++)
                    {
                        if (Math.Abs(l - them.Lane) != 1 || Shut(st, side, l, man.X, ex + dir * 14, dir)) continue;
                        least = ahead;
                        best = new Go { Man = man.Id, Squad = them.Id, Lane = l, Began = st.Tick, X = ex, Saw = st.Tick };
                    }
                }
            }
            return best;
        }

        /// <summary>Is there an enemy to be seen in that lane from here to there, or the river to wade?</summary>
        private static bool Shut(SimState st, Side side, int lane, double from, double to, double dir)
        {
            foreach (var e in st.Men)
                if (e.Alive && e.Side != side && e.Seen && Math.Abs(e.Z - st.Lanes[lane]) < 6.5 && (e.X - from) * dir > -4 && (e.X - to) * dir < 0) return true;
            for (double x = from; (to - x) * dir > 0; x += dir) if (st.Water && Water.Wet(st, lane, x)) return true;
            return false;
        }

        private static bool Middle(SimState st, Squad sq, out double x)
        {
            x = 0;
            int n = 0;
            foreach (var m in st.Men) if (m.Alive && m.Squad == sq.Id) { x += m.X; n++; }
            if (n > 0) x /= n;
            return n >= 2;
        }

        /// <summary>
        /// He shoots as a man at a mouse does (`hand=0`: as a machine does): he has to find each new man, half a second and a fiftieth
        /// more for every metre; his crosshair is a third of a degree off him, give or take; and past fifteen metres he fires a round
        /// at a time and brings it back.
        /// </summary>
        private static void Shoot(LiveMatch m, Side side, Go go, Man me, Man at, double dir)
        {
            var st = m.State;
            if (at == null) { go.On = -1; m.Issue(Command.Aim(side, me.X + dir * 10, me.Z, Sight.Sights, false)); return; }
            double d = Combat.Dist(me, at);
            if (_hand <= 0) { m.Issue(Command.Aim(side, at.X, at.Z, Sight.Sights, true, at.Id, 0)); return; }
            // (The one he has his sights on, while he can still be shot at.)
            if (go.On >= 0 && go.On != at.Id)
            {
                var was = st.Men[go.On];
                if (was.Alive && was.Seen && Combat.Dist(me, was) < 45 && Senses.Open(st, me, was)) { at = was; d = Combat.Dist(me, at); }
            }
            if (go.On != at.Id) { go.On = at.Id; go.OnFrom = st.Tick; }
            bool ready = (st.Tick - go.OnFrom) * Tune.Dt >= 0.5 + 0.02 * d && (d < 15 || st.Tick - go.Fired >= 14);
            // (Twelve draws and six off is as near a bell as this needs.)
            double bell = -6;
            for (int i = 0; i < 12; i++) bell += _dice.Next();
            double off = Math.Abs(bell) * _hand * (Math.PI / 180) * d;
            if (ready) go.Fired = st.Tick;
            m.Issue(Command.Aim(side, at.X, at.Z, Sight.Sights, ready, at.Id, off));
        }

        /// <summary>His next few hundredths of a second: true, and why, when this go is over.</summary>
        private static bool Over(LiveMatch m, Side side, Go go, bool stay, out string why)
        {
            var st = m.State;
            var me = st.Men[go.Man];
            var them = st.Squads[go.Squad];
            why = "";
            if (!me.Alive) { why = "dead"; return true; }
            double dir = Combat.Advance(st, side), since = (st.Tick - go.Began) * Tune.Dt;
            bool some = Middle(st, them, out double ex);
            var near = st.Men.Where(e => e.Alive && e.Side != side && e.Seen).OrderBy(e => Combat.Dist(me, e)).FirstOrDefault();
            double d = near == null ? 1e9 : Combat.Dist(me, near);
            bool known = st.Squads.Any(q => q.Side != side && Hearing.Knows(st, q));
            if (go.Hid >= 0 && go.Found < 0 && go.Set < 0 && known) { go.Found = st.Tick; go.Off = d; go.Saw = st.Tick; }

            if (go.Set >= 0 || go.Found >= 0)
            {
                // There, or found: he fights from where he is, till there is nobody for him to shoot at or it has gone on long enough.
                double fought = (st.Tick - (go.Set >= 0 ? go.Set : go.Found)) * Tune.Dt;
                var at = st.Men.Where(e => e.Alive && e.Side != side && e.Seen && Combat.Dist(me, e) < 45 && Senses.Open(st, me, e)).OrderBy(e => Combat.Dist(me, e)).FirstOrDefault();
                m.Issue(Command.Steer(side, 0, 0, false, Posture.Crouched));
                if (at != null) go.Saw = st.Tick;
                // (A grenade first, with none of his own by them.)
                if (!stay && at != null && me.Grenades > 0 && me.FragCooldown == 0 && d > 6 && Combat.Dist(me, at) < Tune.HeldFragRange - 2
                    && !st.Men.Any(o => o.Alive && o.Side == side && JsMath.Hypot(o.X - at.X, o.Z - at.Z) < Tune.FragRadius + 2)) m.Issue(Command.Throw(side, at.X, at.Z));
                Shoot(m, side, go, me, at, dir);
                if (fought > (stay ? 40 : 15)) { why = "enough"; return true; }
                if (st.Tick - go.Saw > 5 * Tune.TickHz) { why = "nobody left to shoot at"; return true; }
                return false;
            }
            if (since > _quit) { why = "too long"; return true; }
            if (!some || them.Order == Order.Fallback || Math.Abs(ex - go.X) > 15)
            {
                // They have moved: whoever of the enemy's is beside the lane he is in now, coming on or standing; and with nobody
                // there he goes on up it till there is.
                Squad other = null;
                double least = 45;
                foreach (var q in st.Squads)
                {
                    if (q.Side == side || Math.Abs(q.Lane - go.Lane) != 1 || q.Order == Order.Fallback || st.Tick - q.SeenAt > 5 * Tune.TickHz || !Middle(st, q, out double qx)) continue;
                    double away = Math.Abs(qx - me.X) - (q == them ? 8 : 0);
                    if ((qx - me.X) * dir > -18 && away < least) { least = away; other = q; }
                }
                if (other != null) { them = other; Middle(st, them, out ex); go.Squad = them.Id; go.X = ex; }
                else
                {
                    if (go.Hid < 0) { why = !some ? "they were dead" : them.Order == Order.Fallback ? "they fell back" : "they had gone"; return true; }
                    if (me.X * dir > st.HalfLength - 25) { why = "nobody there"; return true; }
                    ex = me.X + dir * 20;
                }
            }

            double lz = st.Lanes[go.Lane], bank = (lz + st.Lanes[them.Lane]) * 0.5, his = Math.Sign(lz - bank), past = ex + dir * (them.Order == Order.Hold ? _past : Math.Min(_past, 3));
            bool over = (me.Z - bank) * his > 1;
            m.Issue(Command.Aim(side, me.X + dir * 10, me.Z, Sight.Hip, false));
            // First out of their sight: they saw him go. Over the bank at a run, and flat behind it till they have lost him.
            if (go.Hid < 0)
            {
                if (over && me.Lone && !known) { go.Hid = st.Tick; return false; }
                if (since > 30) { why = "they would not lose him"; return true; }
                bool there = (me.Z - bank) * his > 2.5;
                m.Issue(Command.Steer(side, 0, there ? 0 : his, !there, there ? Posture.Prone : Posture.Standing));
                return false;
            }

            // On the way. As soon as one of them grows surer of him he goes flat, and on; while one is looking round for him from close by he lies still.
            double heed = 0, close = 1e9;
            foreach (var q in st.Squads)
                if (q.Side != side && Squads.AnyAlive(st, q.Id) && q.LoneHeed > heed) heed = q.LoneHeed;
            foreach (var e in st.Men)
                if (e.Alive && e.Side != side && st.Squads[e.Squad].LoneHeed >= Tune.WaryAt) close = Math.Min(close, Combat.Dist(me, e));
            if (heed > go.Heed + 1e-9 && heed >= 0.1 || heed >= 0.5) go.Flat = st.Tick + 50;
            go.Heed = heed;
            if (close < _still && go.Still < 0 && me.Lone) go.Still = st.Tick;
            else if (go.Still >= 0 && (heed < Tune.WaryAt * 0.5 || st.Tick - go.Still > 8 * Tune.TickHz)) go.Still = -1;
            if (go.Still >= 0) { go.Lay += 4; m.Issue(Command.Steer(side, 0, 0, false, Posture.Prone)); return false; }

            if (_back > 0 && !known && st.Men.Any(e => e.Alive && e.Side != side && (me.X - e.X) * dir > 0 && Combat.Dist(me, e) < _back && Hearing.Unawares(st, me, e) && Senses.Sees(st, me, e))) { go.Set = go.Saw = st.Tick; return false; }

            // A stone, six metres past the nearest of them from where he is, with none of them looking for him yet; and flat till it is down.
            int down = go.Stone < 0 ? -1000 : st.Tick - go.Stone - Tune.StoneFlies;
            if (_stone && go.Stone < 0 && near != null && d < 19 && d > 5 && heed < Tune.WaryAt && (past - me.X) * dir > 1)
            {
                m.Issue(Command.Stone(side, near.X + (near.X - me.X) / d * 6, near.Z + (near.Z - me.Z) / d * 6));
                go.Stone = st.Tick; down = -Tune.StoneFlies;
            }
            if (go.Stone >= 0 && down < 8) { m.Issue(Command.Steer(side, 0, 0, false, Posture.Prone)); return false; }
            bool dash = go.Stone >= 0 && down < Tune.StoneTurn - 8;

            double tx, tz;
            // (Wide of them as he goes by, on the far side of the lane; in to the bank once he is behind them.)
            if ((past - me.X) * dir > 1) { tx = past; tz = lz + his * _wide; }
            else { tx = me.X; tz = bank + his * 1.6; if (Math.Abs(me.Z - tz) < 0.7) { go.Set = st.Tick; go.Saw = st.Tick; return false; } }
            // (At a run only behind his own front.)
            double front = double.NegativeInfinity;
            foreach (var o in st.Men) if (o.Alive && o.Side == side && o != me) front = Math.Max(front, o.X * dir);
            bool run = d > _run && st.Tick >= go.Flat && me.X * dir < front - 2 || dash && (past - me.X) * dir > 1;
            // (Abreast of them and near, he crawls.)
            bool low = st.Tick < go.Flat || d < _crawl && (ex - me.X) * dir > -4;
            m.Issue(Command.Steer(side, tx - me.X, tz - me.Z, run, run ? Posture.Standing : low ? Posture.Prone : Posture.Crouched));
            go.Pace[run ? 2 : low ? 0 : 1] += 4;
            return false;
        }
    }
}
