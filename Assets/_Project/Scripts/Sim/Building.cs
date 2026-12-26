using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>Where something would go if it were built (Building.Place): the place itself, not the point asked about.</summary>
    public struct BuildSite
    {
        public WorkKind Kind;
        public int Lane, Cover;
        public double X, Z, Length;
        /// <summary>Why it cannot go there, or null if it can.</summary>
        public string Why;
        /// <summary>The same thing begun there already and left: a squad sent goes on with it, for nothing.</summary>
        public DigWork Begun;
    }

    /// <summary>
    /// Works in a battle, wherever the player points (MatchOptions.Works; the owner, 2026-12-25: "make a NICE UI that previews
    /// the build and where you can cant build, then the soldiers build it fast"). Digging has a squad improve the ground it is
    /// on; here what is built and where is chosen, and a squad is sent to do it.
    ///
    ///   where    any lane, on the side's own half or as far as BuildAhead past its foremost squad there. Not in a river, not
    ///            where something as good stands, and not with an enemy in sight within BuildClear
    ///   fits     the place is found from the point: over the position under it, or in the open ground round it, moved along
    ///            and made shorter to fit between what stands either side
    ///   who      the squad asked for, if it is free and in the lane; else the nearest that is, engineers and sappers from
    ///            further off. It runs there, does it in BuildSeconds (Digging.Tick) and has the order it had before
    ///   ends     any order to the squad, or its breaking, and it leaves the work. What is done stays done
    ///
    /// No random draws. With nothing ordered built the match is what it was to the bit.
    /// </summary>
    public static class Building
    {
        /// <summary>What a side can build, as the menu has them.</summary>
        public static readonly WorkKind[] ForUs = { WorkKind.Position, WorkKind.Trench, WorkKind.Bunker, WorkKind.Wire, WorkKind.Tower },
                                          ForVc = { WorkKind.Position, WorkKind.Trench, WorkKind.Bunker, WorkKind.Wire, WorkKind.Punji, WorkKind.Tower };
        public static WorkKind[] For(Side side) => side == Side.Us ? ForUs : ForVc;

        /// <summary>Where this would go, pointed at x in a lane, and why it cannot if it cannot. Nothing is made: the view asks this along a whole lane.</summary>
        public static BuildSite Place(SimState st, Side side, WorkKind kind, int lane, double x)
        {
            var at = new BuildSite { Kind = kind, Lane = lane, Cover = -1, X = x };
            if (!st.Works || kind == WorkKind.None || lane < 0 || lane >= st.Lanes.Length || kind == WorkKind.Punji && side != Side.Vc) { at.Why = "nothing to build"; return at; }
            at.Z = st.Lanes[lane];
            bool belt = Belts.Is(kind);
            at.Length = belt ? 2 * Tune.BeltDeep : Tune.DigLength;

            // What it would go over, or between what. (A tower stands beside the lane, whatever is on it.)
            double left = 0, right = 0;
            bool tower = Towers.Is(kind);
            var on = tower ? null : Round(st, at.Z, x, out left, out right);
            if (tower)
            {
                at.Length = Tune.BuildLeast; at.Z = Towers.Z(st, lane);
                at.Why = Towers.Blocked(st, side, lane, x);
            }
            else if (belt)
            {
                // (Pointed at a position: in front of it, on the enemy's side.)
                double dir = Combat.Advance(st, side);
                for (int hop = 0; on != null && hop < 4; hop++)
                {
                    double edge = on.X + dir * (on.Length * 0.5 + 0.01);
                    on = Round(st, at.Z, edge, out left, out right);
                    x = edge + dir * Tune.BeltAhead;
                }
                if (on != null || right - left < Tune.BeltRoom + 0.1) { at.Why = "no room here"; return at; }
                at.X = Math.Max(left + Tune.BeltDeep + 0.05, Math.Min(right - Tune.BeltDeep - 0.05, x));
            }
            else if (on != null)
            {
                at.Cover = on.Id; at.X = on.X; at.Z = on.Z; at.Length = on.Length;
                // (Wrecked by a bomb, it is a hole in the ground.)
                at.Why = Works.Blocked(new WorkSite { Lane = lane, Cover = on.Id, X = on.X, Z = on.Z, Length = on.Length, Is = on.Wrecked ? CoverKind.Crater : on.Kind }, kind);
            }
            else
            {
                double room = right - left - 0.4;
                at.Length = Math.Min(Tune.DigLength, room);
                at.X = Math.Max(left + 0.2 + at.Length * 0.5, Math.Min(right - 0.2 - at.Length * 0.5, x));
                if (kind == WorkKind.Bunker) at.Why = "a bunker goes over a position";
                else if (room < Tune.BuildLeast) { at.Length = Tune.BuildLeast; at.X = x; at.Why = "no room here"; }
            }
            if (at.Why != null) return at;

            // What is there or being made there already.
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                if (tower != Towers.Is(d.Kind)) continue;
                if (tower && d.Side == side && d.Lane == lane && Math.Abs(d.X - x) >= at.Length) { at.Why = "one tower to a lane"; return at; }
                if (d.Side != side || d.Lane != lane || Math.Abs(d.X - at.X) >= (d.Length + at.Length) * 0.5) continue;
                if (d.Kind != kind || d.At || Crewed(st, d)) { at.Why = "being built already"; return at; }
                at.Begun = d; at.X = d.X; at.Z = d.Z; at.Length = d.Length; at.Cover = d.Cover;
            }
            for (int i = 0; i < st.Belts.Count && !tower; i++)
            {
                var b = st.Belts[i];
                if (b.Open || b.Lane != lane || Math.Abs(b.X - at.X) >= at.Length * 0.5 + Tune.BeltDeep) continue;
                // (The enemy's stakes are not to be found this way.)
                if (b.Side != side && b.Kind == WorkKind.Punji && b.Worn == 0) continue;
                at.Why = b.Kind == WorkKind.Wire ? "wire there already" : "stakes there already"; return at;
            }
            if (st.Water)
                for (int i = 0; i < st.Fords.Count; i++)
                    if (st.Fords[i].Lane == lane && at.X + at.Length * 0.5 > st.Fords[i].X0 && at.X - at.Length * 0.5 < st.Fords[i].X1) { at.Why = "in the river"; return at; }
            double way = Combat.Advance(st, side);
            if (at.X * way > 0 && at.X * way > Front(st, side, lane, way) + Tune.BuildAhead) { at.Why = "past your men"; return at; }
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (m.Alive && m.Side != side && m.Seen && Math.Abs(m.X - at.X) < Tune.BuildClear && Math.Abs(m.Z - at.Z) <= 4.5) { at.Why = "the enemy is too close"; return at; }
            }
            return at;
        }

        /// <summary>The position a point of a lane is on, or null, and the ends of the open ground round it: what stands to its left and right.</summary>
        private static Cover Round(SimState st, double laneZ, double x, out double left, out double right)
        {
            left = -st.HalfLength; right = st.HalfLength;
            Cover on = null;
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (Math.Abs(c.Z - laneZ) > 4.5) continue;
                double half = c.Length * 0.5;
                if (Math.Abs(c.X - x) <= half) { if (on == null || Math.Abs(c.X - x) < Math.Abs(on.X - x)) on = c; }
                else if (c.X < x) left = Math.Max(left, c.X + half);
                else right = Math.Min(right, c.X - half);
            }
            return on;
        }

        /// <summary>How far on its foremost squad in a lane is, along its way; its own end if it has none there.</summary>
        private static double Front(SimState st, Side side, int lane, double way)
        {
            double on = -st.HalfLength;
            for (int i = 0; i < st.Squads.Count; i++)
            {
                var sq = st.Squads[i];
                if (sq.Side == side && sq.Lane == lane && sq.Order != Sim.Order.Fallback && sq.AnchorX * way > on && Squads.AnyAlive(st, sq.Id)) on = sq.AnchorX * way;
            }
            return on;
        }

        internal static bool Crewed(SimState st, DigWork d) => st.Squads[d.Squad].Job == d && Squads.AnyAlive(st, d.Squad);

        /// <summary>Who would be sent: the squad asked for if it can go, else the nearest that can; -1 if nobody can. How far off it is (m).</summary>
        public static int Crew(SimState st, Side side, in BuildSite at, int asked, out double away)
        {
            int best = -1;
            double near = double.PositiveInfinity;
            away = 0;
            for (int i = 0; i < st.Squads.Count; i++)
            {
                var sq = st.Squads[i];
                if (sq.Side != side || sq.Lane != at.Lane || !Free(st, sq)) continue;
                double d = Math.Abs(sq.AnchorX - at.X);
                if (d > Tune.BuildSend || River(st, at.Lane, sq.AnchorX, at.X)) continue;
                double as_ = i == asked ? -1 : Digging.Sapper(sq) ? d * 0.5 : d;
                if (as_ < near) { near = as_; best = i; away = d; }
            }
            return best;
        }

        private static bool Free(SimState st, Squad sq)
        {
            if (sq.Post >= 0 || sq.Order == Sim.Order.Fallback || sq.OnMe || sq.Job != null || !Squads.AnyAlive(st, sq.Id)) return false;
            for (int i = 0; i < st.Vehicles.Count; i++) if (st.Vehicles[i].Squad == sq.Id && !st.Vehicles[i].Destroyed) return false;
            if (st.Possess) for (int i = 0; i < st.Men.Count; i++) if (st.Men[i].Held && st.Men[i].Squad == sq.Id) return false;
            return true;
        }

        /// <summary>Is there water between these two along a lane that has to be swum?</summary>
        private static bool River(SimState st, int lane, double a, double b)
        {
            if (!st.Water) return false;
            for (int i = 0; i < st.Fords.Count; i++)
            {
                var f = st.Fords[i];
                if (f.Lane == lane && Math.Max(a, b) > f.X0 && Math.Min(a, b) < f.X1 && Water.Wet(st, lane, (f.X0 + f.X1) * 0.5)) return true;
            }
            return false;
        }

        /// <summary>What it costs there: nothing where it is begun already.</summary>
        public static double Cost(in BuildSite at) => at.Begun != null ? 0 : Tune.BuildCp[(int)at.Kind];

        /// <summary>It is ordered: a squad is sent. False if it cannot be, there is nobody to send, or it cannot be paid for.</summary>
        public static bool Order(SimState st, Side side, WorkKind kind, int lane, double x, int asked = -1)
        {
            // (The mind's squads go where they are told; without it there is only digging in, where they are.)
            if (!st.Mind || !st.Fieldcraft || st.Over || double.IsNaN(x)) return false;
            var at = Place(st, side, kind, lane, x);
            if (at.Why != null) return false;
            int who = Crew(st, side, at, asked, out _);
            double cost = Cost(at);
            if (who < 0 || st.Cp[(int)side] < cost) return false;
            var sq = st.Squads[who];
            var was = sq.PlayerOrder;
            if (!Match.OrderSquad(st, who, Sim.Order.Hold)) return false;
            st.Cp[(int)side] -= cost;
            var d = at.Begun;
            if (d == null) st.Digs.Add(d = new DigWork { Side = side, Lane = lane, Cover = at.Cover, Kind = kind, X = at.X, Z = at.Z, Length = at.Length });
            d.Squad = who;
            sq.Job = d; sq.JobWas = was;
            st.Events.Add(new SimEvent { Kind = EventKind.WorkBegun, Tick = st.Tick, Side = side, Id = d.Cover, Target = who, X = d.X, Z = d.Z, Rounds = (int)kind });
            return true;
        }

        /// <summary>
        /// The squad's tick while it has something to build, in place of its mind's: it runs to the place, and each man has his
        /// spot at it. False if it is not to go on with it (it has broken): the mind has it again.
        /// </summary>
        public static bool Drive(SimState st, Squad sq, IReadOnlyList<Man> live, List<Slot> slots)
        {
            var d = sq.Job;
            if (sq.Order == Sim.Order.Fallback || sq.OnMe) { sq.Job = null; return false; }
            double dir = Combat.Advance(st, sq.Side);
            sq.Men = live.Count;
            sq.Assault = false;
            sq.Gap = Mind.Gap(st, sq, dir);
            double goX = Belts.Is(d.Kind) ? d.X - dir * 1.1 : d.X;
            double dx = goX - sq.AnchorX, dz = st.Lanes[sq.Lane] - sq.AnchorZ, off = JsMath.Hypot(dx, dz);
            sq.Halted = off < 0.6;
            // (A rush, not Way.Run: that is the mind's word for a squad that is beaten and getting out. Sent to build, it was put
            // down as withdrawing, and as regrouping for a while after, and was no use in the fight.)
            sq.Way = sq.Halted ? Way.Hold : Way.Rush;
            if (off > 0.05)
            {
                double step = Math.Min(off, Tune.SpeedRush * Tune.Dt);
                sq.AnchorX += dx / off * step; sq.AnchorZ += dz / off * step;
            }
            slots.Clear();
            int n = live.Count;
            for (int i = 0; i < n; i++)
            {
                double x, z;
                // (At a belt, across the lane behind it; at a position, along it.)
                double k = i - (n - 1) * 0.5;
                if (Belts.Is(d.Kind)) { x = d.X - dir * 1.1; z = d.Z + k * Math.Min(1.3, 2 * Tune.BeltHalf / Math.Max(1, n)); }
                // (At a tower, on the near side of its foot, two deep.)
                else if (Towers.Is(d.Kind)) { x = d.X + (i % 3 - 1) * 1.2; z = d.Z + 1.3 + i / 3 * 1.0; }
                else
                {
                    double gap = Math.Min(1.4, (d.Length - 0.8) / Math.Max(1, n - 1));
                    x = d.X + k * gap; z = d.Z + (gap < 0.9 ? (i % 2 == 0 ? -0.45 : 0.45) : 0);
                }
                // (Each man makes for his spot from where he is. Kept in file behind the anchor, which is leashed to them, a squad
                // of two had its next step a hand's breadth off, less than a man gets going for, and stood there.)
                slots.Add(new Slot { X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, x)), Z = z });
            }
            return true;
        }

        /// <summary>Are half the squad at it?</summary>
        public static bool There(SimState st, Squad sq, DigWork d)
        {
            int all = 0, at = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Squad != sq.Id) continue;
                all++;
                if (Math.Abs(m.X - d.X) <= Digging.Reach(d.Length)) at++;
            }
            return at > 0 && at * 2 >= all;
        }

        /// <summary>It is finished: whoever was sent has the order it had before.</summary>
        internal static void Done(SimState st, DigWork d)
        {
            var sq = st.Squads[d.Squad];
            if (sq.Job != d) return;
            sq.Job = null;
            sq.PlayerOrder = sq.JobWas;
        }
    }
}
