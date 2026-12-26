using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Refuse, PLAN §12.200): a squad come at from its flank refuses it: it bends part of its line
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
    ///                eight seconds; but one that is going by bounds goes on, and of its half that stays and fires, some see to
    ///                him. (Not going in, falling back, crossing a river or in a dash for cover; not on the player's order to
    ///                advance; and not "on me", which is where the player is.)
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

        /// <summary>
        /// Does the squad stay where it is for the enemy on its flank? Not one going by bounds: stopped there, in the open
        /// between two positions, it lost more to the enemy in front of it than the one on its flank could do to it.
        /// </summary>
        public static bool Holds(SimState st, Squad sq) => st.Refuse && sq.FlankMan >= 0 && sq.Way != Way.Bound;

        /// <summary>Is he one to turn: not the player's man, nor one of the half whose bound it is?</summary>
        private static bool May(Squad sq, Man m, int men) => !m.Held && !m.Lone && (sq.Way != Way.Bound || Mind.HalfOf(m, men) != sq.Mover);

        /// <summary>The squad's flank, each tick once it has decided what it is doing: who is on it, and who of it turns to him.</summary>
        internal static void Step(SimState st, Squad sq, IReadOnlyList<Man> live)
        {
            bool may = sq.Post < 0 && !sq.OnMe && sq.Order != Order.Fallback && sq.PlayerOrder != Order.Advance
                       && (sq.Way == Way.March || sq.Way == Way.Hold || sq.Way == Way.Bound || sq.Way == Way.Crawl);
            double dir = Combat.Advance(st, sq.Side);
            bool fresh = false;
            if (may && (st.Tick + sq.Id) % Tune.RefuseEvery == 0)
            {
                var on = Flanker(st, sq, live, dir);
                if (on != null) { fresh = sq.FlankMan < 0; sq.FlankSeen = st.Tick; sq.FlankMan = on.Id; sq.FlankX = on.X; sq.FlankZ = on.Z; }
            }
            if (sq.FlankMan < 0) return;
            if (!may || st.Tick - sq.FlankSeen > Tune.RefuseHold)
            {
                sq.FlankMan = -1;
                for (int i = 0; i < live.Count; i++) live[i].TurnedAt = Senses.Never;
                return;
            }
            // How many: all of it, or with an enemy in front as well half of it; those turned already first.
            int able = 0, turned = 0;
            for (int i = 0; i < live.Count; i++)
            {
                if (!May(sq, live[i], live.Count)) { live[i].TurnedAt = Senses.Never; continue; }
                able++;
                if (Turned(live[i])) turned++;
            }
            int want = InFront(st, sq, dir) ? Math.Min(able, Math.Max(1, able / 2)) : able;
            for (; turned < want; turned++) Pick(st, sq, live, false).TurnedAt = st.Tick;
            for (; turned > want; turned--) Pick(st, sq, live, true).TurnedAt = Senses.Never;
            // One who can do nothing about him where he is (pinned, or something between them) changes with one who can.
            if (turned < able && (st.Tick + sq.Id) % Tune.RefuseEvery == 0)
            {
                Man idle = Pick(st, sq, live, true), free = Pick(st, sq, live, false);
                if (Cost(st, sq, idle) >= Cost(st, sq, free) + Tune.RefuseIdle) { idle.TurnedAt = Senses.Never; free.TurnedAt = st.Tick; }
            }
            // (While he turns to one in front of him to fire, that is where he looks: Hearing.Bears.)
            for (int i = 0; i < live.Count; i++)
                if (Turned(live[i]) && st.Tick > live[i].LookUntil) { live[i].LookX = sq.FlankX; live[i].LookZ = sq.FlankZ; live[i].LookUntil = st.Tick; }
            if (!fresh || turned == 0) return;
            sq.Thought = $"TURNED TO ITS FLANK · {turned} of its men, the enemy {JsMath.Hypot(sq.FlankX - sq.AnchorX, sq.FlankZ - sq.AnchorZ):F0} m off";
            st.Events.Add(new SimEvent { Kind = EventKind.FlankFaced, Tick = st.Tick, Side = sq.Side, Id = sq.Id, Target = sq.FlankMan, Rounds = turned, X = sq.FlankX, Z = sq.FlankZ });
        }

        /// <summary>The man to turn to the flank next, of those who have not, or to turn back first, of those who have.</summary>
        private static Man Pick(SimState st, Squad sq, IReadOnlyList<Man> live, bool turned)
        {
            Man best = null;
            double bestC = 0;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                if (!May(sq, m, live.Count) || Turned(m) != turned) continue;
                double c = Cost(st, sq, m);
                if (best == null || (turned ? c > bestC : c < bestC)) { best = m; bestC = c; }
            }
            return best;
        }

        /// <summary>
        /// How little he would do about the enemy on the flank, in metres: how far off that one is, more if he is pinned or
        /// could not see him on a knee either, and less if he is the one being shot at.
        /// </summary>
        private static double Cost(SimState st, Squad sq, Man m)
        {
            var e = st.Men[sq.FlankMan];
            double c = Combat.Dist(m, e);
            if (m.Pin >= Tune.PinDrop) c += Tune.RefuseIdle;
            var was = m.Posture;
            if (was == Posture.Prone) m.Posture = Posture.Crouched;
            if (!Senses.Open(st, m, e)) c += Tune.RefuseIdle;
            m.Posture = was;
            if (e.Mark == m.Id && st.Tick - e.FiredAt <= Tune.RefuseFired) c -= Tune.RefuseShotAt;
            return c;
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
                // (Any man of a squad that is firing on it from there already, whether he has fired himself or not.)
                // (Nook: and a gun's bursts at the cover they are in are fire at them.)
                int on = st.Nook ? e.On : e.Mark;
                bool firing = st.Tick - e.FiredAt <= Tune.RefuseFired && on >= 0 && st.Men[on].Squad == sq.Id;
                bool atUs = firing || sq.FlankMan >= 0 && !e.Lone && st.Men[sq.FlankMan].Squad == e.Squad;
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
                // (Nook: with the squad strung out, one level with the middle of it is on the flank of the man he is firing at, though not of its last man.)
                if (nx * dir >= Tune.FlankFront * Math.Sqrt(near) && !(st.Nook && firing && Beside(st, sq, st.Men[on], e, dir))) continue;
                best = e; best2 = near;
            }
            return best;
        }

        /// <summary>Is he off the front of the man he is firing at, and of its lead man?</summary>
        private static bool Beside(SimState st, Squad sq, Man at, Man e, double dir)
        {
            double lead = JsMath.Hypot(e.X - sq.AnchorX, e.Z - sq.AnchorZ);
            return at.Alive && (e.X - at.X) * dir < Tune.FlankFront * Combat.Dist(at, e) && (e.X - sq.AnchorX) * dir < Tune.FlankFront * lead;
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
