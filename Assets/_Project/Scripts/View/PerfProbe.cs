using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LanesOfVietnam.Sim;
using LanesOfVietnam.View.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// A frame-time probe for the browser (PLAN §12.3's 4 ms sub-budget is
    /// measured "in a WebGL build, not the Editor"). With <c>?perf=1</c> in the
    /// page address the game deploys the US at once, fast-forwards into the
    /// fight (<c>&amp;ff=</c> ticks, default 600) and logs to the console every
    /// five seconds: frame time (mean, median, 95th percentile), what each of
    /// the game's own systems cost (the simulation, the men, the fighting's
    /// effects, the interface), how many frames ran long and how many of those
    /// had a garbage collection or a tick of the simulation in them.
    ///
    /// <c>&amp;off=a,b</c> switches parts of the frame off, so what each costs
    /// is the difference between two runs of one build: <c>post</c>, <c>aa</c>,
    /// <c>bloom</c>, <c>shadows</c>, <c>soft</c> (hard shadows), <c>cookie</c>
    /// (the clouds' shadows), <c>depth</c> (the depth texture), <c>hdr</c>,
    /// <c>aniso</c> (anisotropic filtering; <c>anisotex</c> leaves each texture
    /// its own level, <c>anisoforce</c> forces every texture up), <c>hud</c>, <c>combat</c> (or a part of it:
    /// <c>shake</c>, <c>flash</c>, <c>smoke</c>, <c>glow</c>, <c>marks</c>), and <c>mat:name</c> (every
    /// renderer whose material's name contains it: <c>mat:Ground</c>, which is
    /// how the ground was found to be most of the frame). <c>&amp;scale=0.8</c>
    /// sets the render scale, <c>&amp;speed=3</c> the match's, and
    /// <c>&amp;card=us-arty</c> holds a card, as a player choosing where to
    /// put it does.
    /// </summary>
    public sealed class PerfProbe : MonoBehaviour
    {
        /// <summary>Measuring: AutoQuality leaves the resolution alone while it does.</summary>
        public static bool Running { get; private set; }

        public static string Param(string key)
        {
            string url = Application.absoluteURL ?? "";
            int q = url.IndexOf('?');
            if (q < 0) return null;
            foreach (var kv in url.Substring(q + 1).Split('&'))
            {
                int e = kv.IndexOf('=');
                if (e > 0 && kv.Substring(0, e) == key) return kv.Substring(e + 1);
                if (e < 0 && kv == key) return "";
            }
            return null;
        }

        private static float Number(string key, float otherwise)
            => float.TryParse(Param(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : otherwise;

        /// <summary>Switch off what <c>off=</c> names. Returns what it did, for the log.</summary>
        private static string SwitchOff(GameRoot root, string list)
        {
            var done = new List<string>();
            var cam = root.CameraRig.Camera;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            var pipeline = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            var sun = RenderSettings.sun != null ? RenderSettings.sun : FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            foreach (string what in (list ?? "").Split(',').Where(s => s.Length > 0))
            {
                switch (what)
                {
                    case "post": camData.renderPostProcessing = false; break;
                    case "aa": camData.antialiasing = AntialiasingMode.None; break;
                    case "bloom":
                        foreach (var v in FindObjectsByType<Volume>())
                            if (v.profile.TryGet<Bloom>(out var bloom)) bloom.active = false;
                        break;
                    case "shadows": if (pipeline != null) pipeline.shadowDistance = 0f; break;
                    case "soft": if (sun != null) sun.shadows = LightShadows.Hard; break;
                    case "cookie":
                        foreach (var c in FindObjectsByType<CloudShadows>()) c.enabled = false;
                        if (sun != null) sun.cookie = null;
                        break;
                    case "depth":
                        if (pipeline != null) pipeline.supportsCameraDepthTexture = false;
                        camData.requiresDepthOption = CameraOverrideOption.Off;
                        break;
                    case "hdr": cam.allowHDR = false; break;
                    // Anisotropic filtering: none at all, and each texture's own level rather than every texture's forced up.
                    case "aniso": QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; break;
                    case "anisotex": QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; break;
                    case "anisoforce": QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; break;
                    case "hud": foreach (var h in FindObjectsByType<Hud>()) h.SetVisible(false); break;
                    // The fighting's effects, a part at a time: the camera's shake at a blast, a blast's light on the
                    // ground, the smoke and dust, the flashes and tracers, the marks left on the ground.
                    case "shake": if (root.CameraRig != null) root.CameraRig.NoShake = true; break;
                    case "flash": case "smoke": case "glow": case "marks":
                        string part = what == "flash" ? "shell flash" : what == "smoke" ? "combat smoke" : what == "glow" ? "combat light" : "ground marks";
                        foreach (var c in FindObjectsByType<CombatView>())
                            foreach (Transform child in c.transform)
                                if (child.name.StartsWith(part)) child.gameObject.SetActive(false);
                        break;
                    // What a call-in brings: the jet, its bombs' flight is left; the helicopter.
                    case "aircraft": foreach (var c in FindObjectsByType<CombatView>()) c.NoAircraft = true; break;
                    // The tower drawn whole, whatever is done to it.
                    case "tower": foreach (var t in FindObjectsByType<TowerView>()) t.Off = true; break;
                    case "combat":
                        // (The component and what it draws, not its object: that is the game's own.)
                        foreach (var c in FindObjectsByType<CombatView>())
                        {
                            c.enabled = false;
                            foreach (Transform child in c.transform)
                                if (child.name.StartsWith("combat") || child.name.StartsWith("ground marks") || child.name.StartsWith("shell flash"))
                                    child.gameObject.SetActive(false);
                        }
                        break;
                    default:
                        if (what.StartsWith("ui:"))
                        {
                            // One part of the interface, by its element's name: ui:strip, ui:plates, ui:squad-tags, ui:topbar, ui:bottombar.
                            int hidden = 0;
                            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>())
                                foreach (var el in UnityEngine.UIElements.UQueryExtensions.Query(doc.rootVisualElement, what.Substring(3)).ToList())
                                { el.style.display = UnityEngine.UIElements.DisplayStyle.None; hidden++; }
                            done.Add($"{what} ({hidden} elements)");
                            continue;
                        }
                        if (!what.StartsWith("mat:")) continue;
                        string name = what.Substring(4);
                        int n = 0;
                        foreach (var r in FindObjectsByType<Renderer>())
                            if (r.sharedMaterial != null && r.sharedMaterial.name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) { r.enabled = false; n++; }
                        done.Add($"{what} ({n} renderers)");
                        continue;
                }
                done.Add(what);
            }
            return done.Count == 0 ? "" : " off: " + string.Join(", ", done) + ";";
        }

        private IEnumerator Posted(GameRoot root)
        {
            for (int k = 0; k < 40; k++)
            {
                yield return new WaitForSecondsRealtime(1f);
                var st = root.Driver.State;
                int ladder = 0, climbing = 0, up = 0;
                float y = 0;
                foreach (var m in st.Men)
                {
                    if (!m.Alive || st.Squads[m.Squad].Post < 0) continue;
                    var f = root.ArmyView.FigureOf(m.Id);
                    if (m.Climb != 0) { ladder++; if (f != null && f.Animator.GetBool("Ladder")) climbing++; }
                    else if (m.High > 0) { up++; if (f != null) y = f.transform.position.y; }
                }
                Debug.Log($"[LOV] post: tick {st.Tick}, on the ladder {ladder} (in the climb {climbing}), up {up} (drawn at y {y:F1})");
            }
        }

        private IEnumerator Start()
        {
            Running = true;
            var root = GameRoot.Instance;
            yield return null;
            var screens = FindAnyObjectByType<Screens>();
            // (The scenario the address named, if it named one: `?perf=1&scenario=first-light`.)
            if (screens != null) { screens.ChooseScenario(root.Scenario); screens.ChooseSide(Side.Us); screens.Deploy(); screens.Skip(); }
            int ff = int.TryParse(Param("ff"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 600;
            // post=us-sniper (with a short ff): a squad sent up the watchtower in the build itself, and what is drawn
            // of it said once a second: MatchOptions.Vantage, PLAN §12.35.
            string post = Param("post");
            if (post != null)
            {
                root.Driver.State.Cp[0] = 100;
                root.Driver.Match.Issue(Command.BuyTo(Side.Us, post, 0));
                StartCoroutine(Posted(root));
            }
            // rebuild=3: the world taken down and built again that many times (M0's gate: what three changes of operation
            // leave behind), the heap and the meshes said before and after.
            if (int.TryParse(Param("rebuild"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rebuilds) && rebuilds > 0)
            {
                long Heap() => UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                yield return null; yield return null;
                System.GC.Collect();
                long heap0 = Heap(); int meshes0 = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                string Count() => $"materials {Resources.FindObjectsOfTypeAll<Material>().Length}, textures {Resources.FindObjectsOfTypeAll<Texture>().Length}, objects {Resources.FindObjectsOfTypeAll<GameObject>().Length}, components {Resources.FindObjectsOfTypeAll<Component>().Length}, mono {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:F1} MB";
                string count0 = Count();
                for (int k = 0; k < rebuilds; k++)
                {
                    root.BuildWorld(root.WorldMap);
                    yield return null; yield return null;
                }
                System.GC.Collect();
                yield return null;
                long heap1 = Heap(); int meshes1 = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                Debug.Log($"[LOV] perf: world rebuilt {rebuilds} times: heap {heap0 / 1048576.0:F1} -> {heap1 / 1048576.0:F1} MB, meshes {meshes0} -> {meshes1}, the world's own {root.WorldMeshes}; before: {count0}; after: {Count()}");
            }
            // call=us-smoke:1:0 (card:lane:x, as a capture's, without its tick): a call made as the fast-forward
            // ends, to see in the build what a capture sees in the editor.
            string call = Param("call");
            root.Driver.FastForward(ff);
            if (call != null)
            {
                var c = call.Split(':');
                var side = c[0].StartsWith("us-") ? Side.Us : Side.Vc;
                var callCard = Deck.Find(side, c[0]);
                if (callCard != null)
                {
                    root.Driver.State.Cp[(int)side] = System.Math.Max(root.Driver.State.Cp[(int)side], Deck.CostOf(root.Driver.State, callCard));
                    double cx = c.Length > 2 ? double.Parse(c[2], CultureInfo.InvariantCulture) : 0;
                    root.Driver.Match.Issue(Command.Buy(side, callCard.Id, c.Length > 1 ? int.Parse(c[1], CultureInfo.InvariantCulture) : 0, cx));
                    root.CameraRig.Focus((float)cx, instant: true);
                    Debug.Log($"[LOV] perf: called {call}");
                    // downed=1: a medevac so called brought down three seconds out (Shootdown.Force), and run on until it
                    // has struck: what its fall, its fire and its smoke cost.
                    if (Param("downed") == "1" && callCard.Id == "us-medevac")
                    {
                        root.Driver.FastForward(1);
                        var relief = root.Driver.State.Areas.Find(a => a.Kind == AreaKind.Relief && a.Call == Inbound.Dustoff);
                        if (relief != null && relief.Wait > Tune.ShootdownAt + 1) root.Driver.FastForward(relief.Wait - Tune.ShootdownAt - 1);
                        bool down = relief != null && Shootdown.Force(root.Driver.State, relief, limp: false);
                        if (down) root.Driver.FastForward(Tune.CrashTicks);
                        Debug.Log($"[LOV] perf: the medevac {(down ? "brought down" : "not brought down")}");
                    }
                }
            }
            // towerfall=1: the watchtower brought down as the fast-forward ends, the camera on it (MatchOptions.Destruction,
            // PLAN §12.51): what its fall and its dust cost; towerfrom=degrees, the side the burst is on; towerbuckle=1 or 0,
            // broken at its first girt or over whole (left out, its dice say).
            if (Param("towerfall") == "1")
            {
                string buckle = Param("towerbuckle");
                bool fell = TowerView.Bring(root.Driver.State, Number("towerfrom", 0f), buckle == null ? (bool?)null : buckle == "1");
                if (root.Dressing != null) root.CameraRig.Focus(root.Dressing.TowerFoot.x, instant: true);
                Debug.Log($"[LOV] perf: the tower {(fell ? "brought down" : "not brought down")}");
            }
            yield return null;
            string off = SwitchOff(root, Param("off"));
            // look=high (ground, along): the frame time in another of the camera's views; zoom=1.5, as far in as that.
            if (CameraRig.LookNamed(Param("look")) is CameraRig.Look look) { root.CameraRig.SetLook(look, instant: true); off += $" view {look};"; }
            float zoomIn = Number("zoom", -1f);
            if (zoomIn >= 0) { root.CameraRig.SetZoom(zoomIn, instant: true); off += $" zoom {zoomIn:F2};"; }
            // pan=12: the camera swept along the line and back at that many metres a second, the whole run: what panning
            // costs, and whether a frame is held up as new ground comes into view. And the camera's own steadiness: the
            // most its height changed in one frame, and the most it was ever off its own path. That is the middle of three
            // frames set against the straight line between the other two, so a frame that ran long (and so moved the
            // camera further) is not counted as a jolt, and nor is the turn at either end of the sweep.
            float pan = Number("pan", 0f);
            float panT = 0f, maxDy = 0f, maxOff = 0f;
            Vector2 before = new Vector2(float.NaN, 0f), last = new Vector2(float.NaN, 0f);
            float scale = Number("scale", 0f);
            if (scale > 0 && QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp) { urp.renderScale = scale; off += $" render scale {scale:F2};"; }
            root.Speed = Mathf.Clamp(Number("speed", 1f), 1f, 3f);
            string card = Param("card");
            var deployer = FindAnyObjectByType<Deployer>();
            var held = card != null ? Deck.For(Side.Us).FirstOrDefault(c => c.Id == card) : null;
            var hud = FindAnyObjectByType<Hud>();
            var combat = FindAnyObjectByType<CombatView>();
            Debug.Log($"[LOV] perf: fast-forwarded {ff} ticks;{off} {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceVersion}), " +
                      $"{Screen.width}x{Screen.height}");
            var frames = new List<float>();
            var ticked = new List<bool>();
            var collected = new List<bool>();
            float army = 0, sim = 0, fx = 0, ui = 0, t0 = Time.realtimeSinceStartup;
            int stepped = 0, tick = root.Driver.State.Tick, gcs = System.GC.CollectionCount(0);
            bool tickedLast = false, collectedLast = false;
            while (true)
            {
                // A card in hand, the pointer moving along the lane: what choosing where to put it costs.
                if (held != null && deployer != null) deployer.Hold(held, 0, root.CameraRig.X + Mathf.Sin(Time.realtimeSinceStartup) * 20f);
                if (pan > 0)
                {
                    // Out and back between the ends of the pan, as a hand would: a triangle wave at the pace asked for.
                    panT += Time.unscaledDeltaTime;
                    float span = 2f * CameraRig.PanLimit, along = Mathf.PingPong(panT * pan, span);
                    root.CameraRig.Focus(-CameraRig.PanLimit + along, instant: true);
                }
                yield return null;
                var now = new Vector2(root.CameraRig.X, root.CameraRig.transform.position.y);
                if (!float.IsNaN(last.x))
                {
                    maxDy = Mathf.Max(maxDy, Mathf.Abs(now.y - last.y));
                    if (!float.IsNaN(before.x) && (last.x - before.x) * (now.x - last.x) > 0f)
                    {
                        float along = (last.x - before.x) / (now.x - before.x);
                        maxOff = Mathf.Max(maxOff, Mathf.Abs(last.y - Mathf.Lerp(before.y, now.y, along)));
                    }
                }
                before = last;
                last = now;
                // The time read here is the last frame's, start to start: set it against what that frame did.
                frames.Add(Time.unscaledDeltaTime * 1000f);
                ticked.Add(tickedLast);
                collected.Add(collectedLast);
                army += root.ArmyView.LastDrawMs;
                sim += root.LastSimMs;
                if (combat != null) fx += combat.LastMs;
                if (hud != null) ui += hud.LastMs;
                stepped += root.ArmyView.Stepped;
                tickedLast = root.Driver.State.Tick != tick;
                tick = root.Driver.State.Tick;
                int gc = System.GC.CollectionCount(0);
                collectedLast = gc != gcs;
                gcs = gc;
                if (Time.realtimeSinceStartup - t0 < 5f) continue;
                int n = frames.Count;
                var sorted = new List<float>(frames);
                sorted.Sort();
                float median = sorted[n / 2];
                // A long frame: half as long again as the usual one, and a frame of a 120 Hz screen missed.
                int longFrames = 0, longWithGc = 0, longWithTick = 0, gcFrames = 0;
                for (int i = 0; i < n; i++)
                {
                    if (collected[i]) gcFrames++;
                    if (frames[i] < median * 1.5f) continue;
                    longFrames++;
                    if (collected[i]) longWithGc++;
                    if (ticked[i]) longWithTick++;
                }
                var st = root.Driver.State;
                Debug.Log($"[LOV] perf: {n} frames, mean {frames.Average():F1} ms, median {median:F1}, " +
                          $"p95 {sorted[(int)(n * 0.95f)]:F1}, max {sorted[n - 1]:F0}; long {longFrames} ({longWithGc} with a collection, {longWithTick} with a tick), " +
                          $"collections {gcFrames}; sim {sim / n:F2} ms a frame, army view {army / n:F2}, combat view {fx / n:F2}, hud {ui / n:F2}; " +
                          $"men {st.Men.Count} ({st.Men.Count(m => m.Alive)} alive), {stepped / (float)n:F1} stepped a frame, events {st.Events.Count}; tick {st.Tick}" +
                          (combat != null ? $"; drawn now: puffs {combat.Puffs}, blasts {combat.Explosions}, flashes {combat.Flashes}; areas {st.Areas.Count} ({string.Join(" ", st.Areas.Select(a => $"{a.Kind}@{a.X:F0},{a.Z:F0} wait {a.Wait} left {a.Ticks}"))})" : "") +
                          (pan > 0 ? $"; camera height: most in a frame {maxDy * 1000f:F1} mm, off its path at most {maxOff * 1000f:F2} mm" : ""));
                maxDy = maxOff = 0f;
                frames.Clear(); ticked.Clear(); collected.Clear();
                army = sim = fx = ui = 0; stepped = 0;
                t0 = Time.realtimeSinceStartup;
            }
        }
    }
}
