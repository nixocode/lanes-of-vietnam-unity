using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Refuse, PLAN §12.190): a squad come at from its flank refuses it: it bends part of its line
    /// back to face him. The owner, 2026-12-25: "ai is very dumb and doesnt handle flanks at all sometimes".
    ///
    /// Until now a squad counted only the enemy ahead of it in its own lane. One in the next lane level with it, or behind it,
    /// was shot at only by a man with nobody else to shoot at, and nobody turned, stopped or got down for him: the owner's man
    /// stood off the end of a trench and shot along it.
    ///
    ///   who it is    an enemy the squad has found, more than sixty degrees off its front: a man by himself within 35 m, one who
    ///                has fired at it in the last four seconds within 45, or one behind it in its own lane within 25
    ///   who turns    the half of it nearest him, with an enemy in front of it as well; all of it with none. They stay where
    ///                they are, on a knee, and fire at him before anyone. The squad goes no further until he has been gone
    ///                eight seconds. (Not going in, falling back, crossing a river or in a dash for cover; not on the player's
    ///                order to advance; and not "on me", which is where the player is.)
    ///   their cover  turned two seconds, a man has got round to the other side of what he is behind: it covers him from that
    ///                side, though less well than from the front, and the front is his flank now
    ///
    /// The same for both sides. No random draws. Off, the match is what it was to the bit.
    /// </summary>
    public static class Refuse
    {
        /// <summary>Is he turned to his squad's flank?</summary>
        public static bool Turned(Man m) => m.TurnedAt != Senses.Never;

        /// <summary>Has he been turned long enough to have the cover he is in between him and that side?</summary>
        public static bool Settled(SimState st, Man m) => Turned(m) && st.Tick - m.TurnedAt >= Tune.RefuseSettle;

        /// <summary>Does the squad stay where it is for the enemy on its flank?</summary>
        public static bool Holds(SimState st, Squad sq) => st.Refuse && sq.FlankMan >= 0;

        /// <summary>The squad's flank, each tick once it has decided what it is doing: who is on it, and who of it turns to him.</summary>
        internal static void Step(SimState st, Squad sq, IReadOnlyList<Man> live)
        {
            bool may = sq.Post < 0 && !sq.OnMe && sq.Order != Order.Fallback && sq.PlayerOrder != Order.Advance
                       && (sq.Way == Way.March || sq.Way == Way.Hold || sq.Way == Way.Bound || sq.Way == Way.Crawl);
            double dir = Combat.Advance(st, sq.Side);
            if (may && (st.Tick + sq.Id) % Tune.RefuseEvery == 0)
            {
                var on = Flanker(st, sq, live, dir);
                if (on != null) { sq.FlankSeen = st.Tick; sq.FlankMan = on.Id; sq.FlankX = on.X; sq.FlankZ = on.Z; }
            }
            if (sq.FlankMan < 0) return;
            if (!may || st.Tick - sq.FlankSeen > Tune.RefuseHold)
            {
                sq.FlankMan = -1;
                for (int i = 0; i < live.Count; i++) live[i].TurnedAt = Senses.Never;
                return;
            }
            // How many: all of it, or with an enemy in front as well the nearer half; those turned already first.
            int able = 0, turned = 0;
            for (int i = 0; i < live.Count; i++)
            {
                if (live[i].Held || live[i].Lone) { live[i].TurnedAt = Senses.Never; continue; }
                able++;
                if (Turned(live[i])) turned++;
            }
            int want = InFront(st, sq, dir) ? Math.Max(1, able / 2) : able;
            bool first = turned == 0;
            for (; turned < want; turned++) Pick(sq, live, false).TurnedAt = st.Tick;
            for (; turned > want; turned--) Pick(sq, live, true).TurnedAt = Senses.Never;
            for (int i = 0; i < live.Count; i++)
                if (Turned(live[i])) { live[i].LookX = sq.FlankX; live[i].LookZ = sq.FlankZ; live[i].LookUntil = st.Tick + Tune.LookOn; }
            if (!first || turned == 0) return;
            sq.Thought = $"TURNED TO ITS FLANK · {turned} of its men, the enemy {JsMath.Hypot(sq.FlankX - sq.AnchorX, sq.FlankZ - sq.AnchorZ):F0} m off";
            st.Events.Add(new SimEvent { Kind = EventKind.FlankFaced, Tick = st.Tick, Side = sq.Side, Id = sq.Id, Target = sq.FlankMan, Rounds = turned, X = sq.FlankX, Z = sq.FlankZ });
        }

        /// <summary>The nearest man to the flank who is not turned, or the furthest from it who is.</summary>
        private static Man Pick(Squad sq, IReadOnlyList<Man> live, bool turned)
        {
            Man best = null;
            double bestD = 0;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                if (m.Held || m.Lone || Turned(m) != turned) continue;
                double dx = m.X - sq.FlankX, dz = m.Z - sq.FlankZ, d2 = dx * dx + dz * dz;
                if (best == null || (turned ? d2 > bestD : d2 < bestD)) { best = m; bestD = d2; }
            }
            return best;
        }

        /// <summary>The nearest enemy it has found who is on its flank: off its front by more than sixty degrees from the man of it nearest him.</summary>
        private static Man Flanker(SimState st, Squad sq, IReadOnlyList<Man> live, double dir)
        {
            Man best = null;
            double best2 = double.PositiveInfinity;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || !Senses.Knows(st, sq, e)) continue;
                bool atUs = st.Tick - e.FiredAt <= Tune.RefuseFired && e.Mark >= 0 && st.Men[e.Mark].Squad == sq.Id;
                double within = atUs ? Tune.RefuseFiredWithin : e.Lone ? Tune.RefuseWithin
                              : Math.Abs(e.Z - st.Lanes[sq.Lane]) <= 6.5 ? Tune.RefuseBehind : 0;
                if (within <= 0) continue;
                double near = double.PositiveInfinity, nx = 0;
                for (int j = 0; j < live.Count; j++)
                {
                    if (live[j].Lone) continue;
                    double dx = e.X - live[j].X, dz = e.Z - live[j].Z, d2 = dx * dx + dz * dz;
                    if (d2 < near) { near = d2; nx = dx; }
                }
                if (near > within * within || near >= best2) continue;
                if (nx * dir >= Tune.FlankFront * Math.Sqrt(near)) continue;
                best = e; best2 = near;
            }
            return best;
        }

        /// <summary>Is there an enemy it knows of in front of it as well, in its lane and near enough to fight?</summary>
        private static bool InFront(SimState st, Squad sq, double dir)
        {
            double reach = Math.Max(Tune.ContactNear, sq.Reach + Tune.ContactPast);
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || Math.Abs(e.Z - st.Lanes[sq.Lane]) > 6.5) continue;
                double ahead = (e.X - sq.AnchorX) * dir;
                if (ahead < 3 || ahead > reach || !Senses.Remembers(st, sq, e)) continue;
                return true;
            }
            return false;
        }

        /// <summary>For a turned man's fire: is that man on the side he has turned to (within sixty degrees of it)?</summary>
        public static bool Side(SimState st, Man a, Man b)
        {
            var sq = st.Squads[a.Squad];
            double fx = sq.FlankX - a.X, fz = sq.FlankZ - a.Z, dx = b.X - a.X, dz = b.Z - a.Z;
            return fx * dx + fz * dz >= Tune.FlankFront * Math.Sqrt((fx * fx + fz * fz) * (dx * dx + dz * dz));
        }
    }
}
