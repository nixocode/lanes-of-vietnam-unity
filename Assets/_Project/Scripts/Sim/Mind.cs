using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>How a squad goes where it means to be (MatchOptions.Mind).</summary>
    public enum Way
    {
        /// <summary>Out of contact: up the lane in its file, at a walk.</summary>
        March,
        /// <summary>Where it means to be: down, and fighting from there.</summary>
        Hold,
        /// <summary>Under fire and further than a dash: by halves, one half down and firing while the other goes.</summary>
        Bound,
        /// <summary>A short way, or with the enemy's heads down: all together, at a run.</summary>
        Rush,
        /// <summary>Pinned, and the cover a few paces off: flat, on his belly.</summary>
        Crawl,
        /// <summary>Going in: the enemy beaten down or outnumbered.</summary>
        Assault,
        /// <summary>Back, to the cover behind, by halves while it can.</summary>
        Withdraw,
        /// <summary>Back, broken: every man for the cover behind.</summary>
        Run,
        /// <summary>Over the river: its wait at a crossing the enemy covers is out, all together at a run to the far bank.</summary>
        Cross,
    }

    /// <summary>
    /// The mind (Part 2, behind <see cref="MatchOptions.Mind"/>): one place that decides, for a squad and its men, where
    /// to be and how to get there.
    ///
    /// The owner, 2026-10-19: "make a plan to completly fix and get rid of the AI soldier dumbness and how they think";
    /// asked, rebuild it rather than patch it. Until now a squad's thinking was six rules stacked on each other, each a
    /// patch for an earlier playtest (Senses' tasks, Fieldcraft's cover, Tactics' bounds by the clock, Cohesion's tail and
    /// stall, Bearing's when-to-rise, Soldiering's cover by him), and a fix in one came out as jitter in another. Measured
    /// on 36 seeds (`simcs brain`, `muddle`, `aware`, `gunplay`, PLAN §12.69): a squad changed its order 7 times a minute;
    /// on Rice Fields a man turned about 41 times a minute, men sat idle in the open by cover 14% of the time, and of the
    /// men killed a third were moving in the open and a fifth lying in it.
    ///
    /// The rules:
    ///
    ///   where      twice a second (each squad in its own turn) a squad weighs where it could be: where it is, every
    ///              piece of cover in its lane within reach behind and ahead with room for it, and a point in the open
    ///              at its own fighting distance from the enemy it knows of. Each is scored: the guns of the enemy it
    ///              knows of that reach it, less what the cover there turns; the enemy it can hit from there with its
    ///              own weapons (a sniper or the mortar wants its distance, and nobody inside it); the ground it takes,
    ///              for a side that is taking ground; the way there (its length, and the guns along it, less for smoke
    ///              or an enemy with his head down; a river without a bridge); and room (another squad's men there). A
    ///              squad that has lost men or is pinned values its safety more, a fresh one with the enemy pinned the
    ///              ground. The best wins only by a margin over where it is going, and not until it has been going there
    ///              a few seconds, unless it has lost men or been pinned since
    ///   how        out of contact, it marches. In contact, a dash of a few paces, or with the enemy's heads down, all
    ///              together at a run; further, by halves, a bound at a time to the next cover on the way, the half that
    ///              stays down firing; pinned with cover a few paces off, it crawls to it. It goes in when the enemy is
    ///              beaten down or outnumbered (FireControl's own test), and back, by halves, when it has lost half its
    ///              men; a team that fights from far off gives ground when the enemy comes inside its distance
    ///   its men    in cover each man has a place in it, the lead man first, every other one a little to the side so
    ///              that two men lying down lie side by side, not head to feet; in the open the squad lies in a line
    ///              abreast across the lane, rows of four, 2.4 m apart; on the march in its file. A man moving runs; at
    ///              his place he is on a knee behind cover and flat in the open, a machine-gunner or a sniper flat
    ///              either way; out of contact, on his feet. The owner's rules stand: nobody fires on the move, and a
    ///              man who is down is not got up for nothing (Gunnery, Bearing)
    ///   its word   why it is doing what it does, with its numbers, for the thinking view (key I)
    ///
    /// Senses still decides who sees whom and which enemy a squad is dealing with; FireControl what a man fires at;
    /// Water, Strike and Soldiering's bank the river and the fire. No random draws, no transcendentals but square
    /// roots. Off, the match is what it was to the bit.
    /// </summary>
    public static class Mind
    {
        // --- where it means to be ---------------------------------------------------------------

        /// <summary>Kinds of place in the open (Squad.GoalKind); cover is -1.</summary>
        public const int OpenHere = 0, OpenDistance = 1, OpenOn = 2, OpenEnemy = 3, OpenBack = 4, OpenTogether = 5;

        private struct Option
        {
            public int Cover, Kind;
            public double X, Z;
            public double Worth, Guns, Use, Ground, Travel;
            public string What;
        }

        [ThreadStatic] private static List<Option> _options;
        /// <summary>For `simcs follow ... think detail`: each place weighed with its parts.</summary>
        public static bool Detail;
        /// <summary>For `simcs muddle`: why squads took a new place to be, counted (outside the match's state: not hashed).</summary>
        public static Dictionary<string, int> Changes;

        /// <summary>
        /// The squad's choice for the tick: where it means to be, how it goes there, and the order and task that say so
        /// to the rest of the simulation (in place of <see cref="Senses.Decide"/>).
        /// </summary>
        public static Order Decide(SimState st, Squad sq, IReadOnlyList<Man> live, Plan plan, int raised, Order prev)
        {
            sq.Prep = false;
            double dir = Combat.Advance(st, sq.Side);
            double pin = MeanPin(live);
            bool broken = (double)live.Count / Math.Max(1, raised) < Tune.SquadBreak;
            var was = sq.Task;
            var wasWay = sq.Way;
            // (Settle: in contact, it is in it till the enemy is SettleContact further off again. On the line, a man's step decided
            // it: marching it closed up its file and was out of it, by halves it opened it and was in it, tick about. PLAN §12.201.)
            bool contact = sq.Threat >= 0 && (Senses.InContact(sq, st.Settle && was != SquadTask.March ? Tune.SettleContact : 0) || pin >= Tune.BoundSweepPin);
            var goal = sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count ? st.Cover[sq.GoalCover] : null;
            bool arrived = goal != null ? Settle.There(st, sq, live, goal, dir) : JsMath.Hypot(sq.GoalX - sq.AnchorX, sq.GoalZ - sq.AnchorZ) < 0.6;
            bool fresh = sq.GoalSince == Senses.Never;

            // Going in, and running: decided on their own terms, and held to.
            if (sq.Way == Way.Assault && !GoOn(st, sq, live, pin)) sq.Way = Way.Hold;
            if ((sq.Way == Way.Withdraw || sq.Way == Way.Run) && (arrived || st.Tick - sq.GoalSince >= Tune.WithdrawMax))
            {
                sq.Way = Way.Hold;
                sq.Rallied = broken;
            }
            // Over the river: held to until it is out of the water on the far side.
            if (sq.Way == Way.Cross && !GoOver(st, sq, live, broken)) sq.Way = Way.Hold;

            // The player's order: kept to, the mind choosing only where and how.
            var order = sq.PlayerOrder;
            bool lever = HeldByLever(st, sq, dir);
            // The player's lever: a position he holds calls his squads to it, as it did under the six rules
            // (Fieldcraft.HeldAhead). The mind was built without it (PLAN §12.69): it held on a lever only in a position it
            // had chosen for itself, and a squad marching up to a trench he had pulled to HOLD went on past it (2026-11-20,
            // the lever test in the game; `simcs lever 2 <the game's flags> mind`). Not the computer's: its captain holds a
            // position its men are in when their lane is short, and the mind moves its squads. Called by the captain's
            // levers as well, its squads sat on them and did not go in: the player won 138 to 143 of 192 on the firebase
            // where he had won 122, and 154 to 156 on Rice Fields where he had won 123, however the call was made (§12.79).
            int call = order == null && sq.Side == st.Player ? Called(st, sq, live.Count, dir) : -1;
            bool think = fresh || (st.Tick + sq.Id) % Tune.MindEvery == 0 || live.Count < sq.HadMen
                         || (contact && was == SquadTask.March) || (order.HasValue && order != prev) || (call >= 0 && call != sq.GoalCover);
            if (think && sq.Way != Way.Assault && sq.Way != Way.Cross)
            {
                bool backward = order == Order.Fallback || (plan.Withdraw && broken && !sq.Rallied) || Tactics.Pressed(st, sq);
                if (backward && sq.Way != Way.Withdraw && sq.Way != Way.Run)
                {
                    int behind = Senses.Ground(st, sq, live, dir, Tune.WithdrawReach, double.NegativeInfinity, -Tune.GroundClear);
                    double back = sq.AnchorX - dir * 15;
                    // (Settle: not past the map's end, where it never got to and lay down short of.)
                    if (st.Settle) back = Math.Max(1 - st.HalfLength, Math.Min(st.HalfLength - 1, back));
                    double bx = behind >= 0 ? Fieldcraft.StopX(st.Cover[behind], dir) : back, bz = behind >= 0 ? st.Cover[behind].Z : st.Lanes[sq.Lane];
                    // Nook: with nowhere to go back to, it stays and fights (or stays, if that was his order). At the map's end its men
                    // got to their feet to run and down again every time it thought of it, every two seconds, under fire.
                    if (st.Nook && JsMath.Hypot(bx - sq.AnchorX, bz - sq.AnchorZ) < Tune.NookFar) backward = order == Order.Fallback;
                    else
                    {
                        SetGoal(st, sq, live, behind, bx, bz, 0, OpenBack);
                        sq.Way = pin >= Tune.PinDrop || broken ? Way.Run : Way.Withdraw;
                        sq.Thought = $"TO {Name(st, behind).ToUpperInvariant()} · {(order == Order.Fallback ? "your order" : broken ? $"{live.Count} of {raised} left" : "the enemy inside its distance")}";
                    }
                }
                if (!backward && sq.Way != Way.Withdraw && sq.Way != Way.Run)
                {
                    // It goes in, if it can: after a firefight long enough for its fire to have told (FireControl's working up).
                    bool worked = sq.Way == Way.Hold && sq.Task == SquadTask.Firefight && st.Tick - sq.TaskSince >= Tune.FirefightMin;
                    if (call >= 0 && !lever)
                    {
                        var held = st.Cover[call];
                        if (call != sq.GoalCover) SetGoal(st, sq, live, call, Fieldcraft.StopX(held, dir), held.Z, 0, -1);
                        sq.Thought = $"TO {Name(st, call).ToUpperInvariant()} · its lever says hold";
                    }
                    else if (order != Order.Hold && plan.Advance && !lever && CanCross(st, sq, live, pin, dir, out int over, out double ox, out double oz))
                    {
                        SetGoal(st, sq, live, over, ox, oz, 0, OpenOn);
                        sq.Way = Way.Cross;
                        sq.Thought = $"OVER THE RIVER · its {Tune.BankWait / Tune.TickHz} s at a crossing the enemy covers are up";
                    }
                    else if (order != Order.Hold && plan.Advance && !lever && contact && worked && CanGoIn(st, sq, live, pin))
                    {
                        Front(st, sq, Tune.AssaultReach, out _, out _, out double near, out double nx, out double nz);
                        SetGoal(st, sq, live, -1, nx, nz, 0, OpenEnemy);
                        sq.Way = Way.Assault;
                        sq.Thought = $"THE ENEMY {near:F0} M OFF · beaten down or outnumbered";
                    }
                    else if (order != Order.Hold && plan.Advance && !lever && sq.Way == Way.Hold && sq.Held >= Tune.FirefightMin
                             && Together(st, sq, live, pin, dir, out int ours, out int theirs))
                    {
                        Front(st, sq, Reach(sq), out _, out _, out double near, out double nx, out double nz);
                        SetGoal(st, sq, live, -1, nx, nz, 0, OpenTogether);
                        sq.Way = Way.Assault;
                        sq.Thought = $"IN TOGETHER · {ours} of its side to {theirs} of the enemy, {near:F0} m off";
                    }
                    else Choose(st, sq, live, plan, raised, pin, dir, contact, order, lever);
                }
                sq.HadMen = live.Count;
            }

            // How it goes there, from where it is now.
            goal = sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count ? st.Cover[sq.GoalCover] : null;
            double gx = goal != null ? Fieldcraft.StopX(goal, dir) : sq.GoalX, gz = goal != null ? goal.Z : sq.GoalZ;
            double far = JsMath.Hypot(gx - sq.AnchorX, gz - sq.AnchorZ);
            if (sq.Way != Way.Assault && sq.Way != Way.Withdraw && sq.Way != Way.Run && sq.Way != Way.Cross)
            {
                // (Settle: there, it is there till it is SettleFar off again; and at its cover, when its men are in their places in it.)
                // (Nook: and in the open, there is no more to a place than how far off the enemy is: it does not get up for a step or two of it.)
                if (far < (st.Nook && wasWay == Way.Hold && goal == null ? Tune.NookFar : st.Settle && wasWay == Way.Hold && !think ? Tune.SettleFar : 0.6) || (st.Settle && goal != null && Settle.There(st, sq, live, goal, dir))) sq.Way = Way.Hold;
                else if (!contact) sq.Way = Way.March;
                else if (pin >= Tune.PinStop && far <= Tune.MindCrawl) sq.Way = Way.Crawl;
                else if (st.Overwatch && live.Count >= Tune.LeapMen && far > Tune.LeapDash && sq.Threat >= 0 && sq.ThreatSeen && sq.ThreatGap <= sq.Reach + Tune.LongMost)
                    // Overwatch: with the enemy in sight and in reach, never all up at once: one half down and firing.
                    sq.Way = Way.Bound;
                else if (far <= Tune.MindDash || EnemyDown(st, sq)) sq.Way = Way.Rush;
                else if (live.Count < 3) sq.Way = Way.Rush;
                else sq.Way = Way.Bound;
            }
            if ((sq.Way == Way.Bound || sq.Way == Way.Withdraw) && wasWay != sq.Way) { sq.Mover = 0; sq.BoundCover = -2; sq.BoundSince = st.Tick; }
            // Overwatch: going in by rushes, the lead half first.
            if (st.Overwatch && sq.Way == Way.Assault && wasWay != Way.Assault) { sq.Mover = 0; sq.BoundSince = st.Tick; }

            // What the rest of the simulation reads: its task and its order.
            SquadTask task;
            Order said;
            switch (sq.Way)
            {
                case Way.March: task = SquadTask.March; said = (gx - sq.AnchorX) * dir > 1 ? Order.Advance : Order.Hold; break;
                case Way.Hold: task = was == SquadTask.Withdraw || (was == SquadTask.Regroup && sq.Rallied) ? SquadTask.Regroup : contact ? SquadTask.Firefight : SquadTask.March; said = Order.Hold; break;
                case Way.Assault: task = SquadTask.Assault; said = Order.Advance; sq.Charge = Math.Max(sq.Charge, 2); break;
                case Way.Withdraw:
                case Way.Run: task = SquadTask.Withdraw; said = Order.Fallback; break;
                default:
                    // (Settle: going on, it goes on till it is there. Held on this bank of the river by a hold of the last metre, its
                    // lead man was let into the water by the next tick's advance, and called back.)
                    bool on = (gx - sq.AnchorX) * dir > (st.Settle && prev == Order.Advance ? 0 : 1);
                    task = on ? SquadTask.Close : SquadTask.Firefight; said = on ? Order.Advance : Order.Hold; break;
            }
            // (Its first sight of the enemy: every man down where he is, a moment, as before.)
            if (was == SquadTask.March && task != SquadTask.March && sq.Threat >= 0)
            {
                for (int i = 0; i < live.Count; i++) live[i].Dwell = Math.Max(live[i].Dwell, Tune.PostureDwell);
                Man lead = null;
                for (int i = 0; i < st.Men.Count && lead == null; i++)
                    if (st.Men[i].Alive && st.Men[i].Squad == sq.Threat) lead = st.Men[i];
                st.Events.Add(new SimEvent { Kind = EventKind.Contact, Tick = st.Tick, Side = sq.Side, Id = sq.Id, Target = sq.Threat, X = lead?.X, Z = lead?.Z });
            }
            if (task != was)
            {
                if (st.FireControl && was == SquadTask.Assault && task != SquadTask.Assault) sq.StalledAt = st.Tick;
                sq.Task = task;
                sq.TaskSince = st.Tick;
                if (st.Cohesion && (task == SquadTask.Close || task == SquadTask.Assault)) Cohesion.Start(st, sq);
            }
            if (st.FireControl) sq.Prep = plan.Advance && !lever && order != Order.Hold && FireControl.MeansTo(st, sq, live, pin, st.Tick - sq.TaskSince);
            return order ?? said;
        }

        /// <summary>Weigh where it could be, and take the best by a margin.</summary>
        private static void Choose(SimState st, Squad sq, IReadOnlyList<Man> live, Plan plan, int raised, double pin, double dir,
                                   bool contact, Order? order, bool lever)
        {
            var options = _options ??= new List<Option>(24);
            options.Clear();
            double lost = 1 - (double)live.Count / Math.Max(1, raised);
            double laneZ = st.Lanes[sq.Lane];
            bool forward = order != Order.Hold;
            // How much each thing counts, for this squad now.
            double safe = 1 + 2 * lost + 2 * pin;
            double theirsDown = EnemyPin(st, sq);
            // (In a fight, ground is taken when the enemy's heads are down: fire, then movement.)
            double take = (plan.Advance && order != Order.Hold ? 1 : 0) * (1 - lost) * (1 - Math.Min(1, pin))
                        * (contact ? Tune.MindTakeUnder + (1 - Tune.MindTakeUnder) * 2 * theirsDown : 1) * (order == Order.Advance ? 2 : 1);
            // (Not alone into a lane the enemy holds in strength: it waits for the next squad.)
            bool outweighed = take > 0 && Outweighed(st, sq, live.Count);
            if (outweighed) take *= Tune.MindAlone;
            double slow = 1 + pin;

            var furthest = FurthestOn(live, dir);
            // Where it is: its cover, or cover it is at (a pace or two off it is not in the open).
            var here = sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count && Settle.There(st, sq, live, st.Cover[sq.GoalCover], dir) ? sq.GoalCover : -1;
            if (here < 0)
            {
                double nearest = Tune.MindSnap;
                for (int ci = 0; ci < st.Cover.Count; ci++)
                {
                    var c = st.Cover[ci];
                    if (Math.Abs(c.Z - laneZ) > 4.5 || (st.Strike && c.Wrecked) || Fieldcraft.LeverOf(c, sq.Side) == Lever.Go) continue;
                    double d = JsMath.Hypot(Fieldcraft.StopX(c, dir) - sq.AnchorX, c.Z - sq.AnchorZ);
                    // This reached backwards, and `Combat.BestCover` (the six rules' own) never does while advancing:
                    // a squad adopted the cover it had just walked past the front of, and every man of it turned round,
                    // because the places left in it all lay behind where he stood. Forbidding it by where the cover's
                    // FRONT is (`(StopX(c, dir) - sq.AnchorX) * dir < -0.6`, PLAN §12.70) moved the cause and lost on the
                    // total; what works is asking how far back its MEN would go (`BackTo`, below the options).
                    //
                    // Demanding room for the whole squad here and below (Math.Min(live.Count, c.Capacity), which is
                    // what BestCover demands) instead of half of it: 26.5 -> 27.4, crossing 9.6 -> 10.5.
                    if (d >= nearest || Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id) < Math.Min((live.Count + 1) / 2, c.Capacity) || !Senses.Clear(st, sq, c, dir)) continue;
                    if (pin < Tune.PinStop && lost < 0.5 && BackTo(st, sq, furthest, c, dir) > Tune.MindBackMost) continue;
                    nearest = d; here = c.Id;
                }
            }
            Add(st, sq, live, options, here, OpenHere, here >= 0 ? Fieldcraft.StopX(st.Cover[here], dir) : sq.AnchorX, here >= 0 ? st.Cover[here].Z : sq.AnchorZ,
                "where it is", dir, safe, take, slow, contact);
            // (A squad taking ground that can do nothing from where it is does not stay there: out of its own reach, it goes
            // on to where it can fire. Weighing where it was against up the lane — inside the enemy's guns, which reach
            // further than its own fight — a squad 28 to 45 m from the enemy stayed, 244 man-seconds a minute of its men out
            // of the fight against the six rules' 4, and its side's attacks failed: First Light 2 wins of 48. Not pinned,
            // not half gone, not alone against twice its number, and not on its lever: those may wait. PLAN §12.75.)
            bool idle = take > 0 && !outweighed && !lever && pin < Tune.PinDrop && lost < 0.5 && Use(st, sq, live, options[0].X, options[0].Z) <= 0;
            // (Told to advance, it does: once it has fired from where it is a while, staying there is not one of its choices,
            // and it goes to the best place ahead. Weighed as any other, the guns ahead kept it where it was, and the
            // player's order did nothing he could see. PLAN §12.77.)
            if (order == Order.Advance && pin < Tune.PinDrop && sq.Held >= Tune.MindSteady) idle = true;
            if (idle) Idle(options, 0);
            // Every piece of cover in its lane within reach, with room for it and no enemy at it. (Not on the march: out of
            // contact a squad taking ground marches up the lane; cover is for when it meets the enemy. Going from one piece
            // to the next, it changed its mind on the way to each.)
            // (With the enemy known within MindAhead it is not marching any more: it weighs the cover on its way in, and goes
            // from one piece to the next. Without it, the firebase played as the VC 31 wins of 48 -> 18, The Earth Fights
            // 33 -> 22, First Light 14 -> 6. PLAN §12.75.)
            bool marching = !contact && plan.Advance && forward && !lever && order != Order.Hold && !(sq.Threat >= 0 && sq.ThreatGap <= Tune.MindAhead);
            for (int ci = 0; ci < st.Cover.Count && !marching; ci++)
            {
                var c = st.Cover[ci];
                if (c.Id == here || Math.Abs(c.Z - laneZ) > 4.5) continue;
                if (st.Strike && c.Wrecked) continue;
                double sx = Fieldcraft.StopX(c, dir), ahead = (sx - sq.AnchorX) * dir;
                // (Where it is going is always weighed, whatever has changed there: an enemy at it, its places taken. Left
                // out, the squad chose something else half a second after choosing it.)
                if (c.Id == sq.GoalCover)
                {
                    Add(st, sq, live, options, c.Id, -1, sx, c.Z, null, dir, safe, take, slow, contact);
                    if (!Senses.Clear(st, sq, c, dir)) { var o0 = options[options.Count - 1]; o0.Worth -= Tune.MindEnemyAt; options[options.Count - 1] = o0; }
                    continue;
                }
                if (ahead < -Tune.MindBack || ahead > Tune.MindAhead) continue;
                if (!forward && Math.Abs(ahead) > Tune.MindDash) continue;
                if (order == Order.Advance && ahead < 0) continue;
                // (Back further than a dash only pinned, or half gone: under fire a squad goes to ground in the nearest
                // cover either way, it does not go back and come on again.)
                if (ahead < -Tune.MindDash && pin < Tune.PinStop && lost < 0.5) continue;
                // (Nor back a step for its places, unpinned and whole: it goes to ground where it is, or on. A squad that
                // went back to the trench behind it came out of it again when the fire eased, and every man turned twice.)
                if (pin < Tune.PinStop && lost < 0.5 && BackTo(st, sq, furthest, c, dir) > Tune.MindBackMost) continue;
                // (Its side's lever on Go: passed through, not stopped in.)
                if (Fieldcraft.LeverOf(c, sq.Side) == Lever.Go) continue;
                if (Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id) < Math.Min((live.Count + 1) / 2, c.Capacity)) continue;
                if (!Senses.Clear(st, sq, c, dir)) continue;
                // (Not back over a river to it, or over one at all with no way across: Soldiering's bank waits for the crossing.)
                if (st.Soldiering && Soldiering.Across(st, sq.Lane, sq.AnchorX, sx) && (ahead < 0 || !plan.Advance) && !Water.AnyIn(st, live)) continue;
                Add(st, sq, live, options, c.Id, -1, sx, c.Z, null, dir, safe, take, slow, contact);
            }
            // In the open at its own distance from the enemy it knows of; or, on the march, on up the lane.
            if (contact && forward)
            {
                Front(st, sq, 60, out int seen, out _, out double near, out double nx, out _);
                if (seen > 0 && near > sq.Reach + 2)
                    Add(st, sq, live, options, -1, OpenDistance, nx - dir * (sq.Reach - 1), laneZ, "in the open at its distance", dir, safe, take, slow, contact);
            }
            else if (!contact && plan.Advance && forward && !lever)
                Add(st, sq, live, options, -1, OpenOn, sq.AnchorX + dir * Tune.MindMarch, laneZ, "up the lane", dir, safe, take, slow, contact);

            // (A place in the open it was going to that is no longer one of these, the way the enemy now lies: weighed as it is.)
            bool weighed = false;
            for (int i = 0; i < options.Count && !weighed; i++) weighed = options[i].Cover == sq.GoalCover && (sq.GoalCover >= 0 || options[i].Kind == sq.GoalKind);
            if (!weighed && sq.GoalCover < 0 && sq.GoalKind >= 0 && sq.GoalKind != OpenOn && sq.GoalSince != Senses.Never && !marching)
            {
                Add(st, sq, live, options, -1, sq.GoalKind, sq.GoalX, sq.GoalZ, sq.GoalKind == OpenHere ? "where it is" : "in the open", dir, safe, take, slow, contact);
                if (idle && sq.GoalKind == OpenHere) Idle(options, options.Count - 1);
            }
            // The best, by a margin over where it is going; and where it is going is kept a while.
            int best = 0;
            for (int i = 1; i < options.Count; i++) if (options[i].Worth > options[best].Worth) best = i;
            // (Where it is going: the same cover, or the same kind of place in the open, wherever that has moved to.)
            int keep = -1;
            for (int i = 0; i < options.Count; i++)
                if (options[i].Cover == sq.GoalCover && (sq.GoalCover >= 0 || options[i].Kind == sq.GoalKind)) keep = i;
            bool settled = sq.GoalSince != Senses.Never && st.Tick - sq.GoalSince < Tune.MindKeep && live.Count >= sq.HadMen;
            // (Come to its cover in a fight, it fires from there a while before it goes on.)
            if (contact && sq.Way == Way.Hold && sq.Held < Tune.MindSteady && live.Count >= sq.HadMen) settled = true;
            // (On its way there it goes on, unless it has lost men or something far better has come up: the worth of two
            // pieces of cover ahead changes as it nears them, and it went from one to the other and back.)
            bool going = keep >= 0 && options[keep].Kind != OpenHere && JsMath.Hypot(options[keep].X - sq.AnchorX, options[keep].Z - sq.AnchorZ) > 0.6 && live.Count >= sq.HadMen;
            double margin = going ? Tune.MindMarginGoing : Tune.MindMargin;
            // (Its lever says hold: it holds.)
            if (lever) best = 0;
            else if (keep >= 0 && (settled || options[best].Worth < options[keep].Worth + margin)) best = keep;
            var o = options[best];
            if (Changes != null && best != keep && sq.GoalSince != Senses.Never)
            {
                string cause = keep < 0 ? "where it was going was not there to weigh" : live.Count < sq.HadMen ? "it lost a man" : settled ? "?" : going ? "far better, on its way" : "better, there";
                string to = o.Cover >= 0 ? ((Fieldcraft.StopX(st.Cover[o.Cover], dir) - sq.AnchorX) * dir >= 0 ? "on" : "back") : o.Kind == OpenHere ? "here" : "open";
                string k = $"{(contact ? "in contact" : "marching  ")} {cause} -> {to}";
                Changes[k] = Changes.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            if (best != keep || sq.GoalSince == Senses.Never) SetGoal(st, sq, live, o.Cover, o.X, o.Z, o.Worth, o.Kind);
            else { sq.GoalWorth = o.Worth; sq.GoalX = o.X; sq.GoalZ = o.Z; }

            // Its word for it.
            string where = o.What ?? Name(st, o.Cover);
            string ranked = "";
            int shown = 0;
            for (int pass = 0; pass < 3 && shown < 3; pass++)
            {
                int top = -1;
                for (int i = 0; i < options.Count; i++)
                {
                    if (ranked.Contains("#" + i + "#")) continue;
                    if (top < 0 || options[i].Worth > options[top].Worth) top = i;
                }
                if (top < 0) break;
                ranked += "#" + top + "#";
                shown++;
            }
            var words = new System.Text.StringBuilder();
            foreach (var part in ranked.Split(new[] { '#' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = options[int.Parse(part)];
                if (words.Length > 0) words.Append(" · ");
                words.Append($"{(p.What ?? Name(st, p.Cover))} {p.Worth:F1}");
                if (Detail) words.Append($" (guns {p.Guns:F1} use {p.Use:F1} ground {p.Ground:F1} way {p.Travel:F1} at {p.X:F0})");
            }
            string why = lever ? "its lever says hold"
                       : o.Guns > 0.5 ? $"{o.Guns:F0} guns reach it, {(o.Cover >= 0 ? "cover" : "no cover")}"
                       : o.Use > 0 ? "the enemy in its reach from there"
                       : contact ? "the enemy known, out of reach" : "no enemy in reach";
            sq.Thought = $"{where.ToUpperInvariant()} · {why} | weighed: {words}";
        }

        /// <summary>Score one place it could be, and add it.</summary>
        private static void Add(SimState st, Squad sq, IReadOnlyList<Man> live, List<Option> into, int cover, int kind, double x, double z, string what,
                                double dir, double safe, double take, double slow, bool contact)
        {
            var c = cover >= 0 ? st.Cover[cover] : null;
            // Its protection there: the cover's worth to a man in it; flat in the open, a little.
            double shelter = c != null ? Combat.CoverValue(st, c) * (1 - 0.5 * c.RangedIn) : Tune.MindOpen;
            double guns = Guns(st, sq, x, z);
            double use = Use(st, sq, live, x, z);
            double ground = (x - sq.AnchorX) * dir / 10 * Tune.MindTake;
            // The way there: its length, and the guns along it, less for smoke or the enemy's heads down.
            double d = JsMath.Hypot(x - sq.AnchorX, z - sq.AnchorZ);
            double along = 0;
            if (d > 1 && contact)
            {
                for (int k = 1; k <= 3; k++)
                {
                    double px = sq.AnchorX + (x - sq.AnchorX) * k / 3, pz = sq.AnchorZ + (z - sq.AnchorZ) * k / 3;
                    along += Guns(st, sq, px, pz);
                }
                along /= 3;
            }
            double travel = d / Tune.MindMetres * (0.3 + along);
            if (st.Soldiering && Soldiering.Across(st, sq.Lane, sq.AnchorX, x) && !Water.AnyIn(st, live)) travel += Tune.MindWater;
            // Room: another squad of its side already there in the open.
            double room = 0;
            if (c == null)
                for (int i = 0; i < st.Squads.Count; i++)
                {
                    var o = st.Squads[i];
                    if (o.Id == sq.Id || o.Side != sq.Side || o.Lane != sq.Lane || !Squads.AnyAlive(st, o.Id)) continue;
                    if (JsMath.Hypot(o.AnchorX - x, o.AnchorZ - z) < Tune.MindRoom) room -= 0.8;
                }
            // A place with room for half the squad, not all of it: the rest lie behind it (with the cover beside it, theirs).
            if (c != null)
            {
                int free = Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id);
                for (int ci = 0; ci < st.Cover.Count && free < live.Count; ci++)
                    if (st.Cover[ci].Id != c.Id && Beside(st, c, st.Cover[ci], dir)) free += Fieldcraft.FreePlaces(st, st.Cover[ci], sq.Side, sq.Id);
                if (free < live.Count) room -= Tune.MindCrowd * (live.Count - free) / live.Count;
            }
            // (And cover is worth having before the first round comes.)
            // (A squad taking ground counts its own fire. Where it can fire back, the enemy's guns on it count for less, by as
            // much as its fire would keep their heads down: fire, then movement. Weighing their guns and not its own, a squad
            // never went where it could fire from, so its side's fire never pinned the enemy and it never moved on. Only a
            // squad taking ground: counted for a squad holding too, the side holding The Wire won 43 of 48. PLAN §12.75.)
            double gunsOn = take > 0 && guns > 0 ? guns * (1 - Tune.MindReturn * Math.Min(1, use / guns)) : guns;
            double worth = -Tune.MindSafe * safe * gunsOn * (1 - shelter) + Tune.MindCover * (c != null ? shelter : 0) + use + take * ground - slow * travel + room;
            into.Add(new Option { Cover = cover, Kind = cover >= 0 ? -1 : kind, X = x, Z = z, What = what, Worth = worth, Guns = guns, Use = use, Ground = ground, Travel = travel });
        }

        /// <summary>The guns of the enemy it knows of that reach (x, z), the pinned counting less, a machine gun more.</summary>
        private static double Guns(SimState st, Squad sq, double x, double z)
        {
            double guns = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || !Senses.Remembers(st, sq, e)) continue;
                var arm = Arms.Of(st, e);
                double reach = arm.Range * 1.15, dx = e.X - x, dz = e.Z - z;
                if (dx * dx + dz * dz > reach * reach) continue;
                // (Across the bank between the lanes it reaches half as often.)
                double across = Math.Abs(e.Z - z) > 6.5 ? 0.5 : 1;
                double weight = e.Weapon == Weapon.M60 || e.Weapon == Weapon.Rpd || e.Weapon == Weapon.M2 ? 2 : 1;
                guns += across * weight * (1 - 0.7 * Math.Min(1, e.Pin));
            }
            return guns;
        }

        /// <summary>
        /// What it can do from (x, z): its men who would have an enemy it knows of within their own weapon's distance
        /// (half a man, within his long shot), the pinned counting less: in men, as the guns on it are, so that a squad
        /// in good cover fights from it and one in the open does not stay there to.
        /// </summary>
        private static double Use(SimState st, Squad sq, IReadOnlyList<Man> live, double x, double z)
        {
            double nearest = double.PositiveInfinity, can = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || !Senses.Remembers(st, sq, e) || Math.Abs(e.Z - z) > 6.5) continue;
                double dx = e.X - x, dz = e.Z - z;
                nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dz * dz));
            }
            if (double.IsInfinity(nearest)) return 0;
            for (int j = 0; j < live.Count; j++)
            {
                var m = live[j];
                double r = Arms.Of(st, m).Range, able = 1 - 0.7 * Math.Min(1, m.Pin);
                if (nearest <= r) can += able;
                else if (nearest <= Tactics.Reach(st, m)) can += 0.5 * able;
            }
            double use = Tune.MindUse * can;
            // A team that fights from far off wants its distance, and nobody inside it.
            if (Tactics.FarTeam(st, sq) && nearest < sq.Reach - Tune.KeepOff) use -= 2 * (sq.Reach - Tune.KeepOff - nearest) / sq.Reach;
            return use;
        }

        [ThreadStatic] private static List<Man> _front;

        /// <summary>Its men, the furthest on first (as <see cref="Places"/> deals them), for <see cref="BackTo"/>.</summary>
        private static List<Man> FurthestOn(IReadOnlyList<Man> live, double dir)
        {
            var men = _front ??= new List<Man>(Tune.SquadMax);
            men.Clear();
            for (int i = 0; i < live.Count; i++) men.Add(live[i]);
            men.Sort((a, b) => a.X * dir != b.X * dir ? (b.X * dir).CompareTo(a.X * dir) : a.Id.CompareTo(b.Id));
            return men;
        }

        /// <summary>
        /// How far back the man who goes furthest back would go, if the squad took places in that cover: each man, the
        /// furthest on first (<paramref name="men"/>, from <see cref="FurthestOn"/>), to the frontmost place left, as
        /// <see cref="Places"/> deals them. Measured from the men and not from the anchor, because a long trench's front can
        /// be a pace behind a squad while its places run ten metres back.
        ///
        /// What it is for (PLAN §12.73). Measured by what changed between a man's last step and the step that turned him
        /// round (`simcs muddle ... how`), nearly every turn the mind made was a place dealt again, and most of those a
        /// place BEHIND him: the squad chose cover it had walked past, or the trench behind it under fire, and then came
        /// out of it again when the fire eased. The sixteen attempts before this one were nearly all on how the places are
        /// laid out; this changes what the squad is allowed to choose.
        /// </summary>
        private static double BackTo(SimState st, Squad sq, List<Man> men, Cover c, double dir)
        {
            double deepest = 0;
            int next = 0;
            for (int k = 0; k < c.Capacity && next < men.Count; k++)
            {
                bool other = false;
                for (int i = 0; i < st.Men.Count && !other; i++)
                {
                    var o = st.Men[i];
                    other = o.Alive && o.Side == sq.Side && o.Squad != sq.Id && o.PlaceCover == c.Id && o.Place == k;
                }
                if (other) continue;
                deepest = Math.Max(deepest, (men[next].X - Fieldcraft.PlaceOf(c, k, dir).X) * dir);
                next++;
            }
            return deepest;
        }

        /// <summary>Where it is, for a squad taking ground that can do nothing from there: taken only if there is nowhere else.</summary>
        private static void Idle(List<Option> options, int i)
        {
            var o = options[i];
            o.Worth -= Tune.MindIdle;
            options[i] = o;
        }

        private static void SetGoal(SimState st, Squad sq, IReadOnlyList<Man> live, int cover, double x, double z, double worth, int kind)
        {
            if (cover != sq.GoalCover) Fieldcraft.Release(live);
            sq.GoalCover = cover;
            sq.GoalKind = cover >= 0 ? -1 : kind;
            sq.GoalX = x; sq.GoalZ = z;
            sq.GoalSince = st.Tick;
            sq.GoalWorth = worth;
            sq.Target = cover;
            sq.Held = 0;
            sq.BoundCover = -2;
        }

        // --- going in ---------------------------------------------------------------------------

        /// <summary>It goes in when the enemy in front of it is beaten down or badly outnumbered, and it is not.</summary>
        private static bool CanGoIn(SimState st, Squad sq, IReadOnlyList<Man> live, double pin)
        {
            if (!sq.Assaults || !sq.ThreatSeen || pin >= Tune.PinDrop) return false;
            if (st.Cohesion && !Cohesion.Ready(live)) return false;
            if (st.Soldiering && Soldiering.Across(st, sq.Lane, sq.AnchorX, sq.AnchorX + Combat.Advance(st, sq.Side) * sq.ThreatGap)) return false;
            if (st.FireControl) return FireControl.GoesIn(st, sq, live, pin);
            Front(st, sq, Tune.AssaultReach, out int enemies, out double theirs, out _, out _, out _);
            if (enemies == 0) return false;
            return theirs / enemies >= Tune.PinDrop || live.Count >= Tune.AssaultOdds * enemies;
        }

        /// <summary>
        /// Going in together (PLAN §12.77, the step §12.74 named): a squad that has held in a fight a while goes in with the
        /// rest of its side when, in its lane, the men of its side about it (within MindTogether of it along the lane, not
        /// pinned) have the enemy it knows of ahead of it three to one (AssaultSure), counted out to its own fighting distance
        /// and not only the lone squad's AssaultReach. Squad by squad, each waited for odds it could not have alone: on Rice
        /// Fields six of the stand-in's squads lay at the bridgehead, 31 m from one trench, for ten minutes. Not across water.
        /// Going in already (<paramref name="committed"/>), it keeps on while its side is not outnumbered.
        /// </summary>
        private static bool Together(SimState st, Squad sq, IReadOnlyList<Man> live, double pin, double dir, out int ours, out int theirs, bool committed = false)
        {
            ours = 0; theirs = 0;
            if (!sq.Assaults || pin >= Tune.PinDrop || sq.Threat < 0) return false;
            if (st.Soldiering && Soldiering.Across(st, sq.Lane, sq.AnchorX, sq.AnchorX + dir * Reach(sq))) return false;
            Front(st, sq, Reach(sq), out theirs, out _, out _, out _, out _);
            if (theirs == 0) return false;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Side != sq.Side || m.Squad < 0 || m.Pin >= Tune.PinDrop) continue;
                var q = st.Squads[m.Squad];
                if (q.Lane != sq.Lane || q.Order == Order.Fallback || Math.Abs(m.X - sq.AnchorX) > Tune.MindTogether) continue;
                ours++;
            }
            return ours >= (committed ? 1.0 : Tune.AssaultSure) * theirs;
        }

        /// <summary>How far ahead it counts the enemy in front of it, going in together: its own fighting distance and a little.</summary>
        private static double Reach(Squad sq) => Math.Max(Tune.AssaultReach, sq.Reach + Tune.ContactPast);

        /// <summary>Going in, does it go on? Not if it falters under fire, or has gone on too long without the enemy breaking.</summary>
        private static bool GoOn(SimState st, Squad sq, IReadOnlyList<Man> live, double pin)
        {
            if (sq.Threat < 0 || sq.PlayerOrder == Order.Hold) return false;
            if (pin >= (Tune.PinDrop + Tune.PinStop) * 0.5) return false;
            if (st.Cohesion && Cohesion.Stalled(st, sq)) return false;
            if (st.Tick - sq.GoalSince >= Tune.AssaultMax && !(st.FireControl ? FireControl.GoesIn(st, sq, live, pin, committed: true) : CanGoIn(st, sq, live, pin))
                && !(sq.GoalKind == OpenTogether && Together(st, sq, live, pin, Combat.Advance(st, sq.Side), out _, out _, committed: true))) return false;
            // (It goes for where the enemy is now: within the lone squad's reach, or its own distance going in together.)
            Front(st, sq, sq.GoalKind == OpenTogether ? Reach(sq) : Tune.AssaultReach, out int enemies, out _, out _, out double nx, out double nz);
            if (enemies == 0) return false;
            sq.GoalX = nx; sq.GoalZ = nz;
            return true;
        }

        // --- over the river -----------------------------------------------------------------------

        /// <summary>
        /// Over the river (PLAN §12.77). A squad taking ground that has waited its BankWait at a crossing the enemy covers
        /// (Soldiering's bank) goes over, as squads did before the mind: all together at a run, to the nearest cover beyond
        /// the water with room for half of it and no enemy at it, or else the open just past the far bank. Not pinned, not
        /// alone against twice its number. Left to weigh the far bank's guns against where it was, it never went: on Rice
        /// Fields both sides lay 27 m apart across the water until the clock (the stand-in playing the US, 25 of 48 matches).
        /// </summary>
        private static bool CanCross(SimState st, Squad sq, IReadOnlyList<Man> live, double pin, double dir, out int cover, out double x, out double z)
        {
            cover = -1; x = sq.AnchorX; z = sq.AnchorZ;
            if (!st.Soldiering || !st.Water || sq.Bank < Tune.BankWait || pin >= Tune.PinDrop || Water.AnyIn(st, live)) return false;
            if (Outweighed(st, sq, live.Count)) return false;
            double laneZ = st.Lanes[sq.Lane];
            for (int i = 0; i < st.Fords.Count; i++)
            {
                var f = st.Fords[i];
                if (f.Lane != sq.Lane) continue;
                double near = dir > 0 ? f.X0 : f.X1, far = dir > 0 ? f.X1 : f.X0, to = (near - sq.AnchorX) * dir;
                if (to > Tune.BankBack + 1.0 || to < -1.0) continue;
                double best = Tune.MindAhead;
                for (int ci = 0; ci < st.Cover.Count; ci++)
                {
                    var c = st.Cover[ci];
                    if (Math.Abs(c.Z - laneZ) > 4.5 || (st.Strike && c.Wrecked) || Fieldcraft.LeverOf(c, sq.Side) == Lever.Go) continue;
                    double sx = Fieldcraft.StopX(c, dir), beyond = (sx - far) * dir;
                    if (beyond < 0 || beyond >= best) continue;
                    if (Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id) < Math.Min((live.Count + 1) / 2, c.Capacity) || !Senses.Clear(st, sq, c, dir)) continue;
                    best = beyond; cover = c.Id; x = sx; z = c.Z;
                }
                if (cover < 0) { x = far + dir * (Tune.BankBack + 2); z = laneZ; }
                return true;
            }
            return false;
        }

        /// <summary>Crossing, does it go on? Until it is over and out of the water; not broken, not told back or to hold.</summary>
        private static bool GoOver(SimState st, Squad sq, IReadOnlyList<Man> live, bool broken)
        {
            if (broken || sq.PlayerOrder == Order.Fallback || sq.PlayerOrder == Order.Hold) return false;
            if (st.Tick - sq.GoalSince >= Tune.CrossMost) return false;
            if (Water.AnyIn(st, live)) return true;
            double dir = Combat.Advance(st, sq.Side);
            double gx = sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count ? Fieldcraft.StopX(st.Cover[sq.GoalCover], dir) : sq.GoalX;
            return Soldiering.Across(st, sq.Lane, sq.AnchorX, gx);
        }

        /// <summary>How it goes, in a word, for its line.</summary>
        public static string Word(Way way) => way switch
        {
            Way.March => "MARCHING",
            Way.Hold => "HOLDING",
            Way.Bound => "BY HALVES",
            Way.Rush => "RUSHING",
            Way.Crawl => "CRAWLING",
            Way.Assault => "GOING IN",
            Way.Withdraw => "FALLING BACK",
            Way.Cross => "CROSSING",
            _ => "RUNNING",
        };

        // --- what it knows ----------------------------------------------------------------------

        /// <summary>The enemy it knows of in its lane ahead: how many within <paramref name="reach"/>, their pin, how far the nearest is, and where.</summary>
        private static void Front(SimState st, Squad sq, double reach, out int enemies, out double pin, out double near, out double nx, out double nz)
        {
            double dir = Combat.Advance(st, sq.Side);
            enemies = 0; pin = 0; near = double.PositiveInfinity; nx = sq.AnchorX; nz = sq.AnchorZ;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || !Senses.Remembers(st, sq, e)) continue;
                if (Math.Abs(e.Z - st.Lanes[sq.Lane]) > 6.5) continue;
                double ahead = (e.X - sq.AnchorX) * dir;
                if (ahead < -2) continue;
                if (ahead < near) { near = ahead; nx = e.X; nz = e.Z; }
                if (ahead > reach) continue;
                enemies++; pin += e.Pin;
            }
        }

        /// <summary>How beaten down the enemy it is dealing with is (0 none, 1 every man pinned).</summary>
        private static double EnemyPin(SimState st, Squad sq)
        {
            if (sq.Threat < 0) return 0;
            double pin = 0; int n = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Squad != sq.Threat) continue;
                pin += Math.Min(1, e.Pin / Tune.PinStop); n++;
            }
            return n == 0 ? 0 : pin / n;
        }

        /// <summary>Has the enemy it is dealing with its head down: most of it pinned?</summary>
        private static bool EnemyDown(SimState st, Squad sq) => sq.Threat >= 0 && EnemyPin(st, sq) >= Tune.MindDown;

        /// <summary>Alone in a lane where the enemy it knows of is more than twice its side's strength.</summary>
        private static bool Outweighed(SimState st, Squad sq, int men)
        {
            int ours = 0, theirs = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || Crossing.Lane(st, m) != sq.Lane) continue;
                if (m.Side == sq.Side) ours++;
                else if (Senses.Remembers(st, sq, m)) theirs++;
            }
            return theirs > Tune.MindOdds * Math.Max(ours, men);
        }

        /// <summary>
        /// The held position that calls the squad: the nearest in its lane on its side's HOLD lever, not behind it, with
        /// room in it for half the squad (places its own men are in count), as the mind asks of any cover it takes. The six
        /// rules called a squad to a position with any room at all, or none if it was already going there, and the squad
        /// stood in the open behind a full trench for as long as the lever held.
        /// </summary>
        private static int Called(SimState st, Squad sq, int men, double dir)
        {
            int best = -1;
            double bestAhead = double.PositiveInfinity;
            for (int i = 0; i < st.Cover.Count; i++)
            {
                var c = st.Cover[i];
                if (!Fieldcraft.IsPosition(c) || Fieldcraft.LeverOf(c, sq.Side) != Lever.Hold || (st.Strike && c.Wrecked)) continue;
                if (Math.Abs(c.Z - st.Lanes[sq.Lane]) > 4.5) continue;
                double ahead = (Fieldcraft.StopX(c, dir) - sq.AnchorX) * dir;
                if (ahead < -0.6 || ahead >= bestAhead || Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id) < Math.Min((men + 1) / 2, c.Capacity)) continue;
                best = c.Id; bestAhead = ahead;
            }
            return best;
        }

        private static bool HeldByLever(SimState st, Squad sq, double dir)
        {
            if (sq.PlayerOrder != null || sq.Target < 0 || sq.Target >= st.Cover.Count) return false;
            var c = st.Cover[sq.Target];
            return Fieldcraft.LeverOf(c, sq.Side) == Lever.Hold && Fieldcraft.Arrived(sq, c, dir);
        }

        private static double MeanPin(IReadOnlyList<Man> live)
        {
            double pin = 0;
            for (int i = 0; i < live.Count; i++) pin += live[i].Pin;
            return live.Count == 0 ? 0 : pin / live.Count;
        }

        /// <summary>A piece of cover, by name, for its word: "THE TRENCH", "A CRATER".</summary>
        private static string Name(SimState st, int cover)
        {
            if (cover < 0 || cover >= st.Cover.Count) return "the open";
            var c = st.Cover[cover];
            switch (c.Kind)
            {
                case CoverKind.Trench: return "the trench";
                case CoverKind.Sandbag: return "the sandbags";
                case CoverKind.Bunker: return "the bunker";
                case CoverKind.Crater: return "the crater";
                default: return "the " + c.Kind.ToString().ToLowerInvariant();
            }
        }

        // --- how it goes ------------------------------------------------------------------------

        /// <summary>
        /// The squad's move for the tick, in place of <see cref="Fieldcraft.Move"/>: its anchor to where it is going, at
        /// the pace of how it goes, and where each man should be (in the order of <paramref name="live"/>).
        /// </summary>
        public static void Move(SimState st, Squad sq, IReadOnlyList<Man> live, Plan plan, List<Slot> slots)
        {
            double dir = Combat.Advance(st, sq.Side);
            sq.Men = live.Count;
            sq.Halted = false; sq.Assault = false;
            if (sq.Charge > 0) sq.Charge--;
            sq.Gap = Gap(st, sq, dir);
            if (!plan.UseCover && sq.GoalCover >= 0) { sq.GoalCover = -1; sq.Target = -1; }
            var goal = sq.GoalCover >= 0 && sq.GoalCover < st.Cover.Count ? st.Cover[sq.GoalCover] : null;
            double gx = goal != null ? Fieldcraft.StopX(goal, dir) : sq.GoalX, gz = goal != null ? goal.Z : sq.GoalZ;
            // (A squad that has not chosen yet stands where it is.)
            if (sq.GoalSince == Senses.Never) { gx = sq.AnchorX; gz = sq.AnchorZ; }

            // By halves: the moving half's next bound, to the next cover on the way within a bound, or a bound on.
            var to = goal;
            double tx = gx, tz = gz;
            if (sq.Way == Way.Bound || sq.Way == Way.Withdraw)
            {
                if (sq.BoundCover == -2) NextBound(st, sq, live, dir, gx, gz);
                to = sq.BoundCover >= 0 ? st.Cover[sq.BoundCover] : null;
                tx = sq.BoundX; tz = sq.BoundZ;
                // The half that went is there (or held down): the other goes; both there, the next bound.
                if ((HalfThere(st, sq, live, dir, to, tx, tz) && (!st.Settle || st.Tick - sq.BoundSince >= Tune.SettleTurn)) || st.Tick - sq.BoundSince >= Tune.MindBoundMost)
                {
                    if (sq.Mover == 0) { sq.Mover = 1; sq.BoundSince = st.Tick; }
                    else
                    {
                        sq.Mover = 0; sq.BoundSince = st.Tick;
                        NextBound(st, sq, live, dir, gx, gz);
                        to = sq.BoundCover >= 0 ? st.Cover[sq.BoundCover] : null;
                        tx = sq.BoundX; tz = sq.BoundZ;
                    }
                }
            }
            // Overwatch: going in, a rush of LeapTicks by one half while the other fires, then the other.
            bool leap = st.Overwatch && sq.Way == Way.Assault && live.Count >= Tune.LeapMen;
            if (leap && st.Tick - sq.BoundSince >= Tune.LeapTicks) { sq.Mover = 1 - sq.Mover; sq.BoundSince = st.Tick; }
            sq.Target = to != null ? to.Id : -1;

            // The anchor, at the pace of how it goes.
            double was = sq.AnchorX;
            double dx = tx - sq.AnchorX, dz = tz - sq.AnchorZ, d = JsMath.Hypot(dx, dz);
            if (d < 0.6 || (st.Settle && sq.Way == Way.Hold)) { sq.Halted = true; sq.Held++; }
            // Refuse, Hearing: it goes no further with an enemy on its flank, nor while it has stopped to listen.
            if (Refuse.Holds(st, sq) || (st.Hearing && sq.Way == Way.March && Hearing.Listening(st, sq))) sq.Halted = true;
            else if (d > 0.05 && sq.Way != Way.Hold)
            {
                double step = Math.Min(d, Tune.MarchSpeed * Pace(st, sq) * (leap ? Tune.LeapPace : 1) * Tune.Dt);
                sq.AnchorX += dx / d * step;
                sq.AnchorZ += dz / d * step;
            }
            else if (sq.Way == Way.Hold) sq.Halted = true;
            sq.Assault = sq.Way == Way.Assault;
            // Cohesion: on the march, no faster than its last man.
            if (st.Cohesion && sq.Way == Way.March) Cohesion.Hold(st, sq, live, was, dir);
            // Water: in the river it goes on through; at a fallen bridge, sappers and engineers stay and work.
            if (st.Water) Water.Press(st, sq, live, dir);
            // Soldiering: and it does not go into the water under the enemy's guns, if it can wait.
            if (st.Soldiering) Soldiering.Bank(st, sq, live, dir);
            // Strike: and it does not go into the napalm.
            if (st.Strike) Strike.Hold(st, sq, live, dir);
            sq.AnchorX = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, sq.AnchorX));
            Squads.Reanchor(st, sq, live);
            Places(st, sq, live, to, dir, slots);
        }

        /// <summary>Its pace: a walk on the march, a run in contact, faster back, a crawl.</summary>
        private static double Pace(SimState st, Squad sq) => sq.Way switch
        {
            Way.March => st.Gunnery ? Tune.MarchPace : 1,
            Way.Crawl => Tune.Speed(Posture.Prone) / Tune.MarchSpeed,
            Way.Run => st.Gunnery ? Tune.RushPaceRun : Tune.WithdrawPace,
            _ => st.Gunnery ? Tune.RushPaceRun : Tune.RushPace,
        };

        /// <summary>The next bound on the way to (gx, gz): the nearest cover on the way within a bound, with room; else a bound on.</summary>
        private static void NextBound(SimState st, Squad sq, IReadOnlyList<Man> live, double dir, double gx, double gz)
        {
            double total = JsMath.Hypot(gx - sq.AnchorX, gz - sq.AnchorZ);
            int best = -1;
            double bestD = double.PositiveInfinity;
            if (total > Tune.MindBound)
            {
                double way = Math.Sign((gx - sq.AnchorX) * dir);
                for (int ci = 0; ci < st.Cover.Count; ci++)
                {
                    var c = st.Cover[ci];
                    if (c.Id == sq.GoalCover || Math.Abs(c.Z - st.Lanes[sq.Lane]) > 4.5) continue;
                    if (st.Strike && c.Wrecked) continue;
                    double sx = Fieldcraft.StopX(c, dir), on = (sx - sq.AnchorX) * dir * way;
                    // (On the way: between it and where it is going, a bound or less on.)
                    if (on < 3 || on > Tune.MindBound || (gx - sx) * dir * way < 0) continue;
                    if (Fieldcraft.FreePlaces(st, c, sq.Side, sq.Id) < (live.Count + 1) / 2) continue;
                    if (!Senses.Clear(st, sq, c, dir)) continue;
                    double d = JsMath.Hypot(sx - sq.AnchorX, c.Z - sq.AnchorZ);
                    if (d < bestD) { bestD = d; best = c.Id; }
                }
            }
            if (best >= 0)
            {
                sq.BoundCover = best;
                sq.BoundX = Fieldcraft.StopX(st.Cover[best], dir); sq.BoundZ = st.Cover[best].Z;
            }
            else if (total <= Tune.MindBound)
            {
                sq.BoundCover = sq.GoalCover;
                sq.BoundX = gx; sq.BoundZ = gz;
            }
            else
            {
                sq.BoundCover = -1;
                sq.BoundX = sq.AnchorX + (gx - sq.AnchorX) / total * Tune.MindBound;
                sq.BoundZ = sq.AnchorZ + (gz - sq.AnchorZ) / total * Tune.MindBound;
            }
        }

        /// <summary>Is the half that is moving at its bound: every man of it at his place, or down and pinned?</summary>
        private static bool HalfThere(SimState st, Squad sq, IReadOnlyList<Man> live, double dir, Cover to, double tx, double tz)
        {
            int n = 0;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                if (Half(m, live.Count) != sq.Mover) continue;
                n++;
                if (m.Pin >= Tune.PinStop) continue;
                double px = to != null && m.PlaceCover == to.Id && m.Place >= 0 ? Fieldcraft.PlaceOf(to, m.Place, dir).X : tx;
                if (m.Nook && m.Place >= 0) px = Fieldcraft.PlaceOf(st.Cover[m.PlaceCover], m.Place, dir).X;
                if (Math.Abs(m.X - px) > Tune.MindThere) return false;
            }
            return n > 0;
        }

        /// <summary>Which half a man is in: the lead element (the first half by rank) or the rest.</summary>
        private static int Half(Man m, int men) => m.Rank < (men + 1) / 2 ? 0 : 1;

        /// <summary>Which half a man is in (for Formation: the lead team, or the other).</summary>
        internal static int HalfOf(Man m, int men) => Half(m, men);

        /// <summary>Is it his half's turn to stay where he is, down, and fire?</summary>
        public static bool Stays(SimState st, Squad sq, Man m)
            => (sq.Way == Way.Bound || sq.Way == Way.Withdraw || (st.Overwatch && sq.Way == Way.Assault && sq.Men >= Tune.LeapMen)) && Half(m, sq.Men) != sq.Mover
               // (Refuse: and a man turned to his squad's flank.)
               || (st.Refuse && Refuse.Turned(m));

        [ThreadStatic] private static List<Man> _byRank;

        /// <summary>Where each man should be: his place in the cover it is going to, a line abreast in the open, or his file on the march.</summary>
        private static void Places(SimState st, Squad sq, IReadOnlyList<Man> live, Cover tc, double dir, List<Slot> into)
        {
            into.Clear();
            // `StopX` is the front of the cover whoever holds the front of it. Making the squad's stop the
            // frontmost place it can actually have (a `StopX(st, c, dir, side, squad)` over `FirstPlace`, used
            // at all eleven sites in this file) is the most principled of the attempts and measures worse on its
            // own — turning about 26.5 -> 30.8, crossing 9.6 -> 12.5 — and 27.2 / 10.1 stacked with the rest.
            // PLAN.md §12.70.
            bool near = tc != null && (Math.Abs(sq.AnchorX - Fieldcraft.StopX(tc, dir)) < tc.Length + 4 + (st.Settle && sq.NearCover == tc.Id ? Tune.SettleNear : 0)
                                       || sq.Way == Way.Run || sq.Way == Way.Withdraw);
            // (Settle: near a cover, it is near it till it is SettleNear further off again. A squad's anchor goes with its men, who
            // go forward to a place in it and back to their file: it was near and not near by turns. PLAN §12.201.)
            if (st.Settle) sq.NearCover = near ? tc.Id : -1;
            // Skirt: a place a carrier stands on is nobody's, and the man at its gun wants none.
            if (st.Skirt) Skirt.Leave(st, live);
            bool there = tc != null && Settle.There(st, sq, live, tc, dir);
            if (near)
            {
                var byRank = _byRank ??= new List<Man>(Tune.SquadMax);
                byRank.Clear();
                for (int i = 0; i < live.Count; i++) if (!Stays(st, sq, live[i]) && !Skirt.On(st, live[i])) byRank.Add(live[i]);
                // (The man furthest on takes the front place, and so on back: nobody crosses another for his place.)
                //
                // Keying this on his rank instead — which is what `Fieldcraft.Slots` does, and it turns about a
                // seventh as often per cover taken — is a real trade, not an improvement: crossing a squadmate 9.6 a
                // minute -> 8.2, turning about 26.5 -> 30.0. The rank key keeps the file's order, so nobody crosses
                // for a place; the X key sends the man furthest on to the frontmost place, so nobody walks as far
                // back. Dealing on the rank key *and* as soon as there is a cover to go to (hoisting this block out
                // of `near`, below): 29.9 / 7.8. Neither dominates. PLAN.md §12.70.
                byRank.Sort((a, b) => a.X * dir != b.X * dir ? (b.X * dir).CompareTo(a.X * dir) : a.Id.CompareTo(b.Id));
                for (int i = 0; i < byRank.Count; i++)
                {
                    var m = byRank[i];
                    if (m.PlaceCover == tc.Id && m.Place >= 0) continue;
                    // (A place in cover beside it, taken because there was none in it, he keeps while the squad is there.)
                    if (there && m.PlaceCover >= 0 && m.Place >= 0 && Beside(st, tc, st.Cover[m.PlaceCover], dir)) continue;
                    // (Nook: nor one he found, while he is pinned there or there is none for him in it.)
                    if (m.Nook && m.Place >= 0 && (m.Pin >= Tune.PinDrop * 0.5 || Fieldcraft.FreePlaces(st, tc, sq.Side, -1) == 0)) continue;
                    m.Place = -1; m.PlaceCover = -1;
                    // The lowest free place, and deliberately not the nearest one.
                    //
                    // `PlaceOf` deals the places front first and the sort above puts the man furthest
                    // on at the head of this list, so lowest-free-index is what keeps the squad in its
                    // order: each man takes the frontmost place left, which is behind the man in front
                    // of him. Giving each man the free place nearest *him* was tried and is worse — a
                    // man at the back who happens to stand nearer a front place takes it and crosses
                    // everyone. Measured (`simcs muddle 3 2400 12 <flags> mind`): crossing a squadmate
                    // 9.6 a minute became 12.9, and turning about 26.5 became 34.4.
                    // Letting a man who is *already standing inside* the cover take the nearest free place instead
                    // (a narrower form of the dead end above, aimed only at the men who overshot) is the worst of the
                    // lot: turning about 26.5 -> 31.9, crossing 9.6 -> 12.0, and standing on a friend 1.4 -> 3.6
                    // man-seconds a minute, because two men then want the same place from opposite sides.
                    for (int k = 0; k < tc.Capacity; k++)
                    {
                        if (Fieldcraft.Taken(st, tc, sq.Side, k, m)) continue;
                        m.Place = k; m.PlaceCover = tc.Id;
                        break;
                    }
                }
                // No place left in it: one in cover beside it, the nearest first (once the squad is there: not on its way).
                for (int i = 0; i < byRank.Count && there; i++)
                {
                    var m = byRank[i];
                    if (m.Place >= 0) continue;
                    double bestD = double.PositiveInfinity;
                    for (int ci = 0; ci < st.Cover.Count; ci++)
                    {
                        var c = st.Cover[ci];
                        if (c.Id == tc.Id || !Beside(st, tc, c, dir)) continue;
                        double d = Math.Abs(c.X - tc.X);
                        if (d >= bestD) continue;
                        for (int k = 0; k < c.Capacity; k++)
                        {
                            if (Fieldcraft.Taken(st, c, sq.Side, k, m)) continue;
                            m.Place = k; m.PlaceCover = c.Id; bestD = d;
                            break;
                        }
                    }
                }
            }
            double laneZ = st.Lanes[sq.Lane];
            // The two formations below are files, one behind the cover and one in the open, and they were rows of
            // four abreast until §12.71. That one change is worth more than the ten fixes of §12.70 put together:
            // on 36 seeds of the firebase, turning about 30.3 a minute -> 24.8, crossing a squadmate 10.3 -> 4.8
            // (below the six rules' own 4.8), point blank 1.0 man-seconds -> 0.4; on Rice Fields crossing 14.9 ->
            // 8.2. `Fieldcraft.Slots` has always kept its place-less men in file and turns about a seventh as often
            // per cover taken, which is what pointed here. The cost is bunching 11% -> 20% (the six rules: 33%).
            //
            // BOTH have to be files. Measured, 12 seeds, against 26.5 turned about / 9.6 crossed: file behind cover
            // and abreast in the open 31.8 / 8.7; abreast behind cover and file in the open 29.6 / 6.5; both in file
            // 23.9 / 4.2. Each half alone is worse than doing nothing, because the two formations hand men to each
            // other and a man who changes formation changes geometry twice.
            //
            // AND DO NOT WIDEN THE INTERVAL. `Cohesion.Gap` is 1.3 m halted, which is inside the 1.5 m a squadmate
            // counts as bunched at, so widening it looks free. At 2.0 m bunching falls 20% -> 15% and standing on a
            // friend 2.3 -> 1.3 man-seconds, but turning about goes 24.8 -> 34.3; at `MindRow` 3.0 m it goes to 43.5
            // with `along the lane` alone at 23.2. It is the running count: when a man ahead of him takes a place,
            // everyone behind shifts one interval, and the damage is the size of the interval. The churn has to go
            // before the interval can grow — and not by numbering the file on his rank (31.3) or his number in the
            // squad (31.2), both measured worse, because both leave holes the file never closes.
            //
            // The two formations number the men as the loop meets them. Keying them on his rank
            // instead was tried, on the reasoning that the running count shifts a man a column whenever
            // a place is taken or freed; it is worse, because ranks are closed up when a man dies and
            // that moves every man behind him a column at once. Measured: turning about 26.5 a minute
            // became 34.4. Keying them on his *number* in the squad (`m.Id - first`, which is what
            // `Fieldcraft.Slots` uses and which shifts neither way) is worse again: 31.2, crossing 9.0.
            // These rows of four abreast are nonetheless where `across the lane` 0.2 -> 3.2 comes from;
            // Fieldcraft keeps its place-less men in a single file behind the cover. PLAN.md §12.70.
            // The file is numbered in `live` order, which is rank order. Numbering it by where each man actually is
            // instead — front first, so that it agrees with the places, which ARE dealt front-to-back by his X — was
            // the obvious next thing and is worse: 36 seeds, turning about 24.8 a minute -> 28.2, crossing 4.8 -> 5.4,
            // bunched 20% -> 25%. It does fix the two small ones (point blank 0.4 -> 0.2 man-seconds, standing on a
            // friend 2.3 -> 1.0), so it is a trade and not a dead end, but not one worth the headline. PLAN §12.71b.
            int waiting = 0, open = 0;
            // Formation: in contact in the open, on line, the two teams side by side (each man's number across the lane).
            bool line = Formation.OnLine(st, sq);
            var lineOf = line ? Formation.Deal(live) : null;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                // His half stays: where he is, down, firing. (Skirt: and so does the man at a carrier's gun, on it.)
                if (Stays(st, sq, m) || Skirt.On(st, m)) { m.GoKind = 1; into.Add(new Slot { X = m.X, Z = m.Z, InCover = m.Cover >= 0 }); continue; }
                if (near && m.PlaceCover >= 0 && m.Place >= 0 && (m.PlaceCover == tc.Id || (there && Beside(st, tc, st.Cover[m.PlaceCover], dir))))
                {
                    // (Every other place a little to the side: two men lying down lie side by side, not head to feet.)
                    var at = Fieldcraft.PlaceOf(st.Cover[m.PlaceCover], m.Place, dir, (m.Place % 2 == 0 ? -1 : 1) * Tune.MindSide);
                    at.InCover = true;
                    m.GoKind = (byte)(m.PlaceCover == tc.Id ? 2 : 3);
                    into.Add(at);
                    continue;
                }
                if (near)
                {
                    // No place left for him: he waits behind it, in his file (Fieldcraft.Slots does the same).
                    m.GoKind = 4;
                    double back = tc.X - dir * (tc.Length * 0.5 + 1.8 + waiting * Cohesion.Gap(st, sq));
                    into.Add(new Slot
                    {
                        X = st.Settle ? Settle.Dry(st, sq.Lane, back) : back,
                        Z = Clamp(tc.Z + FileZ(sq) + Fieldcraft.SideOf(m.Rank), laneZ),
                    });
                    waiting++;
                    continue;
                }
                if (sq.Way == Way.March)
                {
                    // Laying this out from the place each man will hold, carried forward of the cover by the
                    // anchor's remaining lead — so that his slot only ever moves the way he is already going —
                    // changes *nothing at all*, byte for byte against dealing the places early alone. §12.69
                    // blamed this line for the turning about and it is not the code path: by the time a squad is
                    // near enough to have places dealt it is in `Way.Hold`, not `Way.March`. See PLAN.md §12.70
                    // for what `simcs follow` shows instead, and do not spend another session here.
                    //
                    // On the march, his file.
                    m.GoKind = 5;
                    into.Add(new Slot { X = sq.AnchorX - dir * m.Rank * Cohesion.Gap(st, sq), Z = sq.AnchorZ + FileZ(sq) + Fieldcraft.SideOf(m.Rank) });
                    continue;
                }
                // Formation: on line.
                if (line)
                {
                    open++;
                    m.GoKind = 6;
                    var at = Formation.Place(st, sq, lineOf[m.Id], live.Count, dir, FileZ(sq));
                    // (Holding in the open, a man near his place stays where he is, unless one of his own is in his line of fire there.)
                    if (sq.Way == Way.Hold && tc == null && JsMath.Hypot(at.X - m.X, at.Z - m.Z) <= Tune.MindHere && !Formation.Masked(live, m, m.X, m.Z, dir)
                        && !Settle.GoesOn(st, m))
                    { if (!st.Nook) at = new Slot { X = m.X, Z = m.Z }; m.GoKind = 7; }   // (Nook lays him down.)
                    into.Add(at);
                    continue;
                }
                // In the open: a line abreast across the lane, rows of four, the lead men in front.
                {
                    int k = open++;
                    m.GoKind = 6;
                    var at = new Slot
                    {
                        X = sq.AnchorX - dir * k * Cohesion.Gap(st, sq),
                        Z = Clamp(sq.AnchorZ + FileZ(sq) + Fieldcraft.SideOf(m.Rank), laneZ),
                    };
                    // (Holding in the open, a man near his place in the file goes down where he is. Walking and crawling to it
                    // under fire, the mind's men did not fire: 25.6 man-seconds a minute of them moving while their squad held.)
                    // (Settle: but not at the end of a trench, from where Spread sends him back onto its lip: he goes on to his place.
                    // Sent back three metres and on again, tick about, he shuffled there as long as his squad held. PLAN §12.201.)
                    if (sq.Way == Way.Hold && tc == null && JsMath.Hypot(at.X - m.X, at.Z - m.Z) <= Tune.MindHere && !Settle.GoesOn(st, m))
                    { if (!st.Nook) at = new Slot { X = m.X, Z = m.Z }; m.GoKind = 7; }   // (Nook lays him down.)
                    into.Add(at);
                }
            }
            // Nook: a man who is to stop in the open takes the cover by him, if there is a place in it.
            if (st.Nook) Nook.Take(st, sq, live, into, dir);
            // Spread: and nobody without a place in a trench piles at its end; he goes on its lip.
            if (st.Spread) Spread.Bank(st, sq, live, into, dir, laneZ);
            // Settle: and a file goes past a trench others of its side are in, not through it.
            if (st.Settle) Settle.Past(st, sq, live, into);
        }

        /// <summary>
        /// Is that cover beside this one: in its lane, its nearer end within MindSpill of it, not wrecked, and no further
        /// toward the enemy (a man with no place in his squad's cover is not sent on ahead of it, alone)?
        /// </summary>
        private static bool Beside(SimState st, Cover tc, Cover c, double dir)
        {
            if (c.Id == tc.Id) return true;
            if (Math.Abs(c.Z - tc.Z) > 4.5 || (st.Strike && c.Wrecked)) return false;
            if ((Fieldcraft.StopX(c, dir) - Fieldcraft.StopX(tc, dir)) * dir > 2) return false;
            return Math.Abs(c.X - tc.X) - (c.Length + tc.Length) * 0.5 <= Tune.MindSpill;
        }

        private static double Clamp(double z, double laneZ) => Math.Max(laneZ - Tune.MindWide, Math.Min(laneZ + Tune.MindWide, z));

        private static double FileZ(Squad sq) => sq.File == 0 ? -Tune.FileGap : sq.File == 1 ? Tune.FileGap : 0;

        /// <summary>Metres along the lane to the nearest enemy the squad knows of ahead of it; huge if none.</summary>
        private static double Gap(SimState st, Squad sq, double dir)
        {
            double near = double.PositiveInfinity;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var e = st.Men[i];
                if (!e.Alive || e.Side == sq.Side || !Senses.Remembers(st, sq, e)) continue;
                if (Math.Abs(e.Z - st.Lanes[sq.Lane]) > 6.5) continue;
                double ahead = (e.X - sq.AnchorX) * dir;
                if (ahead >= 0 && ahead < near) near = ahead;
            }
            return near;
        }

        // --- the man --------------------------------------------------------------------------

        /// <summary>Down, in a fight, and his place a few paces off: he crawls to it (flat, at a crawl), rather than get up for it.</summary>
        public static bool Crawls(SimState st, Man m, Squad sq, double away)
            => m.Posture == Posture.Prone && away > Tune.SetOff && away <= Tune.MindCrawl && sq.Way != Way.March && sq.Way != Way.Run && sq.Order != Order.Fallback
               // (Pinned, or with his squad crawling. Not pinned, he gets up for a place more than a pace or two off, as he does
               // with the mind off (Gunnery): crawling to any place within MindCrawl, the mind's men spent 19.9 man-seconds a
               // minute crawling with a target in front of them, against 0.8, a third of it going in. PLAN §12.75.)
               && (m.Pin >= Tune.PinDrop || sq.Way == Way.Crawl
                   // (Formation: holding in the open, a man down shifts to his place on the line on his belly.)
                   || (st.Formation && sq.Way == Way.Hold && m.GoKind == 6));

        /// <summary>
        /// How he carries himself (in place of MoveMan's posture rules): moving, on his feet (a crawl, flat; a sapper
        /// unseen, bent double); at his place, on a knee behind cover, flat in the open, a machine-gunner or a sniper flat
        /// either way; out of contact, on his feet, a knee at a long halt; pinned, down.
        /// </summary>
        public static Posture Carry(SimState st, Man m, Squad sq, double away, bool quarry, bool stalking)
        {
            if (m.Pin >= Tune.PinStop) return Posture.Prone;
            if (quarry || sq.Way == Way.Run) return Posture.Standing;
            if (sq.Way == Way.Crawl) return Posture.Prone;
            if (stalking) return Posture.Crouched;
            if (away > Tune.Arrive && m.Cover != m.PlaceCover && Nook.Goes(st, m, away)) return Nook.Carry(m);
            // Down, a few paces from his place: he crawls to it, he does not get up for it.
            if (Crawls(st, m, sq, away)) return Posture.Prone;
            bool there = away <= Tune.SetOff;
            if (!there) return m.Pin >= Tune.PinDrop && away <= Tune.MindCrawl ? Posture.Prone : Posture.Standing;
            bool fight = sq.Task != SquadTask.March || Senses.InContact(sq) || (st.Refuse && Refuse.Turned(m));
            if (!fight) return m.Rest >= Tune.RestToKneelQuiet * 4 ? Posture.Crouched : Posture.Standing;
            // Refuse: turned to the flank, on a knee: flat, he would not see over the bank between the lanes.
            if (st.Refuse && Refuse.Turned(m)) return m.Pin >= Tune.PinDrop && m.Cover < 0 ? Posture.Prone : Posture.Crouched;
            bool gun = st.Arms && (m.Weapon == Weapon.M60 || m.Weapon == Weapon.Rpd || m.Weapon == Weapon.Sniper);
            if (m.Pin >= Tune.PinDrop) return m.Cover >= 0 ? Posture.Crouched : Posture.Prone;
            return gun || m.Cover < 0 ? Posture.Prone : Posture.Crouched;
        }
    }
}
