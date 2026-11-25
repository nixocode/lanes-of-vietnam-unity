using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// Every character the interface writes, drawn once in each of its text styles while the card a match starts under
    /// hides the screen (PLAN §12.84).
    ///
    /// Text shown for the first time costs the frame it is shown in: the panel makes its characters ready then, in native
    /// code this side cannot see. At the owner's 2592 x 1370 the first new lines of a match cost a frame the player sees: the
    /// tutor's first line and the clock's change at six seconds made a frame of 37 to 55 ms on the firebase, most of it the
    /// panel's repaint (the stress match, six runs), where the same lines at 1920 x 1080 cost nothing to see. So each style
    /// the interface has (its font, its size, its weight) is given a line of every character, under the card, for the
    /// frames it is up; then the lines are gone. It costs memory: the heap 10 to 19 MB higher after a match than without it
    /// (the memory run, with and without prime=0).
    /// </summary>
    public static class GlyphPrimer
    {
        /// <summary>
        /// What a match's interface writes: capitals (it writes no small letters), figures, its marks, and the few others
        /// its words use (· — … × ½ •).
        /// </summary>
        public const string Characters = " !\"#%&'()*+,-./0123456789:;?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]_·—…×½•";

        /// <summary>The styles laid the last time, and the characters: for the log.</summary>
        public static int Styles { get; private set; }

        /// <summary>
        /// A line of every character in each text style found under <paramref name="tree"/>, added to <paramref name="under"/>
        /// (which the card covers), leaving out the elements named in <paramref name="skip"/> and all under them. Returns what
        /// was added, for <see cref="Clear"/>; null if there was nothing to lay.
        /// </summary>
        public static VisualElement Lay(VisualElement tree, VisualElement under, params string[] skip)
        {
            if (tree == null || under == null) return null;
            var seen = new HashSet<(Object, Object, int, FontStyle)>();
            var lines = new VisualElement { name = "glyph-primer", pickingMode = PickingMode.Ignore };
            lines.style.position = Position.Absolute;
            lines.style.left = 0; lines.style.top = 0;
            Collect(tree, seen, lines, skip ?? new string[0]);
            Styles = lines.childCount;
            if (Styles == 0) return null;
            under.Add(lines);
            return lines;
        }

        public static void Clear(VisualElement lines) => lines?.RemoveFromHierarchy();

        private static void Collect(VisualElement e, HashSet<(Object, Object, int, FontStyle)> seen, VisualElement lines, string[] skip)
        {
            if (System.Array.IndexOf(skip, e.name) >= 0) return;
            if (e is TextElement t && e.name != "glyph-primer")
            {
                var rs = t.resolvedStyle;
                var font = rs.unityFontDefinition;
                float size = rs.fontSize;
                if (size > 0f && !float.IsNaN(size))
                {
                    if (seen.Add((font.font, font.fontAsset, Mathf.RoundToInt(size * 100f), rs.unityFontStyleAndWeight)))
                    {
                        // (Each line where the others are: all of it on the screen, under the card, so none of it is left out
                        // as off the screen.)
                        var line = new Label(Characters) { pickingMode = PickingMode.Ignore };
                        line.style.position = Position.Absolute;
                        line.style.left = 0; line.style.top = 0;
                        line.style.whiteSpace = WhiteSpace.NoWrap;
                        line.style.unityFontDefinition = font;
                        line.style.fontSize = size;
                        line.style.unityFontStyleAndWeight = rs.unityFontStyleAndWeight;
                        line.style.color = Color.white;
                        lines.Add(line);
                    }
                }
            }
            for (int i = 0; i < e.childCount; i++) Collect(e[i], seen, lines, skip);
        }
    }
}
