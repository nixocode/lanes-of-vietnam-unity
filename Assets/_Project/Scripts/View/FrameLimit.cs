using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// How often the game makes a frame (PLAN §12.168; the owner, 2026-12-25: "how hot my laptop gets"). A frame is the
    /// processor's work and the graphics' both, so a frame not made is power not drawn and heat not made.
    ///
    /// Two things. The player's FRAME RATE setting: SCREEN, every frame the screen shows (120 a second on a ProMotion Mac);
    /// or 60, or 30, which on a 120 Hz screen is every second or fourth of them. And, whatever the setting, a match that
    /// stands still makes few frames: paused, under the settings, at the start screen or the end, with nothing moving the
    /// camera or the pointer and no key down, it makes about 30 a second after half a second, and about 15 after ten
    /// seconds. The first move, key or wheel brings it back at once (in one slow frame, 33 or 67 ms).
    ///
    /// The frames are made on the browser's own beat, every n-th of the screen's (emscripten's main loop timed by
    /// requestAnimationFrame, LovInput_Every), never by a timer: a timer's frames fall between the screen's and judder.
    /// AutoQuality aims at the rate the setting gives (<see cref="PlayHz"/>), and does not count the frames of a match
    /// standing still, which are slow because they are meant to be.
    /// </summary>
    public sealed class FrameLimit : MonoBehaviour
    {
        /// <summary>The choices, frames a second; 0 is the screen's own.</summary>
        public static readonly int[] Choices = { 0, 60, 30 };
        public const float QuietAfter = 0.5f, StillAfter = 10f;
        public const int QuietHz = 30, StillHz = 15;

        /// <summary>The screen shows a frame of the game every this many of its own (1: every one).</summary>
        public static int Every { get; private set; } = 1;
        /// <summary>The frames a second a match being played is made at: the screen's, or the setting's under it.</summary>
        public static int PlayHz { get; private set; } = 60;
        /// <summary>True while the match stands still and the frames are slowed for it.</summary>
        public static bool Idle { get; private set; }

        private float _quietFor;
        private Vector3 _camPos, _mouse;
        private Quaternion _camRot;
        private int _shownEvery = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Make()
        {
            var go = new GameObject("frame limit");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameLimit>();
        }

        /// <summary>How many of the screen's frames go to each of the game's, for a rate (0: the screen's) on a screen.</summary>
        public static int EveryFor(int hz, int screenHz) => hz <= 0 ? 1 : Mathf.Max(1, Mathf.RoundToInt(screenHz / (float)hz));

        private void Update()
        {
            var root = GameRoot.Instance;
            int screenHz = Mathf.Clamp(Page.Hz(), 30, 240);
            // (?frames=60 says it instead of the setting: the heat bench measures each, PLAN §12.168.)
            int limit = int.TryParse(PerfProbe.Param("frames"), out int asked) ? asked : root != null && root.Settings != null ? root.Settings.FrameLimit : 0;
            int play = EveryFor(limit, screenHz);
            PlayHz = Mathf.Max(1, screenHz / play);

            // (A capture makes every frame. The frame-time probe's match slows when it stands still as a player's does: the
            // heat bench measures a paused match under it.)
            // ?still=0: never slowed, every frame made as before this (the heat bench's baseline, PLAN §12.168).
            bool measured = CaptureSettings.Active != null || PerfProbe.Param("still") == "0";
            bool still = root != null && root.Paused && !measured && Quiet(root);
            _quietFor = still ? _quietFor + Time.unscaledDeltaTime : 0f;
            Idle = _quietFor > QuietAfter;
            int every = Idle ? Mathf.Max(play, EveryFor(_quietFor > StillAfter ? StillHz : QuietHz, screenHz)) : play;
            if (every != _shownEvery) Set(every, screenHz);
        }

        /// <summary>Nothing moved this frame: the camera, the pointer, a key, a button, the wheel.</summary>
        private bool Quiet(GameRoot root)
        {
            var cam = Camera.main;
            bool quiet = !Input.anyKey && Input.mouseScrollDelta == Vector2.zero && Input.mousePosition == _mouse;
            if (cam != null)
            {
                var t = cam.transform;
                quiet &= t.position == _camPos && t.rotation == _camRot;
                _camPos = t.position; _camRot = t.rotation;
            }
            _mouse = Input.mousePosition;
            return quiet;
        }

        private void Set(int every, int screenHz)
        {
            _shownEvery = every;
            Every = every;
            Page.Every(every);
            Debug.Log($"[LOV] frames: every {(every == 1 ? "one" : every + "th")} of the screen's {screenHz} Hz, {screenHz / (float)every:F0} a second{(Idle ? ", the match standing still" : "")}");
        }
    }
}
