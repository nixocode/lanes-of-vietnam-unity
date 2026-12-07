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
    /// swims in the river and is slower up a hill. Pinned, he cannot stand: on a knee at the most. He still fires as his
    /// drill has him fire (stage 2 gives the player the rifle).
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
        /// Can the side take this man? One of its own, alive, and not one something else moves: not a squad's on a post up
        /// high (Vantage moves it there), and not a carrier's gunner in his hatch.
        /// </summary>
        public static bool CanTake(SimState st, Side side, int id)
        {
            if (id < 0 || id >= st.Men.Count) return false;
            var m = st.Men[id];
            if (!m.Alive || m.Side != side) return false;
            if (st.Vantage && m.Squad >= 0 && m.Squad < st.Squads.Count && st.Squads[m.Squad].Post >= 0) return false;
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
            m.SteerX = m.SteerZ = 0;
            m.SteerRun = false;
            m.Stance = m.Posture;
            return true;
        }

        /// <summary>Give the side's man back to his squad. False if it held nobody.</summary>
        public static bool Release(SimState st, Side side)
        {
            int id = HeldBy(st, side);
            if (id < 0) return false;
            var m = st.Men[id];
            m.Held = false;
            m.SteerX = m.SteerZ = 0;
            m.SteerRun = false;
            if (m.Squad >= 0 && m.Squad < st.Squads.Count) st.Squads[m.Squad].OnMe = false;
            // (His squad's mind takes him up where he is: he sets off again in his turn, as any man at rest does.)
            m.Still = false; m.Wait = 0;
            return true;
        }

        /// <summary>
        /// What the player wants of his man now: a way along the ground (sim x and z; any length, 0 to stand where he is),
        /// running or not, and a posture. False if the side holds nobody, or he is dead.
        /// </summary>
        public static bool Steer(SimState st, Side side, double dx, double dz, bool run, Posture stance)
        {
            int id = HeldBy(st, side);
            if (id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            double d = JsMath.Hypot(dx, dz);
            if (double.IsNaN(d) || double.IsInfinity(d) || d < 1e-9) { m.SteerX = m.SteerZ = 0; }
            else { m.SteerX = dx / d; m.SteerZ = dz / d; }
            m.SteerRun = run;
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
            bool swim = st.Water && Water.In(st, m);
            m.Dwell++;
            bool climbing = false;
            if (st.Fieldcraft && m.Vault > 0) { m.Vault--; climbing = true; }

            // How he carries himself: as the player says, but pinned he will not stand, and in the river he is upright.
            var want = m.Stance;
            if (want == Posture.Standing && m.Pin >= Tune.PinDrop) want = Posture.Crouched;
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
            bool rising = st.Gunnery && m.Posture == Posture.Standing && m.Dwell < Gunnery.RiseTicks(m.Before);
            if (going && !climbing && !rising)
            {
                double speed = m.Posture != Posture.Standing ? Tune.Speed(m.Posture)
                             : m.SteerRun ? Tune.SpeedRush : Tune.SpeedWalk;
                speed *= Doctrine.Pace(st, m.Side, sq);
                if (swim) speed = Tune.SpeedWalk * Tune.SwimPace;
                if (st.Slopes && !swim && st.Hills.Count > 0) speed *= Slopes.Pace(st.Hills, m.X, m.Z, ux, uz);
                double step = speed * Tune.Dt;
                double nx = m.X + ux * step, nz = m.Z + uz * step;
                if (st.Fieldcraft && !swim) Fieldcraft.Clear(st, m, ref nx, ref nz, step);
                m.X = Math.Max(-Tune.HalfLength, Math.Min(Tune.HalfLength, nx));
                m.Z = Math.Max(Near(st), Math.Min(Far(st), nz));
            }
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
                slots[i] = new Slot { X = Math.Max(-Tune.HalfLength, Math.Min(Tune.HalfLength, x)), Z = z };
                k++;
            }
        }

        /// <summary>How far toward the near edge of the map, and the far, a held man may go (sim z): the lanes, and a margin.</summary>
        public static double Near(SimState st) => Lowest(st.Lanes) - Tune.HeldMargin;
        public static double Far(SimState st) => Highest(st.Lanes) + Tune.HeldMargin;

        private static double Lowest(double[] a) { double v = double.MaxValue; foreach (var x in a) v = Math.Min(v, x); return v; }
        private static double Highest(double[] a) { double v = double.MinValue; foreach (var x in a) v = Math.Max(v, x); return v; }
    }
}
