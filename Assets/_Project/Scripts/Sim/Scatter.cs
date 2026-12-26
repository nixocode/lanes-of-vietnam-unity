using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Scatter, PLAN §12.203): men get away from a grenade that comes down by them. It is two seconds and
    /// a half from the hand to the burst, the last of them on the ground, and they went on with what they were doing beside it.
    ///
    /// A man who is facing whoever threw it sees it coming, and has time for a few metres; one who is not hears it land, and has time
    /// for a step or two. So one thrown from where nobody is looking is worth more (PLAN §12.200). In cover he goes along it, in the
    /// open away from it and never toward the enemy, and he is down when it goes off. Then he goes back to his place. A man who is
    /// flat stays flat, a man pinned to the ground does not look, and the man the player walks is the player's.
    /// </summary>
    public static class Scatter
    {
        /// <summary>For each man by a grenade, whether he has noticed it, and where he goes when he has: before anybody moves.</summary>
        public static void Tick(SimState st)
        {
            if (!st.Scatter) return;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (m.Dodge >= 0 && (!m.Alive || Find(st, m.Dodge) == null)) m.Dodge = -1;
            }
            for (int k = 0; k < st.Grenades.Count; k++)
            {
                var g = st.Grenades[k];
                if (!Thrown(g, out int since) || since < Tune.ScatterSees) continue;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (!m.Alive || m.Held || m.Dodge >= 0 || m.High > 0 || m.Climb != 0 || m.Pin >= Tune.PinStop) continue;
                    double dx = m.X - g.X, dz = m.Z - g.Z, d = JsMath.Hypot(dx, dz);
                    if (d > g.Radius) continue;
                    // (Not all of them in the same instant.)
                    int slow = m.Id * 7 % 5;
                    if (since < (Sees(st, m, g) ? Tune.ScatterSees : Tune.ScatterHears) + slow || Armour.Mount(st, m) != null) continue;
                    // (Running, and on past it: he runs on.)
                    if (m.Rest == 0 && m.Posture == Posture.Standing && (m.GoX - m.X) * dx + (m.GoZ - m.Z) * dz > 0) continue;
                    m.Dodge = g.Id;
                    Away(st, m, g, dx, dz, d);
                }
            }
        }

        /// <summary>Is he facing the man who threw it?</summary>
        private static bool Sees(SimState st, Man m, Grenade g)
        {
            if (g.Thrower < 0 || g.Thrower >= st.Men.Count) return false;
            var by = st.Men[g.Thrower];
            double dx = by.X - m.X, dz = by.Z - m.Z;
            return m.FaceX * dx + m.FaceZ * dz >= Tune.ConeFront * Math.Sqrt(dx * dx + dz * dz) && !Combat.SmokeBlocks(st, m.X, m.Z, by.X, by.Z);
        }

        /// <summary>
        /// For the view: has the man the player walks noticed it, by the measure anybody has? In the air if he is facing whoever
        /// threw it, as it lands if he is not. (What he does about it, and how soon, is the player's.)
        /// </summary>
        public static bool Told(SimState st, Man m, Grenade g)
            => st.Scatter && Thrown(g, out int since) && since >= (Sees(st, m, g) ? Tune.ScatterThrown : Tune.ScatterLands);

        // From a man's hand, or a charge: nobody sees a launcher's round or a mortar's bomb in time. And how long since, in ticks.
        private static bool Thrown(Grenade g, out int since)
        {
            since = (g.Satchel ? Tune.SatchelFuse : Tune.FragFuse) - g.Ticks;
            return g.High <= 0 && (g.Satchel || g.By == default);
        }

        /// <summary>Where he goes: along his cover, or away over the ground; where he is, if there is no time for it or no room.</summary>
        private static void Away(SimState st, Man m, Grenade g, double dx, double dz, double d)
        {
            m.DodgeX = m.X; m.DodgeZ = m.Z;
            // (Far enough off it, or flat, he is better where he is than on his feet in the open.)
            if (m.Posture == Posture.Prone || d > Tune.ScatterNear) return;
            var c = m.Cover >= 0 && m.Cover < st.Cover.Count ? st.Cover[m.Cover] : null;
            double far = Math.Min((g.Ticks - Tune.ScatterFlat) * Tune.Dt * (c != null ? Tune.ScatterLow : Tune.ScatterPace), g.Radius + 0.5 - d);
            if (far < Tune.ScatterWorth) return;
            double dir = Combat.Advance(st, m.Side);
            if (c != null)
            {
                double end = Math.Max(0, c.Length * 0.5 - 0.3), way = Math.Abs(dx) < 0.05 ? -dir : Math.Sign(dx);
                double to = Math.Max(c.X - end, Math.Min(c.X + end, m.X + way * far));
                if (JsMath.Hypot(to - g.X, dz) >= d + Tune.ScatterWorth) { m.DodgeX = to; return; }
                if (Fieldcraft.Dug(c) || d > Tune.ScatterOut) return;
            }
            // (Over the ground: straight away from it, but across the lane if that is toward the enemy.)
            double ux = dx * dir > 0 ? 0 : dx, uz = dz;
            if (JsMath.Hypot(ux, uz) < 0.2) { ux = 0; uz = m.Id % 2 == 0 ? 1 : -1; }
            double l = JsMath.Hypot(ux, uz), lane = st.Lanes[st.Squads[m.Squad].Lane];
            double z = Math.Max(lane - Tune.MindWide, Math.Min(lane + Tune.MindWide, m.Z + uz / l * far));
            double x = m.X + ux / l * far;
            // (With no room across it, back down the lane.)
            if (Math.Abs(z - m.Z) < Math.Abs(uz / l * far) * 0.5) { x = m.X - dir * far; z = m.Z; }
            x = Math.Max(1 - st.HalfLength, Math.Min(st.HalfLength - 1, x));
            if (st.Water && Water.Wet(st, st.Squads[m.Squad].Lane, x) || Strike.Burning(st, x, z) != null) return;
            if (JsMath.Hypot(x - g.X, z - g.Z) < d + Tune.ScatterWorth || Skirt.Between(st, m.X, m.Z, x, z)) return;
            m.DodgeX = x; m.DodgeZ = z;
        }

        /// <summary>
        /// His tick while he gets away from one, in place of his squad's place for him (Match.MoveMan): up at once and off, as fast
        /// as he can go, and down when he is there or it is about to burst. False if he is not getting away from anything.
        /// </summary>
        public static bool Move(SimState st, Man m, Squad sq, Plan plan)
        {
            if (!st.Scatter || m.Dodge < 0) return false;
            var g = Find(st, m.Dodge);
            if (g == null || st.Water && Water.In(st, m) || Strike.Burning(st, m.X, m.Z) != null) { m.Dodge = -1; return false; }
            m.Dwell++;
            bool climbing = m.Vault > 0;
            if (climbing) m.Vault--;
            double dx = m.DodgeX - m.X, dz = m.DodgeZ - m.Z, d = JsMath.Hypot(dx, dz);
            bool down = g.Ticks <= Tune.ScatterFlat || d < Tune.Arrive;
            var want = m.Posture == Posture.Prone ? Posture.Prone : m.Cover >= 0 ? Posture.Crouched : down ? Posture.Prone : Posture.Standing;
            if (want != m.Posture) { m.Before = m.Posture; m.Posture = want; m.Dwell = 0; }
            double wasX = m.X, wasZ = m.Z;
            if (!down && !climbing && m.Posture != Posture.Prone)
            {
                double step = Bearing.Stride(m, m.Cover >= 0 ? Tune.ScatterLow : Tune.ScatterPace, d + 1);
                step = Math.Min(step, d);
                double nx = m.X + dx / d * step, nz = m.Z + dz / d * step;
                Fieldcraft.Clear(st, m, ref nx, ref nz, step);
                m.X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, nx)); m.Z = nz;
            }
            if (st.Walls.Count > 0) Terraces.Keep(st, m, wasX, wasZ);
            if (st.Armour) Armour.Keep(st, m, wasX, wasZ);
            m.GoX = m.DodgeX; m.GoZ = m.DodgeZ;
            m.Still = false; m.Wait = 0;
            m.Rest = m.X != wasX || m.Z != wasZ ? 0 : m.Rest + 1;
            if (m.Rest > 0) m.Pace = 0;
            else m.Pack = 0;
            m.Idle = m.Rest == 0 ? Idle.No : climbing ? Idle.Climbing : down ? Idle.Down : Idle.Blocked;
            Squads.PushTrail(m);
            Match.TakeCover(st, m, plan, false);
            return true;
        }

        private static Grenade Find(SimState st, int id)
        {
            for (int i = 0; i < st.Grenades.Count; i++) if (st.Grenades[i].Id == id) return st.Grenades[i];
            return null;
        }
    }
}
