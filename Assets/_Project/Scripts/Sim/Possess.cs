using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Possess): the player takes one of his own men and walks him himself. The owner,
    /// 2026-12-07: "ideally i want to be able to pick any solider and have their gta style POV and be able to control
    /// him"; the plan he accepted the same day (PLAN §12.107) does it in stages, and this is the first: he walks.
    ///
    /// The man is steered by commands, like an order or a card (<see cref="CommandKind.Take"/>, <see cref="CommandKind.Steer"/>,
    /// <see cref="CommandKind.Release"/>): the view sends one when what the player wants changes, the simulation applies it at
    /// the next tick, and from then on moves him by it every tick. So a match is still a pure function of its seed, its
    /// plans and its command log, and a replay plays it again to the bit.
    ///
    /// What the player decides: which way he goes (a direction on the ground), whether he runs, and how he carries himself
    /// (on his feet, on a knee, flat). What he does not: everything that happens to him. He is shot at, pinned and killed
    /// as anyone is, he climbs into a trench and out of it as anyone does, he goes round walls, other men and carriers, he
    /// swims in the river and is slower up a hill. Pinned, he cannot stand: on a knee at the most.
    ///
    /// Stage 2 (PLAN §12.108, the owner: "I also wanna be able to aim down sights and use the sniper scope"): he fires when
    /// the player fires, where the player aims, from the hip, down the sights, or in a sniper's scope (<see cref="Aim"/>,
    /// <see cref="Fire"/>); he changes his magazine and throws a grenade when he is told (<see cref="Reload"/>,
    /// <see cref="Throw"/>). Whether a round finds the man under the crosshair is still the rules' to say: the chance they
    /// give, made better by an aimed shot and worse from the hip, on his feet or on the move. A launcher's or a mortar's man
    /// still fires as his drill has him.
    ///
    /// His squad still counts him and keeps its places round him; its mind just no longer moves him.
    /// No random draws. Nothing changes with nobody taken, and nothing is hashed then.
    /// </summary>
    public static class Possess
    {
        /// <summary>The man the side has taken, or -1.</summary>
        public static int HeldBy(SimState st, Side side)
        {
            for (int i = 0; i < st.Men.Count; i++)
                if (st.Men[i].Held && st.Men[i].Side == side) return i;
            return -1;
        }

        /// <summary>
        /// Can the side take this man? One of its own, alive, and not a carrier's gunner in his hatch. A man of a squad on a
        /// post up high may be taken (a sniper in the watchtower): Vantage still keeps him there, so he cannot be walked,
        /// but he aims and fires as the player says.
        /// </summary>
        public static bool CanTake(SimState st, Side side, int id)
        {
            if (id < 0 || id >= st.Men.Count) return false;
            var m = st.Men[id];
            if (!m.Alive || m.Side != side) return false;
            if (st.Armour) foreach (var v in st.Vehicles) if (v.Gunner == id && !v.Destroyed) return false;
            return true;
        }

        /// <summary>Take a man: the one the side held before goes back to his squad. Standing still, as he stands.</summary>
        public static bool Take(SimState st, Side side, int id)
        {
            if (!st.Possess || !CanTake(st, side, id)) return false;
            Release(st, side);
            var m = st.Men[id];
            m.Held = true;
            m.Haste = 1;
            m.SteerX = m.SteerZ = 0;
            m.SteerRun = false;
            m.Stance = m.Posture;
            m.Trigger = false; m.Shot = false; m.Sights = Sight.Hip; m.AimX = m.X; m.AimZ = m.Z; m.AimAt = -1; m.AimOff = 0;
            return true;
        }

        /// <summary>Give the side's man back to his squad. False if it held nobody.</summary>
        public static bool Release(SimState st, Side side)
        {
            int id = HeldBy(st, side);
            if (id < 0) return false;
            var m = st.Men[id];
            // (Crossing: his squad "on me" stays in the lane he has brought it to.)
            if (m.Squad >= 0 && m.Squad < st.Squads.Count) Crossing.Leave(st, st.Squads[m.Squad]);
            m.Held = false;
            m.SteerX = m.SteerZ = 0;
            m.SteerRun = false;
            m.Trigger = false; m.Shot = false; m.Sights = Sight.Hip; m.AimAt = -1; m.AimOff = 0;
            if (m.Squad >= 0 && m.Squad < st.Squads.Count) st.Squads[m.Squad].OnMe = false;
            // (His squad's mind takes him up where he is: he sets off again in his turn, as any man at rest does.)
            m.Still = false; m.Wait = 0;
            return true;
        }

        /// <summary>
        /// What the player wants of his man now: a way along the ground (sim x and z; any length, 0 to stand where he is),
        /// running or not, and a posture. False if the side holds nobody, or he is dead.
        /// </summary>
        public static bool Steer(SimState st, Side side, double dx, double dz, bool run, Posture stance, double haste = 1)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            double d = JsMath.Hypot(dx, dz);
            if (double.IsNaN(d) || double.IsInfinity(d) || d < 1e-9) { m.SteerX = m.SteerZ = 0; }
            else { m.SteerX = dx / d; m.SteerZ = dz / d; }
            m.SteerRun = run;
            m.Haste = haste > 0 ? Math.Max(0.5, Math.Min(2, haste)) : 1;
            m.Stance = stance;
            return true;
        }

        /// <summary>
        /// A held man's tick, in place of his squad's place for him (Match.MoveMan): his posture as the player wants it (at
        /// once, but for the time getting up takes), then a step the way he is steered, at his posture's pace, round what is
        /// in his way; then cover, a parapet's climb and the rest as for anyone.
        /// </summary>
        public static void Move(SimState st, Man m, Squad sq, Plan plan)
        {
            m.Idle = Idle.No;
            if (m.FragCooldown > 0) m.FragCooldown--;
            bool swim = st.Water && Water.In(st, m);
            m.Dwell++;
            bool climbing = false;
            if (st.Fieldcraft && m.Vault > 0) { m.Vault--; climbing = true; }

            // How he carries himself: as the player says, but pinned he will not stand, and in the river he is upright.
            var want = m.Stance;
            // (Stride: the player's man gets up when the player says, pinned or not: the Mac's playtest, 2026-12-20, found
            // the run key doing nothing in contact, for a reason nothing on the screen gave. Fear is in his aim instead.)
            if (want == Posture.Standing && m.Pin >= Tune.PinDrop && !st.Stride) want = Posture.Crouched;
            if (swim) want = Posture.Standing;
            if (want != m.Posture && (m.Dwell >= Tune.HeldDwell || swim))
            {
                m.Before = m.Posture;
                m.Posture = want;
                m.Dwell = 0;
            }

            double wasX = m.X, wasZ = m.Z;
            double ux = m.SteerX, uz = m.SteerZ;
            bool going = ux != 0 || uz != 0;
            // (Getting to his feet takes its time, as it does for anyone: Gunnery.)
            // (Stride: and the player's man is up in half the time; he has chosen to get up.)
            bool rising = st.Gunnery && m.Posture == Posture.Standing
                && m.Dwell < (st.Stride ? (int)(Gunnery.RiseTicks(m.Before) * Tune.StrideRise) : Gunnery.RiseTicks(m.Before));
            if (going && !climbing && !rising)
            {
                double speed = st.Stride ? Pace(m)
                             : m.Posture != Posture.Standing ? Tune.Speed(m.Posture)
                             : m.SteerRun ? Tune.SpeedRush : Tune.SpeedWalk;
                speed *= Doctrine.Pace(st, m.Side, sq);
                if (swim) speed = Tune.SpeedWalk * Tune.SwimPace;
                if (st.Slopes && !swim && st.Hills.Count > 0)
                {
                    // (Stride: the player's man is slowed less up a slope than a squad's: he is going where he chose.)
                    if (st.Stride) { double g = Slopes.Grade(st.Hills, m.X, m.Z, ux, uz); if (g > 0) speed *= Math.Max(Tune.StrideClimbFloor, 1 - Tune.StrideClimb * g); }
                    else speed *= Slopes.Pace(st.Hills, m.X, m.Z, ux, uz);
                }
                if (m.Haste != 1) speed *= m.Haste;
                double step = speed * Tune.Dt;
                double nx = m.X + ux * step, nz = m.Z + uz * step;
                // (Stride: his own men are out of his way, not he round them: the view draws them stepping aside, ArmyView.Separate.)
                if (st.Fieldcraft && !swim && !st.Stride)
                {
                    double ox = nx, oz = nz;
                    // (The player's man is not kept waiting behind his own: where there is no way round a friend, in a
                    // trench above all, he squeezes past him at half his pace.)
                    if (Fieldcraft.Clear(st, m, ref nx, ref nz, step) && nx == m.X && nz == m.Z)
                    { nx = m.X + (ox - m.X) * 0.5; nz = m.Z + (oz - m.Z) * 0.5; }
                }
                m.X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, nx));
                m.Z = Math.Max(Near(st), Math.Min(Far(st), nz));
            }
            // (Terraces: up or down a wall only at its stairs.)
            if (st.Walls.Count > 0) Terraces.Keep(st, m, wasX, wasZ);
            if (st.Armour) Armour.Keep(st, m, wasX, wasZ);
            m.GoX = m.X + ux; m.GoZ = m.Z + uz;
            m.Still = false; m.Wait = 0;
            m.Rest = m.X != wasX || m.Z != wasZ ? 0 : m.Rest + 1;
            if (st.Bearing) m.Pace = m.Rest > 0 ? 0 : JsMath.Hypot(m.X - wasX, m.Z - wasZ) / Tune.Dt;
            if (m.Rest > 0) m.Idle = climbing ? Idle.Climbing : rising ? Idle.Rising : going ? Idle.Blocked : Idle.AtPlace;
            Squads.PushTrail(m);
            Match.TakeCover(st, m, plan, swim);
        }

        /// <summary>
        /// Stride: his pace (m/s) as he carries himself and holds his rifle: a walk or a run on his feet, on a knee, flat; down
        /// the sights or in a scope no faster than <see cref="Tune.StrideAimPace"/>, and no run.
        /// </summary>
        public static double Pace(Man m)
        {
            double pace = m.Posture == Posture.Standing ? (m.SteerRun && m.Sights == Sight.Hip ? Tune.StrideRun : Tune.StrideWalk)
                        : m.Posture == Posture.Crouched ? Tune.StrideCrouch : Tune.StrideProne;
            return m.Sights != Sight.Hip ? Math.Min(pace, Tune.StrideAimPace) : pace;
        }

        /// <summary>
        /// "On me" (the player's one key for the squad of the man he walks), or off: false if the side holds nobody. An order
        /// given to the squad (1, 2, 3, 0) ends it too (Match.OrderSquad), and so does giving the man back.
        /// </summary>
        public static bool SetRally(SimState st, Side side, bool on)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            if (m.Squad < 0 || m.Squad >= st.Squads.Count) return false;
            var sq = st.Squads[m.Squad];
            // (A broken squad is not taking orders, this one no more than any: Match.OrderSquad.)
            if (on && sq.Order == Order.Fallback && sq.PlayerOrder == null) return false;
            if (!on) Crossing.Leave(st, sq);
            sq.OnMe = on;
            return true;
        }

        /// <summary>
        /// A squad "on me": its places are round the man the player walks, whatever its mind wanted, and its anchor is by him
        /// (so it does not drag them back to where it was). In a wedge behind him, toward his own end of the lane: the first
        /// two <see cref="Tune.OnMeBehind"/> behind and <see cref="Tune.OnMeSide"/> to each side, the next two a gap further
        /// back and a little wider, and so on. Nothing if it is not "on me"; and it stops being so when its man is not in it
        /// alive and held any more, or it breaks.
        /// </summary>
        public static void Rally(SimState st, Squad sq, System.Collections.Generic.IReadOnlyList<Man> live, System.Collections.Generic.List<Slot> slots)
        {
            if (!sq.OnMe) return;
            Man me = null;
            for (int i = 0; i < live.Count; i++) if (live[i].Held) { me = live[i]; break; }
            if (me == null || sq.Order == Order.Fallback) { sq.OnMe = false; return; }
            double dir = Combat.Advance(st, sq.Side);
            sq.AnchorX = me.X; sq.AnchorZ = me.Z;
            int k = 0;
            for (int i = 0; i < live.Count && i < slots.Count; i++)
            {
                if (live[i] == me) { slots[i] = new Slot { X = me.X, Z = me.Z }; continue; }
                int row = k / 2;
                double side = k % 2 == 0 ? -1 : 1;
                double x = me.X - dir * (Tune.OnMeBehind + row * Tune.OnMeGap);
                double z = me.Z + side * (Tune.OnMeSide + row * 0.4);
                z = Math.Max(Near(st), Math.Min(Far(st), z));
                slots[i] = new Slot { X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, x)), Z = z };
                k++;
            }
        }

        /// <summary>
        /// "On me", how a man of the squad goes when he is not at his place: as quietly as the man he keeps with, bent double while
        /// that one is down (Hearing; not in a fight, when he goes as anyone does); and left behind, as fast (Crossing).
        /// </summary>
        /// <param name="pace">How fast the man they keep with is going when he is on his feet, or how fast he goes on a knee.</param>
        /// <returns>Do they go bent double?</returns>
        internal static bool Quietly(SimState st, Squad sq, out double pace)
        {
            pace = 0;
            if (!sq.OnMe) return false;
            int id = HeldBy(st, sq.Side);
            if (id < 0 || st.Men[id].Squad != sq.Id) return false;
            var me = st.Men[id];
            if (me.Posture == Posture.Standing) { pace = me.Rest == 0 ? Pace(me) * me.Haste : 0; return false; }
            pace = Tune.StrideCrouch * me.Haste;
            return st.Hearing && !(sq.ThreatSeen && Senses.InContact(sq));
        }

        /// <summary>
        /// Where the player aims his man and how (a point on the ground, sim x and z; hip, sights or scope; the scope only for
        /// a sniper's rifle), and whether he is firing. False if the side holds nobody, or he is dead.
        /// </summary>
        public static bool Aim(SimState st, Side side, double x, double z, Sight sights, bool trigger, int at = -1, double off = 0)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            if (double.IsNaN(x) || double.IsNaN(z) || double.IsInfinity(x) || double.IsInfinity(z)) { x = m.X; z = m.Z; }
            if (sights >= Sight.Scope && !Scoped(st, m)) sights = Sight.Sights;
            // (Onto somewhere new, or the sights just up: the rifle takes a moment to settle there. Somewhere new is the rifle
            // turned, not the point on the ground moved: with the crosshair on a man's chest its line meets the ground far
            // behind him, where a hair's movement of the mouse moves it metres, and every such send began the settling again,
            // so an aimed rifle never settled and scattered ±2 m at 50 (the owner's playtest, 2026-12-11: nine aimed rounds
            // on a man, nine misses).)
            if (Turned(m, x, z) || (sights != Sight.Hip && m.Sights == Sight.Hip)) m.AimFrom = st.Tick;
            m.AimX = x; m.AimZ = z;
            m.Sights = sights;
            // (A click is a round: the trigger pulled and let go between two ticks still fires once. Only the pull: the view
            // sends the aim again while the button is held, and each send re-armed it, so a round was left to come when the
            // rifle was ready again after it was let go; PLAN §12.128.)
            if (trigger && !m.Trigger) m.Shot = true;
            m.Trigger = trigger;
            m.AimAt = at >= 0 && at < st.Men.Count && st.Men[at].Side != m.Side ? at : -1;
            m.AimOff = double.IsNaN(off) || double.IsInfinity(off) ? 0 : Math.Max(0, off);
            return true;
        }

        /// <summary>
        /// God mode, for testing (the owner, 2026-12-21: "maybe a god mode for testing might come in handy"): while it is on,
        /// the man the side walks is not killed, by a round, a blade, a grenade or a bomb (Combat.Kill lets him be); he is
        /// still shot at and pinned, so he flinches. A command like any, so a match with it replays to the bit, and nothing
        /// moves in a match that never sends it. False without Possess.
        /// </summary>
        public static bool SetGod(SimState st, Side side, bool on)
        {
            if (!st.Possess) return false;
            st.God[(int)side] = on;
            return true;
        }

        /// <summary>Has he a scope? A sniper's rifle (with Arms off every man has the baseline's rifle, and none has).</summary>
        public static bool Scoped(SimState st, Man m) => st.Arms && m.Weapon == Weapon.Sniper;

        /// <summary>Is he working his bolt (a sniper's rifle, just fired: Tune.HeldBoltWork)? The view takes his eye off the scope for it.</summary>
        public static bool Working(SimState st, Man m) => Scoped(st, m) && st.Tick - m.FiredAt < Tune.HeldBoltWork;

        /// <summary>
        /// Change his magazine now (Ammo), if it is not full and he is not changing it already. False if not.
        /// </summary>
        public static bool Reload(SimState st, Side side)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive || !st.Ammo) return false;
            var m = st.Men[id];
            var load = Ammo.Of(st, m);
            if (m.Reloading > 0 || load.Reload <= 0 || m.Rounds >= load.Magazine) return false;
            if (st.Arms && Arms.Of(st, m).Bursts) return false;
            Ammo.Begin(st, m, load);
            m.Shot = false;
            return true;
        }

        /// <summary>
        /// Throw a grenade at a place (sim x and z): as far as a man throws, and no further; one of the two he carries, and
        /// not again for two seconds. Not swimming, not on a ladder. It flies and scatters as any man's does (Frag). False if
        /// he cannot.
        /// </summary>
        public static bool Throw(SimState st, Side side, double x, double z)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            if (m.Grenades <= 0 || m.FragCooldown > 0 || m.Climb != 0 || m.High > 0) return false;
            if (st.Water && Water.In(st, m)) return false;
            if (double.IsNaN(x) || double.IsNaN(z) || double.IsInfinity(x) || double.IsInfinity(z)) return false;
            double dx = x - m.X, dz = z - m.Z, d = JsMath.Hypot(dx, dz);
            if (d < 1e-6) return false;
            // (Under Stride the player's own arm: HeldFragRange, the owner 2026-12-25, "you should be able to throw grenades further".)
            double reach = st.Stride ? Tune.HeldFragRange : Tune.FragRange;
            if (d > reach) { x = m.X + dx / d * reach; z = m.Z + dz / d * reach; }
            Frag.Throw(st, m, x, z, -1, st.FragRng);
            m.FragCooldown = Tune.HeldThrowGap;
            return true;
        }

        /// <summary>
        /// Whether a new aim at (x, z) turns his rifle onto somewhere new: the line from him through it turned more than
        /// <see cref="Tune.AimJumpTurn"/> (the sine of the angle) from the line through his last, or back over his shoulder.
        /// With either line too short to have a bearing, the point moved more than <see cref="Tune.AimJump"/>.
        /// </summary>
        public static bool Turned(Man m, double x, double z)
        {
            double ox = m.AimX - m.X, oz = m.AimZ - m.Z, nx = x - m.X, nz = z - m.Z;
            double lo = JsMath.Hypot(ox, oz), ln = JsMath.Hypot(nx, nz);
            if (lo < 1e-6 || ln < 1e-6) return JsMath.Hypot(x - m.AimX, z - m.AimZ) > Tune.AimJump;
            if (ox * nx + oz * nz <= 0) return true;
            return Math.Abs(ox * nz - oz * nx) / (lo * ln) > Tune.AimJumpTurn;
        }

        /// <summary>
        /// The man under the crosshair: of the enemy along the line from him through where the player aims, the first the
        /// round would meet, within his weapon's reach (further in a scope), and no more than the width the way he holds it
        /// allows either side of the line. Not one the bank hides, nor one behind smoke. Null if there is none; how far off
        /// the line he stands (m) in <paramref name="off"/>.
        /// </summary>
        public static Man Aimed(SimState st, Man a, out double off)
        {
            off = 0;
            var arm = Arms.Of(st, a);
            double reach = arm.Range * (a.Sights >= Sight.Scope ? Tune.AimReachScope : Tune.AimReach);
            double width = Tune.AimWidth[(int)a.Sights];
            // The man the player sees under his crosshair, if the crosshair is on him (within the width the way he holds the
            // rifle allows of his chest), within reach, and nothing hides him: the round is for him. Further off, a miss.
            if (a.AimAt >= 0 && a.AimAt < st.Men.Count)
            {
                var b = st.Men[a.AimAt];
                if (!b.Alive || b.Side == a.Side || a.AimOff > width || Combat.Dist(a, b) > reach) return null;
                if (st.Gunnery && !Gunnery.Sightline(st, a, b)) return null;
                if (Combat.SmokeBlocks(st, a.X, a.Z, b.X, b.Z)) return null;
                off = a.AimOff;
                return b;
            }
            // Free aim: with nobody under the crosshair, nobody is aimed at, however near the line to the ground a man stands
            // (the Mac's browser check, 2026-12-10: a crosshair in the sky over a man, or on the grass short of him, killed
            // him). The round goes where the crosshair is.
            return null;
        }

        /// <summary>
        /// The chance his round finds the man under the crosshair, <paramref name="off"/> metres off its line: the rules'
        /// (range, his weapon, his nerve, the man's posture and cover and the rest: Combat.HitChance), made better by an aimed
        /// shot and worse from the hip, worse again on his feet and on the move, and worse the further the crosshair is off
        /// his body (free aim: no round is drawn onto a man the crosshair is not on).
        /// </summary>
        public static double Chance(SimState st, Man a, Man target, double off)
        {
            double d = Combat.Dist(a, target);
            // Free aim: the round leaves the crosshair, off the line of his body by off, and scatters about it; it hits if it
            // comes down within AimHitRadius of that line. The scatter's spread is a Student's t of two degrees, whose
            // share inside a span needs nothing but a square root (and so is the same on every machine).
            double scatter = Scatter(st, a, target), r = Tune.AimHitRadius;
            double p = Within((r - off) / scatter) - Within((-r - off) / scatter);
            // What his cover leaves of him (a parapet, a wall, a hole; less from the flank; a hull; a post's bags).
            var arm = Arms.Of(st, a);
            var c = Combat.CoverOf(st, target);
            if (c != null && !(st.Fieldcraft && d < Tune.ChargeRange * 0.5))
            {
                double worth = Combat.CoverValue(st, c);
                if (st.Doctrine != null) worth = Math.Min(0.95, worth * Doctrine.M(st, target.Side, Effect.CoverWorth));
                if (st.Flank) { worth *= Flank.Facing(st, a, target, c); if (Flank.Exposed(st, target)) worth *= Tune.OutflankCover; }
                // Hearing: a man who does not know he is there has more of himself out of it.
                if (st.Hearing && Hearing.Unawares(st, a, target)) worth *= Tune.AmbushCover;
                if (st.Marksman)
                {
                    // Marksman: what the cover leaves of him is a smaller mark (his head and shoulders over a parapet), which a
                    // steady rifle still finds, and a round that pierces finds him through it as before; never a worse chance
                    // than the rules' old throw.
                    double rc = r * Math.Max(Tune.MarksCoverLeast, 1 - worth * Tune.MarksCoverShrink);
                    double shown = Within((rc - off) / scatter) - Within((-rc - off) / scatter);
                    p = Math.Max(p * (1 - worth * (1 - arm.Pierce)), shown + (p - shown) * arm.Pierce);
                }
                else p *= 1 - worth * (1 - arm.Pierce);
            }
            if (st.Armour) p *= Sim.Armour.Shelter(st, a, target, arm.Pierce);
            if (st.Vantage && Vantage.Up(target)) p *= 1 - Tune.PostCover * (1 - arm.Pierce);
            if (st.Water && Water.In(st, target)) p *= Tune.SwimExposed;
            return Math.Max(0, Math.Min(Tune.AimMost, p));
        }

        /// <summary>How far his round scatters at the man (m, at least a hair): his hold, his feet, his nerve, how long he has been on him, a burst.</summary>
        public static double Scatter(SimState st, Man a, Man target)
        {
            int sights = (int)a.Sights;
            double d = Combat.Dist(a, target);
            double spread = (st.Marksman ? Tune.MarksScatter : Tune.AimScatter)[sights];
            if (a.Rest == 0) spread += (st.Marksman ? Tune.MarksScatterWalking : Tune.AimScatterWalking)[sights];
            if (a.Posture == Posture.Standing) spread += Tune.AimScatterStanding[sights];
            // (Fear shakes the aim too: the rules' suppression, steadied as it is for anyone by his veterancy.)
            spread += (st.Marksman ? Tune.MarksScatterPinned : Tune.AimScatterPinned) * Math.Min(1, a.Pin * (1 - Tune.VetPinResist * a.Veterancy));
            // (Brought onto him only now, it has not settled.)
            int settling = st.Tick - a.AimFrom;
            if (settling < Tune.AimSettle) spread += (st.Marksman ? Tune.MarksSettling : Tune.AimSettling)[sights] * (1 - settling / (double)Tune.AimSettle);
            // (A gun held on climbs off its man: every round of a burst after the first.)
            if (Gap(a) == Tune.HeldAutoGap && st.Tick - a.FiredAt < Tune.HeldSettle) spread += Tune.AimScatterHeld;
            return Math.Max(1e-6, spread * d);
        }

        /// <summary>
        /// Where his round comes down when it misses the man he aimed at: on the line from him through where his crosshair
        /// was, a few metres past the man (or where the crosshair met the ground, if that is short of him), to the side of him
        /// the crosshair was, give or take its scatter, and never on him. So a player sees his misses land and walks his fire on.
        /// </summary>
        public static (double x, double z) MissAt(SimState st, Man a, Man target, Rng rng)
        {
            double tx = target.X - a.X, tz = target.Z - a.Z, td = JsMath.Hypot(tx, tz);
            if (td < 1e-6) return (target.X, target.Z);
            double ux = a.AimX - a.X, uz = a.AimZ - a.Z, ud = JsMath.Hypot(ux, uz);
            // (No line of his own, or one back over his shoulder: the line to the man.)
            if (ud < 1e-6 || ux * tx + uz * tz <= 0) { ux = tx; uz = tz; ud = td; }
            ux /= ud; uz /= ud;
            // Which side of the man the line passes, and how far: across, signed; then its scatter, and out of his breadth.
            double along = tx * ux + tz * uz, side = ux * tz - uz * tx;
            double scatter = Scatter(st, a, target);
            double lateral = -side + (rng.Next() * 2 - 1) * scatter;
            double clear = Tune.AimHitRadius + 0.15;
            // (The crosshair's line clearly to one side of him: the round stays that side, its scatter only how far. The
            // Mac's browser check, 2026-12-10: two misses in fifteen crossed over to the other side.)
            if (Math.Abs(side) > Tune.AimHitRadius && lateral * -side < 0) lateral = -lateral;
            if (Math.Abs(lateral) < clear) lateral = (lateral < 0 ? -1 : 1) * (clear + rng.Next() * 0.4);
            double past = ud < along ? ud - along : 1.5 + rng.Next() * Tune.AimMissPast;
            // From the man: past him along the line (or short, to where it met the ground), and across it.
            double px = -uz, pz = ux;
            return (target.X + ux * past + px * lateral, target.Z + uz * past + pz * lateral);
        }

        /// <summary>The share of a round's scatter that falls short of <paramref name="t"/> spreads: Student's t, two degrees.</summary>
        private static double Within(double t) => 0.5 + t / (2 * Math.Sqrt(2 + t * t));

        /// <summary>
        /// What each of his rounds pins, against a round of the drill's: worked faster than a man of the drill fires (a round
        /// every <see cref="Gap"/> ticks for the drill's half again its weapon's cooldown), each pins that much less, so a
        /// second of his fire keeps men down no more than a second of theirs. An automatic weapon's bursts are the drill's.
        /// </summary>
        public static double PinScale(SimState st, Man a, Arm arm, bool automatic)
        {
            if (automatic && st.Ammo)
            {
                // (A burst of the drill's is Burst rounds every Gap ticks; Loose already counts each of his single rounds as
                // that much of a burst. Held on, he fires Gap/HeldAutoGap times as many.)
                var load = Ammo.Of(st, a);
                return Math.Min(1.0, Gap(a) * (double)load.Burst / Math.Max(1, load.Gap));
            }
            double drill = st.Ammo ? arm.Cooldown * 3 / 2 : arm.Cooldown;
            return Math.Min(1.0, Gap(a) / Math.Max(1.0, drill));
        }

        /// <summary>
        /// How much of an aimed round's chance a round has, by how long since his last: the whole after a second, and
        /// <see cref="Tune.HeldQuickHit"/> fired straight after one (the rifle has come off the man and is brought back).
        /// </summary>
        public static double Settled(SimState st, Man a)
        {
            int since = st.Tick - a.FiredAt;
            if (a.FiredAt < 0 || since >= Tune.HeldSettle) return 1;
            double quick = st.Marksman ? Tune.MarksQuickHit : Tune.HeldQuickHit;
            return quick + (1 - quick) * since / (double)Tune.HeldSettle;
        }

        /// <summary>The ticks between two rounds of his rifle when the player works it (not an automatic weapon's bursts).</summary>
        public static int Gap(Man a) => a.Weapon == Weapon.Sniper ? Tune.HeldBoltGap
            : a.Weapon == Weapon.M60 || a.Weapon == Weapon.Rpd || a.Weapon == Weapon.M2 || a.Weapon == Weapon.Smg ? Tune.HeldAutoGap : Tune.HeldRifleGap;

        /// <summary>
        /// The walked man's fire for this tick (Combat.Fire hands him here): nothing unless the player's finger is on the
        /// trigger, but hand to hand with a man within reach, as anyone. Then a round (a burst from an automatic weapon) at
        /// the man under the crosshair, with the rules' chance made better or worse by how he aims; or, with nobody there, at
        /// the ground where he aims, which pins whoever is near it. A magazine runs out and he changes it as anyone does.
        /// </summary>
        public static bool Fire(SimState st, Man a, Rng rng)
        {
            if (st.Vantage && a.Climb != 0) return false;
            if (st.Water && Water.In(st, a) && !Water.Grips(st, a)) return false;
            if (st.Fieldcraft)
            {
                if (a.Vault > 0) return false;
                var close = Fieldcraft.InReach(st, a);
                // (Hearing: at one who does not know he is there he strikes when the player pulls the trigger, and not before.)
                if (close != null && (!st.Hearing || a.Trigger || a.Shot || Senses.Knows(st, st.Squads[close.Squad], a)))
                { if (st.Hearing) a.Shot = false; Fieldcraft.Strike(st, a, close, rng); return true; }
            }
            if (!a.Trigger && !a.Shot) return false;
            if (st.Ammo && !Ammo.Ready(st, a)) { if (a.Reloading > 0) a.Shot = false; return false; }
            a.Shot = false;

            var arm = Arms.Of(st, a);
            bool automatic = st.Ammo && Ammo.Of(st, a).Automatic;
            var target = Aimed(st, a, out double off);
            if (target != null)
            {
                // One round at a time, as fast as he works it (Gap): an automatic weapon held on is a round every tenth of a second.
                int rounds = 0;
                if (st.Ammo) { rounds = 1; a.Rounds -= 1; }
                a.Cooldown = Gap(a);
                double p = Chance(st, a, target, off) * (Gap(a) == Tune.HeldAutoGap ? 1 : Settled(st, a));
                return Combat.Loose(st, a, target, p, rounds, automatic, false, false, arm, rng, PinScale(st, a, arm, automatic), () => MissAt(st, a, target, rng));
            }

            // Nobody under the crosshair: the round goes where he aims, as far as it carries, and pins whoever is near it.
            int spent = 0;
            if (st.Ammo)
            {
                var load = Ammo.Of(st, a);
                spent = Math.Min(a.Rounds, 1);
                a.Rounds -= spent;
                a.Cooldown = Gap(a);
            }
            else a.Cooldown = Gap(a);
            double ux = a.AimX - a.X, uz = a.AimZ - a.Z, ud = JsMath.Hypot(ux, uz);
            double reach = arm.Range * (a.Sights >= Sight.Scope ? Tune.AimReachScope : Tune.AimReach);
            double x = a.AimX, z = a.AimZ;
            if (ud > reach) { x = a.X + ux / ud * reach; z = a.Z + uz / ud * reach; }
            a.Seen = true;
            a.FiredAt = st.Tick;
            st.Events.Add(new SimEvent
            {
                Kind = EventKind.Fire, Tick = st.Tick, Side = a.Side, Id = a.Id, Target = null, X = x, Z = z, Rounds = spent,
            });
            double near = Tune.PinPerNearMiss * arm.Pin * Tune.AimLoosePin * PinScale(st, a, arm, automatic);
            if (automatic && st.Ammo) near *= Math.Min(2.0, (double)Math.Max(1, spent) / Ammo.Of(st, a).Burst);
            double r2 = Tune.PinSplash * Tune.PinSplash, by2 = r2;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var n = st.Men[i];
                if (!n.Alive || n.Side == a.Side) continue;
                double dx = n.X - x, dz = n.Z - z, d2 = dx * dx + dz * dz;
                if (d2 < r2) Combat.ApplyPin(st, n, near * (1 - Math.Sqrt(d2) / Tune.PinSplash));
                // (Nook: and the one it goes nearest is the one who has been fired at.)
                if (st.Nook && d2 < by2) { by2 = d2; a.On = n.Id; }
            }
            return true;
        }

        /// <summary>How far toward the near edge of the map, and the far, a held man may go (sim z): the lanes, and a margin.</summary>
        public static double Near(SimState st) => Lowest(st.Lanes) - Tune.HeldMargin;
        public static double Far(SimState st) => Highest(st.Lanes) + Tune.HeldMargin;

        private static double Lowest(double[] a) { double v = double.MaxValue; foreach (var x in a) v = Math.Min(v, x); return v; }
        private static double Highest(double[] a) { double v = double.MinValue; foreach (var x in a) v = Math.Max(v, x); return v; }
    }
}
