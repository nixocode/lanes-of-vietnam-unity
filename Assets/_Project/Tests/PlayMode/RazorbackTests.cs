using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using LanesOfVietnam.View.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The Razorback's two operations from the start screen (PLAN §12.151-154): each has its button and its briefing, and
    /// choosing it builds The Razorback's world (its three lanes, its caves, its mist) and starts its match: the standard
    /// fight with the rally, and Up the Steps, the Marines' assault on the second line.
    /// </summary>
    public class RazorbackTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private static void Press(UnityEngine.UIElements.Button b)
        {
            using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
            e.target = b;
            b.SendEvent(e);
        }

        private static void Shoot(Camera cam, string path)
        {
            var rt = new RenderTexture(1600, 900, 24);
            var was = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = was;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }

        /// <summary>
        /// A Marine taken (U) and walked over The Razorback as a player walks him, steered each frame: along the paddy trail to
        /// a stair, up it to the trench terrace, along that to the next stair, up it to the cliff path, along that up its
        /// steps, then at the wall away from a stair and along it pressing on it. Every frame the soldier's camera is checked:
        /// a jump of more than 0.6 m in a frame, and the lens inside a wall (within 0.25 m of it, below its top). Frames into
        /// captures/walk/. (PLAN §12.156; the steps the simulation measures with `simcs climb`.)
        ///
        /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testFilter A_marine_walked -testResults "$PWD/Logs/walk.xml"</code>
        /// </summary>
        [UnityTest, Category("Walk")]
        public IEnumerator A_marine_walked_over_the_terraces_climbs_at_the_stairs_and_the_lens_keeps_out_of_the_walls()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            screens.ToMenu();
            yield return null;
            Press(screens.Buttons[$"op-{Scenarios.Razorback.Id}"]);
            screens.Deploy(); screens.Skip();
            yield return null;
            yield return null;
            var st = Root.Driver.State;
            var cmd = Object.FindAnyObjectByType<Commander>();
            // (Nobody is on the field until a squad is bought: one rifle squad on the paddy trail, brought on, as GunHoldTests does.)
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(120);
            yield return null;
            for (float w = Time.time; Time.time - w < 20 && !st.Men.Any(x => x.Alive && x.Side == Side.Us && x.Squad >= 0); ) yield return null;
            var first = st.Men.FirstOrDefault(x => x.Alive && x.Side == Side.Us && x.Squad >= 0);
            Assert.IsNotNull(first, "no Marine on the field in 20 s");
            Assert.IsTrue(cmd.SelectSquad(first.Squad), "the Marine's squad could not be chosen");
            Assert.IsTrue(cmd.ToggleControl(), "U took nobody");
            yield return null;
            var eye = Root.CameraRig.Soldier;
            var man = st.Men[eye.Man];
            Directory.CreateDirectory("captures/walk");
            double near = st.Lanes[0], far = st.Lanes[1], back = st.Lanes[2];
            double s0 = st.Walls[0].Stairs.OrderBy(x => System.Math.Abs(x - man.X)).First();
            double s1 = st.Walls[1].Stairs.OrderBy(x => System.Math.Abs(x - s0)).First();
            var legs = new List<(string name, double x, double z, float secs)>
            {
                ("trail", s0, near, 25), ("stair1", s0, far, 14),
                // (Early, before the fight reaches him: at the wall to the cliff path away from its stairs, then along it pressing
                // on it to the next stair, where he goes up.)
                ("wall", s0, back, 7), ("alongwall", s1, back, 12), ("stair2", s1, back, 14), ("cliffpath", 10, back, 40),
            };
            var cam = Root.CameraRig.Camera;
            int jumps = 0, inWall = 0, frames = 0, shot = 0;
            var notes = new List<string>();
            Vector3 lastCam = cam.transform.position;
            foreach (var (name, tx, tz, secs) in legs)
            {
                if (!man.Alive || st.Over) break;
                float t0 = Time.time; bool midShot = false;
                double x0 = man.X, z0 = man.Z;
                Shoot(cam, $"captures/walk/{shot++:D2}-{name}-start.png");
                while (Time.time - t0 < secs && man.Alive && !st.Over)
                {
                    double dx = tx - man.X, dz = tz - man.Z;
                    bool pressing = name == "alongwall";
                    if (!pressing && System.Math.Abs(dx) < 0.4 && System.Math.Abs(dz) < 0.4) break;
                    if (pressing && System.Math.Abs(dx) < 0.4) break;
                    if (pressing) dz = tz - man.Z > 0 ? 1 : -1;
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, System.Math.Sign(dx) * System.Math.Min(1, System.Math.Abs(dx)),
                                                           System.Math.Sign(dz) * System.Math.Min(1, System.Math.Abs(dz)), false, Posture.Standing));
                    // (The walk is the test, not the fight: the PAVN's rifles are kept from firing while he walks.)
                    foreach (var e in st.Men) if (e.Side == Side.Vc) e.Cooldown = 40;
                    yield return null;
                    frames++;
                    var c = cam.transform.position;
                    float moved = (c - lastCam).magnitude;
                    // (Only once the lens is over him: the first frames are the battle view's glide down to the soldier's.)
                    var at = Coords.World(man.X, man.Z, (float)Terraces.Ground(st, man.X, man.Z));
                    if (moved > 0.6f && (c - at).magnitude < 8f && (lastCam - at).magnitude < 8f) { jumps++; notes.Add($"{name}: the lens jumped {moved:F2} m at tick {st.Tick} (frame {frames}), man at ({man.X:F2},{man.Z:F2}), lens {lastCam} -> {c}"); }
                    lastCam = c;
                    double cz = Coords.SimZ(c.z), cx = c.x;
                    foreach (var w in st.Walls)
                    {
                        if (Terraces.AtStair(w, cx) || System.Math.Abs(cz - w.Z) > 0.25) continue;
                        double top = System.Math.Max(Terraces.Ground(st, cx, w.Z - 0.6), Terraces.Ground(st, cx, w.Z + 0.6)) + Tune.WallLip;
                        if (c.y < top) { inWall++; if (inWall < 6) notes.Add($"{name}: the lens in the wall at z {w.Z} (lens {cx:F2},{cz:F2},{c.y:F2}, top {top:F2}), tick {st.Tick}"); }
                    }
                    if (!midShot && Time.time - t0 > System.Math.Min(secs * 0.5f, 3f)) { Shoot(cam, $"captures/walk/{shot++:D2}-{name}-mid.png"); midShot = true; }
                }
                Shoot(cam, $"captures/walk/{shot++:D2}-{name}-end.png");
                string line = $"[LOV] walk {name}: ({x0:F2},{z0:F2}) -> ({man.X:F2},{man.Z:F2}) ground {Terraces.Ground(st, man.X, man.Z):F2}, {Time.time - t0:F1} s{(man.Alive ? "" : ", KILLED")}";
                Debug.Log(line);
            }
            Root.Driver.Match.Issue(Command.Steer(Side.Us, 0, 0, false, Posture.Standing));
            foreach (var n in notes) Debug.Log("[LOV] walk " + n);
            Debug.Log($"[LOV] walk: {frames} frames, {jumps} jumps of the lens, {inWall} frames with it in a wall, {shot} pictures");
            Assert.AreEqual(0, jumps, string.Join("\n", notes));
            Assert.AreEqual(0, inWall, string.Join("\n", notes));
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator The_start_screen_offers_both_and_each_builds_the_razorback()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            foreach (var sc in new[] { Scenarios.Razorback, Scenarios.UpTheSteps })
            {
                screens.ToMenu();
                yield return null;
                Assert.IsTrue(screens.Buttons.ContainsKey($"op-{sc.Id}"), $"the start screen has no button for {sc.Id}");
                Press(screens.Buttons[$"op-{sc.Id}"]);
                Assert.AreSame(sc, screens.ChosenScenario);
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, screens.BriefPanel.style.display.value, $"{sc.Id}: no briefing");
                Assert.AreEqual(sc.Title, screens.BriefTitle.text);
                Assert.AreEqual(sc.DateLine, screens.BriefMeta.text);
                StringAssert.Contains(sc.Orders[0], screens.BriefOrders.text);
                screens.Deploy(); screens.Skip();
                yield return null;
                yield return null;
                Assert.AreSame(sc, Root.Scenario);
                Assert.AreSame(Maps.Razorback, Root.WorldMap, $"{sc.Id} did not build The Razorback");
                var st = Root.Driver.State;
                Assert.AreEqual(3, st.Lanes.Length);
                Assert.IsTrue(st.Rally, $"{sc.Id}: no rally");
                Assert.AreEqual(3, st.Caves.Count, $"{sc.Id}: its caves");
                Assert.AreEqual(Maps.Razorback.HalfLength, st.HalfLength, 1e-9);
                Assert.IsTrue(Object.FindAnyObjectByType<SkyLighting>().Mist, $"{sc.Id}: no mist");
                if (sc == Scenarios.UpTheSteps)
                {
                    Assert.AreEqual(MatchMode.Assault, st.Mode);
                    Assert.AreEqual(Side.Us, st.Attacker);
                    Assert.AreEqual(3, st.Objectives.Length, "the second line is not three positions");
                }
                // A few seconds of the fight, and nothing thrown.
                for (int i = 0; i < 60; i++) yield return null;
            }
        }

        private static readonly int NearId = Shader.PropertyToID("_LovLensNear"), ClearTanId = Shader.PropertyToID("_LovClearTan");

        /// <summary>The Razorback, paused, a few frames in.</summary>
        private static IEnumerator OnTheRazorback()
        {
            Shader.SetGlobalFloat("_LovCardTurn", 0f);      // (a test before this one may have ended in the soldier's view, its plants turned)
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            screens.ToMenu();
            yield return null;
            Press(screens.Buttons[$"op-{Scenarios.Razorback.Id}"]);
            screens.Deploy(); screens.Skip();
            for (int i = 0; i < 10; i++) yield return null;
            Root.Paused = true;
        }

        private static Texture2D Shoot(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24);
            var was = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        private static float Differ(Texture2D a, Texture2D b)
        {
            var p = a.GetPixels32(); var q = b.GetPixels32(); int n = 0;
            for (int i = 0; i < p.Length; i++) if (Mathf.Abs(p[i].r - q[i].r) + Mathf.Abs(p[i].g - q[i].g) + Mathf.Abs(p[i].b - q[i].b) > 30) n++;
            return n / (float)p.Length;
        }

        private static void Keep(Texture2D t, string name)
        {
            System.IO.Directory.CreateDirectory("captures/lens");
            System.IO.File.WriteAllBytes($"captures/lens/{name}.png", t.EncodeToPNG());
        }

        /// <summary>
        /// Zoomed in, the command camera looked at the middle lane through a bamboo that was all of the picture (PLAN §12.176).
        /// A gap is opened through it, in every view; as the views open, unzoomed, nothing is taken out.
        /// </summary>
        [UnityTest, Category("Lens")]
        public IEnumerator Zoomed_in_the_command_camera_sees_past_the_bamboo()
        {
            yield return OnTheRazorback();
            var rig = Root.CameraRig; var cam = rig.Camera;
            foreach (var look in new[] { CameraRig.Look.Battle, CameraRig.Look.High, CameraRig.Look.Along })
            {
                rig.SetLook(look, true); rig.SetZoom(0f, true); rig.Focus(4f, true);
                yield return null; yield return null;
                Assert.AreEqual(0f, Shader.GetGlobalFloat(ClearTanId), $"{look}, not zoomed: a gap is cut in the plants");
                rig.SetZoom(2f, true);
                yield return null; yield return null;
                Assert.Greater(Shader.GetGlobalFloat(ClearTanId), 0.1f, $"{look}, zoomed in: no gap");
                var after = Shoot(cam, 960, 540);
                Shader.SetGlobalFloat(ClearTanId, 0f);
                var before = Shoot(cam, 960, 540);
                Keep(before, $"{look}_before"); Keep(after, $"{look}_after");
                float gone = Differ(before, after);
                Debug.Log($"[LOV] lens {look} at x 4, zoomed in: {gone:P0} of the picture was bamboo before the lane");
                Assert.Greater(gone, 0.5f, $"{look}: the bamboo at x 4 is still before the lane");
            }
        }

        /// <summary>
        /// Down the sights a plant near the lens is that much bigger in the picture, and is let go that much farther off (PLAN
        /// §12.175). From a man's eye on every trail, both ways: how much of the sights plants past the hip's 1.6 m took.
        /// </summary>
        [UnityTest, Category("Lens")]
        public IEnumerator Bamboo_at_the_lens_does_not_fill_the_sights()
        {
            Assert.AreEqual(SoldierLook.LensNear, SoldierLook.SightsReach((float)SoldierShot.Lens), 1e-3f, "at the hip's lens the reach has changed");
            Assert.That(SoldierLook.SightsReach(SoldierView.SightsLens), Is.InRange(4.5f, 5.5f));
            Assert.AreEqual(SoldierLook.SightsNearMost, SoldierLook.SightsReach(SoldierView.ScopeLens), 1e-3f);
            yield return OnTheRazorback();
            var go = new GameObject("eye"); var eye = go.AddComponent<Camera>();
            eye.CopyFrom(Root.CameraRig.Camera); eye.nearClipPlane = 0.1f; eye.fieldOfView = SoldierView.SightsLens;
            float reach = SoldierLook.SightsReach(SoldierView.SightsLens), worst = 0f; int n = 0, big = 0; Vector3 at = default; Quaternion turned = default;
            foreach (float z in new[] { 6f, -5f, -16f })
                for (float x = -30; x <= 30; x += 3)
                    foreach (float yaw in new[] { 90f, 60f, 120f, -90f, -60f, -120f })
                    {
                        go.transform.SetPositionAndRotation(Coords.World(x, z, (float)Root.Ground.HeightAt(x, z) + 1.5f), Quaternion.Euler(0, yaw, 0));
                        Shader.SetGlobalFloat(NearId, SoldierLook.LensNear); var a = Shoot(eye, 240, 135);
                        Shader.SetGlobalFloat(NearId, reach); var b = Shoot(eye, 240, 135);
                        float gone = Differ(a, b); n++;
                        Object.Destroy(a); Object.Destroy(b);
                        if (gone > 0.25f) big++;
                        if (gone > worst) { worst = gone; at = go.transform.position; turned = go.transform.rotation; }
                    }
            Debug.Log($"[LOV] lens sights: {n} looks; plants from {SoldierLook.LensNear} to {reach:F1} m were more than a quarter of the picture in {big}, the most {worst:P0} at {at}");
            go.transform.SetPositionAndRotation(at, turned);
            Shader.SetGlobalFloat(NearId, SoldierLook.LensNear); Keep(Shoot(eye, 960, 540), "sights_before");
            Shader.SetGlobalFloat(NearId, reach); Keep(Shoot(eye, 960, 540), "sights_after");
            Object.Destroy(go);
        }
    }
}
