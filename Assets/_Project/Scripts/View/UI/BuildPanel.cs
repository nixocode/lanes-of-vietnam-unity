using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// What building in a battle has on the screen (BuildMode, PLAN §12.181): the BUILD card at the end of the deck; the menu
    /// over the bar, a card for each thing with what it costs and how long it takes; the tag by the pointer that says who will
    /// go, or why it cannot be; and over everything being built, a bar of how far it is.
    /// </summary>
    public sealed class BuildPanel
    {
        private readonly GameRoot _root;
        private readonly BuildMode _mode;
        private readonly VisualElement _panel;

        public readonly VisualElement Card, Menu, Tag;
        public readonly Dictionary<WorkKind, Button> Choices = new Dictionary<WorkKind, Button>();
        public readonly Label TagName, TagLine, Line;
        public readonly Button Here;

        /// <summary>Over what is being built: how many at once.</summary>
        public const int MostGoing = 6;
        private readonly VisualElement[] _going = new VisualElement[MostGoing], _fill = new VisualElement[MostGoing];
        private readonly Label[] _goingText = new Label[MostGoing];
        private readonly int[] _goingShown = new int[MostGoing];

        public static string Name(WorkKind k) => k switch
        {
            WorkKind.Position => "SANDBAGS", WorkKind.Trench => "TRENCH", WorkKind.Bunker => "BUNKER", WorkKind.Wire => "BARBED WIRE", WorkKind.Punji => "PUNJI STAKES", WorkKind.Tower => "WATCHTOWER", _ => "",
        };

        private static string Says(WorkKind k) => k switch
        {
            WorkKind.Position => "A WALL TO FIGHT FROM: ON OPEN GROUND, A BANK OR A SHELL HOLE",
            WorkKind.Trench => "THE BEST COVER FROM FIRE: DUG IN OPEN GROUND, A BANK OR A SHELL HOLE",
            WorkKind.Bunker => "A ROOF AGAINST SHELLS: OVER SANDBAGS, A BANK OR A SHELL HOLE",
            WorkKind.Wire => "HOLDS THEM UP UNDER YOUR FIRE: ACROSS THE LANE, IN FRONT OF YOUR MEN",
            WorkKind.Punji => "HIDDEN IN THE GRASS: SOME WHO WALK ON THEM FALL, THE REST GO TO GROUND",
            WorkKind.Tower => "SEES AND SHOOTS FURTHER: WHO BUILDS IT GOES UP. ADVANCE BRINGS THEM DOWN",
            _ => "CHOOSE WHAT TO BUILD, THEN WHERE. THE NEAREST SQUAD RUNS THERE AND PUTS IT UP",
        };

        /// <summary>Why it cannot go there, as the player reads it.</summary>
        private static string Why(string why) => why switch
        {
            "as good already" => "SOMETHING AS GOOD STANDS HERE",
            "sandbagged already" => "NOT UNDER SANDBAGS",
            "a bunker goes over a position" => "NEEDS SANDBAGS OR A SHELL HOLE TO ROOF",
            "past your men" => "TOO FAR PAST YOUR MEN",
            null => "",
            _ => why.ToUpperInvariant(),
        };

        public BuildPanel(GameRoot root, BuildMode mode, VisualElement ui, VisualElement deck)
        {
            _root = root; _mode = mode; _panel = ui;

            var card = new Button(mode.Toggle) { name = "card-build", focusable = false };
            card.AddToClassList("card"); card.AddToClassList("build-card");
            var art = Picture(WorkKind.None); art.AddToClassList("card-art");
            var name = new Label("BUILD") { pickingMode = PickingMode.Ignore }; name.AddToClassList("card-name");
            var key = new Label(Controls.Short(Controls.Act.BuildMenu)) { pickingMode = PickingMode.Ignore }; key.AddToClassList("card-key");
            card.Add(art); card.Add(name); card.Add(key);
            Card = card;
            deck.Add(card);

            Menu = new VisualElement { name = "build-menu", pickingMode = PickingMode.Ignore }; Menu.AddToClassList("build-menu");
            var box = new VisualElement(); box.AddToClassList("build-box"); Menu.Add(box);
            var row = new VisualElement(); row.AddToClassList("build-row"); box.Add(row);
            int n = 1;
            foreach (var k in Building.For(root.PlayerSide))
            {
                var kind = k;
                var b = new Button(() => mode.Choose(kind)) { name = $"build-{kind}", focusable = false }; b.AddToClassList("build-choice");
                var pic = Picture(kind); pic.AddToClassList("build-art");
                var what = new Label(Name(kind)) { pickingMode = PickingMode.Ignore }; what.AddToClassList("build-name");
                var cost = new Label($"{Tune.BuildCp[(int)kind]:0} CP · {Tune.BuildSeconds[(int)kind]:0} SEC") { pickingMode = PickingMode.Ignore }; cost.AddToClassList("build-cost");
                var num = new Label($"{n++}") { pickingMode = PickingMode.Ignore }; num.AddToClassList("card-key");
                b.Add(pic); b.Add(what); b.Add(cost); b.Add(num);
                row.Add(b);
                Choices[kind] = b;
            }
            Menu.EnableInClassList("six", n > 6);
            var foot = new VisualElement(); foot.AddToClassList("build-foot"); box.Add(foot);
            Line = new Label("") { pickingMode = PickingMode.Ignore }; Line.AddToClassList("build-line"); foot.Add(Line);
            Here = new Button(() => mode.Place()) { name = "build-here", text = "BUILD HERE", focusable = false }; Here.AddToClassList("build-here"); foot.Add(Here);
            Here.style.display = DisplayStyle.None;
            Menu.style.display = DisplayStyle.None;
            ui.Add(Menu);

            Tag = new VisualElement { name = "build-tag", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform }; Tag.AddToClassList("build-tag");
            TagName = new Label("") { pickingMode = PickingMode.Ignore }; TagName.AddToClassList("build-tag-name");
            TagLine = new Label("") { pickingMode = PickingMode.Ignore }; TagLine.AddToClassList("build-tag-line");
            Tag.Add(TagName); Tag.Add(TagLine);
            Tag.style.display = DisplayStyle.None;
            ui.Add(Tag);

            for (int i = 0; i < MostGoing; i++)
            {
                var g = _going[i] = new VisualElement { name = "build-going", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform }; g.AddToClassList("build-going");
                _goingText[i] = new Label("") { pickingMode = PickingMode.Ignore }; _goingText[i].AddToClassList("build-going-text"); g.Add(_goingText[i]);
                var bar = new VisualElement { pickingMode = PickingMode.Ignore }; bar.AddToClassList("build-bar"); g.Add(bar);
                _fill[i] = new VisualElement { pickingMode = PickingMode.Ignore }; _fill[i].AddToClassList("build-fill"); bar.Add(_fill[i]);
                g.style.display = DisplayStyle.None;
                _goingShown[i] = -1;
                ui.Insert(0, g);
            }
        }

        private static void Show(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }
        private static void Text(Label l, string t) { if (l.text != t) l.text = t; }

        private (WorkKind, int, long, string, int, int, bool) _said;

        public void Update(SimState st, bool replay)
        {
            Show(Card, _mode.Allowed && !replay);
            Card.EnableInClassList("armed", _mode.Open);
            Show(Menu, _mode.Open);
            bool tag = _mode.InHand && _mode.HasSite;
            Show(Tag, tag);
            Show(Here, _mode.Waiting && _mode.Ready);
            if (_mode.Open)
            {
                double cp = st.Cp[(int)_root.PlayerSide];
                foreach (var kv in Choices)
                {
                    kv.Value.EnableInClassList("on", _mode.Kind == kv.Key);
                    kv.Value.EnableInClassList("poor", cp < Tune.BuildCp[(int)kv.Key]);
                }
                Text(Line, _mode.Waiting && _mode.Ready ? "TAP IT AGAIN TO BUILD IT" : Says(_mode.Kind));
            }
            if (tag) Point(st);
            Going(st);
        }

        /// <summary>The tag: what and where, and who goes, or why not. Over the place, clear of the pointer and of the edges.</summary>
        private void Point(SimState st)
        {
            var s = _mode.Site;
            var now = (s.Kind, s.Lane, (long)(s.X * 4), s.Why, _mode.Crew, (int)_mode.Away, _mode.Poor);
            if (!now.Equals(_said))
            {
                _said = now;
                Text(TagName, $"{Name(s.Kind)} · {Hud.LaneName(s.Lane, st.Lanes.Length)}");
                Text(TagLine, s.Why != null ? Why(s.Why)
                    : _mode.Crew < 0 ? "NO SQUAD FREE NEAR ENOUGH IN THIS LANE"
                    : _mode.Poor ? $"NEEDS {Building.Cost(s):0} CP"
                    : s.Begun != null ? $"{CardText.SquadTitle(st, st.Squads[_mode.Crew])} WILL FINISH IT"
                    : $"{CardText.SquadTitle(st, st.Squads[_mode.Crew])} · {_mode.Away:0} M AWAY");
                Tag.EnableInClassList("bad", s.Why != null);
                Tag.EnableInClassList("wait", s.Why == null && !_mode.Ready);
            }
            Over(Tag, s.X, s.Z, 2.6f);
        }

        private void Over(VisualElement e, double x, double z, float up)
        {
            var vp = _root.CameraRig.Camera.WorldToViewportPoint(Coords.World(x, z, (float)_root.Ground.HeightAt(x, z) + up));
            float w = _panel.resolvedStyle.width, h = _panel.resolvedStyle.height, own = e.resolvedStyle.width, tall = e.resolvedStyle.height;
            if (float.IsNaN(own)) own = 0; if (float.IsNaN(tall)) tall = 0;
            float px = Mathf.Clamp(vp.x * w - own * 0.5f, 60f, Mathf.Max(60f, w - own - 60f)), py = Mathf.Max(170f, (1 - vp.y) * h - tall);
            e.style.translate = new Translate(Mathf.Round(px), Mathf.Round(py));
        }

        private void Going(SimState st)
        {
            int n = 0;
            for (int i = 0; i < st.Digs.Count && n < MostGoing; i++)
            {
                var d = st.Digs[i];
                if (d.Side != _root.PlayerSide) continue;
                var vp = _root.CameraRig.Camera.WorldToViewportPoint(Coords.World(d.X, d.Z, (float)_root.Ground.HeightAt(d.X, d.Z)));
                if (vp.z <= 0 || vp.x < 0 || vp.x > 1 || _root.CameraRig.Soldier.Controlling) continue;
                int part = Mathf.Clamp(100 * d.Done / Digging.Whole(d.Kind), 0, 100);
                bool coming = !d.At && st.Squads[d.Squad].Job == d && !Building.There(st, st.Squads[d.Squad], d);
                int now = ((int)d.Kind * 1000 + part) * 4 + (d.At ? 0 : coming ? 1 : 2);
                if (_goingShown[n] != now)
                {
                    _goingShown[n] = now;
                    Text(_goingText[n], d.At ? Name(d.Kind) : coming ? $"{Name(d.Kind)} · ON THEIR WAY" : $"{Name(d.Kind)} · STOPPED");
                    _fill[n].style.width = Length.Percent(part);
                    _going[n].EnableInClassList("stopped", !d.At && !coming);
                }
                Show(_going[n], true);
                Over(_going[n], d.X, d.Z, 2.3f);
                n++;
            }
            for (; n < MostGoing; n++) Show(_going[n], false);
        }

        // --- the pictures ----------------------------------------------------------------------

        private static VisualElement Picture(WorkKind k)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.generateVisualContent += ctx => Draw(ctx.painter2D, k, e.contentRect);
            return e;
        }

        /// <summary>Each thing drawn in a few strokes, from the side it is seen from in the game; the menu's own, a spade.</summary>
        private static void Draw(Painter2D p, WorkKind k, Rect r)
        {
            p.strokeColor = p.fillColor = new Color32(222, 208, 172, 255);
            p.lineWidth = 2.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            var c = r.center; float s = Mathf.Min(r.width * 0.5f, r.height) * 0.42f;
            Vector2 At(float x, float y) => c + new Vector2(x * s, y * s);
            void Line(params Vector2[] pts) { p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]); p.Stroke(); }
            void Bags(float y, int n, float off)
            {
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * 0.66f + off;
                    p.BeginPath(); p.Arc(At(x - 0.17f, y), s * 0.15f, 90, 270); p.LineTo(At(x + 0.17f, y - 0.15f)); p.Arc(At(x + 0.17f, y), s * 0.15f, 270, 450); p.ClosePath(); p.Stroke();
                }
            }
            switch (k)
            {
                case WorkKind.Position: Bags(0.55f, 4, 0); Bags(0.2f, 3, 0); Bags(-0.15f, 2, 0); break;
                case WorkKind.Trench:
                    Bags(-0.35f, 2, -1.05f); Bags(-0.35f, 2, 1.05f);
                    Line(At(-1.9f, -0.1f), At(-0.55f, -0.1f), At(-0.4f, 0.8f), At(0.4f, 0.8f), At(0.55f, -0.1f), At(1.9f, -0.1f));
                    for (int i = -1; i <= 1; i++) Line(At(i * 0.25f - 0.05f, 0.35f), At(i * 0.25f + 0.05f, 0.45f));
                    break;
                case WorkKind.Bunker:
                    Bags(0.65f, 4, 0); Bags(0.3f, 2, -1.0f); Bags(0.3f, 2, 1.0f);
                    Line(At(-1.35f, 0.05f), At(1.35f, 0.05f));
                    for (int i = -3; i <= 3; i++) { p.BeginPath(); p.Arc(At(i * 0.36f, -0.12f), s * 0.15f, 0, 360); p.Stroke(); }
                    Bags(-0.45f, 3, 0);
                    break;
                case WorkKind.Wire:
                    for (int i = -3; i <= 3; i++) { p.BeginPath(); p.Arc(At(i * 0.45f, 0.15f), s * 0.5f, 0, 360); p.Stroke(); }
                    Line(At(-1.9f, 0.7f), At(1.9f, 0.7f));
                    Line(At(-1.7f, -0.7f), At(-1.7f, 0.7f)); Line(At(1.7f, -0.7f), At(1.7f, 0.7f));
                    break;
                case WorkKind.Tower:
                    Line(At(-0.75f, 0.95f), At(-0.45f, -0.35f)); Line(At(0.75f, 0.95f), At(0.45f, -0.35f));
                    Line(At(-0.7f, 0.7f), At(0.5f, -0.1f)); Line(At(0.7f, 0.7f), At(-0.5f, -0.1f));
                    Line(At(-0.8f, -0.35f), At(0.8f, -0.35f)); Bags(-0.52f, 2, 0);
                    Line(At(1.05f, 0.95f), At(0.8f, -0.35f)); Line(At(1.3f, 0.95f), At(1.05f, -0.35f));
                    for (int i = 0; i < 4; i++) Line(At(1.02f - i * 0.055f, 0.75f - i * 0.3f), At(1.26f - i * 0.055f, 0.75f - i * 0.3f));
                    break;
                case WorkKind.Punji:
                    for (int i = -3; i <= 3; i++)
                    {
                        float x = i * 0.45f, h = i % 2 == 0 ? -0.65f : -0.35f;
                        Line(At(x - 0.07f, 0.7f), At(x + 0.1f, h + 0.25f), At(x + 0.26f, h), At(x + 0.24f, h + 0.3f), At(x + 0.07f, 0.7f));
                    }
                    Line(At(-1.8f, 0.72f), At(1.8f, 0.72f));
                    break;
                default:
                    Line(At(-0.75f, -0.75f), At(0.25f, 0.25f)); Line(At(-0.95f, -0.55f), At(-0.55f, -0.95f));
                    p.BeginPath(); p.MoveTo(At(0.02f, 0.42f)); p.LineTo(At(0.42f, 0.02f)); p.BezierCurveTo(At(0.95f, 0.3f), At(0.95f, 0.6f), At(0.9f, 0.9f)); p.BezierCurveTo(At(0.6f, 0.95f), At(0.3f, 0.95f), At(0.02f, 0.42f)); p.ClosePath(); p.Fill();
                    break;
            }
        }
    }
}
