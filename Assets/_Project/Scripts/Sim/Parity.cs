using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// A fingerprint of the whole simulation state, and the scripted match the
    /// parity check plays.
    ///
    /// The hash is FNV-1a over every man, squad, piece of cover, area and this
    /// tick's events, with every double hashed by its exact bits. It is
    /// computed identically by <c>tools/parity/trace.ts</c> against the
    /// TypeScript original, which is how the port was shown to be exact: the
    /// same hash at every tick of 22 matches. The tests pin hashes from that
    /// run, so parity stays checked inside Unity without Node or the original.
    ///
    /// It also ships in the build, so a browser can run a match headless and
    /// print its hash — the same number the Editor prints, or determinism
    /// across the two is broken.
    /// </summary>
    public static class Parity
    {
        private static uint Mix(uint h, uint v)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    h ^= (v >> (i * 8)) & 0xffu;
                    h *= 0x01000193u;
                }
                return h;
            }
        }

        private static uint MixD(uint h, double x)
        {
            long b = BitConverter.DoubleToInt64Bits(x);
            return Mix(Mix(h, (uint)b), (uint)(b >> 32));
        }

        private static uint MixI(uint h, int x) => Mix(h, unchecked((uint)x));
        private static uint MixB(uint h, bool b) => Mix(h, b ? 1u : 0u);

        /// <summary>Hash the whole state, and the events from <paramref name="fromEvent"/> on.</summary>
        public static uint Hash(SimState st, int fromEvent)
        {
            uint h = 0x811c9dc5u;
            h = MixI(h, st.Tick); h = MixI(h, (int)st.Phase); h = MixI(h, st.ContactTick);
            foreach (var m in st.Men)
            {
                h = MixI(h, m.Id); h = MixI(h, m.Squad); h = MixI(h, (int)m.Side);
                h = MixD(h, m.X); h = MixD(h, m.Z); h = MixB(h, m.Alive); h = MixD(h, m.Pin);
                h = MixI(h, (int)m.Posture); h = MixI(h, m.Cooldown); h = MixI(h, m.Cover);
                h = MixI(h, m.Dwell); h = MixB(h, m.Seen); h = MixD(h, m.Veterancy); h = MixI(h, m.DiedAt);
                h = MixI(h, m.Trail.Count);
                foreach (var t in m.Trail) h = MixD(h, t);
            }
            foreach (var s in st.Squads)
            {
                h = MixI(h, s.Id); h = MixI(h, (int)s.Side); h = MixI(h, (int)s.Order);
                h = MixD(h, s.AnchorX); h = MixD(h, s.AnchorZ); h = MixI(h, s.Lane); h = MixI(h, s.Target);
                h = MixB(h, s.Bounding); h = MixI(h, s.PlayerOrder.HasValue ? (int)s.PlayerOrder.Value : -1);
            }
            foreach (var c in st.Cover)
            {
                h = MixI(h, c.Id); h = MixI(h, (int)c.Kind); h = MixD(h, c.X); h = MixD(h, c.Z);
                h = MixD(h, c.Length); h = MixI(h, c.Capacity); h = MixD(h, c.Quality);
                h = MixD(h, c.RangedIn); h = MixI(h, c.HeldBy.HasValue ? (int)c.HeldBy.Value : -1);
            }
            foreach (var a in st.Areas)
            {
                h = MixI(h, a.Id); h = MixI(h, (int)a.Kind); h = MixI(h, (int)a.Side);
                h = MixD(h, a.X); h = MixD(h, a.Z); h = MixD(h, a.Radius); h = MixI(h, a.Ticks);
                h = MixI(h, a.Next); h = MixD(h, a.Power);
                if (st.Inbound) { h = MixI(h, a.Wait); h = MixI(h, a.Call); }
                if (a.Found) h = MixI(h, -1);
            }
            if (st.Emplace)
                foreach (var m in st.Men) h = MixI(h, m.Pack);
            // (MatchOptions.Possess: only a man taken, and only a squad "on me": with nobody taken a match hashes as it did.)
            if (st.Possess)
            {
                foreach (var m in st.Men)
                    if (m.Held) { h = MixI(h, m.Id); h = MixD(h, m.SteerX); h = MixD(h, m.SteerZ); h = MixB(h, m.SteerRun); h = MixI(h, (int)m.Stance); h = MixD(h, m.AimX); h = MixD(h, m.AimZ); h = MixI(h, (int)m.Sights); h = MixB(h, m.Trigger); h = MixB(h, m.Shot); h = MixI(h, m.AimFrom); h = MixI(h, m.AimAt); h = MixD(h, m.AimOff); if (m.Haste != 1) h = MixD(h, m.Haste); }
                foreach (var s in st.Squads) if (s.OnMe) h = MixI(h, s.Id);
            }
            if (st.Crossing)
                foreach (var m in st.Men) if (m.InLane >= 0) { h = MixI(h, m.Id); h = MixI(h, m.InLane); }
            if (st.Hearing)
            {
                foreach (var m in st.Men) { h = MixD(h, m.FaceX); h = MixD(h, m.FaceZ); h = MixD(h, m.LookX); h = MixD(h, m.LookZ); h = MixI(h, m.LookUntil); h = MixB(h, m.Lone); if (m.SentAt != Senses.Never) { h = MixI(h, m.SentAt); h = MixI(h, m.ThereAt); } }
                foreach (var s in st.Squads)
                {
                    h = MixD(h, s.LoneHeed); h = MixD(h, s.LoneX); h = MixD(h, s.LoneZ); h = MixI(h, s.LoneKnownAt); h = MixI(h, s.LoneSawAt);
                    h = MixD(h, s.Wary); h = MixD(h, s.WaryX); h = MixD(h, s.WaryZ); h = MixI(h, s.Looker); h = MixB(h, s.Alarmed);
                    h = MixI(h, s.DeafUntil); h = MixI(h, s.ListenUntil); h = MixI(h, s.AmbushedAt);
                    // (Only while somebody has gone to see, or not come back: nobody goes but after a man the player walks.)
                    if (s.Scouts > 0 || s.Warned || s.SendDue != Senses.Never) { h = MixI(h, s.Id); h = MixI(h, s.Scouts); h = MixI(h, s.ScoutsBack); h = MixI(h, s.SendDue); h = MixB(h, s.Warned); }
                    // (And nobody hears a stone but one the player threw.)
                    if (s.StoneAt != Senses.Never) { h = MixI(h, s.Id); h = MixI(h, s.StoneAt); h = MixD(h, s.Lure); h = MixD(h, s.LureX); h = MixD(h, s.LureZ); }
                }
            }
            foreach (var s in st.StoneOf)
                if (s.At != Senses.Never) { h = MixI(h, s.By); h = MixI(h, s.At); h = MixD(h, s.X); h = MixD(h, s.Z); h = MixD(h, s.FromX); h = MixD(h, s.FromZ); h = MixB(h, s.Down); }
            if (st.Settle)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Spot); h = MixI(h, m.Jam); if (m.Shift) { h = MixD(h, m.ShiftX); h = MixD(h, m.ShiftZ); } }
                foreach (var s in st.Squads) h = MixI(h, s.NearCover);
            }
            if (st.Nook)
                foreach (var m in st.Men) { h = MixB(h, m.Nook); h = MixI(h, m.On); }
            if (st.Scatter)
                foreach (var m in st.Men) { h = MixI(h, m.Dodge); if (m.Dodge >= 0) { h = MixD(h, m.DodgeX); h = MixD(h, m.DodgeZ); } }
            // (Only a man who has been at it for a second: anybody on his way is within a foot of where he was a step or two ago.)
            if (st.Skirt)
                foreach (var m in st.Men) if (m.Tread >= Tune.TickHz) { h = MixI(h, m.Id); h = MixI(h, m.Tread); }
            if (st.Refuse)
            {
                foreach (var m in st.Men) h = MixI(h, m.TurnedAt);
                foreach (var s in st.Squads) { h = MixI(h, s.FlankSeen); h = MixI(h, s.FlankMan); h = MixD(h, s.FlankX); h = MixD(h, s.FlankZ); }
            }
            if (st.Destruction)
                foreach (var p in st.Posts) { h = MixD(h, p.Strength); h = MixB(h, p.Fallen); }
            if (st.Water)
                foreach (var b in st.Bridges) { h = MixD(h, b.Strength); h = MixB(h, b.Fallen); h = MixI(h, b.Work); h = MixI(h, b.Builder); }
            if (st.Soldiering)
                foreach (var q in st.Squads) h = MixI(h, q.Bank);
            if (st.Flank)
            {
                foreach (var m in st.Men) h = MixB(h, m.Flanked);
                foreach (var q in st.Squads) h = MixI(h, q.FlankedAt);
                foreach (var t in st.Outflanked) h = MixI(h, t);
            }
            if (st.Veterans != null)
                foreach (var w in st.Veterans) h = MixI(h, w.Count);
            if (st.Doctrine != null)
                foreach (var row in st.Doctrine) foreach (var x in row) h = MixD(h, x);
            if (st.Shock)
            {
                foreach (var m in st.Men) h = MixB(h, m.Leader);
                h = MixI(h, st.NetDown[0]); h = MixI(h, st.NetDown[1]);
            }
            if (st.Mind)
                foreach (var q in st.Squads)
                {
                    h = MixI(h, q.GoalCover); h = MixI(h, q.GoalKind); h = MixD(h, q.GoalX); h = MixD(h, q.GoalZ); h = MixI(h, q.GoalSince); h = MixI(h, (int)q.Way);
                    h = MixI(h, q.Mover); h = MixD(h, q.BoundX); h = MixD(h, q.BoundZ); h = MixI(h, q.BoundCover); h = MixI(h, q.BoundSince);
                }
            if (st.Strike)
            {
                foreach (var c in st.Cover) h = MixB(h, c.Wrecked);
                foreach (var b in st.Burnt) { h = MixD(h, b.X0); h = MixD(h, b.X1); h = MixI(h, b.Lit); }
            }
            if (st.Satchel)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Satchels); h = MixI(h, m.SatchelWait); }
                foreach (var c in st.Cover) h = MixI(h, c.Breached);
                foreach (var g in st.Grenades) h = MixB(h, g.Satchel);
            }
            // Part 2 state, hashed only when its rule is on, so the baseline's
            // hashes are the ones the TypeScript original produced.
            if (st.SquadSmoke)
                foreach (var s in st.Squads) h = MixI(h, s.Smoke);
            if (st.Drill)
                foreach (var s in st.Squads) { h = MixI(h, s.OrderSince); h = MixI(h, s.Rallied ? 1 : 0); }
            if (st.Fieldcraft)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Rank); h = MixI(h, m.Place); h = MixI(h, m.PlaceCover); h = MixI(h, m.Vault); h = MixB(h, m.Still); }
                foreach (var s in st.Squads) { h = MixI(h, s.File); h = MixI(h, s.Held); h = MixB(h, s.Halted); h = MixB(h, s.Assault); h = MixI(h, s.Sent); h = MixI(h, s.Charge); h = MixI(h, s.Closing); }
                foreach (var c in st.Cover) { h = MixI(h, (int)c.LeverUs); h = MixI(h, (int)c.LeverVc); h = MixI(h, c.Owner.HasValue ? (int)c.Owner.Value : -1); }
            }
            if (st.Arms)
            {
                foreach (var m in st.Men) h = MixI(h, (int)m.Weapon);
                foreach (var s in st.Squads) { h = MixD(h, s.Reach); h = MixB(h, s.Assaults); }
                foreach (var g in st.Grenades) { h = MixI(h, g.Id); h = MixI(h, (int)g.By); h = MixD(h, g.X); h = MixD(h, g.Z); h = MixI(h, g.Ticks); }
            }
            if (st.Senses)
            {
                foreach (var m in st.Men) h = MixI(h, m.FiredAt);
                foreach (var s in st.Squads)
                {
                    h = MixI(h, (int)s.Task); h = MixI(h, s.TaskSince); h = MixI(h, s.SeenAt); h = MixI(h, s.Threat); h = MixB(h, s.ThreatSeen);
                    h = MixI(h, s.SawAt.Count); foreach (int t in s.SawAt) h = MixI(h, t);
                    h = MixI(h, s.KnownAt.Count); foreach (int t in s.KnownAt) h = MixI(h, t);
                }
            }
            if (st.Gunnery)
                foreach (var m in st.Men) { h = MixI(h, m.Rest); h = MixI(h, (int)m.Before); h = MixI(h, m.Wait); }
            if (st.Ammo)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Rounds); h = MixI(h, m.Reloading); }
                foreach (var s in st.Squads) h = MixI(h, s.ThrewAt);
            }
            if (st.Fortune)
                foreach (var m in st.Men) { h = MixD(h, m.Aim); h = MixD(h, m.Nerve); h = MixD(h, m.Quick); }
            if (st.FireControl)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Mark); h = MixI(h, m.UnderAt); }
                foreach (var s in st.Squads) { h = MixB(h, s.Prep); h = MixI(h, s.StalledAt); }
            }
            if (st.Commander) { h = MixI(h, st.TrapAt[0]); h = MixI(h, st.TrapAt[1]); }
            if (st.Cohesion)
                foreach (var s in st.Squads) { h = MixD(h, s.ProgressX); h = MixI(h, s.ProgressAt); }
            if (st.Bearing)
                foreach (var m in st.Men) { h = MixD(h, m.Pace); h = MixI(h, m.Balk); }
            if (st.Vantage)
            {
                foreach (var m in st.Men) { h = MixD(h, m.High); h = MixI(h, m.Climb); }
                foreach (var s in st.Squads) { h = MixI(h, s.Post); h = MixB(h, s.Leaving); }
            }
            if (st.Frag)
            {
                foreach (var m in st.Men) { h = MixI(h, m.Grenades); h = MixI(h, m.FragCooldown); }
                foreach (var g in st.Grenades)
                {
                    h = MixI(h, g.Id); h = MixI(h, (int)g.Side); h = MixI(h, g.Thrower);
                    h = MixD(h, g.X); h = MixD(h, g.Z); h = MixI(h, g.Ticks);
                }
            }
            for (int s = 0; s < 2; s++)
            {
                h = MixD(h, st.Morale[s]); h = MixD(h, st.Cp[s]); h = MixD(h, st.Front[s]);
                h = MixD(h, st.MoraleLostToCasualties[s]); h = MixD(h, st.MoraleLostToGround[s]);
            }
            if (st.Armour)
                foreach (var v in st.Vehicles) { h = MixI(h, v.Id); h = MixI(h, v.Squad); h = MixD(h, v.X); h = MixD(h, v.Strength); h = MixB(h, v.Disabled); h = MixB(h, v.Destroyed); if (st.Skirt) { h = MixI(h, v.Stood); h = MixD(h, v.StoodX); } }
            if (st.AirCav)
                foreach (var l in st.Lifts) { h = MixI(h, l.Area); h = MixI(h, (int)l.Side); h = MixI(h, l.Lane); h = MixI(h, l.Held); h = MixI(h, AirCav.CardHash(l.Card)); }
            h = MixI(h, st.Events.Count);
            for (int i = fromEvent; i < st.Events.Count; i++)
            {
                var e = st.Events[i];
                h = MixI(h, (int)e.Kind); h = MixI(h, e.Tick); h = MixI(h, (int)e.Side);
                h = MixI(h, e.Id); h = MixI(h, e.Target ?? -1);
                h = e.X.HasValue ? MixD(h, e.X.Value) : MixI(h, -7);
                h = e.Z.HasValue ? MixD(h, e.Z.Value) : MixI(h, -7);
                h = e.Amount.HasValue ? MixD(h, e.Amount.Value) : MixI(h, -7);
                if (st.Ammo) h = MixI(h, e.Rounds);
            }
            h = MixB(h, st.Over); h = MixI(h, st.Winner.HasValue ? (int)st.Winner.Value : -1);
            return h;
        }

        public struct Act
        {
            public int Tick;
            public Command Command;
        }

        /// <summary>
        /// The scripted scenario, identical to trace.ts: every call-in card,
        /// two squad orders, scheduled against the CP curve so each can go
        /// through. Run it under no-reinforce plans, which leave the CP alone.
        /// </summary>
        public static readonly Act[] Script =
        {
            new Act { Tick = 300, Command = Command.Buy(Side.Us, "us-smoke", 0, 0) },
            new Act { Tick = 300, Command = Command.Buy(Side.Vc, "vc-punji", 0, -5) },
            new Act { Tick = 350, Command = Command.OrderSquad(Side.Us, 0, Order.Hold) },
            new Act { Tick = 500, Command = Command.Buy(Side.Vc, "vc-spider", 1, 8) },
            new Act { Tick = 700, Command = Command.OrderSquad(Side.Us, 0, null) },
            new Act { Tick = 900, Command = Command.Buy(Side.Us, "us-arty", 1, 10) },
            new Act { Tick = 900, Command = Command.Buy(Side.Vc, "vc-tunnel", 1, -20) },
            new Act { Tick = 1300, Command = Command.Buy(Side.Us, "us-medevac", 0, 0) },
            new Act { Tick = 1300, Command = Command.Buy(Side.Vc, "vc-tripwire", 0, 0) },
            new Act { Tick = 2200, Command = Command.Buy(Side.Us, "us-airstrike", 1, 5) },
        };

        /// <summary>Play a match and return the hash after every tick (index 0 is the start).</summary>
        public static List<uint> Trace(int seed, Plan us, Plan vc, bool scripted, out LiveMatch match)
        {
            var lm = new LiveMatch(new MatchOptions { Seed = seed, Us = us, Vc = vc });
            var hashes = new List<uint> { Hash(lm.State, 0) };
            int k = 0;
            while (!lm.State.Over && lm.State.Tick < lm.Cap)
            {
                if (scripted)
                {
                    while (k < Script.Length && Script[k].Tick == lm.State.Tick + 1) lm.Issue(Script[k++].Command);
                }
                lm.Step();
                hashes.Add(Hash(lm.State, lm.TickEventsFrom));
            }
            match = lm;
            return hashes;
        }
    }
}
