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
#endif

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
