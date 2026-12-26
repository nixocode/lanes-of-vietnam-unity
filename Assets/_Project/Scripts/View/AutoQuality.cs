using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// QUALITY: AUTO (GameSettings). The owner, 2026-10-14: friends playing the demo had "the frames dropped to very
    /// low"; "add the automatic detail, but also have manual settings".
    ///
    /// Everything is drawn in the player's own browser on his own graphics, so a laptop's chip can take five to ten
    /// times as long as the Mac the game is measured on. What costs most on a weak chip is pixels: the screen's
    /// resolution, and on a Retina or 4K screen there are four times as many. So Auto watches the time each frame
    /// takes and draws fewer pixels when they come too slowly: a step down, from all of them to half in each
    /// direction (a quarter of the pixels), the shadows' reach shortened toward the bottom. When frames come at the
    /// screen's own pace for a while, it tries a step up again; a step that was too much is not tried again for a
    /// time. The picture the camera frames is the same at every step; it is only sharper or softer. Further down it gives
    /// up SMAA, a share of the far plants, some smoke, the far men's every frame and the shadows (PLAN §12.82).
    ///
    /// The screen's own rate, and the resolution last (PLAN §12.142; the owner, 2026-12-09: "the max fps possible while
    /// keeping graphics sharp"). Auto aims at the rate the screen shows frames at (Page.Hz: 120 on a ProMotion Mac), not at
    /// a 60 Hz screen's. But the frames past 60 are bought only with what nobody looks at: the shadows' reach, a share of
    /// the far plants, the thrifty smoke and far men. A step that draws fewer pixels is taken, and given back, by a 60 Hz
    /// screen's measure alone, as before: on a fast screen the picture stays sharp and the frames go as high as the rest
    /// can take them.
    ///
    /// Manual LOW, MEDIUM and HIGH stay as they are and are never changed by it.
    /// </summary>
    public sealed class AutoQuality : MonoBehaviour
    {
        /// <summary>
        /// The steps, step 0 the top: each gives up one thing more (PLAN §12.82). What is not seen first, at the full
        /// resolution (PLAN §12.142): the thrifty smoke and far men first (PLAN §12.167: a fight's frame is the processor's,
        /// 11 of its 17 ms before the drawing in the owner's Chrome, and the far men posed less often is what gives the
        /// processor its time back), then the shadows' reach and the far plants. Then the resolution
        /// and SMAA, the shadows, and the resolution again. Steps 5 to 8 are §12.82's (a phone starts at 5; the soldier's
        /// view keeps its depth of field to 5, SoldierLook.DepthStep). The top is HIGH itself, with its 4x MSAA (PLAN §12.160),
        /// so the picture is the same whichever the player lands on; the step below goes back to SMAA.
        /// </summary>
        public static readonly Detail[] Levels =
        {
            Detail.High,
            new Detail(1.00f, 110f, thrifty: true),
            new Detail(1.00f, 90f, thrifty: true),
            new Detail(1.00f, 75f, thin: 0.45f, thrifty: true),
            new Detail(0.85f, 75f, thin: 0.45f, thrifty: true),
            new Detail(0.75f, 75f, smaa: false, thin: 0.45f, thrifty: true),
            new Detail(0.70f, 0f, smaa: false, thin: 0.45f, thrifty: true),
            new Detail(0.60f, 0f, smaa: false, thin: 0.6f, thrifty: true),
            new Detail(0.50f, 0f, smaa: false, thin: 0.6f, thrifty: true),
        };
        public const int Top = 0;
        /// <summary>
        /// Where Auto starts on a phone or a tablet (PLAN §12.105): three quarters of the resolution, no SMAA, fewer far
        /// plants, thrifty smoke and men, shadows 75 m. A phone's graphics are a fraction of a laptop's, and starting at the
        /// top it spent its first seconds of every match stepping down through frames it could not draw. It climbs from
        /// here as a computer climbs, when the frames come at the screen's pace. Not measured on a phone yet.
        /// </summary>
        public const int PhoneStart = 5;
        /// <summary>Where Auto starts on this device.</summary>
        public static int First => Page.Touch ? PhoneStart : Top;

        /// <summary>
        /// Milliseconds a frame, smoothed, above which it steps down (under 45 frames a second), and below which it may
        /// step up (at a 60 Hz screen's own pace, which a browser holds frames to); and the seconds each must hold. These
        /// are a 60 Hz screen's, and the measure of every step that changes the resolution; any other step is measured
        /// against the screen's own frame (<see cref="SlowShare"/> and <see cref="EasyShare"/> of it, PLAN §12.142).
        /// </summary>
        public const float SlowMs = 22f, EasyMs = 18.5f, SlowFor = 1.5f, EasyFor = 6f;
        /// <summary>The same two as shares of the screen's own frame: 22 and 18.5 ms are 1.32 and 1.11 of 60 Hz's 16.7.</summary>
        public const float SlowShare = 1.32f, EasyShare = 1.11f;

        /// <summary>The screen's rate, frames a second (Page.Hz, read once a second). Set by the tests.</summary>
        public static int ScreenHz = 60;
        private static float _hzReadAt = -10f;
        /// <summary>
        /// Seconds a step that proved too much is not tried again: the first time. Each time it proves too much again the wait
        /// doubles, and after <see cref="Tries"/> times it is not tried again until the page is loaded again or the
        /// quality chosen again (PLAN, "Flicker", 2026-12-25). On
        /// the owner's 120 Hz screen HIGH took 13.4 ms and the step below it under 9: AUTO went up every half minute, was too
        /// slow a second and a half later and came down, and every time the plants' edges, the shadows' reach and the far men
        /// changed in front of him, which he saw as things flickering.
        /// </summary>
        public const float Burned = 30f;
        public const int Tries = 3;

        public static int Level { get; private set; }
        /// <summary>The share of the screen's resolution drawn now, for the settings' button.</summary>
        public static float Scale => Levels[Level].Scale;

        private static float _ema = 16.7f, _slow, _easy;
        private static readonly float[] _failedAt = new float[Levels.Length];
        private static readonly int[] _fails = new int[Levels.Length];

        /// <summary>Seconds a step that has proved too much this often waits before it is tried again (infinite: never).</summary>
        public static float WaitAfter(int fails) => fails <= 0 ? 0f : fails >= Tries ? float.PositiveInfinity : Burned * (1 << (fails - 1));

        public static void Reset() => ResetAt(Top);

        /// <summary>Start again from a step (<see cref="First"/>: lower on a phone).</summary>
        public static void ResetAt(int level)
        {
            Level = Mathf.Clamp(level, Top, Levels.Length - 1);
            _ema = 1000f / Mathf.Max(ScreenHz, 30); _slow = _easy = 0;
            for (int i = 0; i < _failedAt.Length; i++) { _failedAt[i] = -1000f; _fails[i] = 0; }
        }

        private void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Settings == null || root.Settings.Quality != QualityTier.Auto) return;
            // (Not while a capture or the frame-time probe is measuring: they set their own.)
            if (CaptureSettings.Active != null || PerfProbe.Running) return;
            // (A match standing still makes few frames on purpose, FrameLimit: they are not the pace, and the first frames
            // after it starts again are measured from the screen's frame, not from them.)
            if (FrameLimit.Idle) { _ema = 1000f / Mathf.Max(ScreenHz, 30); _slow = _easy = 0f; return; }
            // (The rate it aims at is the one the player's FRAME RATE gives: the screen's, or 60 or 30 under it.)
            if (Time.unscaledTime - _hzReadAt > 1f) { _hzReadAt = Time.unscaledTime; ScreenHz = Mathf.Clamp(FrameLimit.PlayHz, 30, 240); }
            Feed(Time.unscaledDeltaTime * 1000f, Time.unscaledTime);
        }

        /// <summary>One frame's time (ms) at a moment (s): the whole of what Auto decides from. Public for the tests.</summary>
        public static void Feed(float ms, float now)
        {
            if (ms <= 0f || ms > 250f) return;               // a hitch (a tab put away, a load) is not the pace
            float dt = ms / 1000f;
            _ema += (ms - _ema) * 0.1f;
            // A step down that would draw fewer pixels waits for a 60 Hz screen's slow frames; any other, for the screen's
            // own. The same going up: back onto more pixels at a 60 Hz screen's pace, onto anything else at the screen's.
            float frame = 1000f / Mathf.Max(ScreenHz, 30);
            bool downCostsPixels = Level < Levels.Length - 1 && Levels[Level + 1].Scale < Levels[Level].Scale;
            bool upGivesPixels = Level > Top && Levels[Level - 1].Scale > Levels[Level].Scale;
            // (A screen, or a browser, slower than 60 Hz: Chrome's Energy Saver holds a page to 30 frames a second on battery
            // (PLAN §12.167). There no frame can come quicker than 33 ms, and measured against 60 Hz's 22 every frame was
            // "slow": AUTO went down every step to half the resolution for a limit that was never the graphics'. Every
            // step is measured against that rate's own frame then.)
            float slowMs = downCostsPixels ? Mathf.Max(SlowMs, frame * SlowShare) : frame * SlowShare;
            float easyMs = upGivesPixels ? Mathf.Max(EasyMs, frame * EasyShare) : frame * EasyShare;
            _slow = _ema > slowMs ? _slow + dt : 0f;
            _easy = _ema < easyMs ? _easy + dt : 0f;
            if (_slow > SlowFor && Level < Levels.Length - 1)
            {
                _failedAt[Level] = now;
                _fails[Level]++;
                Step(Level + 1);
            }
            else if (_easy > EasyFor && Level > Top && now - _failedAt[Level - 1] > WaitAfter(_fails[Level - 1]))
                Step(Level - 1);
        }

        private static void Step(int to)
        {
            Level = to;
            GameSettings.SetLevel(to);
            _slow = _easy = 0f;
            _ema = 1000f / Mathf.Max(ScreenHz, 30);
            var d = Levels[to];
            Debug.Log($"[LOV] auto quality: step {to}, {d.Scale * 100:F0}% of the screen's resolution, shadows {d.Shadows:F0} m, "
                      + $"{(d.Msaa > 1 ? $"MSAA {d.Msaa}x" : $"SMAA {(d.Smaa ? "on" : "off")}")}, aiming at {ScreenHz} Hz, far plants {(1f - d.Thin) * 100:F0}%, {(d.Thrifty ? "thrifty" : "full")} smoke and men");
        }
    }
}
