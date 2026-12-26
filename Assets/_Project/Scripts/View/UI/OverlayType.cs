using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The words over the soldier's view, which Unity's old GUI draws (SightsOverlay's and SneakOverlay's): in the HUD's own
    /// lettering, inks and plates, as large on a phone as the HUD's are there, and never off the picture's right edge (PLAN
    /// §12.208). They were in Unity's own bold, half as wide again: with the enemy's fire to cover him, how far off he is heard
    /// ran off the screen; and grey on the sky they could hardly be read.
    /// </summary>
    internal static class OverlayType
    {
        /// <summary>Bebas Neue is narrow: set this much larger than Unity's own it is a little taller, and three quarters as wide.</summary>
        private const float Larger = 1.25f;
        /// <summary>How near the picture's right edge a line comes at the most.</summary>
        private const float Margin = 14f;

        /// <summary>The HUD's inks (Hud.uss): what matters, and what stands by it.</summary>
        public static readonly Color Ink = new Color(0.94f, 0.9f, 0.78f, 0.97f), Quieter = new Color(0.84f, 0.81f, 0.71f, 0.95f);
        private static readonly Color Dark = new Color(0.05f, 0.06f, 0.045f, 0.62f), Gold = new Color(0.77f, 0.63f, 0.33f, 0.95f);

        private static readonly GUIContent Text = new GUIContent();
        private static GUIStyle _left, _middle;
        private static Font _face;

        private static CameraRig Rig => GameRoot.Instance != null ? GameRoot.Instance.CameraRig : null;

        /// <summary>The unit of the words' sizes and places, the HUD's own: a line of a 1080-line screen, and on a phone, where they are fewer and larger, of its panel.</summary>
        public static float Unit => Screen.height / (Rig != null && Rig.Phone ? (float)Hud.PhonePanelHeight : 1080f);

        /// <summary>
        /// Where his rounds are written, the left end and the top of the line, with whatever else is said of him above it: at the
        /// bottom right, and on a touch screen, where the pad's buttons are there, over them (SoldierPad).
        /// </summary>
        public static Vector2 Corner
        {
            get
            {
                float u = Unit;
                return Rig != null && Rig.Finger
                    ? new Vector2(Screen.width - 312f * u, Screen.height * (1f - SoldierPad.ButtonsUp) - (SoldierPad.ButtonsHigh + 39f) * u)
                    : new Vector2(Screen.width - 330f * u, Screen.height - 150f * u);
            }
        }

        /// <summary>Under the lines there, from one height to another: the dark plate the HUD's lines have, its gold edge at its left.</summary>
        public static void Under(float top, float bottom)
        {
            float u = Unit, left = Mathf.Round(Corner.x - 14f * u);
            top = Mathf.Round(top); bottom = Mathf.Round(bottom);
            Fill(left, top, Mathf.Round(Screen.width - 10f * u), bottom, Dark);
            Fill(left, top, left + Mathf.Max(2f, Mathf.Round(3f * u)), bottom, Gold);
        }

        /// <summary>A plate about the middle of the picture for a line that comes and goes, its gold edge along its top.</summary>
        public static void Banner(float middle, float top, float bottom, float width, float u, float shown)
        {
            float left = Mathf.Round(middle - width * 0.5f), right = Mathf.Round(middle + width * 0.5f);
            top = Mathf.Round(top);
            Fill(left, top, right, Mathf.Round(bottom), new Color(Dark.r, Dark.g, Dark.b, Dark.a * shown));
            Fill(left, top, right, top + Mathf.Max(2f, Mathf.Round(3f * u)), new Color(Gold.r, Gold.g, Gold.b, Gold.a * shown));
        }

        private static void Fill(float left, float top, float right, float bottom, Color with)
        {
            GUI.color = with;
            GUI.DrawTexture(Rect.MinMaxRect(left, top, right, bottom), Texture2D.whiteTexture);
        }

        /// <summary>How wide a line is.</summary>
        public static float Width(string text, float u, int size)
        {
            Text.text = text ?? "";
            return Style(false, u, size).CalcSize(Text).x;
        }

        private static GUIStyle Style(bool middle, float u, int size)
        {
            var face = Hud.Lettering;
            if (_left == null || _face != face)
            {
                _face = face;
                // (Unity's own till the HUD is up. Bebas Neue has the one weight.)
                _left = new GUIStyle(GUI.skin.label)
                {
                    font = face, fontStyle = face != null ? FontStyle.Normal : FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                };
                _middle = new GUIStyle(_left) { alignment = TextAnchor.UpperCenter };
            }
            var style = middle ? _middle : _left;
            style.fontSize = Mathf.RoundToInt(size * u * (face != null ? Larger : 1f));
            return style;
        }

        /// <summary>A line, its shadow under it, in the GUI's colour: from its left end, or about its middle.</summary>
        public static void Say(float x, float y, string text, float u, int size, bool middle = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            float w = 700f * u, h = 60f * u, off = Mathf.Max(1f, 1.6f * u);
            float left = middle ? x - w * 0.5f : Mathf.Min(x, Screen.width - Margin * u - Width(text, u, size));
            var style = Style(middle, u, size);
            var ink = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f * ink.a);
            GUI.Label(new Rect(left + off, y + off, w, h), text, style);
            GUI.color = ink;
            GUI.Label(new Rect(left, y, w, h), text, style);
        }

        /// <summary>
        /// Every character in every size these words come in, drawn unseen while the card a match starts under hides the screen
        /// (Screens, with GlyphPrimer's), so that none of them costs the frame it is first said in.
        /// </summary>
        public static void Prime(GameObject host) => host.AddComponent<Primer>();

        private sealed class Primer : MonoBehaviour
        {
            private static readonly int[] Sizes = { 14, 15, 16, 18, 19, 22, 30, 32, 34 };
            private int _frames;

            private void Awake() => useGUILayout = false;

            private void OnGUI()
            {
                if (Event.current.type != EventType.Repaint) return;
                GUI.color = new Color(1f, 1f, 1f, 0f);
                foreach (int size in Sizes) Say(Screen.width * 0.5f, 0f, GlyphPrimer.Characters, Unit, size, true);
                if (++_frames >= 2) Destroy(this);
            }
        }
    }
}
