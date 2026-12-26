using System;

namespace LanesOfVietnam.Sim
{
    /// <summary>A work being dug in a match (Sim.Digging): what, where, whose, how far along.</summary>
    public sealed class DigWork
    {
        public int Squad, Lane, Cover = -1;
        public Side Side;
        public WorkKind Kind;
        public double X, Z, Length;
        /// <summary>Ticks of work done; and is anyone at it now.</summary>
        public int Done;
        public bool At;
    }

    /// <summary>
    /// Works during a battle (MatchOptions.Works; the owner, 2026-12-22: "building trenches, towers, etc that can be built"):
    /// a squad told to dig in improves the ground it is on.
    ///
    ///   what       from a shell hole, a bank or open ground, a trench; over sandbags short enough, engineers and sappers put
    ///              a roof. The best there is for the place, so it is one order and not a list
    ///   how long   BuildSeconds of a squad's work, half of it for engineers and sappers, and it stops while the squad is on the
    ///              whole pinned or has gone from the place. What was done stays done: told again there, a squad goes on with it
    ///   cost       BuildCp points when a piece of work is begun. The squad is on HOLD while it digs
    ///   computer   digs when the player has: as many works as he has dug in the match, no more, by squads that are holding
    ///              with no enemy known. A match nobody digs in is the one it was
    ///
    /// No random draws.
    /// </summary>
    public static class Digging
    {
        /// <summary>What this squad could dig where it is, or null and why.</summary>
        public static DigWork Offer(SimState st, Squad sq, out string why)
        {
            why = null;
            if (!st.Works || !Squads.AnyAlive(st, sq.Id)) { why = "nobody to dig"; return null; }
            if (sq.Post >= 0) { why = "up on its post"; return null; }
            if (sq.Order == Order.Fallback) { why = "falling back"; return null; }
            if (st.Water && Water.Wet(st, sq.Lane, sq.AnchorX)) { why = "in the river"; return null; }
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                if (d.Side != sq.Side || d.Lane != sq.Lane || Math.Abs(d.X - sq.AnchorX) > Reach(d.Length) || Belts.Is(d.Kind) || Towers.Is(d.Kind)) continue;
                if (d.Kind != WorkKind.Position && (d.Squad == sq.Id || !Building.Crewed(st, d))) return d;
                why = "being built already"; return null;
            }
            bool sapper = Sapper(sq);
            // The position it is on, or in the open the ground at its feet.
            Cover on = null;
            double near = double.PositiveInfinity;
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                double d = Math.Abs(c.X - sq.AnchorX);
                if (Math.Abs(c.Z - st.Lanes[sq.Lane]) > 4.5 || d > Reach(c.Length) || d >= near) continue;
                on = c; near = d;
            }
            if (on != null)
            {
                var at = new WorkSite { Lane = sq.Lane, Cover = on.Id, X = on.X, Z = on.Z, Length = on.Length, Is = on.Kind };
                var kind = Works.Blocked(at, WorkKind.Trench) == null ? WorkKind.Trench : sapper && Works.Blocked(at, WorkKind.Bunker) == null ? WorkKind.Bunker : WorkKind.None;
                if (kind == WorkKind.None) { why = "dug in already"; return null; }
                return new DigWork { Squad = sq.Id, Side = sq.Side, Lane = sq.Lane, Cover = on.Id, Kind = kind, X = on.X, Z = on.Z, Length = on.Length };
            }
            var w = new Work { Side = sq.Side, Kind = WorkKind.Trench, Lane = sq.Lane, X = sq.AnchorX, Length = Tune.DigLength };
            if (!Works.Open(st, w)) { why = "no room here"; return null; }
            return new DigWork { Squad = sq.Id, Side = sq.Side, Lane = sq.Lane, Kind = w.Kind, X = w.X, Z = st.Lanes[sq.Lane], Length = w.Length };
        }

        /// <summary>How far from a place's middle a squad is at it.</summary>
        public static double Reach(double length) => length * 0.5 + Tune.DigReach;

        public static bool Sapper(Squad sq) => sq.Card == "us-engineer" || sq.Card == "vc-sapper";

        /// <summary>Ticks of work the whole of it takes a squad that is not engineers or sappers.</summary>
        public static int Whole(WorkKind kind) => (int)(Tune.BuildSeconds[(int)kind] * Tune.TickHz);

        /// <summary>Points it costs this squad to dig where it is: nothing where the work is begun already.</summary>
        public static double Cost(SimState st, DigWork d) => st.Digs.Contains(d) ? 0 : Tune.BuildCp[(int)d.Kind];

        /// <summary>A squad is told to dig in where it is. True if it begins (or goes on).</summary>
        public static bool Begin(SimState st, Side side, int squad)
        {
            if (squad < 0 || squad >= st.Squads.Count || st.Squads[squad].Side != side) return false;
            var sq = st.Squads[squad];
            var d = Offer(st, sq, out _);
            if (d == null) return false;
            double cost = Cost(st, d);
            if (st.Cp[(int)side] < cost) return false;
            // (The computer's digs while its plan has it holding, under no order of its own.)
            if (side == st.Player && !Match.OrderSquad(st, squad, Order.Hold)) return false;
            st.Cp[(int)side] -= cost;
            if (cost > 0) st.Digs.Add(d);
            d.Squad = squad;
            st.Events.Add(new SimEvent { Kind = EventKind.WorkBegun, Tick = st.Tick, Side = side, Id = d.Cover, Target = squad, X = d.X, Z = d.Z, Rounds = (int)d.Kind });
            return true;
        }

        public static void Tick(SimState st, Rng rng)
        {
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                var sq = st.Squads[d.Squad];
                d.At = false;
                if (sq.PlayerOrder.HasValue && sq.PlayerOrder != Order.Hold || sq.Order == Order.Fallback) continue;
                if (sq.Lane != d.Lane || Math.Abs(sq.AnchorX - d.X) > Reach(d.Length)) continue;
                // (Sent to build it: the work goes on once half of them are there.)
                if (sq.Job != null && (sq.Job != d || !Building.There(st, sq, d))) continue;
                // Under fire, the work stops (as a bridge's: Water.Tick).
                double pin = 0;
                int n = 0;
                for (int k = 0; k < st.Men.Count; k++)
                {
                    var m = st.Men[k];
                    if (!m.Alive || m.Squad != sq.Id) continue;
                    pin += m.Pin; n++;
                }
                if (n == 0 || pin / n >= Tune.PinDrop) continue;
                d.At = true;
                d.Done += Sapper(sq) ? 2 : 1;
                if (d.Done < Whole(d.Kind)) continue;
                st.Digs.RemoveAt(i--);
                Building.Done(st, d);
                if (Towers.Is(d.Kind))
                {
                    var post = Towers.Put(st, d.Side, d.Lane, d.X);
                    if (post == null) continue;
                    Towers.Man(st, sq, post);
                    Heart(st, d.Side);
                    continue;
                }
                if (Belts.Is(d.Kind))
                {
                    if (Belts.Put(st, d.Kind, d.Side, d.Lane, d.X, rng) == null) continue;
                    st.Events.Add(new SimEvent { Kind = EventKind.WorkBuilt, Tick = st.Tick, Side = d.Side, Id = -1, X = d.X, Z = d.Z, Rounds = (int)d.Kind });
                    Heart(st, d.Side);
                    continue;
                }
                if (d.Cover >= 0 && !st.Cover[d.Cover].Wrecked && Works.Blocked(new WorkSite { Cover = d.Cover, Length = d.Length, Is = st.Cover[d.Cover].Kind }, d.Kind) != null) continue;
                // (Something may have been built or blown there since it was begun.)
                if (d.Cover < 0 && !Works.Open(st, new Work { Lane = d.Lane, X = d.X, Length = d.Length })) continue;
                if (d.Cover >= 0 && st.Cover[d.Cover].Wrecked) { st.Cover[d.Cover].Wrecked = false; st.Cover[d.Cover].RangedIn = 0; }
                Works.Put(st, new WorkSite { Lane = d.Lane, Cover = d.Cover, X = d.X, Z = d.Z, Length = d.Length }, d.Kind, d.Side, d.Length);
                Heart(st, d.Side);
            }
            if (st.Player.HasValue && st.Tick % Tune.TickHz == 0) Computer(st, Combat.Other(st.Player.Value));
        }

        /// <summary>A side takes heart from what it has just put up: WorkHeart of its will back, for the first WorkHeartMost of a match.</summary>
        private static void Heart(SimState st, Side side)
        {
            if (++st.Dug[(int)side] <= Tune.WorkHeartMost) st.Morale[(int)side] = Math.Min(1, st.Morale[(int)side] + Tune.WorkHeart);
        }

        /// <summary>The computer's side: a squad holding, no enemy known to it, digs in, while the player has dug more.</summary>
        private static void Computer(SimState st, Side side)
        {
            int his = st.Dug[(int)Combat.Other(side)], own = st.Dug[(int)side];
            for (int i = 0; i < st.Digs.Count; i++) if (st.Digs[i].Side == side) own++;
            if (own >= his) return;
            for (int i = 0; i < st.Squads.Count; i++)
            {
                var sq = st.Squads[i];
                if (sq.Side != side || sq.Order != Order.Hold || sq.Threat >= 0 || !Squads.AnyAlive(st, sq.Id)) continue;
                if (Begin(st, side, sq.Id)) return;
            }
        }
    }
}
