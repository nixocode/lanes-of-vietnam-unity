using System.Collections;
using System.Collections.Generic;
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
    /// Sneaking and changing lanes as the player meets them (MatchOptions.Hearing and Crossing, PLAN §12.200): a man of his
    /// round behind an enemy squad is told he is unseen, then that they are looking for him, then that he is seen; the lane he
    /// is in is named as he comes into it; X takes his man in the next lane; a grenade by him is marked, and a trap he has seen; he is
    /// told when they look at a stone he has thrown; and on a phone the field is left to the finger that turns him.
    /// What UI.SneakOverlay paints is IMGUI, which a batch run does not draw: its look is for the build in a browser,
    /// `node tools/browser/drive.mjs "&lt;url&gt;/?perf=1&amp;god=1&amp;seed=12&amp;ff=200&amp;soldier=0.001&amp;behind=12"
    /// tools/browser/sneak.json &lt;folder&gt;` (and with grenade.json and stone.json; with `trap=14` in place of `behind=12`, trap.json;
    /// and as on a phone, `TOUCH=844,390 DSF=2` before it and `phone=1` in the address, phone.json).
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Sneak -testResults "$PWD/Logs/sneak.xml"</code>
    /// </summary>
    public class SneakTests
    {
        private static GameRoot Root => GameRoot.Instance;

        private Commander _cmd;
        private SneakOverlay _overlay;

        /// <summary>A rifle squad in the near lane and a machine gun in the next, twelve seconds on; the rifle squad's leader taken, and the match stopped but for what the test steps.</summary>
        private IEnumerator Taken()
        {
            Controls.Forget();
            Controls.Reset();
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-mg", 1, 0));
            Root.Driver.FastForward(240);
            yield return null;
            Root.Paused = true;
            _cmd = Object.FindAnyObjectByType<Commander>();
            var squad = st.Squads.First(q => q.Side == Side.Us && q.Lane == 0 && q.Card == "us-rifle" && Squads.AnyAlive(st, q.Id));
            Assert.IsTrue(_cmd.SelectSquad(squad.Id), "the near lane's squad could not be chosen");
            yield return Press(Controls.Act.Take);
            Assert.IsTrue(Root.CameraRig.Soldier.Controlling, "Tab took nobody");
            Root.Driver.FastForward(1);
            yield return null;
            _overlay = Object.FindAnyObjectByType<SneakOverlay>();
            Assert.IsNotNull(_overlay, "a man is walked and nothing says who has noticed him");
        }

        // (What it says of him: the lane, how far he is heard, how he stands with them, the arcs.)
        private string[] Said() => _overlay.Told.Split('|').Select(s => s.Trim()).ToArray();

        /// <summary>Unseen, then looked for, then seen: each said in its turn, with an arc up for whoever it is.</summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator Run_up_behind_them_and_he_is_told_they_look_for_him_and_then_that_he_is_seen()
        {
            try
            {
                yield return Taken();
                var st = Root.Driver.State;
                var me = st.Men[_cmd.Held];
                Assert.IsTrue(PerfProbe.Behind(st, me.Id, 12), "no enemy squad with room behind it");
                Root.CameraRig.Soldier.Look(180f, 0f);
                double back = -Combat.Advance(st, Side.Us);
                var states = new List<string>();
                int arcs = 0;
                string quiet = null;
                bool heard = false;
                for (int t = 0; t < 160 && me.Alive && !states.Contains("SEEN"); t++)
                {
                    // Still for a third of a second, then at a run toward their backs. (Steered from here, not by the keys: the
                    // match goes on a tick a frame.)
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, t < 7 ? 0 : back, 0, t >= 7, Posture.Standing));
                    Root.Driver.FastForward(1);
                    yield return null;
                    var said = Said();
                    if (t == 5) quiet = said[1];
                    heard |= said[1].StartsWith($"HEARD WITHIN {Tune.NoiseRun:0} M");
                    if (states.Count == 0 || states[states.Count - 1] != said[2]) states.Add(said[2]);
                    arcs = Mathf.Max(arcs, int.Parse(said[3].Replace("arcs ", "")));
                }
                Debug.Log($"[LOV] sneak: {string.Join(", ", states)}; still, {quiet}; running, heard {heard}; arcs {arcs}");
                CollectionAssert.AreEqual(new[] { "UNSEEN", "THEY ARE LOOKING FOR YOU", "SEEN" }, states);
                Assert.AreEqual("SILENT", quiet, "standing still he was heard");
                Assert.IsTrue(heard, "running, he was not told how far off he is heard");
                Assert.Greater(arcs, 0, "nothing round the crosshair said who had noticed him");
            }
            finally { Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        /// <summary>X, and X again: his man in the next lane, and back. And on foot over the bank, the lane said as he comes into it.</summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator X_takes_his_man_in_the_next_lane_and_a_man_walked_over_the_bank_is_told_his_lane()
        {
            try
            {
                yield return Taken();
                var st = Root.Driver.State;
                string near = Hud.LaneName(0, st.Lanes.Length), next = Hud.LaneName(1, st.Lanes.Length);
                int first = _cmd.Held;
                Assert.AreEqual(near, Said()[0]);

                yield return Press(Controls.Act.NextLane);
                Root.Driver.FastForward(1);
                yield return null;
                Assert.AreNotEqual(first, _cmd.Held, "X left him the same man");
                Assert.AreEqual(1, Crossing.Lane(st, st.Men[_cmd.Held]), "X took a man who is not in the next lane");
                Assert.IsTrue(st.Men[_cmd.Held].Held && !st.Men[first].Held, "X: the man in the match is not the man on the screen");
                Assert.AreEqual(next, Said()[0]);

                yield return Press(Controls.Act.NextLane);
                Root.Driver.FastForward(1);
                yield return null;
                Assert.AreEqual(0, Crossing.Lane(st, st.Men[_cmd.Held]), "X again did not go round to the near lane");

                var me = st.Men[_cmd.Held];
                int over = System.Math.Sign(st.Lanes[1] - st.Lanes[0]);
                for (int t = 0; t < 400 && me.Alive && Crossing.Lane(st, me) == 0; t++)
                {
                    // (The walk is the test, not the fight.)
                    foreach (var e in st.Men) if (e.Side == Side.Vc) e.Cooldown = 40;
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, 0, over, false, Posture.Standing));
                    Root.Driver.FastForward(1);
                    yield return null;
                }
                Assert.IsTrue(me.Alive, "he was killed on the way over");
                Assert.AreEqual(1, Crossing.Lane(st, me), "twenty seconds' walk across and he is in the lane he left");
                Assert.IsTrue(st.Events.Any(e => e.Kind == EventKind.LaneCrossed && e.Id == me.Id), "the match did not say he crossed");
                Assert.AreEqual($"{next} · YOUR SQUAD: {near}", Said()[0]);

                // From there X is his squad again: one of the men he left, not himself.
                int walked = me.Id;
                yield return Press(Controls.Act.NextLane);
                Assert.AreNotEqual(walked, _cmd.Held, "X from the next lane took the man he was walking");
            }
            finally { Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        /// <summary>
        /// A grenade by him is marked as soon as one of his men would have noticed it (MatchOptions.Scatter, PLAN §12.203): thrown from
        /// behind him, as it lands and not before; and when it has gone off the mark goes.
        /// </summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator A_grenade_that_comes_down_by_him_is_marked()
        {
            try
            {
                yield return Taken();
                var st = Root.Driver.State;
                var me = st.Men[_cmd.Held];
                Assert.IsTrue(st.Scatter);
                Root.Driver.Match.Issue(Command.God(Side.Us, true));
                var foe = st.Men.First(x => x.Alive && x.Side == Side.Vc);
                foe.X = me.X - me.FaceX * 10; foe.Z = me.Z - me.FaceZ * 10;
                var g = new Grenade { Id = st.GrenadeId++, Side = Side.Vc, Thrower = foe.Id, X = me.X + 2, Z = me.Z, Ticks = Tune.FragFuse };
                st.Grenades.Add(g);
                int from = -1;
                for (int t = 1; t <= Tune.FragFuse; t++)
                {
                    Root.Driver.FastForward(1);
                    yield return null;
                    if (from < 0 && Said().Contains("grenade")) from = t;
                }
                Debug.Log($"[LOV] sneak: a grenade two metres from him, thrown from behind, is marked {from} ticks after it was thrown");
                Assert.GreaterOrEqual(from, Tune.ScatterLands, "marked before he could have heard it land");
                Assert.LessOrEqual(from, Tune.ScatterLands + 2);
                Assert.IsFalse(Said().Contains("grenade"), "it has gone off, and is still marked");
            }
            finally { Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        /// <summary>
        /// A trap he comes on slowly is pointed out once he is near enough to have seen it (MatchOptions.Pointman, PLAN §12.206), by
        /// what it is; and he walks through it.
        /// </summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator A_trap_he_comes_on_slowly_is_marked_and_catches_nobody()
        {
            try
            {
                yield return Taken();
                var st = Root.Driver.State;
                var me = st.Men[_cmd.Held];
                Assert.IsTrue(st.Pointman);
                Root.Driver.Match.Issue(Command.God(Side.Us, true));
                Assert.IsTrue(PerfProbe.Trap(st, me.Id, 14));
                var trap = st.Areas[st.Areas.Count - 1];
                double ahead = Combat.Advance(st, Side.Us), seen = -1;
                for (int t = 0; t < 500 && (me.X - trap.X) * ahead < trap.Radius; t++)
                {
                    // (The way there is the test, not the fight.)
                    foreach (var e in st.Men) if (e.Side == Side.Vc) e.Cooldown = 40;
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, ahead, 0, false, Posture.Crouched));
                    Root.Driver.FastForward(1);
                    yield return null;
                    if (seen < 0 && Said().Contains("trap")) seen = JsMath.Hypot(trap.X - me.X, trap.Z - me.Z);
                }
                Debug.Log($"[LOV] sneak: a {SneakOverlay.TrapName(trap)} fourteen metres ahead of him, bent double, is marked at {seen:F1} m");
                Assert.AreEqual(trap.Radius + Tune.PointSlow, seen, 0.5, "it was not marked when he could see it");
                Assert.Greater((me.X - trap.X) * ahead, 0, "he never got to it");
                Assert.IsFalse(st.Events.Any(e => e.Kind == EventKind.TrapSprung && JsMath.Hypot((e.X ?? 0) - trap.X, (e.Z ?? 0) - trap.Z) < trap.Radius + 1), "it caught somebody");
            }
            finally { Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        /// <summary>T, flat behind them with the crosshair over their heads: they look at where the stone comes down, a mark over each who does, and he is told that they do; and he is unseen till then.</summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator T_throws_a_stone_and_he_is_told_that_they_look_at_it()
        {
            try
            {
                yield return Taken();
                var st = Root.Driver.State;
                var me = st.Men[_cmd.Held];
                Assert.IsTrue(PerfProbe.Behind(st, me.Id, 14), "no enemy squad with room behind it");
                Root.CameraRig.Soldier.Look(180f, 0f);
                var states = new List<string>();
                int fooled = 0;
                for (int t = 0; t < 12 + Tune.StoneFlies + 25 && me.Alive; t++)
                {
                    if (t == 12) yield return Press(Controls.Act.Stone);
                    Root.Driver.Match.Issue(Command.Steer(Side.Us, 0, 0, false, Posture.Prone));
                    Root.Driver.FastForward(1);
                    yield return null;
                    var said = Said();
                    if (states.Count == 0 || states[states.Count - 1] != said[2]) states.Add(said[2]);
                    foreach (string s in said) if (s.StartsWith("fooled ")) fooled = Mathf.Max(fooled, int.Parse(s.Substring(7)));
                }
                Assert.AreEqual(1, st.Events.Count(e => e.Kind == EventKind.StoneThrown), "T threw nothing");
                var down = st.Events.Last(e => e.Kind == EventKind.StoneLands);
                Debug.Log($"[LOV] sneak: a stone from {me.X:F0}, {me.Z:F0} to {down.X:F0}, {down.Z:F0}, {down.Rounds} squads in hearing: {string.Join(", ", states)}; {fooled} men turned to it");
                Assert.AreEqual("UNSEEN", states[0], "flat, fourteen metres behind them, he was noticed before he threw it");
                Assert.Contains("THEY ARE LOOKING AT THE STONE", states);
                Assert.Greater(fooled, 1, "a mark over none of them, or only one");
            }
            finally { Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        /// <summary>
        /// On a phone a finger drawn across the field turns him: the pad keeps no more than the ground its stick and its buttons stand
        /// on. (One box round BACK, at the top left, and the buttons, at the bottom right, was two thirds of the screen: PLAN §12.208.)
        /// And BACK stands neither on the squads' cards nor on the hints.
        /// </summary>
        [UnityTest, Category("Sneak")]
        public IEnumerator On_a_phone_the_field_is_the_fingers_that_turns_him_and_BACK_stands_clear()
        {
            Page.TouchOverride = true;
            Hud.ForcePhone = true;
            try
            {
                yield return Taken();
                yield return null; yield return null;
                var hud = Object.FindAnyObjectByType<Hud>();
                Assert.IsTrue(hud.Phone, "the HUD is not laid out for a phone");
                Rect stick = hud.Pad.StickZone, buttons = hud.Pad.ButtonsZone;
                Debug.Log($"[LOV] sneak: on a phone the stick has {stick}, the buttons {buttons}");
                Assert.Greater(stick.width, 0.05f, "no stick");
                Assert.Greater(buttons.width, 0.05f, "no buttons");
                foreach (var at in new[] { new Vector2(0.5f, 0.5f), new Vector2(0.6f, 0.4f), new Vector2(0.35f, 0.75f), new Vector2(0.55f, 0.85f) })
                    Assert.IsFalse(stick.Contains(at) || buttons.Contains(at), $"a finger at {at} of the screen is the pad's, and does not turn him");
                var ui = hud.GetComponent<UIDocument>().rootVisualElement;
                var back = ui.Q("pad-back").worldBound;
                Assert.Greater(back.width, 1f, "no BACK");
                foreach (VisualElement row in hud.Roster.Rows.Take(hud.Roster.Count))
                    Assert.IsFalse(back.Overlaps(row.worldBound), $"BACK {back} is on a squad's card {row.worldBound}");
                Assert.IsFalse(back.Overlaps(ui.Q("lines").worldBound), $"BACK {back} is on the hints {ui.Q("lines").worldBound}");
            }
            finally { Page.TouchOverride = null; Hud.ForcePhone = null; Controls.PressedForTest.Clear(); Root.Paused = false; }
        }

        private static IEnumerator Press(Controls.Act a)
        {
            Controls.PressedForTest.Add(a);
            yield return null;
            Controls.PressedForTest.Remove(a);
            yield return null;
        }
    }
}
