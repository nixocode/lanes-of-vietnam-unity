using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Why a squad is doing what it is doing, in a few words (W3, the thinking view: the owner, 2026-10-19, "how they
    /// think"). Read from what the simulation has of the squad: its task and how long it has had it, the enemy it knows of
    /// and how far off, its men down, its cover and that cover's lever, the player's order, the river's bank. Changes
    /// nothing: the view's line over a squad (key I) and `simcs replay` say the same thing.
    /// </summary>
    public static class Thinking
    {
        /// <summary>The line: "FIGHTING FROM COVER · 5 to 3 in reach, 6 s more before it moves on", and so on.</summary>
        public static string Why(SimState st, Squad sq)
        {
            var live = Squads.Roster(st, sq.Id);
            if (live.Count == 0) return "";
            int own = live.Count, down = 0;
            for (int i = 0; i < live.Count; i++) if (live[i].Pin >= Tune.PinDrop) down++;
            int foe = Foe(st, sq);
            string odds = foe > 0 ? $"{own} to {foe} it knows of" : "no enemy known";
            string gap = sq.Threat >= 0 && !double.IsInfinity(sq.ThreatGap) && !double.IsNaN(sq.ThreatGap) ? $"{sq.ThreatGap:F0} m" : "";
            int held = st.Tick - sq.TaskSince;
            var tc = sq.Target >= 0 && sq.Target < st.Cover.Count ? st.Cover[sq.Target] : null;
            double dir = Combat.Advance(st, sq.Side);
            string cover = tc == null ? "" : $"{tc.Kind.ToString().ToLowerInvariant()} {Math.Abs(Fieldcraft.StopX(tc, dir) - sq.AnchorX):F0} m off";

            if (sq.PlayerOrder.HasValue) return $"YOUR ORDER · {sq.PlayerOrder.Value.ToString().ToUpperInvariant()} · {odds}";
            if (st.Vantage && sq.Post >= 0) return $"ON THE POST · {odds}";
            // (Only while it waits: once BankWait is up it is free to go over, and what keeps it on the bank after that is
            // its own choice, which the mind's line says.)
            if (st.Soldiering && sq.Bank > 0 && sq.Bank < Tune.BankWait) return $"WAITING AT THE BANK · the crossing is covered, {sq.Bank / Tune.TickHz} s of {Tune.BankWait / Tune.TickHz}";
            // (Mind: its own word, with what it weighed.)
            if (st.Mind) return $"{Mind.Word(sq.Way)} · {sq.Thought}";
            if (!st.Senses) return $"{sq.Order.ToString().ToUpperInvariant()} · {odds}";
            bool lever = tc != null && Fieldcraft.LeverOf(tc, sq.Side) == Lever.Hold;
            switch (sq.Task)
            {
                case SquadTask.March:
                    return foe == 0 ? "MARCHING · no enemy known" : $"MARCHING · enemy {gap} ahead, not yet in reach";
                case SquadTask.Contact:
                    return $"CONTACT · enemy seen at {gap}: every man down where he is";
                case SquadTask.Firefight:
                {
                    if (down * 2 >= own) return $"PINNED · {down} of {own} down";
                    string where = tc != null && Fieldcraft.Arrived(sq, tc, dir) ? "from cover" : tc != null ? $"going to {cover}" : "where it lies";
                    int steady = st.Cohesion ? Tune.SteadyFirefight : Tune.FirefightMin;
                    string wait = lever ? ", holding: its lever" : held < steady ? $", {(steady - held + Tune.TickHz - 1) / Tune.TickHz} s before it may move on" : "";
                    return $"FIGHTING {where.ToUpperInvariant()} · {odds}{wait}";
                }
                case SquadTask.Close:
                    return $"CLOSING · {(cover.Length > 0 ? "to " + cover : "up the lane")}, enemy {gap}, {down} of {own} down";
                case SquadTask.Assault:
                    return $"GOING IN · enemy {gap} off, {odds}";
                case SquadTask.Withdraw:
                    return $"FALLING BACK · {own} left, {odds}{(cover.Length > 0 ? ", to " + cover : "")}";
                case SquadTask.Regroup:
                    return $"SPENT · holding what it ran to, {own} left";
            }
            return sq.Order.ToString().ToUpperInvariant();
        }

        /// <summary>How many of the enemy in its lane it knows of.</summary>
        private static int Foe(SimState st, Squad sq)
        {
            int n = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side) continue;
                if (st.Squads[e.Squad].Lane != sq.Lane) continue;
                if (st.Senses ? Senses.Remembers(st, sq, e.Squad) : e.Seen) n++;
            }
            return n;
        }
    }
}
