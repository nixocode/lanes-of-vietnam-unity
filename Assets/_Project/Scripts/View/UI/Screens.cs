using System;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    public enum FlowState { Start, Opening, Playing, Paused, Over, Campaign, Requisition }

    /// <summary>
    /// Match flow (PLAN §12.5): the start screen over the live scene, the
    /// opening, pause and settings, the two endings, and the replay.
    ///
    /// Every screen action is a public method — <see cref="Deploy"/>,
    /// <see cref="Skip"/>, <see cref="OpenSettings"/>, <see cref="Resume"/>,
    /// <see cref="WatchReplay"/>, <see cref="ToMenu"/> — and the buttons only
    /// call them, so UIAudit drives exactly what a click drives.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-50)]
    public sealed partial class Screens : MonoBehaviour
    {
        public GameRoot Root;
        public Hud Hud;
        public Commander Commander;
        public Deployer Deployer;

        public FlowState State { get; private set; } = FlowState.Start;

        // What the start screen has chosen.
        public Side ChosenSide { get; private set; } = Side.Us;
        public MatchLength ChosenLength { get; private set; } = MatchLength.Standard;
        public Difficulty ChosenLevel { get; private set; } = Difficulty.Veteran;
        /// <summary>The operation chosen (PLAN §12.27, Phase S): the firebase, until another is.</summary>
        public Scenario ChosenScenario { get; private set; } = Scenarios.Firebase;

        public VisualElement StartPanel { get; private set; }
        public VisualElement SettingsPanel { get; private set; }
        public VisualElement EndPanel { get; private set; }
        /// <summary>The chosen operation's briefing, beside the start screen: its title, its date line, the briefing and the orders.</summary>
        public VisualElement BriefPanel { get; private set; }
        public Label BriefTitle { get; private set; }
        public Label BriefMeta { get; private set; }
        public Label BriefText { get; private set; }
        public Label BriefOrders { get; private set; }
        public Label Subtitle { get; private set; }
        public Label EndTitle { get; private set; }
        public Label EndReason { get; private set; }
        public Label EndVerdict { get; private set; }
        public Label Report { get; private set; }
        /// <summary>The end screen's figures, by id (losses, ground, squad, veterans, merit): the box, its figure, the line under it.</summary>
        public readonly Dictionary<string, (VisualElement box, Label value, Label sub)> EndFigures = new Dictionary<string, (VisualElement, Label, Label)>();
        public Label ReplayBanner { get; private set; }
        public readonly Dictionary<string, Button> Buttons = new Dictionary<string, Button>();

        /// <summary>The ending's outcome text, for UIAudit: "THE LINE HELD", "THE WIRE IS BREACHED", ...</summary>
        public string Outcome { get; private set; }

        private float _openingT, _overT, _panT;
        /// <summary>The card a change of map is made under (Begin).</summary>
        private Label _preparing;
        /// <summary>A world is being built under the card: nothing else is begun meanwhile.</summary>
        public bool Preparing { get; private set; }
        private IReadOnlyList<LiveMatch.Applied> _lastLog;
        private MatchLength _lastLength;
        private Difficulty _lastLevel;
        private Scenario _lastScenario;
        private Side _lastSide;
        private int _lastSeed;
        private MatchOptions _lastGiven;

        /// <summary>The opening: seconds, and where the camera travels (sim x).</summary>
        public const float OpeningSeconds = 7f;
        private const float OpeningFromX = 38f, OpeningToX = -14f;
        /// <summary>The opening's pan, from the enemy's end toward the Americans', on the map's own ends (Rice Fields has them the other way).</summary>
        private float OpeningFrom => Root.Scenario.Map.UsEast ? -OpeningFromX : OpeningFromX;
        private float OpeningTo => Root.Scenario.Map.UsEast ? -OpeningToX : OpeningToX;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            BuildStart(root);
            BuildSettings(root);
            BuildEnd(root);
            BuildCampaign(root);
            Subtitle = new Label("") { name = "subtitle", pickingMode = PickingMode.Ignore };
            Subtitle.AddToClassList("subtitle");
            root.Add(Subtitle);
            ReplayBanner = new Label("REPLAY") { name = "replay-banner", pickingMode = PickingMode.Ignore };
            ReplayBanner.AddToClassList("replay-banner");
            root.Add(ReplayBanner);
            _preparing = new Label("PREPARING THE FIELD") { name = "preparing", pickingMode = PickingMode.Position };
            _preparing.AddToClassList("preparing");
            _preparing.style.display = DisplayStyle.None;
            root.Add(_preparing);
            Hud.SettingsRequested += OpenSettings;
            Commander.OpenMenu = OpenSettings;
            if (CaptureSettings.Active != null) Enter(FlowState.Playing);
            else
            {
                // (An address that names an operation, `?scenario=rice-fields`, opens with it chosen, as the world behind
                // the menu already is: GameRoot builds it.)
                var asked = Scenarios.ById(PerfProbe.Param("scenario") ?? "");
                if (asked != null) ChooseScenario(asked);
                Enter(FlowState.Start);
            }
        }

        // --- building ---------------------------------------------------------

        private Button Btn(VisualElement parent, string id, string text, Action onClick, string cls = "screen-button")
        {
            // (Not one takes the keyboard, as in the HUD: Space and Enter would press it again, Tab move on to the next.)
            var b = new Button(onClick) { name = $"btn-{id}", text = text, focusable = false };
            b.AddToClassList(cls);
            parent.Add(b);
            Buttons[id] = b;
            return b;
        }

        private static Label Text(VisualElement parent, string text, string cls)
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        /// <summary>The music's credit, in the form its author gives (incompetech.com, "Licenses": CC BY 4.0).</summary>
        public const string MusicCredit =
            "MUSIC   \"Drums of the Deep\" and \"Crypto\", Kevin MacLeod (incompetech.com)\n" +
            "Licensed under Creative Commons: By Attribution 4.0 · https://creativecommons.org/licenses/by/4.0/";

        /// <summary>
        /// What else the game is made from (ASSETS.md has each item, its licence and its hash). The motion
        /// capture's line is in the words its database asks for; the fonts' licence asks to be named.
        /// </summary>
        public const string Credits =
            "ANIMATION Adobe Mixamo; mocap.cs.cmu.edu (created with funding from NSF EIA-0196217) · " +
            "SOUND Sonniss #GameAudioGDC, The Free Firearm Sound Library (CC0), US armed forces footage (public domain)\n" +
            "GROUND, PLANTS, SKY Poly Haven and ambientCG (CC0) · TERRAIN SRTM (NASA/USGS) via AWS Terrain Tiles · " +
            "BODIES MakeHuman (CC0) · TYPE Black Ops One, Bebas Neue, Courier Prime, Stardos Stencil (SIL Open Font License 1.1)\n" +
            // The weapons: each its author's, under CC BY 4.0, changed here (turned, scaled, thinned, re-baked): ASSETS.md.
            "WEAPONS (Sketchfab, CC BY 4.0, adapted) M16A1 SeveN-Models · AK-47 billyjackman3d · SKS haoliu95 · M60 studiolab.dev · " +
            "RPD Polly_Hermiston · PPSh-41 Artem.Goyko · M3 XxRxX · Hunting Rifle Tnkii · Mosin PU Kazches · M79 denis1.eremin · RPG-7 javadbayat\n" +
            "AIRCRAFT (Sketchfab, CC BY 4.0, adapted) F100 manilov.ap · UH-1 B TonyWony · RADIO PRC-77 hurraciodurrski\n" +
            // The field's and the bases' things (tools/blender/dressing_import.py), likewise cut and re-baked.
            "FIELD (Sketchfab, CC BY 4.0, adapted) Termite Mound Chaitanya Krishnan · Mossy Beach Boulder sixonetwo · " +
            "Mossy old tree log Julian Malik · Old Ammo Crate SuperMopsek · Crates And Barrels SpatialNeglect · " +
            "Game Ready Jerry Cans Liam3D · Tent VENIKAMEN\n" +
            // The plants among them (tools/blender/plant_bake.py), baked to cards like the scanned ones.
            "TREES AND PLANTS (Sketchfab, CC BY 4.0, adapted) Banana Plant, Coconut Palm evolveduk · Elephant Ear Plant BANDANNA · " +
            "Realistic Palm Tree 2 Next Spring · Tropical Plants Pack M02P MozzarellaARC · Jungle Tree kobaltsecond · Tree GN Node_Art";

        /// <summary>
        /// A choice that says two things: what it is, and under it smaller, what it means ("VETERAN" / "A FAIR FIGHT").
        /// The second line is drawn at 70% (rich text), so a row of them reads by its first words (PLAN §12.133).
        /// </summary>
        public static string Two(string what, string under) => $"{what}\n<size=70%>{under}</size>";

        private void BuildStart(VisualElement root)
        {
            // Two panels (PLAN §12.133, the owner, 2026-12-08: "hard to read ... simplify and make it pretty"): at the left
            // the game's name and the operations, a row each, as a list is read; at the right the chosen one's briefing,
            // and under it what is left to choose (side, length, enemy) and DEPLOY. The detail and full screen are a line
            // of small chips at the foot of the list; on a phone they are left to the settings' gear.
            StartPanel = new VisualElement { name = "start" };
            StartPanel.AddToClassList("screen");
            StartPanel.AddToClassList("start");
            Text(StartPanel, "LANES OF VIETNAM", "title");
            Text(StartPanel, "'65  ·  THE CENTRAL HIGHLANDS", "kicker");

            // The operations: the firebase as it always was, and the scenarios fought on it. Its briefing is beside.
            Text(StartPanel, "OPERATIONS", "field");
            var ops = new VisualElement { name = "op-list" }; ops.AddToClassList("op-list"); StartPanel.Add(ops);
            foreach (var sc in Scenarios.All)
            {
                var it = sc;
                OpRow(ops, $"op-{sc.Id}", sc.Title, Kind(sc), () => ChooseScenario(it));
            }

            // Or the campaign (§12.76): its battles in their order, one after another (the count is Campaign.Run's).
            OpRow(StartPanel, "campaign", "CAMPAIGN", $"{Sim.Campaign.Run.Length} BATTLES IN THEIR ORDER", OpenCampaign).AddToClassList("campaign-button");

            // How much the game draws: chosen by the frame time (AUTO), or by hand; and the whole screen.
            // (On a phone the settings' gear has these, and the start screen has no room for them: Hud.uss .start-detail.)
            var detail = new VisualElement(); detail.AddToClassList("chip-row"); detail.AddToClassList("start-detail"); StartPanel.Add(detail);
            Text(detail, "DETAIL", "chip-label");
            QualityRow(detail, "qs-", chips: true);
            Btn(detail, "full-start", "FULL SCREEN", FullScreen.Toggle, "chip").AddToClassList("chip-gap");
            root.Add(StartPanel);

            BriefPanel = new VisualElement { name = "brief" };
            BriefPanel.AddToClassList("screen");
            BriefPanel.AddToClassList("brief");
            BriefMeta = Text(BriefPanel, "", "brief-meta");
            BriefTitle = Text(BriefPanel, "", "brief-title");
            BriefText = Text(BriefPanel, "", "brief-text");
            BriefOrders = Text(BriefPanel, "", "brief-orders");
            var rule = new VisualElement(); rule.AddToClassList("rule"); BriefPanel.Add(rule);

            var sides = SetupRow(BriefPanel, "SIDE");
            Btn(sides, "side-us", Two("US / ARVN", "HOLD THE FIREBASE"), () => ChooseSide(Side.Us), "seg");
            Btn(sides, "side-vc", Two("VC / NVA", "TAKE IT"), () => ChooseSide(Side.Vc), "seg");

            var lens = SetupRow(BriefPanel, "LENGTH");
            Btn(lens, "len-skirmish", Two("SKIRMISH", "~2 MIN"), () => ChooseLength(MatchLength.Skirmish), "seg");
            Btn(lens, "len-standard", Two("STANDARD", "~3½ MIN"), () => ChooseLength(MatchLength.Standard), "seg");
            Btn(lens, "len-long", Two("LONG", "~8 MIN"), () => ChooseLength(MatchLength.Long), "seg");

            // The 2D game's three: how fast the other side raises its squads.
            var levels = SetupRow(BriefPanel, "ENEMY");
            Btn(levels, "level-recruit", Two("RECRUIT", "SLOW TO REINFORCE"), () => ChooseLevel(Difficulty.Recruit), "seg");
            Btn(levels, "level-veteran", Two("VETERAN", "A FAIR FIGHT"), () => ChooseLevel(Difficulty.Veteran), "seg");
            Btn(levels, "level-elite", Two("ELITE", "OUTNUMBERS YOU"), () => ChooseLevel(Difficulty.Elite), "seg");

            Btn(BriefPanel, "deploy", "DEPLOY", () => Deploy(), "deploy");
            Text(BriefPanel, "SOUND STARTS WHEN YOU DEPLOY", "fineprint");
            root.Add(BriefPanel);
            SyncChoices();
        }

        /// <summary>An operation in the start screen's list: its name at the left, what kind of fight it is at the right.</summary>
        private Button OpRow(VisualElement parent, string id, string title, string kind, Action onClick)
        {
            var b = Btn(parent, id, "", onClick, "op-row");
            var name = new Label(title) { pickingMode = PickingMode.Ignore }; name.AddToClassList("op-name"); b.Add(name);
            var what = new Label(kind) { pickingMode = PickingMode.Ignore }; what.AddToClassList("op-kind"); b.Add(what);
            return b;
        }

        /// <summary>A line of the setup under the briefing: its name, and the row its choices go in.</summary>
        private static VisualElement SetupRow(VisualElement parent, string label)
        {
            var row = new VisualElement(); row.AddToClassList("setup-row"); parent.Add(row);
            Text(row, label, "setup-label");
            var seg = new VisualElement(); seg.AddToClassList("seg-row"); row.Add(seg);
            return seg;
        }

        /// <summary>What a side is there to do in an operation, under its name on its button.</summary>
        public static string Task(Scenario sc, Side side)
        {
            if (sc.Mode == MatchMode.Siege) return side == sc.Attacker ? "BREAK IN" : "HOLD OUT";
            if (sc.Mode == MatchMode.Assault) return side == sc.Attacker ? "TAKE THEIR LINE" : "HOLD THE LINE";
            return side == Side.Us ? "HOLD THE FIREBASE" : "TAKE IT";
        }

        /// <summary>What kind of fight an operation is, under its name on its button.</summary>
        public static string Kind(Scenario sc)
        {
            string side = sc.Plays == Side.Us ? "US" : sc.Plays == Side.Vc ? "VC" : "EITHER SIDE";
            int min = (int)(sc.ClockSeconds / 60);
            return sc.Mode == MatchMode.Siege ? $"SIEGE · {min} MIN · {side}"
                 : sc.Mode == MatchMode.Assault ? $"ASSAULT · {min} MIN · {side}"
                 : $"OPEN BATTLE · {side}";
        }

        private void BuildSettings(VisualElement root)
        {
            // Two columns (PLAN §12.133): at the left the sound and the picture, at the right what to do next (RESUME, the
            // keys, the menu). The credits under both, small, as a film's are: still with the settings, as the music's
            // licence asks.
            SettingsPanel = new VisualElement { name = "settings" };
            SettingsPanel.AddToClassList("screen");
            SettingsPanel.AddToClassList("settings");
            var head = new VisualElement(); head.AddToClassList("settings-head"); SettingsPanel.Add(head);
            Text(head, "PAUSED", "title");
            // Which build this is (§12.80, Day 7). Application.version is ProjectSettings' bundleVersion, so the
            // number lives in one place and the page's own title bar and this line cannot drift apart.
            Text(head, $"VERSION {Application.version}", "settings-version");

            var cols = new VisualElement(); cols.AddToClassList("settings-cols"); SettingsPanel.Add(cols);
            var left = new VisualElement(); left.AddToClassList("settings-main"); cols.Add(left);
            var right = new VisualElement(); right.AddToClassList("settings-side"); cols.Add(right);

            var s = Root.Settings ?? GameSettings.Load();
            Text(left, "SOUND", "field");
            foreach (var (id, label) in new[] { ("master", "MASTER"), ("effects", "EFFECTS"), ("music", "MUSIC"), ("ambience", "AMBIENCE"), ("voice", "VOICE") })
            {
                var row = new VisualElement(); row.AddToClassList("slider-row");
                Text(row, label, "slider-label");
                var slider = new Slider(0f, 1f) { name = $"vol-{id}", focusable = false };
                slider.AddToClassList("slider");
                slider.value = id switch { "master" => s.Master, "effects" => s.Effects, "music" => s.Music, "ambience" => s.Ambience, _ => s.Voice };
                slider.RegisterValueChangedCallback(e => SetVolume(id, e.newValue));
                row.Add(slider);
                left.Add(row);
            }

            Text(left, "QUALITY", "field");
            var q = new VisualElement(); q.AddToClassList("seg-row"); left.Add(q);
            QualityRow(q, "q-");

            // The switches, three to a row (a seventh, or more, goes on a row of its own: the grid wraps).
            Text(left, "GAME", "field");
            var toggles = new VisualElement { name = "settings-toggles" }; toggles.AddToClassList("toggle-grid"); left.Add(toggles);
            Btn(toggles, "subtitles", "SUBTITLES", () => { Root.Settings.Subtitles = !Root.Settings.Subtitles; Save(); }, "toggle");
            Btn(toggles, "shake", "CAMERA SHAKE", () => { Root.Settings.CameraShake = !Root.Settings.CameraShake; Save(); }, "toggle");
            Btn(toggles, "gore", "GORE", () => { Root.Settings.Gore = !Root.Settings.Gore; Save(); }, "toggle");
            Btn(toggles, "aimtoggle", "AIM: TOGGLE", () => { Root.Settings.AimToggle = !Root.Settings.AimToggle; Save(); }, "toggle");
            Btn(toggles, "hidehud", "HIDE HUD", () => { Root.Settings.HideHud = !Root.Settings.HideHud; Save(); }, "toggle");
            Btn(toggles, "full", "FULL SCREEN", FullScreen.Toggle, "toggle");
            // The soldier's view's depth of field, focused where the crosshair is (SoldierLook, PLAN §12.134).
            Btn(toggles, "dof", "DEPTH OF FIELD", () => { Root.Settings.DepthOfField = !Root.Settings.DepthOfField; Save(); }, "toggle");
            // Walking a man: squads bought for him into his lane; and, for testing, a man who cannot be killed (PLAN §12.170).
            Btn(toggles, "autodeploy", "AUTO DEPLOY", () => { Root.Settings.AutoDeploy = !Root.Settings.AutoDeploy; Save(); }, "toggle");
            // How many frames a second at most (FrameLimit, PLAN §12.168): a press goes SCREEN, 60, 30 and round again.
            Btn(toggles, "fps", FramesLabel(s.FrameLimit), () =>
            {
                int i = System.Array.IndexOf(FrameLimit.Choices, Root.Settings.FrameLimit);
                Root.Settings.FrameLimit = FrameLimit.Choices[(i + 1) % FrameLimit.Choices.Length];
                Save();
            }, "toggle");
            Btn(toggles, "god", "GOD MODE", () => { Root.Settings.God = !Root.Settings.God; SyncChoices(); }, "toggle");

            Btn(right, "resume", "RESUME", Resume, "deploy");
            // Every key on the H sheet, written from Controls, where a key is changed by clicking it (PLAN §12.132).
            Btn(right, "keys", "KEYS", () => { Resume(); Hud.ShowKeys(true); }, "side-button");
            Btn(right, "menu", "QUIT TO MENU", ToMenu, "side-button");
            // The credits behind a button of their own (PLAN §12.135): under the panel they made it run into the bars.
            Btn(right, "credits", "CREDITS", () => SettingsPanel.ToggleInClassList("show-credits"), "side-button");
            Text(right,
                $"{Controls.Short(Controls.Act.Sheet)}   EVERY KEY, AND CHANGE ONE\n" +
                $"{Controls.Short(Controls.Act.Take)}   WALK A MAN, AND GIVE HIM BACK\n" +
                "ESC   PUT AWAY · DESELECT · THIS MENU\n" +
                // (A Mac keeps F11 for itself, the desktop: Option and Return is the game's there.)
                (SystemInfo.operatingSystem.Contains("Mac") ? "⌥ RETURN   FULL SCREEN" : "F11   FULL SCREEN"),
                "keys");

            // The credit its licence asks for, where its author asks for it: with the settings. And the rest
            // of what the game is made from: nothing else in it requires a credit, and all of it is owed one.
            var credits = new VisualElement(); credits.AddToClassList("credits"); SettingsPanel.Add(credits);
            Text(credits, MusicCredit, "credit");
            Text(credits, Credits, "credit");
            root.Add(SettingsPanel);
        }

        private void BuildEnd(VisualElement root)
        {
            EndPanel = new VisualElement { name = "end" };
            EndPanel.AddToClassList("screen");
            EndPanel.AddToClassList("end");
            EndTitle = Text(EndPanel, "", "end-title");
            EndReason = Text(EndPanel, "", "kicker");
            EndVerdict = Text(EndPanel, "", "verdict");
            // The match in five figures (PLAN §12.80, Day 4): the losses, the ground taken, the squad of the match, the
            // veterans, the merit (a campaign's alone).
            var figures = new VisualElement { name = "end-figures" };
            figures.AddToClassList("end-figures");
            EndPanel.Add(figures);
            foreach (var (id, caption) in new[] { ("losses", "LOSSES"), ("ground", "GROUND"), ("squad", "SQUAD OF THE MATCH"), ("veterans", "VETERANS"), ("merit", "MERIT") })
            {
                var box = new VisualElement { name = $"end-{id}" };
                box.AddToClassList("end-figure");
                Text(box, caption, "end-figure-caption");
                var value = Text(box, "", "end-figure-value");
                var sub = Text(box, "", "end-figure-sub");
                figures.Add(box);
                EndFigures[id] = (box, value, sub);
            }
            Report = Text(EndPanel, "", "report");
            var row = new VisualElement(); row.AddToClassList("choice-row"); EndPanel.Add(row);
            Btn(row, "replay", "WATCH THE REPLAY", WatchReplay, "choice");
            Btn(row, "again", "PLAY AGAIN", Again, "deploy");
            root.Add(EndPanel);
        }

        /// <summary>
        /// Show a screen over the frozen capture without starting a new match —
        /// a capture is one moment of one match, and a new match would move it.
        /// </summary>
        public void ShowForCapture(string screen)
        {
            switch (screen)
            {
                case "start": ChooseScenario(Root.Scenario); Enter(FlowState.Start); break;
                case "settings": Enter(FlowState.Playing); Enter(FlowState.Paused); break;
                case "end":
                    if (Root.Driver.State.Over) ShowEnding(Root.Driver.State);
                    break;
                // A campaign one battle in, for its screens (never saved): the firebase won, two perks, two squads waiting.
                case "campaign":
                case "requisition":
                    Campaign = new CampaignState { Battle = 1, Won = new[] { 1, 0 }, Merit = new[] { 3, 2 } };
                    Campaign.UsPerks.AddRange(new[] { "us-sights", "us-marksmanship" });
                    Campaign.UsVeterans.Add(new Veteran { Card = "us-rifle", Men = new[] { 0.48, 0.41, 0.39, 0.30 } });
                    Campaign.UsVeterans.Add(new Veteran { Card = "us-mg", Men = new[] { 0.62, 0.55 } });
                    Enter(screen == "campaign" ? FlowState.Campaign : FlowState.Requisition);
                    break;
            }
        }

        // --- actions ------------------------------------------------------------

        /// <summary>An operation that is one side's is played from that side: the other is not offered.</summary>
        public void ChooseSide(Side s) { if (ChosenScenario.Offers(s)) ChosenSide = s; SyncChoices(); }
        /// <summary>An operation with a length of its own (a clock, or one it names) keeps it.</summary>
        public void ChooseLength(MatchLength l) { if (ChosenScenario.Length == null) ChosenLength = l; SyncChoices(); }
        public void ChooseScenario(Scenario sc)
        {
            ChosenScenario = sc ?? Scenarios.Firebase;
            if (ChosenScenario.Plays.HasValue) ChosenSide = ChosenScenario.Plays.Value;
            SyncChoices();
        }
        public void ChooseLevel(Difficulty d) { ChosenLevel = d; SyncChoices(); }

        /// <summary>Start the chosen match and play the opening. Deploy is also the gesture that lets a browser start audio.</summary>
        public void Deploy()
        {
            Begin(ChosenScenario.Map, () => Root.NewMatch(ChosenSide, ChosenLength, level: ChosenLevel, scenario: ChosenScenario), FlowState.Opening);
        }

        /// <summary>
        /// Start a match (or the menu's, behind the start screen) and go on to a screen, under a card (PLAN §12.81).
        /// What starting a match does at once was the opening's first frames, its camera already moving: the HUD built
        /// and laid out anew, the camera cut to the opening's start, every man made; on another map, the whole world
        /// built (Rice Fields: 350 ms). So the screen dips to the page's dark at once, all of that is done and drawn
        /// under it, and it fades back in on the opening. Another map's says PREPARING THE FIELD; the same map's is a
        /// plain dip, as a cut. (In the browser, where the frames are; the editor and its tests start a match at once,
        /// the same calls in the same order, as they always have: the stress match drives the card, PLAN §12.81.)
        /// </summary>
        private void Begin(MapDef map, Action start, FlowState then)
        {
            if (Preparing) return;
            if (Application.platform != RuntimePlatform.WebGLPlayer) { start(); Enter(then); return; }
            var theatre = map != null ? Root.TheatreFor(map) : null;
            StartCoroutine(Prepared(start, then, map != null && (map != Root.WorldMap || theatre != null && !theatre.Ready), map, theatre));
        }

        /// <summary>
        /// The places along the lanes the camera is put at under the card, one a frame, from one end to the other: the HUD
        /// laid out, the men made, and everything the match will show drawn once, so that the browser builds what it needs
        /// for it now (each shader program and the pipelines for it), and not as the camera first comes on it. Rice Fields'
        /// water, first seen in the opening's pan, was a 74 ms frame (PLAN §12.81).
        /// </summary>
        private const int Sweep = 5;

        /// <summary>The glyphs' line said once in the log.</summary>
        private static bool _primedSaid;

        private System.Collections.IEnumerator Prepared(Action start, FlowState then, bool building, MapDef map = null, Theatre theatre = null)
        {
            Preparing = true;
            _preparing.text = building ? "PREPARING THE FIELD" : "";
            _preparing.RemoveFromClassList("gone");
            _preparing.pickingMode = PickingMode.Position;
            _preparing.style.display = DisplayStyle.Flex;
            // (Over everything in the document: the HUD's, the tags' and the plates' elements are added to it too, some
            // of them while the card is up.)
            _preparing.BringToFront();
            yield return null;          // the card laid out
            yield return null;          // and on the screen
            // The map's own art, if its theatre has some not in the game's download (PLAN §12.82: Rice Fields'). A world
            // that was built without it (one the game opened on) is built again with it.
            if (theatre != null && !theatre.Ready)
            {
                yield return theatre.Fetch();
                if (map == Root.WorldMap) Root.BuildWorld(map);
                yield return Warmup.Fetched(theatre, Root.CameraRig != null ? Root.CameraRig.Camera : Camera.main);
            }
            start();
            Enter(then);
            var rig = Root.CameraRig;
            float back = rig.X;
            for (int k = 0; k < Sweep; k++)
            {
                rig.Focus(Mathf.Lerp(-CameraRig.PanLimit, CameraRig.PanLimit, k / (Sweep - 1f)), instant: true);
                _preparing.BringToFront();
                yield return null;
            }
            // (And drawn where the screen begins.)
            rig.Focus(back, instant: true);
            // Every character the interface writes, in each of its styles, drawn under the card (GlyphPrimer, PLAN §12.84).
            // (For the probe: &prime=0 leaves it out; &prime=hud lays only the HUD's styles in play, not the screens' nor the
            // keys sheet's, to measure whether fewer styles cost less memory and still keep the opening smooth. Not yet
            // built or measured.)
            string prime = PerfProbe.Param("prime");
            var tree = _preparing.panel?.visualTree;
            VisualElement primed = null;
            if (prime == "hud") primed = GlyphPrimer.Lay(tree != null ? UQueryExtensions.Q(tree, "hud") : null, _preparing.parent, "keys-sheet");
            else if (prime != "0") primed = GlyphPrimer.Lay(tree, _preparing.parent);
            if (primed != null && !_primedSaid)
            {
                _primedSaid = true;
                Debug.Log($"[LOV] glyphs: {GlyphPrimer.Styles} text styles, {GlyphPrimer.Characters.Length} characters each, drawn under the card");
            }
            _preparing.BringToFront();
            yield return null;
            yield return null;
            GlyphPrimer.Clear(primed);
            Preparing = false;
            _preparing.pickingMode = PickingMode.Ignore;
            _preparing.AddToClassList("gone");
            yield return new WaitForSecondsRealtime(0.4f);
            if (!Preparing) _preparing.style.display = DisplayStyle.None;
        }

        /// <summary>Cut the opening short: the camera jumps to where it would have settled.</summary>
        public void Skip()
        {
            if (State != FlowState.Opening) return;
            Root.CameraRig.Focus(OpeningTo, instant: true);
            Enter(FlowState.Playing);
        }

        public void OpenSettings()
        {
            if (State == FlowState.Playing || State == FlowState.Opening) Enter(FlowState.Paused);
        }

        public void Resume()
        {
            if (State == FlowState.Paused) Enter(FlowState.Playing);
        }

        public void ToMenu()
        {
            Begin(ChosenScenario.Map, () => Root.NewMatch(ChosenSide, ChosenLength, level: ChosenLevel, scenario: ChosenScenario), FlowState.Start);
        }

        /// <summary>From the ending: a campaign's battle goes back to the campaign, any other match to the start screen.</summary>
        public void Again()
        {
            if (_campaignEnding && Campaign != null) Enter(FlowState.Campaign);
            else ToMenu();
        }

        /// <summary>Play the match just finished again, from its own command log (a campaign's, as the match it was).</summary>
        public void WatchReplay()
        {
            if (_lastLog == null) return;
            Begin(_lastScenario?.Map, () => Root.NewMatch(_lastSide, _lastLength, _lastSeed, _lastLog, _lastLevel, _lastScenario, given: _lastGiven), FlowState.Playing);
        }

        /// <summary>
        /// The quality buttons, AUTO first: the start screen's and the settings' (ids under their own prefix). The start
        /// screen's are chips, a word each; the settings' say under AUTO what it has settled on.
        /// </summary>
        private void QualityRow(VisualElement row, string prefix, bool chips = false)
        {
            foreach (var t in new[] { QualityTier.Auto, QualityTier.Low, QualityTier.Medium, QualityTier.High, QualityTier.Sharp })
            {
                // (SHARP is for a computer's graphics: a phone starts below HIGH as it is, PLAN §12.105.)
                if (t == QualityTier.Sharp && Page.Touch) continue;
                var tier = t;
                string label = t == QualityTier.Auto ? (chips ? "AUTO" : Two("AUTO", "BY THE FRAME RATE")) : t.ToString().ToUpperInvariant();
                Btn(row, $"{prefix}{t.ToString().ToLowerInvariant()}", label, () => SetQuality(tier), chips ? "chip" : "seg");
            }
        }

        /// <summary>The FRAME RATE switch's words: the screen's own rate, or the most frames a second.</summary>
        private static string FramesLabel(int hz) => hz <= 0 ? "FRAMES: SCREEN" : $"FRAMES: {hz}";

        public void SetQuality(QualityTier t)
        {
            Root.Settings.Quality = t;
            Root.Settings.ApplyQuality();
            Save();
        }

        public void SetVolume(string id, float v)
        {
            var s = Root.Settings;
            switch (id)
            {
                case "master": s.Master = v; break;
                case "effects": s.Effects = v; break;
                case "music": s.Music = v; break;
                case "ambience": s.Ambience = v; break;
                default: s.Voice = v; break;
            }
            Save();
        }

        private void Save()
        {
            Root.Settings.Save();
            SyncChoices();
        }

        // --- the state machine ---------------------------------------------------

        private void Enter(FlowState s)
        {
            State = s;
            StartPanel.style.display = s == FlowState.Start ? DisplayStyle.Flex : DisplayStyle.None;
            BriefPanel.style.display = s == FlowState.Start ? DisplayStyle.Flex : DisplayStyle.None;
            SettingsPanel.style.display = s == FlowState.Paused ? DisplayStyle.Flex : DisplayStyle.None;
            EndPanel.style.display = s == FlowState.Over ? DisplayStyle.Flex : DisplayStyle.None;
            CampaignPanel.style.display = s == FlowState.Campaign ? DisplayStyle.Flex : DisplayStyle.None;
            RequisitionPanel.style.display = s == FlowState.Requisition ? DisplayStyle.Flex : DisplayStyle.None;
            bool play = s == FlowState.Playing || s == FlowState.Opening;
            Root.Paused = !play;
            bool replay = Root.Driver != null && Root.Driver.IsReplay;
            // A player does not command a replay, and nothing but the start
            // screen stands over the scene before the match.
            Commander.enabled = play && !replay;
            Deployer.enabled = play && !replay;
            if (!play) Deployer.Disarm();
            Hud.SetVisible(s != FlowState.Start && s != FlowState.Campaign && s != FlowState.Requisition && !Root.Settings.HideHud);
            Hud.SetScreen(s == FlowState.Paused || s == FlowState.Over);
            ReplayBanner.style.display = replay && play ? DisplayStyle.Flex : DisplayStyle.None;
            _openingT = 0;
            _overT = 0;
            if (s == FlowState.Opening) Root.CameraRig.Focus(OpeningFrom, instant: true);
            SyncChoices();
            SyncCampaign();
        }

        private void SyncChoices()
        {
            if (Buttons.Count == 0) return;
            void On(string id, bool on) { if (Buttons.TryGetValue(id, out var b)) b.EnableInClassList("on", on); }
            foreach (var sc in Scenarios.All) On($"op-{sc.Id}", sc == ChosenScenario);
            // What the operation settles is not his to choose: the side it is played from, a length of its own.
            void Offer(string id, bool on) { if (Buttons.TryGetValue(id, out var b)) b.SetEnabled(on); }
            Offer("side-us", ChosenScenario.Offers(Side.Us));
            Offer("side-vc", ChosenScenario.Offers(Side.Vc));
            // And what each side is there to do, under its name.
            if (Buttons.TryGetValue("side-us", out var usBtn)) usBtn.text = Two("US / ARVN", Task(ChosenScenario, Side.Us));
            if (Buttons.TryGetValue("side-vc", out var vcBtn)) vcBtn.text = Two("VC / NVA", Task(ChosenScenario, Side.Vc));
            bool anyLength = ChosenScenario.Length == null;
            Offer("len-skirmish", anyLength); Offer("len-standard", anyLength); Offer("len-long", anyLength);
            if (BriefTitle != null && _briefFor != ChosenScenario)
            {
                _briefFor = ChosenScenario;
                BriefTitle.text = ChosenScenario.Title;
                BriefMeta.text = ChosenScenario.DateLine;
                BriefText.text = ChosenScenario.Briefing;
                BriefOrders.text = string.Join("\n", ChosenScenario.Orders.Select(o => "• " + o));
            }
            On("side-us", ChosenSide == Side.Us);
            On("side-vc", ChosenSide == Side.Vc);
            var length = ChosenScenario.Length ?? ChosenLength;
            On("len-skirmish", anyLength && length == MatchLength.Skirmish);
            On("len-standard", anyLength && length == MatchLength.Standard);
            On("len-long", anyLength && length == MatchLength.Long);
            On("level-recruit", ChosenLevel == Difficulty.Recruit);
            On("level-veteran", ChosenLevel == Difficulty.Veteran);
            On("level-elite", ChosenLevel == Difficulty.Elite);
            On("full-start", FullScreen.On);
            On("full", FullScreen.On);
            var st = Root.Settings;
            if (st == null) return;
            foreach (var prefix in new[] { "q-", "qs-" })
            {
                On(prefix + "auto", st.Quality == QualityTier.Auto);
                On(prefix + "low", st.Quality == QualityTier.Low);
                On(prefix + "medium", st.Quality == QualityTier.Medium);
                On(prefix + "high", st.Quality == QualityTier.High);
                On(prefix + "sharp", st.Quality == QualityTier.Sharp);
                // AUTO says what it has settled on.
                if (Buttons.TryGetValue(prefix + "auto", out var auto))
                {
                    string given = AutoQuality.Levels[AutoQuality.Level].GivenUp();
                    string want = prefix == "qs-" ? (st.Quality == QualityTier.Auto ? $"AUTO {AutoQuality.Scale * 100:F0}%" : "AUTO")
                                : st.Quality == QualityTier.Auto ? Two("AUTO", $"DRAWING {AutoQuality.Scale * 100:F0}%{(given.Length > 0 ? ", " + given : "")}") : Two("AUTO", "BY THE FRAME RATE");
                    if (auto.text != want) auto.text = want;
                }
            }
            On("subtitles", st.Subtitles);
            On("shake", st.CameraShake);
            On("gore", st.Gore);
            On("hidehud", st.HideHud);
            On("aimtoggle", st.AimToggle);
            On("dof", st.DepthOfField);
            On("fps", st.FrameLimit > 0);
            if (Buttons.TryGetValue("fps", out var fps) && fps.text != FramesLabel(st.FrameLimit)) fps.text = FramesLabel(st.FrameLimit);
            On("autodeploy", st.AutoDeploy);
            On("god", st.God);
        }

        private bool _fullShown;
        private int _autoShown = -1;
        private Scenario _briefFor;
        private string _campaignLine;

        private bool _startSaid;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var st = Root.Driver?.State;
            // Said once, the first frame the start screen is up: what a load is timed to (tools/browser, PLAN §12.80).
            if (!_startSaid && State == FlowState.Start)
            {
                _startSaid = true;
                Debug.Log($"[LOV] start screen: up {Time.realtimeSinceStartup:F1} s after the player began");
            }
            // Full screen, from any screen: Alt and Enter. (And its buttons lit while it is, however it was left.)
            if (FullScreen.KeyDown || Controls.Down(Controls.Act.FullScreen)) FullScreen.Toggle();
            if (FullScreen.On != _fullShown) { _fullShown = FullScreen.On; SyncChoices(); }
            // (AUTO's button says what it has settled on: again when it steps.)
            if (AutoQuality.Level != _autoShown) { _autoShown = AutoQuality.Level; SyncChoices(); }
            switch (State)
            {
                case FlowState.Campaign:
                case FlowState.Requisition:
                    _panT += dt;
                    Root.CameraRig.Focus(Mathf.Sin(_panT * 0.035f) * 34f);
                    break;

                case FlowState.Start:
                    // The live scene behind the menu, slowly panning down the line.
                    _panT += dt;
                    Root.CameraRig.Focus(Mathf.Sin(_panT * 0.035f) * 34f);
                    if (Input.GetKeyDown(KeyCode.Return) && !FullScreen.AltHeld) Deploy();
                    break;

                case FlowState.Opening:
                    // The valley, then the firebase: the camera travels, the radio
                    // calls it, the first order comes up. Camera and words only —
                    // the simulation's own opening, the infiltration, is running.
                    // (A frame the browser held up, the first after the world was built or one drawing something new, counts
                    // for no more than the camera's own longest step: the pan slows through it rather than jumping.)
                    // (Held while the card is up: the opening is seen from its start.)
                    if (!Preparing) _openingT += Mathf.Min(dt, CameraRig.MaxStep);
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_openingT / OpeningSeconds));
                    Root.CameraRig.Focus(Mathf.Lerp(OpeningFrom, OpeningTo, k), instant: true);
                    Subtitle.text = Root.Settings.Subtitles && _openingT > 1.2f && _openingT < 6.5f
                        ? Radio(Root.Scenario, Root.PlayerSide)
                        : "";
                    if (_openingT >= OpeningSeconds || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) Skip();
                    break;

                case FlowState.Playing:
                    Subtitle.text = "";
                    if (Controls.Down(Controls.Act.Pause)) Hud.TogglePause();
                    if (Controls.Down(Controls.Act.Menu) && Commander.Selected < 0 && Deployer.Armed == null
                        && Deployer.DisarmedFrame != Time.frameCount && !Root.CameraRig.FieldGlasses
                        && Commander.GlassesDownFrame != Time.frameCount && Hud.EscapeTakenFrame != Time.frameCount
                        && !Root.CameraRig.Soldier.On && Commander.SoldierOutFrame != Time.frameCount) OpenSettings();
                    if (st != null && st.Over)
                    {
                        _overT += dt;
                        if (_overT > 1.5f) ShowEnding(st);
                    }
                    break;

                case FlowState.Paused:
                    // (Not the Escape that opened it: walking a man, the Commander opens the menu on the press this frame sees too.)
                    if (Input.GetKeyDown(KeyCode.Escape) && Commander.SoldierOutFrame != Time.frameCount) Resume();
                    break;
            }
        }

        /// <summary>The radio's call as the match opens: the scenario's own, where it has one.</summary>
        public static string Radio(Scenario sc, Side side)
        {
            if (sc == Scenarios.TheWire) return "RADIO — ALL STATIONS, BRAVO SIX. THEY ARE IN THE WIRE. RELIEF IS FIVE MINUTES OUT. HOLD.";
            if (sc == Scenarios.FirstLight) return "RADIO — BRAVO SIX TO ALL PLATOONS. THE LINE IS IN THE TREES AHEAD. MOVE UP. TAKE IT.";
            if (sc == Scenarios.EarthFights) return "RADIO — THEY HAVE THE SKY. WE HAVE THE GROUND. LET THEM COME ON TO IT.";
            return side == Side.Us
                ? "RADIO — ALL STATIONS, THIS IS BRAVO SIX. MOVEMENT IN THE TREELINE. STAND TO."
                : "RADIO — THE AMERICANS ARE ASLEEP IN THEIR HOLES. MOVE UP THROUGH THE GRASS. NO ONE FIRES.";
        }

        /// <summary>
        /// How it ended, in the fight's own terms: a clock that ran out and a line that was taken say so; else
        /// whose will broke, as the side that was coming on or the side that was holding.
        /// </summary>
        public static string OutcomeOf(SimState st)
        {
            if (st.Reason != null && st.Reason.EndsWith("took the line")) return "THE LINE IS TAKEN";
            if (st.Reason != null && st.Reason.EndsWith("held the line")) return "THE ATTACK IS CALLED OFF";
            if (st.Reason != null && st.Reason.EndsWith("held out")) return "THE FIREBASE HOLDS";
            if (st.Winner == null) return "NEITHER SIDE BROKE";
            // The Americans coming on (an assault of theirs): it is the enemy's line that breaks, or their attack.
            if (st.Attacker == Side.Us) return st.Winner == Side.Us ? "THEIR LINE IS BROKEN" : "THE ATTACK IS BROKEN";
            return st.Winner == Side.Us ? "THE LINE HELD" : "THE WIRE IS BREACHED";
        }

        /// <summary>
        /// Two endings, not one card with the winner swapped in: the two sides
        /// were playing for different things. The US holds the firebase or
        /// loses it; the sub-line is the simulation's own reason.
        /// </summary>
        public void ShowEnding(SimState st)
        {
            if (!Root.Driver.IsReplay)
            {
                _lastLog = Root.Driver.Match.Log.ToList();
                _lastSide = Root.PlayerSide;
                _lastLength = Root.Options.Length;
                _lastLevel = Root.Level;
                _lastScenario = Root.Scenario;
                _lastSeed = Root.Seed;
                _lastGiven = Root.Campaign != null ? Root.Options : null;
            }
            Outcome = OutcomeOf(st);
            EndTitle.text = Outcome;
            EndTitle.EnableInClassList("us", st.Winner == Side.Us);
            EndTitle.EnableInClassList("vc", st.Winner == Side.Vc);
            EndReason.text = st.Reason.ToUpperInvariant();
            EndVerdict.text = st.Winner == null ? "A DRAW" : st.Winner == Root.PlayerSide ? "VICTORY" : "DEFEAT";
            Report.text = AfterAction(st);
            // A campaign's battle: paid and kept, once (§12.76), and the way on from it.
            _campaignEnding = Root.Campaign != null && Root.Campaign == Campaign && !Root.Driver.IsReplay;
            if (_campaignEnding && !ReferenceEquals(_campaignAfterFor, st))
            {
                _campaignAfterFor = st;
                _campaignLine = CampaignAfter(st);
            }
            if (_campaignEnding) Report.text += "\n\n" + _campaignLine;
            ShowFigures(st);
            Buttons["again"].text = !_campaignEnding ? "PLAY AGAIN" : Campaign.Over ? "THE CAMPAIGN" : st.Winner == Root.PlayerSide ? "NEXT OPERATION" : "FIGHT AGAIN";
            Enter(FlowState.Over);
        }

        /// <summary>What the end screen's figures are made of, for a side: counted off the match as it ended.</summary>
        public struct Tally
        {
            public int Lost, Killed, Held, TheirsHeld, Lanes, LanesHeld, Standing, Squad, SquadKills;
        }

        /// <summary>
        /// The match counted for the side: men lost and men killed; the positions each side holds at the end and the lanes;
        /// the squads still standing; and the squad of the match, the one of his that killed most (by the shot that killed
        /// each man: a Kill follows the Fire, Stray or Melee event that caused it, in the same tick), -1 if none killed.
        /// </summary>
        public static Tally Count(SimState st, Side me)
        {
            var t = new Tally { Squad = -1 };
            foreach (var m in st.Men)
            {
                if (m.Alive) continue;
                if (m.Side == me) t.Lost++; else t.Killed++;
            }
            foreach (var c in st.Cover)
            {
                if (c.Owner == me) t.Held++;
                else if (c.Owner.HasValue) t.TheirsHeld++;
            }
            var control = Match.LaneControl(st);
            t.Lanes = st.Lanes.Length;
            for (int i = 0; i < t.Lanes && i < control.Length; i++) if (control[i].side == me) t.LanesHeld++;
            foreach (var sq in st.Squads) if (sq.Side == me && Squads.AnyAlive(st, sq.Id)) t.Standing++;

            var shooter = new Dictionary<int, (int man, int tick)>();
            var kills = new Dictionary<int, int>();
            foreach (var e in st.Events)
            {
                if ((e.Kind == EventKind.Fire || e.Kind == EventKind.Stray || e.Kind == EventKind.Melee) && e.Target.HasValue)
                    shooter[e.Target.Value] = (e.Id, e.Tick);
                else if (e.Kind == EventKind.Kill && shooter.TryGetValue(e.Id, out var by) && by.tick == e.Tick
                         && by.man >= 0 && by.man < st.Men.Count)
                {
                    var a = st.Men[by.man];
                    if (a.Side != me || e.Id < 0 || e.Id >= st.Men.Count || st.Men[e.Id].Side == me) continue;
                    kills.TryGetValue(a.Squad, out int k);
                    kills[a.Squad] = k + 1;
                }
            }
            foreach (var kv in kills)
                if (kv.Value > t.SquadKills || kv.Value == t.SquadKills && kv.Key < t.Squad) { t.Squad = kv.Key; t.SquadKills = kv.Value; }
            return t;
        }

        /// <summary>The end screen's five figures, from the match as it ended (and, in a campaign, what it paid).</summary>
        private void ShowFigures(SimState st)
        {
            var me = Root.PlayerSide;
            var t = Count(st, me);
            void Set(string id, string value, string sub, bool shown = true)
            {
                var (box, v, s) = EndFigures[id];
                box.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                v.text = value;
                s.text = sub;
            }
            Set("losses", $"{t.Lost} / {t.Killed}", "YOURS LOST / THEIRS KILLED");
            string line = st.Mode == MatchMode.Assault ? $" · THE LINE {FieldOrders.Held(st)}/{st.Objectives.Length}" : "";
            Set("ground", $"{t.Held} / {t.TheirsHeld}", $"POSITIONS HELD: YOURS / THEIRS · LANES {t.LanesHeld} OF {t.Lanes}{line}");
            Set("squad", t.Squad >= 0 ? t.SquadKills.ToString() : "—",
                t.Squad >= 0 ? $"{CardText.SquadTitle(st, st.Squads[t.Squad])} · KILLED" : "NONE OF YOURS KILLED A MAN");
            if (_campaignEnding)
            {
                var side = Sim.Campaign.Playing(Campaign);
                bool won = st.Winner == side;
                int carried = Campaign.Veterans(side).Count;
                Set("veterans", carried.ToString(), won ? (carried == 1 ? "SQUAD CARRIES ON" : "SQUADS CARRY ON") : "WAITING, AS BEFORE: FIGHT IT AGAIN");
                Set("merit", $"+{(won ? Sim.Campaign.WinMerit : Sim.Campaign.LossMerit)}", $"{Campaign.Merit[(int)side]} TO SPEND");
            }
            else
            {
                Set("veterans", t.Standing.ToString(), t.Standing == 1 ? "SQUAD CAME THROUGH" : "SQUADS CAME THROUGH");
                Set("merit", "", "", shown: false);
            }
        }

        /// <summary>The after-action report: losses, what survived, how steady, what was called, how long.</summary>
        public string AfterAction(SimState st)
        {
            string Row(Side side)
            {
                var men = st.Men.Where(m => m.Side == side).ToList();
                int lost = men.Count(m => !m.Alive), alive = men.Count - lost;
                double vet = alive > 0 ? men.Where(m => m.Alive).Average(m => m.Veterancy) : 0;
                int squads = st.Squads.Count(q => q.Side == side);
                return $"{(side == Side.Us ? "US / ARVN" : "VC / NVA"),-10} LOST {lost,3}   STANDING {alive,3}   " +
                       $"SQUADS {squads,2}   STEADINESS {vet * 100,3:0}%   MORALE {st.Morale[(int)side] * 100,3:0}%";
            }
            int cards = Root.Driver.Match.Log.Count(l => l.Accepted && l.Command.Kind == CommandKind.Buy);
            int orders = Root.Driver.Match.Log.Count(l => l.Accepted && l.Command.Kind == CommandKind.Order);
            int secs = st.Tick / Tune.TickHz;
            return $"{Row(Side.Us)}\n{Row(Side.Vc)}\n\nCARDS PLAYED {cards}   ORDERS GIVEN {orders}   TIME {secs / 60}:{secs % 60:00}";
        }
    }
}
