using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>A squad on its way in by helicopter (MatchOptions.AirCav): the call it rides, what it is, and how long it has been held off a hot LZ.</summary>
    public sealed class Lift
    {
        /// <summary>The id of the Area that is its helicopter on the way (Call = Inbound.Lift).</summary>
        public int Area;
        public Side Side;
        public int Lane;
        /// <summary>The card it was raised with (null: the squad the side raises next by itself).</summary>
        public string Card;
        /// <summary>Ticks it has been held off the LZ while it was hot, all told.</summary>
        public int Held;
    }

    /// <summary>
    /// Part 2 rule (MatchOptions.AirCav, with Inbound; Day 6 of PLAN §12.80): the 1st Cavalry comes in by air.
    ///
    /// At X-Ray every man of the 7th Cavalry came in by Huey, eight at a time, into a clearing the North Vietnamese
    /// could see and soon could shoot into. On a map with a landing zone (MapDef.Lz: LZ X-Ray) a squad the Americans
    /// raise after the opening does not walk on from their end:
    ///
    ///   the lift     it is a call on the radio, as the guns are: the helicopter is LiftWait on its way, and the squad
    ///                is not on the ground (nobody sees it, nobody can hit it) until it is in. Then it jumps off at the
    ///                LZ, in its lane, all at once rather than in file
    ///   shot at      coming in low and slow over the clearing it is the medevac's helicopter (MatchOptions.Shootdown):
    ///                the enemy's rocket men in reach fire, and one may hit. Brought down, it comes down short of the LZ
    ///                with the squad aboard: the men are where it falls, and its burst falls on them. Hit and limping
    ///                home (Airframe), it takes them back, and they come in again on the next lift
    ///   a hot LZ     with an enemy within HotLz of where it would land, the lift still on its way holds off (its wait
    ///                does not run down) until the LZ is quiet or it has held LiftHoldMax, when it comes in anyway. A
    ///                LzHot event says so, once a lift
    ///
    /// The opening's squads are the first lift, already landed. The squad's draws (its men, as a squad walking on draws
    /// them) come from a stream of its own (a fork: no other stream moves). Its state is hashed only when the rule is
    /// on, and it is on only on a map with an LZ: everywhere else nothing changes, to the bit.
    /// </summary>
    public static class AirCav
    {
        /// <summary>Does a squad of side come in by air?</summary>
        public static bool Flies(SimState st, Side side) => st.AirCav && side == Side.Us;

        /// <summary>The squad (card, or the side's own choice when null) is called in by helicopter to lane's LZ.</summary>
        public static void Call(SimState st, Side side, int lane, string card)
        {
            var a = new Area { Kind = AreaKind.Relief, X = st.LzX, Z = st.Lanes[lane], Radius = 0, Ticks = 1, Call = Inbound.Lift };
            Deck.Push(st, side, a);
            st.Lifts.Add(new Lift { Area = a.Id, Side = side, Lane = lane, Card = card });
        }

        /// <summary>The lift of area a, or null.</summary>
        public static Lift Of(SimState st, Area a)
        {
            foreach (var l in st.Lifts) if (l.Area == a.Id) return l;
            return null;
        }

        /// <summary>How many men a side has on its way in: they count against the cap on a side's men as men on the ground do.</summary>
        public static int Aboard(SimState st, Side side)
        {
            int n = 0;
            foreach (var l in st.Lifts)
                if (l.Side == side) n += (l.Card != null ? Arms.For(l.Card)?.Men.Length : null) ?? Tune.SquadMax;
            return n;
        }

        /// <summary>Is there an enemy of side within HotLz of where its lift would land (x, z)?</summary>
        public static bool Hot(SimState st, Side side, double x, double z)
        {
            foreach (var m in st.Men)
                if (m.Alive && m.Side != side && JsMath.Hypot(m.X - x, m.Z - z) <= Tune.HotLz) return true;
            return false;
        }

        /// <summary>
        /// A tick of lift a's wait (Inbound.Wait): true if it holds off a hot LZ this tick (its wait does not run down).
        /// It holds only while it is still further out than the rockets' reach of it, and never more than LiftHoldMax.
        /// </summary>
        public static bool Hold(SimState st, Area a)
        {
            var l = Of(st, a);
            if (l == null || a.Wait <= Tune.ShootdownAt + 1 || l.Held >= Tune.LiftHoldMax) return false;
            if (!Hot(st, a.Side, a.X, a.Z)) return false;
            if (l.Held == 0)
                st.Events.Add(new SimEvent { Kind = EventKind.LzHot, Tick = st.Tick, Side = a.Side, Id = a.Id, X = a.X, Z = a.Z, Amount = Tune.LiftHoldMax });
            l.Held++;
            return true;
        }

        /// <summary>Lift a is in (at its X: the LZ, or where it came down): the squad aboard is on the ground there. Returns it.</summary>
        public static Squad Land(SimState st, Area a)
        {
            var l = Of(st, a);
            if (l == null) return null;
            st.Lifts.Remove(l);
            // Off it, the lead man the furthest forward: a squad off a helicopter is in a knot, not a file.
            var sq = Match.SpawnSquad(st, a.Side, l.Lane, a.X + Combat.Advance(st, a.Side) * Tune.LiftSpread, st.LiftRng, card: l.Card);
            if (st.Vantage && st.Arms) Vantage.Answer(st, sq);
            return sq;
        }

        /// <summary>Lift a limped home with its squad aboard: it is called again, the squad still to come.</summary>
        public static void Again(SimState st, Area a)
        {
            var l = Of(st, a);
            if (l == null) return;
            st.Lifts.Remove(l);
            Call(st, a.Side, l.Lane, l.Card);
        }

        /// <summary>For the hash: a card's name as a number.</summary>
        public static int CardHash(string card)
        {
            if (card == null) return -1;
            int h = 17;
            foreach (char c in card) h = unchecked(h * 31 + c);
            return h;
        }
    }
}
