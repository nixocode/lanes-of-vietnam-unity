using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// Where the world ends, seen from a man (the owner, 2026-12-08: "map ends at certain points we need to add some depth
    /// of field with new textures etc and build on top of the maps"; PLAN §12.133). On each map, the soldier's view put at
    /// the play area's edges (behind the near lane, past the far one, at each end) and turned all the way round, eight ways
    /// at the hip and four down the sights, into captures/worldedge/&lt;name&gt;/. A sheet to look at, not a pass or fail: the
    /// one measure it takes is the share of each picture that is sky below the horizon's line, the world gone.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testFilter WorldEdge -testResults "$PWD/Logs/worldedge.xml" -lovWorldEdge before</code>
    /// </summary>
    public class WorldEdgeTests
    {
        private static GameRoot Root => GameRoot.Instance;

        /// <summary>One operation on each map, and a night one: what the sheet is taken on.</summary>
        public static readonly string[] Scenes = { "firebase", "rice-fields", "lz-x-ray", "the-dikes" };

        [UnityTest, Category("WorldEdge")]
        public IEnumerator The_world_round_a_man_at_the_edges()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            string dir = $"captures/worldedge/{Name()}";
            Directory.CreateDirectory(dir);
            var report = new List<string>();
            foreach (var id in Scenes)
            {
                var sc = Scenarios.ById(id);
                Root.NewMatch(sc.Plays == Side.Vc ? Side.Vc : Side.Us, MatchLength.Standard, 4, scenario: sc);
                yield return null;
                var st = Root.Driver.State;
                // Someone to stand the view over: the first squad of any side, once one is on the field.
                for (int k = 0; k < 40 && !st.Squads.Any(q => st.Men.Exists(m => m.Alive && m.Squad == q.Id)); k++) Root.Driver.FastForward(30);
                var squad = st.Squads.FirstOrDefault(q => st.Men.Exists(m => m.Alive && m.Squad == q.Id));
                Assert.IsNotNull(squad, $"{id}: nobody on the field to stand the view over");
                Root.Paused = true;
                var eye = Root.CameraRig.Soldier;
                if (eye.On) eye.Leave();
                Assert.IsTrue(eye.Enter(st, squad.Side, squad.Id, 0f), $"{id}: the soldier's view would not go over a squad");
                // Into the soldier's look (SoldierLook eases in with the crane).
                for (float t = 0; t < 2.5f; t += Time.unscaledDeltaTime) yield return null;
                var cam = Root.CameraRig.Camera;
                double near = st.Lanes[0], far = st.Lanes[st.Lanes.Length - 1], mid = 0.5 * (near + far);
                var spots = new (string name, double x, double z)[]
                {
                    ("behind", 0, near + 8), ("beyond", 0, far - 4),
                    ("west", -Tune.HalfLength - 3, mid), ("east", Tune.HalfLength + 3, mid),
                };
                foreach (var (spot, x, z) in spots)
                {
                    var at = Coords.World(x, z, (float)Root.Ground.HeightAt(x, z) + 1.6f);
                    for (int h = 0; h < 8; h++)
                        report.Add(Shot(cam, $"{dir}/{id}_{spot}_{h * 45:000}.png", at, h * 45f, (float)SoldierShot.Lens));
                    if (spot == "behind")
                        for (int h = 0; h < 4; h++)
                            report.Add(Shot(cam, $"{dir}/{id}_{spot}_sights_{h * 90:000}.png", at, h * 90f, SoldierView.SightsLens));
                    yield return null;
                }
                // Out in the country (PLAN §12.137): a man 40 m off the nearest hamlet and 25 m off a paddy field's edge,
                // looking at them, at the hip and down the sights.
                var outer = Root.Outer;
                var places = new List<(string name, double x, double z, double r)>();
                if (outer != null && outer.Hamlets.Count > 0) { var hm = outer.Hamlets.OrderBy(c => c.x * c.x + c.z * c.z).First(); places.Add(("hamlet", hm.x, hm.z, hm.r + 18)); }
                if (outer != null && outer.Paddies.Count > 0) { var pd = outer.Paddies.OrderBy(c => c.x * c.x + c.z * c.z).First(); places.Add(("paddy", pd.x, pd.z, pd.r + 25)); }
                foreach (var (spot, px, pz, off) in places)
                {
                    double len = System.Math.Sqrt(px * px + pz * pz);
                    double sx = px - px / len * off, sz = pz - pz / len * off;
                    var at = Coords.World(sx, sz, (float)outer.HeightAt(sx, sz) + 1.6f);
                    var to = Coords.World(px, pz, 0);
                    float heading = Mathf.Atan2(to.x - at.x, to.z - at.z) * Mathf.Rad2Deg;
                    for (int h = -1; h <= 1; h++)
                        report.Add(Shot(cam, $"{dir}/{id}_{spot}_{h + 1}.png", at, heading + h * 40f, (float)SoldierShot.Lens));
                    report.Add(Shot(cam, $"{dir}/{id}_{spot}_sights.png", at, heading, SoldierView.SightsLens));
                    yield return null;
                }
                eye.Leave();
                Root.Paused = false;
                yield return null;
            }
            File.WriteAllLines($"{dir}/sky_below_horizon.txt", report);
            foreach (var l in report) Debug.Log("[LOV] worldedge " + l);
        }

        // One picture from a point, a heading (degrees, 0 along the world's +z) a degree below level, at a lens; and how
        // much of the picture's lower half is the sky's colour (where the world should be and is not).
        private static string Shot(Camera cam, string path, Vector3 at, float heading, float lens)
        {
            var was = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            cam.transform.SetPositionAndRotation(at, Quaternion.Euler(1f, heading, 0f));
            cam.fieldOfView = lens;
            var rt = new RenderTexture(960, 540, 24);
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prevTarget;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            // The sky's colour: the top row's middle. Below the horizon (the picture's lower 45 %), a pixel within a little
            // of it is the world missing.
            var sky = tex.GetPixel(rt.width / 2, rt.height - 2);
            int n = 0, bare = 0;
            for (int y = 0; y < rt.height * 45 / 100; y += 4)
                for (int x = 0; x < rt.width; x += 4)
                {
                    var c = tex.GetPixel(x, y);
                    n++;
                    if (Mathf.Abs(c.r - sky.r) + Mathf.Abs(c.g - sky.g) + Mathf.Abs(c.b - sky.b) < 0.06f) bare++;
                }
            Object.Destroy(tex);
            rt.Release();
            cam.transform.SetPositionAndRotation(was.position, was.rotation);
            cam.fieldOfView = was.fieldOfView;
            return $"{Path.GetFileName(path)}: {100f * bare / n:F1}% of the lower picture is sky";
        }

        private static string Name()
        {
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-lovWorldEdge");
            return k >= 0 && k + 1 < args.Length ? args[k + 1] : "now";
        }
    }
}
