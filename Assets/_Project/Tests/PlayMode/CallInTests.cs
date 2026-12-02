using System.Collections;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using LanesOfVietnam.View.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// A call-in is watched arriving (PLAN §12.45; the owner, 2026-10-13: "Source the jet
    /// and Huey for stage 4"): the jet comes from behind its own side, is low over the
    /// target as its bombs burst and is gone; the helicopter comes down onto the place
    /// it was called to as the simulation's wait runs out, stands, and leaves; and
    /// while the player waits, the HUD says what is coming and in how many seconds.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory CallIns -testResults "$PWD/Logs/callins.xml"</code>
    /// </summary>
    public class CallInTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private static IEnumerator Ticks(int n)
        {
            Root.Driver.FastForward(n);
            yield return null;
            yield return null;
        }

        [UnityTest, Category("CallIns")]
        public IEnumerator The_jet_is_over_its_target_as_its_bombs_burst()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            Assert.IsNotNull(combat.Jet, "the scene has no jet (tools/blender/aircraft_import.py, then SceneBuilder)");
            Assert.IsNotNull(combat.Aircraft);
            Root.Paused = true;
            var st = Root.Driver.State;
            Assert.IsTrue(st.Inbound, "the game plays with call-ins inbound");
            st.Cp[(int)Side.Us] = 1000;
            // (In the middle of the field, clear of both sides' first squads: since MatchOptions.Strike, a strike at x 20 in
            // the opening seconds wiped out the VC's, and the match was over before the jet was gone.)
            const double x = 0;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-airstrike", 0, x));
            yield return Ticks(2);
            var call = st.Events.Last(e => e.Kind == EventKind.CallIn);
            Assert.AreEqual(Inbound.Jet, call.Rounds);
            var hud = Object.FindAnyObjectByType<Hud>();
            if (CaptureSettings.Active == null)
            {
                Assert.AreEqual(DisplayStyle.Flex, hud.CallTags[0].resolvedStyle.display, "nothing says the call went out");
                StringAssert.StartsWith("AIR STRIKE", hud.CallTags[0].text);
            }

            // Coming: behind its own side of the target, and nearer each time it is looked at.
            yield return Ticks(Tune.JetWait - 30);
            Assert.IsTrue(combat.JetSeen, "a second and a half out, no jet");
            float far = combat.JetAt.position.x;
            Assert.Less(far, (float)x - 60f, "the jet is not coming from behind its own side");
            yield return Ticks(10);
            Assert.Greater(combat.JetAt.position.x, far + 30f, "the jet is not flying");
            // Over it as the bombs burst: within what it flies in half a second, and low.
            yield return Ticks(20 + (int)(CombatView.JetOver * Tune.TickHz));
            Assert.Greater(st.Events.Count(e => e.Kind == EventKind.Shell && e.Id == call.Id), 0, "no bomb has burst");
            Assert.AreEqual((float)x, combat.JetAt.position.x, CombatView.JetSpeed * 0.5f, "the jet is not over its target as its bombs burst");
            float ground = (float)Root.Ground.HeightAt(x, call.Z.Value);
            Assert.Less(combat.JetAt.position.y - ground, CombatView.JetHigh + 2f, "the jet is not low over its target");
            if (CaptureSettings.Active == null) Assert.AreEqual(DisplayStyle.None, hud.CallTags[0].resolvedStyle.display, "the call is in and the HUD still counts it");
            // And gone.
            yield return Ticks(12 * Tune.TickHz);
            Assert.IsFalse(combat.JetSeen, "twelve seconds on, the jet is still drawn");
        }

        /// <summary>
        /// The SMOKE card, played as the player plays it (armed on the HUD, placed by the Deployer): a screen in the
        /// simulation where it was placed, and smoke drawn there. The owner, 2026-10-14: "the one on the HUD, next to
        /// airstrike, does not work and hasn't for a while".
        /// </summary>
        [UnityTest, Category("CallIns")]
        public IEnumerator The_smoke_card_puts_a_screen_where_it_is_placed()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            var deployer = Object.FindAnyObjectByType<Deployer>();
            Root.Paused = true;
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            var card = Deck.Find(Side.Us, "us-smoke");
            Assert.IsNull(Deck.Blocked(st, Side.Us, card), "the smoke card cannot be played");
            Assert.IsTrue(deployer.Arm(card), "the smoke card cannot be picked up");
            const double x = 0;
            Assert.IsTrue(deployer.Place(1, x), "the smoke card was not placed");
            yield return Ticks(2);
            var screen = st.Areas.FirstOrDefault(a => a.Kind == AreaKind.Smoke && a.Side == Side.Us);
            Assert.IsNotNull(screen, "no screen in the simulation");
            Assert.AreEqual(x, screen.X, 0.5);
            Assert.AreEqual(Tune.Lanes[1], screen.Z, 0.01);
            Root.CameraRig.Focus((float)x, instant: true);
            int before = combat.Puffs;
            yield return Ticks(Tune.SmokeWait + 10);
            Assert.AreEqual(0, screen.Wait, "the screen never landed");
            Debug.Log($"[LOV] smoke card: puffs {before} before, {combat.Puffs} after; screen at {screen.X:F1},{screen.Z:F1} radius {screen.Radius} ticks {screen.Ticks}");
            Assert.Greater(combat.Puffs, before + 8, "the screen is in the simulation and no smoke is drawn for it");
        }

        /// <summary>
        /// The radio man (the owner, 2026-10-14, yes to the clip and the set): one man of each US squad carries a
        /// PRC-77 on his back, and when his side calls, the radio man nearest where it is called to puts the handset
        /// to his ear for a few seconds, his legs and his rifle hand doing what they were.
        /// </summary>
        [UnityTest, Category("CallIns")]
        public IEnumerator The_radio_man_nearest_a_call_puts_the_handset_to_his_ear()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var army = Root.ArmyView;
            Root.Paused = true;
            yield return Ticks(40);
            var st = Root.Driver.State;
            var rto = st.Men.FirstOrDefault(m => m.Alive && ArmyView.RadioMan(st, m));
            Assert.IsNotNull(rto, "no US squad has a radio man");
            var f = army.FigureOf(rto.Id);
            Assert.IsTrue(f.WearsRadio, "the radio man carries no set");
            var set = f.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "radio");
            Assert.IsTrue(set.enabled && set.gameObject.activeInHierarchy, "the set is not drawn");
            var chest = f.Chest.position;
            Debug.Log($"[LOV] radio man {rto.Id}: chest {chest}, set {set.bounds.center} ({set.bounds.size}), facing {f.transform.forward}");
            // (The set's own middle: its bounds take in the metre of antenna above it.)
            var middle = set.transform.position;
            Assert.Less(Vector3.Distance(middle, chest), 0.4f, "the set is not on his back");
            Assert.Less(Vector3.Dot(middle - chest, f.transform.forward), -0.05f, "the set is in front of him, not on his back");
            Assert.IsFalse(st.Men.Any(m => m.Side == Side.Vc && army.FigureOf(m.Id) != null && army.FigureOf(m.Id).WearsRadio), "a VC man carries a PRC-77");

            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-smoke", rto.Z > 0 ? 0 : 1, rto.X + 15));
            yield return Ticks(12);
            Assert.AreEqual(rto.Id, army.Talking, "the radio man nearest the call is not the one on the radio");
            Assert.Greater(f.OnTheRadio, 0.5f, "his handset is not up");
            var handset = f.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "handset");
            Assert.IsTrue(handset.gameObject.activeInHierarchy, "the handset is not in his hand");
            Assert.Less(Vector3.Distance(handset.bounds.center, f.Head.position), 0.35f, "the handset is not at his head");
            yield return Ticks((int)(ArmyView.CallSeconds * Tune.TickHz) + 20);
            Assert.Less(f.OnTheRadio, 0.5f, "he is still on the radio long after the call went out");
        }

        /// <summary>
        /// The mortar emplaced (MatchOptions.Emplace): set up, its tube stands on its baseplate and bipod on the ground
        /// before its man, pointed at the enemy's end, and is no longer in his hands; its bombs leave that tube; when he
        /// has packed it up and moved, it is in his hands again.
        /// </summary>
        [UnityTest, Category("CallIns")]
        public IEnumerator A_mortar_set_up_stands_on_the_ground_and_fires_from_there()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var army = Root.ArmyView;
            Assert.IsNotNull(army.MortarSet, "the scene has no mortar set up (tools/blender/mortar_mesh.py, then SceneBuilder)");
            Root.Paused = true;
            var st = Root.Driver.State;
            Assert.IsTrue(st.Emplace, "the game plays with the mortar emplaced");
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-mortar", 0, 0));
            Man crew = null;
            for (int i = 0; i < 3000 && crew == null; i++)
            {
                Root.Driver.FastForward(1);
                crew = st.Men.FirstOrDefault(m => m.Alive && m.Side == Side.Us && m.Weapon == Weapon.Mortar && m.Rest >= Tune.EmplaceTicks + 5);
            }
            Assert.IsNotNull(crew, "no mortar was ever set up");
            yield return null; yield return null;
            var set = army.SetOf(crew.Id);
            Assert.IsNotNull(set, "the mortar is set up and not drawn on the ground");
            var f = army.FigureOf(crew.Id);
            Assert.IsFalse(f.Rifle.enabled, "the tube is set up and still in his hands");
            Assert.Less(Vector3.Distance(set.position, f.transform.position), 1.2f, "the set-up tube is not by its man");
            Assert.Greater((set.position.x - f.transform.position.x) * (float)Combat.Advance(st, Side.Us), 0f, "the tube stands behind him, not toward the enemy");
            Assert.IsTrue(army.TryMuzzle(crew.Id, out var muzzle));
            Assert.Less(Vector3.Distance(muzzle, set.TransformPoint(army.MortarMuzzle)), 1e-3f, "its bombs do not leave the tube on the ground");
            Assert.Greater(muzzle.y - set.position.y, 0.5f, "the muzzle is not up the tube");
        }

        [UnityTest, Category("CallIns")]
        public IEnumerator The_helicopter_sets_down_where_it_was_called_and_leaves()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            Assert.IsNotNull(combat.Huey, "the scene has no helicopter");
            Assert.IsNotNull(combat.Rotor, "the helicopter's rotor is not a mesh of its own");
            Root.Paused = true;
            var st = Root.Driver.State;
            st.Shootdown = false;           // (this one is not to be brought down: the next test's)
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-medevac", 0, -30));
            yield return Ticks(2);
            var call = st.Events.Last(e => e.Kind == EventKind.CallIn);
            Assert.AreEqual(Inbound.Dustoff, call.Rounds);
            float lx = (float)call.X.Value;
            float ground = (float)Root.Ground.HeightAt(call.X.Value, call.Z.Value);

            yield return Ticks(Tune.DustoffWait / 2);
            Assert.IsTrue(combat.HueySeen, "half way in, no helicopter");
            // Its crew aboard and seated, and nobody hurt yet (the owner, 2026-10-15: "Chopper comes in with someone
            // already injured just chilling on the side").
            Assert.AreEqual(2, combat.Pilots.Count(), "no pilots");
            foreach (var p in combat.Pilots) Assert.AreEqual(SoldierFigure.Held.Seated, p.Holding, "a pilot is not sitting");
            Assert.AreEqual(SoldierFigure.Held.Seated, combat.Medic.Holding, "the medic is not sitting in his door");
            Assert.IsFalse(combat.WoundedAboard, "it came in with a wounded man aboard");
            float high = combat.HueyAt.position.y - ground;
            Assert.Greater(high, 4f, "half way in it is already down");
            Assert.Less(combat.HueyAt.position.x, lx - 10f, "it is not coming from behind its own side");
            var rotor = combat.HueyAt.GetChild(0);
            var turned = rotor.localRotation;
            yield return Ticks(1);
            Assert.Greater(Quaternion.Angle(turned, rotor.localRotation), 5f, "its rotor is not turning");

            // Down, where it was called to, as the wait runs out.
            yield return Ticks(Tune.DustoffWait / 2 + (int)(CombatView.DustoffDown * Tune.TickHz / 2));
            // On its skids, on the ground they stand on. This used to read that its pivot sat at the height of the one
            // point it was called to, within 5 cm — which is the very thing that buried it: it is twelve metres long,
            // it sets down level, and the ground under it is not (§12.46 no. 46, CombatView.SetDown). What is asked
            // now is what a player sees: no skid in the ground, and at least one of them on it.
            float Clear(Vector3 skid)
            {
                var f = combat.HueyAt.TransformPoint(skid);
                return f.y - (float)Root.Ground.HeightAt(f.x, Coords.SimZ(f.z));
            }
            foreach (var k in CombatView.Skids)
                Assert.GreaterOrEqual(Clear(k), -0.05f, "a skid is in the ground where it set down");
            Assert.LessOrEqual(CombatView.Skids.Min(Clear), 0.15f, "it is not standing on anything: every skid is clear of the ground");
            Assert.Less(combat.HueyAt.position.y - ground, 2f, "it is hanging in the air over the place it was called to");
            Assert.AreEqual(lx, combat.HueyAt.position.x, 0.05f, "it did not set down where it was called to");
            Assert.IsFalse(st.Areas.Any(a => a.Kind == AreaKind.Relief), "the simulation's medevac is not in");
            // Down: its medic out by his door, and a wounded man lifted in; back in his door before it lifts.
            Assert.AreEqual(SoldierFigure.Held.None, combat.Medic.Holding, "down, the medic did not get out");
            Assert.Less(combat.Medic.transform.position.y - ground, 0.2f, "the medic is not on the ground");
            Assert.IsTrue(combat.WoundedAboard, "down, nobody hurt was lifted in");
            yield return Ticks((int)((CombatView.DustoffDown / 2 - 1f) * Tune.TickHz));
            Assert.AreEqual(SoldierFigure.Held.Seated, combat.Medic.Holding, "the medic is not back in his door as it lifts");
            Assert.IsTrue(combat.WoundedAboard);
            yield return Ticks(Tune.TickHz);
            // Up and away, back the way it came.
            yield return Ticks((int)((CombatView.DustoffAway - 1f) * Tune.TickHz));
            Assert.IsTrue(combat.HueySeen);
            Assert.Greater(combat.HueyAt.position.y - ground, 15f, "it has not lifted");
            Assert.Less(combat.HueyAt.position.x, lx - 40f, "it is not going back the way it came");
            yield return Ticks(3 * Tune.TickHz);
            Assert.IsFalse(combat.HueySeen, "it is gone and still drawn");
        }

        /// <summary>
        /// Brought down (MatchOptions.Shootdown; PLAN §12.53): hit three seconds out, it goes down spinning, and where its
        /// event says it strikes, a burnt wreck lies on its side, burning.
        /// </summary>
        [UnityTest, Category("CallIns")]
        public IEnumerator A_helicopter_brought_down_spins_down_and_lies_where_it_struck()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            Root.Paused = true;
            var st = Root.Driver.State;
            Assert.IsTrue(st.Shootdown, "the game plays with the rule");
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-medevac", 0, -30));
            yield return Ticks(2);
            var area = st.Areas.Last(a => a.Kind == AreaKind.Relief);
            yield return Ticks(area.Wait - Tune.ShootdownAt - 1);
            // (It falls: one that limps home is the next test's, MatchOptions.Airframe, §12.76.)
            Assert.IsTrue(Shootdown.Force(st, area, limp: false), "nobody to bring it down");
            var shot = st.Events.Last(e => e.Kind == EventKind.ShotDown);

            // Hit, and going down: spinning.
            yield return Ticks((int)((CombatView.RocketFlight + 1f) * Tune.TickHz));
            Assert.IsTrue(combat.HueySeen, "hit, it is not drawn going down");
            var was = combat.HueyAt.rotation;
            yield return Ticks(2);
            Assert.Greater(Quaternion.Angle(was, combat.HueyAt.rotation), 10f, "it is not spinning");

            // Down: a wreck where it struck, and the helicopter no more.
            yield return Ticks((int)shot.Amount.Value + Tune.TickHz);
            Assert.IsFalse(combat.HueySeen, "it struck and is still flying");
            Assert.AreEqual(1, combat.Wrecks, "no wreck");
            var wreck = combat.transform.Find("wreck huey");
            Assert.IsNotNull(wreck, "no wreck drawn");
            Assert.IsTrue(wreck.gameObject.activeSelf);
            var at = Coords.World(shot.X.Value, shot.Z.Value, 0f);
            Assert.Less(new Vector2(wreck.position.x - at.x, wreck.position.z - at.z).magnitude, 1f, "it lies away from where it struck");
            Assert.Greater(Vector3.Angle(wreck.up, Vector3.up), 50f, "it is not on its side");
        }

        /// <summary>
        /// Hit and limping home (MatchOptions.Airframe; PLAN §12.76): it is drawn hit, turns about and goes back the way
        /// it came, up and smoking, sets down nowhere, leaves no wreck, and is gone.
        /// </summary>
        [UnityTest, Category("CallIns")]
        public IEnumerator A_helicopter_hit_limps_home_and_is_gone()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var combat = Object.FindAnyObjectByType<CombatView>();
            Root.Paused = true;
            var st = Root.Driver.State;
            Assert.IsTrue(st.Airframe, "the game plays with the rule");
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-medevac", 0, -30));
            yield return Ticks(2);
            var area = st.Areas.Last(a => a.Kind == AreaKind.Relief);
            yield return Ticks(area.Wait - Tune.ShootdownAt - 1);
            Assert.IsTrue(Shootdown.Force(st, area, limp: true), "nobody to hit it");
            var limp = st.Events.Last(e => e.Kind == EventKind.LimpHome);
            float lx = Coords.World(area.X, area.Z, 0f).x;
            float dir = Coords.World(area.X + Combat.Advance(st, Side.Us), area.Z, 0f).x - lx;

            // Hit: drawn, and shaken.
            yield return Ticks((int)((CombatView.RocketFlight + 0.5f) * Tune.TickHz));
            Assert.IsTrue(combat.HueySeen, "hit, it is not drawn");
            float hitX = combat.HueyAt.position.x;

            // Going home: back the way it came, and further back as it goes.
            yield return Ticks(3 * Tune.TickHz);
            Assert.IsTrue(combat.HueySeen, "it is not drawn going home");
            Assert.Less((combat.HueyAt.position.x - hitX) * Mathf.Sign(dir), -5f, "it is not going back the way it came");
            Assert.IsFalse(combat.WoundedAboard, "it set down and took the wounded aboard");

            // Gone, and no wreck.
            yield return Ticks((int)limp.Amount.Value + (int)(CombatView.LimpLinger * Tune.TickHz) + Tune.TickHz);
            Assert.IsFalse(combat.HueySeen, "it is gone and still drawn");
            Assert.AreEqual(0, combat.Wrecks, "it limped home and left a wreck");
            Assert.IsFalse(st.Areas.Any(a => a.Id == area.Id), "the call is still on its way");
        }
    }
}
