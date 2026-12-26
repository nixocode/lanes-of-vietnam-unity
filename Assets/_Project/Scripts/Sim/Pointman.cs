namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Part 2 rule (MatchOptions.Pointman, PLAN §12.206): the man the player walks sees a booby trap before he is in it, if he
    /// is going slowly. The owner, 2026-12-25: "so we can make sneaking a tactic".
    ///
    /// The VC's commander lays pits, wires and spider holes in the lanes in front of the Americans' squads, which are the lanes a
    /// man by himself goes up to get round a flank. Nothing showed him one, and nothing he did made any odds: played out in
    /// whole matches (`simcs stalk firebase`), traps ended one go in four, and killed him oftener than all their rifles.
    ///
    ///   slowly       still, crawling, bent double, or walking with his sights up, he sees one from PointSlow metres short of it
    ///   at a walk    only as he comes up to its edge (PointWalk)
    ///   at a run     not at all
    ///   seen         he has pointed it out (TrapFound, and the view marks it): it catches nobody of his side after that
    ///
    /// Only for a man taken; the computer's squads and the player's walk into them as they did. No random draws. Off, or with
    /// nobody taken, the match is what it was to the bit.
    /// </summary>
    public static class Pointman
    {
        /// <summary>The tick's traps come on by the men the players walk, before any is sprung.</summary>
        internal static void Look(SimState st)
        {
            for (int s = 0; s < 2; s++)
            {
                int held = Possess.HeldBy(st, (Side)s);
                if (held < 0 || !st.Men[held].Alive) continue;
                var m = st.Men[held];
                double eyes = Eyes(m);
                if (eyes <= 0) continue;
                for (int i = 0; i < st.Areas.Count; i++)
                {
                    var a = st.Areas[i];
                    if (a.Kind != AreaKind.Trap || a.Side == m.Side || a.Found) continue;
                    double dx = a.X - m.X, dz = a.Z - m.Z, r = a.Radius + eyes;
                    if (dx * dx + dz * dz > r * r) continue;
                    a.Found = true;
                    st.Events.Add(new SimEvent { Kind = EventKind.TrapFound, Tick = st.Tick, Side = m.Side, Id = a.Id, Target = m.Id, X = a.X, Z = a.Z, Amount = a.Radius });
                }
            }
        }

        /// <summary>How far short of a trap's edge he sees it, going as he is, in metres (0: he does not).</summary>
        public static double Eyes(Man m)
        {
            if (m.High > 0 || m.Climb != 0) return 0;
            if (m.Rest > 0 || m.Posture != Posture.Standing || m.Sights != Sight.Hip) return Tune.PointSlow;
            return m.SteerRun ? 0 : Tune.PointWalk;
        }
    }
}
