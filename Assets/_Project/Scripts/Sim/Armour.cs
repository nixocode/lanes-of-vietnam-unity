using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Armour): the M113.
    ///
    /// The release plan's first item after the week (PLAN §12.80, the owner's approval of the download 2026-11-18): "A gun
    /// carrier with a .50 cal that men take cover behind, disabled before it is destroyed." The armoured personnel
    /// carrier of the war in the South: aluminium armour that stops a rifle round, a .50 cal on its roof behind a shield,
    /// and a rocket or a satchel charge enough to stop it and a second to burn it.
    ///
    ///   the card    M113, the Americans' (on a map they do not come to by helicopter): a carrier and its squad, a
    ///               .50 cal gunner in the hatch and two riflemen, driven up the lane from the Americans' end
    ///   it goes     with its squad, at a walking pace, along the middle of its lane; its gunner goes with it, up in
    ///               the hatch, his shield round him
    ///   behind it   a man of its side within a few metres of it, with it between him and the man shooting at him, is
    ///               behind armour: worth more than a parapet. A burnt-out carrier is cover for anybody.
    ///   hurt by     a rocket's burst, a satchel charge's, a mortar bomb's or a shell's near it, the more the closer, and
    ///               a bomb close to it at once; never by a rifle, a machine gun, a hand grenade or a 40 mm round
    ///   disabled    at half its strength: it stops where it is, and its gun fights on
    ///   destroyed   at nothing: it burns. The gunner is killed in it, or bails out flat and shaken beside it.
    ///   the enemy   a rocket man of the other side with the carrier in his reach fires at it before he fires at men;
    ///               a sapper's charge thrown at men behind it bursts by it
    ///
    /// Nothing here draws a random number but the bail-out, from the grenades' stream. Its state is hashed only when the
    /// rule is on.
    /// </summary>
    public static class Armour
    {
        public const string Card = "us-m113";

        /// <summary>A carrier and its squad, for a squad just raised by its card (Deck.Buy).</summary>
        public static void Raise(SimState st, Squad sq, double x)
        {
            if (!st.Armour) return;
            int gunner = -1;
            for (int i = 0; i < st.Men.Count && gunner < 0; i++)
                if (st.Men[i].Squad == sq.Id && st.Men[i].Weapon == Weapon.M2) gunner = i;
            var v = new Vehicle { Id = st.Vehicles.Count, Side = sq.Side, Squad = sq.Id, Lane = sq.Lane, X = x, Z = st.Lanes[sq.Lane], Gunner = gunner, Strength = 1 };
            st.Vehicles.Add(v);
            st.Events.Add(new SimEvent { Kind = EventKind.VehicleIn, Tick = st.Tick, Side = v.Side, Id = v.Id, Target = sq.Id, X = v.X, Z = v.Z });
        }

        /// <summary>Each tick, after the men have moved: the carriers go with their squads, their gunners with them.</summary>
        public static void Tick(SimState st)
        {
            foreach (var v in st.Vehicles)
            {
                if (st.Skirt) Skirt.Tick(v);
                if (v.Destroyed) continue;
                var sq = st.Squads[v.Squad];
                bool crewed = v.Gunner >= 0 && st.Men[v.Gunner].Alive;
                // Its gunner killed, a man of its squad close by climbs up to the gun.
                if (!crewed && Relieve(st, v)) crewed = true;
                // (Nobody to, it stops: the driver will not take it on alone.)
                if (!crewed && !v.Disabled) { v.Disabled = true; st.Events.Add(new SimEvent { Kind = EventKind.VehicleDisabled, Tick = st.Tick, Side = v.Side, Id = v.Id, X = v.X, Z = v.Z, Amount = v.Strength }); }
                if (!v.Disabled && Squads.AnyAlive(st, sq.Id))
                {
                    // To its squad's anchor, a little ahead of its men (it is their shield), at a walking pace.
                    double want = sq.AnchorX + Combat.Advance(st, v.Side) * Tune.VehicleAhead;
                    double step = Tune.VehicleSpeed * Tune.Dt;
                    double dx = want - v.X;
                    v.X += Math.Abs(dx) <= step ? dx : Math.Sign(dx) * step;
                    v.X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, v.X));
                }
                if (crewed)
                {
                    var g = st.Men[v.Gunner];
                    g.X = v.X; g.Z = v.Z;
                    g.Posture = Posture.Crouched;
                    g.High = 0; g.Climb = 0; g.Cover = -1;
                }
            }
        }

        /// <summary>
        /// The computer's commander, raising a carrier where it would raise a squad: it pays the card's price over a
        /// squad's and waits the card's wait (Match's reinforcement). False, and nothing spent, if it cannot.
        /// </summary>
        public static bool Afford(SimState st, Side side)
        {
            var card = Deck.Find(side, Card);
            if (card == null || !Deck.Has(st, side, card) || Deck.CooldownLeft(st, side, card) > 0) return false;
            double over = Deck.CostOf(st, card) - st.MusterCost;
            if (st.Cp[(int)side] < over) return false;
            st.Cp[(int)side] -= over;
            st.CardCooldown[(int)side][card.Index] = Deck.CooldownOf(st, card);
            return true;
        }

        /// <summary>The man of its squad nearest it, within reach, takes the gun: its weapon, and what is left of its belts.</summary>
        private static bool Relieve(SimState st, Vehicle v)
        {
            if (v.Gunner < 0) return false;
            var dead = st.Men[v.Gunner];
            Man best = null;
            double bd = Tune.GunRelief * Tune.GunRelief;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Squad != v.Squad || m.High > 0) continue;
                double dx = m.X - v.X, dz = m.Z - v.Z, d2 = dx * dx + dz * dz;
                if (d2 < bd) { bd = d2; best = m; }
            }
            if (best == null) return false;
            best.Weapon = Weapon.M2;
            if (st.Ammo) { best.Rounds = dead.Rounds; best.Reloading = dead.Reloading; }
            best.Cooldown = Math.Max(best.Cooldown, Tune.GunReliefTicks);
            v.Gunner = best.Id;
            st.Events.Add(new SimEvent { Kind = EventKind.GunManned, Tick = st.Tick, Side = v.Side, Id = v.Id, Target = best.Id, X = v.X, Z = v.Z });
            return true;
        }

        /// <summary>Has the side's enemy a carrier in this lane that is not burnt out?</summary>
        public static bool Faces(SimState st, Side side, int lane)
        {
            foreach (var v in st.Vehicles) if (v.Side != side && v.Lane == lane && !v.Destroyed) return true;
            return false;
        }

        /// <summary>Has the side a rocket man alive in this lane?</summary>
        public static bool Answered(SimState st, Side side, int lane)
        {
            foreach (var m in st.Men)
                if (m.Alive && m.Side == side && m.Weapon == Weapon.Rpg && st.Squads[m.Squad].Lane == lane) return true;
            return false;
        }

        /// <summary>Has the side a carrier still going in this lane?</summary>
        public static bool InLane(SimState st, Side side, int lane)
        {
            foreach (var v in st.Vehicles) if (v.Side == side && v.Lane == lane && !v.Disabled) return true;
            return false;
        }

        /// <summary>A man's carrier, if he is its gunner and it is not burnt out (null otherwise).</summary>
        public static Vehicle Mount(SimState st, Man m)
        {
            if (!st.Armour) return null;
            foreach (var v in st.Vehicles) if (!v.Destroyed && v.Gunner == m.Id) return v;
            return null;
        }

        /// <summary>
        /// What armour takes off a round from a at b (Combat.HitChance): 1, nothing, or less. The gunner in his hatch has
        /// his shield; a man close behind a carrier of his side, with it between him and the shooter, has its hull; and
        /// behind a burnt-out one anybody has it.
        /// </summary>
        public static double Shelter(SimState st, Man a, Man b, double pierce)
        {
            if (Mount(st, b) != null) return 1 - Tune.GunShield * (1 - pierce);
            double best = 1;
            foreach (var v in st.Vehicles)
            {
                if (!v.Destroyed && v.Side != b.Side) continue;
                if (Math.Abs(b.Z - v.Z) > Tune.HullBehind || Math.Abs(b.X - v.X) > Tune.HullBehind) continue;
                // Between them: nearer the shooter along the lane than he is, on his side of it.
                double way = Math.Sign(a.X - b.X);
                if (way == 0 || (v.X - b.X) * way <= 0 || Math.Abs(a.X - b.X) < Math.Abs(v.X - b.X)) continue;
                best = Math.Min(best, 1 - Tune.Hull * (1 - pierce));
            }
            return best;
        }

        /// <summary>The carrier a rocket man fires at, if one of the other side is in his reach and he can see it (Arms.Launch).</summary>
        public static Vehicle Target(SimState st, Man a, Arm arm)
        {
            if (!st.Armour || a.Weapon != Weapon.Rpg) return null;
            Vehicle best = null;
            double reach = st.Hulls ? arm.Range * Tune.HullReach : arm.Range;
            double bd = reach * reach, min2 = arm.MinRange * arm.MinRange;
            foreach (var v in st.Vehicles)
            {
                if (v.Destroyed || v.Side == a.Side) continue;
                // (Seen: its gunner has been, or it is near enough that a tracked carrier cannot be missed.)
                bool seen = v.Gunner >= 0 && st.Men[v.Gunner].Alive && st.Men[v.Gunner].Seen;
                double dx = a.X - v.X, dz = a.Z - v.Z, d2 = dx * dx + dz * dz;
                if (!seen && d2 > Tune.VehicleHeard * Tune.VehicleHeard) continue;
                if (d2 > bd || d2 < min2) continue;
                if (Combat.SmokeBlocks(st, a.X, a.Z, v.X, v.Z)) continue;
                bd = d2; best = v;
            }
            return best;
        }

        /// <summary>What a grenade-like burst does to a carrier: by what fired it (a rifle grenade and a hand grenade, nothing).</summary>
        public static double Power(Grenade g)
            => g.Satchel ? Tune.ArmourSatchel : g.By == Weapon.Rpg ? Tune.ArmourRocket : g.By == Weapon.Mortar ? Tune.ArmourMortar : 0;

        /// <summary>A burst at x, z of this power at point blank.</summary>
        public static void Burst(SimState st, double x, double z, double power)
        {
            if (!st.Armour || power <= 0) return;
            foreach (var v in st.Vehicles)
            {
                if (v.Destroyed) continue;
                double d = FromHull(v, x, z);
                if (d >= Tune.ArmourHitRadius) continue;
                Hurt(st, v, power * (1 - d / Tune.ArmourHitRadius), x, z);
            }
        }

        /// <summary>How far a point is from a carrier's hull (0 on it): it lies along the lane.</summary>
        /// <summary>
        /// Nobody is inside a carrier's hull but its gunner in his hatch (§12.102). Until this, the simulation let a man
        /// stand where one was: its own squad, whose places were round its anchor, which is where the carrier drives;
        /// and the enemy charging through. A man whose step took him into a hull goes along its side, or stops at its
        /// end (he was beside it, or before it, a tick ago); one it came onto (he was inside it already: it moved, he did
        /// not) is put off the nearer side. A wreck the same.
        /// </summary>
        public static void Keep(SimState st, Man m, double wasX, double wasZ)
        {
            for (int i = 0; i < st.Vehicles.Count; i++)
            {
                var v = st.Vehicles[i];
                if (v.Gunner == m.Id && !v.Destroyed) continue;
                double hl = Tune.HullHalfLength, hw = Tune.HullHalfWidth;
                double dx = m.X - v.X, dz = m.Z - v.Z;
                if (Math.Abs(dx) >= hl || Math.Abs(dz) >= hw) continue;
                double ox = wasX - v.X, oz = wasZ - v.Z;
                if (Math.Abs(oz) >= hw) m.Z = wasZ;
                else if (Math.Abs(ox) >= hl) m.X = wasX;
                else if (hw - Math.Abs(dz) <= hl - Math.Abs(dx)) m.Z = v.Z + (dz >= 0 ? hw : -hw);
                else m.X = v.X + (dx >= 0 ? hl : -hl);
            }
        }

        public static double FromHull(Vehicle v, double x, double z)
        {
            double ax = Math.Max(0, Math.Abs(x - v.X) - Tune.HullHalfLength), az = Math.Max(0, Math.Abs(z - v.Z) - Tune.HullHalfWidth);
            return JsMath.Hypot(ax, az);
        }

        /// <summary>A bomb (MatchOptions.Strike): a carrier within this many metres of it burns.</summary>
        public static void Flatten(SimState st, double x, double z, double reach)
        {
            if (!st.Armour) return;
            foreach (var v in st.Vehicles)
                if (!v.Destroyed && JsMath.Hypot(x - v.X, z - v.Z) <= reach) Hurt(st, v, v.Strength, x, z);
        }

        private static void Hurt(SimState st, Vehicle v, double dmg, double x, double z)
        {
            v.Strength -= dmg;
            st.Events.Add(new SimEvent { Kind = EventKind.VehicleHit, Tick = st.Tick, Side = v.Side, Id = v.Id, X = x, Z = z, Amount = Math.Max(0, v.Strength) });
            if (!v.Disabled && v.Strength <= Tune.VehicleDisabledAt)
            {
                v.Disabled = true;
                st.Events.Add(new SimEvent { Kind = EventKind.VehicleDisabled, Tick = st.Tick, Side = v.Side, Id = v.Id, X = v.X, Z = v.Z, Amount = Math.Max(0, v.Strength) });
            }
            if (v.Strength <= 0) Burn(st, v);
        }

        private static void Burn(SimState st, Vehicle v)
        {
            v.Destroyed = true; v.Disabled = true; v.Strength = 0;
            st.Events.Add(new SimEvent { Kind = EventKind.VehicleDestroyed, Tick = st.Tick, Side = v.Side, Id = v.Id, X = v.X, Z = v.Z });
            if (v.Gunner < 0) return;
            var g = st.Men[v.Gunner];
            if (!g.Alive) return;
            if (st.FragRng.Next() < Tune.VehicleCrewKill) { Combat.Kill(st, g); return; }
            // Out over the side away from the enemy, flat and shaken.
            g.X = v.X - Combat.Advance(st, v.Side) * 2.2;
            g.Z = v.Z + 1.4;
            g.Posture = Posture.Prone;
            g.Pin = 1;
        }
    }
}
