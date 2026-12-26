using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Hearing, PLAN §12.200): men face a way, see that way best, and hear what is near them. The
    /// owner, 2026-12-25: "ai is very dumb and doesnt handle flanks at all sometimes, soldiers need to be radius aware
    /// especially of noise, so we can make sneaking a tactic".
    ///
    /// Until now a man had no front and no ears: he saw as far behind him as before him, and a squad that had any man of a
    /// squad in sight had all of it, so the man the player walked round their flank was known wherever he went for as long
    /// as his squad was in sight in its trench.
    ///
    ///   his front    each man faces a way: the man he is firing at, where he is going, what he has been set to look at, or
    ///                the enemy's end of the lane. He turns to a new one at half a turn a second (slower lying flat), and
    ///                fires only at a man in front of him: at one to the side he turns first
    ///   his eyes     within fifty degrees or so of his front he sees as far as ever; square to his side a third of that;
    ///                behind him a twelfth. A man bent double or crawling draws no more eyes than one who is still
    ///   his ears     a step carries: a crawl two metres, bent double three, a walk ten, a run eighteen; a climb, a magazine
    ///                changed, a wade each its own; less over the bank between the lanes. Fire close by drowns half of it.
    ///                A shot carries across the map, a blast draws every eye near it to where it went off
    ///   by himself   the man the player walks, with none of his squad near him, is noticed for himself and not through his
    ///                squad: a squad grows surer of him, faster the nearer he is and the more in front of it. Unsure, it has a
    ///                man turn and look (Wary); sure, it has found him (Spotted) and shoots, and the squads beside it look for
    ///                him. Out of everyone's sight for three seconds he is lost again, and they look where he was
    ///   unawares     a man shot at from where he was not looking, by one his squad did not know of, is easier to hit, and
    ///                his squad's heads go down (Ambushed). Struck down from behind, he makes no sound
    ///
    /// The same for both sides: the player's squads have the same eyes and ears, and a computer's squad come up from behind
    /// is heard and seen as his are. No random draws, no transcendentals but square roots. Off, the match is what it was to
    /// the bit.
    /// </summary>
    public static class Hearing
    {
        // --- by himself -----------------------------------------------------------------

        /// <summary>The side's man who is by himself (<see cref="Man.Lone"/>), or null.</summary>
        public static Man Loner(SimState st, Side side)
        {
            int id = st.LoneMan[(int)side];
            return id >= 0 ? st.Men[id] : null;
        }

        /// <summary>
        /// Who is by himself this tick, a man a side at the most: the one the player walks, further than AloneFrom from every
        /// living man of his squad (or the last of it), and until he is back within AloneUntil of one, let go or not. He is
        /// taken out of his squad's roster: whoever finds him has not found it, nor the other way about.
        /// </summary>
        private static void Alone(SimState st, List<List<Man>> rosters)
        {
            for (int s = 0; s < 2; s++)
            {
                int was = st.LoneMan[s], now = -1, held = Possess.HeldBy(st, (Side)s);
                Man m = held >= 0 && st.Men[held].Alive ? st.Men[held] : was >= 0 && st.Men[was].Alive ? st.Men[was] : null;
                if (m != null && m.Squad >= 0)
                {
                    double near = double.PositiveInfinity;
                    var own = rosters[m.Squad];
                    for (int i = 0; i < own.Count; i++)
                    {
                        if (own[i] == m) continue;
                        double dx = own[i].X - m.X, dz = own[i].Z - m.Z;
                        near = Math.Min(near, dx * dx + dz * dz);
                    }
                    double from = m.Lone ? Tune.AloneUntil : Tune.AloneFrom;
                    // (The last of his squad, and let go: he is his squad, and its mind has him.)
                    if (double.IsInfinity(near) ? m.Held : near > from * from) now = m.Id;
                }
                if (now != was) Part(st, (Side)s, was, now);
                if (now >= 0) rosters[st.Men[now].Squad].Remove(st.Men[now]);
            }
        }

        /// <summary>
        /// The side's man by himself is another now, or nobody: what the enemy knew of the last is over (of a man back with his
        /// squad, that is where the squad is); the new one the squads that have his squad in sight have seen go.
        /// </summary>
        private static void Part(SimState st, Side side, int was, int now)
        {
            st.LoneMan[(int)side] = now;
            if (was >= 0) st.Men[was].Lone = false;
            if (now >= 0) st.Men[now].Lone = true;
            for (int a = 0; a < st.Squads.Count; a++)
            {
                var sa = st.Squads[a];
                if (sa.Side == side) continue;
                if (was >= 0 && st.Men[was].Alive && sa.LoneKnownAt > Senses.At(sa.KnownAt, st.Men[was].Squad))
                    Senses.Set(sa.KnownAt, st.Men[was].Squad, sa.LoneKnownAt);
                sa.LoneHeed = sa.Lure = 0; sa.LoneKnownAt = sa.LoneSawAt = Senses.Never;
                if (now < 0 || !Senses.Knows(st, sa, st.Men[now].Squad)) continue;
                var m = st.Men[now];
                sa.LoneHeed = 1; sa.LoneX = m.X; sa.LoneZ = m.Z;
                sa.LoneKnownAt = Senses.At(sa.KnownAt, m.Squad);
            }
        }

        /// <summary>Has the squad the enemy's man who is by himself in sight, or had within the last LoneKeep ticks?</summary>
        public static bool Knows(SimState st, Squad sq) => st.Tick - sq.LoneKnownAt <= Tune.LoneKeep;

        /// <summary>
        /// Does the squad still know where he is: in sight, or lost lately and not gone from where it last had him? (Of a squad
        /// it remembers where that was; of one man who has slipped away it knows nothing.)
        /// </summary>
        public static bool Remembers(SimState st, Squad sq, Man lone)
        {
            if (Knows(st, sq)) return true;
            if (st.Tick - sq.LoneKnownAt > Tune.LoneMemory) return false;
            double dx = lone.X - sq.LoneX, dz = lone.Z - sq.LoneZ;
            return dx * dx + dz * dz <= Tune.LoneStray * Tune.LoneStray;
        }

        /// <summary>Has any enemy squad found the man who is by himself, and not lost him?</summary>
        internal static bool Found(SimState st, Man lone)
        {
            for (int i = 0; i < st.Squads.Count; i++)
                if (st.Squads[i].Side != lone.Side && Knows(st, st.Squads[i])) return true;
            return false;
        }

        /// <summary>By himself, and no enemy squad has him: what the enemy's commander does not know either.</summary>
        public static bool Hidden(Man m) => m.Lone && !m.Seen;

        // --- his eyes ---------------------------------------------------------------------

        /// <summary>
        /// How much of his sight a man has toward a place (dx, dz) from him, <paramref name="d"/> metres off: all of it within
        /// 53 degrees of the way he faces, ConeSide square to his side, ConeBack behind. (Up on a post, or at a carrier's
        /// gun, he looks about him.)
        /// </summary>
        public static double Cone(SimState st, Man o, double dx, double dz, double d)
        {
            if (d < 1e-6) return 1;
            double fx = o.FaceX, fz = o.FaceZ;
            if (fx == 0 && fz == 0) fx = Combat.Advance(st, o.Side);
            double cos = (fx * dx + fz * dz) / d, c;
            if (cos >= Tune.ConeFront) return 1;
            if (cos >= 0) c = Tune.ConeSide + (1 - Tune.ConeSide) * cos / Tune.ConeFront;
            else if (cos > -Tune.ConeFront) c = Tune.ConeBack + (Tune.ConeSide - Tune.ConeBack) * (cos + Tune.ConeFront) / Tune.ConeFront;
            else c = Tune.ConeBack;
            if (o.High > 0 || (st.Armour && Armour.Mount(st, o) != null)) c = Math.Max(c, Tune.ConePost);
            return c;
        }

        /// <summary>Does he see that man, facing as he does? (Senses.Sees is his sight whichever way he looks.)</summary>
        public static bool Sees(SimState st, Man o, Man t)
        {
            double dx = t.X - o.X, dz = t.Z - o.Z, d2 = dx * dx + dz * dz, r = Senses.Sight(st, o, t);
            if (d2 > r * r) return false;
            double d = Math.Sqrt(d2);
            return d <= r * Cone(st, o, dx, dz, d) && Senses.Open(st, o, t);
        }

        /// <summary>
        /// Does any man of the squad (and its own man by himself, if he is its) see any of those men? The way he faces; or
        /// whichever way, those his squad has in sight already: it does not lose a squad for having turned its head.
        /// </summary>
        private static bool Spots(SimState st, List<Man> men, Man ours, List<Man> targets, bool known)
        {
            for (int i = 0; i < men.Count + (ours != null ? 1 : 0); i++)
            {
                var o = i < men.Count ? men[i] : ours;
                for (int j = 0; j < targets.Count; j++)
                    if (known ? Senses.Sees(st, o, targets[j]) : Sees(st, o, targets[j])) return true;
            }
            return false;
        }

        // --- his ears ---------------------------------------------------------------------

        /// <summary>From how far off he is heard now, in metres: by how he moves, or what he is doing. 0: he is still and quiet.</summary>
        public static double Noise(SimState st, Man m)
        {
            double n = 0;
            if (m.Rest == 0)
            {
                if (m.Posture == Posture.Prone) n = Tune.NoiseCrawl;
                else if (m.Posture == Posture.Crouched) n = Tune.NoiseCrouch;
                else if (m.Held) n = m.Sights != Sim.Sight.Hip ? Tune.NoiseStalk : m.SteerRun ? Tune.NoiseRun : Tune.NoiseWalk;
                else n = (st.Bearing ? m.Pace > (Tune.SpeedWalk + Tune.SpeedRush) * 0.5 : Gunnery.Rushing(st.Squads[m.Squad])) ? Tune.NoiseRun : Tune.NoiseWalk;
                if (st.Water && Water.In(st, m)) n = Math.Max(n, Tune.NoiseWater);
            }
            if (m.Vault > 0 || m.Climb != 0) n = Math.Max(n, Tune.NoiseClimb);
            if (m.Reloading > 0) n = Math.Max(n, Tune.NoiseReload);
            return n;
        }

        /// <summary>What is left of a sound between two places: less over each bank or terrace wall between them that stands there.</summary>
        public static double Carries(SimState st, double ax, double az, double bx, double bz)
        {
            double left = Over(st.BankZ, st.BankHeight > 0 ? 0 : -1, st, ax, az, bx, bz);
            for (int i = 0; i < st.MoreBanks.Length; i++) left *= Over(st.MoreBanks[i].Z, i + 1, st, ax, az, bx, bz);
            for (int i = 0; i < st.Walls.Count; i++)
            {
                double za = az - st.Walls[i].Z, zb = bz - st.Walls[i].Z;
                if (za * zb >= 0) continue;
                if (!Terraces.AtStair(st.Walls[i], ax + (bx - ax) * (za / (za - zb)))) left *= Tune.NoiseWall;
            }
            return left;
        }

        private static double Over(double bankZ, int bank, SimState st, double ax, double az, double bx, double bz)
        {
            double za = az - bankZ, zb = bz - bankZ;
            if (bank < 0 || za * zb >= 0) return 1;
            double x = ax + (bx - ax) * (za / (za - zb));
            double height = bank == 0 ? Gunnery.Bank(st, x) : Gunnery.Bank(st.MoreBanks[bank - 1].Height, st.MoreBanks[bank - 1].Phase, x);
            return height >= Tune.NoiseBankHigh ? Tune.NoiseBank : 1;
        }

        /// <summary>How loud he is to this squad, if louder than what it has heard already (0: nothing; 1: at its feet), and where he is.</summary>
        private static void Loudest(SimState st, Squad sa, List<Man> men, Man t, ref double loud, ref double x, ref double z)
        {
            double n = Noise(st, t), l = n > 0 ? Loud(st, sa, men, t.X, t.Z, n) : 0;
            if (l > loud) { loud = l; x = t.X; z = t.Z; }
        }

        /// <summary>How loud a sound at a place is to this squad, one that is heard from <paramref name="n"/> metres off (0: it does not hear it; 1: at its feet).</summary>
        internal static double Loud(SimState st, Squad sa, List<Man> men, double x, double z, double n)
        {
            double loud = 0;
            if (st.Tick <= sa.DeafUntil) n *= Tune.NoiseMasked;
            for (int i = 0; i < men.Count; i++)
            {
                double dx = x - men[i].X, dz = z - men[i].Z, d2 = dx * dx + dz * dz;
                if (d2 >= n * n) continue;
                loud = Math.Max(loud, 1 - Math.Sqrt(d2) / (n * Carries(st, men[i].X, men[i].Z, x, z)));
            }
            return loud;
        }

        private static double PerTick(double loud) => (Tune.HearFar + (Tune.HearNear - Tune.HearFar) * loud) * Tune.Dt;

        /// <summary>
        /// What was fired and what went off in the tick before: near a squad it drowns a step; from an enemy it does not know
        /// of, a shot tells it which way, and a blast draws its eyes to where it was.
        /// </summary>
        private static void Din(SimState st, List<List<Man>> rosters)
        {
            for (int i = st.Events.Count - 1; i >= 0 && st.Events[i].Tick >= st.Tick - 1; i--)
            {
                var e = st.Events[i];
                bool shot = e.Kind == EventKind.Fire || e.Kind == EventKind.Launch, blast = e.Kind == EventKind.Shell || e.Kind == EventKind.GrenadeBlast || e.Kind == EventKind.SatchelBlast;
                if (shot)
                {
                    var s = st.Men[e.Id];
                    for (int a = 0; a < st.Squads.Count; a++)
                    {
                        if (rosters[a].Count == 0) continue;
                        var sa = st.Squads[a];
                        double d = Nearest(rosters[a], s.X, s.Z, out _);
                        if (d <= Tune.DrownWithin) sa.DeafUntil = st.Tick + Tune.DrownTicks;
                        bool atUs = sa.Side != s.Side && e.Target.HasValue && st.Men[e.Target.Value].Squad == a;
                        if (atUs && st.Stones) Stones.Over(st, sa, rosters[a]);
                        if (sa.Side == s.Side || Senses.Knows(st, sa, s)) continue;
                        // (A squad in a fight of its own does not look round at every shot in the next lane.)
                        if (!atUs && d > Tune.ShotNear && Senses.InContact(sa)) continue;
                        double add = d <= Tune.ShotNear ? Tune.ShotHeed
                                   : d <= Tune.ShotFar ? Tune.ShotHeedFar + (Tune.ShotHeed - Tune.ShotHeedFar) * (Tune.ShotFar - d) / (Tune.ShotFar - Tune.ShotNear) : 0;
                        if (atUs) add += Tune.ShotAtUs;
                        if (add > 0) Heed(sa, s.Lone, add, Tune.HeedHeard, s.X, s.Z);
                    }
                }
                else if (blast && e.X.HasValue && e.Z.HasValue)
                {
                    for (int a = 0; a < st.Squads.Count; a++)
                    {
                        if (rosters[a].Count == 0) continue;
                        var sa = st.Squads[a];
                        double d = Nearest(rosters[a], e.X.Value, e.Z.Value, out _);
                        if (d <= Tune.BlastDrown) sa.DeafUntil = Math.Max(sa.DeafUntil, st.Tick + Tune.BlastDrownTicks);
                        if (d <= Tune.BlastHeard && !Senses.InContact(sa)) Heed(sa, false, Tune.ShotHeed, Tune.ShotHeed, e.X.Value, e.Z.Value);
                    }
                }
                else if (e.Kind == EventKind.Kill)
                {
                    // One of its own falls beside it to a man it does not know of: one who sees him go looks there. (To the man by
                    // himself, that is. One who falls in the fight it is in says nothing of him: before PLAN §12.206 every such death
                    // had it looking for a man who was nowhere near.)
                    var dead = st.Men[e.Id];
                    var lone = Loner(st, Combat.Other(dead.Side));
                    if (lone == null || !By(st, i, lone) || rosters[dead.Squad].Count == 0 || Senses.Knows(st, st.Squads[dead.Squad], lone)) continue;
                    foreach (var o in rosters[dead.Squad])
                    {
                        double dx = dead.X - o.X, dz = dead.Z - o.Z, d = Math.Sqrt(dx * dx + dz * dz);
                        if (d > Tune.FallSeen * Cone(st, o, dx, dz, d) || !Senses.Open(st, o, dead)) continue;
                        Heed(st.Squads[dead.Squad], true, Tune.FallHeed, Tune.HeedHeard, dead.X, dead.Z);
                        break;
                    }
                }
            }
        }

        /// <summary>Was that death his doing? What killed a man is written before it: a round or a blow of his, at that man.</summary>
        private static bool By(SimState st, int kill, Man who)
        {
            for (int i = kill - 1; i >= 0 && st.Events[i].Tick == st.Events[kill].Tick; i--)
            {
                var e = st.Events[i];
                if (e.Kind == EventKind.Fire || e.Kind == EventKind.Melee) return e.Id == who.Id && e.Target == st.Events[kill].Id;
                if (e.Kind == EventKind.GrenadeBlast || e.Kind == EventKind.SatchelBlast || e.Kind == EventKind.Shell) return false;
            }
            return false;
        }

        internal static void Heed(Squad sq, bool lone, double add, double most, double x, double z)
        {
            if (lone)
            {
                if (sq.LoneHeed < most) sq.LoneHeed = Math.Min(most, sq.LoneHeed + add);
                sq.LoneX = x; sq.LoneZ = z;
            }
            else
            {
                if (sq.Wary < most) sq.Wary = Math.Min(most, sq.Wary + add);
                sq.WaryX = x; sq.WaryZ = z;
            }
        }

        private static double Nearest(List<Man> men, double x, double z, out Man who)
        {
            double best = double.PositiveInfinity;
            who = null;
            for (int i = 0; i < men.Count; i++)
            {
                double dx = men[i].X - x, dz = men[i].Z - z, d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; who = men[i]; }
            }
            return Math.Sqrt(best);
        }

        // --- the tick's looking -------------------------------------------------------------

        /// <summary>
        /// Each squad's looking and listening, in place of the plain look (Senses.Look): the enemy squads its men see, the way
        /// they face (one it has already, whichever way they face); what it hears of one it has not; and the enemy's man who is
        /// by himself.
        /// </summary>
        internal static void Look(SimState st, List<List<Man>> rosters)
        {
            Alone(st, rosters);
            Din(st, rosters);
            if (st.Stones) Stones.Land(st, rosters);
            for (int a = 0; a < st.Squads.Count; a++)
            {
                if (rosters[a].Count == 0) continue;
                var sa = st.Squads[a];
                var ours = Loner(st, sa.Side);
                if (ours != null && ours.Squad != a) ours = null;
                double loud = 0, lx = 0, lz = 0;
                for (int b = 0; b < st.Squads.Count; b++)
                {
                    var sb = st.Squads[b];
                    if (sb.Side == sa.Side || rosters[b].Count == 0) continue;
                    bool known = Senses.Knows(st, sa, b);
                    if (Spots(st, rosters[a], ours, rosters[b], known))
                    {
                        Senses.Set(sa.SawAt, b, st.Tick); Senses.Set(sa.KnownAt, b, st.Tick);
                        sb.SeenAt = st.Tick;
                    }
                    else if (!known)
                        for (int j = 0; j < rosters[b].Count; j++) Loudest(st, sa, rosters[a], rosters[b][j], ref loud, ref lx, ref lz);
                }
                if (loud > 0) Heed(sa, false, PerTick(loud), Tune.HeedHeard, lx, lz);
                else sa.Wary = Math.Max(0, sa.Wary - Tune.HeedFade * Tune.Dt);
                if (st.Tick - sa.StoneAt > Tune.StoneTurn) sa.Lure = Math.Max(0, sa.Lure - Tune.HeedFade * Tune.Dt);
                var lone = Loner(st, Combat.Other(sa.Side));
                if (lone != null) Notice(st, sa, rosters[a], ours, lone);
            }
        }

        /// <summary>
        /// The squad and the enemy's man who is by himself: in sight, it grows surer of him by the clearest look any of its men
        /// has at him (a third of a second under that man's nose, two at the end of what he would see of him, the way he
        /// faces; twice as long if he keeps still); heard, it grows wary of him, no more; neither, it forgets. Sure, it has
        /// found him.
        /// </summary>
        private static void Notice(SimState st, Squad sa, List<Man> men, Man ours, Man lone)
        {
            bool known = Knows(st, sa), flat = !known && lone.Posture == Posture.Prone && st.Tick - lone.FiredAt > Tune.SightFiredTicks;
            double rise = 0;
            int n = men.Count + (ours != null ? 1 : 0);
            for (int i = 0; i < n && rise < 1; i++)
            {
                var o = i < men.Count ? men[i] : ours;
                double dx = lone.X - o.X, dz = lone.Z - o.Z, d2 = dx * dx + dz * dz, r = Senses.Sight(st, o, lone);
                if (flat) r *= Tune.NoticeFlat;
                if (d2 > r * r) continue;
                double d = Math.Sqrt(d2);
                if (!known) r *= Cone(st, o, dx, dz, d);
                if (d > r || !Senses.Open(st, o, lone)) continue;
                rise = known ? 1 : Math.Max(rise, 1 / (Tune.NoticeNear + (Tune.NoticeFar - Tune.NoticeNear) * (d / r)));
            }
            if (!known && lone.Rest > 0) rise *= Tune.NoticeStill;
            double loud = 0, lx = 0, lz = 0;
            if (rise <= 0) Loudest(st, sa, men, lone, ref loud, ref lx, ref lz);
            if (rise > 0)
            {
                sa.LoneHeed = Math.Min(1, sa.LoneHeed + rise);
                sa.LoneX = lone.X; sa.LoneZ = lone.Z;
                if (sa.LoneHeed < 1) return;
                if (st.Tick - sa.LoneKnownAt > Tune.LoneMemory)
                    st.Events.Add(new SimEvent { Kind = EventKind.Spotted, Tick = st.Tick, Side = sa.Side, Id = sa.Id, Target = lone.Id, X = lone.X, Z = lone.Z });
                sa.LoneKnownAt = sa.LoneSawAt = st.Tick;
                sa.Lure = 0;
            }
            else if (loud > 0) Heed(sa, true, PerTick(loud), Tune.HeedHeard, lx, lz);
            else if (!known) sa.LoneHeed = Math.Max(0, sa.LoneHeed - Tune.HeedFade * Tune.Dt);
        }

        /// <summary>
        /// The word of a man by himself, passed on: a squad near one that has him in sight looks for him there. (It does not
        /// have him till it sees him: of a whole squad the word is enough, Senses.Look.) Then who of each squad looks.
        /// </summary>
        internal static void Word(SimState st, List<List<Man>> rosters)
        {
            for (int a = 0; a < st.Squads.Count; a++)
            {
                if (rosters[a].Count == 0) continue;
                var sa = st.Squads[a];
                var lone = Loner(st, Combat.Other(sa.Side));
                if (lone != null && !Knows(st, sa))
                    for (int c = 0; c < st.Squads.Count; c++)
                    {
                        var sc = st.Squads[c];
                        if (c == a || sc.Side != sa.Side || sc.LoneSawAt != st.Tick || rosters[c].Count == 0) continue;
                        double dx = sc.AnchorX - sa.AnchorX, dz = sc.AnchorZ - sa.AnchorZ;
                        if (dx * dx + dz * dz > Tune.LoneWord * Tune.LoneWord) continue;
                        sa.LoneHeed = Math.Max(sa.LoneHeed, Tune.HeedWord);
                        sa.LoneX = lone.X; sa.LoneZ = lone.Z;
                    }
                Watch(st, sa, rosters[a], lone);
                Send(st, sa, rosters[a], lone);
            }
        }

        [ThreadStatic] private static List<Man> _looking;

        /// <summary>
        /// Who of the squad looks for what it has heard: the man nearest to it, and while it is surer of it, and has no fight on
        /// its hands, half of it. In a fight only a noise close by turns a head. On the march it stops a moment to listen.
        /// </summary>
        private static void Watch(SimState st, Squad sa, List<Man> men, Man lone)
        {
            double heed = lone != null && !Knows(st, sa) ? sa.LoneHeed : 0;
            double level = Math.Max(heed, sa.Wary), x = heed >= sa.Wary ? sa.LoneX : sa.WaryX, z = heed >= sa.Wary ? sa.LoneZ : sa.WaryZ;
            if (sa.Lure > level) { level = sa.Lure; x = sa.LureX; z = sa.LureZ; }
            if (level < Tune.WaryAt)
            {
                sa.Looker = -1;
                if (level < Tune.WaryAt * 0.5) sa.Alarmed = false;
                return;
            }
            bool fight = sa.ThreatSeen && Senses.InContact(sa);
            if (fight && Nearest(men, x, z, out _) > Tune.WaryInFight) { sa.Looker = -1; return; }
            int want = level >= Tune.WaryMore && !fight ? (men.Count + 1) / 2 : 1;
            var looking = _looking ??= new List<Man>(Tune.SquadMax);
            looking.Clear();
            // (The man who was looking goes on looking.)
            if (sa.Looker >= 0 && Free(st, st.Men[sa.Looker]) && st.Men[sa.Looker].Squad == sa.Id) looking.Add(st.Men[sa.Looker]);
            while (looking.Count < want)
            {
                Man best = null;
                double bestD = double.PositiveInfinity;
                for (int i = 0; i < men.Count; i++)
                {
                    var m = men[i];
                    if (!Free(st, m) || looking.Contains(m)) continue;
                    double dx = m.X - x, dz = m.Z - z, d2 = dx * dx + dz * dz;
                    if (d2 < bestD) { bestD = d2; best = m; }
                }
                if (best == null) break;
                looking.Add(best);
            }
            sa.Looker = looking.Count > 0 ? looking[0].Id : -1;
            for (int i = 0; i < looking.Count; i++) { looking[i].LookX = x; looking[i].LookZ = z; looking[i].LookUntil = Math.Max(looking[i].LookUntil, st.Tick + Tune.LookOn); }
            if (level >= Tune.ListenAt && sa.Task == SquadTask.March && st.Tick > sa.ListenUntil + Tune.ListenAgain) sa.ListenUntil = st.Tick + Tune.ListenTicks;
            if (sa.Alarmed || looking.Count == 0) return;
            sa.Alarmed = true;
            st.Events.Add(new SimEvent { Kind = EventKind.Wary, Tick = st.Tick, Side = sa.Side, Id = sa.Id, Target = sa.Looker, X = x, Z = z, Amount = level });
        }

        /// <summary>Has he a head to turn: not the player's man, not firing, not pinned, not turned to the flank already?</summary>
        internal static bool Free(SimState st, Man m)
            => m.Alive && !m.Held && !m.Lone && m.Pin < Tune.PinDrop && m.TurnedAt == Senses.Never && st.Tick - m.FiredAt > Tune.FaceMark;

        /// <summary>Has it stopped on the march to listen?</summary>
        public static bool Listening(SimState st, Squad sq) => st.Tick <= sq.ListenUntil;

        // --- going to see ---------------------------------------------------------------------------

        /// <summary>Is it a stone the squad is after (MatchOptions.Stones), and not the man who threw it?</summary>
        public static bool Lured(Squad sq) => sq.Lure > sq.LoneHeed;

        /// <summary>Is he out of his place, gone to see what his squad heard?</summary>
        public static bool Out(Man m) => m.SentAt != Senses.Never;

        /// <summary>
        /// A squad with no fight on its hands that has heard, or half seen, a man by himself sends one of its own to see, after
        /// a moment: he walks to where it was, looks about him, and goes back. Two go to where it had him and has lost him, and
        /// after a man who has not come back. The rest wait for them. (Only of a man by himself, so only while the player walks
        /// one.)
        /// </summary>
        private static void Send(SimState st, Squad sa, List<Man> men, Man lone)
        {
            bool off = lone == null || Knows(st, sa) || (sa.ThreatSeen && Senses.InContact(sa));
            if (sa.Scouts > 0)
            {
                int still = 0;
                for (int i = 0; i < men.Count; i++)
                {
                    var m = men[i];
                    if (!Out(m)) continue;
                    if (off || m.Held || m.Pin >= Tune.PinDrop || st.Tick - m.SentAt > Tune.SendMost
                        || (m.ThereAt != Senses.Never && st.Tick - m.ThereAt > (Lured(sa) ? Tune.StoneLook : Tune.SendLook))) { m.SentAt = m.ThereAt = Senses.Never; continue; }
                    still++;
                    Seek(st, sa, m);
                }
                // (One who will not be back: they look for him where he went, once they miss him.)
                for (int i = 0; i < st.Men.Count && still < sa.Scouts; i++)
                {
                    var m = st.Men[i];
                    if (m.Alive || m.Squad != sa.Id || !Out(m)) continue;
                    m.SentAt = m.ThereAt = Senses.Never;
                    sa.Warned = true; sa.SendDue = st.Tick + Tune.SendMissed;
                    sa.LoneX = m.X; sa.LoneZ = m.Z;
                    // (If it was a stone he went after, it is a man they look for now.)
                    if (sa.Lure > 0) { sa.LoneHeed = Math.Max(sa.LoneHeed, sa.Lure); sa.Lure = 0; }
                }
                sa.Scouts = still; sa.ScoutsBack = st.Tick;
            }
            if (off) { sa.SendDue = Senses.Never; if (lone == null) sa.Warned = false; return; }
            if (sa.Scouts == 0 && sa.SendDue == Senses.Never)
            {
                if (Math.Max(sa.LoneHeed, sa.Lure) < Tune.SendAt || men.Count < Tune.SendLeast || st.Tick - sa.ScoutsBack < Tune.SendEvery) return;
                sa.SendDue = st.Tick + Tune.SendWait;
            }
            // (While it makes up its mind, and with a man out, it stays wary, and where it is.)
            if (Lured(sa)) sa.Lure = Math.Max(sa.Lure, Tune.WaryAt); else sa.LoneHeed = Math.Max(sa.LoneHeed, Tune.WaryAt);
            sa.ListenUntil = Math.Max(sa.ListenUntil, st.Tick + 1);
            if (sa.Scouts > 0 || st.Tick < sa.SendDue) return;
            sa.SendDue = Senses.Never; sa.ScoutsBack = st.Tick;
            double tx = Lured(sa) ? sa.LureX : sa.LoneX, tz = Lured(sa) ? sa.LureZ : sa.LoneZ;
            int want = Math.Min(men.Count - Tune.SendLeast + 1, sa.Warned || st.Tick - sa.LoneKnownAt <= Tune.LoneMemory ? 2 : 1);
            for (; want > 0; want--)
            {
                // The nearest to it: not its leader, nor the man on its gun or its scope.
                Man best = null;
                double bestD = double.PositiveInfinity;
                for (int i = 0; i < men.Count; i++)
                {
                    var m = men[i];
                    if (Out(m) || !Free(st, m) || m.Leader || m.High > 0 || m.Climb != 0 || m.Vault > 0 || Stays(m.Weapon)) continue;
                    double dx = m.X - tx, dz = m.Z - tz, d2 = dx * dx + dz * dz;
                    if (d2 < bestD) { bestD = d2; best = m; }
                }
                if (best == null) return;
                best.SentAt = st.Tick; best.ThereAt = Senses.Never;
                sa.Scouts++;
                Seek(st, sa, best);
                st.Events.Add(new SimEvent { Kind = EventKind.GoesToSee, Tick = st.Tick, Side = sa.Side, Id = sa.Id, Target = best.Id, Rounds = sa.Scouts, X = tx, Z = tz });
            }
        }

        /// <summary>Not a man to send: he has the squad's gun, its scope or its mortar.</summary>
        private static bool Stays(Weapon w) => w == Weapon.M60 || w == Weapon.Rpd || w == Weapon.M2 || w == Weapon.Sniper || w == Weapon.Mortar;

        /// <summary>
        /// Where a man gone to see is making for: where the noise was last, no further than SendLeash from where his squad
        /// stands; the second of two, SendApart to one side of the first.
        /// </summary>
        internal static Slot Spot(SimState st, Squad sq, Man m)
        {
            double x = Lured(sq) ? sq.LureX : sq.LoneX, z = Lured(sq) ? sq.LureZ : sq.LoneZ, dx = x - sq.AnchorX, dz = z - sq.AnchorZ, d = Math.Sqrt(dx * dx + dz * dz);
            if (d > Tune.SendLeash) { x = sq.AnchorX + dx / d * Tune.SendLeash; z = sq.AnchorZ + dz / d * Tune.SendLeash; }
            for (int i = 0; i < st.Men.Count; i++)
            {
                var o = st.Men[i];
                if (o == m || !o.Alive || o.Squad != m.Squad || !Out(o) || o.SentAt > m.SentAt || (o.SentAt == m.SentAt && o.Id > m.Id)) continue;
                z += o.Z > z ? -Tune.SendApart : Tune.SendApart;
                break;
            }
            return new Slot { X = x, Z = z };
        }

        /// <summary>On his way his eyes are on the place; there (or as near as he can get), he looks past it, then to each side.</summary>
        private static void Seek(SimState st, Squad sa, Man m)
        {
            var to = Spot(st, sa, m);
            double dx = to.X - m.X, dz = to.Z - m.Z;
            if (m.ThereAt == Senses.Never && (dx * dx + dz * dz <= Tune.SendNear * Tune.SendNear || (m.Rest > Tune.TickHz && st.Tick - m.SentAt > Tune.TickHz * 3))) m.ThereAt = st.Tick;
            m.LookUntil = st.Tick;
            if (m.ThereAt == Senses.Never) { m.LookX = Lured(sa) ? sa.LureX : sa.LoneX; m.LookZ = Lured(sa) ? sa.LureZ : sa.LoneZ; return; }
            double ax = to.X - sa.AnchorX, az = to.Z - sa.AnchorZ, l = Math.Sqrt(ax * ax + az * az);
            if (l < 1e-6) { ax = -Combat.Advance(st, sa.Side); az = 0; l = 1; }
            ax /= l; az /= l;
            // (After a stone he looks past it for the first half of his time there, to see what threw it that way; then to each side.)
            int third = Lured(sa) ? Math.Max(0, (st.Tick - m.ThereAt) * 4 / Tune.StoneLook - 1) : (st.Tick - m.ThereAt) * 3 / Tune.SendLook;
            m.LookX = m.X + (third == 0 ? ax : third == 1 ? -az : az) * 6;
            m.LookZ = m.Z + (third == 0 ? az : third == 1 ? ax : -ax) * 6;
        }

        /// <summary>
        /// Is the enemy's man by himself who the squad is dealing with (Senses.Look), before the nearest of his side's squads
        /// (<paramref name="score"/>)? Weighed as a squad is: as near as he is, and in the lane he is in. Nobody goes for a man
        /// up on a post.
        /// </summary>
        internal static bool Threat(SimState st, Squad sa, List<Man> men, ref int best, double score, ref double gap)
        {
            var lone = Loner(st, Combat.Other(sa.Side));
            if (lone == null || lone.High > 0 || !Remembers(st, sa, lone)) return false;
            bool other = Crossing.Lane(st, lone) != sa.Lane;
            if (st.Gunnery && other && !Knows(st, sa)) return false;
            double near = Nearest(men, lone.X, lone.Z, out _);
            if (near + (other ? (st.Gunnery ? Tune.LaneShun : Tune.LanePenalty) : 0) >= score) return false;
            best = lone.Squad; gap = near;
            return true;
        }

        // --- the way he faces ----------------------------------------------------------------

        /// <summary>
        /// Every man's front, after he has moved and before he fires: the player's man the way he aims, at once; any other
        /// turned as far as a tick allows toward what he has been set to look at, the man he fired at last, the way he is going,
        /// or the enemy's end of the lane. The last man of a squad with nobody in sight looks behind him and to each side in
        /// turn, a second and a half in fifteen.
        /// </summary>
        public static void Face(SimState st)
        {
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive) continue;
                double dir = Combat.Advance(st, m.Side), wx = dir, wz = 0;
                if (m.FaceX == 0 && m.FaceZ == 0) m.FaceX = dir;
                if (m.Held)
                {
                    double ax = m.AimX - m.X, az = m.AimZ - m.Z, ad = Math.Sqrt(ax * ax + az * az);
                    if (ad > 0.05) { m.FaceX = ax / ad; m.FaceZ = az / ad; }
                    continue;
                }
                var sq = st.Squads[m.Squad];
                if (st.Tick <= m.LookUntil) { wx = m.LookX - m.X; wz = m.LookZ - m.Z; }
                else if (m.Mark >= 0 && st.Tick - m.FiredAt <= Tune.FaceMark && st.Men[m.Mark].Alive) { wx = st.Men[m.Mark].X - m.X; wz = st.Men[m.Mark].Z - m.Z; }
                else if (m.Rest == 0 && sq.Post < 0)
                {
                    double gx = m.GoX - m.X, gz = m.GoZ - m.Z;
                    if (gx * gx + gz * gz >= 1) { wx = gx; wz = gz; }
                }
                else if (Glances(st, sq, m, dir, out double lx, out double lz)) { wx = lx; wz = lz; }
                Turn(m, wx, wz, dir);
            }
        }

        private static bool Glances(SimState st, Squad sq, Man m, double dir, out double x, out double z)
        {
            x = 0; z = 0;
            if (sq.Threat >= 0 || m.Rank < sq.Men - 1) return false;
            int t = st.Tick + sq.Id * 37;
            if (t % Tune.GlanceEvery >= Tune.GlanceTicks) return false;
            switch (t / Tune.GlanceEvery % 4)
            {
                case 1: z = 1; break;
                case 3: z = -1; break;
                default: x = -dir; break;
            }
            return true;
        }

        /// <summary>
        /// Turned toward (wx, wz) by a tick's worth: 9 degrees, or 5 lying flat. (To what is straight behind him he goes round by
        /// the lens's side, whichever end of the map he faces, so that a map turned end for end is the same match.)
        /// </summary>
        private static void Turn(Man m, double wx, double wz, double dir)
        {
            double d = Math.Sqrt(wx * wx + wz * wz);
            if (d < 1e-6) return;
            wx /= d; wz /= d;
            bool flat = m.Posture == Posture.Prone;
            double c = flat ? Tune.TurnFlatCos : Tune.TurnCos, s = flat ? Tune.TurnFlatSin : Tune.TurnSin;
            if (m.FaceX * wx + m.FaceZ * wz >= c) { m.FaceX = wx; m.FaceZ = wz; return; }
            double cross = m.FaceX * wz - m.FaceZ * wx;
            double way = cross > 1e-9 ? 1 : cross < -1e-9 ? -1 : (m.FaceX != 0 ? m.FaceX : dir) > 0 ? 1 : -1;
            double x = m.FaceX * c - m.FaceZ * (s * way), z = m.FaceZ * c + m.FaceX * (s * way), l = Math.Sqrt(x * x + z * z);
            m.FaceX = x / l; m.FaceZ = z / l;
        }

        /// <summary>
        /// Has he his front on the man he would fire at (within 37 degrees)? If not he turns to him, and fires when he has.
        /// </summary>
        public static bool Bears(SimState st, Man a, Man b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, d = Math.Sqrt(dx * dx + dz * dz);
            if (d < 1e-6 || a.FaceX * dx + a.FaceZ * dz >= Tune.BearCos * d) return true;
            a.LookX = b.X; a.LookZ = b.Z; a.LookUntil = st.Tick + Tune.LookOn;
            return false;
        }

        // --- unawares ---------------------------------------------------------------------------

        /// <summary>Would b be taken unawares by a: his squad does not know a is there, and he is not looking that way? (Never the man the player walks.)</summary>
        public static bool Unawares(SimState st, Man a, Man b)
        {
            if (!st.Hearing || b.Held || b.Squad < 0 || Senses.Knows(st, st.Squads[b.Squad], a)) return false;
            double dx = a.X - b.X, dz = a.Z - b.Z;
            return b.FaceX * dx + b.FaceZ * dz < Tune.ConeFront * Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Taken unawares: the heads of b's squad near him go down, and the event says so; once a squad in AmbushEvery.</summary>
        internal static void Ambush(SimState st, Man a, Man b)
        {
            var sq = st.Squads[b.Squad];
            if (st.Tick - sq.AmbushedAt < Tune.AmbushEvery) return;
            sq.AmbushedAt = st.Tick;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var n = st.Men[i];
                if (!n.Alive || n.Squad != b.Squad || n.Held) continue;
                double dx = n.X - b.X, dz = n.Z - b.Z;
                if (dx * dx + dz * dz <= Tune.AmbushWithin * Tune.AmbushWithin) Combat.ApplyPin(st, n, Tune.AmbushPin);
            }
            st.Events.Add(new SimEvent { Kind = EventKind.Ambushed, Tick = st.Tick, Side = b.Side, Id = sq.Id, Target = a.Id, X = a.X, Z = a.Z });
        }

        // --- what the player is shown (View/UI/SneakOverlay) ----------------------------------------

        /// <summary>
        /// How sure an enemy squad is of the man the player walks: 1, it has him in sight, or had him a moment ago; under that,
        /// what it has seen or heard of him. With his squad round him it is his squad it is sure of, or has heard near him.
        /// </summary>
        public static double Sure(SimState st, Squad sa, Man m)
        {
            if (m.Lone) return Knows(st, sa) ? 1 : Math.Min(sa.LoneHeed, 0.99);
            if (Senses.Knows(st, sa, m.Squad)) return 1;
            double dx = sa.WaryX - m.X, dz = sa.WaryZ - m.Z;
            return dx * dx + dz * dz <= Tune.WaryInFight * Tune.WaryInFight ? Math.Min(sa.Wary, 0.99) : 0;
        }

        /// <summary>
        /// From how far off the enemy hears him now, in metres (0: he makes no sound), and whether fire close to the squad of
        /// them nearest him drowns half of it.
        /// </summary>
        public static double Heard(SimState st, Man m, out bool masked)
        {
            Man near = null;
            double best = double.PositiveInfinity;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == m.Side || e.Squad < 0) continue;
                double dx = e.X - m.X, dz = e.Z - m.Z, d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; near = e; }
            }
            masked = near != null && st.Tick <= st.Squads[near.Squad].DeafUntil;
            return Noise(st, m) * (masked ? Tune.NoiseMasked : 1);
        }

        /// <summary>
        /// In the opening, when nobody fires: may the man the player walks? With an enemy under his crosshair whom his round
        /// would reach, or one in his sight; and that round begins the fight (Match.Step).
        /// </summary>
        public static bool MayOpen(SimState st, Man m)
        {
            if (!st.Hearing) return false;
            if (Possess.Aimed(st, m, out _) != null) return true;
            for (int i = 0; i < st.Men.Count; i++)
                if (st.Men[i].Alive && st.Men[i].Side != m.Side && Senses.Sees(st, m, st.Men[i])) return true;
            return false;
        }
    }
}
