using System.Collections;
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
    /// The control map (PLAN §12.132): one table of keys, which every reader asks. No key means two things in one mode; Tab
    /// takes the selected squad's leader and Tab gives him back, the battle view with him; Escape walking a man opens the
    /// menu and he is still the player's after it; a key a player changes never takes another action's.
    /// </summary>
    public class ControlsTests
    {
        private static GameRoot Root => GameRoot.Instance;

        [Test, Category("Controls")]
        public void No_key_means_two_things_in_one_mode()
        {
            Controls.Forget();
            Controls.Reset();
            Assert.IsEmpty(Controls.Duplicates(), string.Join("\n", Controls.Duplicates()));
            // Every action of the table has a key or says what of the mouse it is.
            foreach (var b in Controls.Table)
                Assert.IsTrue(b.Mouse != null || b.Defaults.Length > 0, $"{b.Act} has no key");
            // Tab is the take, in both modes; G the grenade walking a man and the lever commanding.
            Assert.AreEqual(KeyCode.Tab, Controls.KeysOf(Controls.Act.Take)[0]);
            Assert.AreEqual(Controls.Mode.Both, Controls.Of(Controls.Act.Take).Mode);
            Assert.AreEqual(KeyCode.G, Controls.KeysOf(Controls.Act.Grenade)[0]);
            Assert.AreEqual(KeyCode.RightBracket, Controls.KeysOf(Controls.Act.NextSquad)[0]);
        }

        /// <summary>
        /// The Mac's layout (the owner, 2026-12-11): F looks closer in both modes, the glasses commanding and his sights walking
        /// a man; Control is no key of the soldier's (a Mac's Control and click is a right click); a phone's button is a press.
        /// </summary>
        [Test, Category("Controls")]
        public void F_looks_closer_and_control_is_not_a_soldiers_key()
        {
            Controls.Forget();
            Controls.Reset();
            Assert.AreEqual(KeyCode.F, Controls.KeysOf(Controls.Act.Glasses)[0]);
            Assert.AreEqual(KeyCode.F, Controls.KeysOf(Controls.Act.Sights)[0]);
            Assert.AreEqual(Controls.Mode.Command, Controls.Of(Controls.Act.Glasses).Mode);
            Assert.AreEqual(Controls.Mode.Soldier, Controls.Of(Controls.Act.Sights).Mode);
            foreach (var b in Controls.Table)
                if (b.Mode != Controls.Mode.Command)
                    Assert.IsFalse(b.Defaults.Contains(KeyCode.LeftControl) || b.Defaults.Contains(KeyCode.RightControl), $"{b.Act} on Control");
            Controls.ModeForTest = Controls.Mode.Soldier;
            try
            {
                Controls.Tap(Controls.Act.Reload);
                Assert.IsTrue(Controls.Down(Controls.Act.Reload), "the phone's RELOAD was not a press");
                Assert.IsTrue(Controls.Down(Controls.Act.Reload), "a second reader in the same frame missed the press");
                Controls.HeldByTouch.Add(Controls.Act.Sprint);
                Assert.IsTrue(Controls.Held(Controls.Act.Sprint));
            }
            finally { Controls.HeldByTouch.Clear(); Controls.ModeForTest = null; }
        }

        [Test, Category("Controls")]
        public void A_changed_key_never_takes_another_actions()
        {
            Controls.Forget();
            Controls.Reset();
            try
            {
                // W walks the man: reloading may not have it. Y is a call-in's, but only while commanding: reloading may.
                Assert.IsNotNull(Controls.Clash(Controls.Act.Reload, KeyCode.W), "W given to reload as well as to walking ahead");
                Assert.IsNull(Controls.Clash(Controls.Act.Reload, KeyCode.Y), "Y refused for reload, though the call-in it is is commanding's alone");
                // Tab is in both modes: nothing of either may have it.
                Assert.IsNotNull(Controls.Clash(Controls.Act.Follow, KeyCode.Tab));
                Assert.IsNotNull(Controls.Clash(Controls.Act.Crouch, KeyCode.Tab));
                Controls.Set(Controls.Act.Reload, new[] { KeyCode.Y });
                Assert.AreEqual(KeyCode.Y, Controls.KeysOf(Controls.Act.Reload)[0]);
                Assert.IsEmpty(Controls.Duplicates(), string.Join("\n", Controls.Duplicates()));
                Assert.AreEqual("Y", Controls.Short(Controls.Act.Reload));
                Assert.IsTrue(Controls.HintLine(Controls.Mode.Soldier).Contains("Y RELOAD"), Controls.HintLine(Controls.Mode.Soldier));
            }
            finally { Controls.Reset(); }
            Assert.AreEqual(KeyCode.R, Controls.KeysOf(Controls.Act.Reload)[0], "reset did not give R back");
        }

        /// <summary>Tab in, Escape to the menu and back, still walking him; Tab out, to the battle view.</summary>
        [UnityTest, Category("Controls")]
        public IEnumerator Tab_round_trips_and_escape_never_leaves_the_soldier()
        {
            Controls.Forget();
            Controls.Reset();
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            var cmd = Object.FindAnyObjectByType<Commander>();
            var screens = Object.FindAnyObjectByType<Screens>();
            var eye = Root.CameraRig.Soldier;
            var squad = st.Squads.First(q => q.Side == Side.Us && q.Card == "us-rifle" && st.Men.Exists(m => m.Alive && m.Squad == q.Id));
            cmd.SelectSquad(squad.Id);
            try
            {
                Assert.AreEqual(Controls.Mode.Command, Controls.Now);
                yield return Press(Controls.Act.Take);
                Assert.IsTrue(eye.On && eye.Controlling, "Tab did not take the leader");
                int man = eye.Man;
                Root.Driver.FastForward(2);
                Assert.IsTrue(st.Men[man].Held, "Tab: the man was not taken in the match");
                Assert.AreEqual(Controls.Mode.Soldier, Controls.Now);
                // Walking him, the cards' keys are his: C is a knee, not the third unit.
                Assert.IsFalse(Controls.Live(Controls.Act.Unit3));
                Assert.IsTrue(Controls.Live(Controls.Act.Crouch));

                yield return Press(Controls.Act.Menu);
                Assert.AreEqual(FlowState.Paused, screens.State, "Escape walking a man did not open the menu");
                Assert.IsTrue(eye.On && eye.Controlling, "Escape left the soldier");
                Assert.IsTrue(st.Men[man].Held, "Escape gave the man back");
                screens.Resume();
                yield return null;
                Assert.AreEqual(FlowState.Playing, screens.State);
                Assert.IsTrue(eye.Controlling && eye.Man == man && st.Men[man].Held, "the menu put away, the man was not his");

                yield return Press(Controls.Act.Take);
                Assert.IsFalse(eye.Controlling, "Tab again did not give him back");
                Assert.IsFalse(eye.On, "Tab again left the camera over his shoulder, not the battle view");
                Root.Driver.FastForward(2);
                Assert.IsFalse(st.Men[man].Held, "Tab again: the man still taken in the match");
                Assert.AreEqual(Controls.Mode.Command, Controls.Now);

                // And in again: the round trip is the same each time.
                yield return Press(Controls.Act.Take);
                Assert.IsTrue(eye.Controlling, "a second Tab in took nobody");
                Root.Driver.FastForward(2);
                yield return Press(Controls.Act.Take);
                Assert.IsFalse(eye.On || eye.Controlling, "a second Tab out did not come back");
            }
            finally { Controls.PressedForTest.Clear(); }
        }

        /// <summary>
        /// A double click on a man of ours takes that man, not his squad's leader (the owner, 2026-12-08: "just click on a
        /// soldier and that would go for him"); one click only selects his squad; and a double click on another man while
        /// walking one is not possible (the left button is his trigger), so Tab gives him back first.
        /// </summary>
        [UnityTest, Category("Controls")]
        public IEnumerator A_double_click_on_a_man_takes_him()
        {
            Controls.Forget();
            Controls.Reset();
            yield return UIAuditInterfaceTests.LoadAndDeploy(Side.Us, seed: 4);
            var st = Root.Driver.State;
            st.Cp[(int)Side.Us] = 1000;
            Root.Driver.Match.Issue(Command.Buy(Side.Us, "us-rifle", 0, 0));
            Root.Driver.FastForward(240);
            yield return null;
            var cmd = Object.FindAnyObjectByType<Commander>();
            var eye = Root.CameraRig.Soldier;
            var squad = st.Squads.First(q => q.Side == Side.Us && q.Card == "us-rifle" && st.Men.Count(m => m.Alive && m.Squad == q.Id) >= 2);
            // A man of the squad who is not the one Tab would take.
            int leader = SoldierShot.Choose(st, Side.Us, squad.Id, -1, Root.CameraRig.X);
            var man = st.Men.First(m => m.Alive && m.Squad == squad.Id && m.Id != leader);
            yield return null;
            var p = Root.CameraRig.Camera.WorldToScreenPoint(cmd.ChestOf(man.Id));
            var at = new Vector2(p.x, p.y);
            Assert.AreEqual(man.Id, cmd.ManAt(at), "the man is not the one under the click");

            cmd.ClickAt(at);
            Assert.IsFalse(eye.On || eye.Controlling, "one click took a man");
            cmd.ClickAt(at);
            Assert.IsTrue(eye.On && eye.Controlling, "a double click took nobody");
            Assert.AreEqual(man.Id, eye.Man, "a double click took another man than the one clicked");
            Root.Driver.FastForward(2);
            Assert.IsTrue(st.Men[man.Id].Held, "the man clicked was not taken in the match");
            Assert.AreEqual(Controls.Mode.Soldier, Controls.Now);

            yield return Press(Controls.Act.Take);
            Assert.IsFalse(eye.On || eye.Controlling, "Tab did not give the clicked man back");
            Root.Driver.FastForward(2);
            Assert.IsFalse(st.Men[man.Id].Held);

            // Two clicks too far apart in time are two selections.
            cmd.ClickAt(at);
            yield return new WaitForSecondsRealtime(Commander.DoubleClickSecs + 0.1f);
            p = Root.CameraRig.Camera.WorldToScreenPoint(cmd.ChestOf(man.Id));
            cmd.ClickAt(new Vector2(p.x, p.y));
            Assert.IsFalse(eye.Controlling, "two slow clicks took a man");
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
