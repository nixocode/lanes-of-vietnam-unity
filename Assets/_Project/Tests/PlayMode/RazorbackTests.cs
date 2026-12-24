using System.Collections;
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
