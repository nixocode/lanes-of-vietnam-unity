using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The interface of brief §7, built to TARGET.jpg: the command strip above
    /// the play area, the deck below it, a thin frame around it.
    ///
    /// It reads the simulation and never writes it: every control ends in a
    /// command (through <see cref="Commander"/> or <see cref="Deployer"/>) or a
    /// view setting. Each control's state is shown on the control itself — "a
    /// toggle that does not visibly toggle is a bug" — and UIAudit drives each
    /// one both ways.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-60)]     // before Screens, which shows and hides it from its own OnEnable
    public sealed class Hud : MonoBehaviour
    {
        public GameRoot Root;
        public Commander Commander;
        public Deployer Deployer;
        public StyleSheet Style;

        public MoraleBar UsMorale { get; private set; }
        public MoraleBar VcMorale { get; private set; }
        public TacticalStrip Strip { get; private set; }
        public Label OrdersLine { get; private set; }
        /// <summary>A siege's or an assault's clock, and how much of an assault's line is taken. Hidden in a standard match.</summary>
        public Label ClockLine { get; private set; }
        public Label CpValue { get; private set; }
        public Label TutorLine { get; private set; }
        /// <summary>The camera's line under the tutor's: the view it has just changed to, or the squad it is following.</summary>
        public Label CameraLine { get; private set; }
        public Label ArmedHint { get; private set; }
        /// <summary>The tags over the squads: what each is, how many are left, what it is doing.</summary>
        public SquadTags Tags { get; private set; }
        /// <summary>The marked moments (key M) and their SAVE button.</summary>
        public MarksView Marks { get; private set; }
        /// <summary>The card the pointer is on, or null: the hint line says what it buys.</summary>
        public Card HoveredCard { get; private set; }
        /// <summary>The lane selector's tags, a lane each, and the tag that follows the pointer.</summary>
        public Button[] LaneTags { get; private set; }
        /// <summary>Each lane tag's arrow (the key that takes it), and the pause button's sign: drawn, not characters (Glyph).</summary>
        private Glyph.Mark[] _laneArrows;
        public Glyph PauseGlyph { get; private set; }
        public Label AimTag { get; private set; }
        /// <summary>
        /// What the player has called for and is waiting on (MatchOptions.Inbound), each over the place it
        /// was called to: what it is and the seconds until it is there. The owner pressed, and for
        /// three to eight seconds nothing said the call had gone out, or where.
        /// </summary>
        public readonly Label[] CallTags = new Label[3];
        private readonly string[] _callText = new string[3];
        public readonly List<VisualElement> Diamonds = new List<VisualElement>();
        public readonly List<CardView> Cards = new List<CardView>();
        public readonly Dictionary<string, Button> Buttons = new Dictionary<string, Button>();

        /// <summary>The lever over each position (PositionPlates): Warfare 1944's hold and go.</summary>
        public PositionPlates Positions { get; private set; }

        public FieldOrders Orders { get; private set; }
        public Tutor Tutor { get; private set; }

        /// <summary>View toggles the buttons own. Audio reads them once it exists.</summary>
        public bool Sound { get; set; } = true;
        public bool Music { get; set; } = true;

        /// <summary>Raised by the settings button; the screens layer opens the panel.</summary>
        public event System.Action SettingsRequested;

        private VisualElement _root;
        private int _eventsRead;
        // The radio's line (RadioLine) and the ticks between which it is over the orders.
        private string _radio;
        private int _radioFrom, _radioUntil = -1;
        /// <summary>Ticks the radio's line stays over the orders.</summary>
        public const int RadioTicks = Tune.TickHz * 5;
        // What the HUD last showed, so a label is written (and the strip drawn) when it changes and not
        // every frame: in a browser every string made is the collector's to clear, and every text set
        // or element moved is the panel's to lay out and draw again.
        private int _stripTick = -1, _cpShown = int.MinValue;
        /// <summary>Ticks between drawings of the tactical strip's pips: four a second.</summary>
        public const int StripEvery = 5;
        private readonly (Side? side, double margin)[] _control = new (Side?, double)[Tune.MaxLanes];
        private float _speedShown = -1f;
        private CameraRig.Look _lookShown = CameraRig.Look.Battle;
        private float _lookUntil;
        /// <summary>Seconds the camera's line names the view it has changed to.</summary>
        public const float LookSeconds = 2.5f;
        private (Card armed, bool target, int lane, Card hovered) _hintFor;
        private (Card armed, int lane) _aimFor;

        private void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            _root = doc.rootVisualElement;
            if (Style != null && !_root.styleSheets.Contains(Style)) _root.styleSheets.Add(Style);
            _container = new VisualElement { name = "hud", pickingMode = PickingMode.Ignore };
            _container.style.position = Position.Absolute;
            _container.style.left = 0; _container.style.right = 0; _container.style.top = 0; _container.style.bottom = 0;
            _root.Insert(0, _container);
            Rebuild();
            Deployer.HudHasPointer = HasPointer;
            Commander.HudHasPointer = HasPointer;
            Deployer.Placed += OnPlaced;
            Root.MatchStarted += Rebuild;
            Commander.SelectionChanged += OnSelection;
        }

        private void OnDisable()
        {
            if (Deployer != null) Deployer.Placed -= OnPlaced;
            if (Root != null) Root.MatchStarted -= Rebuild;
            if (Commander != null) Commander.SelectionChanged -= OnSelection;
        }

        private VisualElement _container;

        private void OnSelection(int id) { if (id >= 0) Tutor?.Teach("select"); }

        /// <summary>
        /// A new match may be a different side: another deck, other orders, the
        /// strip seen from the other end. So the HUD is rebuilt, not patched.
        /// </summary>
        public void Rebuild()
        {
            _container.Clear();
            Diamonds.Clear();
            Cards.Clear();
            Buttons.Clear();
            _eventsRead = 0;
            _radioUntil = -1;
            _stripTick = -1; _cpShown = int.MinValue;
            _speedShown = -1f;
            _hintFor = default; _aimFor = default;
            Build(_container);
        }

        /// <summary>Show or hide the whole HUD (the start screen, the settings' "hide HUD").</summary>
        public void SetVisible(bool on)
        {
            if (_container != null) _container.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public bool Visible => _container != null && _container.style.display != DisplayStyle.None;

        private void Build(VisualElement root)
        {
            Orders = new FieldOrders(Root.Scenario, Root.PlayerSide);
            _clockShown = int.MinValue; _heldShown = -1;
            Tutor = new Tutor();

            var ui = new VisualElement { name = "lov-root", pickingMode = PickingMode.Ignore };
            ui.AddToClassList("lov-root");
            root.Add(ui);

            // The levers float over the battlefield, under the bars.
            Positions = new PositionPlates(Root, ui);
            Tags = new SquadTags(Root, ui) { Selected = () => Commander != null ? Commander.Selected : -1, ShowAll = CaptureSettings.Active?.Tags ?? false, Thinking = CaptureSettings.Active?.Thinking ?? false };
            Marks = new MarksView(Root, ui);
            Positions.Pulled += lever => { Orders.Mark(lever == Lever.Go ? "lever:go" : lever == Lever.Hold ? "lever:hold" : "lever:auto"); Tutor.Teach("lever"); };

            // --- the command strip ---------------------------------------------
            var top = new VisualElement { name = "topbar" };
            top.AddToClassList("topbar");
            top.style.backgroundImage = new StyleBackground(Gradient(new Color32(39, 44, 36, 245), new Color32(45, 51, 41, 0)));
            ui.Add(top);

            var us = new VisualElement(); us.AddToClassList("faction");
            var usLabel = new Label("US / ARVN"); usLabel.AddToClassList("faction-label"); usLabel.AddToClassList("starred");
            _ = new Glyph.Mark(usLabel, Glyph.Shape.Star, r => new Rect(r.x, r.center.y - 11f, 22f, 22f));
            UsMorale = new MoraleBar(Side.Us);
            us.Add(usLabel); us.Add(UsMorale);
            top.Add(us);

            var centre = new VisualElement(); centre.AddToClassList("centre");
            var diamonds = new VisualElement(); diamonds.AddToClassList("diamonds");
            // (As many as a map may have lanes; those past the match's own are hidden, RefreshLanes.)
            for (int lane = 0; lane < Tune.MaxLanes; lane++)
            {
                var d = new VisualElement { name = $"diamond-{lane}" };
                d.AddToClassList("diamond");
                diamonds.Add(d);
                Diamonds.Add(d);
            }
            centre.Add(diamonds);
            ClockLine = new Label("") { name = "clock" };
            ClockLine.AddToClassList("clock");
            ClockLine.style.display = DisplayStyle.None;
            centre.Add(ClockLine);
            OrdersLine = new Label("ORDERS") { name = "orders" };
            OrdersLine.AddToClassList("orders");
            centre.Add(OrdersLine);
            Strip = new TacticalStrip { name = "strip", Viewer = Root.PlayerSide };
            Strip.Clicked += x => { Root.CameraRig.StopFollow(); Root.CameraRig.Focus(x); };
            centre.Add(Strip);
            top.Add(centre);

            var vc = new VisualElement(); vc.AddToClassList("faction"); vc.AddToClassList("right");
            var vcLabel = new Label("VC / NVA"); vcLabel.AddToClassList("faction-label"); vcLabel.AddToClassList("right"); vcLabel.AddToClassList("starred");
            _ = new Glyph.Mark(vcLabel, Glyph.Shape.Star, r => new Rect(r.xMax - 22f, r.center.y - 11f, 22f, 22f));
            VcMorale = new MoraleBar(Side.Vc);
            vc.Add(vcLabel); vc.Add(VcMorale);
            var buttons = new VisualElement(); buttons.AddToClassList("buttons");
            AddButton(buttons, "pause", "", TogglePause);
            PauseGlyph = new Glyph(Glyph.Shape.Pause, "button-glyph"); Buttons["pause"].Add(PauseGlyph);
            AddButton(buttons, "speed", "1×", CycleSpeed);
            AddButton(buttons, "snd", "SND", () => Sound = !Sound);
            AddButton(buttons, "mus", "MUS", () => Music = !Music);
            // The picture to the whole screen, and back (the owner, 2026-10-11; Alt and Enter do it too).
            AddButton(buttons, "full", "FULL", FullScreen.Toggle);
            // The camera's views (CameraRig.Look; the owner, 2026-11-20: "add different perspectives and camera modes"). L too.
            AddButton(buttons, "view", "VIEW", () => Root.CameraRig.NextLook());
            AddButton(buttons, "settings", "", () => SettingsRequested?.Invoke());
            Buttons["settings"].Add(new Glyph(Glyph.Shape.Gear, "button-glyph"));
            vc.Add(buttons);
            top.Add(vc);

            TutorLine = new Label("") { name = "tutor", pickingMode = PickingMode.Ignore };
            TutorLine.AddToClassList("tutor");
            ui.Add(TutorLine);
            CameraLine = new Label("") { name = "camera-line", pickingMode = PickingMode.Ignore };
            CameraLine.AddToClassList("camera-line");
            ui.Add(CameraLine);

            // --- the deck -------------------------------------------------------
            ArmedHint = new Label("") { name = "armed-hint", pickingMode = PickingMode.Ignore };
            ArmedHint.AddToClassList("armed-hint");
            ui.Add(ArmedHint);

            // The lane selector's tags: one a lane, at the left of the picture at its lane's height,
            // shown while a card is in hand. The lit one is where the card goes; a click on the other
            // (or the up and down keys) takes it.
            LaneTags = new Button[Tune.MaxLanes];
            _laneArrows = new Glyph.Mark[Tune.MaxLanes];
            for (int lane = 0; lane < LaneTags.Length; lane++)
            {
                int which = lane;
                var tag = new Button(() => Deployer.Choose(which)) { name = $"lane-tag-{lane}", text = LaneName(lane, 2), focusable = false };
                tag.AddToClassList("lane-tag");
                _laneArrows[lane] = new Glyph.Mark(tag, LaneArrow(lane, 2), TagArrowAt);
                tag.EnableInClassList("arrowed", _laneArrows[lane].Kind != Glyph.Shape.None);
                tag.style.display = DisplayStyle.None;
                // Moved by a transform (as the plates and the squad tags are): no layout when the camera moves.
                tag.style.left = LaneTagLeft; tag.style.top = 0;
                tag.usageHints = UsageHints.DynamicTransform;
                ui.Add(tag);
                LaneTags[lane] = tag;
            }
            // And one for the post (the firebase's watchtower), above the far lane's: shown when the card in hand
            // is a squad that can go up it and nobody is on it.
            PostTag = new Button(() => Deployer.ChoosePost(0)) { name = "post-tag-0", text = "WATCHTOWER", focusable = false };
            PostTag.AddToClassList("lane-tag"); PostTag.AddToClassList("arrowed");
            _ = new Glyph.Mark(PostTag, Glyph.Shape.Up, TagArrowAt);
            PostTag.style.display = DisplayStyle.None;
            PostTag.style.left = LaneTagLeft; PostTag.style.top = 0;
            PostTag.usageHints = UsageHints.DynamicTransform;
            ui.Add(PostTag);
            AimTag = new Label("") { name = "aim-tag", pickingMode = PickingMode.Ignore };
            AimTag.AddToClassList("aim-tag");
            AimTag.style.display = DisplayStyle.None;
            AimTag.style.left = 0; AimTag.style.top = 0;
            AimTag.usageHints = UsageHints.DynamicTransform;
            ui.Add(AimTag);
            for (int i = 0; i < CallTags.Length; i++)
            {
                var tag = new Label("") { name = "call-tag", pickingMode = PickingMode.Ignore };
                tag.AddToClassList("aim-tag"); tag.AddToClassList("call-tag");
                tag.style.display = DisplayStyle.None;
                tag.style.left = 0; tag.style.top = 0;
                tag.usageHints = UsageHints.DynamicTransform;
                ui.Add(tag);
                CallTags[i] = tag;
            }

            var bottom = new VisualElement { name = "bottombar" };
            bottom.AddToClassList("bottombar");
            ui.Add(bottom);

            var cp = new VisualElement(); cp.AddToClassList("cp");
            CpValue = new Label("0") { name = "cp" }; CpValue.AddToClassList("cp-value");
            var cpLabel = new Label("CP"); cpLabel.AddToClassList("cp-label");
            cp.Add(CpValue); cp.Add(cpLabel);
            bottom.Add(cp);

            var deck = Deck.For(Root.PlayerSide);
            int unitKey = 0, callKey = 0;
            foreach (var (group, title) in new[] { (CardGroup.Line, "LINE"), (CardGroup.Support, "SUPPORT"), (CardGroup.Special, "SPECIAL") })
            {
                var g = Group(bottom, title);
                foreach (var c in deck)
                {
                    if (c.Group != group) continue;
                    AddCard(g, c, Deployer.UnitKeys[unitKey++].ToString());
                }
            }
            // The reference puts no header over the call-ins: they are the dark
            // cards at the right, and the colour says what they are.
            var calls = Group(bottom, "");
            foreach (var c in deck)
            {
                if (c.Group != CardGroup.Call) continue;
                AddCard(calls, c, Deployer.CallKeys[callKey++].ToString());
            }

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("frame");
            ui.Add(frame);
        }

        private VisualElement Group(VisualElement parent, string side)
        {
            var g = new VisualElement(); g.AddToClassList("group");
            var head = new VisualElement(); head.AddToClassList("group-head");
            var title = new Label(side); title.AddToClassList("group-title");
            var rule = new VisualElement(); rule.AddToClassList("group-rule");
            head.Add(title); head.Add(rule);
            var cards = new VisualElement(); cards.AddToClassList("group-cards");
            g.Add(head); g.Add(cards);
            parent.Add(g);
            return cards;
        }

        private void AddCard(VisualElement parent, Card c, string key)
        {
            var v = new CardView(c, key, Root.PlayerSide) { name = $"card-{c.Id}" };
            v.Clicked += card =>
            {
                if (Deployer.Armed == card) Deployer.Disarm();
                else if (Deployer.Arm(card)) { Tutor.Teach("armed"); if (Deployer.PostFor(card) >= 0) Tutor.Teach("post"); }
            };
            v.RegisterCallback<PointerEnterEvent>(_ => HoveredCard = c);
            v.RegisterCallback<PointerLeaveEvent>(_ => { if (HoveredCard == c) HoveredCard = null; });
            parent.Add(v);
            Cards.Add(v);
        }

        private int _clockShown = int.MinValue, _heldShown = -1;

        /// <summary>
        /// The clock of a siege or an assault, in the player's terms: what it is counting down to for him. Written
        /// when the second changes, or the line does.
        /// </summary>
        private void RefreshClock(SimState st)
        {
            if (st.ClockTicks <= 0) { ClockLine.style.display = DisplayStyle.None; return; }
            ClockLine.style.display = DisplayStyle.Flex;
            int left = Mathf.CeilToInt((float)Match.ClockLeft(st));
            int held = st.Mode == MatchMode.Assault ? FieldOrders.Held(st) : 0;
            if (left == _clockShown && held == _heldShown) return;
            _clockShown = left; _heldShown = held;
            ClockLine.text = ClockText(st, Root.PlayerSide, left, held);
            ClockLine.EnableInClassList("low", left <= 60);
        }

        /// <summary>"HOLD THE FIREBASE 4:32", "TAKE THE LINE 1/2 · 6:10": the clock as the side sees it.</summary>
        public static string ClockText(SimState st, Side side, int left, int held)
        {
            string t = $"{left / 60}:{left % 60:00}";
            bool attacking = side == st.Attacker;
            if (st.Mode == MatchMode.Assault)
                return $"{(attacking ? "TAKE THE LINE" : "HOLD THE LINE")} {(attacking ? held : st.Objectives.Length - held)}/{st.Objectives.Length} · {t}";
            return attacking ? $"BREAK THEM BEFORE {t}" : $"HOLD UNTIL RELIEVED · {t}";
        }

        private void AddButton(VisualElement parent, string id, string text, System.Action onClick)
        {
            // No control here takes the keyboard: every key is the game's own. A button that kept the focus after a
            // click was pressed again by Space or Enter (both Unity's "Submit"), and Tab moved the focus on to the next
            // one: Tab for the next squad and Space to follow it opened the settings.
            var b = new Button(onClick) { name = $"btn-{id}", text = text, focusable = false };
            b.AddToClassList("hud-button");
            parent.Add(b);
            Buttons[id] = b;
        }

        public void TogglePause() => Root.Paused = !Root.Paused;

        public void CycleSpeed() => Root.Speed = Root.Speed >= 3f ? 1f : Root.Speed + 1f;

        private void OnPlaced(Card card, int lane, double x)
            => Orders.Mark(card.Group == CardGroup.Call ? "call:" + card.Id : "deployed");

        /// <summary>Is the pointer over a part of the HUD that takes clicks?</summary>
        public bool HasPointer()
        {
            if (_root?.panel == null) return false;
            var screen = Input.mousePosition;
            var p = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = _root.panel.Pick(p);
            return picked != null && picked.pickingMode == PickingMode.Position && picked != _root && picked != _container;
        }

        /// <summary>Milliseconds the last frame's update took (not the panel's own layout and drawing). For the frame-time probe.</summary>
        public float LastMs { get; private set; }
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

        private void Update()
        {
            _clock.Restart();
            Refresh();
            LastMs = (float)_clock.Elapsed.TotalMilliseconds;
        }

        private void Refresh()
        {
            if (Root.Driver == null || !Visible) return;
            var st = Root.Driver.State;

            UsMorale.Set(st.Morale[(int)Side.Us]);
            VcMorale.Set(st.Morale[(int)Side.Vc]);

            var control = Match.LaneControl(st, _control);
            for (int i = 0; i < Diamonds.Count && i < control.Length; i++)
            {
                var d = Diamonds[i];
                // (Only as many as the match has lanes.)
                var shown = i < st.Lanes.Length ? DisplayStyle.Flex : DisplayStyle.None;
                if (d.style.display != shown) d.style.display = shown;
                if (i >= st.Lanes.Length) { d.EnableInClassList("us", false); d.EnableInClassList("vc", false); continue; }
                d.EnableInClassList("us", control[i].side == Side.Us);
                d.EnableInClassList("vc", control[i].side == Side.Vc);
                // In twentieths: a diamond a hair brighter is not worth drawing again.
                d.style.opacity = 0.45f + 0.55f * Mathf.Round((float)control[i].margin * 20f) / 20f;
            }

            Orders.Update(st);
            // The radio over the orders, for a few seconds, when something of the Warfare 1944 rules has happened (§12.76).
            bool radio = st.Tick < _radioUntil && st.Tick >= _radioFrom;
            string line = radio ? _radio : Orders.Line;
            if (OrdersLine.text != line) OrdersLine.text = line;
            OrdersLine.EnableInClassList("radio", radio);
            RefreshClock(st);

            Positions.Update();
            Tags.Update();
            // I: the thinking view (what each squad is doing and why). M: mark this moment; Shift and M: forget the marks.
            if (CaptureSettings.Active == null && Input.GetKeyDown(KeyCode.I)) Tags.Thinking = !Tags.Thinking;
            if (CaptureSettings.Active == null && Input.GetKeyDown(KeyCode.M))
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) Marks.Clear();
                else Marks.Take();
            }
            // H holds and G sends: the position under the pointer, else the selected squad's.
            if (CaptureSettings.Active == null && (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.G)))
            {
                var mouse = Input.mousePosition;
                var plate = Positions.Near(RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(mouse.x, Screen.height - mouse.y)));
                if (plate == null && Commander.Selected >= 0 && Commander.Selected < st.Squads.Count)
                    plate = Positions.Of(st.Squads[Commander.Selected].Target);
                if (plate != null) Positions.Pull(plate.Cover, Input.GetKeyDown(KeyCode.H) ? Lever.Hold : Lever.Go);
            }

            Strip.State = st;
            var rig = Root.CameraRig;
            Strip.CameraX = rig.X;
            Strip.CameraHalfWidth = rig.ViewHalfWidth();
            // The camera's line: which view it has just changed to, for a moment; the whole time it follows a squad.
            if (rig.Mode != _lookShown) { _lookShown = rig.Mode; _lookUntil = Time.unscaledTime + LookSeconds; }
            bool away = rig.Mode != CameraRig.Look.Battle;
            if (Buttons.TryGetValue("view", out var viewButton) && viewButton.ClassListContains("on") != away) viewButton.EnableInClassList("on", away);
            string camera = rig.Follow != null ? "FOLLOWING THE SQUAD · SPACE OR A PAN LETS GO"
                          : Time.unscaledTime < _lookUntil ? $"VIEW · {CameraRig.LookNames[(int)rig.Mode]} · L FOR THE NEXT" : "";
            if (CameraLine.text != camera) CameraLine.text = camera;
            // The strip's pips are drawn again a few times a second, not every frame: a man crosses
            // one of its pixels in about a second, and every time the panel's geometry changes the
            // frame it changes in runs long (3 to 4 ms in a browser, measured: PLAN §12.23). The
            // camera's window over it is a transform, and follows the camera every frame.
            if (st.Tick < _stripTick || st.Tick - _stripTick >= StripEvery || _stripTick < 0)
            {
                _stripTick = st.Tick;
                Strip.MarkDirtyRepaint();
            }
            Strip.PlaceWindow();

            double cpNow = st.Cp[(int)Root.PlayerSide];
            int cp = Mathf.FloorToInt((float)cpNow);
            if (cp != _cpShown) { _cpShown = cp; CpValue.text = cp.ToString(); }
            foreach (var v in Cards)
            {
                int cd = Deck.CooldownLeft(st, Root.PlayerSide, v.Card);
                int cost = Deck.CostOf(st, v.Card), wait = Deck.CooldownOf(st, v.Card);
                v.ShowCost(cost);
                // (A campaign's veteran squad waiting to be raised with this card, §12.76.)
                v.ShowVeteran(st.Veterans != null && st.Veterans[(int)Root.PlayerSide].Exists(x => x.Card == v.Card.Id));
                // (A card this match has not got is not shown: the napalm, on a map with no forest.)
                var show = Deck.Has(st, Root.PlayerSide, v.Card) ? DisplayStyle.Flex : DisplayStyle.None;
                if (v.style.display != show) v.style.display = show;
                v.Set(cpNow < cost, wait > 0 ? (float)cd / wait : 0f, Deployer.Armed == v.Card);
            }

            PlaceCallTags(st);

            PauseGlyph.Kind = Root.Paused ? Glyph.Shape.Play : Glyph.Shape.Pause;
            Buttons["pause"].EnableInClassList("on", Root.Paused);
            if (Root.Speed != _speedShown) { _speedShown = Root.Speed; Buttons["speed"].text = $"{Root.Speed:0}×"; }
            Buttons["speed"].EnableInClassList("on", Root.Speed > 1f);
            Buttons["snd"].EnableInClassList("on", Sound);
            Buttons["mus"].EnableInClassList("on", Music);
            Buttons["full"].EnableInClassList("on", FullScreen.On);

            // With nothing in hand, the card the pointer is on says what it buys; in hand, where it goes.
            var hint = (Deployer.Armed, Deployer.HasTarget, Deployer.TargetLane * 10 + Deployer.TargetPost, HoveredCard);
            if (!hint.Equals(_hintFor) || ArmedHint.text == null)
            {
                _hintFor = hint;
                ArmedHint.text = Deployer.Armed == null ? (HoveredCard != null ? Describe(HoveredCard) : "")
                    : Deployer.HasTarget && Deployer.TargetPost >= 0
                        ? $"{Deployer.Armed.Name} — {PostName(Deployer.TargetPost)} · CLICK TO SEND THEM UP · DOWN KEY: A LANE · RIGHT CLICK TO CANCEL"
                    : Deployer.HasTarget
                        ? $"{Deployer.Armed.Name} — {(Deployer.TargetLane == 0 ? "NEAR" : "FAR")} LANE · CLICK TO PLACE · UP AND DOWN KEYS: THE OTHER LANE{(Deployer.PostFor(Deployer.Armed) >= 0 ? " OR THE " + PostName(Deployer.PostFor(Deployer.Armed)) : "")} · RIGHT CLICK TO CANCEL"
                        : $"{Deployer.Armed.Name} — POINT AT THE GROUND";
            }
            LaneSelector();

            TeachFromEvents(st);
            Tutor.Update(Time.unscaledDeltaTime, (float)st.Tick / Tune.TickHz);
            TutorLine.text = Tutor.Showing ?? "";
        }

        /// <summary>
        /// The lane tags and the pointer's tag, while a card is in hand. Each lane's tag sits at the
        /// left of the picture at the height its lane's ground is drawn at; the pointer's says what
        /// is in hand and where it would go.
        /// </summary>
        /// <summary>A lane's tag, by how many lanes there are: the near and the far of two; the near, the middle and the back of three.</summary>
        public static string LaneName(int lane, int lanes)
            => lane == 0 ? "NEAR LANE" : lane == lanes - 1 ? (lanes > 2 ? "BACK LANE" : "FAR LANE") : lanes == 3 ? "MIDDLE LANE" : $"LANE {lane + 1}";

        /// <summary>Where a tag's arrow is painted: in the room its right padding leaves (.lane-tag.arrowed).</summary>
        private static Rect TagArrowAt(Rect r) => new Rect(r.xMax - 22f, r.center.y - 5.5f, 11f, 11f);

        /// <summary>The arrow on a lane's tag: the key that takes it from the lane in hand, down to the near lane, up to the last.</summary>
        public static Glyph.Shape LaneArrow(int lane, int lanes)
            => lane == 0 ? Glyph.Shape.Down : lane == lanes - 1 ? Glyph.Shape.Up : Glyph.Shape.None;

        private void LaneSelector()
        {
            bool armed = Deployer.Armed != null && Deployer.HasTarget && _root?.panel != null && Root.CameraRig != null;
            float highest = float.MaxValue;
            int lanes = Coords.Lanes.Length;
            for (int lane = 0; lane < LaneTags.Length; lane++)
            {
                var tag = LaneTags[lane];
                tag.style.display = armed && lane < lanes ? DisplayStyle.Flex : DisplayStyle.None;
                if (!armed || lane >= lanes) continue;
                string name = LaneName(lane, lanes);
                if (tag.text != name) tag.text = name;
                var arrow = LaneArrow(lane, lanes);
                _laneArrows[lane].Kind = arrow;
                tag.EnableInClassList("arrowed", arrow != Glyph.Shape.None);
                var cam = Root.CameraRig.Camera;
                // The lane's ground near the picture's left edge: its height on the screen. By the
                // viewport, not the screen (PositionPlates): the picture is not always the screen's size.
                var probe = cam.ViewportToWorldPoint(new Vector3(0.08f, 0.5f, Coords.Camera.SimZ - (float)Coords.Lanes[lane]));
                double x = probe.x, z = Coords.Lanes[lane];
                var vp = cam.WorldToViewportPoint(Coords.World(x, z, (float)Root.Ground.HeightAt(x, z)));
                float panelH = _root.resolvedStyle.height;
                float top = Mathf.Round(Mathf.Clamp((1f - vp.y) * panelH - LaneTagHeight * 0.5f, 70f + LaneTagHeight + 6f, panelH - 190f - lane * (LaneTagHeight + 6f)));
                tag.style.translate = new Translate(0, top);
                tag.EnableInClassList("lit", Deployer.TargetLane == lane && Deployer.TargetPost < 0);
                highest = Mathf.Min(highest, top);
            }
            // The post's tag, above the lanes': there only when the card in hand can go up it.
            bool post = armed && Deployer.PostFor(Deployer.Armed) == 0;
            PostTag.style.display = post ? DisplayStyle.Flex : DisplayStyle.None;
            if (post)
            {
                if (PostTag.text != PostName(0)) PostTag.text = PostName(0);
                PostTag.style.translate = new Translate(0, highest - LaneTagHeight - 6f);
                PostTag.EnableInClassList("lit", Deployer.TargetPost == 0);
            }
            AimTag.style.display = armed && CaptureSettings.Active == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (!armed) return;
            var mouse = Input.mousePosition;
            var m = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            // GRENADES: who would throw, if anyone can reach where it is pointed (MatchOptions.FragCard).
            var st = Root.Driver.State;
            int throwers = Deployer.Armed == Deck.Grenades(Root.PlayerSide) && Deployer.HasTarget
                ? Frag.Throwers(st, Root.PlayerSide, Deployer.TargetLane % st.Lanes.Length, Deployer.TargetX).Count : -1;
            var aim = (Deployer.Armed, Deployer.TargetLane * 10 + Deployer.TargetPost + 1000 * (throwers + 1));
            if (!aim.Equals(_aimFor))
            {
                _aimFor = aim;
                string where = Deployer.TargetPost >= 0 ? PostName(Deployer.TargetPost) : (Deployer.TargetLane == 0 ? "NEAR" : "FAR") + " LANE";
                AimTag.text = throwers < 0 ? $"{Deployer.Armed.Name}\n{where}"
                            : throwers == 0 ? $"{Deployer.Armed.Name}\nNOBODY CLOSE ENOUGH TO THROW"
                            : $"{Deployer.Armed.Name}\n{where} · {throwers} THROW";
            }
            AimTag.style.translate = new Translate(Mathf.Round(m.x + 22f), Mathf.Round(m.y - 44f));
        }

        private void PlaceCallTags(SimState st)
        {
            int n = 0;
            var cam = Root.CameraRig != null ? Root.CameraRig.Camera : null;
            if (cam != null && CaptureSettings.Active == null)
                foreach (var a in st.Areas)
                {
                    if (a.Wait <= 0 || a.Side != Root.PlayerSide || n == CallTags.Length) continue;
                    var screen = cam.WorldToScreenPoint(Coords.World(a.X, a.Z, (float)Root.Ground.HeightAt(a.X, a.Z) + 3f));
                    if (screen.z <= 0) continue;
                    var p = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screen.x, Screen.height - screen.y));
                    string what = a.Call == Inbound.Guns ? "GUNS" : a.Call == Inbound.Jet ? "AIR STRIKE" : a.Call == Inbound.SmokeShells ? "SMOKE" : "DUSTOFF";
                    // (The text a second at a time: a label that changes is a panel drawn again.)
                    string text = $"{what}  {Mathf.CeilToInt((float)(a.Wait * Tune.Dt))}";
                    var tag = CallTags[n];
                    if (_callText[n] != text) { _callText[n] = text; tag.text = text; }
                    tag.style.translate = new Translate(Mathf.Round(p.x - 40f), Mathf.Round(p.y - 30f));
                    if (tag.style.display != DisplayStyle.Flex) tag.style.display = DisplayStyle.Flex;
                    n++;
                }
            for (; n < CallTags.Length; n++)
                if (CallTags[n].style.display != DisplayStyle.None) CallTags[n].style.display = DisplayStyle.None;
        }

        public const float LaneTagLeft = 46f, LaneTagHeight = 26f;

        /// <summary>The post's tag in the lane selector (MatchOptions.Vantage).</summary>
        public Button PostTag { get; private set; }

        /// <summary>A post's name, as the map gives it.</summary>
        public string PostName(int post)
        {
            var posts = Root.Driver.State.Posts;
            return post >= 0 && post < posts.Count ? posts[post].Name : "";
        }

        /// <summary>A card's line in the hint: its name and what it buys (UIAudit reads it).</summary>
        public string Describe(Card card) => $"{card.Name} — {CardText.Line(card, Root.PlayerSide)}";

        /// <summary>
        /// What the radio says of an event of the Warfare 1944 rules (PLAN §12.76), from the player's side: a flank, a lane
        /// turned, a leader or a radio man lost, a medevac hit and limping home, veterans joining. Null for anything else.
        /// </summary>
        public static string RadioLine(SimEvent e, Side me)
        {
            bool mine = e.Side == me;
            switch (e.Kind)
            {
                case EventKind.Flanked: return mine ? "RADIO — TAKEN IN THE FLANK. HEADS DOWN" : "RADIO — WE HAVE THEM IN THE FLANK";
                case EventKind.Outflanked when e.Rounds == 1:
                    return mine ? $"RADIO — LANE {e.Id + 1} IS TURNED. THEY ARE BEHIND US" : $"RADIO — WE ARE BEHIND THEM IN LANE {e.Id + 1}";
                case EventKind.LeaderDown:
                    return mine ? (me == Side.Us ? "RADIO — SQUAD LEADER DOWN" : "RADIO — THE CADRE IS DOWN") : "RADIO — THEIR LEADER IS DOWN";
                case EventKind.NetDown: return mine ? "RADIO — RTO DOWN. CALLS DELAYED" : "RADIO — THEIR RADIO MAN IS DOWN";
                case EventKind.LimpHome: return mine ? "RADIO — DUSTOFF HIT. SHE'S LIMPING HOME" : "RADIO — THE HELICOPTER IS HIT. IT TURNS BACK";
                case EventKind.VeteransJoin when mine: return "RADIO — VETERANS. THEY HAVE DONE THIS BEFORE";
            }
            return null;
        }

        /// <summary>Lessons from what has just happened to the player's side.</summary>
        private void TeachFromEvents(SimState st)
        {
            var me = Root.PlayerSide;
            for (; _eventsRead < st.Events.Count; _eventsRead++)
            {
                var e = st.Events[_eventsRead];
                switch (e.Kind)
                {
                    case EventKind.CoverTaken when e.Side == me: Tutor.Teach("cover"); break;
                    case EventKind.Pinned when e.Side == me: Tutor.Teach("pinned"); break;
                    case EventKind.RangedIn when e.Side != me: Tutor.Teach("ranged"); break;
                    case EventKind.SquadBroke when e.Side == me: Tutor.Teach("broken"); break;
                    case EventKind.Contact when e.Side == me: Tutor.Teach("contact"); break;
                    case EventKind.Fire when e.Side == me: Tutor.Teach("lanes"); break;
                    case EventKind.TrapSprung: Tutor.Teach("trap"); break;
                    case EventKind.Posted when e.Side == me: Tutor.Teach("posted"); break;
                    case EventKind.FirstContact: Tutor.Teach("concealed"); Tutor.Teach("glasses"); break;
                }
                string said = RadioLine(e, me);
                if (said != null) { _radio = said; _radioFrom = e.Tick; _radioUntil = e.Tick + RadioTicks; }
            }
            // A squad of his closing with the enemy, by bounds (Tactics): no event says so, its task does.
            if (st.Tactics)
                for (int i = 0; i < st.Squads.Count; i++)
                    if (st.Squads[i].Side == me && st.Squads[i].Task == SquadTask.Close && Squads.AnyAlive(st, i)) { Tutor.Teach("bound"); break; }
        }

        /// <summary>A vertical gradient texture: USS has no gradients, a 1 x 64 texture does.</summary>
        private static Texture2D Gradient(Color32 top, Color32 bottom)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "hud gradient" };
            for (int y = 0; y < 64; y++)
            {
                float f = y / 63f;
                // Opaque for the upper part, as the reference, then falling off over the sky.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, f));
                t.SetPixel(0, 63 - y, Color.Lerp(top, bottom, k));
            }
            t.Apply(false, true);
            return t;
        }
    }
}
