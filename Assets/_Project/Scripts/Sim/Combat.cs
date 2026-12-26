using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Line of sight, fire, suppression and cover.
    ///
    /// Suppression is the core mechanic, so the shape of this file is: most
    /// shots miss, and a miss is not nothing — it buys pin on the man it
    /// passed and on everyone near him. Kills are the rare outcome. A fight is
    /// decided by who is pinned, and morale decides the match.
    ///
    /// Concealment: the VC are not visible until they fire or are found, so a
    /// man who has not been <see cref="Man.Seen"/> cannot be targeted, and
    /// firing sets the flag.
    /// </summary>
    public static class Combat
    {
        public static Side Other(Side s) => s == Side.Us ? Side.Vc : Side.Us;

        /// <summary>
        /// Which way a side advances along X: on the firebase the Americans push +x and the VC -x; a map may have them
        /// start at the other ends (MapDef.UsEast, SimState.UsSign: Rice Fields, VC in the west).
        /// </summary>
        public static double Advance(SimState st, Side s) => (s == Side.Us ? 1 : -1) * st.UsSign;

        public static double Dist(double ax, double az, double bx, double bz)
            => JsMath.Hypot(ax - bx, az - bz);

        public static double Dist(Man a, Man b) => Dist(a.X, a.Z, b.X, b.Z);

        /// <summary>
        /// Is this point behind that cover? Along the lane it is the berm's
        /// length that matters; across it, how close he is tucked in. One
        /// radius for both left a squad's worth of men standing in the open
        /// beside a berm long enough to lie down behind.
        /// </summary>
        public static bool InCover(double x, double z, Cover c)
            => Math.Abs(x - c.X) <= c.Length * 0.5
            && Math.Abs(z - c.Z) <= Tune.CoverRadius;

        public static Cover CoverOf(SimState st, Man m)
            => m.Cover >= 0 && m.Cover < st.Cover.Count ? st.Cover[m.Cover] : null;

        /// <summary>
        /// What a piece of cover is actually worth to the man in it. Falls with
        /// crowding; being ranged in is modelled on the incoming side in
        /// <see cref="HitChance"/>.
        /// </summary>
        public static double CoverValue(SimState st, Cover c)
        {
            int n = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (m.Alive && m.Cover == c.Id) n++;
            }
            int over = Math.Max(0, n - c.Capacity);
            double crowded = Math.Max(0, c.Quality * Tune.CoverBoost - over * Tune.CrowdingPenalty);
            // Satchel: breached, its parapet and its roof are down.
            if (st.Satchel && c.Breached > 0) crowded *= Tune.SatchelBreachLeft;
            return Math.Min(0.85, crowded);
        }

        /// <summary>
        /// Chance a single shot from <paramref name="a"/> connects with
        /// <paramref name="b"/>. Every term is a rule rather than a fudge:
        /// range, the shooter's own suppression, the target's posture and
        /// cover, whether he is moving, whether his position is ranged in.
        /// </summary>
        public static double HitChance(SimState st, Man a, Man b)
        {
            double d = Dist(a, b);
            // Arms: his weapon's range, its accuracy and what is left of it out there (the baseline's rifle otherwise).
            var arm = Arms.Of(st, a);
            double t = Math.Min(1, d / arm.Range);
            double p = Tune.HitBase * (1 - t * (1 - arm.AtRange));
            if (st.Arms) p *= arm.Hit;
            // Tactics: beyond his weapon's own distance a round seldom finds its man.
            // (Vantage: but a sniper's at a man up on a post is an aimed shot at something against the sky: harder
            // beyond his rifle's own distance, not hopeless.)
            if (st.Tactics && d > arm.Range) p *= st.Vantage && Vantage.Duel(a, b) ? Tune.PostDuelHit : Tune.LongHit;
            // Fortune: and some men shoot better than others.
            if (st.Fortune) p *= a.Aim;
            // Doctrine: what his side has trained him to (1 with no perks).
            p *= Doctrine.Aim(st, a);

            // A suppressed man shoots worse. Veterancy steadies the aim but
            // never raises the ceiling — steadier, not stronger.
            double steadied = a.Pin * (1 - Tune.VetPinResist * a.Veterancy);
            // Gunnery: at a few paces fear does not make a man miss by much. (Two squads that had run
            // into each other lay four metres apart, pinned, for twelve seconds.)
            p *= Math.Max(st.Gunnery && d < Tune.CloseRange ? Tune.CloseSteady : 0.15, 1 - steadied);

            // Vantage: from up on a post a man lying flat is no smaller than one on a knee.
            p *= st.Vantage && Vantage.Up(a) ? Math.Max(Tune.Exposure(b.Posture), Tune.Exposure(Posture.Crouched)) : Tune.Exposure(b.Posture);
            // Gunnery: a man shooting from his feet hits a third as often.
            if (st.Gunnery && a.Posture == Posture.Standing) p *= Tune.StandingHit;

            // Water: a man in the river is in the open, and slow in it.
            if (st.Water && Water.In(st, b)) p *= Tune.SwimExposed;
            // Heights: up at the higher ground, or down from it.
            if (st.Heights && (st.Steps.Count > 0 || st.Hills.Count > 0)) p *= Heights.Factor(st, a, b);

            var c = CoverOf(st, b);
            // Fieldcraft: a parapet is no cover from a man standing on it.
            if (c != null && !(st.Fieldcraft && d < Tune.ChargeRange * 0.5))
            {
                double worth = CoverValue(st, c);
                // Doctrine: a side taught to dig makes more of its holes.
                if (st.Doctrine != null) worth = Math.Min(0.95, worth * Doctrine.M(st, b.Side, Effect.CoverWorth));
                // Flank: a position faces the enemy; from the flank it is worth less, and the round finds him more often.
                if (st.Flank)
                {
                    worth *= Flank.Facing(st, a, b, c);
                    if (Flank.From(st, a, b)) p *= 1 + Tune.FlankHit * Doctrine.M(st, a.Side, Effect.FlankHit);
                    // And in a lane the enemy has got behind, it is worth less whichever way the round comes.
                    if (Flank.Exposed(st, b)) worth *= Tune.OutflankCover;
                }
                p *= 1 - worth * (1 - arm.Pierce);
                if (c.RangedIn >= 1) p *= Tune.RangedInBonus;
            }
            // Hearing: a man who does not know he is being shot at is easier to hit.
            if (st.Hearing && Hearing.Unawares(st, a, b)) p *= Tune.AmbushHit;
            // Armour: behind a carrier's hull, or in its hatch behind the gun's shield.
            if (st.Armour) p *= Sim.Armour.Shelter(st, a, b, arm.Pierce);
            // Vantage: a man up on a post has its bags round him (one on its ladder has nothing).
            if (st.Vantage && Vantage.Up(b)) p *= 1 - Tune.PostCover * (1 - arm.Pierce);
            if (st.Fieldcraft && d < Tune.CloseRange) p *= 1 + Tune.CloseBonus * (1 - d / Tune.CloseRange);

            // Crossing open ground under fire has to cost something, or there
            // is no value in waiting for someone to cover you. At 1.18 for any
            // movement and nothing for being in the open, bounding measured as
            // neutral against a plan that simply walked.
            if (Squads.IsMoving(b)) p *= c != null ? 1.10 : Tune.MovingInOpen;

            return Math.Max(0, Math.Min(0.9, p));
        }

        /// <summary>
        /// Does the line between two men pass through smoke? Smoke is the only
        /// thing that breaks a firing line without killing anyone. Closest
        /// approach of the segment to the circle centre.
        /// </summary>
        public static bool SmokeBlocks(SimState st, double ax, double az, double bx, double bz)
        {
            // (Screens: a rock is in the way of the eye and the round alike, PLAN §12.151.)
            if (st.Screens.Count > 0 && SightScreens.Rock(st, ax, az, bx, bz)) return true;
            if (st.Areas.Count == 0) return false;
            double dx = bx - ax, dz = bz - az;
            double len2 = dx * dx + dz * dz;
            for (int i = 0; i < st.Areas.Count; i++)
            {
                var a = st.Areas[i];
                if (a.Kind != AreaKind.Smoke || a.Wait > 0) continue;
                double t = len2 > 0 ? ((a.X - ax) * dx + (a.Z - az) * dz) / len2 : 0;
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double cx = ax + dx * t, cz = az + dz * t;
                if (JsMath.Hypot(a.X - cx, a.Z - cz) <= a.Radius) return true;
            }
            return false;
        }

        /// <summary>
        /// The nearest enemy this man can engage, or null. Squared distances:
        /// this runs over every living man and is the hottest loop in the sim.
        /// </summary>
        public static Man PickTarget(SimState st, Man a)
        {
            Man best = null;
            double reach = Arms.Of(st, a).Range;
            double bestD2 = reach * reach;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var b = st.Men[i];
                if (!b.Alive || !b.Seen || b.Side == a.Side) continue;
                if (st.Gunnery && !Gunnery.InArc(st, a, b)) continue;
                double dx = a.X - b.X, dz = a.Z - b.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 > bestD2) continue;
                // Here rather than in HitChance: a man who cannot see a target
                // should look for another one, not shoot at this one badly.
                if (SmokeBlocks(st, a.X, a.Z, b.X, b.Z)) continue;
                bestD2 = d2; best = b;
            }
            return best;
        }

        /// <summary>
        /// Resolve one man's fire for this tick. Returns true if he fired. A
        /// pinned man fires far less often rather than not at all.
        /// </summary>
        public static bool Fire(SimState st, Man a, Rng rng)
        {
            if (!a.Alive || a.Cooldown > 0) return false;
            // Possess: the man the player walks fires when the player fires, where he aims (a launcher's man as his drill has him).
            if (st.Possess && a.Held && !(st.Arms && Arms.Of(st, a).Bursts)) return Possess.Fire(st, a, rng);
            // Vantage: on a post's ladder he does nothing else.
            if (st.Vantage && a.Climb != 0) return false;
            // Water: nor swimming. (Across: but one he can get his hands on there he fights, as below.)
            if (st.Water && Water.In(st, a) && !Water.Grips(st, a)) return false;
            // Scatter: nor getting away from a grenade.
            if (a.Dodge >= 0) return false;

            if (st.Fieldcraft)
            {
                // Climbing, he does nothing else; within reach of an enemy, he uses his hands.
                if (a.Vault > 0) return false;
                var close = Fieldcraft.InReach(st, a);
                if (close != null) { Fieldcraft.Strike(st, a, close, rng); return true; }
            }

            var arm = Arms.Of(st, a);
            // Gunnery: nobody fires on the move.
            if (st.Gunnery && !Gunnery.Steady(a)) { a.Cooldown = Tune.ScanIdle; return false; }
            // Arms: a launcher or a mortar fires a bursting round, not a bullet (and not while he is pinned flat).
            if (st.Arms && arm.Bursts)
            {
                // Emplace: a mortar fires from its baseplate, set up and laid, or not at all.
                if (Emplace.Mortar(st, a) && !Emplace.Ready(a)) { a.Cooldown = Tune.ScanIdle; return false; }
                if (st.Gunnery && a.Posture == Posture.Standing && st.GunRng.Next() > Tune.StandingFire) { a.Cooldown = Tune.Cooldown; return false; }
                return a.Pin < Tune.PinStop && Arms.Launch(st, a, arm, st.FragRng);
            }

            // Ammo: reloading, he does nothing else; empty, he starts to.
            if (st.Ammo && !Ammo.Ready(st, a)) return false;

            // Senses: only at a squad his own has in sight; a machine gun with nothing in sight keeps
            // bursts on the cover of one it knows was there.
            var target = st.Senses ? Senses.PickTarget(st, a) : PickTarget(st, a);
            bool blind = false;
            if (target == null && st.Senses) { target = Senses.Suppress(st, a); blind = target != null; }
            if (target == null)
            {
                // Nothing to shoot at: wait before looking again, or he rescans
                // every living man every tick for ever (55% of the sim).
                a.Cooldown = Tune.ScanIdle;
                // Ammo: a quiet moment, and a magazine running low: he changes it now.
                if (st.Ammo) Ammo.Lull(st, a);
                return false;
            }
            // Hearing: a man fires the way he faces. At one to his side he turns first.
            if (st.Hearing && !Hearing.Bears(st, a, target)) { a.Cooldown = Tune.ScanTurn; return false; }

            double pinFrac = Math.Min(1, a.Pin / Tune.PinStop);
            double rate = 1 - (1 - Tune.PinnedFireRate) * pinFrac;
            // Gunnery: nor does it stop him shooting at a man that near.
            if (st.Gunnery && Dist(a, target) < Tune.CloseRange) rate = Math.Max(rate, Tune.CloseSteady);
            if (rng.Next() > rate) { a.Cooldown = 2; return false; }
            // Gunnery: a man on his feet takes one chance in ten.
            if (st.Gunnery && a.Posture == Posture.Standing && st.GunRng.Next() > Tune.StandingFire) { a.Cooldown = arm.Cooldown; return false; }

            a.Cooldown = arm.Cooldown;
            // Ammo: a round, or a burst's worth, out of the magazine; an automatic weapon fires short bursts, long ones close in.
            int rounds = st.Ammo ? Ammo.Spend(st, a, target, arm.Cooldown) : 0;
            bool automatic = st.Ammo && Ammo.Of(st, a).Automatic;
            // Senses: at a man he cannot himself see, on his squad's word, a rifleman fires slower.
            if (st.Senses && !blind && a.Weapon != Weapon.M60 && a.Weapon != Weapon.Rpd && a.Weapon != Weapon.M2 && !automatic && !Senses.Sees(st, a, target))
                a.Cooldown = (int)(arm.Cooldown * Tune.BlindCooldown);
            // Tactics: a long shot is a deliberate one, and pins less (below). Not at a sniper: him they mean to keep down.
            bool longShot = Tactics.Long(st, a, target) && target.Weapon != Weapon.Sniper;
            if (longShot) a.Cooldown = (int)(a.Cooldown * (st.Overwatch ? Tune.OverCooldown : Tune.LongCooldown));
            double p = HitChance(st, a, target);
            // FireControl: a round with next to no chance is covering fire. He fires it slowly, until somebody of his is moving under it.
            if (st.FireControl && !blind && !longShot && FireControl.Covering(st, a, p) && !FireControl.Wanted(st, a)) a.Cooldown = (int)(a.Cooldown * Tune.CoverFireSlow);
            // Fortune: his next shot comes when it comes.
            if (st.Fortune) a.Cooldown = Fortune.Pause(st, a, a.Cooldown);
            return Loose(st, a, target, p, rounds, automatic, blind, longShot, arm, rng);
        }

        /// <summary>
        /// The shot itself, once he has decided to fire it at <paramref name="target"/> with chance <paramref name="p"/>: it
        /// gives him away, it hits or it goes past, and what it does either way. (Fire's own end, and the walked man's when
        /// he has the player's rifle: Possess.Fire.)
        /// </summary>
        internal static bool Loose(SimState st, Man a, Man target, double p, int rounds, bool automatic, bool blind, bool longShot, Arm arm, Rng rng, double pinScale = 1, Func<(double x, double z)> missAt = null)
        {
            // Hearing: at a man who did not know he was there (asked before the shot tells him).
            bool unawares = st.Hearing && Hearing.Unawares(st, a, target);
            // Firing gives away concealment.
            a.Seen = true;
            a.FiredAt = st.Tick;
            // FireControl: this is the man he is on.
            if (st.FireControl && !blind) a.Mark = target.Id;
            if (st.Nook) a.On = target.Id;
            // Ammo: a long burst, close in, is likelier to find him than a short one.
            if (automatic && rounds > Ammo.Of(st, a).Burst) p = Math.Min(0.9, p * Tune.LongBurstHit);
            bool hit = !blind && rng.Next() < p;
            // Fortune: the long shot that had no business hitting.
            if (st.Fortune && !blind && !hit && Fortune.Lucky(st, a, target)) hit = true;
            // Gunnery: the round goes somewhere. A hit is on the man; a miss comes down past him.
            double? atX = null, atZ = null;
            if (st.Gunnery)
            {
                if (hit) { atX = target.X; atZ = target.Z; }
                // (The player's own round comes down where his crosshair put it: Possess.MissAt.)
                else { var (mx, mz) = missAt != null ? missAt() : Gunnery.Miss(st, a, target); atX = mx; atZ = mz; }
            }
            st.Events.Add(new SimEvent
            {
                Kind = EventKind.Fire, Tick = st.Tick, Side = a.Side,
                Id = a.Id, Target = target.Id, Amount = blind ? 1 : (double?)null, X = atX, Z = atZ, Rounds = rounds,
            });

            if (hit)
            {
                // Flank: in cover, and hit from his flank (asked before he falls out of it).
                bool flanked = st.Flank && (unawares || CoverOf(st, target) != null && Flank.From(st, a, target));
                Kill(st, target);
                if (st.Fieldcraft) Fieldcraft.Through(st, a, target, rng);
                // Ballistics: the rounds of the burst that did not hit him were walked up to him.
                if (st.Ballistics && rounds > 1)
                {
                    double ux = target.X - a.X, uz = target.Z - a.Z, ud = Math.Sqrt(ux * ux + uz * uz);
                    if (ud > 1e-6) Ballistics.Strays(st, a, target, rounds - 1, rounds, target.X - ux / ud * Tune.StitchStep, target.Z - uz / ud * Tune.StitchStep);
                }
                if (flanked) Flank.Killed(st, a, target);
                if (unawares) Hearing.Ambush(st, a, target);
                return true;
            }
            if (unawares) Hearing.Ambush(st, a, target);
            // Ballistics: it missed him, and comes down somewhere: whoever is there may be hit.
            if (st.Ballistics && !blind && atX.HasValue) Ballistics.Strays(st, a, target, Math.Max(1, rounds), Math.Max(1, rounds), atX.Value, atZ.Value);

            // The miss is the point: pin on the man it passed and everyone
            // near him, which is how fire suppresses a position.
            double near = Tune.PinPerNearMiss * arm.Pin * (blind ? Tune.SuppressPin : 1);
            // Ammo: a burst's pin is by its rounds against a short one's.
            if (automatic) near *= Math.Min(2.0, (double)rounds / Ammo.Of(st, a).Burst);
            if (longShot) near *= Tune.LongPin;
            // (Possess: the player's rifle, faster than the drill's, pins no more in a second than the drill's does.)
            near *= pinScale;
            // Tactics: a sniper is one man with his eye in a scope: fire that comes near him puts him off it.
            if (st.Tactics && target.Weapon == Weapon.Sniper) near *= Tune.SniperShaken;
            ApplyPin(st, target, near);
            double r2 = Tune.PinSplash * Tune.PinSplash;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var n = st.Men[i];
                if (!n.Alive || n.Side != target.Side || n.Id == target.Id) continue;
                double dx = n.X - target.X, dz = n.Z - target.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 < r2)
                {
                    double d = Math.Sqrt(d2);
                    ApplyPin(st, n, near * (1 - d / Tune.PinSplash) * 0.6);
                }
            }
            return true;
        }

        /// <summary>One death, recorded once, the same way whatever killed him.</summary>
        public static void Kill(SimState st, Man m)
        {
            // (God mode, for testing: the man the player walks is let be. Possess.SetGod.)
            if (m.Held && st.God[(int)m.Side]) return;
            m.Alive = false;
            m.Cover = -1;
            m.DiedAt = st.Tick;
            st.Events.Add(new SimEvent
            {
                Kind = EventKind.Kill, Tick = st.Tick, Side = m.Side, Id = m.Id,
            });
            // After the kill is written: the view reads it as the event straight after the shot.
            if (st.Fieldcraft) Fieldcraft.Fell(st, m);
        }

        /// <summary>Add suppression, resisted by veterancy, and emit the crossing event.</summary>
        public static void ApplyPin(SimState st, Man m, double amount)
        {
            double before = m.Pin;
            double resist = 1 - Tune.VetPinResist * m.Veterancy;
            // Fortune: and some men's heads go down sooner than others'.
            if (st.Fortune) amount = Fortune.Shaken(m, amount);
            m.Pin = Math.Min(1, m.Pin + amount * resist);
            // FireControl: and while it keeps coming he does not get his head up (Relax).
            if (st.FireControl && amount > 0) m.UnderAt = st.Tick;
            if (before < Tune.PinDrop && m.Pin >= Tune.PinDrop)
            {
                st.Events.Add(new SimEvent
                {
                    Kind = EventKind.Pinned, Tick = st.Tick, Side = m.Side, Id = m.Id,
                });
                // Senses: a man the fire has found drops now, not when he has finished standing there.
                if (st.Senses) m.Dwell = Math.Max(m.Dwell, Tune.PostureDwell);
            }
        }

        /// <summary>
        /// Suppression decays, faster for a man who is flat. The last port
        /// dropped the prone rate; the original has it, and without it a
        /// pinned man recovers as slowly lying down as standing up.
        /// </summary>
        public static void Relax(SimState st, Man m)
        {
            // FireControl: not while rounds are still landing by him. Fire that is kept up keeps a head down;
            // it comes up a moment after the fire lifts.
            if (st.FireControl && st.Tick - m.UnderAt <= Tune.PinHold) return;
            double before = m.Pin;
            double rate = Tune.PinDecay * (m.Posture == Posture.Prone ? Tune.PinDecayProne : 1.0);
            m.Pin = Math.Max(0, m.Pin - rate * Tune.Dt);
            if (before >= Tune.PinDrop && m.Pin < Tune.PinDrop)
            {
                st.Events.Add(new SimEvent
                {
                    Kind = EventKind.Unpinned, Tick = st.Tick, Side = m.Side, Id = m.Id,
                });
            }
        }

        // --- per-tick lane aggregates ---------------------------------------------

        /// <summary>
        /// Per-tick aggregates by side and lane, built in one pass.
        ///
        /// The questions "is this lane swept" and "is anyone covering" used to
        /// each walk every man per squad per tick — S x N x S, which put a full
        /// match at two seconds against "well under one". Combat in a lane
        /// game is one-dimensional enough that the enemy's most advanced
        /// visible man is the right proxy for "is there anyone to shoot at".
        /// </summary>
        public sealed class LaneIndex
        {
            internal readonly double[] PinSum;
            internal readonly int[] Count;
            internal readonly double[] Lead;
            internal readonly bool[] HasLead;
            internal readonly List<int>[] Firing;

            internal LaneIndex(int lanes)
            {
                int n = 2 * lanes;
                PinSum = new double[n];
                Count = new int[n];
                Lead = new double[n];
                HasLead = new bool[n];
                Firing = new List<int>[n];
                for (int i = 0; i < n; i++) Firing[i] = new List<int>(4);
            }

            internal static int Key(Side side, int lane) => (int)side * Tune.MaxLanes + lane;
        }

        /// <summary>The lanes' extremes in z: the furthest from the lens, the nearest.</summary>
        public static double LaneMin(SimState st) { double v = double.PositiveInfinity; foreach (var z in st.Lanes) v = Math.Min(v, z); return v; }
        public static double LaneMax(SimState st) { double v = double.NegativeInfinity; foreach (var z in st.Lanes) v = Math.Max(v, z); return v; }

        public static LaneIndex BuildLaneIndex(SimState st)
        {
            var ix = new LaneIndex(Tune.MaxLanes);
            // Squad ids are list indices; see SimState.NextSquadId.
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive) continue;
                var sq = st.Squads[m.Squad];
                int k = LaneIndex.Key(sq.Side, sq.Lane);
                ix.PinSum[k] += m.Pin;
                ix.Count[k]++;
                // Only a man who can be seen can be shot at, so only he is a
                // reason to put covering fire down.
                if (m.Seen)
                {
                    double forward = m.X * Advance(st, sq.Side);
                    if (!ix.HasLead[k] || forward > ix.Lead[k])
                    {
                        ix.Lead[k] = forward;
                        ix.HasLead[k] = true;
                    }
                }
            }

            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive) continue;
                var sq = st.Squads[m.Squad];
                if (m.Pin >= Tune.PinDrop) continue;
                var enemy = Other(sq.Side);
                int ek = LaneIndex.Key(enemy, sq.Lane);
                if (!ix.HasLead[ek]) continue;
                double enemyX = ix.Lead[ek] * Advance(st, enemy);
                if (Math.Abs(enemyX - m.X) > Tune.Range) continue;
                var set = ix.Firing[LaneIndex.Key(sq.Side, sq.Lane)];
                if (!set.Contains(m.Squad)) set.Add(m.Squad);
            }
            return ix;
        }

        /// <summary>
        /// Is this lane being swept? Measured as the mean pin of the side's men
        /// in it — the observable the men themselves have.
        /// </summary>
        public static bool LaneSwept(LaneIndex ix, Side side, int lane)
        {
            int k = LaneIndex.Key(side, lane);
            if (ix.Count[k] == 0) return false;
            return ix.PinSum[k] / ix.Count[k] >= Tune.BoundSweepPin;
        }

        /// <summary>Is a friendly squad in this lane putting fire down to cover a bound?</summary>
        public static bool HasCoveringFire(LaneIndex ix, Side side, int lane, int movingSquad)
        {
            var set = ix.Firing[LaneIndex.Key(side, lane)];
            for (int i = 0; i < set.Count; i++) if (set[i] != movingSquad) return true;
            return false;
        }

        /// <summary>
        /// The best cover a squad can make for, or -1.
        ///
        /// <paramref name="forwardOnly"/> is the difference between taking
        /// ground and holding it. An attacker considers only cover ahead of
        /// him, so moving from one position to the next is his advance. A
        /// defender considers either side, or "hold" still walks him up the
        /// map: defend against defend closed to contact and averaged fifty
        /// casualties a match.
        /// </summary>
        public static int BestCover(SimState st, double fromX, int lane, double dir, bool forwardOnly = true, Side? sentBy = null, int need = 1)
        {
            int best = -1;
            double bestScore = double.NegativeInfinity;
            for (int ci = 0; ci < st.Cover.Count; ci++)
            {
                var c = st.Cover[ci];
                if (Math.Abs(c.Z - st.Lanes[lane]) > 4.5) continue;
                // Fieldcraft: a position its side's lever has on Go is passed through, not stopped in.
                if (sentBy.HasValue && Fieldcraft.IsPosition(c) && Fieldcraft.LeverOf(c, sentBy.Value) == Lever.Go) continue;
                double ahead = (c.X - fromX) * dir;
                if (forwardOnly && ahead <= 0.5) continue;
                double reach = Math.Abs(ahead);
                if (!forwardOnly && reach > Tune.HoldRadius) continue;
                int n = 0;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (m.Alive && m.Cover == c.Id) n++;
                }
                int room = Math.Max(0, c.Capacity - n);
                if (room <= 0) continue;
                // Fieldcraft: room for the squad, not for one man of it.
                if (room < Math.Min(need, c.Capacity)) continue;
                // Near, roomy, good and not already ranged in.
                double score = c.Quality * 3 + room * 0.5 - reach * 0.05 - c.RangedIn * 2.5;
                // Slopes: and high (a hill's crest over the foot of it; nothing on a flat map).
                if (st.Slopes && st.Hills.Count > 0) score += Tune.HighGroundWorth * Slopes.At(st.Hills, c.X, c.Z);
                if (score > bestScore) { bestScore = score; best = c.Id; }
            }
            return best;
        }

        /// <summary>
        /// Advance the ranged-in timer on every piece of cover: it runs while a
        /// side sits in it and forgets once the position is abandoned.
        /// </summary>
        public static void UpdateRangedIn(SimState st)
        {
            for (int ci = 0; ci < st.Cover.Count; ci++)
            {
                var c = st.Cover[ci];
                Side? occupant = null;
                int n = 0;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (!m.Alive || m.Cover != c.Id) continue;
                    occupant = m.Side; n++;
                }
                if (n > 0)
                {
                    if (c.HeldBy != occupant) { c.HeldBy = occupant; c.RangedIn = 0; }
                    double before = c.RangedIn;
                    c.RangedIn += Tune.Dt / Tune.RangeInSeconds;
                    if (before < 1 && c.RangedIn >= 1)
                    {
                        st.Events.Add(new SimEvent
                        {
                            Kind = EventKind.RangedIn, Tick = st.Tick,
                            Side = Other(occupant.Value), Id = c.Id,
                        });
                    }
                }
                else
                {
                    c.HeldBy = null;
                    c.RangedIn = Math.Max(0, c.RangedIn - Tune.Dt / Tune.RangeInDecay);
                }
            }
        }
    }
}
