using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>A belt across a lane: barbed wire, or punji stakes in the grass (MatchOptions.Works, Sim.Belts).</summary>
    public sealed class Belt
    {
        public int Id, Lane;
        public WorkKind Kind;
        public Side Side;
        /// <summary>Its middle: where along the map, and the lane's line.</summary>
        public double X, Z;
        /// <summary>Men it has caught: man-ticks spent in the wire, or men who have walked onto the stakes. It is open at WireTicks, or PunjiMen.</summary>
        public int Worn;
        /// <summary>Cut, trodden flat or blown: nobody is held by it any more.</summary>
        public bool Open;
        /// <summary>Who has walked onto the stakes (men's ids): each does it once.</summary>
        public readonly List<int> Trod = new List<int>();
    }

    /// <summary>
    /// Belts (Part 2, the rule Works): what a side lays in front of a position to hold the enemy up under its fire. Wire,
    /// either side's, and punji stakes, the VC's.
    ///
    ///   where      across the lane a few paces in front of a position on the side's own half, or in the middle of a gap.
    ///              Not where the next position is too near for it
    ///   wire       an enemy in it goes at WirePace of his pace. It is cut when his side has spent WireSeconds of one
    ///              man's time in it: about a squad's crossing. A shell, a mortar bomb, a rocket or a charge near it opens
    ///              it, and so does a carrier
    ///   stakes     an enemy who walks onto them falls one time in PunjiKill's odds, and if he does not goes to ground
    ///              for a moment. Trodden flat after PunjiMen
    ///   its own    side knows the way through, and is not held
    ///
    /// It is not cover: nobody shelters behind it, no squad weighs it, and it steadies nobody (Works.Steady). Its draws come
    /// from a stream of its own, there only when a belt is. With none laid the match is what it was to the bit.
    /// </summary>
    public static class Belts
    {
        public static bool Is(WorkKind k) => k == WorkKind.Wire || k == WorkKind.Punji;

        /// <summary>Where a belt goes before this place (Works.Sites), or null if there is no room for one on the side's half.</summary>
        public static double? Before(IReadOnlyList<Cover> cover, double[] lanes, double usSign, Side side, WorkSite at)
        {
            if (at == null) return null;
            if (at.Cover < 0) return at.X;
            double dir = (side == Side.Us ? 1 : -1) * usSign, edge = at.X * dir + at.Length * 0.5, next = 0;
            for (int i = 0; i < cover.Count; i++)
            {
                var c = cover[i];
                if (c.Id == at.Cover || Math.Abs(c.Z - lanes[at.Lane]) > 4.5 || c.X * dir <= at.X * dir) continue;
                next = Math.Min(next, c.X * dir - c.Length * 0.5);
            }
            double room = next - edge;
            return room < Tune.BeltRoom ? (double?)null : (edge + Math.Min(Tune.BeltAhead, room * 0.5)) * dir;
        }

        /// <summary>It is laid, before a match. Null if it cannot be: a lane there is not, or not the side's half.</summary>
        public static Belt Lay(SimState st, Work w, Rng rng)
        {
            if (!st.Works || w.Ruined || w.Lane < 0 || w.Lane >= st.Lanes.Length) return null;
            if (w.Kind == WorkKind.Punji && w.Side != Side.Vc) return null;
            return w.X * Combat.Advance(st, w.Side) > 0 ? null : Put(st, w.Kind, w.Side, w.Lane, w.X, rng);
        }

        /// <summary>It is laid there, whosever half it is on: before a match (Lay) or in it (Digging). Null if one is there already.</summary>
        internal static Belt Put(SimState st, WorkKind kind, Side side, int lane, double x, Rng rng)
        {
            if (Math.Abs(x) > st.HalfLength) return null;
            for (int i = 0; i < st.Belts.Count; i++) if (st.Belts[i].Lane == lane && !st.Belts[i].Open && Math.Abs(st.Belts[i].X - x) < Tune.WorkNear) return null;
            var b = new Belt { Id = st.Belts.Count, Lane = lane, Kind = kind, Side = side, X = x, Z = st.Lanes[lane] };
            st.Belts.Add(b);
            if (st.BeltRng == null) st.BeltRng = rng.Fork("belts");
            return b;
        }

        private static bool At(Belt b, double x, double z, double more = 0)
            => Math.Abs(x - b.X) <= Tune.BeltDeep + more && Math.Abs(z - b.Z) <= Tune.BeltHalf + more;

        /// <summary>How much of his pace a man has where he stands: 1 clear of the enemy's wire.</summary>
        public static double Pace(SimState st, Man m)
        {
            for (int i = 0; i < st.Belts.Count; i++)
            {
                var b = st.Belts[i];
                if (b.Kind == WorkKind.Wire && !b.Open && b.Side != m.Side && At(b, m.X, m.Z)) return Tune.WirePace;
            }
            return 1;
        }

        /// <summary>Once a tick, the men having moved: who is in the wire, and who has walked onto the stakes.</summary>
        public static void Tick(SimState st)
        {
            for (int i = 0; i < st.Belts.Count; i++)
            {
                var b = st.Belts[i];
                if (b.Open) continue;
                if (st.Armour)
                    foreach (var v in st.Vehicles) if (!v.Destroyed && v.Side != b.Side && At(b, v.X, v.Z, Tune.HullHalfLength)) { Opened(st, b, v.Side); break; }
                for (int j = 0; j < st.Men.Count && !b.Open; j++)
                {
                    var m = st.Men[j];
                    if (!m.Alive || m.Side == b.Side || !At(b, m.X, m.Z)) continue;
                    if (b.Kind == WorkKind.Wire)
                    {
                        if (++b.Worn >= Tune.WireSeconds * Tune.TickHz) Opened(st, b, m.Side);
                        continue;
                    }
                    if (b.Trod.Contains(m.Id)) continue;
                    b.Trod.Add(m.Id); b.Worn++;
                    if (b.Worn >= Tune.PunjiMen) Opened(st, b, m.Side);
                    if (st.BeltRng.Next() < Tune.PunjiKill) Combat.Kill(st, m);
                    else Combat.ApplyPin(st, m, Tune.PunjiPin);
                }
            }
        }

        /// <summary>A burst on the ground at x, z: a belt within reach of it (metres) is open.</summary>
        public static void Burst(SimState st, double x, double z, double reach, Side by)
        {
            for (int i = 0; i < st.Belts.Count; i++)
                if (!st.Belts[i].Open && At(st.Belts[i], x, z, reach)) Opened(st, st.Belts[i], by);
        }

        private static void Opened(SimState st, Belt b, Side by)
        {
            b.Open = true;
            st.Events.Add(new SimEvent { Kind = EventKind.BeltOpened, Tick = st.Tick, Side = by, Id = b.Id, X = b.X, Z = b.Z, Rounds = (int)b.Kind });
        }
    }
}
