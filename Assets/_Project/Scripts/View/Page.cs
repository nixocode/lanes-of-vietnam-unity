#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The web page around the game (Assets/WebGLTemplates/Lanes/index.html, Plugins/WebGL/LovInput.jslib). Outside a
    /// browser, nothing.
    /// </summary>
    public static class Page
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void LovInput_Ready();
        [DllImport("__Internal")] private static extern int LovInput_Programs();
        [DllImport("__Internal")] private static extern int LovInput_HeapMb();
        [DllImport("__Internal")] private static extern int LovInput_Mobile();
        [DllImport("__Internal")] private static extern int LovInput_Astc();
        [DllImport("__Internal")] private static extern float LovInput_CanvasHeight();
        [DllImport("__Internal")] private static extern int LovInput_Hz();
        [DllImport("__Internal")] private static extern int LovInput_Every(int n);
#endif

        /// <summary>
        /// A phone or a tablet (PLAN §12.105), as the page found it (index.html, from the browser's own word and its
        /// touch points); <c>?touch=1</c> on a computer plays as one, <c>?touch=0</c> on a phone as a computer. The tests
        /// set <see cref="TouchOverride"/>. Outside a browser, not unless asked.
        /// </summary>
        public static bool Touch => TouchOverride ?? (_touch ??= Asked("touch") ?? Mobile());
        /// <summary>Set by a test (or the editor) to play as a phone, or not, whatever the page says; null, the page.</summary>
        public static bool? TouchOverride;
        private static bool? _touch;

        private static bool? Asked(string key)
        {
            string v = PerfProbe.Param(key);
            return v == "1" ? true : v == "0" ? false : (bool?)null;
        }

        private static bool Mobile()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_Mobile() != 0;
#else
            return false;
#endif
        }

        /// <summary>
        /// The page fetched the data whose textures are packed as ASTC, a phone's graphics' own (index.html, Build.cs):
        /// the theatres' art is fetched packed the same way (Theatre.cs). False outside a browser.
        /// </summary>
        public static bool Astc()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_Astc() != 0;
#else
            return false;
#endif
        }

        /// <summary>
        /// The game's height on the page, in CSS pixels (a phone held sideways is 320 to 430 of them, a laptop 700 and
        /// more): what the HUD is sized by on a phone. Outside a browser, the screen's height in points at 96 to the inch.
        /// </summary>
        public static float CssHeight()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_CanvasHeight();
#else
            float dpi = UnityEngine.Screen.dpi > 0 ? UnityEngine.Screen.dpi : 96f;
            return UnityEngine.Screen.height * 96f / dpi;
#endif
        }

        /// <summary>
        /// Make a frame every n-th of the screen's (FrameLimit, PLAN §12.168): the browser's main loop on its own beat, every
        /// n-th requestAnimationFrame. Outside a browser, Unity's own target, the screen's rate over n.
        /// </summary>
        public static void Every(int n)
        {
            n = System.Math.Max(1, n);
#if UNITY_WEBGL && !UNITY_EDITOR
            LovInput_Every(n);
#else
            UnityEngine.Application.targetFrameRate = n == 1 ? -1 : System.Math.Max(1, Hz() / n);
#endif
        }

        /// <summary>
        /// The screen's own rate, frames a second, as the page counts them (index.html, PLAN §12.142): 60 on most screens,
        /// 120 on a ProMotion Mac. <c>?hz=120</c> says it instead; outside a browser, the screen's as Unity reports it, or 60.
        /// </summary>
        public static int Hz()
        {
            if (int.TryParse(PerfProbe.Param("hz"), out int asked) && asked > 0) return asked;
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_Hz();
#else
            double r = UnityEngine.Screen.currentResolution.refreshRateRatio.value;
            return r > 1 ? (int)System.Math.Round(r) : 60;
#endif
        }

        /// <summary>
        /// The game is ready to be seen: the page takes off the cover it has kept over the canvas since the download
        /// (Warmup, PLAN §12.81). Said once; the page has its own limit too, so it is never stuck behind the cover.
        /// </summary>
        public static void Ready()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LovInput_Ready();
#endif
        }

        /// <summary>
        /// How many shader programs the browser has been asked to build since this was first asked (the first call
        /// starts the count). A program built in a match is a frame that waits for it, however fast the machine, so
        /// the stress match counts them part by part. -1 outside a browser.
        /// </summary>
        public static int Programs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_Programs();
#else
            return -1;
#endif
        }

        /// <summary>The game's memory as the browser holds it, in MB: it only grows, and a frame it grows in can wait
        /// while the browser copies it. -1 outside a browser.</summary>
        public static int HeapMb()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return LovInput_HeapMb();
#else
            return -1;
#endif
        }
    }
}
