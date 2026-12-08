using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// Field orders: brief §7's guided objectives, one line of HUD at a time —
    /// <c>ORDERS 2/5 — SET PUNJI STAKES IN THEIR PATH [Q]</c>.
    ///
    /// Ported from the 2D game's GUIDES (js/data.js), adapted to this
    /// simulation. Two rules carried over, because they are the point:
    ///
    /// <list type="bullet">
    /// <item><b>Guidance, never a gate.</b> Nothing here can block an action
    /// or decide a match. A player who ignores every order can still win.</item>
    /// <item><b>Each completes on something that happened</b> — a mark the
    /// player's own action raised, or a fact read from the simulation — never
    /// on a timer. Marks can arrive out of order and are remembered, so a
    /// player who calls artillery early is not asked to again later.</item>
    /// </list>
    ///
    /// The bracketed key is the hotkey of the card that does the thing. (A position's lever is pulled on its plate,
    /// which opens under the pointer, or with J and G: H held a position until Day 4, PLAN §12.80, and is the sheet of
    /// the keys now.)
    /// </summary>
    public sealed class FieldOrders
    {
        public sealed class Step
        {
            public string Text;
            /// <summary>Done when this mark has been raised...</summary>
            public string Mark;
            /// <summary>...or when this is true of the simulation.</summary>
            public Func<SimState, bool> Done;
        }

        public static IReadOnlyList<Step> For(Side side) => side == Side.Us ? Us : Vc;

        /// <summary>A scenario's own orders for the side, where it has them; else the side's.</summary>
        public static IReadOnlyList<Step> For(Scenario scenario, Side side)
        {
            if (scenario == Scenarios.TheWire && side == Side.Us) return Wire;
            if (scenario == Scenarios.FirstLight && side == Side.Us) return Light;
            if (scenario == Scenarios.TheCrossing && side == Side.Us) return Crossing;
            if (scenario == Scenarios.TheDikes && side == Side.Vc) return Dikes;
            if (scenario == Scenarios.TheSappers && side == Side.Us) return Sappers;
            return For(side);
        }

        // The Wire: a siege. Dig in, use what the firebase has, and be there when the clock runs out.
        private static readonly Step[] Wire =
        {
            new Step { Text = "DEPLOY A RIFLE SQUAD INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "HOLD A STRONGPOINT: HOLD ON ITS PLATE [J]", Mark = "lever:hold" },
            new Step { Text = "CALL A FIRE MISSION ON THEIR ADVANCE [Q]", Mark = "call:us-arty" },
            new Step { Text = "PUT A TEAM UP THE WATCHTOWER", Done = st => Any(st, m => m.Side == Side.Us && m.High > 0) },
            new Step { Text = "ONE MINUTE MORE", Done = st => st.ClockTicks > 0 && Match.ClockLeft(st) <= 60 },
            new Step { Text = "HOLD", Done = st => st.Over },
        };

        // The Sappers (PLAN §12.125): a siege at night. Man the positions, keep the sappers out of them, hold till dawn.
        private static readonly Step[] Sappers =
        {
            new Step { Text = "DEPLOY A RIFLE SQUAD INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "HOLD A STRONGPOINT: HOLD ON ITS PLATE [J]", Mark = "lever:hold" },
            new Step { Text = "WATCH FOR MUZZLE FLASHES: FIRE ON THEM", Done = st => Any(st, m => m.Side == Side.Vc && m.Pin >= Tune.PinDrop) },
            new Step { Text = "CALL A FIRE MISSION ON THE WIRE [Q]", Mark = "call:us-arty" },
            new Step { Text = "ONE MINUTE TO FIRST LIGHT", Done = st => st.ClockTicks > 0 && Match.ClockLeft(st) <= 60 },
            new Step { Text = "HOLD", Done = st => st.Over },
        };

        // First Light: an assault. Fire on the line, then go in, and have all three of its positions at once (the firebase's
        // third lane, PLAN §12.124).
        private static readonly Step[] Light =
        {
            new Step { Text = "DEPLOY A RIFLE SQUAD INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "PUT FIRE ON THEIR LINE", Done = st => Any(st, m => m.Side == Side.Vc && m.Pin >= Tune.PinDrop) },
            new Step { Text = "SMOKE THE GROUND IN FRONT OF IT [W]", Mark = "call:us-smoke" },
            new Step { Text = "OVER THE TOP: GO ON THEIR PLATE [G]", Mark = "lever:go" },
            new Step { Text = "TAKE A FOOTHOLD IN THEIR LINE", Done = st => Held(st) >= 1 },
            new Step { Text = "TAKE ALL THREE — AND HOLD THEM", Done = st => Match.Taken(st) },
        };

        // The Crossing (PLAN §12.113): an assault over the river. Fire on the west bank, smoke the ford, and have all
        // three of its positions at once.
        private static readonly Step[] Crossing =
        {
            new Step { Text = "DEPLOY A RIFLE SQUAD INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "PUT FIRE ON THE WEST BANK", Done = st => Any(st, m => m.Side == Side.Vc && m.Pin >= Tune.PinDrop) },
            new Step { Text = "SMOKE THE FORD BEFORE YOU WADE IT [W]", Mark = "call:us-smoke" },
            new Step { Text = "OVER THE TOP: GO ON THEIR PLATE [G]", Mark = "lever:go" },
            new Step { Text = "TAKE A FOOTHOLD ON THE WEST BANK", Done = st => Held(st) >= 1 },
            new Step { Text = "TAKE ALL THREE — AND HOLD THEM", Done = st => Match.Taken(st) },
        };

        // The Dikes (PLAN §12.114): the same river the other way. Over it, up the steps, and all three of their line at once.
        private static readonly Step[] Dikes =
        {
            new Step { Text = "DEPLOY A CELL INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "PUT FIRE ON THEIR LINE ON THE STEPS", Done = st => Any(st, m => m.Side == Side.Us && m.Pin >= Tune.PinDrop) },
            new Step { Text = "OVER THE TOP: GO ON THEIR PLATE [G]", Mark = "lever:go" },
            new Step { Text = "TAKE A FOOTHOLD ON THEIR LINE", Done = st => Held(st) >= 1 },
            new Step { Text = "TAKE ALL THREE — AND HOLD THEM", Done = st => Match.Taken(st) },
        };

        /// <summary>How many of an assault's positions the attacker has now.</summary>
        public static int Held(SimState st)
        {
            int n = 0;
            foreach (int id in st.Objectives) if (st.Cover[id].Owner == st.Attacker) n++;
            return n;
        }

        private static readonly Step[] Us =
        {
            new Step { Text = "DEPLOY A RIFLE SQUAD INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "HOLD A STRONGPOINT: HOLD ON ITS PLATE [J]", Mark = "lever:hold" },
            new Step { Text = "PUT FIRE ON THEIR LEAD ELEMENT", Done = st => Any(st, m => m.Side == Side.Vc && m.Pin >= Tune.PinDrop) },
            new Step { Text = "CALL A FIRE MISSION ON THEIR ADVANCE [Q]", Mark = "call:us-arty" },
            new Step { Text = "OVER THE TOP: GO ON THEIR PLATE [G]", Mark = "lever:go" },
            new Step { Text = "BREAK THEM", Done = st => st.Morale[(int)Side.Vc] < 0.4 },
        };

        // The reference image's own orders line is step two of this list.
        private static readonly Step[] Vc =
        {
            new Step { Text = "DEPLOY A CELL INTO A LANE [Z]", Mark = "deployed" },
            new Step { Text = "SET PUNJI STAKES IN THEIR PATH [Q]", Mark = "call:vc-punji" },
            new Step { Text = "BURY A MAN IN A SPIDER HOLE [E]", Mark = "call:vc-spider" },
            new Step { Text = "DIG A TUNNEL PAST THEIR LINE [R]", Mark = "call:vc-tunnel" },
            new Step { Text = "TAKE THE NEAR LANE — BLEED THEIR WILL", Done = st => Match.LaneControl(st)[0].side == Side.Vc },
        };

        private static bool Any(SimState st, Func<Man, bool> f)
        {
            foreach (var m in st.Men) if (m.Alive && f(m)) return true;
            return false;
        }

        private readonly Side _side;
        private readonly IReadOnlyList<Step> _steps;
        private readonly HashSet<string> _marks = new HashSet<string>();
        private readonly bool[] _done;

        public FieldOrders(Side side) : this(null, side) { }

        public FieldOrders(Scenario scenario, Side side)
        {
            _side = side;
            _steps = For(scenario, side);
            _done = new bool[_steps.Count];
        }

        public void Mark(string mark) => _marks.Add(mark);

        /// <summary>Re-evaluate against the state. Completed steps stay completed.</summary>
        public void Update(SimState st)
        {
            var steps = _steps;
            for (int i = 0; i < steps.Count; i++)
            {
                if (_done[i]) continue;
                var s = steps[i];
                if ((s.Mark != null && _marks.Contains(s.Mark)) || (s.Done != null && s.Done(st))) { _done[i] = true; _line = null; }
            }
        }

        public int Completed
        {
            get { int n = 0; foreach (var d in _done) if (d) n++; return n; }
        }

        public int Count => _done.Length;

        /// <summary>The line the HUD shows: the first order not yet done.</summary>
        public string Line
        {
            get
            {
                // Written once for each order, not once a frame.
                if (_line != null) return _line;
                var steps = _steps;
                for (int i = 0; i < steps.Count; i++)
                {
                    if (!_done[i]) return _line = $"ORDERS {i + 1}/{steps.Count} — {steps[i].Text}";
                }
                return _line = $"ORDERS {steps.Count}/{steps.Count} — CARRY ON";
            }
        }

        private string _line;
    }
}
