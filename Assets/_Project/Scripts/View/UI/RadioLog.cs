using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The radio: its last four messages, at the top left under the morale bar, newest first (PLAN §12.80, Day 4: "the
    /// radio line becomes the last four messages; a click on one looks there"). Each says when it was said and what,
    /// and a click on one takes the camera to where it happened. The newest is lit for a few seconds.
    ///
    /// It was one line over the field orders for five seconds: a flank or a leader lost while the player was looking
    /// at the other end of the line was gone before he looked up.
    /// </summary>
    public sealed class RadioLog
    {
        public const int Lines = 4;
        /// <summary>Seconds the newest message stays lit.</summary>
        public const float LitSeconds = 5f;

        public readonly VisualElement Box;
        /// <summary>The lines, newest first; hidden until there is something on them.</summary>
        public readonly Label[] Rows = new Label[Lines];
        /// <summary>A line clicked: the sim x to look at.</summary>
        public event Action<double> Look;
        /// <summary>The newest message's text, or null.</summary>
        public string Last => _count > 0 ? _text[0] : null;
        public int Said { get; private set; }

        private readonly string[] _text = new string[Lines];
        private readonly double[] _x = new double[Lines];
        private int _count;
        private float _litUntil;
        private bool _lit;

        public RadioLog(VisualElement parent)
        {
            Box = new VisualElement { name = "radio", pickingMode = PickingMode.Ignore };
            Box.AddToClassList("radio");
            var head = new Label("RADIO") { pickingMode = PickingMode.Ignore };
            head.AddToClassList("radio-head");
            Box.Add(head);
            for (int i = 0; i < Lines; i++)
            {
                int row = i;
                var l = new Label("") { name = $"radio-{i}" };
                l.AddToClassList("radio-line");
                l.AddToClassList($"age-{i}");
                l.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0 || row >= _count || double.IsNaN(_x[row])) return;
                    Look?.Invoke(_x[row]);
                    e.StopPropagation();
                });
                Box.Add(l);
                Rows[i] = l;
            }
            Box.style.display = DisplayStyle.None;
            parent.Add(Box);
        }

        /// <summary>A message, said at a tick of the match about a place along the line (NaN: nowhere in particular).</summary>
        public void Say(string text, int tick, double x)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = Lines - 1; i > 0; i--) { _text[i] = _text[i - 1]; _x[i] = _x[i - 1]; }
            int s = tick / Sim.Tune.TickHz;
            _text[0] = $"{s / 60}:{s % 60:00}  {text}";
            _x[0] = x;
            _count = Mathf.Min(_count + 1, Lines);
            Said++;
            for (int i = 0; i < Lines; i++)
            {
                Rows[i].text = i < _count ? _text[i] : "";
                Rows[i].style.display = i < _count ? DisplayStyle.Flex : DisplayStyle.None;
                Rows[i].EnableInClassList("nowhere", i < _count && double.IsNaN(_x[i]));
            }
            Box.style.display = DisplayStyle.Flex;
            _litUntil = Time.unscaledTime + LitSeconds;
        }

        /// <summary>Forget everything said (a new match).</summary>
        public void Clear()
        {
            _count = 0;
            Said = 0;
            for (int i = 0; i < Lines; i++) { _text[i] = null; Rows[i].text = ""; Rows[i].style.display = DisplayStyle.None; }
            Box.style.display = DisplayStyle.None;
        }

        public void Update()
        {
            bool lit = _count > 0 && Time.unscaledTime < _litUntil;
            if (lit != _lit) { _lit = lit; Rows[0].EnableInClassList("lit", lit); }
        }
    }
}
