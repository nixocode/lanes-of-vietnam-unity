using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Stones, PLAN §12.207): the man the player walks throws a stone, and they go by what they hear.
    /// The owner, 2026-12-25: "soldiers need to be radius aware especially of noise, so we can make sneaking a tactic". Hearing
    /// (§12.200) made a noise a thing to be careful of; this makes it a thing to use.
    ///
    ///   thrown       where the crosshair is, no further than StoneReach; it makes no sound till it comes down
    ///   heard        by every enemy squad with a man within StoneHeard of it (less over a bank, and with fire close by) that does
    ///                not have him in sight. With no fight on its hands all of it looks round at it for StoneTurn; then a man of it
    ///                does, or half of it if it came down close, till it has forgotten it; and it sends one to see, as it does after
    ///                the man himself (Hearing.Send). A shot at them, and they have no more eyes for it
    ///   once         a second that the same squad hears within StoneWise: it knows what that is, and looks where it came from
    ///
    /// With his squad round him it turns their heads and nobody goes. In a fight one man looks up, for one close by, as at any
    /// noise. Only the man the player walks throws them, so with nobody taken the match is what it was to the bit. No random
    /// draws.
    /// </summary>
    public static class Stones
    {
        /// <summary>He throws one at (x, z). False if he cannot: just thrown one, on a ladder or up on a post, or swimming.</summary>
        public static bool Throw(SimState st, Side side, double x, double z)
        {
            int id = Possess.HeldBy(st, side);
            if (!st.Stones || id < 0 || !st.Men[id].Alive) return false;
            var m = st.Men[id];
            if (st.Tick - st.StoneOf[(int)side].At < Tune.StoneGap || m.Climb != 0 || m.High > 0 || (st.Water && Water.In(st, m))) return false;
            if (double.IsNaN(x) || double.IsNaN(z) || double.IsInfinity(x) || double.IsInfinity(z)) return false;
            double dx = x - m.X, dz = z - m.Z, d = JsMath.Hypot(dx, dz);
            if (d < 1e-6) return false;
            if (d > Tune.StoneReach) { x = m.X + dx / d * Tune.StoneReach; z = m.Z + dz / d * Tune.StoneReach; }
            st.StoneOf[(int)side] = new Stone { By = id, At = st.Tick, FromX = m.X, FromZ = m.Z, X = x, Z = z };
            // (The hand that throws it holds up neither his rifle nor a grenade.)
            m.Cooldown = Math.Max(m.Cooldown, Tune.StoneBusy); m.FragCooldown = Math.Max(m.FragCooldown, Tune.StoneBusy);
            st.Events.Add(new SimEvent { Kind = EventKind.StoneThrown, Tick = st.Tick, Side = side, Id = id, X = x, Z = z });
            return true;
        }

        /// <summary>
        /// Shot at, the squad looks at the last one no longer, and is less drawn by it than by the shot. (Nothing else has a man
        /// look at anything for longer than LookOn.)
        /// </summary>
        internal static void Over(SimState st, Squad sa, List<Man> men)
        {
            sa.Lure = Math.Min(sa.Lure, Tune.WaryAt * 0.5);
            for (int i = 0; i < men.Count; i++)
                if (men[i].LookUntil > st.Tick + Tune.LookOn) men[i].LookUntil = st.Tick;
        }

        /// <summary>The stones that come down this tick, before the squads look about them (Hearing.Look).</summary>
        internal static void Land(SimState st, List<List<Man>> rosters)
        {
            for (int s = 0; s < 2; s++)
            {
                var stone = st.StoneOf[s];
                if (stone.Down || st.Tick - stone.At < Tune.StoneFlies) continue;
                stone.Down = true;
                var by = st.Men[stone.By];
                for (int a = 0; a < st.Squads.Count; a++)
                {
                    var sa = st.Squads[a];
                    if (sa.Side == by.Side || rosters[a].Count == 0) continue;
                    double loud = Hearing.Loud(st, sa, rosters[a], stone.X, stone.Z, Tune.StoneHeard);
                    if (loud <= 0) continue;
                    stone.Heard++;
                    // (It has him, or his squad with him in it: it is not to be fooled.)
                    if (by.Lone ? Hearing.Knows(st, sa) : Senses.Knows(st, sa, by.Squad)) continue;
                    bool wise = st.Tick - sa.StoneAt <= Tune.StoneWise;
                    sa.StoneAt = st.Tick;
                    double much = Tune.StoneFar + (Tune.StoneNear - Tune.StoneFar) * loud, x = wise ? stone.FromX : stone.X, z = wise ? stone.FromZ : stone.Z;
                    if (wise) { sa.Lure = 0; Hearing.Heed(sa, by.Lone, much, Tune.HeedHeard, x, z); }
                    else { sa.Lure = much; sa.LureX = x; sa.LureZ = z; }
                    if (sa.ThreatSeen && Senses.InContact(sa)) continue;
                    foreach (var m in rosters[a])
                        if (Hearing.Free(st, m)) { m.LookX = x; m.LookZ = z; m.LookUntil = st.Tick + Tune.StoneTurn; }
                }
                st.StoneOf[s] = stone;
                st.Events.Add(new SimEvent { Kind = EventKind.StoneLands, Tick = st.Tick, Side = by.Side, Id = by.Id, Rounds = stone.Heard, X = stone.X, Z = stone.Z });
            }
        }
    }
}
