using System.Collections;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// UIAudit (PLAN §7): drive every control, twice, and assert that each
    /// press changed something the player can see or the simulation acts on.
    ///
    /// Brief §9 finding 7: dead controls are the default failure. The 2D game
    /// shipped a dead message, a dead timer and a dead win condition; the
    /// three.js build shipped eight cards that did nothing and an audit that
    /// cleared a button it never clicked. So every assertion here reads the
    /// state *after* the control, from the thing it is supposed to change —
    /// the simulation's squad for an order, the lens for the glasses — never
    /// from the control's own bookkeeping.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory UIAudit -testResults "$PWD/Logs/uiaudit.xml"</code>
    /// </summary>
    public class UIAuditTests
    {
        private const string Scene = "Assets/_Project/Scenes/Main.unity";

        /// <summary>
        /// The match this audit drives, a seed of its own, so every run drives the same one. On the clock's seed
        /// (PLAN §12.46 no. 41) it failed now and then: handed back to its plan after a fallback, a squad that has
        /// broken takes no further order (Match.OrderSquad, and the EditMode test beside it), so the last order of
        /// Every_order_reaches_the_simulation never reached it and the audit called the key dead.
        /// </summary>
        private const int Seed = 3;

        /// <summary>Into a match, past the start screen and the opening, as a player gets there.</summary>
        private static IEnumerator Load()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(seed: Seed);
            Assert.IsNotNull(GameRoot.Instance, "GameRoot did not start");
        }

        /// <summary>Step the match without waiting on the clock.</summary>
        private static void Ticks(int n) => GameRoot.Instance.Driver.FastForward(n);

        private static Commander Cmd => Object.FindAnyObjectByType<Commander>();

        [UnityTest, Category("UIAudit")]
        public IEnumerator Selection_by_click_tab_and_escape()
        {
            yield return Load();
            var root = GameRoot.Instance;
            var cmd = Cmd;
            Assert.IsNotNull(cmd, "no Commander in the scene");
            Ticks(20);
            yield return null;

            // Click: on a man of ours, as projected on screen.
            var man = root.Driver.State.Men.First(m => m.Alive && m.Side == root.PlayerSide);
            root.CameraRig.Focus((float)man.X, instant: true);
            yield return null;
            var p = root.CameraRig.Camera.WorldToScreenPoint(cmd.ChestOf(man.Id));
            Assert.IsTrue(cmd.SelectAt(new Vector2(p.x, p.y)), "clicking a man of ours selected nothing");
            Assert.AreEqual(man.Squad, cmd.Selected, "the click selected the wrong squad");
            yield return null;
            var rings = Object.FindAnyObjectByType<SelectionRings>();
            Assert.AreEqual(Squads.Roster(root.Driver.State, man.Squad).Count, rings.Shown, "rings shown != men in the squad");

            // Click on empty sky selects nothing and keeps the selection.
            Assert.IsFalse(cmd.SelectAt(new Vector2(Screen.width * 0.5f, Screen.height - 2)));
            Assert.AreEqual(man.Squad, cmd.Selected);

            // Escape, twice: clears, then stays cleared.
            cmd.Clear();
            yield return null;
            Assert.AreEqual(-1, cmd.Selected);
            Assert.AreEqual(0, rings.Shown, "rings still drawn after the selection was cleared");

            // Tab, twice: each press selects a squad of ours and moves the camera to it.
            // (From somewhere else: the squad opens in the firebase, where the camera opens too.)
            root.CameraRig.Focus(20f, instant: true);
            yield return null;
            float x0 = root.CameraRig.X;
            Assert.IsTrue(cmd.Cycle());
            int first = cmd.Selected;
            Assert.GreaterOrEqual(first, 0);
            Assert.AreEqual(root.PlayerSide, root.Driver.State.Squads[first].Side);
            // Wait in seconds, not frames: headless frames run in a fraction of
            // a millisecond, and "90 frames" was 20 ms of glide.
            yield return new WaitForSecondsRealtime(0.8f);
            int own = cmd.OwnSquadsByDistance().Count;
            Assert.IsTrue(cmd.Cycle());
            if (own > 1) Assert.AreNotEqual(first, cmd.Selected, "a second Tab stayed on the same squad");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreNotEqual(x0, root.CameraRig.X, "Tab did not move the camera");
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator Every_order_reaches_the_simulation()
        {
            yield return Load();
            var root = GameRoot.Instance;
            var cmd = Cmd;
            Ticks(20);
            Assert.IsTrue(cmd.Cycle());
            int sq = cmd.Selected;
            var rings = Object.FindAnyObjectByType<SelectionRings>();

            // Each order, then auto — and each one read back from the sim's
            // own squad after the tick that applies it.
            // (Three orders and auto. Bound was a fourth until playtest 9: squads in contact bound by themselves now.)
            foreach (Order? o in new Order?[] { Order.Hold, Order.Advance, Order.Fallback, null, Order.Hold })
            {
                Assert.IsTrue(cmd.Give(o));
                Ticks(1);
                var squad = root.Driver.State.Squads[sq];
                // Fallback is honoured and then the squad may break; any other
                // refusal would be a dead key.
                Assert.AreEqual(o, squad.PlayerOrder, $"order {o?.ToString() ?? "auto"} did not reach squad {sq}");
                if (o.HasValue) Assert.AreEqual(o.Value, squad.Order, $"squad {sq} is not following {o}");
                yield return null;
                Assert.AreEqual(o.HasValue ? SelectionRings.PlayerOrdered : SelectionRings.PlanDecided, rings.ShownColor,
                                "the ring does not show who decided the order");
            }

            // An order with nothing selected is refused, not silently dropped.
            cmd.Clear();
            Assert.IsFalse(cmd.Give(Order.Hold));
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator Camera_pan_dolly_and_field_glasses()
        {
            yield return Load();
            var rig = GameRoot.Instance.CameraRig;
            var cam = rig.Camera;

            // Pan, both ways.
            rig.Focus(-20, instant: true);
            yield return null;
            float a = cam.transform.position.x;
            rig.Focus(20, instant: true);
            yield return null;
            Assert.Greater(cam.transform.position.x, a + 30, "pan did not move the camera");

            // Dolly, in and back out.
            float z0 = cam.transform.position.z;
            rig.SetDolly(1, instant: true);
            yield return null;
            Assert.Greater(cam.transform.position.z, z0 + 5, "dolly did not bring the camera in");
            rig.SetDolly(0, instant: true);
            yield return null;
            Assert.AreEqual(z0, cam.transform.position.z, 0.01f);

            // Field glasses, up and down: the lens narrows toward the aim and returns.
            Assert.AreEqual(Coords.Camera.Fov, cam.fieldOfView, 0.01f);
            rig.AimGlasses(new Vector2(0.75f, 0.5f));
            rig.FieldGlasses = true;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Less(cam.fieldOfView, 8f, "the glasses did not narrow the lens");
            Assert.Greater(cam.transform.forward.x, 0.02f, "the glasses did not turn toward the aim");
            rig.FieldGlasses = false;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(Coords.Camera.Fov, cam.fieldOfView, 0.01f, "the lens did not come back");
        }

        /// <summary>
        /// The camera's views (CameraRig.Look; the owner, 2026-11-20: "add different perspectives and camera modes ... you
        /// should be able to zoom in the map"). Each one, as composed, at the dolly's end and with the lens at its narrowest,
        /// keeps the lanes in the picture: the point between the near and the far lane in its middle across and in its
        /// lower two thirds. The zoom ends on the deep lens in every view. The next view (L) is craned to, not cut to.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator Camera_views_keep_the_lanes_in_the_picture()
        {
            yield return Load();
            var rig = GameRoot.Instance.CameraRig;
            var cam = rig.Camera;
            var lanes = Coords.Lanes;
            foreach (CameraRig.Look look in System.Enum.GetValues(typeof(CameraRig.Look)))
            {
                rig.SetLook(look, instant: true);
                Assert.AreEqual(look, rig.Mode);
                foreach (float zoom in new[] { 0f, 1f, 2f })
                {
                    rig.SetZoom(zoom, instant: true);
                    rig.Focus(0, instant: true);
                    yield return null;
                    var at = cam.WorldToViewportPoint(Coords.World(0, (lanes[0] + lanes[1]) * 0.5, 1f));
                    Assert.Greater(at.z, 0f, $"{look} at zoom {zoom}: the lanes are behind the camera");
                    Assert.That(at.x, Is.InRange(0.3f, 0.7f), $"{look} at zoom {zoom}: the lanes are off to the side ({at.x:F2})");
                    Assert.That(at.y, Is.InRange(0.1f, 0.67f), $"{look} at zoom {zoom}: the lanes are out of the picture ({at.y:F2} up)");
                }
                Assert.AreEqual(CameraRig.DeepFov, cam.fieldOfView, 0.01f, $"{look}: the zoom does not end on the deep lens");
            }
            rig.SetZoom(0, instant: true);
            rig.SetLook(CameraRig.Look.Battle, instant: true);
            yield return null;
            float y0 = cam.transform.position.y;
            rig.NextLook();
            Assert.AreEqual(CameraRig.Look.High, rig.Mode);
            yield return null;
            Assert.Less(cam.transform.position.y, y0 + 3f, "the change of view cut instead of craning");
            yield return new WaitForSecondsRealtime(CameraRig.BlendSeconds + 0.3f);
            // (5 m over the battle view's eye, not 8: the firebase's battle view has stood 4 m higher since §12.84, CameraLift,
            // and the high view is where it was, 15 m over the lanes.)
            Assert.Greater(cam.transform.position.y, y0 + 5f, "the high view is not high");
            rig.SetLook(CameraRig.Look.Battle, instant: true);
        }

        /// <summary>
        /// Space: the camera follows the selected squad along the line, wherever it is looking, and another squad
        /// selected, follows that one; a pan by hand, or nothing selected, lets go.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator Camera_follows_the_selected_squad()
        {
            yield return Load();
            var root = GameRoot.Instance;
            var rig = root.CameraRig;
            var cmd = Cmd;
            Ticks(20);
            yield return null;
            Assert.IsTrue(cmd.Cycle(), "no squad of ours to select");
            Assert.IsTrue(cmd.FollowSelected());
            var sq = root.Driver.State.Squads[cmd.Selected];
            rig.Focus(sq.AnchorX > 0 ? -40f : 40f, instant: true);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual((float)sq.AnchorX, rig.X, 2f, "the camera did not follow the squad");
            if (cmd.Cycle())
            {
                Assert.IsNotNull(rig.Follow, "another squad selected, the camera stopped following");
                var next = root.Driver.State.Squads[cmd.Selected];
                yield return new WaitForSecondsRealtime(1.5f);
                Assert.AreEqual((float)next.AnchorX, rig.X, 2f, "the camera did not follow the squad selected next");
            }
            cmd.Clear();
            Assert.IsNull(rig.Follow, "nothing selected, the camera still follows");
        }

        /// <summary>
        /// Nothing on the HUD or the menus takes the keyboard. Every key is the game's own (Tab the next squad, Space follow
        /// it), and a control with the focus answers Unity's own keys as well: a button clicked kept it, Tab moved it on to
        /// the next one (the gear), and Space, Unity's "Submit" as Enter is, pressed that. Tab and then Space opened the
        /// settings (2026-11-20, seen in the browser).
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator No_control_takes_the_keyboard()
        {
            yield return Load();
            Ticks(20);
            yield return null;
            var docs = Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(docs, "no interface in the scene");
            int controls = 0;
            foreach (var doc in docs)
            {
                var all = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.VisualElement>(doc.rootVisualElement).ToList();
                controls += all.Count(e => e is UnityEngine.UIElements.Button || e is UnityEngine.UIElements.Slider);
                var taking = all.Where(e => e.focusable && e.canGrabFocus).Select(e => $"{e.GetType().Name} {e.name}").ToList();
                Assert.IsEmpty(taking, $"in {doc.name}, these take the keyboard: {string.Join(", ", taking)}");
            }
            Assert.Greater(controls, 20, "the HUD and the menus were not built");
        }

        /// <summary>
        /// Rice Fields' camera rides with its ground (MapDef.CameraRides) without a jolt. Over the opening's pan, at sixty
        /// frames a second, its height changes by no more than a millimetre more than it did the frame before. The ride it
        /// replaced (eighteen samples a frame, set outright by the opening) jolted by up to 22 mm, in 113 of the pan's 421
        /// frames: a picture jumping two or three pixels on the owner's screen (the owner, 2026-11-20: "still jumpy when
        /// entering and the camera is panning").
        /// </summary>
        [Test, Category("UIAudit")]
        public void Rice_fields_camera_rides_without_a_jolt()
        {
            var map = Maps.RiceFields;
            var g = map.Ground();
            double near = map.Lanes[0], far = map.Lanes[1];
            float reach = CameraRig.PanLimit + 40f;
            var ride = new CameraRig.Profile(x => 0.5 * (g.SurfaceAt(x, near) + g.SurfaceAt(x, far)), -reach, reach, GameRoot.RideSigma);
            float last = float.NaN, lastStep = float.NaN, worst = 0f, climb = float.MaxValue, top = float.MinValue;
            for (int f = 0; f <= 420; f++)
            {
                float t = f / 420f, k = t * t * (3f - 2f * t), x = Mathf.Lerp(-38f, 14f, k);
                float h = ride.At(x);
                climb = Mathf.Min(climb, h); top = Mathf.Max(top, h);
                if (!float.IsNaN(last))
                {
                    float step = h - last;
                    if (!float.IsNaN(lastStep)) worst = Mathf.Max(worst, Mathf.Abs(step - lastStep));
                    lastStep = step;
                }
                last = h;
            }
            Assert.Greater(top - climb, 0.5f, "the pan crosses no ground worth riding: the test's premise");
            Assert.Less(worst, 0.001f, $"the camera's height jolts by {worst * 1000f:F2} mm in a frame");
        }
    }
}
