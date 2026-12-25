using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The player's squads, a column at the left of the picture (PLAN §12.80, Day 4: "there is no list of your squads,
    /// and orders are given only with 1, 2, 3 and 0"). A row a squad, in the order they were raised: its portrait, its
    /// men (a pip a man, lit while he lives), what it is doing, its lane, and its ammunition, a bar under it.
    ///
    /// A click on a row selects the squad and brings the camera to it; a second click soon after follows it, as Space
    /// does. The selected squad's row opens on its orders, a button each with the key that gives it:
    /// ADVANCE 1 · HOLD 2 · FALL BACK 3 · AUTO 0, the one it is under lit.
    ///
    /// It reads the simulation and never writes it: a row's click is the Commander's selection, an order button the
    /// Commander's order, the same calls the keys make. With more squads than the column has room for, every row
    /// is drawn on one line (it is "compact").
    /// </summary>
    public sealed class Roster
    {
        /// <summary>Seconds within which a second click on a row is a double click: the camera follows the squad.</summary>
        public const float DoubleClick = 0.4f;
        /// <summary>A row's height and the gap under it, panel pixels, in full and compact; the orders' bar's height.</summary>
        public const float RowHeight = 54f, CompactHeight = 26f, OrdersHeight = 34f, DigHeight = 31f;

        public readonly VisualElement Column;
        /// <summary>The rows, shown or not; the first <see cref="Count"/> are shown, a squad each.</summary>
        public readonly List<RosterRow> Rows = new List<RosterRow>();
        /// <summary>How many rows are shown.</summary>
        public int Count { get; private set; }
        /// <summary>The selected squad's orders, under its row.</summary>
        public readonly VisualElement OrderBar;
        /// <summary>The order buttons by id: "advance", "hold", "fallback", "auto".</summary>
        public readonly Dictionary<string, Button> OrderButtons = new Dictionary<string, Button>();
        /// <summary>Every row drawn on one line: more squads than the column has room for.</summary>
        public bool Compact { get; private set; }
        /// <summary>Raised when a row is clicked: the squad, and whether it was a double click.</summary>
        public event System.Action<int, bool> Clicked;

        private readonly GameRoot _root;
        private readonly Commander _cmd;
        private readonly List<List<Man>> _live = new List<List<Man>>();
        private readonly List<int> _raised = new List<int>();
        /// <summary>When each of the player's squads was last taken in the flank (MatchOptions.Flank): its row says so.</summary>
        private readonly Dictionary<int, int> _flankedAt = new Dictionary<int, int>();
        /// <summary>Each squad's name, made once: its card never changes.</summary>
        private readonly Dictionary<int, string> _titles = new Dictionary<int, string>();
        private int _eventsRead;
        private SimState _of;
        private int _clicked = -1;
        private float _clickedAt;
        private int _barAfter = -1;
        private Order? _orderShown;
        private bool _orderShownAny;

        public Roster(GameRoot root, Commander cmd, VisualElement parent)
        {
            _root = root;
            _cmd = cmd;
            Column = new VisualElement { name = "roster", pickingMode = PickingMode.Ignore };
            Column.AddToClassList("roster");
            parent.Add(Column);

            OrderBar = new VisualElement { name = "roster-orders" };
            OrderBar.AddToClassList("roster-orders");
            foreach (var (id, text, key, order) in new[]
                     {
                         ("advance", "ADVANCE", "1", (Order?)Order.Advance), ("hold", "HOLD", "2", Order.Hold),
                         ("fallback", "FALL BACK", "3", Order.Fallback), ("auto", "AUTO", "0", null),
                     })
            {
                var o = order;
                // (Not one takes the keyboard: every key is the game's own, Hud.AddButton.)
                var b = new Button(() => Give(o)) { name = $"order-{id}", focusable = false };
                b.AddToClassList("roster-order");
                var name = new Label(text) { pickingMode = PickingMode.Ignore }; name.AddToClassList("roster-order-name");
                var k = new Label(key) { pickingMode = PickingMode.Ignore }; k.AddToClassList("roster-order-key");
                b.Add(name); b.Add(k);
                OrderBar.Add(b);
                OrderButtons[id] = b;
            }
            // Works in a battle (Digging): what this squad would dig, how far along it is, or why it cannot, on its button.
            {
                var b = new Button(() => { if (_cmd != null && _cmd.enabled) _cmd.DigIn(); }) { name = "order-dig", focusable = false };
                b.AddToClassList("roster-order"); b.AddToClassList("roster-dig");
                _digName = new Label("DIG IN") { pickingMode = PickingMode.Ignore }; _digName.AddToClassList("roster-order-name");
                _digKey = new Label("5") { pickingMode = PickingMode.Ignore }; _digKey.AddToClassList("roster-order-key");
                b.Add(_digName); b.Add(_digKey);
                OrderBar.Add(b);
                OrderButtons["dig"] = b;
            }
            OrderBar.style.display = DisplayStyle.None;
            Column.Add(OrderBar);
            // (One row made now, hidden: a match that begins with none of your squads still has a row's text styles for
            // GlyphPrimer to draw under the card.)
            RowAt(0);
        }

        private readonly Label _digName, _digKey;
        private string _digSaid;

        /// <summary>The dig button's word: DIG IN and its cost; 40% while it is dug; why not, greyed, where it cannot be.</summary>
        private void ShowDig(SimState st, Squad sq)
        {
            var b = OrderButtons["dig"];
            b.style.display = st.Works ? DisplayStyle.Flex : DisplayStyle.None;
            if (!st.Works) return;
            var d = Digging.Offer(st, sq, out string why);
            bool begun = d != null && Digging.Cost(st, d) == 0;
            bool dear = d != null && !begun && st.Cp[(int)sq.Side] < Digging.Cost(st, d);
            bool at = begun && d.At && d.Squad == sq.Id;
            int part = begun ? Mathf.Clamp(100 * d.Done / Digging.Whole(d.Kind), 0, 99) : 0;
            string said = d == null ? why.ToUpperInvariant() : begun ? $"{part}%{(at ? "" : " · STOPPED")}" : $"5 · {Digging.Cost(st, d):0} CP";
            if (said == _digSaid && b.enabledSelf == (d != null && !dear)) return;
            _digSaid = said;
            _digName.text = d != null && d.Kind == WorkKind.Bunker ? "ROOF IT" : "DIG IN";
            _digKey.text = said;
            b.SetEnabled(d != null && !dear);
            b.EnableInClassList("on", at);
        }

        /// <summary>The row showing a squad, or null.</summary>
        public RosterRow RowOf(int squad)
        {
            for (int i = 0; i < Count; i++) if (Rows[i].Squad == squad) return Rows[i];
            return null;
        }

        /// <summary>Give the selected squad an order (null: its own judgement), as its key does.</summary>
        public void Give(Order? order)
        {
            if (_cmd == null || !_cmd.enabled) return;
            _cmd.Give(order);
        }

        /// <summary>
        /// A row clicked: the squad selected and the camera brought to it; twice in quick succession, the camera
        /// follows it. In a replay nobody is commanded: the camera only goes to it.
        /// </summary>
        public void Click(int squad)
        {
            var st = _root.Driver?.State;
            if (st == null || squad < 0 || squad >= st.Squads.Count) return;
            bool twice = _clicked == squad && Time.unscaledTime - _clickedAt < DoubleClick;
            _clicked = twice ? -1 : squad;
            _clickedAt = Time.unscaledTime;
            var rig = _root.CameraRig;
            bool command = _cmd != null && _cmd.enabled;
            if (command) _cmd.SelectSquad(squad);
            if (twice && command) _cmd.FollowSelected();
            else if (rig != null && rig.Follow == null) rig.Focus((float)st.Squads[squad].AnchorX);
            Clicked?.Invoke(squad, twice);
        }

        /// <summary>A squad's lane in a word, or where it is up: NEAR, FAR; NEAR, MIDDLE, BACK; TOWER.</summary>
        public static string LaneWord(SimState st, Squad sq)
        {
            if (st.Vantage && Vantage.Of(st, sq) != null) return "TOWER";
            int lanes = st.Lanes.Length, lane = sq.Lane;
            return lane == 0 ? "NEAR" : lane == lanes - 1 ? (lanes > 2 ? "BACK" : "FAR") : lanes == 3 ? "MIDDLE" : LaneNumbers[Mathf.Clamp(lane, 0, LaneNumbers.Length - 1)];
        }

        private static readonly string[] LaneNumbers = { "LANE 1", "LANE 2", "LANE 3", "LANE 4", "LANE 5", "LANE 6" };

        /// <summary>
        /// What a squad is doing, in a word or two, for its row (the plan's HOLDING, ADVANCING, PINNED, FLANKED); and
        /// whether it is bad news, which is drawn in the alarm's colour. The tag over the squad says it at more length
        /// (<see cref="SquadTags.Doing"/>).
        /// </summary>
        public static string Word(SimState st, Squad sq, IReadOnlyList<Man> live, bool flanked, out bool alarm)
        {
            alarm = false;
            double pin = 0;
            for (int i = 0; i < live.Count; i++) pin += live[i].Pin;
            pin = live.Count > 0 ? pin / live.Count : 0;
            if (flanked) { alarm = true; return "FLANKED"; }
            if (st.Vantage && Vantage.Of(st, sq) != null)
            {
                if (sq.Leaving) return "COMING DOWN";
                bool up = false;
                for (int i = 0; i < live.Count; i++) up |= Vantage.Up(live[i]);
                if (!up) return "CLIMBING";
                if (pin >= Tune.PinStop) { alarm = true; return "PINNED"; }
                return "ON THE TOWER";
            }
            if (sq.Order == Order.Fallback) { alarm = true; return "FALLING BACK"; }
            if (pin >= Tune.PinStop) { alarm = true; return "PINNED"; }
            if (!st.Senses) return sq.Order == Order.Hold ? "HOLDING" : "ADVANCING";
            bool held = sq.Target >= 0 && sq.Target < st.Cover.Count && Fieldcraft.LeverOf(st.Cover[sq.Target], sq.Side) == Lever.Hold;
            switch (sq.Task)
            {
                case SquadTask.Contact: alarm = true; return "CONTACT";
                case SquadTask.Firefight: return held || sq.Order == Order.Hold ? "HOLDING · FIRING" : "FIGHTING";
                case SquadTask.Close: return "CLOSING";
                case SquadTask.Assault: return "GOING IN";
                case SquadTask.Withdraw: alarm = true; return "FALLING BACK";
                case SquadTask.Regroup: return "SPENT";
                default: return held || sq.Order == Order.Hold ? "HOLDING" : sq.Halted ? "WAITING" : "ADVANCING";
            }
        }

        /// <summary>
        /// The share of its magazines a squad has in them (MatchOptions.Ammo; a launcher's: of the rounds it carried),
        /// and how many of its men are reloading. 1 and none without the rule.
        /// </summary>
        public static float Ammunition(SimState st, IReadOnlyList<Man> live, out int reloading)
        {
            reloading = 0;
            if (!st.Ammo || live.Count == 0) return 1f;
            double have = 0, full = 0;
            for (int i = 0; i < live.Count; i++)
            {
                var m = live[i];
                int mag = Sim.Ammo.Of(st, m).Magazine;
                if (mag <= 0) continue;
                full += mag;
                have += Mathf.Clamp(m.Rounds, 0, mag);
                if (m.Reloading > 0) reloading++;
            }
            return full > 0 ? (float)(have / full) : 1f;
        }

        /// <summary>Once a frame: a row for each of the player's squads with anyone left in it.</summary>
        public void Update(SimState st, Side me, int selected, bool replay)
        {
            if (!ReferenceEquals(st, _of) || _eventsRead > st.Events.Count) { _of = st; _eventsRead = 0; _flankedAt.Clear(); _titles.Clear(); _clicked = -1; }
            for (; _eventsRead < st.Events.Count; _eventsRead++)
            {
                var e = st.Events[_eventsRead];
                if (e.Kind == EventKind.Flanked && e.Side == me) _flankedAt[e.Id] = e.Tick;
            }
            // Every squad's living men, and how many it was raised with, in one pass over the men.
            while (_live.Count < st.Squads.Count) { _live.Add(new List<Man>(Tune.SquadMax)); _raised.Add(0); }
            for (int id = 0; id < st.Squads.Count; id++) { _live[id].Clear(); _raised[id] = 0; }
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (m.Side != me || m.Squad >= st.Squads.Count) continue;
                _raised[m.Squad]++;
                if (m.Alive) _live[m.Squad].Add(m);
            }

            int n = 0, selectedRow = -1;
            for (int id = 0; id < st.Squads.Count; id++)
            {
                var sq = st.Squads[id];
                var live = _live[id];
                if (sq.Side != me || live.Count == 0) continue;
                var row = RowAt(n);
                bool flanked = _flankedAt.TryGetValue(id, out int ft) && st.Tick - ft <= SquadTags.ContactTicks;
                string doing = Word(st, sq, live, flanked, out bool alarm);
                float ammo = Ammunition(st, live, out int reloading);
                if (!_titles.TryGetValue(id, out var title)) _titles[id] = title = CardText.SquadTitle(st, sq);
                row.Show(id, sq.Card, me, title, live.Count, _raised[id], doing, alarm, LaneWord(st, sq), ammo,
                         st.Ammo, reloading * 2 >= live.Count && reloading > 0, id == selected);
                if (id == selected) selectedRow = n;
                n++;
            }
            for (int i = n; i < Rows.Count; i++) Rows[i].Hide();
            Count = n;

            // Compact when the rows would run into the deck: the column's height is the room between the bars.
            float room = Column.resolvedStyle.height;
            if (!float.IsNaN(room) && room > 0)
            {
                bool compact = n * RowHeight + (selectedRow >= 0 ? OrdersHeight + (st.Works ? DigHeight : 0f) : 0) > room;
                if (compact != Compact) { Compact = compact; Column.EnableInClassList("compact", compact); }
            }

            // The orders, under the selected row (not in a replay: nobody is commanded in one).
            int after = replay ? -1 : selectedRow;
            if (after != _barAfter)
            {
                _barAfter = after;
                if (after < 0) OrderBar.style.display = DisplayStyle.None;
                else
                {
                    OrderBar.style.display = DisplayStyle.Flex;
                    Column.Remove(OrderBar);
                    Column.Insert(Column.IndexOf(Rows[after]) + 1, OrderBar);
                }
            }
            if (after >= 0)
            {
                ShowDig(st, st.Squads[selected]);
                var order = st.Squads[selected].PlayerOrder;
                if (!_orderShownAny || order != _orderShown)
                {
                    _orderShownAny = true;
                    _orderShown = order;
                    OrderButtons["advance"].EnableInClassList("on", order == Order.Advance);
                    OrderButtons["hold"].EnableInClassList("on", order == Order.Hold);
                    OrderButtons["fallback"].EnableInClassList("on", order == Order.Fallback);
                    OrderButtons["auto"].EnableInClassList("on", order == null);
                }
            }
        }

        private RosterRow RowAt(int i)
        {
            while (Rows.Count <= i)
            {
                var row = new RosterRow { name = $"roster-row-{Rows.Count}" };
                row.Pressed += Click;
                // (At the end: the rows keep their order among themselves, and the orders' bar is moved to its row.)
                Column.Add(row);
                Rows.Add(row);
                _barAfter = -2;
            }
            return Rows[i];
        }
    }

    /// <summary>
    /// A squad's row in the column: its portrait; its name and its lane; a pip a man; what it is doing; its
    /// ammunition. Each part is written when it changes, not every frame.
    /// </summary>
    public sealed class RosterRow : VisualElement
    {
        public int Squad { get; private set; } = -1;
        public readonly VisualElement Portrait, Pips, Ammo, AmmoFill;
        public readonly Label Name, Lane, Doing;
        private readonly VisualElement[] _pips = new VisualElement[Tune.SquadMax];
        public event System.Action<int> Pressed;

        private string _card, _doing, _lane, _name;
        private int _live = -1, _raised = -1;
        private float _ammo = -1f;
        private bool _alarm, _reloading, _selected, _ammoShown = true, _shown;
        private Side _side;

        public RosterRow()
        {
            AddToClassList("roster-row");
            // (Hidden until it has a squad to show: Show.)
            style.display = DisplayStyle.None;
            Portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            Portrait.AddToClassList("roster-portrait");
            Portrait.generateVisualContent += DrawPortrait;
            Add(Portrait);
            var body = new VisualElement { pickingMode = PickingMode.Ignore }; body.AddToClassList("roster-body");
            var head = new VisualElement { pickingMode = PickingMode.Ignore }; head.AddToClassList("roster-head");
            Name = new Label("") { pickingMode = PickingMode.Ignore }; Name.AddToClassList("roster-name");
            Lane = new Label("") { pickingMode = PickingMode.Ignore }; Lane.AddToClassList("roster-lane");
            head.Add(Name); head.Add(Lane);
            var state = new VisualElement { pickingMode = PickingMode.Ignore }; state.AddToClassList("roster-state");
            Pips = new VisualElement { pickingMode = PickingMode.Ignore }; Pips.AddToClassList("roster-pips");
            for (int i = 0; i < _pips.Length; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.AddToClassList("roster-pip");
                p.style.display = DisplayStyle.None;
                Pips.Add(p);
                _pips[i] = p;
            }
            Doing = new Label("") { pickingMode = PickingMode.Ignore }; Doing.AddToClassList("roster-doing");
            state.Add(Pips); state.Add(Doing);
            Ammo = new VisualElement { pickingMode = PickingMode.Ignore }; Ammo.AddToClassList("roster-ammo");
            AmmoFill = new VisualElement { pickingMode = PickingMode.Ignore }; AmmoFill.AddToClassList("roster-ammo-fill");
            // Its share by a transform, which costs no layout.
            AmmoFill.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            AmmoFill.usageHints = UsageHints.DynamicTransform;
            Ammo.Add(AmmoFill);
            body.Add(head); body.Add(state); body.Add(Ammo);
            Add(body);
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || Squad < 0) return;
                Pressed?.Invoke(Squad);
                e.StopPropagation();
            });
        }

        /// <summary>The unit's portrait (Portraits.Photo), or the drawn stand-in where it has none.</summary>
        private void DrawPortrait(MeshGenerationContext ctx)
        {
            if (_card == null || Portraits.Photo(_card) != null) return;
            Portraits.Draw(ctx.painter2D, _card, _side, Portrait.contentRect);
        }

        public void Hide()
        {
            if (!_shown) return;
            _shown = false;
            Squad = -1;
            style.display = DisplayStyle.None;
        }

        public void Show(int squad, string card, Side side, string name, int live, int raised, string doing, bool alarm, string lane,
                         float ammo, bool ammoShown, bool reloading, bool selected)
        {
            Squad = squad;
            if (!_shown) { _shown = true; style.display = DisplayStyle.Flex; }
            if (card != _card || side != _side)
            {
                _card = card; _side = side;
                var photo = card != null ? Portraits.Photo(card) : null;
                Portrait.style.backgroundImage = photo != null ? new StyleBackground(photo) : new StyleBackground(StyleKeyword.None);
                Portrait.MarkDirtyRepaint();
            }
            if (!ReferenceEquals(name, _name)) { _name = name; Name.text = name; }
            if (!ReferenceEquals(lane, _lane)) { _lane = lane; Lane.text = lane; }
            if (!ReferenceEquals(doing, _doing)) { _doing = doing; Doing.text = doing; }
            if (alarm != _alarm) { _alarm = alarm; Doing.EnableInClassList("alarm", alarm); }
            if (live != _live || raised != _raised)
            {
                _live = live; _raised = raised;
                for (int i = 0; i < _pips.Length; i++)
                {
                    _pips[i].style.display = i < raised ? DisplayStyle.Flex : DisplayStyle.None;
                    _pips[i].EnableInClassList("lit", i < live);
                }
            }
            if (ammoShown != _ammoShown) { _ammoShown = ammoShown; Ammo.style.display = ammoShown ? DisplayStyle.Flex : DisplayStyle.None; }
            // (In twentieths: a bar a hair shorter is not worth drawing again.)
            float a = Mathf.Round(Mathf.Clamp01(ammo) * 20f) / 20f;
            if (a != _ammo) { _ammo = a; AmmoFill.style.scale = new Scale(new Vector3(a, 1, 1)); }
            if (reloading != _reloading) { _reloading = reloading; Ammo.EnableInClassList("reloading", reloading); }
            if (selected != _selected) { _selected = selected; EnableInClassList("selected", selected); }
        }
    }
}
