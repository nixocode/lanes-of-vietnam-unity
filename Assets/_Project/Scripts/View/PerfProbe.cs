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
    /// how the ground was found to be most of the frame; <c>shader:name</c> the same by the shader's name). <c>&amp;scale=0.8</c>
    /// sets the render scale, <c>&amp;speed=3</c> the match's, and
    /// <c>&amp;card=us-arty</c> holds a card, as a player choosing where to
    /// put it does. The stress match (<c>&amp;stress=1</c>) takes <c>off=</c> too, and
    /// <c>&amp;drop=1.4</c> (the battle view's drop in place of the map's) and
    /// <c>&amp;uiwatch=1</c> (what the interface changed, beside each long frame).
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

        /// <summary>
        /// A man of the player's put <paramref name="by"/> metres behind an enemy squad, on its lane's own line: round their
        /// flank, without the walk. In his own lane if he can be, else the next; the hindmost squad there with nobody that near
        /// behind it, so nobody comes on at him from the other way. False if there is none. For `behind=` and SneakTests; the
        /// game never does it.
        /// </summary>
        public static bool Behind(SimState st, int id, double by)
        {
            var m = st.Men[id];
            double ahead = Combat.Advance(st, m.Side);
            for (int k = 0; k < st.Lanes.Length; k++)
            {
                int lane = (Crossing.Lane(st, m) + k) % st.Lanes.Length;
                double best = double.NegativeInfinity;
                foreach (var sq in st.Squads)
                {
                    if (sq.Side == m.Side || sq.Lane != lane || !Squads.AnyAlive(st, sq.Id)) continue;
                    double at = st.Men.Where(e => e.Alive && e.Squad == sq.Id).Max(e => e.X * ahead) + by;
                    bool room = at <= st.HalfLength - 1 && !st.Men.Any(e => e.Alive && e.Side != m.Side && Crossing.Lane(st, e) == lane && System.Math.Abs(e.X * ahead - at) < by - 0.5);
                    if (room) best = System.Math.Max(best, at);
                }
                if (double.IsInfinity(best)) continue;
                // (Clear of a trench or a wall: into one is a climb, and a climb is heard.)
                while (best < st.HalfLength - 1 && st.Cover.Any(c => Fieldcraft.In(best * ahead, st.Lanes[lane], c))) best += 0.5;
                m.X = best * ahead;
                m.Z = st.Lanes[lane];
                return true;
            }
            return false;
        }

        /// <summary>A tripwire of the enemy's laid <paramref name="ahead"/> metres up the lane from him. For `trap=` and SneakTests; false for the VC's own man, who has nobody laying them for him.</summary>
        public static bool Trap(SimState st, int id, double ahead)
        {
            var m = st.Men[id];
            if (m.Side != Side.Us) return false;
            st.Areas.Add(new Area { Id = st.AreaId++, Kind = AreaKind.Trap, Side = Side.Vc, X = m.X + Combat.Advance(st, m.Side) * ahead, Z = m.Z, Radius = 5, Ticks = 90 * Tune.TickHz, Power = 0.75 });
            return true;
        }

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
                    // (Held hidden: every change of screen shows the HUD again, so the switch is the HUD's own.)
                    case "hud": Hud.Off = true; foreach (var h in FindObjectsByType<Hud>()) h.SetVisible(false); break;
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
                    // The carriers not drawn (MatchOptions.Armour); their gunners stand on the ground where they are.
                    case "armour": foreach (var t in FindObjectsByType<ArmourView>()) t.Off = true; break;
                    // The men's feet where their clips put them, not on the ground (SoldierFigure.PlaceFeet, PLAN §12.87).
                    case "feet": ArmyView.NoFeet = true; break;
                    // The country past the ground not drawn (PLAN §12.137), or its rice alone.
                    case "outer": OuterWorld.Off = true; break;
                    case "rice": OuterWorld.NoRice = true; break;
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
                            // One part of the interface, by its element's name: ui:strip, ui:plates, ui:squad-tags, ui:roster, ui:radio,
                            // ui:deck, ui:topbar, ui:bottombar. Taken out of the panel, and out of each HUD built after it
                            // (Hud.OffParts): the HUD is built again as a match begins, and a part only hidden came back with it.
                            string element = what.Substring(3);
                            Hud.OffParts.Add(element);
                            int hidden = 0;
                            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>())
                                foreach (var el in UnityEngine.UIElements.UQueryExtensions.Query(doc.rootVisualElement, element).ToList())
                                { el.RemoveFromHierarchy(); hidden++; }
                            done.Add($"{what} ({hidden} elements)");
                            continue;
                        }
                        if (what == "weave" || what == "twoside")
                        {
                            // The men's cloth weave (a detail normal) or their back faces (PLAN §12.110a), off on every
                            // soldier material loaded: what each costs is the difference.
                            int k = 0;
                            foreach (var mat in Resources.FindObjectsOfTypeAll<Material>())
                            {
                                if (!mat.name.StartsWith("soldier_")) continue;
                                if (what == "weave") { mat.DisableKeyword("_DETAIL_MULX2"); mat.DisableKeyword("_DETAIL_SCALED"); }
                                else mat.SetFloat("_Cull", 2f);
                                k++;
                            }
                            done.Add($"{what} ({k} materials)");
                            continue;
                        }
                        // mat:<name>, every renderer whose material's name holds it; shader:<name>, whose shader's does
                        // (shader:Foliage is every plant, grass and prop card, whatever its material is called: PLAN §12.142).
                        bool byShader = what.StartsWith("shader:");
                        if (!what.StartsWith("mat:") && !byShader) continue;
                        string name = what.Substring(byShader ? 7 : 4);
                        int n = 0;
                        foreach (var r in FindObjectsByType<Renderer>())
                        {
                            var m = r.sharedMaterial;
                            if (m == null) continue;
                            string of = byShader ? (m.shader != null ? m.shader.name : "") : m.name;
                            if (of.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) { r.enabled = false; n++; }
                        }
                        done.Add($"{what} ({n} renderers)");
                        continue;
                }
                done.Add(what);
            }
            return done.Count == 0 ? "" : " off: " + string.Join(", ", done) + ";";
        }

        // --- the stress match ---------------------------------------------------------------------

        /// <summary>One frame of a part of the stress match: how long it took, and what happened in it.</summary>
        private struct Frame { public float Ms, Sim, Men, Fx, Ui, Tower, Before, Draw, After, T; public int Ticks, Programs, Grew; public bool Gc, Covered; public string Firsts, Most, Skins, Events, Flow, Changed; }

        // --- what the interface changed ---------------------------------------------------------------
        /// <summary>
        /// ?uiwatch=1: each frame, every element of the interface walked, and what changed since the frame before: what was
        /// shown or hidden, a text that changed, what was made. Written beside a long frame, with the frame after's (a change
        /// made after the probe looks is drawn in the frame it was made in, and seen by the probe in the next). It costs a walk
        /// of the interface a frame, so it is for finding a hitch, not for the numbers.
        /// </summary>
        private static readonly bool UiWatch = Param("uiwatch") == "1";

        /// <summary>
        /// ?slow=1: each part's slowest twentieth of frames set against all its frames, stage by stage: where the time goes
        /// that makes a frame one of the slow ones (the 95th percentile), which a part's means cannot show. Each frame's
        /// stages are kept for the part, in one buffer.
        /// </summary>
        private static readonly bool SlowWatch = Param("slow") == "1";
        private readonly Dictionary<UnityEngine.UIElements.VisualElement, (bool shown, string text)> _uiWas = new Dictionary<UnityEngine.UIElements.VisualElement, (bool, string)>();
        private UnityEngine.UIElements.VisualElement _uiTree;

        private string UiChanged()
        {
            if (_uiTree == null)
            {
                var doc = _hud != null ? _hud.GetComponent<UnityEngine.UIElements.UIDocument>() : null;
                _uiTree = doc != null && doc.rootVisualElement != null && doc.rootVisualElement.panel != null ? doc.rootVisualElement.panel.visualTree : null;
                if (_uiTree == null) return null;
            }
            var changed = new List<string>();
            UiWalk(_uiTree, true, false, changed);
            return changed.Count == 0 ? null : string.Join(" | ", changed.Take(10)) + (changed.Count > 10 ? $" | and {changed.Count - 10} more" : "");
        }

        /// <summary>One element and those under it. Only the top of what changed is said: a row made is one line, not its labels.</summary>
        private void UiWalk(UnityEngine.UIElements.VisualElement e, bool parentShown, bool said, List<string> changed)
        {
            bool shown = parentShown && e.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None
                         && e.style.display != UnityEngine.UIElements.DisplayStyle.None;
            string text = (e as UnityEngine.UIElements.TextElement)?.text;
            bool known = _uiWas.TryGetValue(e, out var was);
            _uiWas[e] = (shown, text);
            if (!said)
            {
                string what = null;
                if (!known) { if (shown) what = "made"; }
                else if (shown != was.shown) what = shown ? "shown" : "hidden";
                else if (shown && text != was.text) what = "text";
                if (what != null)
                {
                    string name = !string.IsNullOrEmpty(e.name) ? e.name : e.GetClasses().FirstOrDefault() ?? e.GetType().Name;
                    string words = text ?? UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.TextElement>(e)?.text;
                    if (words != null && words.Length > 40) words = words.Substring(0, 40) + "…";
                    int under = 0;
                    if (what == "made" || what == "shown") UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.VisualElement>(e).ForEach(_ => under++);
                    changed.Add($"{what} {name}{(under > 1 ? $" ({under})" : "")}{(words != null ? $" \"{words}\"" : "")}");
                    said = what != "text";
                }
            }
            for (int i = 0; i < e.childCount; i++) UiWalk(e[i], shown, said, changed);
        }

        /// <summary>
        /// ?skins=1: each frame, the skinned bodies enabled and drawn, their vertices, and how many of them were not the
        /// frame before; and every event in it by kind. Written beside a long frame. It costs a search of the scene a
        /// frame, so it is for finding a hitch, not for the numbers.
        /// </summary>
        private static readonly bool Skins = Param("skins") == "1";
        private readonly HashSet<SkinnedMeshRenderer> _skinned = new HashSet<SkinnedMeshRenderer>();
        // How many bones a vertex each body was skinned with the frame before. ArmyView sets this from the man's size on
        // the screen (NearPixels), so a camera that moves can turn it over for every man at once — and a body whose
        // quality changes is one Unity has to set up again, which a body that merely comes back on screen is not. The
        // two look alike in a census that counts only what is seen, and they cost very differently: hence this.
        private readonly Dictionary<SkinnedMeshRenderer, SkinQuality> _bones = new Dictionary<SkinnedMeshRenderer, SkinQuality>();

        private string SkinCensus()
        {
            int n = 0, verts = 0, fresh = 0, on = 0, onVerts = 0, offscreen = 0, requality = 0, four = 0;
            var now = new HashSet<SkinnedMeshRenderer>();
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.sharedMesh == null) continue;
                on++; onVerts += r.sharedMesh.vertexCount; now.Add(r);
                if (r.updateWhenOffscreen) offscreen++;
                if (!_skinned.Contains(r)) fresh++;
                if (r.isVisible) { n++; verts += r.sharedMesh.vertexCount; }
                if (r.quality == SkinQuality.Bone4) four++;
                if (_bones.TryGetValue(r, out var was) && was != r.quality) requality++;
                _bones[r] = r.quality;
            }
            _skinned.Clear(); _skinned.UnionWith(now);
            return $"skinned {n} seen ({verts / 1000}k vertices) of {on} enabled ({onVerts / 1000}k), {offscreen} kept up off the screen, {fresh} newly enabled, {four} on four bones, {requality} changed bones this frame";
        }


        /// <summary>The kinds of event the match has had so far: the first of a kind is drawn for the first time.</summary>
        private readonly HashSet<EventKind> _kinds = new HashSet<EventKind>();
        private int _events, _eventsWere, _heapMb;
        private readonly List<float> _all = new List<float>();
        private readonly List<string> _worst = new List<string>();

        /// <summary>
        /// The stress match (PLAN §12.80, Day 1): the moments a player feels, each measured on its own, so that a hitch
        /// is found and named rather than averaged away. In order:
        /// - the opening, as a player sees it: the match's first eight seconds at 1×;
        /// - the first contacts, forty seconds at 3×: the first rounds, grenades, wounds and deaths drawn;
        /// - a big fight: the Americans' squads bought as a player would buy them (two rifle squads, a weapons squad, an
        ///   M60 team and a mortar), the computer given the points to answer, then fast-forwarded into it (&amp;ff=, 1200);
        /// - each call-in, from the call to its last effect, the camera on it: artillery, napalm, the air strike, smoke, a
        ///   medevac brought down; then the tower brought down, on a map that has one;
        /// - fifteen seconds at 3×;
        /// - the four views, each through its crane;
        /// - a zoom to one man and back.
        /// Each part logs its frames (the mean, the 95th and 99th percentiles, the longest), how many ran over 33 and over
        /// 50 ms, its collections and the heap, and its longest frames, each with what happened in it: a collection, ticks
        /// of the simulation, or something drawn for the first time in the match (the first event of its kind).
        /// </summary>
        /// <summary>
        /// Where a frame's time goes, three ways (the stress match), from marks put into Unity's player loop: from the
        /// frame's start to its drawing (the scripts and the engine's own work: the UI laid out, the animation), the drawing
        /// (FinishFrameRendering: URP on the CPU, every call to WebGL, and any wait for the browser to build a shader),
        /// and after it until the next frame begins (outside Unity: the browser composing the page, and waiting on the GPU).
        /// </summary>
        /// <summary>
        /// Where a frame goes, by Unity's own stages (PLAN §12.81). A marker is put before every stage of the player loop
        /// and after each phase's last; each marker gives the time since the one before it to the stage it closes. A
        /// frame's sums run from one Initialization to the next, so read in frame r+1 (the probe's coroutine, in Update),
        /// <see cref="Last"/> is frame r whole. And as before: when a frame began, and when its drawing (URP's, in
        /// FinishFrameRendering) began and ended. Nothing in it allocates once installed.
        /// </summary>
        private static class FrameParts
        {
            public static double Began, DrawFrom, DrawTo;
            /// <summary>Each stage's name, as "PostLateUpdate.UpdateAllSkinnedMeshes".</summary>
            public static string[] Names = new string[0];
            /// <summary>The last whole frame's seconds in each stage.</summary>
            public static double[] Last = new double[0];
            private static double[] _now = new double[0];
            private static double _mark;
            private static int _at = -1;
            private struct Start { }
            private struct DrawStart { }
            private struct DrawEnd { }
            private struct Mark { }
            private static bool _in;

            public static void Install()
            {
                if (_in) return;
                _in = true;
                var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
                var names = new List<string>();
                var phases = loop.subSystemList;
                for (int i = 0; i < phases.Length; i++)
                {
                    var timed = new List<UnityEngine.LowLevel.PlayerLoopSystem>();
                    if (phases[i].type == typeof(UnityEngine.PlayerLoop.Initialization)) timed.Add(Sys(typeof(Start), NewFrame));
                    foreach (var stage in phases[i].subSystemList ?? new UnityEngine.LowLevel.PlayerLoopSystem[0])
                    {
                        int id = names.Count;
                        names.Add($"{phases[i].type?.Name}.{stage.type?.Name ?? "?"}");
                        timed.Add(Sys(typeof(Mark), () => Enter(id)));
                        bool draw = stage.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate.FinishFrameRendering);
                        if (draw) timed.Add(Sys(typeof(DrawStart), () => DrawFrom = Time.realtimeSinceStartupAsDouble));
                        timed.Add(stage);
                        if (draw) timed.Add(Sys(typeof(DrawEnd), () => DrawTo = Time.realtimeSinceStartupAsDouble));
                    }
                    timed.Add(Sys(typeof(Mark), () => Enter(-1)));
                    phases[i].subSystemList = timed.ToArray();
                }
                loop.subSystemList = phases;
                UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
                Names = names.ToArray();
                Last = new double[Names.Length];
                _now = new double[Names.Length];
            }

            private static UnityEngine.LowLevel.PlayerLoopSystem Sys(System.Type type, UnityEngine.LowLevel.PlayerLoopSystem.UpdateFunction run)
                => new UnityEngine.LowLevel.PlayerLoopSystem { type = type, updateDelegate = run };

            private static void Enter(int id)
            {
                double t = Time.realtimeSinceStartupAsDouble;
                if (_at >= 0) _now[_at] += t - _mark;
                _at = id;
                _mark = t;
            }

            private static void NewFrame()
            {
                double t = Time.realtimeSinceStartupAsDouble;
                Began = t;
                var was = Last; Last = _now; _now = was;
                System.Array.Clear(_now, 0, _now.Length);
                _at = -1;
                _mark = t;
            }

            /// <summary>The stages that took longest, from seconds by stage: "Update.ScriptRunBehaviourUpdate 12.0, …" (ms).</summary>
            public static string Most(double[] spent, int n, double scale = 1.0)
                => string.Join(", ", Enumerable.Range(0, spent.Length).OrderByDescending(i => spent[i]).Take(n)
                    .Where(i => spent[i] * scale >= 0.00005).Select(i => $"{Names[i]} {1000 * spent[i] * scale:F1}"));
        }

        private double _began;
        private CombatView _combat;
        private Hud _hud;
        private Screens _screens;
        /// <summary>Shader programs the browser had been asked for, as last counted (Page.Programs).</summary>
        private int _programs;
        private int _programsInPlay;

        /// <summary>
        /// memory=1 (PLAN §12.82, Day 2): what memory a session keeps, through five changes of operation and then a whole
        /// campaign. Each match is played to its end, fast (the simulation run ahead two seconds a frame and the view
        /// drawing what came of it), both sides the computer's as always under the probe; then back to the start screen
        /// (or the campaign's), a collection, and the heap and what is alive said. The campaign's battles in order, a
        /// battle lost fought again (twelve matches at most), its merit spent on whatever it buys. The browser's saved
        /// campaign is put back as it was. Flat is the gate: what one match leaves, the next takes away.
        /// </summary>
        private IEnumerator Memory(GameRoot root, Screens screens)
        {
            while (!Warmup.Done) yield return null;
            string saved = PlayerPrefs.HasKey(CampaignStore.Key) ? PlayerPrefs.GetString(CampaignStore.Key) : null;
            long first = 0;
            var t0 = Time.realtimeSinceStartup;
            IEnumerator Said(string what)
            {
                for (int k = 0; k < 3; k++) yield return null;
                System.GC.Collect();
                yield return Resources.UnloadUnusedAssets();
                System.GC.Collect();
                yield return null;
                long heap = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                if (first == 0) first = heap;
                Debug.Log($"[LOV] memory: {what}: heap {heap / 1048576.0:F1} MB ({(heap - first) / 1048576.0:+0.0;-0.0} since the start screen), " +
                          $"managed {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:F1}, reserved {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0:F0}; " +
                          $"meshes {Resources.FindObjectsOfTypeAll<Mesh>().Length}, textures {Resources.FindObjectsOfTypeAll<Texture>().Length}, " +
                          $"materials {Resources.FindObjectsOfTypeAll<Material>().Length}, objects {Resources.FindObjectsOfTypeAll<GameObject>().Length}; " +
                          $"{Time.realtimeSinceStartup - t0:F0} s");
            }
            IEnumerator Fight(System.Action deploy)
            {
                deploy();
                while (screens.Preparing || screens.State == FlowState.Start || screens.State == FlowState.Campaign) yield return null;
                if (screens.State == FlowState.Opening) screens.Skip();
                float from = Time.realtimeSinceStartup;
                while (screens.State != FlowState.Over && Time.realtimeSinceStartup - from < 300f)
                {
                    if (!root.Driver.State.Over) root.Driver.FastForward(40);
                    yield return null;
                }
            }
            string How()
            {
                var st = root.Driver.State;
                return $"{st.Tick} ticks, {(st.Winner == null ? "no winner" : st.Winner == root.PlayerSide ? "won" : "lost")}";
            }

            yield return Said("the start screen");
            // Three changes of map among the five.
            var ops = new[] { "rice-fields", "the-wire", "rice-fields", "first-light", "earth-fights" };
            for (int k = 0; k < ops.Length; k++)
            {
                var sc = Scenarios.ById(ops[k]);
                yield return Fight(() => { screens.ChooseScenario(sc); screens.ChooseSide(Side.Us); screens.Deploy(); });
                string how = How();
                screens.Again();
                while (screens.Preparing || screens.State != FlowState.Start) yield return null;
                yield return Said($"change {k + 1}, {sc.Id} played out ({how})");
            }

            screens.OpenCampaign();
            screens.NewCampaign();
            int fought = 0;
            while (!screens.Campaign.Over && fought < 12)
            {
                var c = screens.Campaign;
                var me = Sim.Campaign.Playing(c);
                foreach (var perk in Doctrine.For(me).ToList()) screens.BuyPerk(perk.Id);
                string id = Sim.Campaign.Next(c).Id;
                yield return Fight(screens.FightCampaign);
                fought++;
                string how = How();
                screens.Again();
                while (screens.Preparing || screens.State != FlowState.Campaign) yield return null;
                yield return Said($"campaign battle {fought}, {id} as {me} ({how}); next battle {screens.Campaign.Battle + 1} of {Sim.Campaign.Run.Length}, " +
                                  $"perks {screens.Campaign.Perks(me).Count}, veterans {screens.Campaign.Veterans(me).Count}");
            }
            screens.ToStart();
            if (saved != null) PlayerPrefs.SetString(CampaignStore.Key, saved); else PlayerPrefs.DeleteKey(CampaignStore.Key);
            PlayerPrefs.Save();
            yield return Said($"done: five changes of operation and {fought} campaign battles, the campaign {(screens.Campaign.Over ? "won" : "not won")}");
        }

        private IEnumerator Stress(GameRoot root, Screens screens)
        {
            _combat = FindAnyObjectByType<CombatView>();
            _hud = FindAnyObjectByType<Hud>();
            _screens = screens;
            FrameParts.Install();
            // The page's cover is off when the warm-up is done: from there on, everything is what a player sees.
            while (!Warmup.Done) yield return null;
            _programs = Page.Programs();
            // off=hud,...: as in the plain probe, from the start screen on. drop=1.4: the battle view's drop in degrees in
            // place of the map's (MapDef.CameraDrop), for the start screen's map.
            string off = SwitchOff(root, Param("off"));
            float drop = Number("drop", float.NaN);
            if (!float.IsNaN(drop) && root.CameraRig != null) { root.CameraRig.FrameDrop = drop; off += $" the view's drop {drop:F1};"; }
            float lift = Number("lift", float.NaN);
            if (!float.IsNaN(lift) && root.CameraRig != null) { root.CameraRig.Lift = lift; off += $" the view's lift {lift:F1} m;"; }
            if (off.Trim().Length > 0) Debug.Log($"[LOV] stress: switched off or changed: {off.Trim()}");
            // (The interface as it stands, so the first frame watched says what changed in it, not all of it.)
            if (UiWatch) UiChanged();
            // quality=low|medium|high: the stress match at that detail, as the settings' QUALITY gives it (not saved).
            switch (Param("quality"))
            {
                case "low": GameSettings.Apply(Detail.Low); break;
                case "medium": GameSettings.Apply(Detail.Medium); break;
                case "high": GameSettings.Apply(Detail.High); break;
                case "sharp": GameSettings.Apply(Detail.Sharp); break;
            }
            // scale=0.5: the picture drawn at that share of the window and stretched up to it, the window and
            // everything else unchanged — the one way to ask what a frame costs because of how many pixels it has,
            // without also changing the size of the window or the speed of the machine. The plain probe has read
            // this switch all along and the stress match did not, so a run asked for half scale ran at full and
            // read as a null result (2026-12-02).
            float renderScale = Number("scale", 0f);
            if (renderScale > 0 && QualitySettings.renderPipeline is UniversalRenderPipelineAsset stressUrp)
            {
                stressUrp.renderScale = renderScale;
                Debug.Log($"[LOV] stress: render scale {renderScale:F2}");
            }
            var asked = Scenarios.ById(Param("scenario") ?? "") ?? root.Scenario;
            Debug.Log($"[LOV] stress: {asked.Id}, the start screen on {root.WorldMap.Id}, seed {root.Seed}; {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}");
            yield return StartCoroutine(Measure(root, "the start screen", 4f, skipFirst: false));

            // DEPLOY, as the button does, and the opening as it plays (not cut short): on another map, the world is built
            // under the card first (Screens.Begin).
            screens.ChooseScenario(asked);
            screens.ChooseSide(Side.Us);
            screens.Deploy();
            yield return StartCoroutine(Measure(root, "DEPLOY and the opening", Screens.OpeningSeconds + 3f, skipFirst: false,
                until: () => screens.State == FlowState.Playing));
            var st0 = root.Driver.State;
            foreach (var e in st0.Events) _kinds.Add(e.Kind);
            _events = st0.Events.Count;
            root.Speed = 3f;
            yield return StartCoroutine(Measure(root, "first contacts at 3x", 40f, skipFirst: false));
            root.Speed = 1f;

            // A big fight: what a player buys, a squad a second as he would (each one's men made as they come on), and
            // the computer's points to answer it.
            var st = root.Driver.State;
            int lanes = st.Lanes.Length;
            var buys = new[] { ("us-rifle", 0), ("us-rifle", 1 % lanes), ("us-weapons", 0), ("us-mg", 1 % lanes), ("us-mortar", 0) };
            int bought = 0;
            yield return StartCoroutine(Measure(root, "squads raised, one a second", 6f, skipFirst: false, each: t =>
            {
                if (bought >= buys.Length || t < bought) return;
                var (card, lane) = buys[bought++];
                var s = root.Driver.State;
                var c = Deck.Find(Side.Us, card);
                if (c == null) return;
                s.Cp[0] = System.Math.Max(s.Cp[0], Deck.CostOf(s, c));
                root.Driver.Match.Issue(Command.Buy(Side.Us, card, lane, 0));
            }));
            st = root.Driver.State;
            st.Cp[1] = System.Math.Max(st.Cp[1], 100);
            int ff = int.TryParse(Param("ff"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 1200;
            // (Held open through it, as each part is: a fight, not an ending.)
            for (int k = 0; k < ff; k += 40)
            {
                var o = root.Driver.State;
                if (!o.Over) { o.Morale[0] = System.Math.Max(o.Morale[0], 0.35); o.Morale[1] = System.Math.Max(o.Morale[1], 0.35); }
                root.Driver.FastForward(System.Math.Min(40, ff - k));
            }
            Seen(root);
            yield return StartCoroutine(Measure(root, $"a big fight ({ff} ticks on)", 6f, skipFirst: true));

            // The call-ins, each where it would be called: on the enemy nearest the middle of the near lane, napalm on the
            // forest the enemy is nearest, smoke between the lines, a medevac by the Americans.
            double dir = Combat.Advance(root.Driver.State, Side.Us);
            double enemy = EnemyX(root.Driver.State, 0, dir);
            yield return StartCoroutine(Call(root, "artillery", "us-arty", 0, enemy, 14f));
            double forest = ForestX(root.Driver.State, 0, enemy);
            if (!double.IsNaN(forest)) yield return StartCoroutine(Call(root, "napalm", "us-napalm", 0, forest, 14f));
            else Debug.Log("[LOV] stress: napalm: no forest in reach of the near lane");
            yield return StartCoroutine(Call(root, "the air strike", "us-airstrike", 0, EnemyX(root.Driver.State, 0, dir), 14f));
            yield return StartCoroutine(Call(root, "smoke", "us-smoke", 0, EnemyX(root.Driver.State, 0, dir) - dir * 10, 8f));

            // The medevac, brought down three seconds out (Shootdown.Force), and its fall, fire and smoke drawn as they happen.
            var med = Deck.Find(Side.Us, "us-medevac");
            if (med != null)
            {
                var s = root.Driver.State;
                double where = EnemyX(s, 0, dir) - dir * 18;
                s.Cp[0] = System.Math.Max(s.Cp[0], Deck.CostOf(s, med));
                root.Driver.Match.Issue(Command.Buy(Side.Us, med.Id, 0, where));
                root.Driver.FastForward(1);
                var relief = root.Driver.State.Areas.Find(a => a.Kind == AreaKind.Relief && a.Call == Inbound.Dustoff);
                if (relief != null && relief.Wait > Tune.ShootdownAt + 1) root.Driver.FastForward(relief.Wait - Tune.ShootdownAt - 1);
                bool down = relief != null && Shootdown.Force(root.Driver.State, relief, limp: false);
                root.CameraRig.Focus((float)where, instant: true);
                Seen(root);
                Debug.Log($"[LOV] stress: the medevac {(down ? "brought down" : "not brought down")}");
                yield return StartCoroutine(Measure(root, "a medevac brought down", 10f, skipFirst: true));
            }

            // The first post brought down (the firebase's watchtower), on a map that has one: the camera on it first, as a
            // player's would be (the cut there measured on its own), then the burst. (The burst is the simulation's own,
            // timed: in a match it is in a tick.)
            if (root.Dressing != null && root.Driver.State.Posts.Count > 0 && root.Driver.State.Destruction)
            {
                root.CameraRig.Focus(root.Dressing.TowerFoot.x, instant: true);
                yield return StartCoroutine(Measure(root, "the camera to the tower", 2f, skipFirst: false));
                var burst = System.Diagnostics.Stopwatch.StartNew();
                bool fell = TowerView.Bring(root.Driver.State, 0f);
                Debug.Log($"[LOV] stress: the post {(fell ? "brought down" : "still standing")}: the simulation's burst {burst.Elapsed.TotalMilliseconds:F1} ms");
                if (fell) yield return StartCoroutine(Measure(root, "the first post brought down", 8f, skipFirst: false));
            }

            root.Speed = 3f;
            yield return StartCoroutine(Measure(root, "a fight at 3x", 15f, skipFirst: false));
            root.Speed = 1f;

            var looks = new[] { CameraRig.Look.High, CameraRig.Look.Ground, CameraRig.Look.Along, CameraRig.Look.Battle };
            int shown = -1;
            yield return StartCoroutine(Measure(root, "the four views", 12f, skipFirst: false, each: t =>
            {
                int k = Mathf.Min(looks.Length - 1, (int)(t / 3f));
                if (k != shown) { shown = k; root.CameraRig.SetLook(looks[k]); }
            }));
            bool inward = false, outward = false;
            yield return StartCoroutine(Measure(root, "a zoom to one man and back", 6f, skipFirst: false, each: t =>
            {
                if (!inward) { inward = true; root.CameraRig.SetZoom(2f); }
                if (t > 3f && !outward) { outward = true; root.CameraRig.SetZoom(0.3f); }
            }));

            _all.Sort();
            int n = _all.Count;
            Debug.Log($"[LOV] stress: done: {n} frames, p50 {_all[n / 2]:F1}, p95 {_all[(int)(n * 0.95f)]:F1}, p99 {_all[(int)(n * 0.99f)]:F1}, " +
                      $"max {_all[n - 1]:F0} ms; over 33 ms {_all.Count(f => f > 33f)}, over 50 ms {_all.Count(f => f > 50f)}; shader programs built in play {_programsInPlay}; " +
                      $"heap {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0:F0} MB; the worst: {string.Join(" | ", _worst)}");
        }

        /// <summary>What a collection costs: the mean of the frames with one, against the frames without.</summary>
        private static string Collected(List<Frame> frames)
        {
            var with = frames.Where(f => f.Gc).ToList();
            var without = frames.Where(f => !f.Gc).ToList();
            if (with.Count == 0 || without.Count == 0) return "";
            return $" (their frames {with.Average(f => f.Ms):F1} ms, the rest {without.Average(f => f.Ms):F1})";
        }

        /// <summary>A call made as a player makes it (the points topped up), the camera on it, and measured.</summary>
        private IEnumerator Call(GameRoot root, string name, string card, int lane, double x, float seconds)
        {
            var st = root.Driver.State;
            var c = Deck.Find(Side.Us, card);
            if (c == null) { Debug.Log($"[LOV] stress: {name}: no {card} in the deck"); yield break; }
            st.Cp[0] = System.Math.Max(st.Cp[0], Deck.CostOf(st, c));
            root.Driver.Match.Issue(Command.Buy(Side.Us, card, lane, x));
            root.CameraRig.Focus((float)x, instant: true);
            yield return StartCoroutine(Measure(root, $"{name} at {x:F0}", seconds, skipFirst: false));
        }

        /// <summary>The middle of the enemy's men in a lane: the x a player would call fire on.</summary>
        private static double EnemyX(SimState st, int lane, double dir)
        {
            var xs = st.Men.Where(m => m.Alive && m.Side == Side.Vc && st.Squads[m.Squad].Lane == lane).Select(m => m.X).OrderBy(x => x).ToList();
            return xs.Count > 0 ? xs[xs.Count / 2] : 15 * dir;
        }

        /// <summary>An x in the lane where napalm has forest to burn, the nearest the enemy; NaN if there is none.</summary>
        private static double ForestX(SimState st, int lane, double enemy)
        {
            double best = double.NaN;
            for (double x = -45; x <= 45; x += 1.5)
                if (Strike.ForestAt(st, x, st.Lanes[lane]) != null && (double.IsNaN(best) || System.Math.Abs(x - enemy) < System.Math.Abs(best - enemy)))
                    best = x;
            return best;
        }

        /// <summary>Everything that happened in a fast-forward counts as seen: its first draw, if any, was in that frame.</summary>
        private void Seen(GameRoot root)
        {
            var st = root.Driver.State;
            for (int i = _events; i < st.Events.Count; i++) _kinds.Add(st.Events[i].Kind);
            _events = st.Events.Count;
        }

        /// <summary>
        /// One part of the stress match: its frames for so many seconds of the clock on the wall (or until <c>until</c>).
        ///
        /// What is known of a frame is known at two times. As this coroutine resumes in frame r+1 (after every Update),
        /// frame r is over: its time (Unity's delta, start to start), the shader programs its drawing had built, a
        /// collection in it, and its effects (CombatView, a LateUpdate) are known. And frame r+1's Update has run: its
        /// ticks, the men's view (ArmyView is drawn from GameRoot's Update), the HUD, the first events of a kind. The two
        /// halves are put together a resume apart. skipFirst leaves out the frame the part began in, when that frame was a
        /// fast-forward. A frame under the card a change of map is made under (Screens.Begin) is kept apart: it is a wait
        /// with nothing moving, not a hitch.
        /// </summary>
        private IEnumerator Measure(GameRoot root, string name, float seconds, bool skipFirst, System.Action<float> each = null,
                                    System.Func<bool> until = null)
        {
            var frames = new List<Frame>();
            var covered = new List<float>();
            // (Each stage's seconds over the part's frames: where its frames go.)
            var spent = new double[FrameParts.Names.Length];
            // (With slow=1, each frame's seconds in each stage, a row a frame, for its slowest twentieth.)
            int stageCount = FrameParts.Names.Length;
            float[] stages = SlowWatch && stageCount > 0 ? new float[2048 * stageCount] : null;
            int kept = 0;
            var firsts = new List<string>();
            var st = root.Driver.State;
            int tick = st.Tick, gcs = System.GC.CollectionCount(0);
            _programs = Page.Programs();
            var cur = new Frame { Firsts = skipFirst ? null : "as it began", Flow = _screens != null ? _screens.State.ToString() : null };
            bool have = !skipFirst;
            // (After a fast-forward, the frame it was made in and the next, in which the view meets everything it did at
            // once: every man it raised made in one frame, as no player sees.)
            int skip = skipFirst ? 1 : 0;
            float t0 = Time.realtimeSinceStartup;
            while (true)
            {
                float t = Time.realtimeSinceStartup - t0;
                each?.Invoke(t);
                // Held open: a side that would break is kept from it, so every part measures a fight and not an ending.
                var open = root.Driver.State;
                if (!open.Over) { open.Morale[0] = System.Math.Max(open.Morale[0], 0.35); open.Morale[1] = System.Math.Max(open.Morale[1], 0.35); }
                yield return null;
                // The frame just over.
                int programs = Page.Programs(), gc = System.GC.CollectionCount(0), heap = Page.HeapMb();
                if (have)
                {
                    cur.Ms = Time.unscaledDeltaTime * 1000f;
                    cur.Programs = programs >= 0 && _programs >= 0 ? programs - _programs : 0;
                    cur.Gc = gc != gcs;
                    cur.Grew = heap > _heapMb && _heapMb > 0 ? heap : 0;
                    cur.Fx = _combat != null ? _combat.LastMs : 0f;
                    cur.Tower = TowerView.LastMs;
                    cur.Before = (float)(1000 * (FrameParts.DrawFrom - _began));
                    cur.Draw = (float)(1000 * (FrameParts.DrawTo - FrameParts.DrawFrom));
                    cur.After = (float)(1000 * (FrameParts.Began - FrameParts.DrawTo));
                    if (cur.Ms > 20f) cur.Most = FrameParts.Most(FrameParts.Last, 4);
                    if (cur.Covered) covered.Add(cur.Ms);
                    else
                    {
                        frames.Add(cur);
                        var last = FrameParts.Last;
                        for (int i = 0; i < spent.Length && i < last.Length; i++) spent[i] += last[i];
                        if (stages != null)
                        {
                            if ((kept + 1) * stageCount > stages.Length) System.Array.Resize(ref stages, stages.Length * 2);
                            for (int i = 0; i < stageCount && i < last.Length; i++) stages[kept * stageCount + i] = (float)last[i];
                            kept++;
                        }
                    }
                }
                _began = FrameParts.Began;
                _programs = programs;
                _heapMb = heap;
                gcs = gc;
                if (Time.realtimeSinceStartup - t0 >= seconds || (until != null && until())) break;
                if (skip-- > 0) { tick = root.Driver.State.Tick; _events = root.Driver.State.Events.Count; continue; }
                // The frame begun: what its Update did.
                st = root.Driver.State;
                firsts.Clear();
                _eventsWere = _events;
                for (int i = _events; i < st.Events.Count; i++)
                    if (_kinds.Add(st.Events[i].Kind)) firsts.Add(st.Events[i].Kind.ToString());
                _events = st.Events.Count;
                cur = new Frame
                {
                    Ticks = st.Tick - tick, Firsts = firsts.Count > 0 ? "first " + string.Join(", ", firsts) : null,
                    T = Time.realtimeSinceStartup - t0, Flow = _screens != null ? _screens.State.ToString() : null,
                    Changed = UiWatch ? UiChanged() : null,
                    Sim = root.LastSimMs, Men = root.ArmyView.LastDrawMs, Ui = _hud != null ? _hud.LastMs : 0f,
                    Covered = _screens != null && _screens.Preparing,
                    Skins = Skins ? SkinCensus() : null,
                    Events = Skins ? string.Join(" ", st.Events.Skip(_eventsWere).GroupBy(e => e.Kind).Select(g => $"{g.Key}x{g.Count()}")) : null,
                };
                have = true;
                tick = st.Tick;
            }
            string card = covered.Count > 0 ? $"; under the card {covered.Count} frames, the longest {covered.Max():F0} ms" : "";
            if (frames.Count == 0) { Debug.Log($"[LOV] stress: {name}: no frames{card}"); yield break; }
            var ms0 = frames.Select(f => f.Ms).ToList();
            _all.AddRange(ms0);
            int built = frames.Sum(f => f.Programs);
            _programsInPlay += built;
            var sorted = new List<float>(ms0);
            sorted.Sort();
            int n = sorted.Count;
            // The longest frames, each with what happened in it, and what happened in the frame before (a thing drawn for
            // the first time may land in the frame after its event).
            var longest = Enumerable.Range(0, n).OrderByDescending(i => frames[i].Ms).Take(4).Where(i => frames[i].Ms > 20f)
                .Select(i =>
                {
                    var f = frames[i];
                    var why = new List<string> { $"to the drawing {f.Before:F0}, drawing {f.Draw:F0}, after {f.After:F0}; sim {f.Sim:F1}, men {f.Men:F1}, effects {f.Fx:F1}, hud {f.Ui:F1}{(f.Tower >= 0.5f ? $", tower {f.Tower:F1}" : "")}" };
                    why.Add($"at {f.T:F1} s{(f.Flow != null ? ", " + f.Flow : "")}");
                    if (UiWatch) why.Add($"the interface: {f.Changed ?? "nothing"}; then {(i + 1 < n ? frames[i + 1].Changed ?? "nothing" : "-")}");
                    if (f.Programs > 0) why.Add($"{f.Programs} shader programs built");
                    if (f.Gc) why.Add("a collection");
                    if (f.Grew > 0) why.Add($"the memory grown to {f.Grew} MB");
                    if (f.Ticks > 1) why.Add($"{f.Ticks} ticks");
                    if (f.Firsts != null) why.Add(f.Firsts);
                    else if (i > 0 && frames[i - 1].Firsts != null) why.Add("after " + frames[i - 1].Firsts);
                    if (!string.IsNullOrEmpty(f.Most)) why.Add("the most: " + f.Most);
                    if (f.Skins != null) why.Add(f.Skins + (i > 0 ? $" (the frame before: {frames[i - 1].Skins})" : ""));
                    if (!string.IsNullOrEmpty(f.Events)) why.Add("events " + f.Events);
                    return $"{f.Ms:F0} ms ({string.Join("; ", why)})";
                }).ToList();
            float p99 = sorted[System.Math.Min(n - 1, (int)(n * 0.99f))];
            string slow = stages != null && kept == n && n >= 40 ? Slowest(frames, stages, stageCount, sorted[(int)(n * 0.95f)], ms0.Average()) : "";
            if (sorted[n - 1] > 33f) _worst.Add($"{name}: {sorted[n - 1]:F0} ms");
            var men = root.Driver.State.Men;
            Debug.Log($"[LOV] stress: {name}: {n} frames, mean {ms0.Average():F1}, p95 {sorted[(int)(n * 0.95f)]:F1}, p99 {p99:F1}, max {sorted[n - 1]:F0} ms; " +
                      $"over 33 ms {sorted.Count(f => f > 33f)}, over 50 ms {sorted.Count(f => f > 50f)}; shader programs built {built}; collections {frames.Count(f => f.Gc)}{Collected(frames)}; " +
                      (frames.Any(f => f.Grew > 0) ? $"the memory grown {frames.Count(f => f.Grew > 0)} times, to {frames.Max(f => f.Grew)} MB (those frames {string.Join(", ", frames.Where(f => f.Grew > 0).Select(f => f.Ms.ToString("F0")))} ms); " : "") +
                      $"heap {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0:F0} MB (managed {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:F0}); " +
                      $"men {men.Count(m => m.Alive)} alive{(root.Driver.State.Over ? ", THE MATCH IS OVER" : "")}; a frame: to the drawing {frames.Average(f => f.Before):F1} ms, drawing {frames.Average(f => f.Draw):F1}, after {frames.Average(f => f.After):F1}; sim {frames.Average(f => f.Sim):F2}, men {frames.Average(f => f.Men):F2}, effects {frames.Average(f => f.Fx):F2}, hud {frames.Average(f => f.Ui):F2}" +
                      $"; where a frame goes: {FrameParts.Most(spent, 6, 1.0 / n)}" +
                      card + slow + (longest.Count > 0 ? "; longest: " + string.Join(", ", longest) : ""));
        }

        /// <summary>
        /// slow=1: the frames at or over the part's 95th percentile against all its frames: their mean, their parts, and the
        /// stages whose time rises most in them (ms a frame more than the part's mean in that stage).
        /// </summary>
        private static string Slowest(List<Frame> frames, float[] stages, int k, float cut, double mean)
        {
            var slowSum = new double[k];
            var allSum = new double[k];
            int ns = 0;
            double ms = 0, before = 0, draw = 0, after = 0, ui = 0, men = 0, fx = 0;
            double aBefore = 0, aDraw = 0, aAfter = 0, aUi = 0;
            for (int j = 0; j < frames.Count; j++)
            {
                var f = frames[j];
                for (int i = 0; i < k; i++) allSum[i] += stages[j * k + i];
                aBefore += f.Before; aDraw += f.Draw; aAfter += f.After; aUi += f.Ui;
                if (f.Ms < cut) continue;
                ns++;
                for (int i = 0; i < k; i++) slowSum[i] += stages[j * k + i];
                ms += f.Ms; before += f.Before; draw += f.Draw; after += f.After; ui += f.Ui; men += f.Men; fx += f.Fx;
            }
            if (ns == 0) return "";
            int n = frames.Count;
            var rises = Enumerable.Range(0, k).Select(i => (i, d: 1000 * (slowSum[i] / ns - allSum[i] / n)))
                .OrderByDescending(x => x.d).Take(5).Where(x => x.d >= 0.1)
                .Select(x => $"{FrameParts.Names[x.i]} +{x.d:F1}");
            return $"; its slowest frames (at or over {cut:F0} ms, {ns} of {n}): {ms / ns:F1} ms against {mean:F1}: to the drawing " +
                   $"{before / ns:F1} ({aBefore / n:F1}), drawing {draw / ns:F1} ({aDraw / n:F1}), after {after / ns:F1} ({aAfter / n:F1}); " +
                   $"hud {ui / ns:F2} ({aUi / n:F2}), men {men / ns:F2}, effects {fx / ns:F2}; the stages that rise: {string.Join(", ", rises)}";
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
            // Measuring is silent (the owner, 2026-11-17: he has his own media playing): SND and MUS off, as their buttons
            // do, so every sound is still started and only the master's gain is nothing. &sound=1 leaves them on. Before
            // the first frame's music is started (AudioView's LateUpdate), and never saved: the player's own settings
            // in that browser are untouched.
            var quiet = FindAnyObjectByType<Hud>();
            if (quiet != null && Param("sound") != "1") { quiet.Sound = false; quiet.Music = false; }
            // quality=high|sharp in the plain probe too, not saved: a pair of runs at two details from the one URL, whatever
            // the browser has saved (PLAN §12.146).
            if (Param("stress") == null)
                switch (Param("quality"))
                {
                    case "high": GameSettings.Apply(Detail.High); Debug.Log("[LOV] perf: detail HIGH"); break;
                    case "sharp": GameSettings.Apply(Detail.Sharp); Debug.Log("[LOV] perf: detail SHARP"); break;
                }
            // msaa=2|4: HIGH with that many samples and no SMAA, the plants' edges by alpha-to-coverage (PLAN §12.159).
            if (Param("stress") == null && (Param("msaa") == "2" || Param("msaa") == "4"))
            {
                int m = Param("msaa") == "4" ? 4 : 2;
                GameSettings.Apply(new Detail(1f, 110f, smaa: false, msaa: m));
                Debug.Log($"[LOV] perf: detail HIGH, MSAA {m}x, no SMAA");
            }
            yield return null;
            var screens = FindAnyObjectByType<Screens>();
            // stress=1 (PLAN §12.80, Day 1): the heavy moments of a match on a timetable, each measured on its own, from
            // the start screen on, as a player meets them.
            if (Param("stress") != null && screens != null) { yield return StartCoroutine(Stress(root, screens)); yield break; }
            // memory=1 (PLAN §12.82, Day 2): the heap through five changes of operation and a whole campaign.
            if (Param("memory") != null && screens != null) { yield return StartCoroutine(Memory(root, screens)); yield break; }
            // (The scenario the address named, if it named one: `?perf=1&scenario=first-light`.)
            if (screens != null)
            {
                screens.ChooseScenario(root.Scenario); screens.ChooseSide(Side.Us); screens.Deploy();
                // (Under the card, a few frames: Screens.Begin.)
                while (screens.Preparing || screens.State == FlowState.Start) yield return null;
                screens.Skip();
            }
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
            // soldier=30: the soldier's view over one of the player's men, taken and walked, turned all the way round at that
            // many degrees a second, the whole run: what the world round a man costs (PLAN §12.133). ads=1: down his sights.
            float turn = Number("soldier", 0f);
            if (turn > 0)
            {
                var eye = root.CameraRig.Soldier;
                if (eye.Enter(root.Driver.State, root.PlayerSide, -1, root.CameraRig.X))
                {
                    var taker = FindAnyObjectByType<Commander>();
                    if (taker != null && taker.ToggleControl()) { root.Driver.FastForward(2); yield return null; }
                    eye.TakeCut();
                    if (Param("ads") == "1") Commander.RightButtonForTest = true;
                    off += $" soldier's view over man {eye.Man}, turning {turn:F0} deg/s{(Param("ads") == "1" ? ", down the sights" : "")};";
                    // behind=14: he is put that many metres behind the enemy in his lane, by himself, looking at their backs: what
                    // is on the screen of being seen and heard (UI.SneakOverlay, PLAN §12.200), in the build itself.
                    float behind = Number("behind", 0f);
                    if (behind > 0 && Behind(root.Driver.State, eye.Man, behind)) { root.Driver.FastForward(1); yield return null; eye.Look(180f, 0f); eye.TakeCut(); off += $" {behind:F0} m behind the enemy;"; }
                    // trap=9: a tripwire laid that many metres ahead of him, up his lane: what he is shown of one as he comes on it (MatchOptions.Pointman, PLAN §12.206).
                    float trap = Number("trap", 0f);
                    if (trap > 0 && Trap(root.Driver.State, eye.Man, trap)) off += $" a trap {trap:F0} m ahead of him;";
                }
                else { off += " no man for the soldier's view;"; turn = 0; }
            }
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
                      $"{Screen.width}x{Screen.height}, the screen at {Page.Hz()} Hz");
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
                if (turn > 0) root.CameraRig.Soldier.Look(turn * Time.unscaledDeltaTime, 0f);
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
