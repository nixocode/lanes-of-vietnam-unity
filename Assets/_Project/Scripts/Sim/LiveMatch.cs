using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    public enum CommandKind { Order, Buy, Lever, Take, Release, Steer, Rally, Aim, Reload, Throw, God, Dig, Build }

    /// <summary>
    /// Something a player asked for. Commands are queued and applied at the
    /// start of the next tick, never in the middle of one, so a match is a
    /// pure function of (seed, plans, commands) and the command log replays it.
    /// </summary>
    public struct Command
    {
        public CommandKind Kind;
        public Side Side;

        /// <summary>Order: the squad, and the order (null hands it back to the plan).</summary>
        public int Squad;
        public Order? Order;

        /// <summary>Buy: which card, into which lane, aimed where along X.</summary>
        public string Card;
        public int Lane;
        public double AimX;

        public static Command OrderSquad(Side side, int squad, Order? order)
            => new Command { Kind = CommandKind.Order, Side = side, Squad = squad, Order = order };

        /// <summary>Build: what (Work), in the lane given, at x (Dx); Squad: who is asked first (-1: the nearest).</summary>
        public WorkKind Work;
        public static Command Build(Side side, WorkKind work, int lane, double x, int squad = -1)
            => new Command { Kind = CommandKind.Build, Side = side, Work = work, Lane = lane, Dx = x, Squad = squad };
        public static Command DigIn(Side side, int squad) => new Command { Kind = CommandKind.Dig, Side = side, Squad = squad };

        /// <summary>Lever: the position (a cover id), and where the side's lever on it goes (MatchOptions.Fieldcraft).</summary>
        public int Cover;
        public Lever Lever;

        public static Command Buy(Side side, string card, int lane, double aimX)
            => new Command { Kind = CommandKind.Buy, Side = side, Card = card, Lane = lane, AimX = aimX };

        /// <summary>Buy: sent to a post up high (MatchOptions.Vantage), by its number from 1; 0 is the lane, as ever.</summary>
        public int PostNo;

        public static Command BuyTo(Side side, string card, int post)
            => new Command { Kind = CommandKind.Buy, Side = side, Card = card, PostNo = post + 1 };

        public static Command SetLever(Side side, int cover, Lever lever)
            => new Command { Kind = CommandKind.Lever, Side = side, Cover = cover, Lever = lever };

        /// <summary>Take, Steer (MatchOptions.Possess): the man taken; the way he is steered (sim x and z), whether he runs, how he carries himself.</summary>
        public int Man;
        public double Dx, Dz;
        public bool Run;
        public Posture Stance;
        /// <summary>Rally: "on me" on (true) or off for the squad of the man the side has taken.</summary>
        public bool On;

        public static Command Take(Side side, int man) => new Command { Kind = CommandKind.Take, Side = side, Man = man };
        public static Command Release(Side side) => new Command { Kind = CommandKind.Release, Side = side };
        /// <summary>Steer: how much faster than his own pace he goes (0, unsaid, is 1): <see cref="Man.Haste"/>.</summary>
        public double Haste;
        public static Command Steer(Side side, double dx, double dz, bool run, Posture stance, double haste = 1)
            => new Command { Kind = CommandKind.Steer, Side = side, Dx = dx, Dz = dz, Run = run, Stance = stance, Haste = haste };
        public static Command Rally(Side side, bool on) => new Command { Kind = CommandKind.Rally, Side = side, On = on };

        /// <summary>Aim (MatchOptions.Possess, stage 2): how the man is to hold his rifle, and whether he is firing. Aim and Throw: the point (Dx, Dz, sim x and z).</summary>
        public Sight Sights;
        public bool Trigger;

        /// <summary>Aim: the enemy under the crosshair (Man, -1 for nobody) and how far off his chest it is (m).</summary>
        public double Off;

        public static Command Aim(Side side, double x, double z, Sight sights, bool trigger, int at = -1, double off = 0)
            => new Command { Kind = CommandKind.Aim, Side = side, Dx = x, Dz = z, Sights = sights, Trigger = trigger, Man = at, Off = off };
        public static Command Reload(Side side) => new Command { Kind = CommandKind.Reload, Side = side };
        public static Command Throw(Side side, double x, double z) => new Command { Kind = CommandKind.Throw, Side = side, Dx = x, Dz = z };
        /// <summary>God (for testing, PLAN §12.170): the man the side walks cannot be killed while it is on.</summary>
        public static Command God(Side side, bool on) => new Command { Kind = CommandKind.God, Side = side, On = on };
    }

    /// <summary>
    /// A match being played: the state, its random stream, and the commands
    /// that have been applied to it. This is what the view steps at 20 Hz.
    /// </summary>
    public sealed class LiveMatch
    {
        public readonly MatchOptions Options;
        public readonly SimState State;
        private readonly Rng _rng;
        private readonly Dictionary<int, int> _original;
        private readonly List<Command> _pending = new List<Command>();

        public struct Applied
        {
            public int Tick;
            public Command Command;
            public bool Accepted;
        }

        /// <summary>Every command applied, with the tick it took effect before.</summary>
        public readonly List<Applied> Log = new List<Applied>();

        public LiveMatch(MatchOptions options)
        {
            Options = options;
            State = Match.Create(options);
            _rng = new Rng(options.Seed).Fork("sim");
            _original = Match.OriginalStrengths(State);
        }

        public int Cap => Options.MaxTicks ?? Tune.MaxTicks;

        /// <summary>
        /// The event count after this tick's commands were applied and before
        /// the tick itself ran: events from here on are the tick's own.
        /// </summary>
        public int TickEventsFrom { get; private set; }

        public void Issue(Command c) => _pending.Add(c);

        /// <summary>Apply any queued commands, then advance one tick.</summary>
        public void Step()
        {
            if (State.Over) { _pending.Clear(); return; }
            for (int i = 0; i < _pending.Count; i++)
            {
                var c = _pending[i];
                Log.Add(new Applied { Tick = State.Tick + 1, Command = c, Accepted = Apply(c) });
            }
            _pending.Clear();
            TickEventsFrom = State.Events.Count;
            Match.Step(State, Options.Us, Options.Vc, _rng, _original, Cap);
        }

        private bool Apply(Command c)
        {
            switch (c.Kind)
            {
                case CommandKind.Lever:
                    return Fieldcraft.SetLever(State, c.Side, c.Cover, c.Lever);

                // MatchOptions.Possess: the man the player walks, and his squad "on me".
                case CommandKind.Take: return Possess.Take(State, c.Side, c.Man);
                case CommandKind.Release: return Possess.Release(State, c.Side);
                case CommandKind.Steer: return Possess.Steer(State, c.Side, c.Dx, c.Dz, c.Run, c.Stance, c.Haste);
                case CommandKind.Rally: return Possess.SetRally(State, c.Side, c.On);
                case CommandKind.Aim: return Possess.Aim(State, c.Side, c.Dx, c.Dz, c.Sights, c.Trigger, c.Man, c.Off);
                case CommandKind.Reload: return Possess.Reload(State, c.Side);
                case CommandKind.Throw: return Possess.Throw(State, c.Side, c.Dx, c.Dz);
                case CommandKind.God: return Possess.SetGod(State, c.Side, c.On);

                // MatchOptions.Works: a squad digs in where it is.
                case CommandKind.Build: return Building.Order(State, c.Side, c.Work, c.Lane, c.Dx, c.Squad);
                case CommandKind.Dig: return Digging.Begin(State, c.Side, c.Squad);

                case CommandKind.Order:
                    if (c.Squad < 0 || c.Squad >= State.Squads.Count) return false;
                    // A player commands his own side only.
                    if (State.Squads[c.Squad].Side != c.Side) return false;
                    return Match.OrderSquad(State, c.Squad, c.Order);

                case CommandKind.Buy:
                    var card = Deck.Find(c.Side, c.Card);
                    if (card == null) return false;
                    int before = State.Squads.Count;
                    bool ok = Deck.Buy(State, c.Side, card, c.Lane, _rng, c.AimX, c.PostNo - 1);
                    // A bought squad's strength is recorded when it arrives, so it
                    // can break like any other. The original only caught up on
                    // this at the next reinforcement check, up to six seconds
                    // later, by which time the squad could already be half dead
                    // and would be measured against that.
                    for (int i = before; i < State.Squads.Count; i++)
                    {
                        _original[State.Squads[i].Id] = Squads.Roster(State, State.Squads[i].Id).Count;
                    }
                    return ok;
            }
            return false;
        }

        /// <summary>Replay a match from its seed, plans and command log.</summary>
        public static LiveMatch Replay(MatchOptions options, IReadOnlyList<Applied> log)
        {
            var m = new LiveMatch(options);
            int k = 0;
            while (!m.State.Over && m.State.Tick < m.Cap)
            {
                while (k < log.Count && log[k].Tick == m.State.Tick + 1) m.Issue(log[k++].Command);
                m.Step();
            }
            return m;
        }
    }
}
