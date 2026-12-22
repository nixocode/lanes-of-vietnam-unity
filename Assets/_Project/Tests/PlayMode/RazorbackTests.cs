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

        /// <summary>
        /// The Razorback's trails at the eye (PLAN §12.159): a taken Marine set on each trail at x -25, -10, 5 and 20, turned
        /// east along it, and the picture down his sights standing and kneeling; the gully on the paddy trail from x 0 and x 8; then at the foot of a stair (x 28 on the near
        /// wall), walked into it. The PAVN's rifles are held. Pictures into captures/sights/.
        ///
        /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testFilter Down_the_sights -testResults "$PWD/Logs/sights.xml"</code>
        /// </summary>
        [UnityTest, Category("Walk")]
        public IEnumerator Down_the_sights_along_each_trail_of_the_razorback()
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
            var cam = Root.CameraRig.Camera;
            Directory.CreateDirectory("captures/sights");
            string[] laneName = { "near", "far", "back" };
            IEnumerator Hold(float secs, double dx, double dz, Posture p)
            {
                for (float t0 = Time.time; Time.time - t0 < secs; )
                {
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, dx, dz, false, p));
                    foreach (var e in st.Men) if (e.Side == Side.Vc) e.Cooldown = 40;
                    yield return null;
                }
            }
            // (Set down somewhere new, the man's camera is craned there from where it was, 30 m away from one trail's east end
            // to the next one's west: round 11's pictures at x -25 were taken from the crane, inside the banyan. So each
            // picture waits for the lens to be over him and still.)
            IEnumerator Settle()
            {
                Vector3 last = cam.transform.position; int still = 0;
                for (float t0 = Time.time; Time.time - t0 < 10 && still < 15; )
                {
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, 0, 0, false, man.Posture));
                    foreach (var e in st.Men) if (e.Side == Side.Vc) e.Cooldown = 40;
                    yield return null;
                    var c = cam.transform.position;
                    double off = System.Math.Sqrt((c.x - man.X) * (c.x - man.X) + (Coords.SimZ(c.z) - man.Z) * (Coords.SimZ(c.z) - man.Z));
                    still = (c - last).magnitude < 0.01f && off < 2.5 ? still + 1 : 0;
                    last = c;
                }
            }
            // (Held rifles do not hold a mortar or a grenade: when he falls, another Marine is taken, a squad bought if none is left.)
            int fell = 0;
            IEnumerator Retake()
            {
                if (man.Alive && eye.Controlling) yield break;
                if (!man.Alive) fell++;
                for (float t0 = Time.time; Time.time - t0 < 20; )
                {
                    var live = st.Men.FirstOrDefault(m => m.Alive && m.Side == Side.Us && m.Squad >= 0);
                    if (live == null) { Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0)); Root.Driver.FastForward(120); yield return null; continue; }
                    if (eye.Controlling) cmd.ToggleControl();
                    yield return null;
                    if (cmd.SelectSquad(live.Squad) && cmd.ToggleControl()) { yield return null; man = st.Men[eye.Man]; if (man.Alive) yield break; }
                    yield return null;
                }
            }
            int shots = 0;
            // (What stands nearest in front of the lens: each renderer whose bounds the picture's middle rays meet within
            // 4 m, by name and distance, so a closed view says what closed it. Bounds are boxes, so this over-reports; the
            // nearest name is the one to look at.)
            void Ahead(string what)
            {
                var hits = new List<(float d, string n)>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r.bounds.size.x > 12f || r.bounds.size.z > 12f) continue;   // (the world's combined meshes: boxes tens of metres across)
                    foreach (var vy in new[] { 0f, -0.12f, 0.12f })
                    {
                        var dir = (cam.transform.forward + cam.transform.up * vy).normalized;
                        if (r.bounds.Contains(cam.transform.position)) continue;
                        if (r.bounds.IntersectRay(new Ray(cam.transform.position, dir), out float d) && d < 4f)
                        { hits.Add((d, $"{r.name} ({(r.transform.parent ? r.transform.parent.name : "-")}) at {r.bounds.center.x:F1},{Coords.SimZ(r.bounds.center.z):F1} y {r.bounds.min.y:F2}-{r.bounds.max.y:F2}")); break; }
                    }
                }
                Debug.Log($"[LOV] sights ahead {what}: " + (hits.Count == 0 ? "nothing within 4 m" : string.Join("; ", hits.OrderBy(h => h.d).Take(4).Select(h => $"{h.d:F1} m {h.n}"))));
            }
            for (int lane = 0; lane < 3; lane++)
                foreach (double x in new[] { -25.0, -10.0, 5.0, 20.0 })
                {
                    yield return Retake();
                    man.X = x; man.Z = st.Lanes[lane];
                    yield return Hold(0.6f, 1, 0, Posture.Standing);
                    yield return Hold(0.4f, 0, 0, Posture.Standing);
                    Commander.RightButtonForTest = true;
                    yield return Hold(1.2f, 0, 0, Posture.Standing);
                    yield return Settle();
                    var f0 = cam.transform.forward; var c0 = cam.transform.position;
                    Debug.Log($"[LOV] sights {laneName[lane]} x {x} standing: lens at sim ({c0.x:F2},{Coords.SimZ(c0.z):F2}) y {c0.y:F2}, looking {Mathf.Atan2(f0.x, -f0.z) * Mathf.Rad2Deg:F0} degrees from north (90 east), {Mathf.Asin(f0.y) * Mathf.Rad2Deg:F0} up, lens {cam.fieldOfView:F0}");
                    Shoot(cam, $"captures/sights/{laneName[lane]}-{x:+00;-00}-standing.png"); shots++; Ahead($"{laneName[lane]} x {x} standing"); NearLens.Log(cam, $"{laneName[lane]} x {x} standing");
                    yield return Hold(1.2f, 0, 0, Posture.Crouched);
                    yield return Settle();
                    Shoot(cam, $"captures/sights/{laneName[lane]}-{x:+00;-00}-kneeling.png"); shots++; Ahead($"{laneName[lane]} x {x} kneeling"); NearLens.Log(cam, $"{laneName[lane]} x {x} kneeling");
                    Commander.RightButtonForTest = null;
                    yield return Hold(0.3f, 0, 0, Posture.Standing);
                    Debug.Log($"[LOV] sights {laneName[lane]} x {x}: man at ({man.X:F2},{man.Z:F2}) ground {Terraces.Ground(st, man.X, man.Z):F2}, aim {eye.Aim}");
                }
            // (The gully on the paddy trail, PLAN §12.160: from x 0 and from its step at x 8, looking east, standing and kneeling.)
            foreach (double x in new[] { 0.0, 8.0 })
            {
                yield return Retake();
                man.X = x; man.Z = st.Lanes[0];
                yield return Hold(0.6f, 1, 0, Posture.Standing);
                yield return Hold(0.4f, 0, 0, Posture.Standing);
                Commander.RightButtonForTest = true;
                yield return Hold(1.2f, 0, 0, Posture.Standing);
                yield return Settle();
                var g0 = cam.transform.position;
                Debug.Log($"[LOV] sights gully x {x} standing: lens at sim ({g0.x:F2},{Coords.SimZ(g0.z):F2}) y {g0.y:F2}");
                Shoot(cam, $"captures/sights/gully-{x:+00;-00}-standing.png"); shots++;
                yield return Hold(1.2f, 0, 0, Posture.Crouched);
                yield return Settle();
                Shoot(cam, $"captures/sights/gully-{x:+00;-00}-kneeling.png"); shots++;
                Commander.RightButtonForTest = null;
                yield return Hold(0.3f, 0, 0, Posture.Standing);
                Debug.Log($"[LOV] sights gully x {x}: man at ({man.X:F2},{man.Z:F2}) ground {Terraces.Ground(st, man.X, man.Z):F2}");
            }
            // (The foot of a stair: x 28 on the near wall, walked into it from the paddy trail.)
            yield return Retake();
            {
                double sx = st.Walls[0].Stairs.OrderBy(s => System.Math.Abs(s - 28)).First();
                man.X = sx; man.Z = st.Lanes[0];
                yield return Hold(1.5f, 0, -1, Posture.Standing);
                Shoot(cam, $"captures/sights/stair-{sx:F0}-climbing.png"); shots++;
                yield return Hold(1.5f, 0, -1, Posture.Standing);
                Shoot(cam, $"captures/sights/stair-{sx:F0}-up.png"); shots++;
                Debug.Log($"[LOV] sights stair {sx:F1}: man at ({man.X:F2},{man.Z:F2}) ground {Terraces.Ground(st, man.X, man.Z):F2}");
            }
            Root.Driver.Match.Issue(Command.Steer(Side.Us, 0, 0, false, Posture.Standing));
            Debug.Log($"[LOV] sights: {shots} pictures; {fell} Marines fell and another was taken");
            Assert.AreEqual(30, shots);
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
    }
}
