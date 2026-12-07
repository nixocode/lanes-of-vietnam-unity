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
    /// Manual LOW, MEDIUM and HIGH stay as they are and are never changed by it.
    /// </summary>
    public sealed class AutoQuality : MonoBehaviour
    {
        /// <summary>
        /// The steps, step 0 the top: each gives up one thing more (PLAN §12.82). The resolution first, then SMAA, the far
        /// plants, the smoke and the far men, the shadows' reach and then the shadows, and the resolution again.
        /// </summary>
        public static readonly Detail[] Levels =
        {
            new Detail(1.00f, 110f),
            new Detail(0.90f, 110f),
            new Detail(0.80f, 90f),
            new Detail(0.80f, 90f, smaa: false),
            new Detail(0.80f, 90f, smaa: false, thin: 0.45f),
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
        /// step up (at a 60 Hz screen's own pace, which a browser holds frames to); and the seconds each must hold.
        /// </summary>
        public const float SlowMs = 22f, EasyMs = 18.5f, SlowFor = 1.5f, EasyFor = 6f;
        /// <summary>Seconds a step that proved too much is not tried again.</summary>
        public const float Burned = 30f;

        public static int Level { get; private set; }
        /// <summary>The share of the screen's resolution drawn now, for the settings' button.</summary>
        public static float Scale => Levels[Level].Scale;

        private static float _ema = 16.7f, _slow, _easy;
        private static readonly float[] _failedAt = new float[Levels.Length];

        public static void Reset() => ResetAt(Top);

        /// <summary>Start again from a step (<see cref="First"/>: lower on a phone).</summary>
        public static void ResetAt(int level)
        {
            Level = Mathf.Clamp(level, Top, Levels.Length - 1);
            _ema = 16.7f; _slow = _easy = 0;
            for (int i = 0; i < _failedAt.Length; i++) _failedAt[i] = -1000f;
        }

        private void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Settings == null || root.Settings.Quality != QualityTier.Auto) return;
            // (Not while a capture or the frame-time probe is measuring: they set their own.)
            if (CaptureSettings.Active != null || PerfProbe.Running) return;
            Feed(Time.unscaledDeltaTime * 1000f, Time.unscaledTime);
        }

        /// <summary>One frame's time (ms) at a moment (s): the whole of what Auto decides from. Public for the tests.</summary>
        public static void Feed(float ms, float now)
        {
            if (ms <= 0f || ms > 250f) return;               // a hitch (a tab put away, a load) is not the pace
            float dt = ms / 1000f;
            _ema += (ms - _ema) * 0.1f;
            _slow = _ema > SlowMs ? _slow + dt : 0f;
            _easy = _ema < EasyMs ? _easy + dt : 0f;
            if (_slow > SlowFor && Level < Levels.Length - 1)
            {
                _failedAt[Level] = now;
                Step(Level + 1);
            }
            else if (_easy > EasyFor && Level > Top && now - _failedAt[Level - 1] > Burned)
                Step(Level - 1);
        }

        private static void Step(int to)
        {
            Level = to;
            GameSettings.SetLevel(to);
            _slow = _easy = 0f;
            _ema = 16.7f;
            var d = Levels[to];
            Debug.Log($"[LOV] auto quality: step {to}, {d.Scale * 100:F0}% of the screen's resolution, shadows {d.Shadows:F0} m, "
                      + $"SMAA {(d.Smaa ? "on" : "off")}, far plants {(1f - d.Thin) * 100:F0}%, {(d.Thrifty ? "thrifty" : "full")} smoke and men");
        }
    }
}
