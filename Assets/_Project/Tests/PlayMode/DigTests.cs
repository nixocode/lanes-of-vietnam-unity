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
    /// Works seen (PLAN §12.180): a trench dug in a battle by the squads that are there, the ground going down as they dig,
    /// and the belts, wire and stakes, laid and cut. Pictures into captures/dig/.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testFilter DigTests -testResults "$PWD/Logs/dig.xml"</code>
    /// </summary>
    public class DigTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private static void Shoot(double x, double z, string name, float back = 7f, float up = 4.2f)
        {
            var cam = Root.CameraRig.Camera;
            var at = Coords.World(x, z, (float)Root.Ground.HeightAt(x, z));
            var from = Coords.World(x - 2.5, z + back, 0);
            from.y = at.y + up;
            var (wasAt, wasTurn, wasFov) = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.fieldOfView = 50;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory("captures/dig");
            File.WriteAllBytes($"captures/dig/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release();
            cam.transform.SetPositionAndRotation(wasAt, wasTurn); cam.fieldOfView = wasFov;
        }

        private static void Fight(Side player, params Work[] built)
        {
            var o = Scenarios.TheWire.Options(3, player, Difficulty.Veteran);
            o.Built = built.ToList();
            Root.NewMatch(player, MatchLength.Standard, 3, scenario: Scenarios.TheWire, given: o);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator A_trench_goes_down_as_it_is_dug()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            Fight(Side.Us);
            yield return null;
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            var was = new Dictionary<DigWork, double>();
            var orders = new List<DigWork>();
            for (int t = 0; t < 40 && orders.Count < 1; t++)
            {
                Root.Driver.FastForward(20);
                foreach (var sq in st.Squads.Where(s => s.Side == Side.Us).ToList())
                {
                    var d = Digging.Offer(st, sq, out _);
                    if (d == null || d.Kind != WorkKind.Trench || st.Digs.Contains(d) || orders.Any(o => o.Lane == d.Lane)) continue;
                    Root.Driver.Match.Issue(Command.DigIn(Side.Us, sq.Id));
                    orders.Add(d);
                    was[d] = Root.Ground.HeightAt(d.X, d.Z);
                    Shoot(d.X, d.Z, $"lane{d.Lane}-0-before");
                }
                yield return null;
            }
            Assert.IsNotEmpty(orders, "no squad could dig");
            Root.Driver.FastForward(1);
            var work = st.Digs.First();
            Debug.Log($"[LOV] dig: {st.Digs.Count} begun: {string.Join("; ", st.Digs.Select(d => $"lane {d.Lane} x {d.X:F1} length {d.Length:F1} over {d.Cover}"))}");
            double before = was.First().Value;
            yield return null;
            var digs = st.Digs.ToList();
            double last = before; float worst = 0;
            foreach (int part in new[] { 1, 2, 3, 4 })
            {
                for (int k = 0; k < 400 && st.Digs.Contains(work) && work.Done < Digging.Whole(work.Kind) * part / 4; k++)
                {
                    // (The digging is the test, not the fight.)
                    foreach (var m in st.Men) { if (m.Side == Side.Vc) m.Cooldown = 40; else m.Pin = 0; }
                    Root.Driver.FastForward(5);
                    float t0 = Time.realtimeSinceStartup;
                    yield return null;
                    worst = Mathf.Max(worst, Time.realtimeSinceStartup - t0);
                }
                yield return null;
                double now = Root.Ground.HeightAt(work.X, work.Z);
                Debug.Log($"[LOV] dig: {part}/4, done {work.Done} of {Digging.Whole(work.Kind)}, the ground at its middle {now - before:F2} m");
                Assert.LessOrEqual(now, last + 1e-6, "the ground came up again");
                last = now;
                foreach (var d in digs) Shoot(d.X, d.Z, $"lane{d.Lane}-{part}");
            }
            Assert.IsFalse(st.Digs.Contains(work), "never finished");
            Assert.Less(last, before - 0.3, "no trench in the ground");
            Assert.IsTrue(Root.Digs.Changed);
            Debug.Log($"[LOV] dig: the longest frame while digging {worst * 1000:F0} ms (in the editor, five ticks to a frame)");
            foreach (var m in st.Men.Where(m => m.Alive && m.Side == Side.Us)) m.Pin = 0;

            // A new match has the ground as it was.
            Fight(Side.Us);
            yield return null;
            Assert.AreEqual(before, Root.Ground.HeightAt(work.X, work.Z), 1e-6, "the last match's trench is still there");
            Shoot(work.X, work.Z, "new-match");
        }

        /// <summary>The build menu: each thing held where it can go, marked and see-through, ordered, seen going up, and gone from the hand's drawing when it is there.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator What_is_built_is_shown_before_it_is_and_as_it_goes_up()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            Fight(Side.Us);
            yield return null;
            var st = Root.Driver.State;
            var build = Object.FindAnyObjectByType<Deployer>().Build;
            for (int t = 0; t < 40 && !st.Squads.Any(s => s.Side == Side.Us && s.AnchorX * Combat.Advance(st, Side.Us) > -45); t++) Root.Driver.FastForward(20);
            foreach (var kind in Building.ForUs)
            {
                st.Cp[(int)Side.Us] = 200;
                build.Choose(kind);
                Assert.IsTrue(build.InHand, $"{kind} is not in hand");
                BuildSite good = default, bad = default; bool any = false, none = false;
                for (int lane = 0; lane < st.Lanes.Length; lane++)
                    for (double x = -50; x <= 50; x++)
                    {
                        var p = Building.Place(st, Side.Us, kind, lane, x);
                        if (p.Why == null && !any && Building.Crew(st, Side.Us, p, -1, out _) >= 0) { good = p; any = true; }
                        if (p.Why != null && !none) { bad = p; none = true; }
                    }
                Assert.IsTrue(any && none, $"{kind}: nowhere it can go, or nowhere it cannot");
                build.At(bad.Lane, bad.X); yield return null; build.At(bad.Lane, bad.X);
                Assert.IsFalse(build.Ready);
                build.At(good.Lane, good.X);
                for (float s0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - s0 < 1f;) { build.At(good.Lane, good.X); yield return null; }
                Assert.IsTrue(build.Marked, "the lanes are not marked");
                Assert.IsNotNull(build.transform.Find($"ghost {kind}"), $"{kind}: no model of it");
                build.At(good.Lane, good.X); Assert.IsTrue(build.Ready, kind.ToString());
                Shoot(good.X, good.Z, $"build-{kind}-0-held", 10f, 6f);
                Assert.IsTrue(build.Place());
                Root.Driver.FastForward(1);
                var d = st.Digs.Last();
                bool half = false; float worst = 0;
                for (int k = 0; k < 900 && st.Digs.Contains(d); k++)
                {
                    foreach (var m in st.Men) { if (m.Side == Side.Vc) m.Cooldown = 40; else m.Pin = 0; }
                    Root.Driver.FastForward(2);
                    float t0 = Time.realtimeSinceStartup;
                    yield return null;
                    worst = Mathf.Max(worst, Time.realtimeSinceStartup - t0);
                    if (!half && d.Done * 2 >= Digging.Whole(kind)) { half = true; Shoot(good.X, good.Z, $"build-{kind}-1-half", 10f, 6f); }
                }
                var who = st.Squads[d.Squad];
                Assert.IsFalse(st.Digs.Contains(d), $"{kind}: never finished: {d.Done} of {Digging.Whole(kind)} at x {d.X:F1} lane {d.Lane}, squad {who.Id} {who.Card} at {who.AnchorX:F1} lane {who.Lane} order {who.Order}, told {who.PlayerOrder}, its job {who.Job == d}, {st.Men.Count(m => m.Alive && m.Squad == who.Id)} men at {string.Join(" ", st.Men.Where(m => m.Alive && m.Squad == who.Id).Select(m => $"{m.X:F1}/{m.Z:F1}/{m.Posture}/{m.Pin:F1}"))}, over {st.Over}, tick {st.Tick}");
                yield return null; yield return null;
                Shoot(good.X, good.Z, $"build-{kind}-2-done", 10f, 6f);
                Debug.Log($"[LOV] build: {kind} at {good.X:F1} in lane {good.Lane}, longest frame {worst * 1000:F0} ms");
                build.Close(); yield return null; yield return null;
                Assert.IsNull(build.transform.Find($"ghost {kind}"), $"{kind}: its model is still there");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Wire_and_stakes_are_there_until_they_are_open()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            Work At(Side side, WorkKind k, int lane) => CampaignWorks.Laid(Scenarios.TheWire.Map, null, side, k, 99).First(w => w.Lane == lane);
            var laid = new[]
            {
                At(Side.Us, WorkKind.Wire, 0), At(Side.Us, WorkKind.Wire, 1),
                At(Side.Us, WorkKind.Wire, 2), At(Side.Vc, WorkKind.Punji, 0),
                At(Side.Vc, WorkKind.Punji, 1),
            };
            Fight(Side.Us, laid);
            yield return null; yield return null;
            var st = Root.Driver.State;
            Assert.AreEqual(5, st.Belts.Count);
            int Seen(int i) => Root.Belts.transform.Find($"belt {i}").GetComponentsInChildren<Renderer>().Count(r => r.enabled);
            for (int i = 0; i < 5; i++) Debug.Log($"[LOV] belt {i}: {st.Belts[i].Kind}, {Seen(i)} pieces shown");
            Assert.AreEqual(6, Seen(0), "the wire's coils");
            Assert.AreEqual(0, Seen(3), "the enemy's stakes are seen");
            for (int i = 0; i < 5; i++) if (i < 3) Shoot(st.Belts[i].X, st.Belts[i].Z, $"wire{i}");
            Belts.Burst(st, st.Belts[0].X, st.Belts[0].Z, 1, Side.Vc);
            st.Belts[3].Worn = 1; st.Belts[4].Worn = 1;
            yield return null; yield return null;
            Assert.AreEqual(4, Seen(0), "a way through it");
            Assert.Greater(Seen(3), 0, "stakes trodden on and not seen");
            Shoot(st.Belts[0].X, st.Belts[0].Z, "wire0-cut");
            Shoot(st.Belts[3].X, st.Belts[3].Z, "stakes3", 4f, 2.2f);
            Shoot(st.Belts[4].X, st.Belts[4].Z, "stakes4", 4f, 2.2f);
        }
    }
}
