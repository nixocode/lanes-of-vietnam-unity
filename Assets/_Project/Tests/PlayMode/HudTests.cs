using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using LanesOfVietnam.View.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The interactive HUD (PLAN §12.80, Day 4). Its gate: a match played by the mouse alone (select from the column,
    /// order, buy, call, pull a lever), and nothing of the HUD over anything else at 1280 x 720, 1920 x 1080 and
    /// 2592 x 1370 (and at half the owner's screen) on every map, with the lanes clear of the bars as RiverTests has it.
    ///
    /// The mouse here is the panel's own: a press and a release sent to the panel at a point, which go to whatever is
    /// drawn on top there, as a real click does. A click on the ground is the Deployer's (it reads the mouse from Input,
    /// which a test has not got): its PlaceAt, the method that click calls.
    /// </summary>
    public class HudTests
    {
        private const string Scene = "Assets/_Project/Scenes/Main.unity";
        private static GameRoot Root => GameRoot.Instance;
        private static Hud HudOf => Object.FindAnyObjectByType<Hud>();
        private static readonly DisplayStyle Flex = DisplayStyle.Flex;

        private static IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("Main");
#endif
            yield return null;
        }

        /// <summary>A click at a point of the panel: a press and a release, to whatever is drawn on top there.</summary>
        public static void Click(IPanel panel, Vector2 at, int button = 0)
        {
            var down = new Event { type = EventType.MouseDown, mousePosition = at, button = button, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(down)) panel.visualTree.SendEvent(e);
            var up = new Event { type = EventType.MouseUp, mousePosition = at, button = button, clickCount = 1 };
            using (var e = PointerUpEvent.GetPooled(up)) panel.visualTree.SendEvent(e);
        }

        /// <summary>A press at one point, the pointer moved to another with the button held, and let go there.</summary>
        public static void Drag(IPanel panel, Vector2 from, Vector2 to)
        {
            var down = new Event { type = EventType.MouseDown, mousePosition = from, button = 0, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(down)) panel.visualTree.SendEvent(e);
            for (int i = 1; i <= 4; i++)
            {
                var drag = new Event { type = EventType.MouseDrag, mousePosition = Vector2.Lerp(from, to, i / 4f), button = 0 };
                using (var e = PointerMoveEvent.GetPooled(drag)) panel.visualTree.SendEvent(e);
            }
            var up = new Event { type = EventType.MouseUp, mousePosition = to, button = 0, clickCount = 1 };
            using (var e = PointerUpEvent.GetPooled(up)) panel.visualTree.SendEvent(e);
        }

        /// <summary>A click on the middle of an element, wherever it is drawn.</summary>
        public static void Click(VisualElement e, int button = 0) => Click(e.panel, e.worldBound.center, button);

        /// <summary>The pointer moved to a point of the panel: what is under it now is entered, what it left is left.</summary>
        public static void Move(IPanel panel, Vector2 at)
        {
            var move = new Event { type = EventType.MouseMove, mousePosition = at };
            using (var e = PointerMoveEvent.GetPooled(move)) panel.visualTree.SendEvent(e);
        }

        /// <summary>That a click at an element's middle would reach it: nothing else is drawn over it there.</summary>
        private static void AssertOnTop(VisualElement e, string what)
        {
            var picked = e.panel.Pick(e.worldBound.center);
            Assert.IsNotNull(picked, $"nothing takes a click at {what}");
            Assert.IsTrue(picked == e || e.Contains(picked), $"{what} is under {picked.name} ({string.Join(" ", picked.GetClasses())})");
        }

        private static IEnumerator Ticks(int n)
        {
            int until = Root.Driver.State.Tick + n;
            for (int f = 0; f < 600 && Root.Driver.State.Tick < until; f++) yield return null;
        }

        private static IEnumerator Until(System.Func<bool> done, int frames = 300)
        {
            for (int f = 0; f < frames && !done(); f++) yield return null;
        }

        /// <summary>Until something is so, or some seconds have gone (the camera eases to where it is sent).</summary>
        private static IEnumerator UntilSeconds(System.Func<bool> done, float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (!done() && Time.unscaledTime < until) yield return null;
        }

        /// <summary>A screen point on a lane's ground at an x.</summary>
        private static Vector2 OnLane(int lane, double x)
        {
            double z = Root.Driver.State.Lanes[lane];
            return Root.CameraRig.Camera.WorldToScreenPoint(Coords.World(x, z, (float)Root.Ground.HeightAt(x, z)));
        }

        [UnityTest, Category("Hud")]
        public IEnumerator A_match_is_played_by_the_mouse_alone()
        {
            yield return Load();
            var screens = Object.FindAnyObjectByType<Screens>();
            var dep = Object.FindAnyObjectByType<Deployer>();
            var cmd = Object.FindAnyObjectByType<Commander>();
            Assert.AreEqual(FlowState.Start, screens.State);

            // The start screen: the firebase, as the Americans, by its own buttons.
            Click(screens.Buttons["op-firebase"]);
            Click(screens.Buttons["side-us"]);
            Click(screens.Buttons["deploy"]);
            Assert.AreEqual(FlowState.Opening, screens.State, "DEPLOY clicked and the match did not open");
            screens.Skip();        // (a click on the opening: Screens reads it from the mouse)
            yield return null; yield return null;
            var hud = HudOf;
            var st = Root.Driver.State;
            var panel = hud.Strip.panel;
            Assert.AreEqual(Side.Us, Root.PlayerSide);
            Assert.AreEqual(0, hud.Roster.Count, "a squad in the column before any was raised");
            StringAssert.StartsWith("BREAK THEIR WILL · ", hud.ClockLine.text, "the firebase's objective is not at the top");

            // Buy: the pointer on the rifle squad's card says what it is and whether it can be had; a click takes it in
            // hand; a click on the near lane places it.
            var rifle = hud.Cards.First(v => v.Card.Id == "us-rifle");
            AssertOnTop(rifle, "the rifle squad's card");
            Move(panel, rifle.worldBound.center);
            yield return null;
            Assert.AreSame(rifle.Card, hud.HoveredCard, "the pointer on a card is not on it");
            Assert.AreEqual(Flex, hud.CardTip.style.display.value, "no tip over the card under the pointer");
            StringAssert.StartsWith("RIFLE SQUAD · ", hud.TipTitle.text);
            StringAssert.EndsWith(" CP", hud.TipTitle.text);
            StringAssert.Contains("M16", hud.TipLine.text, "the tip does not say what the squad carries");
            StringAssert.StartsWith("COOL-DOWN ", hud.TipCooldown.text);
            StringAssert.StartsWith("READY", hud.TipWhy.text, "a card the player can buy is not said to be ready: " + hud.TipWhy.text);
            Assert.IsTrue(hud.CardTip.worldBound.yMax <= rifle.worldBound.yMin + 1f, "the tip is not over its card");
            Click(rifle);
            Assert.AreSame(rifle.Card, dep.Armed, "a click on the card did not take it in hand");
            var near = OnLane(0, Root.CameraRig.X);
            Assert.IsTrue(dep.PlaceAt(near), "a click on the near lane did not place the squad");
            Move(panel, new Vector2(-50, -50));
            yield return Ticks(2);
            Assert.IsNull(hud.HoveredCard);
            Assert.AreEqual(DisplayStyle.None, hud.CardTip.style.display.value, "the tip stayed with the pointer gone");

            // Bought again with too little: the tip says why not.
            st.Cp[(int)Side.Us] = 0;
            Move(panel, rifle.worldBound.center);
            yield return null;
            StringAssert.StartsWith("NOT ENOUGH CP: ", hud.TipWhy.text);
            Assert.IsTrue(hud.TipWhy.ClassListContains("blocked"));
            Move(panel, new Vector2(-50, -50));
            st.Cp[(int)Side.Us] = 300;

            // The column: a row for the squad, and a click on it selects it and brings the camera to it.
            yield return Until(() => hud.Roster.Count == 1);
            Assert.AreEqual(1, hud.Roster.Count, "the squad raised has no row in the column");
            var row = hud.Roster.Rows[0];
            int squad = row.Squad;
            Assert.AreEqual(Side.Us, st.Squads[squad].Side);
            StringAssert.Contains("RIFLE SQUAD", row.Name.text);
            AssertOnTop(row, "the squad's row");
            Root.CameraRig.Focus(-40f, instant: true);
            yield return null;
            Click(row);
            Assert.AreEqual(squad, cmd.Selected, "a click on the row did not select the squad");
            float anchor = Mathf.Clamp((float)st.Squads[squad].AnchorX, -CameraRig.PanLimit, CameraRig.PanLimit);
            yield return UntilSeconds(() => Mathf.Abs(Root.CameraRig.X - anchor) < 2f, 6f);
            Assert.AreEqual(anchor, Root.CameraRig.X, 2f, "a click on the row did not bring the camera to the squad");
            yield return null;
            Assert.IsTrue(row.ClassListContains("selected"), "the selected squad's row is not lit");
            Assert.AreEqual(Flex, hud.Roster.OrderBar.style.display.value, "the selected squad's orders are not under its row");
            yield return null;      // (laid out where they now are)
            Assert.GreaterOrEqual(hud.Roster.OrderBar.worldBound.yMin, row.worldBound.yMax - 1f, "the orders are not under the selected row");

            // Order: each button, as its key gives it, and lit while it stands.
            var hold = hud.Roster.OrderButtons["hold"];
            AssertOnTop(hold, "the HOLD order");
            Click(hold);
            yield return Ticks(2);
            Assert.AreEqual(Order.Hold, st.Squads[squad].PlayerOrder, "HOLD clicked and not given");
            yield return null;
            Assert.IsTrue(hold.ClassListContains("on"), "HOLD given and not lit");
            Click(hud.Roster.OrderButtons["advance"]);
            yield return Ticks(2);
            Assert.AreEqual(Order.Advance, st.Squads[squad].PlayerOrder, "ADVANCE clicked and not given");
            Click(hud.Roster.OrderButtons["auto"]);
            yield return Ticks(2);
            Assert.IsNull(st.Squads[squad].PlayerOrder, "AUTO clicked and the squad still under an order");
            yield return null;
            Assert.IsTrue(hud.Roster.OrderButtons["auto"].ClassListContains("on"));

            // Twice on the row: the camera follows the squad. A click on the strip lets it go and looks there.
            Click(row); Click(row);
            Assert.IsNotNull(Root.CameraRig.Follow, "two clicks on the row did not follow the squad");
            var strip = hud.Strip;
            float clicked = float.NaN;
            strip.Clicked += x => clicked = x;
            AssertOnTop(strip, "the strip");
            var at = new Vector2(strip.worldBound.xMin + strip.worldBound.width * 0.7f, strip.worldBound.center.y);
            Click(panel, at);
            Assert.IsFalse(float.IsNaN(clicked), "a click on the strip did nothing");
            Assert.IsNull(Root.CameraRig.Follow, "a click on the strip did not let the squad go");
            Assert.Greater(clicked, 0f, "a click at the strip's right is not along the line's right");
            yield return UntilSeconds(() => Mathf.Abs(Root.CameraRig.X - Mathf.Clamp(clicked, -CameraRig.PanLimit, CameraRig.PanLimit)) < 1.5f, 6f);
            Assert.AreEqual(Mathf.Clamp(clicked, -CameraRig.PanLimit, CameraRig.PanLimit), Root.CameraRig.X, 1.5f, "the camera did not go where the strip was clicked");
            // And a drag along it: the camera goes with the pointer, to where it is let go.
            var fromAt = new Vector2(strip.worldBound.xMin + strip.worldBound.width * 0.75f, strip.worldBound.center.y);
            var toAt = new Vector2(strip.worldBound.xMin + strip.worldBound.width * 0.25f, strip.worldBound.center.y);
            Drag(panel, fromAt, toAt);
            Assert.IsFalse(strip.Dragging, "the strip still thinks it is dragged after the button is let go");
            Assert.Less(clicked, 0f, "a drag to the strip's left did not end along the line's left");
            float dragged = Mathf.Clamp(clicked, -CameraRig.PanLimit, CameraRig.PanLimit);
            yield return UntilSeconds(() => Mathf.Abs(Root.CameraRig.X - dragged) < 1.5f, 6f);
            Assert.AreEqual(dragged, Root.CameraRig.X, 1.5f, "the camera did not go where the strip was dragged to");

            // A call: the guns, clicked and put on the far lane. The strip shows it coming with its seconds, and the radio
            // says so; a click on the radio's line looks there.
            Root.CameraRig.Focus(0f, instant: true);
            yield return null;
            var arty = hud.Cards.First(v => v.Card.Id == "us-arty");
            Click(arty);
            Assert.AreSame(arty.Card, dep.Armed, "a click on the guns' card did not take it in hand");
            var far = OnLane(1, Root.CameraRig.X + 8f);
            Assert.IsTrue(dep.PlaceAt(far), "a click on the far lane did not call the guns");
            yield return Ticks(2);
            var call = st.Areas.FirstOrDefault(a => a.Side == Side.Us && a.Wait > 0);
            Assert.IsNotNull(call, "the guns were not called");
            yield return Ticks(Hud.StripEvery + 1);
            yield return null;
            Assert.GreaterOrEqual(hud.Strip.CallsDrawn, 1, "the call is not on the strip");
            Assert.AreEqual(Flex, hud.Strip.CallLabels[0].style.display.value, "the call on the strip has no seconds");
            StringAssert.StartsWith("GUNS ", hud.Strip.CallLabels[0].text);
            Assert.GreaterOrEqual(hud.Radio.Said, 1, "the radio did not say the guns were called");
            StringAssert.Contains("THE GUNS ON THE WAY", hud.Radio.Rows[0].text);
            AssertOnTop(hud.Radio.Rows[0], "the radio's last line");
            Root.CameraRig.Focus(-30f, instant: true);
            yield return null;
            Click(hud.Radio.Rows[0]);
            yield return UntilSeconds(() => Mathf.Abs(Root.CameraRig.X - (float)call.X) < 1.5f, 6f);
            Assert.AreEqual((float)call.X, Root.CameraRig.X, 1.5f, "a click on the radio's line did not look where it happened");

            // A lever: the pointer on a position opens its plate, and HOLD on it holds it; a right click on it, AUTO.
            var cover = st.Cover.Where(Fieldcraft.IsPosition).OrderBy(c => System.Math.Abs(c.X - Root.CameraRig.X)).First();
            Root.CameraRig.Focus((float)cover.X, instant: true);
            yield return null; yield return null;
            var plate = hud.Positions.Of(cover.Id);
            hud.Positions.Pointer = plate.Centre;
            yield return null; yield return null;
            Assert.IsTrue(plate.Open, "the pointer on a position did not open its plate");
            AssertOnTop(plate.HoldButton, "the plate's HOLD");
            Click(plate.HoldButton);
            yield return Ticks(2);
            Assert.AreEqual(Lever.Hold, cover.LeverUs, "HOLD clicked on the plate and the position not held");
            Click(panel, plate.Card.worldBound.center, button: 1);
            yield return Ticks(2);
            Assert.AreEqual(Lever.Auto, cover.LeverUs, "a right click on the plate did not give it back to the squads");
            hud.Positions.Pointer = null;

            // H's sheet, by its button, and closed by its own.
            Click(hud.Buttons["keys"]);
            Assert.IsTrue(hud.KeysOpen, "the KEYS button did not open the sheet");
            yield return null;
            Click(hud.KeysSheet.Q<Button>("keys-close"));
            Assert.IsFalse(hud.KeysOpen, "the sheet's own button did not close it");

            // All of it reached the simulation as the player's commands.
            var log = Root.Driver.Match.Log;
            Assert.AreEqual(2, log.Count(l => l.Accepted && l.Command.Kind == CommandKind.Buy), "a card bought by the mouse is not in the match's log");
            Assert.AreEqual(3, log.Count(l => l.Accepted && l.Command.Kind == CommandKind.Order), "an order clicked is not in the match's log");
            Assert.AreEqual(2, log.Count(l => l.Accepted && l.Command.Kind == CommandKind.Lever), "a lever pulled by the mouse is not in the match's log");

            // And the end, in its figures.
            st.Winner = Side.Us; st.Reason = "vc morale broke";
            screens.ShowEnding(st);
            Assert.AreEqual(FlowState.Over, screens.State);
            StringAssert.Contains(" / ", screens.EndFigures["losses"].value.text);
            StringAssert.Contains("POSITIONS HELD", screens.EndFigures["ground"].sub.text);
            Assert.IsFalse(string.IsNullOrEmpty(screens.EndFigures["squad"].sub.text));
            StringAssert.Contains("CAME THROUGH", screens.EndFigures["veterans"].sub.text);
            Assert.AreEqual(DisplayStyle.None, screens.EndFigures["merit"].box.style.display.value, "merit shown outside a campaign");
            StringAssert.Contains("CARDS PLAYED 2", screens.Report.text);
            // The column of squads stands down under the end's report, and the field is the report's.
            Assert.AreEqual(DisplayStyle.None, hud.Roster.Column.style.display.value, "the squads' column is left beside the end screen");
        }

        /// <summary>
        /// The squad of the match: the squad of the player's whose shots killed most, counted off the events (a Kill
        /// follows the shot that caused it, in the same tick).
        /// </summary>
        [Test, Category("Hud")]
        public void The_squad_of_the_match_is_the_one_that_killed_most()
        {
            var st = new SimState();
            st.Squads.Add(new Squad { Id = 0, Side = Side.Us, Card = "us-rifle" });
            st.Squads.Add(new Squad { Id = 1, Side = Side.Us, Card = "us-mg" });
            st.Squads.Add(new Squad { Id = 2, Side = Side.Vc, Card = "vc-cell" });
            st.Men.Add(new Man { Id = 0, Side = Side.Us, Squad = 0, Alive = true });
            st.Men.Add(new Man { Id = 1, Side = Side.Us, Squad = 1, Alive = true });
            for (int i = 2; i < 6; i++) st.Men.Add(new Man { Id = i, Side = Side.Vc, Squad = 2, Alive = false });
            void Shot(int by, int at, int tick, bool kill)
            {
                st.Events.Add(new SimEvent { Kind = EventKind.Fire, Tick = tick, Side = Side.Us, Id = by, Target = at });
                if (kill) st.Events.Add(new SimEvent { Kind = EventKind.Kill, Tick = tick, Side = Side.Vc, Id = at });
            }
            Shot(0, 2, 10, true);
            Shot(1, 3, 11, true);
            Shot(1, 4, 12, true);
            Shot(0, 5, 13, false);
            // A kill a tick after a miss at him is somebody else's (a grenade's): not the rifle squad's.
            st.Events.Add(new SimEvent { Kind = EventKind.Kill, Tick = 14, Side = Side.Vc, Id = 5 });
            var t = Screens.Count(st, Side.Us);
            Assert.AreEqual(1, t.Squad, "the squad of the match is not the one that killed most");
            Assert.AreEqual(2, t.SquadKills);
            Assert.AreEqual(4, t.Killed);
            Assert.AreEqual(0, t.Lost);
            Assert.AreEqual("2ND RIFLE SQUAD", CardText.SquadTitle(new SimState { Squads = { new Squad { Id = 0, Side = Side.Us, Card = "us-rifle" }, new Squad { Id = 1, Side = Side.Us, Card = "us-rifle" } } }, new Squad { Id = 1, Side = Side.Us, Card = "us-rifle" }));
            Assert.AreEqual("11TH", CardText.Ordinal(11));
            Assert.AreEqual("23RD", CardText.Ordinal(23));
        }

        /// <summary>
        /// Nothing of the HUD over anything else, at the gate's three sizes and at half the owner's screen, on both maps:
        /// the squads' column between the bars and clear of the lines under the top bar; the radio and the buttons clear
        /// of the strip and the objective; the deck inside its bar (scaled down to it if need be); the card's tip over
        /// the deck and under the top bar; the sheet of the keys between the bars; the lane tags clear of the column.
        /// And RiverTests' rule: the near lane's feet more than 3% of the screen's height over the deck, the back lane's
        /// heads more than 3% under the top bar (or the strip, over it), wherever the camera is along the line.
        /// </summary>
        /// <summary>
        /// Whether a point of a lane is in a trench or a crater: a man there stands below the lane's ground, in cover, the
        /// lip in front of him hiding his legs from the camera whatever the HUD does. The lane's ground is measured round
        /// them (on the firebase a trench's floor is a metre under the lane, 8% of the screen).
        /// </summary>
        private static bool Dug(SimState st, double x, double z)
        {
            foreach (var c in st.Cover)
                if ((c.Kind == CoverKind.Trench || c.Kind == CoverKind.Crater || c.Wrecked) && System.Math.Abs(c.Z - z) < 3
                    && System.Math.Abs(c.X - x) < c.Length * 0.5 + 1.5) return true;
            return false;
        }

        [UnityTest, Category("Hud")]
        public IEnumerator Nothing_of_the_hud_overlaps_at_three_sizes_on_every_map()
        {
            var sizes = new[] { (1280, 720), (1920, 1080), (2592, 1370), (1296, 1370) };
            // (The lanes' rule is taken at every size and map before it is judged, so a failure says all of where.)
            var lanesFailed = new List<string>();
            foreach (var scenario in new[] { Scenarios.Firebase, Scenarios.RiceFields, Scenarios.LzXRay })
            {
                yield return Load();
                var screens = Object.FindAnyObjectByType<Screens>();
                screens.ChooseScenario(scenario);
                screens.ChooseSide(Side.Us);
                screens.Deploy();
                screens.Skip();
                yield return null;
                var st = Root.Driver.State;
                // A column with rows in it: five squads, the last selected (its orders under its row).
                st.Cp[(int)Side.Us] = 1000;
                // (AirCav: on LZ X-Ray they come in by helicopter, and the test wants them all in, none brought down.)
                if (st.AirCav) st.Shootdown = false;
                foreach (var id in new[] { "us-rifle", "us-weapons", "us-mg", "us-sniper", "us-mortar", "us-engineer" })
                    Root.Driver.Match.Issue(Command.Buy(Side.Us, id, 0, 0));
                Root.Driver.FastForward(st.AirCav ? Tune.LiftWait + Tune.LiftHoldMax + 2 : 2);
                Root.Paused = true;
                var hud = HudOf;
                var cmd = Object.FindAnyObjectByType<Commander>();
                var dep = Object.FindAnyObjectByType<Deployer>();
                var mine = st.Squads.Where(q => q.Side == Side.Us && st.Men.Exists(m => m.Alive && m.Squad == q.Id)).ToList();
                Assert.GreaterOrEqual(mine.Count, 6, "the squads were not raised");
                cmd.SelectSquad(mine[mine.Count - 1].Id);
                for (int i = 0; i < RadioLog.Lines; i++) hud.Radio.Say("A CALL OF THE RADIO AS LONG AS ANY IT MAKES, TO MEASURE", st.Tick, 0);

                var doc = hud.GetComponent<UIDocument>();
                var original = doc.panelSettings;
                var cam = Root.CameraRig.Camera;
                try
                {
                    foreach (var (w, h) in sizes)
                    {
                        var rt = new RenderTexture(w, h, 24) { name = "hud test" };
                        var uiRt = new RenderTexture(w, h, 0) { name = "hud test ui" };
                        cam.targetTexture = rt;
                        cam.aspect = (float)w / h;
                        var ps = Object.Instantiate(original);
                        ps.targetTexture = uiRt;
                        doc.panelSettings = ps;
                        yield return null; yield return null; yield return null;
                        string where = $"{scenario.Id} at {w} x {h}";
                        var ui = doc.rootVisualElement;
                        var panelRect = ui.worldBound;
                        Assert.Greater(panelRect.width, 100f, $"{where}: the panel has no size");

                        var top = ui.Q("topbar"); var bottom = ui.Q("bottombar"); var deck = ui.Q("deck");
                        var stripE = ui.Q("strip"); var clock = ui.Q("clock"); var orders = ui.Q("orders");
                        var radio = hud.Radio.Box; var lines = ui.Q("lines");
                        var buttons = hud.Buttons["pause"].parent;
                        void Inside(VisualElement e, Rect r, string what, float slack = 1f)
                        {
                            var b = e.worldBound;
                            Assert.IsTrue(b.xMin >= r.xMin - slack && b.xMax <= r.xMax + slack && b.yMin >= r.yMin - slack && b.yMax <= r.yMax + slack,
                                          $"{where}: {what} {b} is not inside {r}");
                        }
                        void Apart(VisualElement a, VisualElement b, string what)
                        {
                            var ra = a.worldBound; var rb = b.worldBound;
                            bool overlap = ra.xMin < rb.xMax - 0.5f && rb.xMin < ra.xMax - 0.5f && ra.yMin < rb.yMax - 0.5f && rb.yMin < ra.yMax - 0.5f;
                            Assert.IsFalse(overlap, $"{where}: {what}: {ra} and {rb} overlap");
                        }

                        // The bars, and what is in them.
                        Inside(top, panelRect, "the top bar");
                        Inside(bottom, panelRect, "the deck's bar");
                        // The cards inside their bar (the groups' titles stand on its edge, as they always have).
                        var bar = bottom.worldBound;
                        Assert.IsTrue(deck.worldBound.xMin >= bar.xMin - 1f && deck.worldBound.xMax <= bar.xMax + 1f, $"{where}: the deck {deck.worldBound} is wider than its bar {bar}");
                        foreach (var c in hud.Cards)
                            if (c.style.display.value == Flex && c.resolvedStyle.display == Flex) Inside(c, bar, $"the card {c.Card.Id}");
                        foreach (var e in new[] { stripE, clock, orders }) { Apart(e, radio, $"the radio and {e.name}"); Apart(e, buttons, $"the buttons and {e.name}"); }
                        Inside(buttons, panelRect, "the buttons");
                        Inside(radio, top.worldBound, "the radio");
                        Inside(stripE, top.worldBound, "the strip");

                        // The column, between the bars.
                        Assert.AreEqual(mine.Count, hud.Roster.Count, $"{where}: the column has not a row for each squad");
                        var shown = hud.Roster.Rows.Take(hud.Roster.Count).Cast<VisualElement>().ToList();
                        shown.Add(hud.Roster.OrderBar);
                        foreach (var e in shown)
                        {
                            Assert.GreaterOrEqual(e.worldBound.yMin, top.worldBound.yMax - 1f, $"{where}: {e.name} is under the top bar");
                            Assert.LessOrEqual(e.worldBound.yMax, bottom.worldBound.yMin + 1f, $"{where}: {e.name} runs into the deck");
                            Assert.LessOrEqual(e.worldBound.xMax, lines.worldBound.xMin + 1f, $"{where}: {e.name} is under the tutor's line");
                            Inside(e, panelRect, e.name);
                        }

                        // The card's tip, over the deck and under the top bar.
                        var card = hud.Cards.Last(v => v.style.display.value == Flex);
                        Move(ui.panel, card.worldBound.center);
                        yield return null;
                        Assert.AreEqual(Flex, hud.CardTip.style.display.value, $"{where}: no tip over the card");
                        yield return null;
                        Inside(hud.CardTip, panelRect, "the card's tip");
                        Assert.LessOrEqual(hud.CardTip.worldBound.yMax, card.worldBound.yMin + 1f, $"{where}: the tip is over its card");
                        Apart(hud.CardTip, top, "the card's tip and the top bar");
                        Move(ui.panel, new Vector2(-50, -50));

                        // The sheet of the keys, between the bars.
                        hud.ShowKeys(true);
                        yield return null;
                        Inside(hud.KeysSheet, panelRect, "the sheet of the keys");
                        Apart(hud.KeysSheet, top, "the sheet of the keys and the top bar");
                        Apart(hud.KeysSheet, bottom, "the sheet of the keys and the deck");
                        hud.ShowKeys(false);

                        // The lane tags, a card in hand: at the right, clear of the column.
                        dep.Arm(hud.Cards.First(v => v.Card.Id == "us-rifle").Card);
                        dep.Aim(new Vector2(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.45f));
                        yield return null;
                        for (int lane = 0; lane < st.Lanes.Length; lane++)
                        {
                            var tag = hud.LaneTags[lane];
                            if (tag.style.display.value != Flex) continue;
                            Inside(tag, panelRect, tag.name);
                            Apart(tag, hud.Roster.Column, $"{tag.name} and the column");
                        }
                        dep.Disarm();

                        // RiverTests' rule: the lanes clear of the bars wherever the camera is.
                        float Up(VisualElement e, bool topEdge) => 1f - (topEdge ? e.worldBound.yMin : e.worldBound.yMax) / panelRect.height;
                        float floor = Up(bottom, true), ceiling = Up(top, false), stripFloor = Up(stripE, false);
                        float stripL = stripE.worldBound.xMin / panelRect.width, stripR = stripE.worldBound.xMax / panelRect.width;
                        double nearZ = st.Lanes[0], backZ = st.Lanes[st.Lanes.Length - 1];
                        float lowest = 1f, highest = 0f;
                        string worstLow = "", worstHigh = "";
                        var table = new System.Text.StringBuilder();
                        for (float x = -44; x <= 44; x += 2)
                        {
                            Root.CameraRig.Focus(x, instant: true);
                            yield return null;
                            float low = 1f; double lowAt = 0;
                            for (double dx = -14; dx <= 14; dx += 1)
                            {
                                if (Dug(st, x + dx, nearZ)) continue;
                                var f0 = cam.WorldToViewportPoint(Coords.World(x + dx, nearZ, (float)Root.Ground.SurfaceAt(x + dx, nearZ)));
                                if (f0.z > 0 && f0.x > 0.03f && f0.x < 0.97f && f0.y < low) { low = f0.y; lowAt = x + dx; }
                                var feet = Dug(st, x + dx, nearZ) ? new Vector3(0.5f, 1f, 1f)
                                         : cam.WorldToViewportPoint(Coords.World(x + dx, nearZ, (float)Root.Ground.SurfaceAt(x + dx, nearZ)));
                                var head = cam.WorldToViewportPoint(Coords.World(x + dx, backZ, (float)Root.Ground.SurfaceAt(x + dx, backZ) + 1.5f));
                                if (feet.z > 0 && feet.x > 0.03f && feet.x < 0.97f && feet.y - floor < lowest) { lowest = feet.y - floor; worstLow = $"the near lane at x {x + dx:F0}"; }
                                if (head.z > 0 && head.x > 0.03f && head.x < 0.97f)
                                {
                                    float roof = head.x >= stripL && head.x <= stripR ? Mathf.Min(ceiling, stripFloor) : ceiling;
                                    if (roof - head.y < 1f - highest) { highest = 1f - (roof - head.y); worstHigh = $"the back lane at x {x + dx:F0}"; }
                                }
                            }
                            table.Append($" {x:F0}:{low:P1}@{lowAt:F0}");
                        }
                        Debug.Log($"[LOV] hud {where}: floor {floor:P1}, lanes {string.Join(" ", st.Lanes.Select(z => z.ToString("F1")))}; lowest feet by camera x:{table}");
                        Debug.Log($"[LOV] hud {where}: deck scale {hud.DeckScale:F2}; the near lane {lowest:P1} over the deck ({worstLow}), the back lane {1f - highest:P1} under the top bar ({worstHigh})");
                        if (lowest <= 0.03f) lanesFailed.Add($"{where}: {worstLow} is {lowest:P1} over the deck, within 3% of the screen's height");
                        if (1f - highest <= 0.03f) lanesFailed.Add($"{where}: {worstHigh} is {1f - highest:P1} under the top bar or the strip, within 3%");

                        doc.panelSettings = original;
                        cam.targetTexture = null;
                        cam.ResetAspect();
                        Object.Destroy(ps);
                        rt.Release(); uiRt.Release();
                        yield return null;
                    }
                }
                finally
                {
                    doc.panelSettings = original;
                    cam.targetTexture = null;
                    cam.ResetAspect();
                    Root.Paused = false;
                }
            }
            Assert.IsEmpty(lanesFailed, string.Join("\n", lanesFailed));
        }

        /// <summary>
        /// A phone held sideways (PLAN §12.105): the HUD laid out for it (Hud.SetPhone, Hud.uss .phone) at three phones'
        /// screens as the page draws them (CSS pixels at 1.25 to the pixel, index.html): an iPhone 14 (844 x 390), an iPhone
        /// SE (667 x 375) and a 20:9 Android (960 x 432). The start screen and its briefing on the screen; the bars, the
        /// deck in its bar, the buttons and the column as on a computer; a card and a button big enough for a finger; and
        /// RiverTests' rule, the lanes clear of the bars wherever the camera is.
        /// </summary>
        [UnityTest, Category("Hud")]
        public IEnumerator On_a_phone_the_hud_fits_and_takes_a_finger()
        {
            const float Dpr = 1.25f;
            var sizes = new[] { (1055, 488), (834, 469), (1200, 540) };
            Page.TouchOverride = true;
            Hud.ForcePhone = true;
            var failed = new List<string>();
            try
            {
                foreach (var scenario in new[] { Scenarios.Firebase, Scenarios.RiceFields, Scenarios.LzXRay })
                {
                    yield return Load();
                    var hud = HudOf;
                    var screens = Object.FindAnyObjectByType<Screens>();
                    var doc = hud.GetComponent<UIDocument>();
                    var original = doc.panelSettings;
                    var cam = Root.CameraRig.Camera;
                    Assert.IsTrue(hud.Buttons.ContainsKey("fight") && hud.Buttons.ContainsKey("glass"), "no touch buttons on a phone");

                    // The start screen first, at each size.
                    foreach (var (w, h) in sizes)
                    {
                        var uiRt = new RenderTexture(w, h, 0) { name = "phone start ui" };
                        var ps = Object.Instantiate(original); ps.targetTexture = uiRt; doc.panelSettings = ps;
                        yield return null; yield return null; yield return null;
                        Assert.IsTrue(hud.Phone, "the HUD is not laid out for a phone");
                        var ui = doc.rootVisualElement; var panelRect = ui.worldBound;
                        Assert.AreEqual(Hud.PhonePanelHeight, panelRect.height, 2f, $"{w} x {h}: the panel is not {Hud.PhonePanelHeight} high");
                        foreach (var cls in new[] { "start", "brief" })
                        {
                            var e = ui.Q(className: cls);
                            if (e == null || e.resolvedStyle.display != Flex) continue;
                            var b = e.worldBound;
                            if (b.xMin < panelRect.xMin - 1 || b.xMax > panelRect.xMax + 1 || b.yMin < panelRect.yMin - 1 || b.yMax > panelRect.yMax + 1)
                                failed.Add($"{scenario.Id} at {w} x {h}: the {cls} screen {b} runs off the screen {panelRect}");
                        }
                        doc.panelSettings = original; Object.Destroy(ps); uiRt.Release();
                        yield return null;
                    }

                    screens.ChooseScenario(scenario);
                    screens.ChooseSide(Side.Us);
                    screens.Deploy();
                    screens.Skip();
                    yield return null;
                    var st = Root.Driver.State;
                    st.Cp[(int)Side.Us] = 1000;
                    if (st.AirCav) st.Shootdown = false;
                    foreach (var id in new[] { "us-rifle", "us-weapons", "us-mg", "us-sniper", "us-mortar", "us-engineer" })
                        Root.Driver.Match.Issue(Command.Buy(Side.Us, id, 0, 0));
                    Root.Driver.FastForward(st.AirCav ? Tune.LiftWait + Tune.LiftHoldMax + 2 : 2);
                    Root.Paused = true;
                    var cmd = Object.FindAnyObjectByType<Commander>();
                    var mine = st.Squads.Where(q => q.Side == Side.Us && st.Men.Exists(m => m.Alive && m.Squad == q.Id)).ToList();
                    cmd.SelectSquad(mine[mine.Count - 1].Id);
                    foreach (var (w, h) in sizes)
                    {
                        string where = $"{scenario.Id} at {w} x {h}";
                        var rt = new RenderTexture(w, h, 24) { name = "phone test" };
                        var uiRt = new RenderTexture(w, h, 0) { name = "phone test ui" };
                        cam.targetTexture = rt; cam.aspect = (float)w / h;
                        var ps = Object.Instantiate(original); ps.targetTexture = uiRt; doc.panelSettings = ps;
                        yield return null; yield return null; yield return null;
                        var ui = doc.rootVisualElement; var panelRect = ui.worldBound;
                        // CSS pixels to a panel pixel: what a finger is measured in.
                        float css = (h / Dpr) / panelRect.height;
                        var top = ui.Q("topbar"); var bottom = ui.Q("bottombar"); var stripE = ui.Q("strip"); var clock = ui.Q("clock");
                        var lines = ui.Q("lines");
                        var buttons = hud.Buttons["pause"].parent;
                        bool Inside(Rect b, Rect r, float slack = 1f) => b.xMin >= r.xMin - slack && b.xMax <= r.xMax + slack && b.yMin >= r.yMin - slack && b.yMax <= r.yMax + slack;
                        bool Overlap(Rect a, Rect b) => a.xMin < b.xMax - 0.5f && b.xMin < a.xMax - 0.5f && a.yMin < b.yMax - 0.5f && b.yMin < a.yMax - 0.5f;
                        if (!Inside(top.worldBound, panelRect)) failed.Add($"{where}: the top bar {top.worldBound} is off the screen");
                        if (!Inside(bottom.worldBound, panelRect)) failed.Add($"{where}: the deck's bar {bottom.worldBound} is off the screen");
                        if (!Inside(buttons.worldBound, panelRect)) failed.Add($"{where}: the buttons {buttons.worldBound} are off the screen");
                        if (!Inside(stripE.worldBound, top.worldBound)) failed.Add($"{where}: the strip {stripE.worldBound} is not in the top bar {top.worldBound}");
                        foreach (var e in new[] { stripE, clock })
                            if (Overlap(e.worldBound, buttons.worldBound)) failed.Add($"{where}: the buttons and {e.name} overlap");
                        var bar = bottom.worldBound;
                        var deckBar = new Rect(bar.xMin, bar.yMin - Hud.PhoneDeckOverhang, bar.width, bar.height + Hud.PhoneDeckOverhang);
                        foreach (var c in hud.Cards)
                        {
                            if (c.style.display.value != Flex || c.resolvedStyle.display != Flex) continue;
                            if (!Inside(c.worldBound, deckBar)) failed.Add($"{where}: the card {c.Card.Id} {c.worldBound} is not in its bar {bar}");
                            if (c.worldBound.width * css < 40f) failed.Add($"{where}: the card {c.Card.Id} is {c.worldBound.width * css:F0} CSS px wide, under a finger's 40");
                        }
                        foreach (var b in hud.Buttons.Values)
                            if (b.resolvedStyle.display == Flex && b.worldBound.width * css < 24f)
                                failed.Add($"{where}: the button {b.name} is {b.worldBound.width * css:F0} CSS px wide, under 24");
                        var shown = hud.Roster.Rows.Take(hud.Roster.Count).Cast<VisualElement>().ToList();
                        shown.Add(hud.Roster.OrderBar);
                        foreach (var e in shown)
                        {
                            if (e.worldBound.yMin < top.worldBound.yMax - 1f) failed.Add($"{where}: {e.name} is under the top bar");
                            if (e.worldBound.yMax > bottom.worldBound.yMin + 1f) failed.Add($"{where}: {e.name} runs into the deck");
                            if (e.worldBound.xMax > lines.worldBound.xMin + 1f) failed.Add($"{where}: {e.name} is under the tutor's line");
                        }
                        Debug.Log($"[LOV] phone {where}: panel {panelRect.width:F0} x {panelRect.height:F0}, {css:F2} CSS px a panel px, deck scale {hud.DeckScale:F2}, "
                                  + $"top bar {top.worldBound.height / panelRect.height:P1}, deck's bar {bottom.worldBound.height / panelRect.height:P1}");

                        // RiverTests' rule, as on a computer.
                        float Up(VisualElement e, bool topEdge) => 1f - (topEdge ? e.worldBound.yMin : e.worldBound.yMax) / panelRect.height;
                        float floor = Up(bottom, true), ceiling = Up(top, false), stripFloor = Up(stripE, false);
                        float stripL = stripE.worldBound.xMin / panelRect.width, stripR = stripE.worldBound.xMax / panelRect.width;
                        double nearZ = st.Lanes[0], backZ = st.Lanes[st.Lanes.Length - 1];
                        float lowest = 1f, highest = 0f;
                        for (float x = -44; x <= 44; x += 4)
                        {
                            Root.CameraRig.Focus(x, instant: true);
                            yield return null;
                            for (double dx = -14; dx <= 14; dx += 1)
                            {
                                var feet = Dug(st, x + dx, nearZ) ? new Vector3(0.5f, 1f, 1f)
                                         : cam.WorldToViewportPoint(Coords.World(x + dx, nearZ, (float)Root.Ground.SurfaceAt(x + dx, nearZ)));
                                var head = cam.WorldToViewportPoint(Coords.World(x + dx, backZ, (float)Root.Ground.SurfaceAt(x + dx, backZ) + 1.5f));
                                if (feet.z > 0 && feet.x > 0.03f && feet.x < 0.97f) lowest = Mathf.Min(lowest, feet.y - floor);
                                if (head.z > 0 && head.x > 0.03f && head.x < 0.97f)
                                {
                                    float roof = head.x >= stripL && head.x <= stripR ? Mathf.Min(ceiling, stripFloor) : ceiling;
                                    highest = Mathf.Max(highest, 1f - (roof - head.y));
                                }
                            }
                        }
                        Debug.Log($"[LOV] phone {where}: the near lane {lowest:P1} over the deck, the back lane {1f - highest:P1} under the top bar");
                        if (lowest <= 0.03f) failed.Add($"{where}: the near lane is {lowest:P1} over the deck, within 3%");
                        if (1f - highest <= 0.03f) failed.Add($"{where}: the back lane is {1f - highest:P1} under the top bar or the strip, within 3%");

                        doc.panelSettings = original; cam.targetTexture = null; cam.ResetAspect();
                        Object.Destroy(ps); rt.Release(); uiRt.Release();
                        yield return null;
                    }
                    Root.Paused = false;
                }
            }
            finally
            {
                Page.TouchOverride = null;
                Hud.ForcePhone = null;
                if (Root != null && Root.CameraRig != null && Root.CameraRig.Camera != null) { Root.CameraRig.Camera.targetTexture = null; Root.CameraRig.Camera.ResetAspect(); }
            }
            Assert.IsEmpty(failed, string.Join("\n", failed));
        }
    }
}
