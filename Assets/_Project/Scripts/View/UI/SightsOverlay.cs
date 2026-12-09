using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// What the player sees of his rifle while he walks a man (MatchOptions.Possess, stage 2, PLAN §12.108): a crosshair in
    /// the middle of the picture, closed in when the sights are up and red when the round is meant for a man; in a sniper's
    /// scope, the scope's black ring and its cross; and under it what he has: the rounds in his magazine (or that he is
    /// changing it) and his grenades. Commander adds it to itself the first time a man is taken; it draws nothing otherwise.
    ///
    /// Drawn with the immediate GUI, over the HUD, so it touches nothing of the HUD's own (the soldier's view's look is being
    /// worked on at the same time on the Mac). Not yet seen on screen: the cloud session that wrote it has no Unity.
    /// </summary>
    public sealed class SightsOverlay : MonoBehaviour
    {
        private Texture2D _ring, _aperture;
        private GUIStyle _label;
        private Commander _commander;

        private void OnGUI()
        {
            var root = GameRoot.Instance;
            if (_commander == null) _commander = GetComponent<Commander>();
            if (root == null || root.Driver == null || root.CameraRig == null || _commander == null) return;
            var eye = root.CameraRig.Soldier;
            int held = _commander.Held;
            if (!eye.On || !eye.Controlling || held < 0 || held >= root.Driver.State.Men.Count) return;
            var st = root.Driver.State;
            var me = st.Men[held];
            if (!me.Alive) return;

            float u = Screen.height / 1080f;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            bool onMan = _commander.AimedAt >= 0;
            var ink = onMan ? new Color(0.95f, 0.3f, 0.25f, 0.95f) : new Color(1f, 1f, 1f, 0.85f);

            if (eye.Aim >= Sight.Scope)
            {
                // The scope: black outside a circle nine tenths of the picture's height, a fine cross, a thicker post below.
                float r = Screen.height * 0.45f;
                if (_ring == null) _ring = Ring(256);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(cx - r, cy - r, r * 2, r * 2), _ring);
                GUI.DrawTexture(new Rect(0, 0, cx - r + 1, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + r - 1, 0, Screen.width - (cx + r) + 1, Screen.height), Texture2D.whiteTexture);
                // (And above and below the ring: it is nine tenths of the height, and the picture showed through a band at the
                // top and the bottom of its column; the browser run of PLAN §12.127.)
                GUI.DrawTexture(new Rect(cx - r, 0, r * 2, cy - r + 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - r, cy + r - 1, r * 2, Screen.height - (cy + r) + 1), Texture2D.whiteTexture);
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.DrawTexture(new Rect(cx - r, cy - 0.5f * u, r * 2, Mathf.Max(1f, 1f * u)), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 0.5f * u, cy - r, Mathf.Max(1f, 1f * u), r), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 3f * u, cy + 6f * u, 6f * u, r), Texture2D.whiteTexture);
                if (onMan) { GUI.color = ink; GUI.DrawTexture(new Rect(cx - 2f * u, cy - 2f * u, 4f * u, 4f * u), Texture2D.whiteTexture); }
                Label(cx + r * 0.55f, cy + r * 0.8f, eye.Aim == Sight.ScopeHigh ? "x12" : "x6", u);
            }
            else if (eye.Aim == Sight.Sights && eye.AdsWeight > 0.6f)
            {
                // Down the iron sights (the owner, 2026-12-08: "add feature to Aim down sights (ADS) ... make this look
                // realistic"): the rear sight's aperture right at his eye, a soft dark ring round a clear circle, and the
                // front sight's post rising to the middle of the picture between its two guards, the round going to its tip.
                float a = Mathf.InverseLerp(0.6f, 1f, eye.AdsWeight);
                float r = Screen.height * 0.36f;
                if (_aperture == null) _aperture = Ring(256, 0.5f, 0.32f);
                GUI.color = new Color(0.02f, 0.02f, 0.015f, 0.93f * a);
                GUI.DrawTexture(new Rect(cx - r * 1.6f, cy - r * 1.6f, r * 3.2f, r * 3.2f), _aperture);
                GUI.DrawTexture(new Rect(0, 0, cx - r * 1.6f + 1, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + r * 1.6f - 1, 0, Screen.width - (cx + r * 1.6f) + 1, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - r * 1.6f, 0, r * 3.2f, cy - r * 1.6f + 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - r * 1.6f, cy + r * 1.6f - 1, r * 3.2f, Screen.height - (cy + r * 1.6f) + 1), Texture2D.whiteTexture);
                // The front sight: the post, its two guards, and the block they stand on, black against the day.
                GUI.color = new Color(0.03f, 0.03f, 0.025f, a);
                float post = 5f * u, guard = 7f * u, apart = 34f * u, block = r * 0.55f;
                GUI.DrawTexture(new Rect(cx - post * 0.5f, cy, post, block), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - apart - guard, cy - 4f * u, guard, block + 4f * u), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + apart, cy - 4f * u, guard, block + 4f * u), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - apart - guard, cy + block, (apart + guard) * 2f, Screen.height - cy - block), Texture2D.whiteTexture);
                if (onMan) { GUI.color = new Color(ink.r, ink.g, ink.b, 0.9f * a); GUI.DrawTexture(new Rect(cx - post * 0.5f, cy - 2f * u, post, 3f * u), Texture2D.whiteTexture); }
            }
            else
            {
                // A cross with a gap in the middle: wide from the hip, close down the sights.
                float gap = (eye.Aim == Sight.Sights ? 5f : 14f) * u, len = (eye.Aim == Sight.Sights ? 8f : 12f) * u, w = Mathf.Max(1f, 2f * u);
                GUI.color = new Color(0f, 0f, 0f, 0.5f);
                Cross(cx + 1, cy + 1, gap, len, w);
                GUI.color = ink;
                Cross(cx, cy, gap, len, w);
                GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - w * 0.5f, w, w), Texture2D.whiteTexture);
            }

            // What he has.
            string rounds;
            if (!st.Ammo) rounds = "";
            else if (me.Reloading > 0) rounds = "RELOADING";
            else rounds = $"{me.Rounds} / {Ammo.Of(st, me).Magazine}";
            string grenades = st.Frag || st.FragCard ? $"   GRENADES {me.Grenades}" : "";
            GUI.color = Color.white;
            Label(Screen.width - 330f * u, Screen.height - 150f * u, rounds + grenades, u);
        }

        private void Cross(float cx, float cy, float gap, float len, float w)
        {
            GUI.DrawTexture(new Rect(cx - gap - len, cy - w * 0.5f, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + gap, cy - w * 0.5f, len, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - gap - len, w, len), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f, cy + gap, w, len), Texture2D.whiteTexture);
        }

        private void Label(float x, float y, string text, float u)
        {
            if (string.IsNullOrEmpty(text)) return;
            _label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            _label.fontSize = Mathf.RoundToInt(22 * u);
            var c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(x + 2, y + 2, 400f * u, 40f * u), text, _label);
            GUI.color = c;
            GUI.Label(new Rect(x, y, 400f * u, 40f * u), text, _label);
        }

        /// <summary>A square texture clear inside a circle and opaque outside it, with a soft edge: the scope's mask.</summary>
        private static Texture2D Ring(int n) => Ring(n, 0.97f, 0.03f);

        /// <summary>Clear inside <paramref name="from"/> of the radius, opaque past it over <paramref name="soft"/>: the scope's mask, or a rear sight's blur.</summary>
        private static Texture2D Ring(int n, float from, float soft)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    byte a = (byte)(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - from) / soft)) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            if (_ring != null) Destroy(_ring);
            if (_aperture != null) Destroy(_aperture);
        }


        /// <summary>
        /// The immediate GUI started once, unseen, while the page still covers the game (PLAN §12.138). Its first use builds
        /// its skin, its font and its two shaders, and that had been the first frame a man was taken: 53 ms in the browser
        /// where a frame is 8, a jolt as the camera began to come down to his shoulder. Two frames of a crosshair and a label
        /// drawn fully transparent, and the component is gone.
        /// </summary>
        public static void Warm(GameObject host) => host.AddComponent<GuiWarm>();

        private sealed class GuiWarm : MonoBehaviour
        {
            private int _frames;
            private GUIStyle _style;

            private void OnGUI()
            {
                _style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 22 };
                GUI.color = new Color(1f, 1f, 1f, 0f);
                GUI.DrawTexture(new Rect(0, 0, 4, 4), Texture2D.whiteTexture);
                GUI.Label(new Rect(0, 0, 200, 40), "30 / 30 x6", _style);
                if (Event.current.type == EventType.Repaint && ++_frames >= 2) Destroy(this);
            }
        }
    }
}
