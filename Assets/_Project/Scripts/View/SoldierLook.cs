using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The picture over a man's shoulder (PLAN §12.109). Everything the game's look was set for, it was set for a camera
    /// 44 m off the near lane and well up, looking down on the lanes: the haze begins past the far lane, the sky is lifted
    /// to read behind the treeline at the top of the picture, the grade is a map's. At a man's shoulder the sky is a third
    /// of the picture and the far end of the track is 200 m off, so the same settings wash it out: a white sky over a
    /// grey distance. While the soldier's view is on (by <see cref="CameraRig.SoldierWeight"/>, which eases in and out
    /// with the crane between views) this:
    /// - brings the sky down half a stop, so its clouds have their shape against it;
    /// - starts the haze further off and thinner, so the track and the treeline along it hold their colour;
    /// - grades the picture a photographer's way for a figure in the foreground: a little more contrast and colour, a
    ///   darker edge (a depth of field that softened the far distance was tried and left off: the owner read it as lost
    ///   quality, 2026-12-08);
    /// - draws the far foliage sharp, not blurred as a canopy seen from above is (Foliage.shader's _LovSharp);
    /// - and does not draw a man whose body is right against the lens (one of his squad passing the camera), which was a
    ///   dark shape over a fifth of the picture, cut open by the near plane.
    /// Nothing here touches the battle view: with the weight at 0 every value is the one the scene set.
    /// </summary>
    public sealed class SoldierLook : MonoBehaviour
    {
        public CameraRig Rig;

        /// <summary>The sky, in stops, against the battle view's.</summary>
        public float SkyStops = -0.5f;
        /// <summary>The haze: where it begins (m from the camera), how fast it thickens, the most it reaches.</summary>
        public float HazeFrom = 120f, HazeDensity = 0.0022f, HazeMost = 0.42f;
        /// <summary>Where the far distance begins to soften, and where it is as soft as it gets (m).</summary>
        public float FocusFar = 70f, FocusFarEnd = 260f;
        /// <summary>The highest detail step (AutoQuality.Level) that keeps the depth of field. A blur that began at a fixed
        /// 70 m was left off: the owner read the softened distance as lost quality (2026-12-08, morning). The same evening he
        /// asked for one ("we need to add some depth of field"), and it is now focused where the crosshair is (PLAN §12.134):
        /// what a man looks at is sharp, the distance past it softens, a little at the hip, more down the sights, most in a
        /// scope; the setting DEPTH OF FIELD turns it off. Kept down to the step that gives up the shadows (6).</summary>
        public int DepthStep = 5;
        /// <summary>The blur past the focus: where it begins (as a share of the focus distance past it, and metres past it),
        /// how many metres it takes to come in, and the most it reaches, at the hip, down the sights and in a scope.</summary>
        public Vector4 HipBlur = new Vector4(0.6f, 40f, 300f, 0.55f), SightsBlur = new Vector4(0.15f, 10f, 150f, 1.0f), ScopeBlur = new Vector4(0.08f, 6f, 90f, 1.5f);

        /// <summary>A man of his own side other than the one it is over, nearer the lens than this (m, from his chest), is not drawn
        /// while the view is on.</summary>
        public float NearestMan = 2.0f;
        /// <summary>An enemy is not drawn only this near the lens (m, from his chest), where he would be cut by its near plane: further,
        /// he is the man the player is facing (PLAN §12.163).</summary>
        public float NearestEnemy = 0.8f;

        private GameRoot _root;
        private readonly System.Collections.Generic.Dictionary<int, Renderer[]> _hidden = new System.Collections.Generic.Dictionary<int, Renderer[]>();
        private readonly System.Collections.Generic.List<int> _gone = new System.Collections.Generic.List<int>();
        private SkyLighting _sky;
        private Volume _volume;
        /// <summary>The picture over a man's shoulder: its exposure in stops, its contrast, and its shade lifted (LiftGammaGain's w).</summary>
        public const float EyeStops = 0.4f, EyeContrast = 12f, EyeLift = -0.01f, EyeGamma = 0.03f, EyeGain = 0.1f;
        private float _stops;
        private ColorAdjustments _grade;
        private float _mouth;
        private Light _fill;
        private DepthOfField _dof;
        private float _shown = -1f;
        /// <summary>?trace=1: every frame of a change of view logged (the flicker going in, PLAN §12.138).</summary>
        /// (Read the first time it is asked for, never in a type's initializer: the page's address may not be read there.)
        public static bool Trace => _trace ??= PerfProbe.Param("trace") == "1";
        /// <summary>?camlog=1: as well as ?trace=1's events, a line for every frame of a change of view (the crane in and out,
        /// the sights going up), which is a hundred lines a change: kept apart so ?trace=1 stays readable (the owner, 2026-12-11).</summary>
        public static bool CamLog => _camLog ??= PerfProbe.Param("camlog") == "1";
        private static bool? _camLog;
        private static bool? _trace;
        private Vector3 _hazeShown = new Vector3(-1, -1, -1);
        /// <summary>The scene's fog as the battle view has it, read while the view is the battle's, so it is put back exactly.</summary>
        private float _fogBattle = -1f;

        /// <summary>
        /// How much of Unity's own fog is kept over a man's shoulder. It thickens from the lens (exponential squared, 0.0035
        /// in the scene), which from above is the air over the lanes and on the ground was the far jungle bleached to the
        /// sky's white at 250 m: the haze that begins at a distance (_LovHaze) does the work there instead (PLAN §12.137).
        /// </summary>
        private const float FogKept = 0.5f;
        private float _focus = 80f;
        private static readonly int HazeId = Shader.PropertyToID("_LovHaze");
        private static readonly int HazeColorId = Shader.PropertyToID("_LovHazeColor");

        /// <summary>
        /// What the haze over a man's shoulder is, against the horizon's colour the battle view hazes to (PLAN §12.137): the
        /// wet air over a canopy, greyer and greener and darker than the bright sky low down, so the far jungle goes into it
        /// as a deeper green rather than paling to the sky's white.
        /// </summary>
        private static readonly Color CanopyAir = new Color(0.5f, 0.62f, 0.6f);
        private static readonly int ScaleId = Shader.PropertyToID("_Scale"), EdgeId = Shader.PropertyToID("_LovEdge");
        private static readonly int SharpId = Shader.PropertyToID("_LovSharp");

        private int _warmed, _progPrev;

        /// <summary>
        /// The soldier's view drawn once, unseen, as soon as a world is built (PLAN §12.138). The first time the view was
        /// taken, the country past the ground (some three hundred meshes and their materials) and the depth of field were
        /// drawn for the first time in the crane's first frames, and the browser stopped to upload them and build their
        /// shaders: frames of 52 and 30 ms where there are 8, a jolt at the start of every first crane. Drawn here into a
        /// small texture from the middle of the ground four ways round, with the look as it is over a man's shoulder; then
        /// everything is put back as it was, and the screen never sees it.
        /// </summary>
        private void Warm(OuterWorld outer)
        {
            _warmed = outer.Builds;
#if !UNITY_WEBGL || UNITY_EDITOR
            // (Only a browser builds its shaders on first sight; the editor's tests and captures draw their own frames.)
            return;
#endif
#pragma warning disable CS0162
            int programs = Page.Programs();
            var cam = Rig != null ? Rig.Camera : null;
            if (cam == null || _root.Ground == null) return;
            var t = cam.transform;
            var was = (t.position, t.rotation, cam.fieldOfView, cam.targetTexture);
            bool volOn = _volume != null && _volume.enabled; float volW = _volume != null ? _volume.weight : 0f;
            bool dofOn = _dof != null && _dof.active;
            outer.Warming = true;
            if (outer.Root != null) outer.Root.SetActive(true);
            if (_volume != null) { _volume.enabled = true; _volume.weight = 1f; }
            if (_dof != null) _dof.active = true;
            // Into the screen itself, as the crane will draw: the depth of field's buffers made at the screen's size and the
            // final pass's own shaders built. The frame's own drawing comes after and covers all of it, and the browser
            // shows the page only when the frame is done, so nobody sees these four.
            double z = (GroundView.NearZ + GroundView.FarZ) * 0.5;
            var at = Coords.World(0, z, (float)_root.Ground.HeightAt(0, z) + 1.7f);
            for (int h = 0; h < 4; h++)
            {
                t.SetPositionAndRotation(at, Quaternion.Euler(3f, h * 90f, 0f));
                cam.fieldOfView = 50f;
                cam.Render();
            }
            cam.targetTexture = was.targetTexture;
            t.SetPositionAndRotation(was.position, was.rotation);
            cam.fieldOfView = was.fieldOfView;
            if (_volume != null) { _volume.weight = volW; _volume.enabled = volOn; }
            if (_dof != null) _dof.active = dofOn;
            outer.Warming = false;
            if (outer.Root != null) outer.Root.SetActive(false);
            // And then for a few real frames, while the page still covers the game: what the crane draws that the four
            // pictures above did not (the cooking smoke, the plant cards turned, the frame's last pass) is drawn then.
            if (!Warmup.Done && Rig != null) Rig.WarmLookFrames = 4;
            if (Trace) Debug.Log($"[LOV] trace: the soldier's view warmed for build {_warmed}, {Page.Programs() - programs} shader programs built");
#pragma warning restore CS0162
        }

        private void Start()
        {
            _sky = FindAnyObjectByType<SkyLighting>();
            _root = FindAnyObjectByType<GameRoot>();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var grade = profile.Add<ColorAdjustments>(true);
            // (These stand in for the battle view's own, Post.asset's, while he is looked at, and are not added to them.)
            var dial = CaptureSettings.Active != null ? CaptureSettings.Active.Eye : null;
            _stops = dial != null ? dial[0] : EyeStops;
            grade.contrast.Override(dial != null ? dial[1] : EyeContrast);
            grade.saturation.Override(-2f);
            grade.postExposure.Override(_stops);
            _grade = grade;
            var shade = profile.Add<LiftGammaGain>(true);
            shade.lift.Override(new Vector4(1, 1, 1, dial != null ? dial[2] : EyeLift));
            shade.gamma.Override(new Vector4(1, 1, 1, dial != null ? dial[3] : EyeGamma));
            shade.gain.Override(new Vector4(1, 1, 1, EyeGain));
            var edge = profile.Add<Vignette>(true);
            edge.intensity.Override(0.3f);
            edge.smoothness.Override(0.5f);
            _dof = profile.Add<DepthOfField>(true);
            _dof.mode.Override(DepthOfFieldMode.Gaussian);
            _dof.gaussianStart.Override(FocusFar);
            _dof.gaussianEnd.Override(FocusFarEnd);
            _dof.gaussianMaxRadius.Override(1.0f);
            _dof.highQualitySampling.Override(false);
            var go = new GameObject("soldier look");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _volume.sharedProfile = profile;
            _volume.weight = 0f;
        }

        /// <summary>
        /// What the soldier's look puts on the picture, as it stands (?trace=1, "Air"): what it must hand back exactly
        /// when the view returns to the battle (PLAN §12.138's check that the battle view is as it was).
        /// </summary>
        public string Air()
        {
            var h = Shader.GetGlobalVector(HazeId); var c = Shader.GetGlobalColor(HazeColorId);
            float scale = _sky != null && _sky.SkyMaterial != null ? _sky.SkyMaterial.GetFloat(ScaleId) : -1f;
            return $"w {(Rig != null ? Rig.SoldierWeight : 0f):F3} fog {RenderSettings.fogDensity:F6} fogColour {RenderSettings.fogColor} haze {h.x:F4},{h.y:F6},{h.z:F4},{h.w:F4} "
                   + $"hazeColour {c} sky {scale:F5} sharp {Shader.GetGlobalFloat(SharpId):F3} volume {(_volume != null ? $"{_volume.enabled} {_volume.weight:F3}" : "-")} "
                   + $"dof {(_dof != null ? _dof.active.ToString() : "-")}";
        }

        private void LateUpdate()
        {
            float w = Rig != null ? Rig.SoldierWeight : 0f;
            bool deep = AutoQuality.Level <= DepthStep && (_root == null || _root.Settings == null || _root.Settings.DepthOfField);
            if (_dof != null && _dof.active != deep) _dof.active = deep;
            if (deep && w > 0.001f) Focus();
            HideNearMen(w > 0.5f);
            ClearTower(w > 0.5f);
            ClearLens(w > 0.5f);
            Shader.SetGlobalFloat(LensNearId, w > 0.5f ? LensNearNow() : 0f);
            ClearLine(w);
            Adapt(w);
            Rings(w);
            if (w <= 0.001f && _root != null && _root.Outer != null && _root.Outer.Builds != _warmed && _sky != null) Warm(_root.Outer);
            var haze = HazeHere();
            int progNow = Trace ? Page.Programs() : 0;
            if (Trace && (w > 0f && w < 1f || !Mathf.Approximately(w, _shown)))
            {
                if (progNow != _progPrev) Debug.Log($"[LOV] trace: {progNow - _progPrev} shader programs built since the frame before");
                var c = Rig != null ? Rig.Camera : null;
                if (CamLog) Debug.Log($"[LOV] trace f{Time.frameCount} p{Page.Programs()} t{Time.unscaledTime:F3} dt{Time.unscaledDeltaTime * 1000:F1} w{w:F3} level{AutoQuality.Level} "
                          + $"dof{(_dof != null && _dof.active ? 1 : 0)} vol{(_volume != null ? _volume.weight : -1):F2} fog{RenderSettings.fogDensity:F5} "
                          + (c != null ? $"cam({c.transform.position.x:F1},{c.transform.position.y:F1},{c.transform.position.z:F1}) fov{c.fieldOfView:F1} near{c.nearClipPlane:F2} far{c.farClipPlane:F0}" : ""));
            }
            _progPrev = progNow;
            if (Mathf.Approximately(w, _shown) && haze == _hazeShown) return;
            _shown = w;
            _hazeShown = haze;
            HazeFrom = haze.x; HazeDensity = haze.y; HazeMost = haze.z;
            if (_volume != null)
            {
                _volume.weight = w;
                _volume.enabled = w > 0.001f;
            }
            // The far foliage's blur (Foliage.shader's MipBias), made for a canopy seen from above, given up.
            Shader.SetGlobalFloat(SharpId, w);
            if (_sky == null) return;
            // From the battle view's values, which SkyLighting set and keeps: at weight 0 they are put back exactly.
            if (_sky.SkyMaterial != null) _sky.SkyMaterial.SetFloat(ScaleId, _sky.Scale * Mathf.Pow(2f, _sky.SkyStops + SkyStops * w));
            Shader.SetGlobalVector(HazeId, new Vector4(Mathf.Lerp(_sky.HazeFrom, HazeFrom, w), Mathf.Lerp(_sky.HazeDensity, HazeDensity, w),
                                                       Mathf.Lerp(_sky.HazeMost, HazeMost, w), _sky.HazeHigher));
            var air = Color.Lerp(_sky.HorizonLinear, _sky.HorizonLinear * CanopyAir, w);
            Shader.SetGlobalColor(HazeColorId, air);
            Shader.SetGlobalFloat(EdgeId, SkyLighting.Edge * (1f - w));
            if (_fogBattle < 0f || w <= 0f) _fogBattle = RenderSettings.fogDensity;
            RenderSettings.fogDensity = Mathf.Lerp(_fogBattle, _fogBattle * FogKept, w);
            RenderSettings.fogColor = air.gamma;
        }

        /// <summary>
        /// The haze over a man's shoulder on this map (PLAN §12.134): the highlands' air clear, the lowlands' wetter, and at
        /// night (The Dikes, The Sappers) the dark closing in sooner, so the country past the ground (OuterWorld) goes into
        /// it rather than standing against the sky. (x where it begins, m; y how fast it thickens; z the most it reaches.)
        /// </summary>
        private Vector3 HazeHere()
        {
            var map = _root != null ? _root.WorldMap : null;
            bool night = _root != null && _root.Scenario != null && _root.Scenario.TimeOfDay == "night";
            if (night) return new Vector3(70f, 0.0025f, 0.5f);
            if (map != null && map.Theatre == "lowlands") return new Vector3(100f, 0.0018f, 0.55f);
            return new Vector3(120f, 0.0015f, 0.5f);
        }

        /// <summary>
        /// Where the crosshair is: along the camera's line to the ground (the ground's own heights, and past its edge the
        /// outer world's), or 600 m when it is on the sky; eased, so the focus pulls rather than jumps. Then the blur set
        /// past it, by how far the view is down the sights or in a scope.
        /// </summary>
        private void Focus()
        {
            var cam = Rig != null ? Rig.Camera : null;
            if (cam == null || _root == null || _root.Ground == null || _dof == null) return;
            Vector3 o = cam.transform.position, f = cam.transform.forward;
            float hit = 600f;
            float prev = 0f;
            for (float d = 1f; d < 600f; d += d < 60f ? 1f : d < 200f ? 3f : 8f)
            {
                var p = o + f * d;
                double sx = p.x, sz = Coords.SimZ(p.z);
                double gy = OuterWorld.Outside(sx, sz) > 0 && _root.Outer != null ? _root.Outer.HeightAt(sx, sz) : _root.Ground.HeightAt(sx, sz);
                if (p.y <= gy) { hit = Mathf.Lerp(prev, d, 0.5f); break; }
                prev = d;
            }
            _focus = Mathf.Lerp(_focus, hit, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            var eye = Rig.Soldier;
            bool scope = eye.Aim == LanesOfVietnam.Sim.Sight.Scope || eye.Aim == LanesOfVietnam.Sim.Sight.ScopeHigh;
            float ads = eye.On ? eye.AdsWeight : 0f;
            var b = Vector4.Lerp(HipBlur, scope ? ScopeBlur : SightsBlur, ads);
            float start = _focus * (1f + b.x) + b.y;
            _dof.gaussianStart.Override(start);
            _dof.gaussianEnd.Override(start + b.z);
            _dof.gaussianMaxRadius.Override(b.w);
        }

        // (Renderer.forceRenderingOff, which nothing else in the game sets: the figures' own switching of what they hold
        // and how far off they are drawn is left as it is, and a man let go of is drawn again exactly as he was.)
        /// <summary>The pieces of the watchtower put out of the picture (their shadows kept), and how each was drawn.</summary>
        private readonly Dictionary<Renderer, ShadowCastingMode> _towerOut = new Dictionary<Renderer, ShadowCastingMode>();
        private readonly List<Renderer> _towerBack = new List<Renderer>();

        /// <summary>
        /// Over the shoulder of a man up the watchtower, the camera stands outside its deck, and its roof, cabin, posts and
        /// bags were between the lens and him: a blurred plank over most of the picture (the owner, 2026-12-11, for every
        /// squad that goes up). Each piece of the tower (it is built in pieces, to come apart) whose box the line from the
        /// lens to his head and shoulders passes through, or that the lens is in, is not drawn while he is looked at; its
        /// shadow stays, so he is still in the shade of the roof.
        /// </summary>
        private void ClearTower(bool on)
        {
            var tower = _root != null && _root.Dressing != null ? _root.Dressing.Tower : null;
            var cam = Rig != null ? Rig.Camera : null;
            _towerBack.Clear();
            Transform head = null;
            if (on && tower != null && cam != null && _root.Driver != null)
            {
                int id = Rig.Soldier.Man;
                var st = _root.Driver.State;
                if (id >= 0 && id < st.Men.Count && st.Men[id].High > 1.5)
                {
                    var fig = _root.ArmyView != null ? _root.ArmyView.FigureOf(id) : null;
                    head = fig != null ? (fig.Head != null ? fig.Head : fig.Chest) : null;
                }
            }
            if (head != null)
            {
                var eye = cam.transform.position;
                // (His head, and a little under it: the line to his shoulders too.)
                var to = new[] { head.position + Vector3.up * 0.15f, head.position - Vector3.up * 0.35f };
                foreach (var r in tower.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    b.Expand(0.3f);
                    bool between = b.Contains(eye);
                    foreach (var p in to)
                    {
                        if (between) break;
                        var d = p - eye;
                        float len = d.magnitude;
                        // (Up to just short of him: what he stands on, and the rail beside him, stay.)
                        if (len > 0.5f && b.IntersectRay(new Ray(eye, d / len), out float hit) && hit < len - 0.45f) between = true;
                    }
                    if (between)
                    {
                        if (!_towerOut.ContainsKey(r)) { _towerOut[r] = r.shadowCastingMode; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; }
                    }
                }
                foreach (var r in _towerOut.Keys)
                {
                    if (r == null) { _towerBack.Add(r); continue; }
                    var b = r.bounds; b.Expand(0.3f);
                    bool still = b.Contains(eye);
                    foreach (var p in to)
                    {
                        var d = p - eye; float len = d.magnitude;
                        if (len > 0.5f && b.IntersectRay(new Ray(eye, d / len), out float hit) && hit < len - 0.45f) still = true;
                    }
                    if (!still) _towerBack.Add(r);
                }
            }
            else _towerBack.AddRange(_towerOut.Keys);
            foreach (var r in _towerBack)
            {
                if (r != null) r.shadowCastingMode = _towerOut[r];
                _towerOut.Remove(r);
            }
        }

        private readonly List<Renderer> _small = new List<Renderer>();
        private readonly Dictionary<Renderer, ShadowCastingMode> _lensOut = new Dictionary<Renderer, ShadowCastingMode>();
        private readonly List<Renderer> _lensBack = new List<Renderer>();
        private float _smallAt = -10f;

        /// <summary>
        /// Anything small (a man, his kit, a prop: not the ground or the merged dressing) whose box comes within a metre and a
        /// half of the lens, other than the man the camera is over, is not drawn while it is that close; its shadow stays. On
        /// Rice Fields a figure a metre before the lens filled the picture (the owner's Chrome, 2026-12-11).
        /// </summary>
        /// <summary>How near the lens a plant of the foliage shader is drawn in the soldier's view, metres (Foliage.shader's LensFade).</summary>
        public const float LensNear = 1.6f;
        private static readonly int LensNearId = Shader.PropertyToID("_LovLensNear");

        /// <summary>
        /// How near the lens plants are thinned now: LensNear, or as far as the man the camera is over, to LensNearMost. In a
        /// cave's mouth on The Razorback the camera sat 2.5 m behind him and the grass between filled the picture, him unseen
        /// (2026-12-21, PLAN §12.156); at 1.6 m only the first metre of it was let go.
        /// </summary>
        /// <summary>
        /// A cave's mouth (The Razorback): a man walked in under the karst was lit by the little sky that reaches round the
        /// rock, black against the bright opening (PLAN §12.162). As far as he or the lens is in the mouth, the picture is
        /// opened a little (<see cref="MouthStops"/>) and a soft light without shadows is put between him and the lens, a
        /// reflector's worth, that reaches him and the mouth's sides and not the country outside; both ease in over a second or so, as an eye
        /// takes to the dark, and out again as he comes out.
        /// </summary>
        private void Adapt(float w)
        {
            float want = w > 0.5f ? MouthDepth() : 0f;
            _mouth = Mathf.MoveTowards(_mouth, want, Time.unscaledDeltaTime * (want > _mouth ? 0.8f : 1.5f));
            float k = Mathf.SmoothStep(0f, 1f, _mouth);
            if (_grade != null) _grade.postExposure.value = _stops + MouthStops * k;
            var cam = Rig != null ? Rig.Camera : null;
            if (k > 0.01f && cam != null)
            {
                if (_fill == null)
                {
                    var go = new GameObject("cave fill");
                    _fill = go.AddComponent<Light>();
                    _fill.type = LightType.Point;
                    _fill.shadows = LightShadows.None;
                    _fill.color = new Color(1f, 0.93f, 0.82f);
                    _fill.range = MouthFillRange;
                }
                // (A metre and a half from him toward the lens, over his chest: by the lens it lit the grass before it and
                // hardly him, the light falling off with the square of its reach.)
                int man = Rig.Soldier != null ? Rig.Soldier.Man : -1;
                var f = _root != null && _root.ArmyView != null ? _root.ArmyView.FigureOf(man) : null;
                Vector3 chest = f != null ? f.transform.position + Vector3.up * 1.2f : cam.transform.position;
                Vector3 toLens = cam.transform.position - chest;
                _fill.transform.position = chest + (toLens.sqrMagnitude > 1e-4f ? toLens.normalized * Mathf.Min(1.5f, toLens.magnitude) : Vector3.zero);
                _fill.intensity = MouthFill * k;
                _fill.enabled = true;
            }
            else if (_fill != null) _fill.enabled = false;
        }
        public const float MouthStops = 0.5f, MouthFill = 2.5f, MouthFillRange = 4f;

        /// <summary>How far the man the camera is on, or the lens, is in a cave's mouth on the back lane, 0 (out in the open) to 1 (at its back).</summary>
        private float MouthDepth()
        {
            var map = _root != null ? _root.WorldMap : null;
            var st = _root != null && _root.Driver != null ? _root.Driver.State : null;
            int man = Rig != null && Rig.Soldier != null ? Rig.Soldier.Man : -1;
            if (map == null || map.Caves.Length == 0 || st == null || man < 0 || man >= st.Men.Count) return 0f;
            var m = st.Men[man];
            var cam = Rig.Camera;
            double camX = cam != null ? cam.transform.position.x : m.X, camZ = cam != null ? Coords.SimZ(cam.transform.position.z) : m.Z;
            int back = map.Lanes.Length - 1;
            float most = 0f;
            foreach (var k in map.Caves)
            {
                if (k.Lane != back) continue;
                if (System.Math.Abs(m.X - k.X) < 2.2) most = Mathf.Max(most, Mathf.Clamp01((float)((WorldDressing.CliffFootZ + 1.0 - m.Z) / 2.5)));
                if (System.Math.Abs(camX - k.X) < 2.2) most = Mathf.Max(most, Mathf.Clamp01((float)((WorldDressing.CliffFootZ + 1.0 - camZ) / 2.5)));
            }
            return most;
        }

        private float LensNearNow()
        {
            var cam = Rig != null ? Rig.Camera : null;
            int man = Rig != null && Rig.Soldier != null ? Rig.Soldier.Man : -1;
            var f = cam != null && _root != null && _root.ArmyView != null ? _root.ArmyView.FigureOf(man) : null;
            if (f == null) return LensNear;
            float d = Vector3.Distance(cam.transform.position, f.transform.position + Vector3.up * 1.0f);
            return Mathf.Max(Mathf.Clamp(d + 0.3f, LensNear, LensNearMost), SightsReach(cam.fieldOfView));
        }

        /// <summary>
        /// How near the lens plants are let go down the sights, metres (PLAN §12.175): a narrower lens draws a plant that much
        /// bigger, and a bamboo three metres off filled the sights. From LensNear at the hip's lens to about 5 m in the sights
        /// and SightsNearMost in a scope; past that a stand hides what is behind it, as it does in the match (Screens).
        /// </summary>
        public static float SightsReach(float fov)
        {
            float closer = Mathf.Tan((float)SoldierShot.Lens * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(Mathf.Max(1f, fov) * 0.5f * Mathf.Deg2Rad);
            return Mathf.Clamp(LensNear + (closer - 1f) * 4.7f, LensNear, SightsNearMost);
        }
        public const float SightsNearMost = 8f;

        private static readonly int ClearId = Shader.PropertyToID("_LovClear"), ClearTanId = Shader.PropertyToID("_LovClearTan");
        /// <summary>The gap's half-width over its distance (7.5 degrees: the height of the picture zoomed in), how far short of the ground looked at it ends, metres.</summary>
        public const float ClearTan = 0.13f, ClearShort = 1f;

        /// <summary>
        /// The command camera zoomed in (PLAN §12.176): it looks at the middle lane past the bamboo on the near side of it, 17 to
        /// 24 m from the lens in HIGH and ALONG on The Razorback, and at the narrow end of the zoom it was up to 94% of the
        /// picture. HIGH and ALONG from half the dolly; BATTLE and GROUND only past the dolly, on the lens's own zoom. A round gap is opened through the plants along the line looked, as far as ClearShort before the ground it
        /// meets, wider as the view comes in and none of it from where it starts (Foliage.shader's ClearLine).
        /// </summary>
        private void ClearLine(float w)
        {
            var cam = Rig != null ? Rig.Camera : null;
            var ground = _root != null ? _root.Ground : null;
            bool above = Rig != null && (Rig.Mode == CameraRig.Look.High || Rig.Mode == CameraRig.Look.Along);
            float k = cam != null && ground != null && w <= 0.001f ? Mathf.SmoothStep(0f, 1f, above ? (Rig.Zoomed - 0.4f) / 0.6f : (Rig.Zoomed - 1f) / 0.5f) : 0f;
            Shader.SetGlobalFloat(ClearTanId, ClearTan * k);
            if (k <= 0f) return;
            // (As far as the ground, or the back lane where the line passes over it: from the battle view it is nearly level.)
            float back = _root.WorldMap != null && _root.WorldMap.Lanes.Length > 0 ? (float)_root.WorldMap.Lanes[_root.WorldMap.Lanes.Length - 1] : -6f;
            Vector3 eye = cam.transform.position, dir = cam.transform.forward;
            float far = 60f;
            for (float d = 6f; d < 60f; d += 1f)
            {
                var p = eye + dir * d;
                if (p.y < ground.HeightAt(p.x, Coords.SimZ(p.z)) + 1f || Coords.SimZ(p.z) < back) { far = d; break; }
            }
            Shader.SetGlobalVector(ClearId, new Vector4(dir.x, dir.y, dir.z, far - ClearShort));
        }
        public const float LensNearMost = 4.5f;

        private void ClearLens(bool on)
        {
            var cam = Rig != null ? Rig.Camera : null;
            _lensBack.Clear();
            if (on && cam != null && _root != null && _root.ArmyView != null)
            {
                if (Time.unscaledTime - _smallAt > 2f)
                {
                    _smallAt = Time.unscaledTime;
                    _small.Clear();
                    foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.bounds.extents.magnitude < 3f) _small.Add(r);
                }
                var own = _root.ArmyView.FigureOf(Rig.Soldier.Man);
                var ownT = own != null ? own.transform : null;
                var eye = cam.transform.position;
                const float near = 1.5f;
                foreach (var r in _small)
                {
                    if (r == null || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly && !_lensOut.ContainsKey(r)) continue;
                    if (ownT != null && r.transform.IsChildOf(ownT)) continue;
                    bool close = r.bounds.SqrDistance(eye) < near * near;
                    if (close && !_lensOut.ContainsKey(r))
                    {
                        _lensOut[r] = r.shadowCastingMode; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        if (Trace) Debug.Log($"[LOV] trace lens: {r.name} ({r.transform.root.name}) not drawn, {Mathf.Sqrt(r.bounds.SqrDistance(eye)):F2} m from the lens");
                    }
                    else if (!close && _lensOut.ContainsKey(r)) _lensBack.Add(r);
                }
            }
            else _lensBack.AddRange(_lensOut.Keys);
            foreach (var r in _lensBack)
            {
                if (r != null) r.shadowCastingMode = _lensOut[r];
                _lensOut.Remove(r);
            }
        }

        private SelectionRings _rings;
        private float _ringsOccluded = -1f;
        private static readonly int OccludedId = Shader.PropertyToID("_Occluded");

        /// <summary>
        /// The selection rings show faintly through what is in front of them (Ring.shader's hidden pass), which reads in the
        /// battle view, where a man is behind a wall; over a man's shoulder that drew them on the planks and logs before the
        /// lens. There they are drawn only where they are seen.
        /// </summary>
        private void Rings(float w)
        {
            // (Not in the editor: the material is the asset there, and a capture or a test would write it to disk.)
            if (Application.isEditor) return;
            if (_rings == null) _rings = FindAnyObjectByType<SelectionRings>();
            var mat = _rings != null ? _rings.RingMaterial : null;
            if (mat == null) return;
            if (_ringsOccluded < 0f) _ringsOccluded = mat.GetFloat(OccludedId);
            float want = Mathf.Lerp(_ringsOccluded, 0f, Mathf.Clamp01(w * 2f));
            if (!Mathf.Approximately(mat.GetFloat(OccludedId), want)) mat.SetFloat(OccludedId, want);
        }

        private void HideNearMen(bool on)
        {
            _gone.Clear();
            var st = on && _root != null && _root.Driver != null ? _root.Driver.State : null;
            var cam = Rig != null ? Rig.Camera : null;
            if (st != null && cam != null)
            {
                var eye = cam.transform.position;
                float near2 = NearestMan * NearestMan, enemy2 = NearestEnemy * NearestEnemy;
                // (His own side's men crowd round him and are hidden at two metres; the enemy are not, or a PAVN at arm's length
                // in front of the sights was not there: the Razorback's sights test, 2026-12-22, two live men 0.8 to 2.2 m before
                // the lens drawn as nobody.)
                int held = Rig.Soldier.Man;
                var side = held >= 0 && held < st.Men.Count ? (int)st.Men[held].Side : -1;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    bool close = false;
                    // (Never the man the camera is over: wheeled in to him, he is the picture. Unless the camera is at his own
                    // eye, down his sights: then his head and arms are inside the lens.)
                    bool eyeMan = m.Id == Rig.Soldier.Man;
                    if (eyeMan && m.Alive && Rig.Soldier.Controlling && Rig.Soldier.AdsWeight > 0.5f) close = true;
                    else if (m.Alive && !eyeMan)
                    {
                        var (x, z) = _root.ArmyView.Where(_root.Driver, m.Id);
                        var at = Coords.World(x, z, (float)_root.Ground.HeightAt(x, z) + (float)m.High + 1.0f);
                        close = (at - eye).sqrMagnitude < ((int)m.Side == side ? near2 : enemy2);
                    }
                    if (close && !_hidden.ContainsKey(m.Id))
                    {
                        var fig = _root.ArmyView.FigureOf(m.Id);
                        if (fig == null) continue;
                        var rs = fig.GetComponentsInChildren<Renderer>(true);
                        foreach (var r in rs) r.forceRenderingOff = true;
                        _hidden[m.Id] = rs;
                    }
                    else if (!close && _hidden.ContainsKey(m.Id)) _gone.Add(m.Id);
                }
            }
            else foreach (var id in _hidden.Keys) _gone.Add(id);
            foreach (var id in _gone)
            {
                foreach (var r in _hidden[id]) if (r != null) r.forceRenderingOff = false;
                _hidden.Remove(id);
            }
        }
    }
}
