using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// A watchtower put up in a battle (MatchOptions.Works with Vantage; the owner, 2026-12-22: "building trenches, towers, etc
    /// that can be built"). A post like the firebase's own (Sim.Vantage), of lashed timber and half as high:
    ///
    ///   where     beside a lane, on the side's own half, clear of any other tower: one to a lane, TowerMost to a side
    ///   who       the squad that built it goes up it, if it is one a post takes (Vantage.Cards) and nobody has; told to
    ///             advance or fall back it comes down, and a squad can be sent up in its place as to any post
    ///             (and comes down of itself, told nothing since, when its side has gone TowerPast on and nobody of the enemy
    ///             has been within TowerSight of it for TowerQuiet: a squad left behind by its own attack goes on with it)
    ///   falls     as the firebase's does (Destruction), but it starts at TowerBuiltStrength: a rocket or two
    ///
    /// No random draws of its own. With none built the match is what it was to the bit.
    /// </summary>
    public static class Towers
    {
        public static bool Is(WorkKind k) => k == WorkKind.Tower;

        /// <summary>Where one stands for a place along a lane: behind it, as the lens sees it, clear of the walls its positions have.</summary>
        public static double Z(SimState st, int lane) => st.Lanes[lane] - Tune.TowerBeside;

        /// <summary>Why one cannot stand at x beside this lane, or null if it can. (The river, the enemy and the side's front are Building.Place's.)</summary>
        public static string Blocked(SimState st, Side side, int lane, double x)
        {
            if (!st.Vantage) return "nothing to build";
            if (Math.Abs(x) > st.HalfLength - 3) return "no room here";
            if (x * Combat.Advance(st, side) > 0) return "only on your own half";
            double z = Z(st, lane);
            int own = 0;
            for (int i = 0; i < st.Posts.Count; i++)
            {
                var p = st.Posts[i];
                if (Math.Abs(p.X - x) < Tune.TowerApart && Math.Abs(p.Z - z) < Tune.TowerApart) return p.Fallen ? "a wreck is in the way" : "a tower there already";
                if (!p.Built || p.Fallen || p.Side != side) continue;
                if (p.Lane == lane) return "one tower to a lane";
                own++;
            }
            for (int i = 0; i < st.Digs.Count; i++)
                if (Is(st.Digs[i].Kind) && st.Digs[i].Side == side && st.Digs[i].Lane != lane) own++;
            return own >= Tune.TowerMost ? "two towers at most" : null;
        }

        /// <summary>It stands: before a match (a campaign's) or finished in it (Digging). Null if it cannot.</summary>
        public static Post Put(SimState st, Side side, int lane, double x)
        {
            if (lane < 0 || lane >= st.Lanes.Length || Blocked(st, side, lane, x) != null) return null;
            double z = Z(st, lane);
            var p = new Post { Id = st.Posts.Count, Name = "TOWER", Side = side, X = x, Z = z, Height = Tune.TowerHeight, FootX = x, FootZ = z + 0.4, Lane = lane, Strength = Tune.TowerBuiltStrength, Built = true };
            st.Posts.Add(p);
            st.Events.Add(new SimEvent { Kind = EventKind.WorkBuilt, Tick = st.Tick, Side = side, Id = -1, X = x, Z = z, Rounds = (int)WorkKind.Tower });
            return p;
        }

        /// <summary>The squad that built it goes up it, if it can be posted.</summary>
        internal static void Man(SimState st, Squad sq, Post p)
        {
            if (Vantage.Blocked(st, sq.Side, sq.Card, p.Id) != null) return;
            Vantage.Send(st, sq, p.Id);
            // (Whatever it was told before: ADVANCE from here on brings it down again.)
            sq.PlayerOrder = Order.Hold;
            p.Crew = sq.Id; p.Quiet = 0;
        }

        /// <summary>Has the fight gone on past this tower: its side well ahead of it, and no enemy in its reach for a while?</summary>
        internal static bool Past(SimState st, Squad sq, Post p)
        {
            double dir = Combat.Advance(st, sq.Side);
            bool ahead = false, near = false;
            for (int i = 0; i < st.Men.Count && !near; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Squad == sq.Id) continue;
                if (m.Side != sq.Side) near = Math.Abs(m.X - p.X) < Tune.TowerSight;
                else if ((m.X - p.X) * dir > Tune.TowerPast) ahead = true;
            }
            p.Quiet = ahead && !near ? p.Quiet + 1 : 0;
            return p.Quiet >= Tune.TowerQuiet * Tune.TickHz;
        }
    }
}
