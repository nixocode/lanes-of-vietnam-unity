using System.Collections;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// The shot (PLAN §12.42; the owner, 2026-10-12: "the actual shots being fired
    /// need some work"): every round of a burst is a flash at the muzzle, a kick
    /// into the shoulder and a case out of the port, at the rate the weapon
    /// fires; every round is seen going; and smoke too faint to see is not drawn.
    ///
    /// <code>tools/unity.sh -runTests -testPlatform PlayMode -testCategory Shots -testResults "$PWD/Logs/shots.xml"</code>
    /// </summary>
    public class ShotTests
    {
        private static GameRoot Root => GameRoot.Instance;

        [Test, Category("Shots")]
        public void Each_weapon_fires_at_its_own_rate()
        {
            // Rounds a minute, from the seconds between two rounds.
            float Rate(Weapon w, Side s, int rounds = 1) => 60f / CombatView.RoundGap(w, s, rounds);
            Assert.AreEqual(550f, Rate(Weapon.M60, Side.Us), 1f);
            Assert.AreEqual(650f, Rate(Weapon.Rpd, Side.Vc), 1f);
            Assert.AreEqual(600f, Rate(Weapon.Ak, Side.Vc), 1f);
            Assert.AreEqual(900f, Rate(Weapon.Smg, Side.Vc), 1f, "a PPSh");
            Assert.AreEqual(450f, Rate(Weapon.Smg, Side.Us), 1f, "an M3");
            // A burst of the usual length is fired at the gun's own rate, and is over before the next one.
            foreach (var w in new[] { Weapon.M60, Weapon.Rpd, Weapon.Smg })
                foreach (var s in new[] { Side.Us, Side.Vc })
                {
                    var load = Ammo.Of(w);
                    Assert.AreEqual(Rate(w, s), Rate(w, s, load.Burst), 0.01f, $"{w}: a burst of {load.Burst} is not at the gun's rate");
                    Assert.LessOrEqual(CombatView.RoundGap(w, s, load.Burst) * load.Burst, load.Gap * (float)Tune.Dt + 1e-4f, $"{w}: a burst runs into the next");
                    Assert.LessOrEqual(CombatView.RoundGap(w, s, load.LongBurst) * load.LongBurst, load.LongGap * (float)Tune.Dt + 1e-4f, $"{w}: a long burst runs into the next");
                }
        }

        /// <summary>
        /// QUALITY: AUTO (the owner, 2026-10-14: friends' frames "dropped to very low"; "add the automatic detail, but
        /// also have manual settings"): frames slower than 45 a second for a second and a half take it a step down;
        /// frames at a 60 Hz screen's pace for six seconds take it a step up, but not back onto a step that proved too
        /// much in the last half minute; a hitch is not the pace; it never goes below its last step.
        /// </summary>
        [Test, Category("Shots")]
        public void Auto_quality_steps_down_when_frames_are_slow_and_back_up_when_they_are_not()
        {
            AutoQuality.ScreenHz = 60;
            AutoQuality.Reset();
            float t = 0f;
            void Run(float ms, float seconds) { for (float s = 0; s < seconds; s += ms / 1000f) { t += ms / 1000f; AutoQuality.Feed(ms, t); } }
            Run(16.7f, 10f);
            Assert.AreEqual(AutoQuality.Top, AutoQuality.Level, "it stepped down at 60 frames a second");
            Run(30f, 2.5f);
            Assert.AreEqual(1, AutoQuality.Level, "30 ms frames did not take it down a step");
            AutoQuality.Feed(500f, t += 0.5f);
            Assert.AreEqual(1, AutoQuality.Level, "a single hitch moved it");
            Run(16.7f, 10f);
            Assert.AreEqual(1, AutoQuality.Level, "it went back up onto the step that was too much within half a minute");
            Run(16.7f, 30f);
            Assert.AreEqual(AutoQuality.Top, AutoQuality.Level, "smooth for long enough, it never went back up");
            Run(60f, 60f);
            Assert.AreEqual(AutoQuality.Levels.Length - 1, AutoQuality.Level, "at 16 frames a second it did not go to its last step");
            Assert.AreEqual(0.5f, AutoQuality.Scale, 1e-6f);
            AutoQuality.Reset();
            GameSettings.Apply(Detail.High);
        }

        /// <summary>
        /// AUTO on a 120 Hz screen (PLAN §12.142, the owner: "the max fps possible while keeping graphics sharp"): frames
        /// at the screen's pace move nothing; frames too slow for it give up what is not seen (the shadows' reach, far
        /// plants, smoke) but never the resolution, which goes only when frames are too slow for a 60 Hz screen; and the
        /// resolution comes back at a 60 Hz screen's pace, before the rest comes back at the screen's.
        /// </summary>
        [Test, Category("Shots")]
        public void Auto_quality_aims_at_the_screens_rate_and_gives_up_the_resolution_last()
        {
            AutoQuality.ScreenHz = 120;
            AutoQuality.Reset();
            float t = 0f;
            void Run(float ms, float seconds) { for (float s = 0; s < seconds; s += ms / 1000f) { t += ms / 1000f; AutoQuality.Feed(ms, t); } }
            int sharpest = 0;
            for (int k = 1; k < AutoQuality.Levels.Length && AutoQuality.Levels[k].Scale >= 1f; k++) sharpest = k;
            Assert.Greater(sharpest, 0, "no step gives anything up at the full resolution");
            Run(8.3f, 10f);
            Assert.AreEqual(AutoQuality.Top, AutoQuality.Level, "it stepped down at 120 frames a second");
            Run(13f, 30f);
            Assert.AreEqual(sharpest, AutoQuality.Level, "13 ms frames on a 120 Hz screen did not give up all it can at the full resolution, or gave the resolution up");
            Assert.AreEqual(1f, AutoQuality.Scale, "the resolution went for frames a 60 Hz screen would show at its pace");
            Run(30f, 3f);
            Assert.Less(AutoQuality.Scale, 1f, "30 ms frames did not take the resolution down");
            Run(13f, 40f);   // (not back onto the step that proved too much for half a minute)
            Assert.AreEqual(sharpest, AutoQuality.Level, "13 ms frames did not give the resolution back");
            Run(8.3f, 120f);
            Assert.AreEqual(AutoQuality.Top, AutoQuality.Level, "at the screen's pace it never came all the way back");
            AutoQuality.ScreenHz = 60;
            AutoQuality.Reset();
            GameSettings.Apply(Detail.High);
        }

        /// <summary>
        /// AUTO does not go up and down for ever (PLAN, "Flicker", 2026-12-25): on a 120 Hz screen where the top step is too
        /// slow and the one below it quick, it went back up every half minute and came down again, and every time the plants'
        /// edges and the shadows changed. Now each failure doubles the wait, and after three it stays below.
        /// </summary>
        [Test, Category("Shots")]
        public void Auto_quality_stops_trying_a_step_that_keeps_failing()
        {
            AutoQuality.ScreenHz = 120;
            AutoQuality.Reset();
            float t = 0f;
            int ups = 0, last = AutoQuality.Level;
            // 13.4 ms on the top step, 8 ms on any other: ten minutes of it.
            for (float s = 0; s < 600f; )
            {
                float ms = AutoQuality.Level == AutoQuality.Top ? 13.4f : 8f;
                s += ms / 1000f; t += ms / 1000f;
                AutoQuality.Feed(ms, t);
                if (AutoQuality.Level < last) ups++;
                last = AutoQuality.Level;
            }
            Assert.AreEqual(AutoQuality.Tries - 1, ups, "it went back up onto a step that kept proving too much");
            Assert.AreEqual(1, AutoQuality.Level);
            Assert.AreEqual(30f, AutoQuality.WaitAfter(1));
            Assert.AreEqual(60f, AutoQuality.WaitAfter(2));
            Assert.IsTrue(float.IsPositiveInfinity(AutoQuality.WaitAfter(AutoQuality.Tries)));
            AutoQuality.ScreenHz = 60;
            AutoQuality.Reset();
            GameSettings.Apply(Detail.High);
        }

        /// <summary>
        /// AUTO under a 30 Hz limit (PLAN §12.167): Chrome's Energy Saver holds a page to 30 frames a second on battery.
        /// Frames at that pace move nothing, though every one is slower than 60 Hz's 22 ms; frames too slow for 30 take it
        /// down.
        /// </summary>
        [Test, Category("Shots")]
        public void Auto_quality_under_a_30_hz_limit_does_not_drain_to_the_bottom()
        {
            AutoQuality.ScreenHz = 30;
            AutoQuality.Reset();
            float t = 0f;
            void Run(float ms, float seconds) { for (float s = 0; s < seconds; s += ms / 1000f) { t += ms / 1000f; AutoQuality.Feed(ms, t); } }
            Run(33.3f, 60f);
            Assert.AreEqual(AutoQuality.Top, AutoQuality.Level, "frames at a 30 Hz limit's own pace took AUTO down");
            Run(50f, 3f);
            Assert.AreEqual(1, AutoQuality.Level, "50 ms frames under a 30 Hz limit did not take it a step down");
            AutoQuality.ScreenHz = 60;
            AutoQuality.Reset();
            GameSettings.Apply(Detail.High);
        }

        /// <summary>
        /// FRAME RATE (PLAN §12.168): a limit is a whole number of the screen's frames to each of the game's, never a timer's
        /// rate between them; under a limit the screen's own rate, the limit does nothing.
        /// </summary>
        [Test, Category("Shots")]
        public void A_frame_limit_is_every_nth_of_the_screens_frames()
        {
            Assert.AreEqual(1, FrameLimit.EveryFor(0, 120), "SCREEN skipped frames");
            Assert.AreEqual(2, FrameLimit.EveryFor(60, 120));
            Assert.AreEqual(4, FrameLimit.EveryFor(30, 120));
            Assert.AreEqual(1, FrameLimit.EveryFor(60, 60));
            Assert.AreEqual(1, FrameLimit.EveryFor(60, 75), "60 on a 75 Hz screen halved it to 37");
            Assert.AreEqual(2, FrameLimit.EveryFor(30, 60));
            Assert.AreEqual(8, FrameLimit.EveryFor(FrameLimit.StillHz, 120));
        }

        /// <summary>
        /// QUALITY SHARP (PLAN §12.142): HIGH in everything, drawn at 1.5 times the screen's resolution and scaled down; a
        /// choice that keeps its number when saved (appended to the tiers), never a step AUTO goes to by itself.
        /// </summary>
        [Test, Category("Shots")]
        public void Sharp_is_high_drawn_at_half_as_many_pixels_again_each_way()
        {
            var s = Detail.Sharp; var h = Detail.High;
            Assert.AreEqual(1.5f, s.Scale, 1e-6f);
            Assert.AreEqual(h.Shadows, s.Shadows); Assert.AreEqual(h.Thin, s.Thin);
            // (Without SMAA since PLAN §12.147: at 1.5 times the screen it ran long frames, and the downscale smooths the edges.)
            Assert.IsFalse(s.Smaa, "SHARP draws with SMAA"); Assert.AreEqual(h.Thrifty, s.Thrifty);
            Assert.AreEqual(4, (int)QualityTier.Sharp, "SHARP moved a saved choice's number");
            foreach (var d in AutoQuality.Levels) Assert.LessOrEqual(d.Scale, 1f, "AUTO draws more pixels than the screen has");
        }

        /// <summary>How well a detail smooths its edges: MSAA over SMAA, SMAA over nothing.</summary>
        private static int Edges(Detail d) => d.Msaa > 1 ? 2 : d.Smaa ? 1 : 0;

        /// <summary>
        /// QUALITY LOW and AUTO's lower steps (PLAN §12.82): LOW gives up SMAA, the shadows, a share of the far plants and
        /// the smoke and far men's every frame; each step of AUTO gives up at least what the step above it did, one thing
        /// more, and says what it has given up; HIGH gives up nothing.
        /// </summary>
        [Test, Category("Shots")]
        public void Low_and_auto_give_up_one_thing_at_a_time_and_say_what()
        {
            var low = Detail.Low;
            Assert.IsFalse(low.Smaa, "LOW keeps SMAA");
            Assert.AreEqual(0f, low.Shadows, "LOW keeps shadows");
            Assert.Greater(low.Thin, 0f, "LOW draws every far plant");
            Assert.IsTrue(low.Thrifty, "LOW draws all the smoke and steps the far men as often");
            Assert.AreEqual("", Detail.High.GivenUp());
            Assert.AreEqual("", AutoQuality.Levels[AutoQuality.Top].GivenUp());
            var L = AutoQuality.Levels;
            for (int k = 1; k < L.Length; k++)
            {
                var a = L[k - 1]; var b = L[k];
                Assert.LessOrEqual(b.Scale, a.Scale, $"step {k} draws more of the screen");
                Assert.LessOrEqual(b.Shadows, a.Shadows, $"step {k} casts shadows farther");
                // (HIGH smooths its edges by MSAA in place of SMAA, PLAN §12.159, and the step below it goes back to SMAA:
                // that is less smoothing, not more, so the two are ranked and not SMAA alone.)
                Assert.LessOrEqual(Edges(b), Edges(a), $"step {k} smooths the edges more");
                Assert.GreaterOrEqual(b.Thin, a.Thin, $"step {k} draws more far plants");
                Assert.IsFalse(a.Thrifty && !b.Thrifty, $"step {k} takes the smoke back");
                bool same = b.Scale == a.Scale && b.Shadows == a.Shadows && Edges(b) == Edges(a) && b.Thin == a.Thin && b.Thrifty == a.Thrifty;
                Assert.IsFalse(same, $"step {k} gives up nothing");
            }
            Assert.AreEqual("NO SHADOWS", L[L.Length - 1].GivenUp());
            GameSettings.Apply(Detail.Low);
            Assert.AreEqual(0.45f, Shader.GetGlobalFloat("_LovThin"), 1e-6f, "the foliage was not told to thin the far plants");
            GameSettings.Apply(Detail.High);
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_LovThin"), "HIGH left the far plants thinned");
        }

        /// <summary>
        /// The smoke is soft where it meets the ground by reading the scene's depth, so the depth must be copied before
        /// the smoke is drawn: after the opaque pass, not after the transparent one. Copied after, the smoke read a
        /// depth that was not there yet: on this Mac's renderer that is "far" and the smoke showed, so no capture or
        /// test saw anything wrong, and in the browser it is "near" and every puff faded to nothing. The owner,
        /// 2026-10-14, of the SMOKE card: "does not work and hasn't for a while".
        /// </summary>
        [Test, Category("Shots")]
        public void The_depth_is_copied_before_the_smoke_is_drawn()
        {
            string renderer = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Project/Settings/URP-Web_Renderer.asset"));
            StringAssert.Contains("m_CopyDepthMode: 0", renderer, "the depth is copied after the transparent pass: in the browser no smoke is seen");
            string asset = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Project/Settings/URP-Web.asset"));
            StringAssert.Contains("m_RequireDepthTexture: 1", asset, "no depth texture: the smoke has nothing to be soft against");
        }

        [UnityTest, Category("Shots")]
        public IEnumerator A_man_is_kicked_by_every_round_of_his_burst()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            var army = Root.ArmyView;
            var f = Object.Instantiate(army.UsFigures[0], new Vector3(0, 50, 0), Quaternion.identity);
            f.Settle(0f, 0, true, false, 0);
            const int rounds = 7;
            float gap = CombatView.RoundGap(Weapon.M60, Side.Us, rounds);
            f.Fire(rounds, gap);
            int kicks = 0; float was = 0f, first = -1f, last = -1f;
            const float dt = 0.005f;
            for (float t = 0; t < rounds * gap + 0.3f; t += dt)
            {
                f.Step(dt, 0f, 0, true, false, 0);
                if (f.Kick > was + 0.2f) { kicks++; if (first < 0) first = t; last = t; }
                was = f.Kick;
            }
            Assert.AreEqual(rounds, kicks, "a burst of seven rounds did not kick seven times");
            Assert.AreEqual((rounds - 1) * gap, last - first, 0.02f, "the kicks are not at the gun's rate");
            Assert.Less(f.Kick, 0.05f, "he is still being kicked after his burst is over");
            Object.Destroy(f.gameObject);
        }

        [UnityTest, Category("Shots")]
        public IEnumerator Every_round_flashes_is_seen_going_and_throws_its_case()
        {
            yield return UIAuditInterfaceTests.LoadAndDeploy();
            // (Made as the VC's: a player's Americans open with nobody, PLAN §12.52, and here nobody plays them.)
            Root.NewMatch(Side.Vc, MatchLength.Standard, MotionAuditTests.Seed);
            var st = Root.Driver.State;
            st.Player = null;                           // both sides raise their own squads: a full fight
            int was = Time.captureFramerate;
            Time.captureFramerate = 100;                // a hundredth of a second a frame: a flash is six of them
            Time.timeScale = 1f;                         // (the world's own pace, not the game's 0.8)
            // On into the fight, until rounds are flying: eight shots in two and a half seconds. A fixed tick does not
            // keep up with how the squads fight. With the mind on (PLAN §12.77) this seed's fight builds from about tick
            // 1100, and the fifteen seconds measured from tick 700 held 17 shots (37 with the mind off).
            Root.Driver.FastForward(700);
            for (int chunk = 0; chunk < 24; chunk++)
            {
                int before = st.Events.Count;
                Root.Driver.FastForward(50);
                if (Shots(st, before) >= 8) break;
            }
            yield return null; yield return null;
            var combat = Object.FindAnyObjectByType<CombatView>();
            Assert.IsNotNull(combat);

            int from = st.Events.Count, fromTick = st.Tick;
            long flashFrames = 0;
            int traces = 0, tracers = 0, cases = 0, faint = 0, puffs = 0, frames = 0;
            for (; frames < 100 * 15 && !st.Over; frames++)
            {
                yield return null;
                flashFrames += combat.Flashes;
                traces = Mathf.Max(traces, combat.Traces); tracers += combat.Tracers;
                cases = Mathf.Max(cases, combat.Cases); faint += combat.Faint;
                puffs = Mathf.Max(puffs, combat.Puffs);
            }
            Time.captureFramerate = was;

            // The rounds fired meanwhile, as the simulation counted them.
            int rounds = 0, shots = 0;
            for (int i = from; i < st.Events.Count; i++)
            {
                var e = st.Events[i];
                if (e.Kind != EventKind.Fire || e.Id >= st.Men.Count || e.Target == null) continue;
                rounds += CombatView.Rounds(e, st.Men[e.Id]);
                shots++;
            }
            Assert.Greater(shots, 20, "hardly anybody fired: nothing was measured");
            // A flash is on the screen for 0.06 s of the match's time, and each frame is this much of it.
            float frame = (st.Tick - fromTick) * (float)Tune.Dt / frames;
            float flashes = flashFrames * frame / 0.06f;
            Debug.Log($"[LOV] shots: {shots} shots of {rounds} rounds in {frames} frames; {flashes:F0} flashes drawn; at most {traces} rounds in the air and {cases} cases at once; "
                      + $"{tracers} tracer-frames; at most {puffs} puffs, {faint} too faint and not drawn");
            Assert.AreEqual(rounds, flashes, 0.15f * rounds, "the flashes drawn are not one a round");
            Assert.Greater(traces, 0, "no round was seen going");
            Assert.Greater(cases, 0, "no round threw its case");
        }

        /// <summary>The shots fired at somebody since the event numbered <paramref name="from"/>.</summary>
        private static int Shots(SimState st, int from)
        {
            int n = 0;
            for (int i = from; i < st.Events.Count; i++)
            {
                var e = st.Events[i];
                if (e.Kind == EventKind.Fire && e.Id < st.Men.Count && e.Target != null) n++;
            }
            return n;
        }
    }
}
