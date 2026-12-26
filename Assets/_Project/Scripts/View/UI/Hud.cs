using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The interface of brief §7, built to TARGET.jpg: the command strip above
    /// the play area, the deck below it, a thin frame around it.
    ///
    /// Since Day 4 of the release (PLAN §12.80, "the interactive HUD") everything the keys do can be done with the
    /// mouse: the player's squads in a column at the left, each a row to click (<see cref="Roster"/>), with the selected
    /// one's orders as buttons; the strip at the top larger, and a click or a drag on it moves the camera; the
    /// positions' plates small marks that open under the pointer (<see cref="PositionPlates"/>); a card says on hover
    /// what it does and why it cannot be bought; the radio's last four calls, each a place to look at
    /// (<see cref="RadioLog"/>); the objective and the clock in every operation; and H, a sheet of the keys.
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
        /// <summary>
        /// The objective and the clock, in every operation: a siege's or an assault's clock and how much of the line is
        /// taken; in a standard match what is asked and the time left before it is decided on the men's will.
        /// </summary>
        public Label ClockLine { get; private set; }
        public Label CpValue { get; private set; }
        public Label TutorLine { get; private set; }
        /// <summary>The camera's line under the tutor's: the view it has just changed to, or the squad it is following.</summary>
        public Label CameraLine { get; private set; }
        public Label ModeBadge { get; private set; }
        public SoldierPad Pad { get; private set; }
        public Label CarryOn { get; private set; }
        public Label ArmedHint { get; private set; }
        /// <summary>The tags over the squads: what each is, how many are left, what it is doing.</summary>
        public SquadTags Tags { get; private set; }
        /// <summary>The marked moments (key M) and their SAVE button.</summary>
        public MarksView Marks { get; private set; }
        /// <summary>The card the pointer is on, or null: the card's own line says what it buys (<see cref="CardTip"/>).</summary>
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
        /// <summary>The player's squads, a row each, at the left.</summary>
        public Roster Roster { get; private set; }
        /// <summary>The radio's last four calls, at the top left.</summary>
        public RadioLog Radio { get; private set; }

        /// <summary>The card the pointer is on, said at length over it: what, how much, how long to cool, and why not now.</summary>
        public VisualElement CardTip { get; private set; }
        public Label TipTitle { get; private set; }
        public Label TipLine { get; private set; }
        public Label TipCooldown { get; private set; }
        public Label TipWhy { get; private set; }

        /// <summary>H: every key on one sheet.</summary>
        public VisualElement KeysSheet { get; private set; }
        public bool KeysOpen => KeysSheet != null && KeysSheet.style.display == DisplayStyle.Flex;
        /// <summary>The frame an Escape closed the keys sheet: that press does nothing else (Commander, Deployer, Screens).</summary>
        public static int EscapeTakenFrame { get; private set; } = -1;

        public FieldOrders Orders { get; private set; }
        public Tutor Tutor { get; private set; }

        /// <summary>View toggles the buttons own. Audio reads them once it exists.</summary>
        public bool Sound { get; set; } = true;
        public bool Music { get; set; } = true;

        /// <summary>Raised by the settings button; the screens layer opens the panel.</summary>
        public event System.Action SettingsRequested;

        /// <summary>Below this width, panel pixels, the bars are drawn narrower (a window half the screen's width).</summary>
        public const float NarrowBelow = 1700f;

        private VisualElement _root;
        private VisualElement _ui, _bottom, _deck;
        private int _eventsRead;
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
        private (Card armed, bool target, int lane, bool tip) _hintFor;
        private (Card armed, int lane) _aimFor;
        private (Card card, string why, int cp, int cool, int cost, bool vet) _tipFor;
        private float _widthFitted = -1f;
        private bool _fitDirty = true;
        private bool _narrow;

        private void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            _asset ??= doc.panelSettings;
            _root = doc.rootVisualElement;
            if (Style != null && !_root.styleSheets.Contains(Style)) _root.styleSheets.Add(Style);
            _container = new VisualElement { name = "hud", pickingMode = PickingMode.Ignore };
            _container.style.position = Position.Absolute;
            _container.style.left = 0; _container.style.right = 0; _container.style.top = 0; _container.style.bottom = 0;
            _root.Insert(0, _container);
            Rebuild();
            Deployer.HudHasPointer = HasPointer;
            Commander.HudHasPointer = HasPointer;
            if (Root.CameraRig != null) Root.CameraRig.HudHasPointer = HasPointer;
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
            _stripTick = -1; _cpShown = int.MinValue;
            _speedShown = -1f;
            _hintFor = default; _aimFor = default; _tipFor = default;
            _widthFitted = -1f; _heightFitted = -1f; _fitDirty = true; _narrow = false;
            HoveredCard = null;
            Build(_container);
            foreach (var part in OffParts) TakeOut(part);
        }

        /// <summary>Show or hide the whole HUD (the start screen, the settings' "hide HUD").</summary>
        public void SetVisible(bool on)
        {
            if (Off) on = false;
            if (_container != null) _container.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The probe's <c>off=hud</c> (PerfProbe): hidden whatever the screens say, so a run measures the frame without it.</summary>
        public static bool Off;

        /// <summary>
        /// The probe's <c>off=ui:</c> for a part of the HUD by its element's name (roster, strip, radio, deck, plates,
        /// squad-tags): taken out of the panel as each HUD is built, so a run measures the frame without that part's layout
        /// and drawing. Its script still runs on the part taken out (<see cref="LastMs"/> counts it).
        /// </summary>
        public static readonly HashSet<string> OffParts = new HashSet<string>();

        /// <summary>Takes the part of this HUD by that name out of its panel (<see cref="OffParts"/>).</summary>
        public void TakeOut(string part)
        {
            if (_container == null) return;
            var tree = _container.panel?.visualTree ?? _container;
            foreach (var e in UQueryExtensions.Query(tree, part).ToList()) e.RemoveFromHierarchy();
        }

        public bool Visible => _container != null && _container.style.display != DisplayStyle.None;

        private bool _screenUp;

        /// <summary>
        /// A screen stands over the scene (the menu, the end's report): the column of squads stands down while it is up,
        /// so the screen has the field to itself and nobody is ordered from under it (PLAN §12.84). The pause by P or the
        /// button is not a screen: orders are given in it.
        /// </summary>
        public void SetScreen(bool up)
        {
            _screenUp = up;
            if (Roster != null) Show(Roster.Column, !up);
        }

        /// <summary>The lettering most of the HUD is in (Hud.uss, .lov-root), for the words Unity's old GUI draws over the field (OverlayType).</summary>
        public static Font Lettering { get; private set; }
        /// <summary>How far down the screen the tutor's line and the camera's reach, 0 to 1, for the same.</summary>
        public static float LinesEnd { get; private set; }

        private void Build(VisualElement root)
        {
            Orders = new FieldOrders(Root.Scenario, Root.PlayerSide);
            _clockShown = int.MinValue; _heldShown = -1;
            Tutor = new Tutor();
            // (Taught once ever, after the quiet start: the sheet of the keys is there.)
            Tutor.Teach("keys");

            var ui = new VisualElement { name = "lov-root", pickingMode = PickingMode.Ignore };
            ui.AddToClassList("lov-root");
            root.Add(ui);
            _ui = ui;
            // (Known once the panel has laid it out.)
            ui.RegisterCallback<GeometryChangedEvent>(_ => { var face = ui.resolvedStyle.unityFontDefinition.font; if (face != null) Lettering = face; });

            // The levers float over the battlefield, under the bars.
            Positions = new PositionPlates(Root, ui) { Selected = () => Commander != null ? Commander.Selected : -1 };
            Tags = new SquadTags(Root, ui) { Selected = () => Commander != null ? Commander.Selected : -1, ShowAll = CaptureSettings.Active?.Tags ?? false, Thinking = CaptureSettings.Active?.Thinking ?? false };
            Marks = new MarksView(Root, ui);
            Positions.Pulled += lever => { Orders.Mark(lever == Lever.Go ? "lever:go" : lever == Lever.Hold ? "lever:hold" : "lever:auto"); Tutor.Teach("lever"); };

            // --- the command strip ---------------------------------------------
            var top = new VisualElement { name = "topbar" };
            top.AddToClassList("topbar");
            // (Clear by 70% of the way down since Day 4: the radio, the strip and the buttons have their own grounds, and
            // the mountains behind the bar's foot show, the view looking down further than it did, PLAN §12.84.)
            top.style.backgroundImage = new StyleBackground(Gradient(new Color32(39, 44, 36, 245), new Color32(45, 51, 41, 0), 0.35f, 0.7f));
            ui.Add(top);

            var us = new VisualElement(); us.AddToClassList("faction");
            var usLabel = new Label("US / ARVN"); usLabel.AddToClassList("faction-label"); usLabel.AddToClassList("starred");
            _ = new Glyph.Mark(usLabel, Glyph.Shape.Star, r => new Rect(r.x, r.center.y - 11f, 22f, 22f));
            UsMorale = new MoraleBar(Side.Us);
            us.Add(usLabel); us.Add(UsMorale);
            // The radio's last four calls, under the morale bar: a click on one looks there.
            Radio = new RadioLog(us);
            Radio.Look += x => { Root.CameraRig.StopFollow(); Root.CameraRig.Focus((float)x); };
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
            ClockLine = new Label("") { name = "clock", pickingMode = PickingMode.Ignore };
            ClockLine.AddToClassList("clock");
            centre.Add(ClockLine);
            OrdersLine = new Label("ORDERS") { name = "orders", pickingMode = PickingMode.Ignore };
            OrdersLine.AddToClassList("orders");
            centre.Add(OrdersLine);
            Strip = new TacticalStrip { name = "strip", Viewer = Root.PlayerSide };
            Strip.Clicked += x => { Root.CameraRig.Soldier.Leave(); Root.CameraRig.StopFollow(); Root.CameraRig.Focus(x); Tutor.Teach("strip"); };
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
            // Over a man's shoulder and walk him yourself (SoldierView, MatchOptions.Possess; the owner, 2026-12-07: "a soldiers
            // view ... like a gta perspective"), and back. Tab too. (SOLDIER and TAKE were two buttons until PLAN §12.132.)
            AddButton(buttons, "soldier", "SOLDIER", () => Commander.TakeOrGive());
            // The camera's views (CameraRig.Look; the owner, 2026-11-20: "add different perspectives and camera modes"). L too.
            AddButton(buttons, "view", "VIEW", () => Root.CameraRig.NextLook());
            // A phone or a tablet (PLAN §12.105): the two the keys do that nothing else on the HUD did, the fight camera (O)
            // and the field glasses (F), with the camera's. (KEYS and the sound buttons are not shown on a phone: the
            // settings have the sound.)
            if (Page.Touch)
            {
                AddButton(buttons, "fight", "FIGHT", () => Commander.ToggleFightCamera());
                AddButton(buttons, "glass", "GLASS", () => { Commander.ToggleGlasses(); Tutor.Teach("glasses"); });
            }
            // The screen's three, last (PLAN §12.133: the bar in groups, the clock's, the camera's, the screen's). The picture
            // to the whole screen, and back (the owner, 2026-10-11; Alt and Enter do it too).
            AddButton(buttons, "full", "FULL", FullScreen.Toggle);
            // The sheet of the keys (H too).
            AddButton(buttons, "keys", "KEYS", ToggleKeys);
            AddButton(buttons, "settings", "", () => SettingsRequested?.Invoke());
            Buttons["settings"].Add(new Glyph(Glyph.Shape.Gear, "button-glyph"));
            vc.Add(buttons);
            top.Add(vc);

            // The player's squads, at the left, between the bars.
            Roster = new Roster(Root, Commander, ui);
            Show(Roster.Column, !_screenUp);
            Roster.Clicked += (_, twice) => Tutor.Teach(twice ? "follow" : "roster");

            var lines = new VisualElement { name = "lines", pickingMode = PickingMode.Ignore };
            lines.AddToClassList("hud-lines");
            lines.RegisterCallback<GeometryChangedEvent>(_ => { float high = ui.layout.height; if (high > 0f) LinesEnd = lines.layout.yMax / high; });
            ui.Add(lines);
            TutorLine = new Label("") { name = "tutor", pickingMode = PickingMode.Ignore };
            TutorLine.AddToClassList("tutor");
            lines.Add(TutorLine);
            CameraLine = new Label("") { name = "camera-line", pickingMode = PickingMode.Ignore };
            CameraLine.AddToClassList("camera-line");
            lines.Add(CameraLine);
            // (Each on a dark plate, so hidden while it has nothing to say.)
            Show(TutorLine, false);
            Show(CameraLine, false);
            // Which keys the game is answering: commanding, or walking a man (PLAN §12.132). And the match stopped because the
            // browser let the pointer go, until a click.
            ModeBadge = new Label("COMMAND") { name = "mode-badge", pickingMode = PickingMode.Ignore };
            ModeBadge.AddToClassList("mode-badge");
            ui.Add(ModeBadge);
            CarryOn = new Label("PAUSED · CLICK TO CARRY ON") { name = "carry-on", pickingMode = PickingMode.Ignore };
            CarryOn.AddToClassList("carry-on");
            ui.Add(CarryOn);
            Show(CarryOn, false);
            // A man walked on a phone: his stick and buttons (SoldierPad).
            Pad = new SoldierPad(() => Commander.TakeOrGive());
            ui.Add(Pad);

            // --- the deck -------------------------------------------------------
            ArmedHint = new Label("") { name = "armed-hint", pickingMode = PickingMode.Ignore };
            ArmedHint.AddToClassList("armed-hint");
            ui.Add(ArmedHint);

            // The lane selector's tags: one a lane, at the right of the picture at its lane's height,
            // shown while a card is in hand. The lit one is where the card goes; a click on the other
            // (or the up and down keys) takes it. (At the left until Day 4: the squads' column is there now.)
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
                tag.style.right = LaneTagRight; tag.style.top = 0;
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
            PostTag.style.right = LaneTagRight; PostTag.style.top = 0;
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
            _bottom = bottom;
            // The deck in a row of its own, so that it can be scaled down to the bar's width when it is wider (a narrow
            // window): a transform, from its bottom left.
            var deckRow = new VisualElement { name = "deck", pickingMode = PickingMode.Ignore };
            deckRow.AddToClassList("deck");
            deckRow.style.transformOrigin = new TransformOrigin(0, Length.Percent(100));
            bottom.Add(deckRow);
            _deck = deckRow;
            bottom.RegisterCallback<GeometryChangedEvent>(_ => _fitDirty = true);
            deckRow.RegisterCallback<GeometryChangedEvent>(_ => _fitDirty = true);

            var cp = new VisualElement(); cp.AddToClassList("cp");
            CpValue = new Label("0") { name = "cp" }; CpValue.AddToClassList("cp-value");
            var cpLabel = new Label("CP"); cpLabel.AddToClassList("cp-label");
            cp.Add(CpValue); cp.Add(cpLabel);
            deckRow.Add(cp);

            var deck = Deck.For(Root.PlayerSide);
            int unitKey = 0, callKey = 0;
            foreach (var (group, title) in new[] { (CardGroup.Line, "LINE"), (CardGroup.Support, "SUPPORT"), (CardGroup.Special, "SPECIAL") })
            {
                var g = Group(deckRow, title);
                foreach (var c in deck)
                {
                    if (c.Group != group) continue;
                    AddCard(g, c, Controls.Short(Deployer.UnitKeys[unitKey++]));
                }
            }
            // The reference puts no header over the call-ins: they are the dark
            // cards at the right, and the colour says what they are.
            var calls = Group(deckRow, "");
            foreach (var c in deck)
            {
                if (c.Group != CardGroup.Call) continue;
                AddCard(calls, c, Controls.Short(Deployer.CallKeys[callKey++]));
            }

            // The card under the pointer, at length, over it.
            CardTip = new VisualElement { name = "card-tip", pickingMode = PickingMode.Ignore };
            CardTip.AddToClassList("card-tip");
            TipTitle = TipLabel("card-tip-title");
            TipLine = TipLabel("card-tip-line");
            TipCooldown = TipLabel("card-tip-cooldown");
            TipWhy = TipLabel("card-tip-why");
            CardTip.style.display = DisplayStyle.None;
            ui.Add(CardTip);

            BuildKeys(ui);

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("frame");
            ui.Add(frame);
        }

        private Label TipLabel(string cls)
        {
            var l = new Label("") { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            CardTip.Add(l);
            return l;
        }

        /// <summary>The deck's groups (LINE, SUPPORT, SPECIAL and the call-ins), hidden when none of their cards is in the match.</summary>
        private readonly System.Collections.Generic.List<VisualElement> _groups = new System.Collections.Generic.List<VisualElement>();

        private VisualElement Group(VisualElement parent, string side)
        {
            var g = new VisualElement(); g.AddToClassList("group");
            _groups.Add(g);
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

        // --- H: the keys ------------------------------------------------------------

        /// <summary>
        /// Every key, on one sheet, in the groups the player meets them in, written from <see cref="Controls"/> (PLAN §12.132):
        /// what the sheet says a key does is what the game does with it. A key on it is a button: clicked, the next key pressed
        /// is that action's (Escape: not changed). The cards' keys are one row each, and are changed in the table only.
        /// </summary>
        private readonly Dictionary<Controls.Act, Button> _keyButtons = new Dictionary<Controls.Act, Button>();
        private Label _keysNote;
        private static readonly Controls.Act[] UnitActs = { Controls.Act.Unit1, Controls.Act.Unit2, Controls.Act.Unit3, Controls.Act.Unit4, Controls.Act.Unit5, Controls.Act.Unit6, Controls.Act.Unit7 };
        private static readonly Controls.Act[] CallActs = { Controls.Act.Call1, Controls.Act.Call2, Controls.Act.Call3, Controls.Act.Call4, Controls.Act.Call5, Controls.Act.Call6 };

        private void BuildKeys(VisualElement ui)
        {
            KeysSheet = new VisualElement { name = "keys-sheet" };
            KeysSheet.AddToClassList("keys-sheet");
            var head = new VisualElement(); head.AddToClassList("keys-head");
            var title = new Label("KEYS"); title.AddToClassList("keys-title");
            _keysNote = new Label("CLICK A KEY TO CHANGE IT"); _keysNote.AddToClassList("keys-note");
            var reset = new Button(() => { Controls.Reset(); RefreshKeys(); }) { name = "keys-reset", text = "RESET KEYS", focusable = false };
            reset.AddToClassList("keys-close");
            var close = new Button(() => ShowKeys(false)) { name = "keys-close", text = "H OR ESC TO CLOSE", focusable = false };
            close.AddToClassList("keys-close");
            head.Add(title); head.Add(_keysNote); head.Add(reset); head.Add(close);
            KeysSheet.Add(head);
            var cols = new VisualElement(); cols.AddToClassList("keys-cols");
            KeysSheet.Add(cols);
            VisualElement col = null;
            for (int g = 0; g < Controls.Groups.Length; g++)
            {
                // Three columns: walking a man; the camera and the squads; the rest.
                if (g == 0 || g == 1 || g == 3) { col = new VisualElement(); col.AddToClassList("keys-col"); cols.Add(col); }
                string h = Controls.Groups[g];
                var gh = new Label(h); gh.AddToClassList("keys-group"); col.Add(gh);
                bool unitsDone = false, callsDone = false;
                foreach (var b in Controls.Table)
                {
                    if (b.Group != h) continue;
                    if (System.Array.IndexOf(UnitActs, b.Act) >= 0) { if (!unitsDone) { unitsDone = true; Row(col, string.Join(" ", UnitActs.Select(Controls.Short)), "YOUR UNITS", null); } continue; }
                    if (System.Array.IndexOf(CallActs, b.Act) >= 0) { if (!callsDone) { callsDone = true; Row(col, string.Join(" ", CallActs.Select(Controls.Short)), "CALL-INS", null); } continue; }
                    Row(col, Controls.Name(b.Act), b.What, b.Rebindable && b.Act != Controls.Act.Menu && b.Act != Controls.Act.FullScreen ? b.Act : (Controls.Act?)null);
                }
                if (h == Controls.GroupCards) { Row(col, "CLICK", "PLACE IT", null); Row(col, "RIGHT CLICK  ·  ESC", "PUT IT AWAY", null); }
                if (h == Controls.GroupPositions) { Row(col, "POINT AT ONE", "ITS PLATE OPENS: HOLD · GO · AUTO", null); Row(col, "RIGHT CLICK", "ON ITS PLATE: AUTO", null); }
            }
            KeysSheet.style.display = DisplayStyle.None;
            ui.Add(KeysSheet);
        }

        private void Row(VisualElement col, string keys, string what, Controls.Act? act)
        {
            var row = new VisualElement(); row.AddToClassList("keys-row");
            if (act.HasValue)
            {
                var a = act.Value;
                var kb = new Button(() => { Controls.BeginRebind(a); RefreshKeys(); }) { name = $"key-{a}", text = keys, focusable = false };
                kb.AddToClassList("keys-key"); kb.AddToClassList("keys-change");
                _keyButtons[a] = kb;
                row.Add(kb);
            }
            else { var kl = new Label(keys); kl.AddToClassList("keys-key"); row.Add(kl); }
            var wl = new Label(what); wl.AddToClassList("keys-what");
            row.Add(wl);
            col.Add(row);
        }

        /// <summary>The sheet's keys written again (a key changed, or the keys reset), and what it says at the top.</summary>
        public void RefreshKeys()
        {
            foreach (var kv in _keyButtons)
            {
                string t = Controls.Rebinding == kv.Key ? "PRESS A KEY..." : Controls.Name(kv.Key);
                if (kv.Value.text != t) kv.Value.text = t;
                kv.Value.EnableInClassList("on", Controls.Rebinding == kv.Key);
            }
            if (_keysNote != null)
            {
                string n = Controls.RebindNote.Length > 0 ? Controls.RebindNote : Controls.Rebinding.HasValue ? "PRESS A KEY · ESC: LEAVE IT" : "CLICK A KEY TO CHANGE IT";
                if (_keysNote.text != n) _keysNote.text = n;
            }
        }

        public void ToggleKeys() => ShowKeys(!KeysOpen);

        public void ShowKeys(bool on)
        {
            if (KeysSheet == null) return;
            if (!on) Controls.CancelRebind();
            RefreshKeys();
            KeysSheet.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (Buttons.TryGetValue("keys", out var b)) b.EnableInClassList("on", on);
        }

        // --- the objective and the clock ----------------------------------------------

        private int _clockShown = int.MinValue, _heldShown = -1;

        /// <summary>
        /// The objective and its clock, in the player's terms: what it is counting down to for him. Written when the
        /// second changes, or the line does.
        /// </summary>
        private void RefreshClock(SimState st)
        {
            int left, held = 0;
            if (st.ClockTicks > 0)
            {
                left = Mathf.CeilToInt((float)Match.ClockLeft(st));
                held = st.Mode == MatchMode.Assault ? FieldOrders.Held(st) : 0;
            }
            // A standard match has no clock of its own, but it ends at the cap, decided on the men's will.
            else left = Mathf.CeilToInt((float)(System.Math.Max(0, Root.Driver.Match.Cap - st.Tick) * Tune.Dt));
            if (left == _clockShown && held == _heldShown) return;
            _clockShown = left; _heldShown = held;
            ClockLine.text = st.ClockTicks > 0 ? ClockText(st, Root.PlayerSide, left, held) : StandardText(left);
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

        /// <summary>A standard match's objective: break the enemy's will; when the time is up, the steadier side has it.</summary>
        private static void Show(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        public static string StandardText(int left) => $"BREAK THEIR WILL · {left / 60}:{left % 60:00} LEFT";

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
            // (The pointer locked to a walked man's eyes: it is in the middle of the picture, not where it was left.)
            if (Root != null && Root.CameraRig != null && Root.CameraRig.MouseLocked) return false;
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
            // (Asked every frame, the HUD shown or not: the start screen is laid out for a phone too, and a phone turned
            // changes its height.)
            if (Screen.width != _screenW || Screen.height != _screenH || ForcePhone != _forcedPhone || CurrentPanel() != _configured)
            {
                _screenW = Screen.width; _screenH = Screen.height; _forcedPhone = ForcePhone;
                SetPhone(ForcePhone ?? (Page.Touch && Page.CssHeight() < PhoneBelow));
            }
            Refresh();
            LastMs = (float)_clock.Elapsed.TotalMilliseconds;
        }

        private void Refresh()
        {
            if (Root.Driver == null || !Visible) return;
            var st = Root.Driver.State;
            var cap = CaptureSettings.Active;
            bool replay = Root.Driver.IsReplay;
            Fit();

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
            string line = Orders.Line;
            if (OrdersLine.text != line) OrdersLine.text = line;
            RefreshClock(st);

            // A capture's levers: the sheet of the keys, a card under the pointer, the pointer itself.
            if (cap != null)
            {
                if (cap.Keys && !KeysOpen) ShowKeys(true);
                if (cap.HoverCard != null) HoveredCard = Deck.Find(Root.PlayerSide, cap.HoverCard);
                // (Without one, nowhere: a capture is not taken where the mouse happens to be.)
                var at = cap.Pointer != null && _ui.panel != null
                    ? new Vector2(cap.Pointer[0] * _ui.resolvedStyle.width, cap.Pointer[1] * _ui.resolvedStyle.height)
                    : new Vector2(-10000f, -10000f);
                Positions.Pointer = at;
                Tags.Pointer = at;
            }

            Positions.Update();
            Tags.Update();
            Roster.Update(st, Root.PlayerSide, Commander != null ? Commander.Selected : -1, replay);
            Radio.Update();
            if (cap == null)
            {
                // I: the thinking view (what each squad is doing and why). M: mark this moment; Shift and M: forget the marks.
                // A key being changed on the sheet takes the next key pressed, and nothing else has it (Escape: left as it was).
                if (Controls.Rebinding.HasValue)
                {
                    bool esc = Input.GetKeyDown(KeyCode.Escape);
                    Controls.PollRebind();
                    if (esc) EscapeTakenFrame = Time.frameCount;
                    RefreshKeys();
                }
                if (Controls.Down(Controls.Act.Thinking)) Tags.Thinking = !Tags.Thinking;
                if (Controls.Down(Controls.Act.Mark))
                {
                    if (Controls.Shift) Marks.Clear();
                    else Marks.Take();
                }
                // H: the sheet of the keys; Escape puts it away (and does nothing else that frame).
                if (Controls.Down(Controls.Act.Sheet)) ToggleKeys();
                else if (KeysOpen && EscapeTakenFrame != Time.frameCount && Input.GetKeyDown(KeyCode.Escape)) { ShowKeys(false); EscapeTakenFrame = Time.frameCount; }
                // J holds and G sends: the position under the pointer, else the selected squad's. (H held until Day 4:
                // H is the keys now.) Commanding only: walking a man, G is his grenade.
                if (!replay && (Controls.Down(Controls.Act.HoldHere) || Controls.Down(Controls.Act.GoHere)))
                {
                    var mouse = Input.mousePosition;
                    var plate = Positions.Near(RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(mouse.x, Screen.height - mouse.y)));
                    if (plate == null && Commander.Selected >= 0 && Commander.Selected < st.Squads.Count)
                        plate = Positions.Of(st.Squads[Commander.Selected].Target);
                    if (plate != null) Positions.Pull(plate.Cover, Controls.Down(Controls.Act.HoldHere) ? Lever.Hold : Lever.Go);
                }
            }

            Strip.State = st;
            Strip.Selected = Commander != null ? Commander.Selected : -1;
            var rig = Root.CameraRig;
            Strip.CameraX = rig.X;
            Strip.CameraHalfWidth = rig.ViewHalfWidth();
            // The camera's line: which view it has just changed to, for a moment; the whole time it follows a squad.
            if (rig.Mode != _lookShown) { _lookShown = rig.Mode; _lookUntil = Time.unscaledTime + LookSeconds; }
            bool away = rig.Mode != CameraRig.Look.Battle;
            if (Buttons.TryGetValue("view", out var viewButton) && viewButton.ClassListContains("on") != away) viewButton.EnableInClassList("on", away);
            bool soldier = rig.Soldier.On, walking = rig.Soldier.Controlling;
            // In a sniper's scope the picture is the scope's (PLAN §12.123; the Mac, 2026-12-08: the top strip, the hints and the
            // cards showed inside its black ring). The HUD comes back as the scope comes down. Down the iron sights too: the rear
            // aperture's dark is his rifle's, and the HUD showed grey through it (2026-12-09).
            var seen = walking && (rig.Soldier.Aim >= Sight.Scope || rig.Soldier.Aim == Sight.Sights && rig.Soldier.AdsWeight > 0.5f) ? Visibility.Hidden : Visibility.Visible;
            if (_root.style.visibility.value != seen) _root.style.visibility = seen;
            if (Buttons.TryGetValue("soldier", out var soldierButton) && soldierButton.ClassListContains("on") != soldier) soldierButton.EnableInClassList("on", soldier);
            // (On a phone, walking a man: the pad, and the deck put away under it; the cards are commanding's.)
            bool padOn = walking && rig.Finger;
            Pad.Refresh(padOn);
            // Walking a man, the HUD is thinned (Hud.uss, `.walking`): the deck's bar and the radio put away, the squad cards
            // made small; the hints, the mode, his rounds and the crosshair stay (the firebase, Rice Fields, The Dikes, LZ X-Ray
            // and Broken Arrow played over his shoulder, 2026-12-11: the command HUD took a quarter of the picture).
            if (_ui != null && _ui.ClassListContains("walking") != walking) _ui.EnableInClassList("walking", walking);
            string mode = walking ? "SOLDIER" : "COMMAND";
            if (ModeBadge.text != mode) { ModeBadge.text = mode; ModeBadge.EnableInClassList("soldier", walking); }
            bool carryOn = Commander != null && Commander.AwaitingClick;
            if (CarryOn.style.display.value == DisplayStyle.None == carryOn) Show(CarryOn, carryOn);
            string camera = walking ? Controls.HintLine(Controls.Mode.Soldier, Commander.OnMe)
                          : soldier ? $"OVER A MAN'S SHOULDER · {Controls.Short(Controls.Act.PanLeft)} {Controls.Short(Controls.Act.PanRight)}: THE NEXT MAN · {Controls.Short(Controls.Act.Take)}: TAKE HIM · ESC: BACK"
                          : Commander != null && Commander.FollowingFight ? "FOLLOWING THE FIGHT · O OR A PAN LETS GO"
                          : rig.Follow != null ? "FOLLOWING THE SQUAD · SPACE OR A PAN LETS GO"
                          : Time.unscaledTime < _lookUntil ? $"VIEW · {CameraRig.LookNames[(int)rig.Mode]} · L FOR THE NEXT" : "";
            if (CameraLine.text != camera) { CameraLine.text = camera; Show(CameraLine, camera.Length > 0); }
            // The strip's pips are drawn again a few times a second, not every frame: a man crosses
            // one of its pixels in about a second, and every time the panel's geometry changes the
            // frame it changes in runs long (3 to 4 ms in a browser, measured: PLAN §12.23). The
            // camera's window over it is a transform, and follows the camera every frame.
            if (st.Tick < _stripTick || st.Tick - _stripTick >= StripEvery || _stripTick < 0 || _stripSelected != Strip.Selected)
            {
                _stripTick = st.Tick;
                _stripSelected = Strip.Selected;
                Strip.MarkDirtyRepaint();
                Strip.PlaceCalls();
            }
            Strip.PlaceWindow();

            double cpNow = st.Cp[(int)Root.PlayerSide];
            int cpInt = Mathf.FloorToInt((float)cpNow);
            if (cpInt != _cpShown) { _cpShown = cpInt; CpValue.text = cpInt.ToString(); }
            bool groupsDirty = false;
            foreach (var v in Cards)
            {
                int cd = Deck.CooldownLeft(st, Root.PlayerSide, v.Card);
                int cost = Deck.CostOf(st, v.Card), wait = Deck.CooldownOf(st, v.Card);
                v.ShowCost(cost);
                // (A campaign's veteran squad waiting to be raised with this card, §12.76.)
                v.ShowVeteran(VeteranWaiting(st, v.Card));
                // (A card this match has not got is not shown: the napalm, on a map with no forest.)
                var show = Deck.Has(st, Root.PlayerSide, v.Card) ? DisplayStyle.Flex : DisplayStyle.None;
                if (v.style.display != show) { v.style.display = show; groupsDirty = true; }
                v.Set(cpNow < cost, wait > 0 ? (float)cd / wait : 0f, Deployer.Armed == v.Card, Mathf.CeilToInt((float)(cd * Tune.Dt)));
            }
            // A group with none of its cards in this match is not shown, header and all (audit item 5: Broken Arrow's deck
            // has no special cards, and its SPECIAL was left hanging under the row).
            if (groupsDirty)
                foreach (var g in _groups)
                {
                    bool any = false;
                    foreach (var c in g.Q(className: "group-cards").Children()) any |= c.style.display != DisplayStyle.None;
                    var gs = any ? DisplayStyle.Flex : DisplayStyle.None;
                    if (g.style.display != gs) g.style.display = gs;
                }
            RefreshTip(st, replay);

            PlaceCallTags(st);

            PauseGlyph.Kind = Root.Paused ? Glyph.Shape.Play : Glyph.Shape.Pause;
            Buttons["pause"].EnableInClassList("on", Root.Paused);
            if (Root.Speed != _speedShown) { _speedShown = Root.Speed; Buttons["speed"].text = $"{Root.Speed:0}×"; }
            Buttons["speed"].EnableInClassList("on", Root.Speed > 1f);
            Buttons["snd"].EnableInClassList("on", Sound);
            Buttons["mus"].EnableInClassList("on", Music);
            Buttons["full"].EnableInClassList("on", FullScreen.On);
            if (Buttons.TryGetValue("fight", out var fight)) fight.EnableInClassList("on", Commander.FollowingFight);
            if (Buttons.TryGetValue("glass", out var glass)) glass.EnableInClassList("on", Root.CameraRig.FieldGlasses);

            // In hand, the hint says where the card goes. (What a card buys is said over it now, CardTip; with a card
            // under the pointer the hint gives way to it.)
            var hint = (Deployer.Armed, Deployer.HasTarget, Deployer.TargetLane * 10 + Deployer.TargetPost, HoveredCard != null);
            if (!hint.Equals(_hintFor) || ArmedHint.text == null)
            {
                _hintFor = hint;
                int lanes = st.Lanes.Length;
                ArmedHint.text = Deployer.Armed == null || HoveredCard != null ? ""
                    : Page.Touch
                        ? (Deployer.HasTarget && Deployer.TargetPost >= 0 ? $"{Deployer.Armed.Name} — {PostName(Deployer.TargetPost)} · TAP TO SEND THEM UP"
                           : Deployer.HasTarget ? $"{Deployer.Armed.Name} — {LaneName(Deployer.TargetLane % lanes, lanes)} · TAP WHERE IT GOES, OR A LANE'S TAG · ITS CARD AGAIN TO CANCEL"
                           : $"{Deployer.Armed.Name} — TAP THE GROUND · DRAG TO LOOK ALONG THE LINE")
                    : Deployer.HasTarget && Deployer.TargetPost >= 0
                        ? $"{Deployer.Armed.Name} — {PostName(Deployer.TargetPost)} · CLICK TO SEND THEM UP · DOWN KEY: A LANE · RIGHT CLICK TO CANCEL"
                    : Deployer.HasTarget
                        ? $"{Deployer.Armed.Name} — {LaneName(Deployer.TargetLane % lanes, lanes)} · CLICK TO PLACE · UP AND DOWN KEYS: ANOTHER LANE{(Deployer.PostFor(Deployer.Armed) >= 0 ? " OR THE " + PostName(Deployer.PostFor(Deployer.Armed)) : "")} · RIGHT CLICK TO CANCEL"
                        : $"{Deployer.Armed.Name} — POINT AT THE GROUND";
            }
            LaneSelector();

            ReadEvents(st);
            Tutor.Update(Time.unscaledDeltaTime, (float)st.Tick / Tune.TickHz);
            string taught = Tutor.Showing ?? "";
            if (TutorLine.text != taught) { TutorLine.text = taught; Show(TutorLine, taught.Length > 0); }
        }

        private int _stripSelected = -2;

        private bool VeteranWaiting(SimState st, Card card)
        {
            if (st.Veterans == null) return false;
            var waiting = st.Veterans[(int)Root.PlayerSide];
            for (int i = 0; i < waiting.Count; i++) if (waiting[i].Card == card.Id) return true;
            return false;
        }

        /// <summary>
        /// The bars fitted to the panel's width: below <see cref="NarrowBelow"/> they are drawn narrower, and a deck wider
        /// than its bar is scaled down to it. Measured when the panel's size, or the deck's, has changed.
        /// </summary>
        private void Fit()
        {
            float w = _ui.resolvedStyle.width;
            if (float.IsNaN(w) || w <= 0) return;
            float h = _ui.resolvedStyle.height;
            if (Mathf.Abs(w - _widthFitted) > 0.5f || Mathf.Abs(h - _heightFitted) > 0.5f)
            {
                _widthFitted = w; _heightFitted = h;
                bool narrow = w < NarrowBelow;
                if (narrow != _narrow) { _narrow = narrow; _ui.EnableInClassList("narrow", narrow); }
                _fitDirty = true;
            }
            if (!_fitDirty) return;
            _fitDirty = false;
            float room = _bottom.contentRect.width, need = _deck.layout.width;
            if (float.IsNaN(room) || float.IsNaN(need) || room <= 0 || need <= 0) { _fitDirty = true; return; }
            float s = need > room ? room / need : 1f;
            // On a phone the bar is lower than the cards are tall: scaled to its height too (the groups' titles over it).
            if (Phone)
            {
                float roomH = _bottom.contentRect.height + PhoneDeckOverhang, needH = _deck.layout.height;
                if (!float.IsNaN(roomH) && !float.IsNaN(needH) && needH > roomH && roomH > 0) s = Mathf.Min(s, roomH / needH);
            }
            _deck.style.scale = new Scale(new Vector3(s, s, 1f));
        }

        // --- a phone (PLAN §12.105) ---------------------------------------------------------

        /// <summary>
        /// Below this height in CSS pixels a touch screen is a phone held sideways (320 to 430 of them) and the HUD is laid
        /// out for it: a panel <see cref="PhonePanelHeight"/> high whatever the screen's pixels, so a card is a finger's
        /// width, and the <c>phone</c> class in Hud.uss, which makes the bars lower and leaves out what a finger cannot use
        /// (the radio, the keys). A tablet is taller: it has the computer's HUD, with the touch buttons.
        /// </summary>
        public const float PhoneBelow = 560f;
        /// <summary>The panel's height on a phone, panel pixels: 640 on a phone 390 CSS pixels high makes a card 44 of them wide.</summary>
        public const int PhonePanelHeight = 640;
        /// <summary>How far the deck's group titles may stand over its bar on a phone, panel pixels.</summary>
        public const float PhoneDeckOverhang = 8f;
        /// <summary>A test's (or the editor's) say: the phone's HUD, or not, whatever the screen; null, the screen decides.</summary>
        public static bool? ForcePhone;
        /// <summary>The HUD is laid out for a phone now.</summary>
        public bool Phone { get; private set; }
        private float _heightFitted = -1f;
        private PanelSettings _asset, _phonePanel, _configured;
        private int _screenW = -1, _screenH = -1;
        private bool? _forcedPhone;
        private PanelSettings CurrentPanel() => _doc != null ? _doc.panelSettings : null;
        private UIDocument _doc;

        private void SetPhone(bool on)
        {
            var doc = _doc ??= GetComponent<UIDocument>();
            if (_root == null) return;
            _root.EnableInClassList("touch", Page.Touch || on);
            Phone = on;
            if (GameRoot.Instance != null && GameRoot.Instance.CameraRig != null) GameRoot.Instance.CameraRig.Phone = on;
            _root.EnableInClassList("phone", on);
            var ps = doc.panelSettings;
            if (ps == null || _asset == null) return;
            if (on)
            {
                // (A copy, so the asset is never changed: in the editor a change to it would be saved. A test's own copy
                // is changed where it is.)
                if (ps == _asset)
                {
                    if (_phonePanel == null) { _phonePanel = Instantiate(_asset); _phonePanel.name = "HUD panel (phone)"; }
                    doc.panelSettings = ps = _phonePanel;
                }
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 1f;
                ps.referenceResolution = new Vector2Int(PhonePanelHeight * 16 / 9, PhonePanelHeight);
            }
            else if (ps == _phonePanel) doc.panelSettings = _asset;
            else if (ps != _asset)
            {
                ps.scaleMode = _asset.scaleMode; ps.screenMatchMode = _asset.screenMatchMode;
                ps.match = _asset.match; ps.referenceResolution = _asset.referenceResolution;
            }
            _configured = doc.panelSettings;
            _fitDirty = true;
        }

        /// <summary>How much the deck is scaled down to fit (1: not at all).</summary>
        public float DeckScale => _deck != null ? _deck.resolvedStyle.scale.value.x : 1f;

        // --- the card under the pointer ------------------------------------------------

        private bool _tipShown;

        /// <summary>
        /// The card under the pointer, said over it (PLAN §12.80, Day 4): what it does, its cost, its cool-down, and why
        /// it cannot be bought now. Written when one of those changes; placed over its card.
        /// </summary>
        private void RefreshTip(SimState st, bool replay)
        {
            var card = HoveredCard;
            if (card == null)
            {
                if (_tipShown) { _tipShown = false; CardTip.style.display = DisplayStyle.None; _tipFor = default; }
                return;
            }
            var me = Root.PlayerSide;
            int cost = Deck.CostOf(st, card);
            int cool = Mathf.CeilToInt((float)(Deck.CooldownLeft(st, me, card) * Tune.Dt));
            int cp = Mathf.FloorToInt((float)st.Cp[(int)me]);
            string why = replay ? "replay" : Deck.Blocked(st, me, card);
            bool vet = VeteranWaiting(st, card);
            var key = (card, why, cp, cool, cost, vet);
            if (!key.Equals(_tipFor))
            {
                _tipFor = key;
                TipTitle.text = $"{card.Name} · {cost} CP";
                TipLine.text = CardText.Line(card, me) + (vet ? " · VETERANS ARE WAITING FOR IT" : "");
                int wait = Mathf.RoundToInt((float)(Deck.CooldownOf(st, card) * Tune.Dt));
                TipCooldown.text = wait > 0 ? $"COOL-DOWN {wait} S AFTER EACH USE" : "NO COOL-DOWN";
                TipWhy.text = WhyNot(why, card, cost, cp, cool, KeyOf(card));
                TipWhy.EnableInClassList("blocked", why != null);
            }
            var view = Cards.Find(v => v.Card == card);
            if (view == null || view.panel == null) return;
            var r = view.worldBound;
            float w = _ui.resolvedStyle.width, h = _ui.resolvedStyle.height, tipW = TipWidth;
            float left = Mathf.Clamp(r.center.x - tipW * 0.5f, 40f, Mathf.Max(40f, w - tipW - 12f));
            CardTip.style.left = Mathf.Round(left);
            CardTip.style.bottom = Mathf.Round(h - r.yMin + 8f);
            if (!_tipShown) { _tipShown = true; CardTip.style.display = DisplayStyle.Flex; }
        }

        /// <summary>The card tip's width, panel pixels (Hud.uss .card-tip).</summary>
        public const float TipWidth = 340f;

        /// <summary>The key that plays a card, as its face shows it.</summary>
        private string KeyOf(Card card)
        {
            int unit = 0, call = 0;
            foreach (var c in Deck.For(Root.PlayerSide))
            {
                bool isCall = c.Group == CardGroup.Call;
                if (c == card) return Controls.Short(isCall ? Deployer.CallKeys[call] : Deployer.UnitKeys[unit]);
                if (isCall) call++; else unit++;
            }
            return "";
        }

        /// <summary>Why a card cannot be played now, in the player's words (Deck.Blocked's reasons); or how to play it.</summary>
        public static string WhyNot(string blocked, Card card, int cost, int cp, int coolSeconds, string key) => blocked switch
        {
            null when Page.Touch => card.Group == CardGroup.Call ? "READY · TAP IT, THEN WHERE IT IS TO LAND" : "READY · TAP IT, THEN A LANE",
            null => card.Group == CardGroup.Call ? $"READY · CLICK IT (OR {key}), THEN WHERE IT IS TO LAND" : $"READY · CLICK IT (OR {key}), THEN A LANE",
            "not enough CP" => $"NOT ENOUGH CP: {cost} NEEDED, {cp} IN HAND",
            "cooling down" => $"COOLING DOWN: READY IN {Mathf.Max(1, coolSeconds)} S",
            "force cap" => $"YOUR FORCE IS FULL: {Tune.ForceCap} MEN IN THE FIELD",
            "match over" => "THE MATCH IS OVER",
            "not in this operation" => "NOT IN THIS OPERATION",
            "replay" => "A REPLAY: NOTHING IS BOUGHT IN ONE",
            _ => blocked.ToUpperInvariant(),
        };

        /// <summary>
        /// The lane tags and the pointer's tag, while a card is in hand. Each lane's tag sits at the
        /// right of the picture at the height its lane's ground is drawn at; the pointer's says what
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
                var display = armed && lane < lanes ? DisplayStyle.Flex : DisplayStyle.None;
                if (tag.style.display != display) tag.style.display = display;
                if (!armed || lane >= lanes) continue;
                string name = LaneName(lane, lanes);
                if (tag.text != name) tag.text = name;
                var arrow = LaneArrow(lane, lanes);
                _laneArrows[lane].Kind = arrow;
                tag.EnableInClassList("arrowed", arrow != Glyph.Shape.None);
                var cam = Root.CameraRig.Camera;
                // The lane's ground near the picture's right edge: its height on the screen. By the
                // viewport, not the screen (PositionPlates): the picture is not always the screen's size.
                var probe = cam.ViewportToWorldPoint(new Vector3(0.92f, 0.5f, Coords.Camera.SimZ - (float)Coords.Lanes[lane]));
                double x = probe.x, z = Coords.Lanes[lane];
                var vp = cam.WorldToViewportPoint(Coords.World(x, z, (float)Root.Ground.HeightAt(x, z)));
                float panelH = _root.resolvedStyle.height;
                // (Between the bars: 190 panel pixels from each edge on a computer, the bars' own on a phone, PLAN §12.105.)
                float margin = Phone ? 110f : 190f;
                float top = Mathf.Round(Mathf.Clamp((1f - vp.y) * panelH - LaneTagHeight * 0.5f, margin + LaneTagHeight + 6f, panelH - margin - lane * (LaneTagHeight + 6f)));
                tag.style.translate = new Translate(0, top);
                tag.EnableInClassList("lit", Deployer.TargetLane == lane && Deployer.TargetPost < 0);
                highest = Mathf.Min(highest, top);
            }
            // The post's tag, above the lanes': there only when the card in hand can go up it.
            bool post = armed && Deployer.PostFor(Deployer.Armed) == 0;
            var postDisplay = post ? DisplayStyle.Flex : DisplayStyle.None;
            if (PostTag.style.display != postDisplay) PostTag.style.display = postDisplay;
            if (post)
            {
                if (PostTag.text != PostName(0)) PostTag.text = PostName(0);
                PostTag.style.translate = new Translate(0, highest - LaneTagHeight - 6f);
                PostTag.EnableInClassList("lit", Deployer.TargetPost == 0);
            }
            var aimDisplay = armed && CaptureSettings.Active == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (AimTag.style.display != aimDisplay) AimTag.style.display = aimDisplay;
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
                string where = Deployer.TargetPost >= 0 ? PostName(Deployer.TargetPost) : LaneName(Deployer.TargetLane % lanes, lanes);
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

        /// <summary>The lane tags' distance from the right edge, and their height, panel pixels.</summary>
        public const float LaneTagRight = 52f, LaneTagHeight = 26f;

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
                // AirCav (Day 6): a lift holding off a hot LZ.
                case EventKind.LzHot: return mine ? "RADIO — LZ IS HOT. THE LIFT IS HOLDING OFF" : "RADIO — THEIR LZ IS UNDER OUR GUNS. THE HELICOPTERS HOLD OFF";
            }
            return null;
        }

        private const string RadioPrefix = "RADIO — ";

        /// <summary>
        /// The radio log's line for an event, from the player's side, and the place along the line it is about (NaN: none).
        /// The Warfare 1944 rules' calls (<see cref="RadioLine"/>) and, since Day 4, what a player who was looking
        /// elsewhere needs to know: first contact, a squad broken, a built position or one of an assault's taken, a call on
        /// its way, a helicopter down, the tower or a bridge fallen.
        /// </summary>
        public static string LogLine(SimState st, SimEvent e, Side me, out double x)
        {
            x = e.X ?? double.NaN;
            bool mine = e.Side == me;
            string said = RadioLine(e, me);
            if (said != null)
            {
                if (said.StartsWith(RadioPrefix)) said = said.Substring(RadioPrefix.Length);
                if (e.Kind == EventKind.Outflanked) x = FrontOf(st, e.Side);
                else if (double.IsNaN(x) && e.Kind != EventKind.LimpHome) x = SquadX(st, e.Id);
                return said;
            }
            switch (e.Kind)
            {
                case EventKind.Contact when mine && e.Id >= 0 && e.Id < st.Squads.Count:
                {
                    var sq = st.Squads[e.Id];
                    if (double.IsNaN(x)) x = sq.AnchorX;
                    return $"CONTACT · {CardText.SquadTitle(st, sq)} · {LaneName(sq.Lane, st.Lanes.Length)}";
                }
                // Hearing and Refuse (PLAN §12.200): a squad shot at by men it did not know of, either side's; one of his
                // turning to its flank.
                case EventKind.Ambushed when e.Id >= 0 && e.Id < st.Squads.Count:
                {
                    var sq = st.Squads[e.Id];
                    x = sq.AnchorX;
                    return mine ? $"{CardText.SquadTitle(st, sq)} CAUGHT UNAWARES" : $"ENEMY {CardText.SquadName(sq)} CAUGHT UNAWARES";
                }
                case EventKind.FlankFaced when mine && e.Id >= 0 && e.Id < st.Squads.Count:
                {
                    var sq = st.Squads[e.Id];
                    x = sq.AnchorX;
                    return $"{CardText.SquadTitle(st, sq)} TURNING TO ITS FLANK";
                }
                // Pointman (PLAN §12.206): a trap the man he walks has seen in time.
                case EventKind.TrapFound when mine: return $"A TRAP, MARKED · {LaneName(Lane(st, e.Z ?? 0), st.Lanes.Length)}";
                case EventKind.SquadBroke when e.Id >= 0 && e.Id < st.Squads.Count:
                {
                    var sq = st.Squads[e.Id];
                    x = sq.AnchorX;
                    // (In the radio's own words: no article or verb to agree with ENGINEERS or AN NVA SQUAD.)
                    return mine ? $"{CardText.SquadTitle(st, sq)} BROKEN, FALLING BACK" : $"ENEMY {CardText.SquadName(sq)} BROKEN";
                }
                case EventKind.PositionTaken when e.Id >= 0 && e.Id < st.Cover.Count:
                {
                    var c = st.Cover[e.Id];
                    bool objective = System.Array.IndexOf(st.Objectives, c.Id) >= 0;
                    if (!objective && !Fieldcraft.Built(c)) return null;
                    x = c.X;
                    string what = PositionPlates.KindName(c.Kind);
                    return mine ? $"WE HAVE THE {what} · {LaneName(Lane(st, c.Z), st.Lanes.Length)}" : $"THEY HAVE TAKEN THE {what} · {LaneName(Lane(st, c.Z), st.Lanes.Length)}";
                }
                case EventKind.CallIn when mine && e.Rounds != Inbound.Ranging:
                {
                    int s = Mathf.CeilToInt((float)((e.Amount ?? 0) * Tune.Dt));
                    string what = e.Rounds == Inbound.Guns ? "THE GUNS" : e.Rounds == Inbound.Jet ? "THE AIR STRIKE" : e.Rounds == Inbound.SmokeShells ? "SMOKE"
                        : e.Rounds == Inbound.Napalm ? "NAPALM" : e.Rounds == Inbound.Lift ? "THE LIFT" : "THE DUSTOFF";
                    return $"{what} ON THE WAY · {s} SECONDS";
                }
                // AirCav: the enemy's helicopters coming in, for the side with the rockets.
                case EventKind.CallIn when e.Rounds == Inbound.Lift: return "HELICOPTERS COMING IN TO THEIR LZ";
                case EventKind.ShotDown: return mine ? "THE HELICOPTER IS DOWN" : "WE BROUGHT THEIR HELICOPTER DOWN";
                case EventKind.Collapsed: return "THE WATCHTOWER IS DOWN";
                case EventKind.BridgeFell: return "A BRIDGE IS DOWN";
                case EventKind.BridgeRebuilt: return mine ? "THE BRIDGE IS UP AGAIN" : "THEY HAVE PUT THE BRIDGE BACK";
            }
            return null;
        }

        private static double SquadX(SimState st, int squad) => squad >= 0 && squad < st.Squads.Count ? st.Squads[squad].AnchorX : double.NaN;

        private static double FrontOf(SimState st, Side side) => st.Front[(int)side];

        private static int Lane(SimState st, double z)
        {
            int lane = 0;
            for (int k = 1; k < st.Lanes.Length; k++) if (System.Math.Abs(z - st.Lanes[k]) < System.Math.Abs(z - st.Lanes[lane])) lane = k;
            return lane;
        }

        /// <summary>What has just happened to the player's side: the radio's calls, and the lessons it calls for.</summary>
        private void ReadEvents(SimState st)
        {
            var me = Root.PlayerSide;
            if (_eventsRead > st.Events.Count) { _eventsRead = 0; Radio.Clear(); }
            for (; _eventsRead < st.Events.Count; _eventsRead++)
            {
                var e = st.Events[_eventsRead];
                switch (e.Kind)
                {
                    case EventKind.CoverTaken when e.Side == me: Tutor.Teach("cover"); break;
                    case EventKind.Pinned when e.Side == me: Tutor.Teach("pinned"); break;
                    case EventKind.RangedIn when e.Side != me: Tutor.Teach("ranged"); break;
                    case EventKind.SquadBroke when e.Side == me: Tutor.Teach("broken"); break;
                    case EventKind.Contact when e.Side == me: Tutor.Teach("contact"); Tutor.Teach("strip"); break;
                    case EventKind.Fire when e.Side == me: Tutor.Teach("lanes"); break;
                    // (A trap is its own side's: sprung on the player's men, he is told how to see the next one.)
                    case EventKind.TrapSprung: Tutor.Teach(st.Pointman && e.Side != me ? "trapped" : "trap"); break;
                    case EventKind.TrapFound when e.Side == me: Tutor.Teach("found"); break;
                    case EventKind.Posted when e.Side == me: Tutor.Teach("posted"); break;
                    case EventKind.FirstContact: Tutor.Teach("concealed"); Tutor.Teach("glasses"); break;
                    case EventKind.SquadSpawned when e.Side == me: Tutor.Teach("roster"); break;
                    case EventKind.GoesToSee when e.Side != me: Tutor.Teach(Hearing.Lured(st.Squads[e.Id]) ? "drawn" : "looked"); break;
                }
                string said = LogLine(st, e, me, out double x);
                if (said != null) { Radio.Say(said, e.Tick, x); Tutor.Teach("radio"); }
            }
            // The man he walks (Hearing): gone off by himself, seen and heard for himself; and with one in his sights who does not know of him.
            if (st.Hearing && Commander != null && Commander.Held >= 0 && Commander.Held < st.Men.Count)
            {
                var him = st.Men[Commander.Held];
                if (him.Lone) Tutor.Teach("sneak");
                // (Within a throw of one that has not found him.)
                if (him.Lone && st.Stones)
                    for (int i = 0; i < st.Squads.Count; i++)
                    {
                        var sq = st.Squads[i];
                        if (sq.Side != me && Squads.AnyAlive(st, i) && !Hearing.Knows(st, sq) && JsMath.Hypot(sq.AnchorX - him.X, sq.AnchorZ - him.Z) < Tune.StoneReach - 3) { Tutor.Teach("stone"); break; }
                    }
                if (him.Alive && Possess.Aimed(st, him, out _) is Man on && Hearing.Unawares(st, him, on)) Tutor.Teach("unaware");
            }
            // A squad of his closing with the enemy, by bounds (Tactics): no event says so, its task does.
            if (st.Tactics)
                for (int i = 0; i < st.Squads.Count; i++)
                    if (st.Squads[i].Side == me && st.Squads[i].Task == SquadTask.Close && Squads.AnyAlive(st, i)) { Tutor.Teach("bound"); break; }
        }

        /// <summary>
        /// A vertical gradient texture: USS has no gradients, a 1 x 64 texture does. The top colour down to `from` of the
        /// way, then falling off to the bottom colour by `to`.
        /// </summary>
        private static Texture2D Gradient(Color32 top, Color32 bottom, float from = 0.35f, float to = 1f)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "hud gradient" };
            for (int y = 0; y < 64; y++)
            {
                float f = y / 63f;
                // Opaque for the upper part, as the reference, then falling off over the sky.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, f));
                t.SetPixel(0, 63 - y, Color.Lerp(top, bottom, k));
            }
            t.Apply(false, true);
            return t;
        }
    }
}
