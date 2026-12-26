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
    /// How a walked man holds his gun (the owner, 2026-12-08: "fix the gun holding issue for us side when in gta perspective
    /// mode"; PLAN §12.130). A man of each kind taken as U takes him, the soldier's view over him, on his feet, on a knee and
    /// flat, from the hip and down the sights; each drawn close from his front-left and from his right, and the soldier's
    /// view itself, into captures/gunhold/&lt;name&gt;/. And measured: both his hands on the gun, wherever he holds it.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testFilter GunHold -testResults "$PWD/Logs/gunhold.xml" -lovGunHold before</code>
    /// </summary>
    public class GunHoldTests
    {
        private static GameRoot Root => GameRoot.Instance;

        /// <summary>How far a hand may be off the gun's grip it belongs on, metres (a palm's width).</summary>
        public const float HandOff = 0.07f;
        /// <summary>How far the gun may point off where he aims, degrees across (twice it up and down, the ground's rise).</summary>
        public const float AimOff = 8f;

        [UnityTest, Category("GunHold")]
        public IEnumerator A_walked_man_has_both_hands_on_his_gun_us() => Sheet(Side.Us, new[] { "us-rifle", "us-mg", "us-sniper" });

        [UnityTest, Category("GunHold")]
        public IEnumerator A_walked_man_has_both_hands_on_his_gun_vc() => Sheet(Side.Vc, new[] { "vc-squad" });

        /// <summary>As the player takes him: U through the Commander, the crosshair the Commander's own, nothing sent by the test.</summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator A_man_taken_with_U_holds_his_gun_on_the_crosshair()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            var cmd = Object.FindAnyObjectByType<Commander>();
            var squad = st.Squads.First(q => q.Side == Side.Us && q.Card == "us-rifle" && st.Men.Exists(m => m.Alive && m.Squad == q.Id));
            cmd.SelectSquad(squad.Id);
            Assert.IsTrue(cmd.ToggleControl(), "U took nobody");
            var eye = Root.CameraRig.Soldier;
            for (float t = 0; t < 2f; t += Time.deltaTime) yield return null;
            var mm = st.Men[eye.Man];
            var f = Root.ArmyView.FigureOf(eye.Man);
            var aimAt = Coords.World(mm.AimX, mm.AimZ, (float)Root.Ground.HeightAt(mm.AimX, mm.AimZ) + 1f);
            var bore = f.Bore; var to = aimAt - f.Rifle.transform.position;
            float yawOff = Vector3.SignedAngle(Vector3.ProjectOnPlane(to, Vector3.up), Vector3.ProjectOnPlane(bore, Vector3.up), Vector3.up);
            float pitch = Mathf.Asin(Mathf.Clamp(bore.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            var camFlat = Vector3.ProjectOnPlane(Root.CameraRig.Camera.transform.forward, Vector3.up);
            float camOff = Vector3.SignedAngle(camFlat, Vector3.ProjectOnPlane(bore, Vector3.up), Vector3.up);
            string line = $"man {mm.Id} held {mm.Held} posture {mm.Posture} sights {mm.Sights} aim at {mm.AimX:F1},{mm.AimZ:F1} (he is at {mm.X:F1},{mm.Z:F1}): the gun {yawOff:F0} deg off the aim, {camOff:F0} off the camera, {pitch:F0} up";
            Debug.Log("[LOV] gunhold U " + line);
            Directory.CreateDirectory($"captures/gunhold/{Name()}");
            Shoot(Root.CameraRig.Camera, $"captures/gunhold/{Name()}/u_view.png");
            Assert.Less(Mathf.Abs(camOff), 12f, line);
            Assert.Less(Mathf.Abs(pitch), 16f, line);
        }

        /// <summary>
        /// The right button raises the sights (PLAN §12.131): a rifleman's to his eye, a sniper's scope; held, they are up while
        /// it is down; with the settings' AIM: TOGGLE, a press raises them and the next lowers them. The lens narrows with them,
        /// and the man himself goes onto his sights in the match.
        /// </summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator The_right_button_raises_the_sights_held_and_toggled()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-sniper", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            var cmd = Object.FindAnyObjectByType<Commander>();
            var eye = Root.CameraRig.Soldier;
            bool toggleWas = Root.Settings.AimToggle;
            var failed = new List<string>();
            try
            {
                foreach (var card in new[] { "us-rifle", "us-sniper" })
                {
                    var squad = st.Squads.First(q => q.Side == Side.Us && q.Card == card && st.Men.Exists(m => m.Alive && m.Squad == q.Id));
                    if (eye.On && eye.Controlling) cmd.ToggleControl();
                    for (float t = 0; t < 0.3f; t += Time.deltaTime) yield return null;
                    cmd.SelectSquad(squad.Id);
                    Assert.IsTrue(cmd.ToggleControl(), $"{card}: U took nobody");
                    var want = Possess.Scoped(st, st.Men[eye.Man]) ? Sight.Scope : Sight.Sights;
                    foreach (bool toggle in new[] { false, true })
                    {
                        Root.Settings.AimToggle = toggle;
                        Commander.RightButtonForTest = false;
                        for (float t = 0; t < 0.5f; t += Time.deltaTime) yield return null;
                        float hipLens = Root.CameraRig.Camera.fieldOfView;
                        string how = $"{card} {(toggle ? "toggled" : "held")}";
                        if (eye.Aim != Sight.Hip) failed.Add($"{how}: up before the button ({eye.Aim})");
                        // Pressed and held a moment.
                        Commander.RightButtonForTest = true;
                        for (float t = 0; t < 0.6f; t += Time.deltaTime) yield return null;
                        var man = st.Men[eye.Man];
                        float upLens = Root.CameraRig.Camera.fieldOfView;
                        Debug.Log($"[LOV] gunhold sights {how}: eye {eye.Aim}, man {man.Sights}, lens {hipLens:F1} to {upLens:F1}");
                        if (eye.Aim < want) failed.Add($"{how}: the button down, the eye at {eye.Aim}, not {want}");
                        if (man.Sights == Sight.Hip) failed.Add($"{how}: the button down, the man still at the hip in the match");
                        if (upLens > hipLens * 0.9f) failed.Add($"{how}: the lens {hipLens:F1} to {upLens:F1}, not narrowed");
                        // Let go: held, down again; toggled, still up until the next press.
                        Commander.RightButtonForTest = false;
                        for (float t = 0; t < 0.4f; t += Time.deltaTime) yield return null;
                        if (!toggle && eye.Aim != Sight.Hip) failed.Add($"{how}: let go, still {eye.Aim}");
                        if (toggle && eye.Aim < want) failed.Add($"{how}: let go, down already ({eye.Aim})");
                        if (toggle)
                        {
                            Commander.RightButtonForTest = true;
                            for (float t = 0; t < 0.2f; t += Time.deltaTime) yield return null;
                            Commander.RightButtonForTest = false;
                            for (float t = 0; t < 0.4f; t += Time.deltaTime) yield return null;
                            if (eye.Aim != Sight.Hip) failed.Add($"{how}: pressed again, still {eye.Aim}");
                        }
                    }
                }
            }
            finally
            {
                Commander.RightButtonForTest = null;
                Root.Settings.AimToggle = toggleWas;
            }
            Assert.IsEmpty(failed, string.Join("\n", failed));
        }

        /// <summary>
        /// For a trackpad (PLAN §12.192), with AIM: HOLD: a tap of the right button leaves the sights up, the next press lowers
        /// them, and a press held longer than a tap drops them when it is let go. And a tap of the trigger one frame long fires
        /// one round, no more.
        /// </summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator A_tap_keeps_the_sights_up_and_a_tapped_trigger_fires_one_round()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            var cmd = Object.FindAnyObjectByType<Commander>();
            var eye = Root.CameraRig.Soldier;
            bool toggleWas = Root.Settings.AimToggle;
            var failed = new List<string>();
            IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
            try
            {
                Root.Settings.AimToggle = false;
                Commander.RightButtonForTest = Commander.LeftButtonForTest = false;
                var squad = st.Squads.First(q => q.Side == Side.Us && q.Card == "us-rifle" && st.Men.Exists(m => m.Alive && m.Squad == q.Id));
                cmd.SelectSquad(squad.Id);
                Assert.IsTrue(cmd.ToggleControl(), "U took nobody");
                yield return Wait(0.5f);
                Commander.RightButtonForTest = true; yield return Wait(0.1f);
                Commander.RightButtonForTest = false; yield return Wait(1f);
                if (eye.Aim != Sight.Sights) failed.Add($"tapped, a second after: {eye.Aim}");
                // The trigger, with the sights up as the tap left them: each tap a frame long, half a second apart.
                for (int k = 0; k < 5; k++)
                {
                    int had = st.Men[eye.Man].Rounds;
                    Commander.LeftButtonForTest = true; yield return null;
                    Commander.LeftButtonForTest = false; yield return Wait(0.6f);
                    int gone = had - st.Men[eye.Man].Rounds;
                    Debug.Log($"[LOV] gunhold tap {k}: {gone} rounds, {st.Men[eye.Man].Rounds} left");
                    if (gone != 1) failed.Add($"trigger tap {k}: {gone} rounds");
                }
                Commander.RightButtonForTest = true; yield return Wait(0.1f);
                Commander.RightButtonForTest = false; yield return Wait(0.5f);
                if (eye.Aim != Sight.Hip) failed.Add($"tapped again: {eye.Aim}");
                Commander.RightButtonForTest = true; yield return Wait(0.8f);
                if (eye.Aim != Sight.Sights) failed.Add($"held: {eye.Aim}");
                Commander.RightButtonForTest = false; yield return Wait(0.5f);
                if (eye.Aim != Sight.Hip) failed.Add($"held and let go: {eye.Aim}");
            }
            finally
            {
                Commander.RightButtonForTest = Commander.LeftButtonForTest = null;
                Root.Settings.AimToggle = toggleWas;
            }
            Assert.IsEmpty(failed, string.Join("\n", failed));
        }

        /// <summary>
        /// The front hand of every man in a fight, not only the one walked (the owner's picture of 2026-12-22, a crouched radioman
        /// whose left hand was open beside his rifle; PLAN §12.174). Half a minute of a match, looked at five times a second: each
        /// man with a gun in his hands who is doing nothing else with them (a reload, a throw, a flinch, the radio's handset, a
        /// hand on the lip he climbs over), his left palm on its fore-end.
        /// </summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator Men_in_a_fight_have_their_front_hand_on_the_gun()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            foreach (var id in new[] { "us-rifle", "us-mg", "us-rifle" }) { st.Cp[(int)Side.Us] = 1000; Root.Driver.Match.Issue(Command.Buy(Side.Us, id, 0, 0)); }
            Root.Driver.FastForward(600);
            var reach = typeof(SoldierFigure).GetField("_reach", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(reach, "SoldierFigure has no _reach");
            int looks = 0, off = 0; float worst = 0f; string at = "";
            for (float t = 0; t < 30f; t += 0.2f)
            {
                yield return new WaitForSeconds(0.2f);
                foreach (var m in st.Men)
                {
                    var f = m.Alive ? Root.ArmyView.FigureOf(m.Id) : null;
                    if (f == null || f.Rifle == null || !f.Rifle.enabled || f.HandL == null || f.ClimbAt >= 0f || (float)reach.GetValue(f) < 0.99f) continue;
                    looks++;
                    float by = f.HandsOffGun().left;
                    if (by > HandOff) off++;
                    if (by > worst) { worst = by; at = $"man {m.Id} ({f.Carrying}, {m.Posture}) at tick {st.Tick}"; }
                }
            }
            string line = $"{looks} looks, {off} with the front hand off by more than {HandOff * 100:F0} cm, the worst {worst * 100:F0} cm, {at}";
            Debug.Log("[LOV] fronthand " + line);
            Assert.Greater(looks, 500, line);
            // (One in two hundred for a frame's change of clip.)
            Assert.LessOrEqual(off, looks / 200, line);
        }

        /// <summary>
        /// No man's rifle stock through the sleeve of the arm that holds it (the owner, 2026-12-25: "look at the arm its clipping";
        /// PLAN §12.181): half a minute of a match, each man's stock against his right arm before his elbow is swung clear
        /// and after, in the same frames; and each American body close from its right, with it off and on.
        /// </summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator Men_in_a_fight_have_their_stock_out_of_their_sleeve()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            foreach (var id in new[] { "us-rifle", "us-mg", "us-rifle" }) { st.Cp[(int)Side.Us] = 1000; Root.Driver.Match.Issue(Command.Buy(Side.Us, id, 0, 0)); }
            Root.Driver.FastForward(600);
            int looks = 0, was = 0, now = 0; double sumWas = 0, sumNow = 0; float worstWas = 0, worst = 0; string at = "";
            var shot = new HashSet<string>(); var byPosture = new int[6];
            string dir = $"captures/gunhold/{Name()}";
            Directory.CreateDirectory(dir);
            for (float t = 0; t < 30f; t += 0.2f)
            {
                yield return new WaitForSeconds(0.2f);
                foreach (var m in st.Men)
                {
                    var f = m.Alive ? Root.ArmyView.FigureOf(m.Id) : null;
                    if (f == null || f.Rifle == null || !f.Rifle.enabled || f.HandR == null || f.ClimbAt >= 0f || f.Rifle.transform.parent == f.transform) continue;
                    looks++;
                    float before = f.StockWas, after = f.StockInArm();
                    if (before > StockIn) { was++; sumWas += before; }
                    if (after > StockIn) { now++; sumNow += after; byPosture[(m.Posture == Posture.Prone ? 0 : m.Posture == Posture.Crouched ? 1 : 2) * 2 + (Squads.IsMoving(m) ? 1 : 0)]++; }
                    worstWas = Mathf.Max(worstWas, before);
                    if (after > worst) { worst = after; at = $"man {m.Id} ({f.Carrying}, {m.Posture}) at tick {st.Tick}"; }
                    string body = f.name + "_" + (f.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault()?.sharedMesh?.name ?? "");
                    if (m.Side != Side.Us || m.Posture == Posture.Prone || before < 0.03f || shot.Count >= 6 || !shot.Add(body)) continue;
                    Root.Paused = true;
                    foreach (bool on in new[] { false, true })
                    {
                        SoldierFigure.ClearOfArmOn = on;
                        yield return null; yield return null;
                        var mid = f.LowerArmR.position;
                        Close($"{dir}/stock{shot.Count}_{(on ? "after" : "before")}.png", mid + f.transform.right * 1.0f - f.transform.forward * 0.35f + Vector3.up * 0.35f, mid);
                    }
                    Debug.Log($"[LOV] stock picture {shot.Count}: {body}, man {m.Id}, {before * 100:F1} cm in");
                    Root.Paused = false;
                }
            }
            string line = $"{looks} looks; the stock in the sleeve by over {StockIn * 100:F0} cm: before {was} (mean {100 * sumWas / Mathf.Max(1, was):F1} cm, worst {worstWas * 100:F1}), "
                          + $"after {now} (mean {100 * sumNow / Mathf.Max(1, now):F1} cm, worst {worst * 100:F1}, {at}; lying still {byPosture[0]}, crawling {byPosture[1]}, kneeling {byPosture[2]}, going low {byPosture[3]}, standing {byPosture[4]}, walking {byPosture[5]})";
            Debug.Log("[LOV] stock " + line);
            Assert.Greater(looks, 500, line);
            Assert.LessOrEqual(now, looks / 50, line);
        }

        /// <summary>
        /// The owner's own picture (2026-12-25, "STILL HAVE THIS CLIPPING ISSUE", Docs/shots/sleeve-radio-man-2026-12-25.png; PLAN
        /// §12.191): the radio man taken, on a knee, on his feet and walking, from the hip and down the sights, seen from behind on his right as
        /// the soldier's view sees him. Measured on what is drawn: the points of his gun's own mesh behind the grip that are
        /// inside his sleeve's own skin, with nothing done about it and with it done.
        /// </summary>
        [UnityTest, Category("GunHold")]
        public IEnumerator The_radio_mans_stock_is_out_of_his_sleeve_from_behind()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            string dir = $"captures/gunhold/{Name()}";
            Directory.CreateDirectory(dir);
            var eye = Root.CameraRig.Soldier;
            var report = new List<string>(); int bad = 0, seen = 0; float sees = 0f;
            foreach (var man in st.Men.Where(m => m.Alive && m.Side == Side.Us && (ArmyView.RadioMan(st, m) || m.Leader)).OrderByDescending(m => ArmyView.RadioMan(st, m)).Take(3).ToList())
            {
                if (!man.Alive) continue;     // (the fight goes on round them)
                if (eye.On && eye.Controlling) { Root.Driver.Match.Issue(Command.Release(Side.Us)); eye.SetControlling(false); }
                Assert.IsTrue(eye.EnterMan(st, Side.Us, man.Id), "the soldier's view would not go over him");
                Root.Driver.Match.Issue(Command.Take(Side.Us, man.Id));
                eye.SetControlling(true);
                Root.Driver.FastForward(2);
                foreach (var (stance, sights, walk) in new[] { (Posture.Crouched, Sight.Hip, 0), (Posture.Crouched, Sight.Sights, 0), (Posture.Standing, Sight.Hip, 0), (Posture.Standing, Sight.Sights, 0), (Posture.Standing, Sight.Hip, 1), (Posture.Crouched, Sight.Hip, 1), (Posture.Prone, Sight.Sights, 0) })
                {
                    double ahead = !Root.WorldMap.UsEast ? 30 : -30;
                    var row = new float[2];
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, walk * System.Math.Sign(ahead), 0, false, stance));
                    Root.Driver.Match.Issue(Command.Aim(Side.Us, st.Men[man.Id].X + ahead, st.Men[man.Id].Z + 3, sights, false));
                    Root.Driver.FastForward(3);
                    Root.Paused = false;
                    for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
                    Root.Paused = true;
                    var f = Root.ArmyView.FigureOf(man.Id);
                    string what = $"radio{(ArmyView.RadioMan(st, man) ? "" : "no")}{man.Id}_{stance}_{sights}{(walk > 0 ? "_walk" : "")}".ToLowerInvariant();
                    foreach (bool on in new[] { false, true })
                    {
                        SoldierFigure.ClearOfArmOn = on;
                        for (int k = 0; k < 4; k++) yield return null;
                        var at = f.Chest.position;
                        var from = at - f.transform.forward * 1.25f + f.transform.right * 0.95f + Vector3.up * 0.65f;
                        if (stance == Posture.Prone) from = at - f.transform.forward * 0.3f + f.transform.right * 1.0f + Vector3.up * 0.9f;
                        row[on ? 1 : 0] = InSleeve(f);
                        Close($"{dir}/{what}_{(on ? "after" : "before")}.png", from, at);
                    }
                    var hands = f.HandsOffGun();
                    seen++; if (row[1] > 0.03f) bad++;
                    // (The picture he sent: with nothing done, this must see the stock in the sleeve, or it proves nothing.)
                    if (stance == Posture.Crouched && sights == Sight.Hip && walk == 0) sees = Mathf.Max(sees, row[0]);
                    report.Add($"{what} ({f.Carrying}): {row[0]:P0} of the stock in the sleeve before, {row[1]:P0} after; by the capsules {f.StockWas * 100:F1} and {f.StockInArm() * 100:F1} cm; hands off the gun {hands.right * 100:F0} and {hands.left * 100:F0} cm");
                }
            }
            string line = string.Join("\n[LOV] radio ", report);
            Debug.Log("[LOV] radio " + line);
            Assert.Greater(seen, 6, line);
            Assert.Greater(sees, 0.03f, "the test does not see the owner's fault: " + line);
            Assert.AreEqual(0, bad, line);
        }

        /// <summary>
        /// What share of the points of his gun behind its grip is more than half a centimetre inside his right sleeve, as both are
        /// drawn. The top two fifths of his upper arm are his shoulder, where the butt belongs: lying down and aiming, every point
        /// that was in was in there.
        /// </summary>
        private static float InSleeve(SoldierFigure f)
        {
            var skin = f.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh != null).OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
            Assert.IsNotNull(skin, f.name + " is not drawn by a skinned mesh of his own: too far from the lens?");
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var P = baked.vertices.Select(p => skin.transform.TransformPoint(p)).ToArray();
            var N = baked.normals.Select(p => skin.transform.TransformDirection(p)).ToArray();
            Object.Destroy(baked);
            Vector3 shoulder = f.LowerArmR.parent.position, elbow = f.LowerArmR.position, hand = f.HandR.position;
            Vector3 a0 = Vector3.Lerp(shoulder, elbow, 0.4f), b1 = Vector3.Lerp(elbow, hand, 0.75f);
            float s = f.transform.lossyScale.y;
            float Off(Vector3 p, Vector3 a, Vector3 b) => (a + (b - a) * Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude) - p).magnitude;
            var sleeve = Enumerable.Range(0, P.Length).Where(i => Mathf.Min(Off(P[i], a0, elbow), Off(P[i], elbow, b1)) < 0.085f * s).ToArray();
            var gun = new List<Vector3>();
            using (var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(f.Rifle.GetComponent<MeshFilter>().sharedMesh))
            {
                var v = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                data[0].GetVertices(v);
                Vector3 u = f.Muzzle.localPosition.normalized; float back = Vector3.Dot(f.RifleGripR, u) - 0.06f;
                foreach (var p in v) if (Vector3.Dot(p, u) < back) gun.Add(f.Rifle.transform.TransformPoint(p));
                v.Dispose();
            }
            int inside = 0;
            foreach (var p in gun)
            {
                if (Mathf.Min(Off(p, a0, elbow), Off(p, elbow, b1)) > 0.085f * s) continue;
                if (Vector3.Dot(p - a0, elbow - shoulder) < 0f && Off(p, a0, elbow) < Off(p, elbow, b1)) continue;     // (in his shoulder)
                int best = -1; float near = float.MaxValue;
                foreach (int i in sleeve) { float d = (P[i] - p).sqrMagnitude; if (d < near) { near = d; best = i; } }
                if (best >= 0 && Vector3.Dot(P[best] - p, N[best]) > 0.005f * s) inside++;
            }
            return gun.Count == 0 ? 0f : inside / (float)gun.Count;
        }

        /// <summary>A stock this far into a sleeve shows through it, metres.</summary>
        private const float StockIn = 0.02f;

        private static string Name()
        {
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-lovGunHold");
            return k >= 0 && k + 1 < args.Length ? args[k + 1] : "now";
        }

        private IEnumerator Sheet(Side side, string[] cards)
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy(side, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)side] = 1000;
            foreach (var id in cards) Root.Driver.Match.Issue(Command.Buy(side, id, 0, 0));
            Root.Paused = true;
            Root.Driver.FastForward(240);
            yield return null;
            string dir = $"captures/gunhold/{Name()}";
            Directory.CreateDirectory(dir);
            var eye = Root.CameraRig.Soldier;
            var army = Root.ArmyView;
            var failed = new List<string>();
            var report = new List<string>();
            foreach (var card in cards)
            {
                var squad = st.Squads.FirstOrDefault(q => q.Side == side && q.Card == card && st.Men.Exists(m => m.Alive && m.Squad == q.Id));
                if (squad == null) { failed.Add($"{card}: no squad on the field"); continue; }
                // The man with the squad's own gun (the gunner, the sniper), else its first.
                var men = st.Men.Where(m => m.Alive && m.Squad == squad.Id).ToList();
                var man = men.FirstOrDefault(m => m.Weapon == Weapon.M60 || m.Weapon == Weapon.Sniper) ?? men[0];
                if (eye.On && eye.Controlling) { Root.Driver.Match.Issue(Command.Release(side)); eye.SetControlling(false); }
                Assert.IsTrue(eye.Enter(st, side, squad.Id, (float)man.X), "the soldier's view would not go over the squad");
                for (int k = 0; k < men.Count && eye.Man != man.Id; k++) eye.Step(1);
                Root.Driver.Match.Issue(Command.Take(side, man.Id));
                eye.SetControlling(true);
                Root.Driver.FastForward(2);
                Assert.IsTrue(st.Men[man.Id].Held, $"{card}: man {man.Id} was not taken");
                foreach (var stance in new[] { Posture.Standing, Posture.Crouched, Posture.Prone })
                    foreach (var sights in new[] { Sight.Hip, Sight.Sights })
                    {
                        // Aimed ahead, up the lane toward the enemy, a little to the side.
                        double ahead = side == Side.Us == !Root.WorldMap.UsEast ? 30 : -30;
                        Root.Driver.Match.Issue(Command.Steer(side, 0, 0, false, stance));
                        Root.Driver.Match.Issue(Command.Aim(side, st.Men[man.Id].X + ahead, st.Men[man.Id].Z + 3, sights, false));
                        Root.Driver.FastForward(3);
                        // Into the pose on the match's own time: a second and a half of frames, the clock running.
                        Root.Paused = false;
                        for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
                        Root.Paused = true;
                        yield return null;
                        var f = army.FigureOf(man.Id);
                        string what = $"{card}_{stance.ToString().ToLowerInvariant()}_{(sights == Sight.Hip ? "hip" : "sights")}";
                        Shoot(Root.CameraRig.Camera, $"{dir}/{what}_view.png");
                        var body = f.transform.position + Vector3.up * (stance == Posture.Prone ? 0.3f : stance == Posture.Crouched ? 0.8f : 1.2f) * (f.transform.lossyScale.y / 1f);
                        var fwd = f.transform.forward; var right = f.transform.right;
                        Close($"{dir}/{what}_front.png", body + (fwd - right).normalized * 1.8f + Vector3.up * 0.2f, body);
                        Close($"{dir}/{what}_right.png", body + right * 1.6f + Vector3.up * 0.1f, body);
                        // Both hands on the gun: the firing hand at its grip, the other at its fore-end.
                        if (f.Rifle != null && f.Rifle.enabled)
                        {
                            var (offR, offL) = f.HandsOffGun();
                            var mm = st.Men[man.Id];
                            var aimAt = Coords.World(mm.AimX, mm.AimZ, (float)Root.Ground.HeightAt(mm.AimX, mm.AimZ) + 1f);
                            var bore = f.Bore; var to = aimAt - f.Rifle.transform.position;
                            float yawOff = Vector3.SignedAngle(Vector3.ProjectOnPlane(to, Vector3.up), Vector3.ProjectOnPlane(bore, Vector3.up), Vector3.up);
                            float bodyOff = Vector3.SignedAngle(Vector3.ProjectOnPlane(to, Vector3.up), Vector3.ProjectOnPlane(f.transform.forward, Vector3.up), Vector3.up);
                            float pitch = Mathf.Asin(Mathf.Clamp(bore.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                            report.Add($"{what}: man {man.Id} ({st.Men[man.Id].Weapon}), sim posture {st.Men[man.Id].Posture}, sights {st.Men[man.Id].Sights}: right hand {offR * 100:F1} cm off the grip, left {offL * 100:F1} cm off the fore-end; the gun {yawOff:F0} deg off the aim across, {pitch:F0} up; the figure {bodyOff:F0} deg off it; eye on man {eye.Man}");
                            // And the gun where he aims, from the hip as down the sights: the crosshair is always up.
                            if (Mathf.Abs(yawOff) > AimOff || Mathf.Abs(pitch) > 2f * AimOff) failed.Add($"{what}: the gun {yawOff:F0} deg off the aim across and {pitch:F0} up");
                            if (offR > HandOff || offL > HandOff) failed.Add($"{what}: right hand {offR * 100:F1} cm, left {offL * 100:F1} cm off the gun");
                        }
                    }
            }
            File.WriteAllLines($"{dir}/hands_{side.ToString().ToLowerInvariant()}.txt", report);
            foreach (var l in report) Debug.Log("[LOV] gunhold " + l);
            Root.Paused = false;
            Assert.IsEmpty(failed, string.Join("\n", failed));
        }

        private static void Close(string path, Vector3 from, Vector3 at)
        {
            var go = new GameObject("gunhold camera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            Shoot(cam, path);
            Object.Destroy(go);
        }

        private static void Shoot(Camera cam, string path)
        {
            var rt = new RenderTexture(960, 720, 24);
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
    }
}
