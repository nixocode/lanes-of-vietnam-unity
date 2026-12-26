using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LanesOfVietnam.View
{
    /// <summary>The detail the game draws at. Auto (appended: a saved choice keeps its number) is chosen by the frame time.
    /// Sharp (appended too) draws half as many pixels again each way as the screen has, and scales them down (PLAN §12.142).</summary>
    public enum QualityTier { Low, Medium, High, Auto, Sharp }

    /// <summary>
    /// What the player can set (PLAN §12.5): quality, volumes, subtitles,
    /// camera shake, the HUD. Saved with PlayerPrefs — IndexedDB in a browser —
    /// on a best-effort basis: the game works the same when storage is empty,
    /// blocked or throws.
    /// </summary>
    /// <summary>
    /// What a quality draws (PLAN §12.82). Each costs the graphics chip or the processor something a slow machine may
    /// not have: the share of the screen's resolution drawn; how far shadows reach (0: none); SMAA, the edges'
    /// smoothing; the share of plants left out far off (by depth, each plant by its own number, so there is no line
    /// where they stop); and Thrifty: smoke drawn only where it can be seen well (a faint puff and the farthest of
    /// many left out), and the men far off or off the screen animated less often.
    /// </summary>
    public readonly struct Detail
    {
        public readonly float Scale, Shadows;
        public readonly bool Smaa;
        public readonly float Thin;
        public readonly bool Thrifty;
        /// <summary>MSAA's samples a pixel (1: none). With more than one the plants' edges are drawn by alpha-to-coverage (PLAN §12.159).</summary>
        public readonly int Msaa;

        public Detail(float scale, float shadows, bool smaa = true, float thin = 0f, bool thrifty = false, int msaa = 1)
        { Scale = scale; Shadows = shadows; Smaa = smaa; Thin = thin; Thrifty = thrifty; Msaa = msaa; }

        /// <summary>Metres of depth from the camera beyond which plants begin to be left out, and over which the share grows to all of <see cref="Thin"/>.</summary>
        public const float ThinFrom = 70f, ThinOver = 60f;

        /// <summary>
        /// HIGH: the full resolution, shadows to 110 m, and 4x MSAA in place of SMAA (PLAN §12.159), so the plants' edges are
        /// smoothed by their coverage, as the rest of the picture's are. Measured at 2592 x 1370 on the owner's M4 Pro at
        /// 75 Hz: 13.4 ms a frame and no long frames in a minute, against 13.4 to 15.9 and up to 19 a line with SMAA.
        /// </summary>
        public static readonly Detail High = new Detail(1f, 110f, smaa: false, msaa: 4);
        /// <summary>
        /// SHARP (PLAN §12.142; the owner, 2026-12-09: "the max fps possible while keeping graphics sharp"): HIGH drawn at
        /// 1.5 times the screen's resolution each way, 2.25 times the pixels, and scaled down to it, so edges, the far
        /// plants and the wire are smoother than SMAA alone makes them. Measured free on the owner's M4 Pro at 75 Hz (13.4 ms
        /// a frame at 1.0 and at 1.5, none long; at 2.0 one frame in ten went long). A choice, not a step of AUTO: a frame
        /// held to the screen reads the same whether the graphics take a third of it or all of it, so AUTO cannot tell a
        /// machine with room for it from one without.
        /// </summary>
        /// Without SMAA (PLAN §12.147): drawn at 2.25 times the pixels the edges are already smoothed, and SMAA over 3,888 by
        /// 2,055 was what ran one frame in twenty past a 120 Hz screen's 8.3 ms (32 to 87 long frames in 10 s; without it
        /// 0 to 52, and HIGH none).
        public static readonly Detail Sharp = new Detail(1.5f, 110f, smaa: false);
        public static readonly Detail Medium = new Detail(0.86f, 80f);
        public static readonly Detail Low = new Detail(0.72f, 0f, smaa: false, thin: 0.45f, thrifty: true);

        /// <summary>What it has given up, for the settings' AUTO button: the last thing it turned off, or nothing.</summary>
        public string GivenUp()
            => Shadows <= 0f ? "NO SHADOWS" : Thrifty ? "LESS SMOKE" : Thin > 0f ? "FEWER FAR PLANTS" : !Smaa && Msaa <= 1 ? "NO SMAA"
               : Shadows < High.Shadows ? "SHORTER SHADOWS" : "";
    }

    [Serializable]
    public sealed class GameSettings
    {
        /// <summary>Auto for anyone who has not chosen: the game finds what the machine can draw (AutoQuality).</summary>
        public QualityTier Quality = QualityTier.Auto;
        [Range(0, 1)] public float Master = 0.9f;
        [Range(0, 1)] public float Effects = 1f;
        [Range(0, 1)] public float Music = 0.7f;
        [Range(0, 1)] public float Ambience = 0.8f;
        [Range(0, 1)] public float Voice = 1f;
        public bool Subtitles = true;
        public bool CameraShake = true;
        /// <summary>Blood in quantity, and limbs taken off by a burst. Off: a little blood, and whole bodies.</summary>
        public bool Gore = true;
        public bool HideHud;
        /// <summary>The right button raises a walked man's sights while it is held (false), or a press raises them and the next lowers them (true).</summary>
        public bool AimToggle;
        /// <summary>In the soldier's view, the distance past what the crosshair is on drawn soft, more down the sights and in a
        /// scope (SoldierLook, PLAN §12.133). The battle view has none either way.</summary>
        public bool DepthOfField = true;
        /// <summary>While the player walks a man, his side's rifle and weapons squads are bought for him as the points come in,
        /// into the lane he is in (Commander.AutoDeploy; the owner, 2026-12-21: "squads auto select and deploy when in third
        /// person mode"). PLAN §12.170.</summary>
        public bool AutoDeploy = true;
        /// <summary>FRAME RATE: frames a second at most, 0 for the screen's own (FrameLimit, PLAN §12.168). Fewer frames, less
        /// power drawn and a cooler laptop; the screen's own, the smoothest.</summary>
        public int FrameLimit;
        /// <summary>For testing: the man the player walks cannot be killed (CommandKind.God). Off, and not kept between visits.</summary>
        [NonSerialized] public bool God;

        private const string Key = "lov_settings";

        public static GameSettings Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(Key, "");
                if (!string.IsNullOrEmpty(json)) return JsonUtility.FromJson<GameSettings>(json) ?? new GameSettings();
            }
            catch { /* storage blocked or corrupt: defaults */ }
            return new GameSettings();
        }

        public void Save()
        {
            try
            {
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
                PlayerPrefs.Save();
            }
            catch { /* best effort */ }
        }

        private static UniversalRenderPipelineAsset _runtimePipeline;

        /// <summary>
        /// Apply the quality tier to a runtime copy of the pipeline asset. A copy,
        /// because in the Editor changing the asset itself would rewrite the
        /// project file on disk from inside play mode.
        /// </summary>
        public void ApplyQuality()
        {
            if (_runtimePipeline == null)
            {
                var original = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (original == null) return;
                _runtimePipeline = UnityEngine.Object.Instantiate(original);
                _runtimePipeline.name = original.name + " (runtime)";
                QualitySettings.renderPipeline = _runtimePipeline;
            }
            switch (Quality)
            {
                // Auto starts at the top (on a phone lower, PLAN §12.105) and AutoQuality takes it down from there, a step
                // at a time.
                case QualityTier.Auto:
                    AutoQuality.ResetAt(AutoQuality.First);
                    SetLevel(AutoQuality.First);
                    break;
                case QualityTier.Low: Apply(Detail.Low); break;
                case QualityTier.Medium: Apply(Detail.Medium); break;
                case QualityTier.Sharp: Apply(Detail.Sharp); break;
                default: Apply(Detail.High); break;
            }
        }

        /// <summary>One of AutoQuality's steps.</summary>
        public static void SetLevel(int level) => Apply(AutoQuality.Levels[Mathf.Clamp(level, 0, AutoQuality.Levels.Length - 1)]);

        /// <summary>What is drawn now (the last <see cref="Apply"/>).</summary>
        public static Detail Now { get; private set; } = Detail.High;

        /// <summary>
        /// Draw at this detail: the pipeline's resolution and shadows, the camera's SMAA, the far plants (the foliage's
        /// shader), and what CombatView and ArmyView read from <see cref="Now"/> (the smoke, the far men).
        /// </summary>
        public static void Apply(Detail d)
        {
            Now = d;
            if (_runtimePipeline != null)
            {
                _runtimePipeline.renderScale = d.Scale;
                _runtimePipeline.shadowDistance = d.Shadows;
                _runtimePipeline.msaaSampleCount = Mathf.Max(1, d.Msaa);
            }
            var cam = Camera.main;
            // (The scene's camera is built with MSAA refused, SceneBuilder; a detail with samples allows it.)
            if (cam != null) cam.allowMSAA = d.Msaa > 1;
            var data = cam != null ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
            // (Not under a capture, which sets its own.)
            if (data != null && CaptureSettings.Active == null)
                data.antialiasing = d.Smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            Shader.SetGlobalFloat(ThinId, d.Thin);
            Shader.SetGlobalFloat(CoverageId, d.Msaa > 1 ? 1f : 0f);
            Shader.SetGlobalVector(ThinAtId, new Vector4(Detail.ThinFrom, Detail.ThinOver));
        }

        private static readonly int ThinId = Shader.PropertyToID("_LovThin"), ThinAtId = Shader.PropertyToID("_LovThinAt"),
            CoverageId = Shader.PropertyToID("_LovCoverage");

        /// <summary>The render scale the current tier asks for, for the audit.</summary>
        public static float RuntimeRenderScale => _runtimePipeline != null ? _runtimePipeline.renderScale : 1f;
    }
}
