using System.Collections;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View;
using LanesOfVietnam.View.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace LanesOfVietnam.Tests
{
    /// <summary>
    /// UIAudit for the interface (PLAN §12.4-12.5): every element of the HUD,
    /// every card of both decks, every screen — each driven both ways, each
    /// read back from what it is supposed to change.
    /// </summary>
    public class UIAuditInterfaceTests
    {
        private const string Scene = "Assets/_Project/Scenes/Main.unity";

        /// <param name="seed">A match of this test's own instead of the clock's (GameRoot.ChooseSeed): a test
        /// whose run must come out the same every time passes one. PLAN §12.46 nos. 41 and 45 were two that did
        /// not — one gave an order to a squad that had broken on some seeds, the other brought the tower down on
        /// dice the simulation drew from the match.</param>
        public static IEnumerator LoadAndDeploy(Side side = Side.Us, int? seed = null)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("Main");
#endif
            yield return null;
            var screens = Object.FindAnyObjectByType<Screens>();
            Assert.IsNotNull(screens, "no Screens in the scene");
            Assert.AreEqual(FlowState.Start, screens.State, "the game did not open on the start screen");
            screens.ChooseSide(side);
            screens.Deploy();
            Assert.AreEqual(FlowState.Opening, screens.State);
            screens.Skip();
            Assert.AreEqual(FlowState.Playing, screens.State);
            // The deploy made its match on the clock's seed; a test that asked for one of its own plays that instead.
            if (seed.HasValue) GameRoot.Instance.NewMatch(side, MatchLength.Standard, seed.Value);
            RaiseFirst(side);
            yield return null;
        }

        /// <summary>
        /// A player's Americans open the firebase with nobody (PLAN §12.52): he raises his first squad with his opening
        /// points at once, as the field orders tell him to, and so does every test that plays him.
        /// </summary>
        public static void RaiseFirst(Side side)
        {
            var st = GameRoot.Instance.Driver.State;
            if (st.Men.Exists(m => m.Side == side)) return;
            var card = Deck.For(side).First(c => c.Group == CardGroup.Line && Deck.Has(st, side, c));
            GameRoot.Instance.Driver.Match.Issue(Command.Buy(side, card.Id, 0, 0));
            GameRoot.Instance.Driver.FastForward(1);
            Assert.IsTrue(st.Men.Exists(m => m.Side == side), "the player's first squad was not raised");
        }

        private static GameRoot Root => GameRoot.Instance;
        private static Hud HudOf => Object.FindAnyObjectByType<Hud>();

        /// <summary>
        /// PLAN §12.6: the fighting is heard. Outside a browser AudioView plays
        /// into a recorder, so what it asked for can be checked: shots are
        /// heard, never more than three new ones in a frame, each from where a
        /// man of the right side actually stands, and the bed is running.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_fighting_is_heard_rationed_and_from_where_it_happened()
        {
            yield return LoadAndDeploy();
            var audio = Object.FindAnyObjectByType<AudioView>();
            Assert.IsNotNull(audio, "no AudioView in the scene");
            var rec = audio.Out as RecordingSoundOut;
            Assert.IsNotNull(rec, "outside a browser the recorder should be listening");
            var st = Root.Driver.State;
            // Paused, so only FastForward moves the men: the check against where
            // they stand is then exact, not raced by the game's own clock.
            if (!Root.Paused) HudOf.TogglePause();
            // Into the fight: on until somebody has fired, and eight seconds more. (It was 560 ticks flat. A match
            // is a different seed every run, and in one of forty nobody has fired by then: the opening waits out its
            // 45 s when the first VC squad stops in the last cover that will hold it, 35 m short of the Americans.
            // `simcs` counted 7 such seeds in 300, with fire control and without.)
            for (int waited = 0; waited < 90 && !st.Over && !st.Events.Any(e => e.Kind == EventKind.Fire); waited++) Root.Driver.FastForward(20);
            Root.Driver.FastForward(160);
            yield return null;
            rec.Played.Clear();

            int shotsHeard = 0, burstsHeard = 0;
            for (int f = 0; f < 90; f++)
            {
                int before = rec.Played.Count;
                Root.Driver.FastForward(2);
                yield return new WaitForSecondsRealtime(0.06f);   // past the 55 ms ration
                // (Not a sniper's shot coming back off the treeline a third of a second later: that is from no man, on
                // purpose. It went unnoticed while a marksman was the eighth squad the VC raised; with Fortune he may be the second.)
                var fresh = rec.Played.Skip(before).Where(p => p.gain != AudioView.SniperEcho
                                                               && (p.name.StartsWith("m16") || p.name.StartsWith("ak") || p.name.StartsWith("sks")
                                                                   || p.name.StartsWith("mg_") || p.name.StartsWith("smg_") || p.name.StartsWith("bolt"))).ToList();
                Assert.LessOrEqual(fresh.Count, AudioView.ShotsPerTick, $"frame {f}: {fresh.Count} new shots");
                foreach (var shot in fresh)
                {
                    // Each recording is some weapons' own (Arms): the report comes from where a man carrying one of them stands.
                    string set = shot.name.Substring(0, shot.name.LastIndexOf('_'));
                    var carried = set == "m16" ? new[] { Weapon.M16 } : set == "ak" ? new[] { Weapon.Ak } : set == "sks" ? new[] { Weapon.Sks }
                                : set == "mg" ? new[] { Weapon.M60, Weapon.Rpd } : set == "smg" ? new[] { Weapon.Smg } : new[] { Weapon.Sniper };
                    Assert.IsTrue(st.Men.Any(m => carried.Contains(m.Weapon)
                                                  && System.Math.Abs(m.X - shot.x) < 0.01 && System.Math.Abs(m.Z - shot.z) < 0.01),
                                  $"a {shot.name} shot from where no man carrying that weapon stands");
                    Assert.IsFalse(shot.immediate, "a rifle report skipped its travel time");
                }
                // A burst: a report for each of its rounds, from where the gun is, each later than the one before
                // by the gun's own rate of fire (the engine's clock keeps them apart, not the frame).
                var rounds = Enumerable.Range(before, rec.Played.Count - before)
                                       .Where(k => rec.Played[k].name.StartsWith("mg1_") || rec.Played[k].name.StartsWith("smg1_")).ToList();
                var bursts = rounds.GroupBy(k => (rec.Played[k].x, rec.Played[k].z)).ToList();
                foreach (var burst in bursts)
                {
                    var by = st.Men.FirstOrDefault(m => (m.Weapon == Weapon.M60 || m.Weapon == Weapon.Rpd || m.Weapon == Weapon.Smg)
                                                        && System.Math.Abs(m.X - burst.Key.x) < 0.01 && System.Math.Abs(m.Z - burst.Key.z) < 0.01);
                    Assert.IsNotNull(by, "a burst from where no man with a gun that fires bursts stands");
                    var delays = burst.Select(k => rec.Played[k].delay).ToList();
                    Assert.Greater(delays.Count, 1, "a burst of one report");
                    float gap = CombatView.RoundGap(by.Weapon, by.Side, delays.Count);
                    for (int r = 0; r < delays.Count; r++)
                        Assert.AreEqual(r * gap, delays[r], 1e-4f, $"round {r} of a {by.Weapon}'s burst of {delays.Count} is not at its place in the burst");
                    Assert.AreEqual(1, burst.Select(k => rec.Played[k].name).Distinct().Count(), "a burst changed guns half way");
                    burstsHeard++;
                }
                Assert.LessOrEqual(fresh.Count + bursts.Count, AudioView.ShotsPerTick, $"frame {f}: {fresh.Count + bursts.Count} new shots");
                shotsHeard += fresh.Count + bursts.Count;
            }
            Assert.Greater(shotsHeard, 0, "a firefight made no sound");
            Debug.Log($"[LOV] heard {shotsHeard} shots, {burstsHeard} of them bursts of a report a round");
            Assert.Greater(rec.AmbienceLevel, 0f, "the jungle bed is not running");
            var cam = Root.CameraRig.Camera.transform.position;
            Assert.AreEqual(cam.x, rec.ListenerX, 0.01f, "the listener is not at the camera");
        }

        /// <summary>
        /// The music (the owner, 2026-10-09: "launcher sounds and music"): one piece a match, streamed while
        /// the MUS button is on, at its slider's level and under the fighting; silent with MUS or SND off.
        /// Its credit is in the settings, in the words its licence asks for. And a launcher and the mortar
        /// have reports of their own to play.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_music_plays_while_its_button_is_on_and_is_credited()
        {
            yield return LoadAndDeploy();
            var audio = Object.FindAnyObjectByType<AudioView>();
            var rec = audio.Out as RecordingSoundOut;
            Assert.IsNotNull(rec, "outside a browser the recorder should be listening");
            var hud = HudOf;
            yield return null; yield return null; yield return null;
            Assert.IsTrue(hud.Music, "the music is off to begin with");
            StringAssert.Contains("music_", rec.MusicUrl ?? "", "no piece of music was asked for");
            Assert.AreEqual(AudioView.MusicGain * Root.Settings.Music, rec.MusicLevel, 1e-4f, "the music is not at its slider's level");
            Assert.Less(rec.MusicLevel, 0.5f, "the music is as loud as the fighting");
            hud.Music = false;
            yield return null; yield return null;
            Assert.AreEqual(0f, rec.MusicLevel, "the MUS button did not stop the music");
            hud.Music = true; hud.Sound = false;
            yield return null; yield return null;
            Assert.AreEqual(0f, rec.MusicLevel, "the SND button did not stop the music");
            hud.Sound = true;

            StringAssert.Contains("Kevin MacLeod (incompetech.com)", Screens.MusicCredit);
            StringAssert.Contains("Creative Commons: By Attribution 4.0", Screens.MusicCredit);
            StringAssert.Contains("https://creativecommons.org/licenses/by/4.0/", Screens.MusicCredit);
            var screens = Object.FindAnyObjectByType<Screens>();
            Assert.IsTrue(UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(screens.SettingsPanel).ToList().Any(l => l.text == Screens.MusicCredit),
                          "the music's credit is not in the settings");
            Assert.IsTrue(UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(screens.SettingsPanel).ToList().Any(l => l.text == Screens.Credits),
                          "the credits are not in the settings");
            foreach (var owed in new[] { "Mixamo", "mocap.cs.cmu.edu", "NSF EIA-0196217", "Sonniss", "Poly Haven", "ambientCG", "SRTM", "MakeHuman", "SIL Open Font License" })
                StringAssert.Contains(owed, Screens.Credits);

            // Every author ASSETS.md says is owed a name, read out of the file rather than listed here, so that an
            // asset added later without its credit fails this instead of shipping uncredited: CC BY asks to be
            // named, and the repository carries the derived meshes on that condition (§12.80, Day 7).
            string assets = System.IO.File.ReadAllText(Application.dataPath + "/../ASSETS.md");
            const System.Text.RegularExpressions.RegexOptions one = System.Text.RegularExpressions.RegexOptions.Singleline;
            var owedBy = System.Text.RegularExpressions.Regex.Matches(assets, "\"\\s*by\\s+([A-Za-z0-9_][A-Za-z0-9_.\\-]*)", one)
                             .Cast<System.Text.RegularExpressions.Match>()
                             .Concat(System.Text.RegularExpressions.Regex.Matches(assets, "by\\s+([A-Za-z0-9_][A-Za-z0-9_.\\-]*)\\s*\\([^)]*\\),\\s*Sketchfab", one)
                             .Cast<System.Text.RegularExpressions.Match>())
                             .Select(m => m.Groups[1].Value).Distinct().ToList();
            // The reading itself is checked first: a pattern that has stopped matching would pass this test silently.
            Assert.GreaterOrEqual(owedBy.Count, 14, $"only {owedBy.Count} by-attribution authors were found in ASSETS.md: the pattern has gone stale, not the credits");
            foreach (string who in owedBy)
                StringAssert.Contains(who, Screens.Credits + Screens.MusicCredit, $"{who} is named in ASSETS.md and not in the game's credits");

            // The build says which it is, in the settings and from one place (ProjectSettings' bundleVersion).
            Assert.IsFalse(string.IsNullOrWhiteSpace(Application.version), "the build has no version");
            Assert.IsTrue(UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(screens.SettingsPanel).ToList()
                              .Any(l => l.text == $"VERSION {Application.version}"),
                          $"the settings do not show VERSION {Application.version}");

            // The launchers' and the mortar's own recordings are in the listing the game loads.
            string listing = System.IO.File.ReadAllText(Application.streamingAssetsPath + "/Audio/audio.json");
            foreach (var set in new[] { "m79", "rpg", "mortar", "music" })
                StringAssert.Contains($"\"name\": \"{set}\"", listing, $"no {set} recordings");
        }

        /// <summary>
        /// §12.46 no. 44, the owner 2026-10-18: "the mortar team makes a really annoying sound, same for the granade
        /// launcher- remove or limit these sounds". A tube is heard beside the camera, at the level measured for it
        /// (AudioView.LauncherGain, PLAN §12.88), and not at all from across the map. The third part asked for — one
        /// report at a time for a crew — would drop nothing, and the rates this pins are why.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator A_tube_is_heard_beside_the_camera_at_its_own_level_and_not_across_the_map()
        {
            yield return LoadAndDeploy();
            var audio = Object.FindAnyObjectByType<AudioView>();
            var rec = audio.Out as RecordingSoundOut;
            Assert.IsNotNull(rec, "outside a browser the recorder should be listening");
            var st = Root.Driver.State;
            // Paused, so the man stays where he is put and no fire of its own crowds the recorder.
            if (!Root.Paused) HudOf.TogglePause();
            yield return null;

            var by = st.Men.First(m => m.Alive);
            foreach (var tube in new[] { (w: Weapon.Mortar, set: "mortar", gain: AudioView.MortarGain),
                                         (w: Weapon.M79, set: "m79", gain: AudioView.M79Gain) })
            {
                by.Weapon = tube.w;
                // Beside the camera, which the recorder has been told the place of.
                by.X = rec.ListenerX + 10f; by.Z = rec.ListenerZ;
                rec.Played.Clear();
                st.Events.Add(new SimEvent { Kind = EventKind.Launch, Tick = st.Tick, Side = by.Side, Id = by.Id });
                yield return null;
                var heard = rec.Played.Where(p => p.name.StartsWith(tube.set + "_")).ToList();
                Assert.AreEqual(1, heard.Count, $"a {tube.set} fired ten metres from the camera was not heard once");
                Assert.AreEqual(tube.gain, heard[0].gain, 1e-4f, $"the {tube.set}'s report is not at the level measured for it");

                // And across the map, not at all.
                by.X = rec.ListenerX + AudioView.LauncherHeardWithin + 50f; by.Z = rec.ListenerZ;
                rec.Played.Clear();
                st.Events.Add(new SimEvent { Kind = EventKind.Launch, Tick = st.Tick, Side = by.Side, Id = by.Id });
                yield return null;
                Assert.IsEmpty(rec.Played.Where(p => p.name.StartsWith(tube.set + "_")).ToList(),
                               $"a {tube.set} fired {AudioView.LauncherHeardWithin + 50f} m from the camera was heard");
            }

            // One launcher to a crew (Arms.Kits) and a hundred ticks between his rounds: five seconds. A match plays
            // one to seven launches in all, so no ration of a crew's reports would drop one of them.
            Assert.AreEqual(100, Arms.Of(Weapon.Mortar).Cooldown, "the mortar's rate of fire has moved: re-measure PLAN §12.88");
            Assert.AreEqual(100, Arms.Of(Weapon.M79).Cooldown, "the M79's rate of fire has moved: re-measure PLAN §12.88");
            foreach (string card in new[] { "us-mortar", "us-weapons", "vc-rpg" })
                Assert.AreEqual(1, Arms.For(card).Men.Count(w => w == Weapon.Mortar || w == Weapon.M79 || w == Weapon.Rpg),
                                $"{card} no longer carries one tube: re-measure PLAN §12.88");
        }

        /// <summary>
        /// The owner: "need to be able to move side to side with mouse as well
        /// as zoom". Zooming narrows the lens and brings the camera in, and
        /// back out again; panning and dragging move it along the line, the
        /// ground following the cursor.
        /// </summary>
        /// <summary>
        /// The M3's own cartridge (§12.80, Day 7). The American submachine gun played the VC's PPSh a fifth
        /// lower; it now plays a 1911's .45, the round an M3 actually fires. The level did not move with it —
        /// M3Gain was set so the report lands where the PPSh's already sat — so this checks both: the set each
        /// side draws from, and that the enemy's gun is untouched.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_American_submachine_gun_fires_its_own_cartridge_and_the_enemys_is_untouched()
        {
            yield return LoadAndDeploy();
            var audio = Object.FindAnyObjectByType<AudioView>();
            var rec = audio.Out as RecordingSoundOut;
            Assert.IsNotNull(rec, "outside a browser the recorder should be listening");
            var st = Root.Driver.State;
            if (!Root.Paused) HudOf.TogglePause();
            yield return null;

            foreach (var gun in new[] { (side: Side.Us, set: "m3_", gain: AudioView.M3Gain),
                                        (side: Side.Vc, set: "smg1_", gain: AudioView.SmgGain) })
            {
                var man = st.Men.First(x => x.Alive && x.Side == gun.side);
                man.Weapon = Weapon.Smg;
                man.X = rec.ListenerX + 10f; man.Z = rec.ListenerZ;
                rec.Played.Clear();
                st.Events.Add(new SimEvent { Kind = EventKind.Fire, Tick = st.Tick, Side = gun.side, Id = man.Id });
                yield return new WaitForSecondsRealtime(0.07f);   // past the 55 ms between shots
                yield return null;

                var heard = rec.Played.Where(p => p.name.StartsWith(gun.set)).ToList();
                Assert.IsNotEmpty(heard, $"a {gun.side} submachine gun ten metres from the camera played no {gun.set}* ("
                                         + string.Join(", ", rec.Played.Select(p => p.name).Distinct()) + ")");
                // A burst is one recording a round, each played a hair under the gain so the rounds are not one tone.
                foreach (var round in heard)
                    Assert.That(round.gain, Is.InRange(gun.gain * 0.92f - 1e-4f, gun.gain + 1e-4f),
                                $"{round.name} was played at {round.gain}, not at the {gun.side} submachine gun's measured {gun.gain}");
            }

            Assert.AreEqual(0.58f, AudioView.M3Gain, 1e-4f,
                            "the M3's gain has moved: it was set so its .45 lands where the PPSh already sat, -23.6 dB "
                            + "in the mix and 2.6 dB under a rifle. Re-measure before changing it (PLAN §12.88).");
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator The_camera_zooms_and_pans_with_the_mouse()
        {
            yield return LoadAndDeploy();
            var rig = Root.CameraRig;
            var cam = rig.Camera;
            float fov0 = cam.fieldOfView, z0 = cam.transform.position.z, x0 = rig.X;

            rig.ZoomBy(1f);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.Less(cam.fieldOfView, fov0 - 5f, "zooming in did not narrow the lens");
            Assert.Greater(cam.transform.position.z, z0 + 10f, "zooming in did not bring the camera in");
            rig.ZoomBy(-1f);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(fov0, cam.fieldOfView, 0.3f, "zooming out did not come back");

            rig.PanBy(20f);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(x0 + 20f, rig.X, 0.5f, "panning did not move the camera along the line");

            // Dragging the ground to the left moves the view to the right.
            float x1 = rig.X;
            rig.BeginDrag(new Vector2(Screen.width * 0.6f, Screen.height * 0.5f));
            rig.DragTo(new Vector2(Screen.width * 0.3f, Screen.height * 0.5f));
            rig.EndDrag();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.Greater(rig.X, x1 + 3f, "a drag did not pan");
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator The_hud_shows_the_match()
        {
            yield return LoadAndDeploy();
            var hud = HudOf;
            var st = Root.Driver.State;
            yield return null;

            // Morale bars: lit to morale, and they move when morale does.
            Assert.AreEqual(MoraleBar.Segments, hud.UsMorale.Lit, "a full-morale side should light every segment");
            st.Morale[(int)Side.Us] = 0.5;
            yield return null;
            Assert.AreEqual(7, hud.UsMorale.Lit, "the US bar did not follow morale");
            st.Morale[(int)Side.Vc] = 0.25;
            yield return null;
            Assert.AreEqual(4, hud.VcMorale.Lit, "the VC bar did not follow morale");

            // The tactical strip draws the men, and its window follows the camera.
            Root.Driver.FastForward(40);
            yield return null; yield return null;
            Assert.Greater(hud.Strip.PipsDrawn, 0, "the strip drew no men");
            Root.CameraRig.Focus(-30, instant: true);
            yield return null;
            Assert.AreEqual(-30f, hud.Strip.CameraX, 0.01f, "the strip's window did not follow the camera");

            // CP counts up.
            string cp0 = hud.CpValue.text;
            Root.Driver.FastForward(60);
            yield return null;
            Assert.AreNotEqual(cp0, hud.CpValue.text, "the CP counter did not move as CP accrued");

            // The lane diamonds take the colour of whoever holds the lane.
            foreach (var m in st.Men) if (m.Side == Side.Vc) m.Alive = false;
            yield return null;
            // (A side opens with one squad now, so a lane may have nobody in it: that one is nobody's.)
            for (int lane = 0; lane < hud.Diamonds.Count; lane++)
            {
                bool held = st.Men.Any(m => m.Alive && m.Side == Side.Us && st.Squads[m.Squad].Lane == lane);
                Assert.AreEqual(held, hud.Diamonds[lane].ClassListContains("us"), $"lane {lane}: with no VC standing, the US holds every lane it has men in");
                Assert.IsFalse(hud.Diamonds[lane].ClassListContains("vc"), $"lane {lane} is shown as the VC's with no VC standing");
            }
            Assert.IsTrue(hud.Diamonds.Any(d => d.ClassListContains("us")));
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator Every_hud_button_toggles_and_shows_it()
        {
            yield return LoadAndDeploy();
            var hud = HudOf;
            var b = hud.Buttons;

            Assert.IsFalse(Root.Paused);
            hud.TogglePause(); yield return null;
            Assert.IsTrue(Root.Paused, "pause did not pause");
            Assert.AreEqual(LanesOfVietnam.View.UI.Glyph.Shape.Play, hud.PauseGlyph.Kind);
            Assert.IsTrue(b["pause"].ClassListContains("on"));
            hud.TogglePause(); yield return null;
            Assert.IsFalse(Root.Paused);
            Assert.AreEqual(LanesOfVietnam.View.UI.Glyph.Shape.Pause, hud.PauseGlyph.Kind);

            hud.CycleSpeed(); yield return null;
            Assert.AreEqual(2f, Root.Speed); Assert.AreEqual("2×", b["speed"].text);
            hud.CycleSpeed(); hud.CycleSpeed(); yield return null;
            Assert.AreEqual(1f, Root.Speed, "speed did not come back round to 1×"); Assert.AreEqual("1×", b["speed"].text);

            // (FULL is the picture to the whole screen, the owner, 2026-10-11: outside a browser it only says so.)
            foreach (var id in new[] { "snd", "mus", "full" })
            {
                bool before = b[id].ClassListContains("on");
                using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b[id]; b[id].SendEvent(e); }
                yield return null;
                Assert.AreNotEqual(before, b[id].ClassListContains("on"), $"{id} did not toggle when pressed");
                using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b[id]; b[id].SendEvent(e); }
                yield return null;
                Assert.AreEqual(before, b[id].ClassListContains("on"), $"{id} did not toggle back");
            }

            var screens = Object.FindAnyObjectByType<Screens>();
            // Full screen is one thing with three buttons to it: the top bar's, the settings', the start screen's.
            Assert.IsFalse(FullScreen.On);
            FullScreen.Toggle();
            yield return null; yield return null;
            Assert.IsTrue(FullScreen.On);
            Assert.IsTrue(b["full"].ClassListContains("on"), "the top bar does not say the game is full screen");
            Assert.IsTrue(screens.Buttons["full"].ClassListContains("on") && screens.Buttons["full-start"].ClassListContains("on"), "nor do the settings and the start screen");
            FullScreen.Toggle();
            yield return null; yield return null;
            Assert.IsFalse(b["full"].ClassListContains("on") || screens.Buttons["full"].ClassListContains("on"), "full screen was left and its buttons still say it");
            using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b["settings"]; b["settings"].SendEvent(e); }
            yield return null;
            Assert.AreEqual(FlowState.Paused, screens.State, "the settings button did not open settings");
            Assert.IsTrue(Root.Paused, "settings open but the match is running");
            screens.Resume(); yield return null;
            Assert.AreEqual(FlowState.Playing, screens.State);
        }

        /// <summary>
        /// Warfare 1944's lever, on every strongpoint: a plate over each piece
        /// of cover, built or natural, and pressing its lever is a simulation
        /// command that the simulation obeys. Pressed here as the player presses it.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator Every_position_has_a_lever_and_pulling_it_commands_the_simulation()
        {
            yield return LoadAndDeploy();
            var hud = HudOf;
            var st = Root.Driver.State;
            Assert.IsTrue(st.Fieldcraft, "the game is not playing with fieldcraft");
            var positions = st.Cover.Where(Fieldcraft.IsPosition).ToList();
            Assert.Greater(positions.Count, 3);
            Assert.AreEqual(positions.Count, hud.Positions.Plates.Count, "a position has no plate, or cover that is not one has");

            void Press(UnityEngine.UIElements.Button b)
            {
                using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
            }
            IEnumerator Ticks(int n)
            {
                int until = Root.Driver.State.Tick + n;
                while (Root.Driver.State.Tick < until) yield return null;
            }

            foreach (var c in positions)
            {
                var plate = hud.Positions.Of(c.Id);
                Assert.IsNotNull(plate, $"cover {c.Id} ({c.Kind}) has no plate");
                Assert.AreEqual(Lever.Auto, c.LeverUs);
                Assert.IsTrue(plate.AutoButton.ClassListContains("on"), $"cover {c.Id}'s plate does not show its lever on AUTO");
                // (Day 4: a button for each setting, on the plate the position's mark opens into.)
                Press(plate.HoldButton);
                yield return Ticks(2);
                Assert.AreEqual(Lever.Hold, c.LeverUs, $"pressing HOLD on cover {c.Id} did not hold it");
                Assert.AreEqual(Lever.Hold, plate.Shown);
                Assert.IsTrue(plate.HoldButton.ClassListContains("on") && !plate.AutoButton.ClassListContains("on"), "HOLD pressed and not shown");
                Press(plate.GoButton);
                yield return Ticks(2);
                Assert.AreEqual(Lever.Go, c.LeverUs, $"pressing GO on cover {c.Id} did not send it");
                Assert.IsTrue(plate.GoButton.ClassListContains("on") && !plate.HoldButton.ClassListContains("on"));
                Press(plate.AutoButton);
                yield return Ticks(2);
                Assert.AreEqual(Lever.Auto, c.LeverUs, $"pressing AUTO on cover {c.Id} did not give it back");
                Assert.AreEqual(Lever.Auto, c.LeverVc, "the US player's lever moved the VC's");
            }
            Assert.AreEqual(positions.Count * 3, Root.Driver.Match.Log.Count(l => l.Command.Kind == CommandKind.Lever && l.Accepted),
                            "a lever pulled is not in the match's command log");

            // The plates keep out of the way (Day 4, PLAN §12.80): a position shows its mark only near the pointer, near
            // the selected squad, with a lever pulled, or when an assault is for it; under the pointer the mark opens.
            var bank = positions.First(c => c.Kind == CoverKind.Berm && c.Z > 0);
            hud.Commander.Clear();
            Root.CameraRig.Focus((float)bank.X - 5f, instant: true);       // the bank and the listening post's wall both in frame
            hud.Positions.Pointer = new Vector2(-5000, -5000);
            yield return null; yield return null;
            var flex = UnityEngine.UIElements.DisplayStyle.Flex;
            foreach (var p in hud.Positions.Plates)
                if (p.style.display.value == flex)
                    Assert.IsTrue(p.Objective || st.Cover[p.Cover].LeverUs != Lever.Auto, $"cover {p.Cover}'s mark is shown with the pointer away, no squad selected and no lever pulled");
            var natural = hud.Positions.Of(bank.Id);
            Assert.AreEqual(0, st.Men.Count(m => m.Alive && m.Side == Side.Us && m.Cover == bank.Id), "the test's bank has men in it");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, natural.style.display.value, "an empty bank with no lever set shows a plate");
            // Near the pointer: its mark, closed.
            hud.Positions.Pointer = natural.Centre + new Vector2(PositionPlates.OpenRadius + 40f, 0);
            yield return null; yield return null;
            Assert.AreEqual(flex, natural.style.display.value, "a position near the pointer shows no mark");
            Assert.IsFalse(natural.Open, "a position the pointer is only near has opened");
            // On it: open, its levers there to press.
            hud.Positions.Pointer = natural.Centre;
            yield return null; yield return null;
            Assert.IsTrue(natural.Hovered);
            Assert.IsTrue(natural.Open, "pointing at a bank did not open its plate");
            Assert.AreSame(natural, hud.Positions.OpenPlate);
            Assert.AreEqual(flex, natural.Card.style.display.value);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, natural.Mark.style.display.value, "the mark is drawn under its open plate");
            // A lever pulled: shown wherever the pointer is, the mark saying which.
            hud.Positions.Pull(bank.Id, Lever.Hold);
            yield return Ticks(2);
            hud.Positions.Pointer = new Vector2(-5000, -5000);
            yield return null; yield return null;
            Assert.AreEqual(flex, natural.style.display.value, "a position with its lever pulled is not shown");
            Assert.IsFalse(natural.Open);
            Assert.AreEqual(Lever.Hold, natural.Shown);
            hud.Positions.Pull(bank.Id, Lever.Auto);
            yield return Ticks(2);
            Assert.AreEqual(Lever.Auto, bank.LeverUs);
            hud.Positions.Pointer = null;

            // Held, a position fills with men and they stay; the plate counts them. (With Senses the
            // squad opens the match in a position, and the lever pulled to Go above may have sent it on:
            // the one held here is the first with room for three that the squad has not yet gone by.)
            // (Fortune: the match opens in either lane, so the position is one in the lane his men are in.)
            // (Bearing: by where the squad is, as the lever's own rule has it (Fieldcraft.HeldAhead), not by its lead
            // man: men who gather pace are further behind their squad's place for them, and a trench the lead man
            // was still in could be one the squad had already left.)
            var mine = st.Squads[st.Men.First(m => m.Alive && m.Side == Side.Us).Squad];
            int lane = mine.Lane;
            var trench = positions.Where(c => System.Math.Abs(c.Z - Tune.Lanes[lane]) < 4.5 && c.Capacity >= 3 && Fieldcraft.StopX(c, 1) >= mine.AnchorX - 0.5).OrderBy(c => c.X).First();
            hud.Positions.Pull(trench.Id, Lever.Hold);
            yield return null;
            Root.Driver.FastForward(300);
            yield return null; yield return null;
            int inside = st.Men.Count(m => m.Alive && m.Side == Side.Us && m.Cover == trench.Id);
            Assert.Greater(inside, 2, "the held position did not fill: cover " + trench.Id + " " + trench.Kind + " at " + trench.X + ", phase " + st.Phase + " tick " + st.Tick + "; "
                + string.Join(" | ", st.Squads.Where(q => q.Side == Side.Us).Select(q => $"sq{q.Id} {q.Order} {q.Task} tgt {q.Target} x {q.AnchorX:F1} sent {q.Sent} halted {q.Halted}: "
                    + string.Join(" ", st.Men.Where(m => m.Alive && m.Squad == q.Id).Select(m => $"{m.X:F1},{m.Z:F1}/{m.Posture.ToString()[0]}/c{m.Cover}/p{m.Place}")))));
            StringAssert.StartsWith($"{inside}/", hud.Positions.Of(trench.Id).Count.text, "the plate does not count the men in it");
            StringAssert.Contains("lever", string.Join(" ", hud.Positions.Log));
        }

        /// <summary>
        /// The lane selector (the owner, 2026-10-02: "fix the lane selector").
        /// The lens is at eye level, so the chest of a man in the near lane is
        /// drawn over the far lane's ground: by the ground under the pointer
        /// alone, pointing at a squad chose the lane behind it. A man the
        /// pointer is on is in his own lane; off any man the ground decides,
        /// and over the trees the far lane; the tags and the keys take the
        /// other lane until the pointer moves; and what is drawn says which.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_lane_selector_follows_the_pointer_the_men_and_the_keys()
        {
            yield return LoadAndDeploy();
            var hud = HudOf;
            var dep = Object.FindAnyObjectByType<Deployer>();
            var st = Root.Driver.State;
            var line = Deck.For(Side.Us).First(c => c.Group == CardGroup.Line);
            // A squad on its feet in the near lane: bought now, it comes in standing.
            st.Cp[(int)Side.Us] = 500;
            dep.Arm(line);
            Assert.IsTrue(dep.Place(0, 0));
            Root.Driver.FastForward(30);
            Root.Paused = true;
            var man = st.Men.Last(m => m.Alive && m.Side == Side.Us && m.Posture == Posture.Standing && st.Squads[m.Squad].Lane == 0);
            Root.CameraRig.Focus((float)man.X + 6f, instant: true);
            yield return null; yield return null;
            var cam = Root.CameraRig.Camera;
            var (mx, mz) = Root.Driver.Position(man.Id);
            float my = (float)Root.Ground.HeightAt(mx, mz);
            Vector2 chest = cam.WorldToScreenPoint(Coords.World(mx, mz, my + 1.45f));
            Assert.IsTrue(dep.GroundAt(chest, out _, out double behind));
            Assert.AreEqual(1, Deployer.LaneNearest(behind), "the test's premise: the ground behind a near-lane man's chest is the far lane's");
            Assert.AreEqual(0, dep.LaneAt(chest, out _, out _, out _), "pointing at a man in the near lane chose the far lane");

            // Off any man: the ground under the pointer; over the trees, the hindmost lane (the back lane since §12.124).
            int back = st.Lanes.Length - 1;
            double clear = mx + 14;
            Vector2 nearGround = cam.WorldToScreenPoint(Coords.World(clear, Tune.Lanes[0], (float)Root.Ground.HeightAt(clear, Tune.Lanes[0])));
            Vector2 farGround = cam.WorldToScreenPoint(Coords.World(clear, Tune.Lanes[1], (float)Root.Ground.HeightAt(clear, Tune.Lanes[1])));
            Assert.AreEqual(0, dep.LaneAt(nearGround, out _, out _, out _));
            Assert.AreEqual(1, dep.LaneAt(farGround, out _, out _, out _));
            // (Whether the top of the picture is sky or the ground far behind the trees, which the nearer framing of the look
            // checklist made it on the firebase: either way it is the hindmost lane. At the very top, over every man's head:
            // at 92% of the way up a man far off could stand under the pointer, and a man is his lane's.)
            Assert.AreEqual(back, dep.LaneAt(new Vector2(Screen.width * 0.5f, Screen.height * 0.985f), out _, out _, out _));

            // In hand: the lane is lit on the ground and on its tag, and there is always somewhere it would go.
            dep.Arm(line);
            Assert.IsTrue(dep.Aim(nearGround));
            yield return null; yield return null; yield return null;
            Assert.AreEqual(0, dep.TargetLane);
            Assert.AreEqual(clear, dep.TargetX, 1.0, "the card is not aimed where the pointer is on the lane");
            Assert.AreEqual(0, dep.Marks.Lit, "the near lane is not the one lit");
            Assert.IsFalse(dep.Marks.DiscShown, "a squad has no disc");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, hud.LaneTags[0].style.display.value);
            Assert.IsTrue(hud.LaneTags[0].ClassListContains("lit") && !hud.LaneTags[1].ClassListContains("lit"));
            // (Away from the watchtower, which stands into the top of the picture here and is a choice of its own for a
            // squad that can go up it.)
            var post0 = st.Posts[0];
            float towerX = cam.WorldToScreenPoint(Coords.World(post0.X, post0.Z, (float)Root.Ground.HeightAt(post0.X, post0.Z) + 5f)).x;
            var top = new Vector2(Screen.width * (towerX < Screen.width * 0.5f ? 0.9f : 0.1f), Screen.height * 0.985f);
            Assert.IsTrue(dep.Aim(top), "over the sky there was nowhere to put the card");
            int topLane = dep.LaneAt(top, out bool topGround, out _, out int topGroundLane);
            Assert.AreEqual(back, dep.TargetLane, $"over the top of the picture: LaneAt {topLane}, on the ground {topGround} (lane {topGroundLane}), post {dep.TargetPost}");

            // The other lane by its tag (or the keys), until the pointer moves away.
            dep.Aim(nearGround);
            dep.Choose(1);
            dep.Aim(nearGround + new Vector2(10, 0));
            yield return null; yield return null;
            Assert.AreEqual(1, dep.TargetLane, "the lane taken by its tag did not stand");
            Assert.IsTrue(hud.LaneTags[1].ClassListContains("lit"));
            dep.Switch(-1);
            Assert.AreEqual(0, dep.TargetLane, "the down key did not take the near lane");
            dep.Switch(1);
            dep.Aim(nearGround + new Vector2(Deployer.ChoiceHolds + 30, 0));
            Assert.AreEqual(0, dep.TargetLane, "the pointer moved away and the chosen lane stood");

            // A call-in has its disc; put away, everything goes.
            dep.Arm(Deck.For(Side.Us).First(c => c.Id == "us-arty"));
            dep.Aim(farGround);
            yield return null; yield return null; yield return null;
            Assert.IsTrue(dep.Marks.DiscShown, "a barrage in hand shows no disc");
            Assert.AreEqual(1, dep.Marks.Lit);
            dep.Disarm();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(dep.Marks.Shown, "the lane marks are still drawn with nothing in hand");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, hud.LaneTags[0].style.display.value);
        }

        /// <summary>
        /// The owner, 2026-10-10: "add an option to select (with lane selector) certain objectives per map to place
        /// certain soldiers that give massive advantage (for this map the watchtower, have a climb animation for
        /// gunners, snipers and rifle squads)". With a squad the tower takes in hand, the lane selector has a third
        /// choice: its tag, the pointer on the tower, or the up key past the far lane. Sent, the squad walks to the
        /// ladder and goes up it: drawn on it, in the climb, facing it; and then on the platform, up in the air.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_watchtower_is_a_choice_in_the_lane_selector_and_a_squad_sent_up_it_climbs_it()
        {
            yield return LoadAndDeploy();
            var hud = HudOf;
            var dep = Object.FindAnyObjectByType<Deployer>();
            var st = Root.Driver.State;
            Assert.IsTrue(st.Vantage, "the game does not play with the watchtower");
            Assert.AreEqual(1, st.Posts.Count);
            var post = st.Posts[0];
            Root.Paused = true;
            st.Cp[0] = 100;
            Root.CameraRig.Focus((float)post.X + 8f, instant: true);
            yield return null; yield return null;
            var cam = Root.CameraRig.Camera;
            float ground = (float)Root.Ground.HeightAt(post.X, post.Z);
            Vector2 onTower = cam.WorldToScreenPoint(Coords.World(post.X, post.Z, ground + 5f));
            double clear = post.X + 12;
            Vector2 nearGround = cam.WorldToScreenPoint(Coords.World(clear, Tune.Lanes[0], (float)Root.Ground.HeightAt(clear, Tune.Lanes[0])));
            Assert.IsTrue(onTower.x > 0 && onTower.x < Screen.width && onTower.y > 0 && onTower.y < Screen.height, "the test's premise: the tower is in the picture");

            // A squad the tower does not take: no choice of it.
            dep.Arm(Deck.Find(Side.Us, "us-mortar"));
            Assert.IsTrue(dep.Aim(onTower));
            yield return null; yield return null; yield return null;
            Assert.AreEqual(-1, dep.PostFor(dep.Armed));
            Assert.AreEqual(-1, dep.TargetPost, "a mortar team was aimed up the tower");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, hud.PostTag.style.display.value, "the tower's tag is shown for a mortar team");

            // A sniper team: the pointer on the tower takes it, and its tag is lit, not a lane's.
            dep.Arm(Deck.Find(Side.Us, "us-sniper"));
            Assert.IsTrue(dep.Aim(onTower));
            yield return null; yield return null; yield return null;
            Assert.AreEqual(0, dep.TargetPost, "the pointer on the tower did not choose it");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, hud.PostTag.style.display.value, "no tag for the tower");
            Assert.IsTrue(hud.PostTag.ClassListContains("lit"), "the tower's tag is not lit");
            Assert.IsFalse(hud.LaneTags[0].ClassListContains("lit") || hud.LaneTags[1].ClassListContains("lit"), "a lane is lit as well");
            StringAssert.Contains("WATCHTOWER", hud.ArmedHint.text);
            StringAssert.Contains("WATCHTOWER", hud.PostTag.text);
            // Off it, a lane again; by its tag, the tower, until the pointer moves away; and by the keys, past the far lane.
            dep.Aim(nearGround);
            Assert.AreEqual(-1, dep.TargetPost);
            Assert.AreEqual(0, dep.TargetLane);
            Assert.IsTrue(dep.ChoosePost(0));
            dep.Aim(nearGround + new Vector2(10, 0));
            Assert.AreEqual(0, dep.TargetPost, "the tower taken by its tag did not stand");
            dep.Switch(-1);
            Assert.AreEqual(-1, dep.TargetPost, "the down key did not leave the tower");
            Assert.AreEqual(st.Lanes.Length - 1, dep.TargetLane, "nor take the hindmost lane");
            dep.Switch(1);
            Assert.AreEqual(0, dep.TargetPost, "the up key past the hindmost lane did not take the tower");
            dep.Aim(nearGround + new Vector2(Deployer.ChoiceHolds + 40, 0));
            Assert.AreEqual(-1, dep.TargetPost, "the pointer moved away and the tower stood");

            // Sent up it.
            int squads = st.Squads.Count;
            dep.Aim(onTower);
            Assert.IsTrue(dep.PlaceAt(onTower), "the sniper team was not sent");
            Root.Driver.FastForward(2);
            Assert.AreEqual(squads + 1, st.Squads.Count, "no squad was raised");
            var sq = st.Squads[st.Squads.Count - 1];
            Assert.AreEqual(0, sq.Post, "it was raised into a lane");
            // (And now the tower is manned: it is no choice for the next.)
            dep.Arm(Deck.Find(Side.Us, "us-rifle"));
            dep.Aim(onTower);
            yield return null; yield return null;
            Assert.AreEqual(-1, dep.TargetPost, "a second squad was aimed up a manned tower");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, hud.PostTag.style.display.value);
            dep.Disarm();

            // Up the ladder, and onto the platform: each man drawn where he is.
            var men = st.Men.Where(m => m.Squad == sq.Id).ToList();
            bool onLadder = false;
            for (int t = 0; t < 80 && !men.All(Vantage.Up); t++)
            {
                Root.Driver.FastForward(10);
                yield return null; yield return null; yield return null;
                foreach (var m in men.Where(m => m.Climb != 0 && m.High > 1.0 && m.High < post.Height - 1.0))
                {
                    var f = Root.ArmyView.FigureOf(m.Id);
                    Assert.IsNotNull(f);
                    Assert.IsTrue(f.Ladders, "the body has no ladder climb: SoldierBuilder has not been run with the clip");
                    Assert.AreEqual(ground + (float)m.High, f.transform.position.y, 0.7f, "a man on the ladder is not drawn up it");
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(f.transform.eulerAngles.y, 0f)), 25f, "he does not face the ladder");
                    Assert.IsTrue(f.Animator.GetBool("Ladder"), "he is not climbing");
                    onLadder = true;
                }
            }
            Assert.IsTrue(onLadder, "nobody was seen on the ladder");
            Assert.IsTrue(men.All(Vantage.Up), "the team never got up the tower");
            yield return null; yield return null;
            foreach (var m in men)
            {
                var f = Root.ArmyView.FigureOf(m.Id);
                Assert.AreEqual(ground + (float)post.Height, f.transform.position.y, 0.5f, "a man on the platform is drawn somewhere else");
                Assert.IsFalse(f.Animator.GetBool("Ladder"), "he is still climbing, on the platform");
            }
            Assert.IsTrue(st.Events.Any(e => e.Kind == EventKind.Posted && e.Id == sq.Id));
        }

        /// <summary>
        /// The operations (PLAN §12.27, S5). The start screen lists them, with the chosen one's briefing beside
        /// it; an operation that is one side's is played from that side, and one with a clock keeps its own
        /// length. In the match a siege or an assault has its clock on the HUD in the player's terms, its own
        /// field orders, and gold on the positions an assault is for; and the ending says how it ended.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_start_screen_lists_the_operations_and_a_timed_one_has_its_clock_on_the_hud()
        {
            yield return LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            void Press(UnityEngine.UIElements.Button b)
            {
                using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
                e.target = b;
                b.SendEvent(e);
            }
            // As it was: the firebase. Its objective and the time left before the men's will decides it (Day 4: the
            // objective and the clock in every operation).
            Assert.AreSame(Scenarios.Firebase, Root.Scenario);
            yield return null;
            Assert.AreNotEqual(UnityEngine.UIElements.DisplayStyle.None, HudOf.ClockLine.style.display.value, "a standard match has no objective on its HUD");
            StringAssert.StartsWith("BREAK THEIR WILL · ", HudOf.ClockLine.text);
            Assert.AreEqual("BREAK THEIR WILL · 11:58 LEFT", Hud.StandardText(718));

            screens.ToMenu();
            yield return null;
            foreach (var sc in Scenarios.All)
                Assert.IsTrue(screens.Buttons.ContainsKey($"op-{sc.Id}"), $"the start screen has no button for {sc.Id}");
            Assert.AreSame(Scenarios.Firebase, screens.ChosenScenario);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, screens.BriefPanel.style.display.value, "the briefing is not beside the start screen");
            Assert.AreEqual(Scenarios.Firebase.Title, screens.BriefTitle.text);
            Assert.IsTrue(screens.Buttons["op-firebase"].ClassListContains("on"));

            // The Wire: the Americans', five minutes, a siege.
            Press(screens.Buttons["op-the-wire"]);
            Assert.AreSame(Scenarios.TheWire, screens.ChosenScenario);
            Assert.IsTrue(screens.Buttons["op-the-wire"].ClassListContains("on") && !screens.Buttons["op-firebase"].ClassListContains("on"));
            Assert.AreEqual(Scenarios.TheWire.Title, screens.BriefTitle.text);
            Assert.AreEqual(Scenarios.TheWire.DateLine, screens.BriefMeta.text);
            StringAssert.Contains("Hold until the clock runs out", screens.BriefOrders.text);
            Assert.IsTrue(screens.Buttons["side-us"].enabledSelf);
            Assert.IsFalse(screens.Buttons["side-vc"].enabledSelf, "an operation that is the Americans' offers the VC");
            Assert.IsFalse(screens.Buttons["len-long"].enabledSelf, "an operation with a clock offers a length");
            screens.ChooseSide(Side.Vc);
            Assert.AreEqual(Side.Us, screens.ChosenSide, "the side it does not offer was chosen");
            screens.Deploy(); screens.Skip();
            yield return null;
            yield return null;
            Assert.AreSame(Scenarios.TheWire, Root.Scenario);
            Assert.AreEqual(Side.Us, Root.PlayerSide);
            Assert.AreEqual(MatchMode.Siege, Root.Options.Mode);
            Assert.AreSame(Plan.Defend, Root.Options.Us);
            var st = Root.Driver.State;
            Assert.AreEqual((int)(Scenarios.TheWire.ClockSeconds * Tune.TickHz), st.ClockTicks);
            var hud = HudOf;
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, hud.ClockLine.style.display.value, "a siege has no clock on its HUD");
            StringAssert.StartsWith("HOLD UNTIL RELIEVED · ", hud.ClockLine.text);
            Assert.AreEqual("HOLD UNTIL RELIEVED · 5:00", Hud.ClockText(st, Side.Us, 300, 0));
            Assert.AreEqual("BREAK THEM BEFORE 0:59", Hud.ClockText(st, Side.Vc, 59, 0));
            StringAssert.Contains("DEPLOY A RIFLE SQUAD", hud.OrdersLine.text);
            Assert.AreEqual(6, hud.Orders.Count, "the siege's own field orders are not the ones shown");
            StringAssert.Contains("RELIEF IS FIVE MINUTES OUT", Screens.Radio(Root.Scenario, Side.Us));

            // First Light: an assault. The line's three positions (one a lane, §12.124) wear gold, and the clock counts them.
            screens.ToMenu();
            Press(screens.Buttons["op-first-light"]);
            screens.Deploy(); screens.Skip();
            yield return null;
            yield return null;
            st = Root.Driver.State;
            hud = HudOf;
            Assert.AreEqual(MatchMode.Assault, st.Mode);
            Assert.AreEqual(Side.Us, st.Attacker);
            Assert.AreEqual(3, st.Objectives.Length);
            Assert.AreEqual(3, hud.Positions.Plates.Count(p => p.Objective), "the line's positions are not marked");
            foreach (var p in hud.Positions.Plates)
                Assert.AreEqual(p.Objective, p.ClassListContains("objective"));
            StringAssert.StartsWith("TAKE THE LINE 0/3 · ", hud.ClockLine.text);
            Assert.AreEqual("TAKE THE LINE 1/3 · 6:05", Hud.ClockText(st, Side.Us, 365, 1));
            Assert.AreEqual("HOLD THE LINE 2/3 · 6:05", Hud.ClockText(st, Side.Vc, 365, 1));
            st.Cover[st.Objectives[0]].Owner = Side.Us;
            Assert.AreEqual(1, FieldOrders.Held(st));
            st.Cover[st.Objectives[0]].Owner = null;

            // How it ended, in the fight's own words.
            Assert.AreEqual("THE LINE IS TAKEN", Screens.OutcomeOf(new SimState { Reason = "us took the line", Winner = Side.Us, Attacker = Side.Us }));
            Assert.AreEqual("THE ATTACK IS CALLED OFF", Screens.OutcomeOf(new SimState { Reason = "vc held the line", Winner = Side.Vc, Attacker = Side.Us }));
            Assert.AreEqual("THE FIREBASE HOLDS", Screens.OutcomeOf(new SimState { Reason = "us held out", Winner = Side.Us }));
            Assert.AreEqual("THEIR LINE IS BROKEN", Screens.OutcomeOf(new SimState { Reason = "vc morale broke", Winner = Side.Us, Attacker = Side.Us }));
            Assert.AreEqual("THE LINE HELD", Screens.OutcomeOf(new SimState { Reason = "vc morale broke", Winner = Side.Us }));
            Assert.AreEqual("THE WIRE IS BREACHED", Screens.OutcomeOf(new SimState { Reason = "us morale broke", Winner = Side.Vc }));

            // And back: the firebase is either side's, any length.
            screens.ToMenu();
            Press(screens.Buttons["op-firebase"]);
            Assert.IsTrue(screens.Buttons["side-vc"].enabledSelf && screens.Buttons["len-long"].enabledSelf, "the firebase is still held to another operation's side or length");
            screens.Deploy(); screens.Skip();
            yield return null;
            yield return null;
            Assert.AreSame(Scenarios.Firebase, Root.Scenario);
            Assert.AreEqual(MatchMode.Standard, Root.Options.Mode);
            StringAssert.StartsWith("BREAK THEIR WILL · ", HudOf.ClockLine.text);
        }

        /// <summary>
        /// A match a new player can read (PLAN §12.18 phase 2): the start screen
        /// sets how hard the enemy is and the game plays at the rates measured
        /// for it; every card says what it buys; and a squad has a tag that
        /// says what it is, how many are left and what it is doing, on the
        /// pointer, when selected, and in red when it makes contact.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_start_screen_sets_the_enemy_cards_say_what_they_buy_and_squads_are_tagged()
        {
            yield return LoadAndDeploy();
            var screens = Object.FindAnyObjectByType<Screens>();
            Assert.AreEqual(Difficulty.Veteran, Root.Level);
            Assert.AreEqual(GameRoot.CostFor(Difficulty.Veteran), Root.Options.MusterCost);
            Assert.AreEqual(GameRoot.RateFor(MatchLength.Standard), Root.Options.MoraleRate);
            Assert.Greater(GameRoot.CostFor(Difficulty.Recruit), GameRoot.CostFor(Difficulty.Veteran));
            Assert.Greater(GameRoot.CostFor(Difficulty.Veteran), GameRoot.CostFor(Difficulty.Elite));
            foreach (var id in new[] { "level-recruit", "level-veteran", "level-elite" })
                Assert.IsTrue(screens.Buttons.ContainsKey(id), $"the start screen has no {id} button");
            // A press as the panel delivers it: the button's own click.
            void Press(UnityEngine.UIElements.Button b)
            {
                using var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled();
                e.target = b;
                b.SendEvent(e);
            }
            screens.ToMenu();
            Press(screens.Buttons["level-elite"]);
            Press(screens.Buttons["len-long"]);
            Assert.IsTrue(screens.Buttons["level-elite"].ClassListContains("on") && !screens.Buttons["level-veteran"].ClassListContains("on"));
            screens.Deploy(); screens.Skip();
            yield return null;
            Assert.AreEqual(Difficulty.Elite, Root.Level);
            Assert.AreEqual(GameRoot.CostFor(Difficulty.Elite), Root.Options.MusterCost, "the level chosen is not the match's");
            Assert.AreEqual(GameRoot.RateFor(MatchLength.Long), Root.Options.MoraleRate);
            screens.ToMenu();
            Press(screens.Buttons["level-veteran"]);
            Press(screens.Buttons["len-standard"]);
            screens.Deploy(); screens.Skip();
            RaiseFirst(Side.Us);
            yield return null;

            // Every card of both decks says what it buys; a squad's line is its kit's.
            var hud = HudOf;
            foreach (var side in new[] { Side.Us, Side.Vc })
                foreach (var card in Deck.For(side))
                {
                    string line = CardText.Line(card, side);
                    Assert.Greater(line.Length, 12, $"{card.Id} says nothing of what it buys");
                    var kit = Arms.For(card.Id);
                    if (kit == null) continue;
                    StringAssert.StartsWith($"{kit.Men.Length} M", line, $"{card.Id}: the line does not begin with its men");
                    StringAssert.Contains($"{kit.Reach:0} M", line);
                    Assert.AreEqual(card.Pips, kit.Men.Length, $"{card.Id}: its pips are not its men");
                }
            StringAssert.Contains("RIFLE SQUAD", hud.Describe(Deck.Find(Side.Us, "us-rifle")));

            // A squad's tag: on the pointer, and while it is the selected one.
            var st = Root.Driver.State;
            Root.Paused = true;
            var man = st.Men.First(m => m.Alive && m.Side == Side.Us);
            Root.CameraRig.Focus((float)man.X, instant: true);
            hud.Tags.Pointer = new Vector2(-5000, -5000);
            yield return null; yield return null;
            var tag = hud.Tags.Of(man.Squad);
            Assert.IsTrue(tag == null || tag.style.display.value == UnityEngine.UIElements.DisplayStyle.None, "a squad nobody is pointing at is tagged");
            var cmd = Object.FindAnyObjectByType<Commander>();
            Assert.IsTrue(cmd.SelectSquad(man.Squad));
            yield return null; yield return null;
            tag = hud.Tags.Of(man.Squad);
            Assert.IsNotNull(tag, "the selected squad has no tag");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, tag.style.display.value);
            int alive = st.Men.Count(m => m.Alive && m.Squad == man.Squad), raised = st.Men.Count(m => m.Squad == man.Squad);
            StringAssert.StartsWith($"{CardText.SquadName(st.Squads[man.Squad])} {alive}/{raised} · ", tag.text);
            StringAssert.Contains(SquadTags.Doing(st, st.Squads[man.Squad], Squads.Roster(st, man.Squad)), tag.text);
            cmd.Clear();
            yield return null; yield return null;
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, tag.style.display.value, "the tag stayed when the selection went");
            // On the pointer: the middle of the man, in the panel.
            var cam = Root.CameraRig.Camera;
            var (mx, mz) = Root.Driver.Position(man.Id);
            var vp = cam.WorldToViewportPoint(Coords.World(mx, mz, (float)Root.Ground.HeightAt(mx, mz) + 0.6f));
            var layer = tag.parent;
            hud.Tags.Pointer = new Vector2(vp.x * layer.resolvedStyle.width, (1 - vp.y) * layer.resolvedStyle.height);
            yield return null; yield return null;
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, tag.style.display.value, "pointing at a squad did not tag it");
            hud.Tags.Pointer = null;
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator Every_card_of_both_decks_arms_places_and_changes_the_simulation()
        {
            foreach (var side in new[] { Side.Us, Side.Vc })
            {
                yield return LoadAndDeploy(side);
                var hud = HudOf;
                var dep = Object.FindAnyObjectByType<Deployer>();
                var st = Root.Driver.State;
                Root.Driver.FastForward(20);
                foreach (var card in Deck.For(side))
                {
                    var view = hud.Cards.Single(c => c.Card == card);
                    // (A card this match has not got is not shown, and not played: NAPALM on the forest, on the firebase.
                    // StrikeTests plays it where there is a forest.)
                    if (!Deck.Has(st, side, card)) { Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, view.resolvedStyle.display, $"{card.Id} shown in a match without it"); continue; }
                    st.Cp[(int)side] = 500;
                    st.CardCooldown[(int)side][card.Index] = 0;           // (the rifle squad was raised at the start: RaiseFirst)
                    foreach (var m in st.Men) if (m.Alive) m.Pin = 0.6;     // so a medevac has pin to take away
                    // Room under the force cap, through the sim's own kill: buying
                    // every unit card in a row reaches the cap or not depending on
                    // how many died in this seed's match, which made this test pass
                    // or fail by the clock.
                    if (card.Pips > 0)
                        foreach (var m in st.Men.Where(m => m.Alive && m.Side == side).ToList())
                        {
                            if (Match.AliveCount(st, side) < Tune.ForceCap) break;
                            Combat.Kill(st, m);
                        }
                    yield return null;
                    Assert.IsNull(Deck.Blocked(st, side, card), $"{card.Id} blocked");
                    Assert.IsFalse(view.Poor, $"{card.Id} dimmed with 500 CP");

                    Assert.IsTrue(dep.Arm(card), $"{card.Id} would not arm");
                    yield return null;
                    Assert.IsTrue(view.IsArmed, $"{card.Id} armed but its card does not show it");

                    int men = st.Men.Count, areaEvents = st.Events.Count(e => e.Kind == EventKind.AreaStart);
                    int thrown = st.Events.Count(e => e.Kind == EventKind.GrenadeThrown && e.Side == side);
                    double morale = st.Morale[(int)side], pin = st.Men.Where(m => m.Alive && m.Side == side).Sum(m => m.Pin);
                    int lane = 1;
                    double x = side == Side.Us ? 10 : -10;
                    if (card == Deck.Grenades(side))
                    {
                        // Thrown by whoever is nearest, so played a few paces in front of one of the side's men.
                        var by = st.Men.First(m => m.Alive && m.Side == side && m.Grenades > 0 && m.High == 0);
                        lane = System.Math.Abs(by.Z - Tune.Lanes[0]) < System.Math.Abs(by.Z - Tune.Lanes[1]) ? 0 : 1;
                        x = by.X + Combat.Advance(st, side) * 6;
                    }
                    Assert.IsTrue(dep.Place(lane, x), $"{card.Id} would not place");
                    Root.Driver.FastForward(1);
                    yield return null;

                    // (What it costs in this match: the air strike's price is its rule's, MatchOptions.Strike.)
                    Assert.AreEqual(500 - Deck.CostOf(st, card), st.Cp[(int)side], 1.0, $"{card.Id}: CP not spent");
                    bool changed = st.Men.Count > men
                                   || st.Events.Count(e => e.Kind == EventKind.AreaStart) > areaEvents
                                   || st.Morale[(int)side] > morale
                                   || st.Events.Count(e => e.Kind == EventKind.GrenadeThrown && e.Side == side) > thrown
                                   || st.Men.Where(m => m.Alive && m.Side == side).Sum(m => m.Pin) < pin - 0.1;
                    Assert.IsTrue(changed, $"{card.Id} took its CP and changed nothing in the simulation");
                    Assert.Greater(view.Cooling, 0f, $"{card.Id} shows no cooldown after being played");
                    Assert.IsFalse(view.IsArmed, $"{card.Id} still armed after placing");

                    // Poor: with no CP the card dims.
                    st.Cp[(int)side] = 0;
                    yield return null;
                    Assert.IsTrue(view.Poor, $"{card.Id} not dimmed with 0 CP");
                }
            }
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator Field_orders_advance_on_what_the_player_does()
        {
            yield return LoadAndDeploy(Side.Vc);
            var hud = HudOf;
            var dep = Object.FindAnyObjectByType<Deployer>();
            var st = Root.Driver.State;
            yield return null;
            StringAssert.StartsWith("ORDERS 1/5", hud.OrdersLine.text);

            st.Cp[(int)Side.Vc] = 500;
            dep.Arm(Deck.Find(Side.Vc, "vc-cell"));
            dep.Place(0, -30);
            Root.Driver.FastForward(1);
            yield return null;
            StringAssert.StartsWith("ORDERS 2/5 — SET PUNJI STAKES IN THEIR PATH [Q]", hud.OrdersLine.text,
                "deploying a cell did not complete the first order");

            dep.Arm(Deck.Find(Side.Vc, "vc-punji"));
            dep.Place(0, 0);
            Root.Driver.FastForward(1);
            yield return null;
            StringAssert.StartsWith("ORDERS 3/5", hud.OrdersLine.text, "setting punji did not complete the second order");
        }

        [UnityTest, Category("UIAudit")]
        public IEnumerator The_screens_from_start_to_ending_and_the_replay_is_the_same_match()
        {
            yield return LoadAndDeploy(Side.Us);
            var screens = Object.FindAnyObjectByType<Screens>();

            // Settings: open, change quality both ways, resume.
            screens.OpenSettings(); yield return null;
            Assert.AreEqual(FlowState.Paused, screens.State);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, screens.SettingsPanel.resolvedStyle.display);
            screens.SetQuality(QualityTier.Low); yield return null;
            Assert.Less(GameSettings.RuntimeRenderScale, 0.8f, "low quality did not lower the render scale");
            screens.SetQuality(QualityTier.High); yield return null;
            Assert.AreEqual(1f, GameSettings.RuntimeRenderScale, 0.001f);
            screens.SetVolume("music", 0.25f);
            Assert.AreEqual(0.25f, Root.Settings.Music, 0.001f, "the music slider changed nothing");
            screens.Resume(); yield return null;
            Assert.AreEqual(FlowState.Playing, screens.State);
            Assert.IsFalse(Root.Paused);

            // Play the match out with an order and a card, then the ending. The
            // CP is earned, not written: anything done to the state outside the
            // command log is, correctly, not in the replay — the first version
            // of this test set CP by hand and the replay could not afford the
            // artillery the original bought.
            var cmd = Object.FindAnyObjectByType<Commander>();
            Root.Driver.FastForward(200);
            cmd.Cycle(); cmd.Give(Order.Hold);
            var smoke = Deck.Find(Side.Us, "us-smoke");
            for (int i = 0; i < 4000 && Root.Driver.State.Cp[(int)Side.Us] < smoke.Cost; i++) Root.Driver.FastForward(1);
            Assert.GreaterOrEqual(Root.Driver.State.Cp[(int)Side.Us], smoke.Cost, "never had 10 CP to spend");
            var dep = Object.FindAnyObjectByType<Deployer>();
            dep.Arm(smoke); dep.Place(1, 10);
            Root.Driver.FastForward(Tune.MaxTicks);
            var st = Root.Driver.State;
            Assert.IsTrue(st.Over, "the match did not end inside the cap");
            uint finalHash = Parity.Hash(st, 0);
            int finalTick = st.Tick;
            screens.ShowEnding(st); yield return null;
            Assert.AreEqual(FlowState.Over, screens.State);
            Assert.AreEqual(st.Winner == Side.Us ? "THE LINE HELD" : st.Winner == Side.Vc ? "THE WIRE IS BREACHED" : "NEITHER SIDE BROKE",
                            screens.Outcome);
            // (Two: his first squad, raised at the start as the firebase has him do, and the smoke.)
            StringAssert.Contains("CARDS PLAYED 2", screens.Report.text, "the after-action report missed the card played");
            StringAssert.Contains("ORDERS GIVEN 1", screens.Report.text);

            // The replay: the same seed and command log must be the same match,
            // to the bit, at the same tick.
            screens.WatchReplay(); yield return null;
            Assert.IsTrue(Root.Driver.IsReplay);
            Assert.AreEqual(FlowState.Playing, screens.State);
            Assert.IsFalse(Object.FindAnyObjectByType<Commander>().enabled, "the player can command a replay");
            Root.Driver.FastForward(Tune.MaxTicks);
            Assert.AreEqual(finalTick, Root.Driver.State.Tick, "the replay ended on a different tick");
            Assert.AreEqual(finalHash, Parity.Hash(Root.Driver.State, 0), "the replay is not the same match");

            screens.ToMenu(); yield return null;
            Assert.AreEqual(FlowState.Start, screens.State);
            Assert.IsFalse(HudOf.Visible, "the HUD shows over the start screen");
        }

        /// <summary>
        /// DIG IN (PLAN §12.172): a place chosen, a trench built and taken back and built again, the battle fought on ground
        /// with it dug, and the plain operation afterwards on the map as it is. The editor's saved campaign is put back.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator A_trench_is_dug_from_the_campaign_and_is_there_in_the_battle()
        {
            string kept = PlayerPrefs.HasKey(CampaignStore.Key) ? PlayerPrefs.GetString(CampaignStore.Key) : null;
            try
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync("Main");
#endif
                yield return null;
                var screens = Object.FindAnyObjectByType<Screens>();
                screens.OpenCampaign(); screens.NewCampaign(); screens.OpenDigIn();
                Assert.AreEqual(FlowState.DigIn, screens.State);
                var c = screens.Campaign;
                int had = c.Supplies[0];
                Assert.IsFalse(screens.Buttons["dig-trench"].enabledSelf, "a trench offered with no place chosen");
                var at = CampaignWorks.Sites(c).First(s => CampaignWorks.Blocked(c, s, WorkKind.Trench) == null && s.Is == CoverKind.Crater);
                screens.ChooseSite(at.Lane, at.X);
                Assert.IsTrue(screens.Buttons["dig-trench"].enabledSelf);
                screens.BuildWork(WorkKind.Trench);
                Assert.AreEqual(had - CampaignWorks.Cost(WorkKind.Trench), c.Supplies[0]);
                screens.TakeBack();
                Assert.AreEqual(had, c.Supplies[0]); Assert.AreEqual(0, CampaignWorks.Of(c, Side.Us).Count);
                screens.BuildWork(WorkKind.Trench);

                double open = Root.Ground.HeightAt(at.X, at.Z);
                screens.FightCampaign();
                yield return null;
                var st = Root.Driver.State;
                Assert.AreEqual(WorkKind.Trench, st.Cover[at.Cover].Work, "not in the match");
                Assert.AreEqual(CoverKind.Trench, st.Cover[at.Cover].Kind);
                Assert.IsTrue(Root.Ground.Trenches.Any(t => System.Math.Abs(t.X - at.X) < 0.01 && System.Math.Abs(t.Z - at.Z) < 0.01), "not dug into the ground");
                Assert.AreNotEqual(open, Root.Ground.HeightAt(at.X, at.Z), "the ground is as it was");
                Assert.AreEqual(st.Cover.Count, Works.On(Root.WorldMap, Root.Options.Built).Count, "the world and the match differ");

                // And an operation of its own is on the map as it is.
                screens.ToMenu(); screens.ChooseScenario(Scenarios.Firebase); screens.Deploy();
                yield return null;
                Assert.AreEqual("", Root.WorldWorks);
                Assert.AreEqual(open, Root.Ground.HeightAt(at.X, at.Z), 1e-9);
            }
            finally
            {
                if (kept != null) PlayerPrefs.SetString(CampaignStore.Key, kept); else PlayerPrefs.DeleteKey(CampaignStore.Key);
            }
        }

        /// <summary>
        /// The campaign's screens (PLAN §12.76): open it, begin a new one, buy a perk by its button's action, fight the
        /// first battle with the campaign's deck and doctrine, and at its end be paid, kept and sent on. The editor's own
        /// saved campaign is put back afterwards.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator The_campaign_is_opened_bought_for_fought_and_kept()
        {
            string kept = PlayerPrefs.HasKey(CampaignStore.Key) ? PlayerPrefs.GetString(CampaignStore.Key) : null;
            try
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync("Main");
#endif
                yield return null;
                var screens = Object.FindAnyObjectByType<Screens>();
                screens.OpenCampaign();
                Assert.AreEqual(FlowState.Campaign, screens.State);
                screens.NewCampaign();
                var c = screens.Campaign;
                Assert.AreEqual(0, c.Battle);
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, screens.CampaignPanel.style.display.value, "the campaign screen is not shown");
                Assert.IsFalse(screens.Hud.Visible, "the HUD over the campaign screen");

                screens.OpenRequisition();
                Assert.AreEqual(FlowState.Requisition, screens.State);
                Assert.IsFalse(screens.Buttons["perk-us-fire-mission"].enabledSelf, "a second tier open with nothing in its branch");
                Assert.IsFalse(screens.Buttons["perk-vc-night"].parent.style.display == UnityEngine.UIElements.DisplayStyle.Flex, "the VC's tree shown for an American battle");
                screens.BuyPerk("us-sights");
                CollectionAssert.Contains(c.UsPerks, "us-sights");
                Assert.IsTrue(screens.Buttons["perk-us-sights"].ClassListContains("on"), "bought, and not shown bought");
                Assert.IsTrue(screens.Buttons["perk-us-fire-mission"].enabledSelf == false, "a second tier with too little merit");

                screens.OpenCampaign();
                screens.FightCampaign();
                Assert.AreEqual(FlowState.Opening, screens.State);
                screens.Skip();
                var st = Root.Driver.State;
                Assert.AreSame(c, Root.Campaign);
                Assert.AreEqual("firebase", Root.Scenario.Id);
                Assert.IsFalse(Deck.Has(st, Side.Us, Deck.Find(Side.Us, "us-arty")), "the guns before FIRE MISSION");
                CollectionAssert.Contains(Root.Options.UsPerks, "us-sights");
                CollectionAssert.AreEqual(new[] { "vc-fieldcraft" }, Root.Options.VcPerks, "the enemy's doctrine did not keep pace");
                yield return null;

                // Won: paid, kept, and on to the next.
                st.Winner = Side.Us; st.Reason = "vc morale broke";
                screens.ShowEnding(st);
                Assert.AreEqual(1, c.Battle);
                Assert.AreEqual(Campaign.OpeningMerit - 1 + Campaign.WinMerit, c.Merit[0]);
                Assert.AreEqual("NEXT OPERATION", screens.Buttons["again"].text);
                StringAssert.Contains("MERIT +3", screens.Report.text);
                Assert.AreEqual(1, CampaignStore.Load().Battle, "not kept");
                screens.ShowEnding(st);
                Assert.AreEqual(1, c.Battle, "the same ending paid twice");
                screens.Again();
                Assert.AreEqual(FlowState.Campaign, screens.State);
                StringAssert.Contains("THE WIRE", screens.Buttons["camp-fight"].text);
            }
            finally
            {
                if (kept != null) PlayerPrefs.SetString(CampaignStore.Key, kept); else PlayerPrefs.DeleteKey(CampaignStore.Key);
            }
        }

        /// <summary>
        /// A whole campaign played through (Day 6 of PLAN §12.80, the audit's stage E): each of its operations in its
        /// order, fought as its side, on its own map, won, paid and sent on to the next, and at the end the campaign won.
        /// The editor's own saved campaign is put back afterwards.
        /// </summary>
        [UnityTest, Category("UIAudit")]
        public IEnumerator A_whole_campaign_is_played_through()
        {
            string kept = PlayerPrefs.HasKey(CampaignStore.Key) ? PlayerPrefs.GetString(CampaignStore.Key) : null;
            try
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync("Main");
#endif
                yield return null;
                var screens = Object.FindAnyObjectByType<Screens>();
                screens.OpenCampaign();
                screens.NewCampaign();
                var c = screens.Campaign;
                for (int b = 0; b < Campaign.Run.Length; b++)
                {
                    var (id, side) = Campaign.Run[b];
                    Assert.AreEqual(b, c.Battle);
                    StringAssert.Contains(Scenarios.ById(id).Title, screens.Buttons["camp-fight"].text, $"battle {b + 1}: the button names another");
                    screens.FightCampaign();
                    Assert.AreEqual(FlowState.Opening, screens.State, $"{id}: no briefing");
                    screens.Skip();
                    yield return null;
                    var st = Root.Driver.State;
                    Assert.AreEqual(id, Root.Scenario.Id);
                    Assert.AreEqual(side, Root.PlayerSide, $"{id} fought as the other side");
                    Assert.AreSame(Scenarios.ById(id).Map.Lanes, st.Lanes, $"{id} on another map's lanes");
                    Assert.Greater(st.Men.Count, 0, $"{id}: nobody on the field");
                    for (int k = 0; k < 20; k++) yield return null;
                    Assert.IsFalse(st.Over, $"{id} over before it was fought");
                    st.Winner = side; st.Reason = side == Side.Us ? "vc morale broke" : "us morale broke";
                    screens.ShowEnding(st);
                    Assert.AreEqual(b + 1, c.Battle, $"{id}: won, and not sent on");
                    screens.Again();
                    Assert.AreEqual(FlowState.Campaign, screens.State);
                }
                Assert.IsTrue(c.Over);
                Assert.AreEqual("THE CAMPAIGN IS WON", screens.Buttons["camp-fight"].text);
                Assert.IsFalse(screens.Buttons["camp-fight"].enabledSelf, "a campaign won, and still a battle to fight");
                int vcBattles = Campaign.Run.Count(r => r.Side == Side.Vc);
                Assert.AreEqual(Campaign.OpeningMerit + vcBattles * Campaign.WinMerit, c.Merit[1], $"the VC's {vcBattles} battles not paid");
            }
            finally
            {
                if (kept != null) PlayerPrefs.SetString(CampaignStore.Key, kept); else PlayerPrefs.DeleteKey(CampaignStore.Key);
            }
        }

        /// <summary>The radio's line for the Warfare 1944 rules' events (PLAN §12.76), from each side.</summary>
        [Test, Category("UIAudit")]
        public void The_radio_says_what_the_new_rules_did()
        {
            var e = new SimEvent { Kind = EventKind.LeaderDown, Side = Side.Us };
            Assert.AreEqual("RADIO — SQUAD LEADER DOWN", Hud.RadioLine(e, Side.Us));
            Assert.AreEqual("RADIO — THEIR LEADER IS DOWN", Hud.RadioLine(e, Side.Vc));
            Assert.AreEqual("RADIO — RTO DOWN. CALLS DELAYED", Hud.RadioLine(new SimEvent { Kind = EventKind.NetDown, Side = Side.Us }, Side.Us));
            StringAssert.Contains("LANE 2", Hud.RadioLine(new SimEvent { Kind = EventKind.Outflanked, Side = Side.Vc, Id = 1, Rounds = 1 }, Side.Us));
            Assert.IsNull(Hud.RadioLine(new SimEvent { Kind = EventKind.Outflanked, Side = Side.Vc, Id = 1, Rounds = 0 }, Side.Us), "a lane no longer turned said again");
            Assert.IsNull(Hud.RadioLine(new SimEvent { Kind = EventKind.Kill, Side = Side.Us }, Side.Us));
        }

    }
}
