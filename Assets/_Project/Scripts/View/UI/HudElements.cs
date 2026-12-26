using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>A morale bar in segments, lit from the faction's own end. Brief §7.</summary>
    public sealed class MoraleBar : VisualElement
    {
        public const int Segments = 14;
        private readonly VisualElement[] _segs = new VisualElement[Segments];
        private readonly bool _fromRight;

        /// <summary>How many segments are lit — what UIAudit reads.</summary>
        public int Lit { get; private set; } = -1;

        public MoraleBar(Side side)
        {
            AddToClassList("morale");
            _fromRight = side == Side.Vc;
            for (int i = 0; i < Segments; i++)
            {
                var s = new VisualElement();
                s.AddToClassList("morale-seg");
                s.AddToClassList(side == Side.Us ? "us" : "vc");
                _segs[i] = s;
                Add(s);
            }
        }

        public void Set(double morale)
        {
            int lit = Mathf.Clamp(Mathf.RoundToInt((float)morale * Segments), 0, Segments);
            if (lit == Lit) return;
            Lit = lit;
            for (int i = 0; i < Segments; i++)
            {
                int idx = _fromRight ? Segments - 1 - i : i;
                _segs[idx].EnableInClassList("lit", i < lit);
            }
        }
    }

    /// <summary>
    /// The tactical strip: the lanes drawn schematically along the whole map, with every man a pip, each side's front
    /// traced, and the camera's window over it (brief §7). Larger since Day 4 (PLAN §12.80), and it says more: the
    /// positions along the lanes and whose each is (a square in its holder's colour, an assault's in gold), the
    /// selected squad's men picked out, what is landing (a barrage, smoke, napalm, a band over the ground it covers),
    /// and what the player has called in and is waiting on, with its seconds. A click on it, or a drag along it, moves
    /// the camera there. The pips are drawn four times a second (a man crosses a pixel of it in about a second); the
    /// window follows the camera every frame.
    ///
    /// Pips differ in shape as well as colour — squares for the US, triangles for the VC — because side is otherwise
    /// shown only by green against red, the classic colour-blindness failure (PLAN §12.4).
    /// </summary>
    public sealed class TacticalStrip : VisualElement
    {
        public static readonly Color Us = new Color32(146, 164, 103, 255);
        public static readonly Color Vc = new Color32(195, 104, 88, 255);
        private static readonly Color Line = new Color32(64, 64, 56, 255);
        private static readonly Color Window = new Color32(200, 196, 180, 200);
        private static readonly Color Nobody = new Color32(92, 90, 80, 255);
        private static readonly Color Gold = new Color32(222, 188, 106, 255);
        private static readonly Color Picked = new Color32(255, 238, 190, 255);
        private static readonly Color Fire = new Color32(214, 128, 60, 90);
        private static readonly Color Smoke = new Color32(200, 196, 184, 70);
        private static readonly Color Call = new Color32(255, 170, 80, 255);
        private static readonly Color Marked = new Color32(255, 184, 64, 220);

        public SimState State;
        public Side Viewer;
        public float CameraX;
        public float CameraHalfWidth = 12f;
        /// <summary>The selected squad, or -1: its men are drawn larger and lighter.</summary>
        public int Selected = -1;

        /// <summary>Pips drawn last repaint, for UIAudit; positions and calls on their way, likewise.</summary>
        public int PipsDrawn { get; private set; }
        public int PositionsDrawn { get; private set; }
        public int CallsDrawn { get; private set; }

        /// <summary>A click on it, or a drag along it: the sim x under the pointer.</summary>
        public event Action<float> Clicked;

        public const float Margin = 8f;
        public static float Extent => (float)Coords.HalfLength + Margin;

        // The camera's window over the strip: an element of its own, moved by a transform. Drawn into
        // the strip's mesh it had the whole strip drawn again on every frame of a pan.
        private readonly VisualElement _window = new VisualElement { name = "strip-window", pickingMode = PickingMode.Ignore };
        private float _windowWidth = -1f;
        /// <summary>The seconds of each call on its way, over it: labels moved by a transform, written when the second changes.</summary>
        public readonly Label[] CallLabels = new Label[4];
        private readonly string[] _callText = new string[4];
        private int _dragging = -1;

        public TacticalStrip()
        {
            AddToClassList("strip");
            generateVisualContent += Draw;
            _window.style.position = Position.Absolute;
            _window.style.left = 0; _window.style.top = 1; _window.style.bottom = 1;
            _window.style.borderLeftWidth = _window.style.borderRightWidth = _window.style.borderTopWidth = _window.style.borderBottomWidth = 1.2f;
            _window.style.borderLeftColor = _window.style.borderRightColor = _window.style.borderTopColor = _window.style.borderBottomColor = Window;
            _window.usageHints = UsageHints.DynamicTransform;
            Add(_window);
            for (int i = 0; i < CallLabels.Length; i++)
            {
                var l = new Label("") { pickingMode = PickingMode.Ignore };
                l.AddToClassList("strip-call");
                l.style.position = Position.Absolute;
                l.style.left = 0; l.style.top = 0;
                l.style.display = DisplayStyle.None;
                l.usageHints = UsageHints.DynamicTransform;
                Add(l);
                CallLabels[i] = l;
            }
            // A press moves the camera, and so does every move of the pointer while it is held.
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                _dragging = e.pointerId;
                this.CapturePointer(e.pointerId);
                Clicked?.Invoke(SimX(e.localPosition.x));
                e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_dragging != e.pointerId) return;
                Clicked?.Invoke(SimX(e.localPosition.x));
                e.StopPropagation();
            });
            RegisterCallback<PointerUpEvent>(e =>
            {
                if (_dragging != e.pointerId) return;
                _dragging = -1;
                this.ReleasePointer(e.pointerId);
                e.StopPropagation();
            });
            RegisterCallback<PointerCaptureOutEvent>(_ => _dragging = -1);
        }

        /// <summary>Being dragged along.</summary>
        public bool Dragging => _dragging >= 0;

        /// <summary>The sim x at a point across the strip (its own pixels from its left).</summary>
        public float SimX(float local) => Mathf.Clamp(Mathf.Lerp(-Extent, Extent, local / Mathf.Max(1f, contentRect.width)), -Extent, Extent);

        private float X(double worldX, Rect r) => r.xMin + (float)((worldX + Extent) / (2 * Extent)) * r.width;

        /// <summary>A lane's height on the strip: the far lane higher, a third behind it higher still, as they lie in the picture.</summary>
        private static float LaneY(Rect r, int lane, int lanes)
        {
            float nearY = r.yMin + r.height * 0.62f, pitch = r.height * (lanes <= 2 ? 0.3f : 0.44f / (lanes - 1));
            return nearY - lane * pitch;
        }

        /// <summary>Put the camera's window where the camera is (every frame: it costs a transform).</summary>
        public void PlaceWindow()
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 10) return;
            float x0 = X(CameraX - CameraHalfWidth, r), x1 = X(CameraX + CameraHalfWidth, r);
            // Its width changes only with the zoom.
            if (Mathf.Abs(x1 - x0 - _windowWidth) > 0.5f) { _windowWidth = x1 - x0; _window.style.width = _windowWidth; }
            _window.style.translate = new Translate(x0, 0);
        }

        /// <summary>
        /// The labels of the calls on their way (the seconds of each, over where it was called to): with the pips,
        /// four times a second.
        /// </summary>
        public void PlaceCalls()
        {
            var r = contentRect;
            int n = 0;
            if (State != null && !float.IsNaN(r.width) && r.width >= 10)
                foreach (var a in State.Areas)
                {
                    if (a.Wait <= 0 || a.Side != Viewer || n == CallLabels.Length) continue;
                    string text = $"{CallName(a.Call)} {Mathf.CeilToInt((float)(a.Wait * Tune.Dt))}";
                    var l = CallLabels[n];
                    if (_callText[n] != text) { _callText[n] = text; l.text = text; }
                    float ly = LaneY(r, Lane(State, a.Z), State.Lanes.Length);
                    // Over its lane; under it where over would be off the strip (the back lane of three).
                    float y = ly - 22f < r.yMin ? ly + 7f : ly - 22f;
                    l.style.translate = new Translate(Mathf.Round(X(a.X, r) - 28f), Mathf.Round(y));
                    if (l.style.display != DisplayStyle.Flex) l.style.display = DisplayStyle.Flex;
                    n++;
                }
            for (int i = n; i < CallLabels.Length; i++)
                if (CallLabels[i].style.display != DisplayStyle.None) CallLabels[i].style.display = DisplayStyle.None;
        }

        /// <summary>What a call on its way is, in a word (Inbound's numbers).</summary>
        public static string CallName(int call) => call == Inbound.Guns ? "GUNS" : call == Inbound.Jet ? "JETS" : call == Inbound.SmokeShells ? "SMOKE" : call == Inbound.Dustoff ? "DUSTOFF" : "CALL";

        private static int Lane(SimState st, double z)
        {
            int lane = 0;
            for (int k = 1; k < st.Lanes.Length; k++) if (Math.Abs(z - st.Lanes[k]) < Math.Abs(z - st.Lanes[lane])) lane = k;
            return lane;
        }

        // The strip's own triangles, written straight into the panel's mesh. It was drawn with the
        // vector painter, a path filled for every pip: sixty paths cut into triangles at every
        // repaint, which in a browser is three to four milliseconds, twenty times a second (the
        // frames that ran long, PLAN §12.23). A pip is two triangles or one; nothing here needs a curve.
        private readonly List<Vertex> _verts = new List<Vertex>(1024);
        private readonly List<ushort> _tris = new List<ushort>(1536);

        private void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (State == null || r.width < 10) return;
            _verts.Clear(); _tris.Clear();
            int lanes = State.Lanes.Length;
            float traceY = r.yMin + r.height * 0.88f;
            for (int lane = 0; lane < lanes; lane++)
            {
                float ly = LaneY(r, lane, lanes);
                Quad(r.xMin + 2, ly - 0.5f, r.xMax - 2, ly + 0.5f, Line);
            }

            // What is landing, a band over the ground it covers: fire and napalm amber, smoke grey.
            foreach (var a in State.Areas)
            {
                if (a.Wait > 0 || a.Ticks <= 0) continue;
                bool smoke = a.Kind == AreaKind.Smoke;
                bool fire = a.Kind == AreaKind.Barrage || a.Kind == AreaKind.Napalm || a.Kind == AreaKind.Firestorm;
                if (!smoke && !fire) continue;
                float ly = LaneY(r, Lane(State, a.Z), lanes);
                Quad(X(a.X - a.Radius, r), ly - 7f, X(a.X + a.Radius, r), ly + 7f, smoke ? Smoke : Fire);
            }

            // Each side's front, as a bar from its own end to its furthest man.
            double usFront = State.Front[(int)Side.Us], vcFront = State.Front[(int)Side.Vc];
            bool usLeft = State.UsSign > 0;
            if (usLeft)
            {
                Quad(r.xMin + 1, traceY - 3, X(usFront, r), traceY + 1, Us);
                Quad(X(vcFront, r), traceY + 1, r.xMax - 1, traceY + 5, Vc);
            }
            else
            {
                Quad(X(usFront, r), traceY - 3, r.xMax - 1, traceY + 1, Us);
                Quad(r.xMin + 1, traceY + 1, X(vcFront, r), traceY + 5, Vc);
            }

            // The positions, a square on its lane in its holder's colour (an assault's ringed in gold).
            PositionsDrawn = 0;
            if (State.Fieldcraft)
                foreach (var c in State.Cover)
                {
                    float x = X(c.X, r), y = LaneY(r, Lane(State, c.Z), lanes) + 5f;
                    bool objective = Array.IndexOf(State.Objectives, c.Id) >= 0;
                    if (objective) Quad(x - 4.5f, y - 4.5f, x + 4.5f, y + 4.5f, Gold);
                    Quad(x - 3f, y - 3f, x + 3f, y + 3f, c.Owner == Side.Us ? Us : c.Owner == Side.Vc ? Vc : Nobody);
                    PositionsDrawn++;
                }

            PipsDrawn = 0;
            for (int i = 0; i < State.Men.Count; i++)
            {
                var m = State.Men[i];
                if (!m.Alive) continue;
                // The strip shows what the viewer's side knows: a concealed enemy is not on it.
                if (m.Side != Viewer && !m.Seen) continue;
                var sq = State.Squads[m.Squad];
                float y = LaneY(r, sq.Lane, lanes) - 3f;
                float x = X(m.X, r);
                bool picked = m.Squad == Selected && m.Side == Viewer;
                if (m.Side == Side.Us)
                {
                    float s = picked ? 3.4f : 2.6f;
                    if (picked) Quad(x - s - 1f, y - s - 1f, x + s + 1f, y + s + 1f, Picked);
                    Quad(x - s, y - s, x + s, y + s, Us);
                }
                else
                {
                    if (picked) Triangle(x, y, 4.8f, Picked);
                    Triangle(x, y, picked ? 3.6f : 3.2f, Vc);
                }
                PipsDrawn++;
            }

            // Traps the man he walks has seen (Pointman): a small diamond where each is.
            foreach (var a in State.Areas)
                if (a.Found && a.Side != Viewer) Diamond(X(a.X, r), LaneY(r, Lane(State, a.Z), lanes) + 5f, 3f, Marked);

            // What the player has called in and is waiting on: a diamond where it will land (its seconds are a label).
            CallsDrawn = 0;
            foreach (var a in State.Areas)
            {
                if (a.Wait <= 0 || a.Side != Viewer) continue;
                float x = X(a.X, r), y = LaneY(r, Lane(State, a.Z), lanes) - 3f;
                Diamond(x, y, 5f, Call);
                CallsDrawn++;
            }

            var mesh = ctx.Allocate(_verts.Count, _tris.Count);
            for (int i = 0; i < _verts.Count; i++) mesh.SetNextVertex(_verts[i]);
            for (int i = 0; i < _tris.Count; i++) mesh.SetNextIndex(_tris[i]);
        }

        private void Corner(float x, float y, Color32 c)
            => _verts.Add(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c });

        /// <summary>A filled rectangle; nothing, if it has no width.</summary>
        private void Quad(float x0, float y0, float x1, float y1, Color c)
        {
            if (x1 <= x0 || y1 <= y0) return;
            int k = _verts.Count;
            Color32 tint = c;
            // Clockwise as the panel sees it (y runs down): bottom left, top left, top right, bottom right.
            Corner(x0, y1, tint); Corner(x0, y0, tint); Corner(x1, y0, tint); Corner(x1, y1, tint);
            _tris.Add((ushort)k); _tris.Add((ushort)(k + 1)); _tris.Add((ushort)(k + 2));
            _tris.Add((ushort)(k + 2)); _tris.Add((ushort)(k + 3)); _tris.Add((ushort)k);
        }

        private void Triangle(float x, float y, float s, Color c)
        {
            int k = _verts.Count;
            Color32 tint = c;
            Corner(x - s, y + s * 0.8f, tint); Corner(x, y - s, tint); Corner(x + s, y + s * 0.8f, tint);
            _tris.Add((ushort)k); _tris.Add((ushort)(k + 1)); _tris.Add((ushort)(k + 2));
        }

        private void Diamond(float x, float y, float s, Color c)
        {
            int k = _verts.Count;
            Color32 tint = c;
            // Clockwise: bottom, left, top, right.
            Corner(x, y + s, tint); Corner(x - s, y, tint); Corner(x, y - s, tint); Corner(x + s, y, tint);
            _tris.Add((ushort)k); _tris.Add((ushort)(k + 1)); _tris.Add((ushort)(k + 2));
            _tris.Add((ushort)(k + 2)); _tris.Add((ushort)(k + 3)); _tris.Add((ushort)k);
        }
    }

    /// <summary>
    /// A card on the deck: portrait or call-in icon, stencil name, cost, the
    /// composition pips, and its hotkey. Dims when unaffordable; a shade
    /// falls from the top while it cools down (brief §7).
    /// </summary>
    public sealed class CardView : VisualElement
    {
        public readonly Card Card;
        private readonly Sweep _cd;
        private readonly Label _wait;
        private int _waitShown;
        private readonly Label _cost;
        private int _costShown;
        private readonly VisualElement _art;

        /// <summary>What it costs in this match (Deck.CostOf: the air strike is dearer with MatchOptions.Strike).</summary>
        public void ShowCost(int cost)
        {
            if (cost == _costShown) return;
            _costShown = cost;
            _cost.text = cost.ToString();
        }

        private Label _vet;

        /// <summary>A VET mark on a card whose squad a campaign has waiting as veterans (Sim.Campaign).</summary>
        public void ShowVeteran(bool on)
        {
            if (on == (_vet != null && _vet.style.display == DisplayStyle.Flex)) return;
            if (_vet == null)
            {
                _vet = new Label("VET") { pickingMode = PickingMode.Ignore };
                _vet.AddToClassList("card-vet");
                Add(_vet);
            }
            _vet.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>What the card shows now, for UIAudit: affordable, cooling, armed.</summary>
        public bool Poor { get; private set; }
        public float Cooling { get; private set; }
        public bool IsArmed { get; private set; }

        public event Action<Card> Clicked;

        public CardView(Card card, string key, Side side)
        {
            Card = card;
            bool call = card.Group == CardGroup.Call;
            AddToClassList("card");
            if (call) AddToClassList("call");

            _art = new VisualElement();
            _art.AddToClassList("card-art");
            // A unit's portrait, rendered from its own man (View.Portraiture), where there is one; else the stand-in.
            var portrait = call ? null : Portraits.Photo(card.Id);
            if (portrait != null)
            {
                _art.AddToClassList("card-photo");
                _art.style.backgroundImage = portrait;
            }
            else
                _art.generateVisualContent += ctx =>
                {
                    if (call) Icons.Draw(ctx.painter2D, card.Id, _art.contentRect);
                    else Portraits.Draw(ctx.painter2D, card.Id, side, _art.contentRect);
                };
            Add(_art);

            var name = new Label(card.Name);
            name.AddToClassList("card-name");
            Add(name);
            var cost = _cost = new Label(card.Cost.ToString());
            _costShown = card.Cost;
            cost.AddToClassList("card-cost");
            Add(cost);
            if (!call)
            {
                var pips = new VisualElement();
                pips.AddToClassList("card-pips");
                for (int i = 0; i < card.Pips; i++) { var pip = new VisualElement(); pip.AddToClassList("pip"); pips.Add(pip); }
                Add(pips);
            }

            // The cool-down: a dark sweep that turns off the card clockwise from twelve as it cools (Day 4, PLAN §12.80),
            // and the seconds left over it.
            _cd = new Sweep { name = "card-sweep" };
            _cd.AddToClassList("card-cd");
            Add(_cd);
            _wait = new Label("") { pickingMode = PickingMode.Ignore };
            _wait.AddToClassList("card-wait");
            _wait.style.display = DisplayStyle.None;
            Add(_wait);

            var k = new Label(key);
            k.AddToClassList("card-key");
            k.pickingMode = PickingMode.Ignore;
            Add(k);

            RegisterCallback<PointerDownEvent>(e => { Clicked?.Invoke(Card); e.StopPropagation(); });
        }

        public void Set(bool poor, float coolingFraction, bool armed, int secondsLeft = 0)
        {
            if (poor != Poor) { Poor = poor; EnableInClassList("poor", poor); }
            if (armed != IsArmed) { IsArmed = armed; EnableInClassList("armed", armed); }
            if (Math.Abs(coolingFraction - Cooling) > 0.001f || (coolingFraction > 0f) != (Cooling > 0f))
            {
                Cooling = coolingFraction;
                _cd.Fraction = Mathf.Clamp01(coolingFraction);
                EnableInClassList("cooling", coolingFraction > 0f);
            }
            int wait = coolingFraction > 0f ? Mathf.Max(1, secondsLeft) : 0;
            if (wait != _waitShown)
            {
                _waitShown = wait;
                _wait.text = wait > 0 ? wait.ToString() : "";
                _wait.style.display = wait > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }

    /// <summary>
    /// A card's cool-down drawn as a sweep: the part of the card still to cool, dark, from where the hand of a clock has
    /// got to round to twelve. Its own triangles, a fan from the middle to the card's edge (no vector paths: those are cut
    /// into triangles at every repaint, PLAN §12.23), drawn again only when the hand has moved four degrees.
    /// </summary>
    public sealed class Sweep : VisualElement
    {
        private static readonly Color32 Shade = new Color32(0, 0, 0, 158);
        private float _fraction, _drawn = -1f;
        private readonly List<Vertex> _verts = new List<Vertex>(80);
        private readonly List<ushort> _tris = new List<ushort>(240);
        private readonly List<float> _angles = new List<float>(80);

        public Sweep()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>How much of the cool-down is left: 1 just played, 0 ready.</summary>
        public float Fraction
        {
            get => _fraction;
            set
            {
                _fraction = value;
                float q = Mathf.Round(value * 90f) / 90f;
                if (q == _drawn) return;
                _drawn = q;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            float f = _drawn;
            if (f <= 0f || r.width < 2f || float.IsNaN(r.width)) return;
            var c = r.center;
            // Angles in degrees, clockwise on the panel (its y runs down), 12 o'clock at -90: the dark part runs from where
            // the hand is to twelve.
            float from = -90f + (1f - f) * 360f, to = 270f;
            _angles.Clear();
            for (float a = from; a < to; a += 6f) _angles.Add(a);
            _angles.Add(to);
            // The corners the sweep passes, so the card's edges stay straight.
            foreach (var corner in new[] { new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin) })
            {
                float a = Mathf.Atan2(corner.y - c.y, corner.x - c.x) * Mathf.Rad2Deg;
                while (a < from) a += 360f;
                if (a < to) _angles.Add(a);
            }
            _angles.Sort();
            _verts.Clear(); _tris.Clear();
            _verts.Add(new Vertex { position = new Vector3(c.x, c.y, Vertex.nearZ), tint = Shade });
            for (int i = 0; i < _angles.Count; i++)
            {
                float a = _angles[i] * Mathf.Deg2Rad;
                float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                float tx = dx > 1e-5f ? (r.xMax - c.x) / dx : dx < -1e-5f ? (r.xMin - c.x) / dx : float.MaxValue;
                float ty = dy > 1e-5f ? (r.yMax - c.y) / dy : dy < -1e-5f ? (r.yMin - c.y) / dy : float.MaxValue;
                float t = Mathf.Min(tx, ty);
                _verts.Add(new Vertex { position = new Vector3(c.x + dx * t, c.y + dy * t, Vertex.nearZ), tint = Shade });
                if (i > 0) { _tris.Add(0); _tris.Add((ushort)i); _tris.Add((ushort)(i + 1)); }
            }
            if (_tris.Count == 0) return;
            var mesh = ctx.Allocate(_verts.Count, _tris.Count);
            for (int i = 0; i < _verts.Count; i++) mesh.SetNextVertex(_verts[i]);
            for (int i = 0; i < _tris.Count; i++) mesh.SetNextIndex(_tris[i]);
        }
    }

    /// <summary>
    /// Line-art call-in icons, drawn rather than loaded. Placeholders in the
    /// reference's style until the owner's Illustrator/Photoshop icons exist
    /// (PLAN §12.4); each is recognisable at card size, which is their job.
    /// </summary>
    public static class Icons
    {
        public static readonly Color Ink = new Color32(208, 198, 178, 255);

        public static void Draw(Painter2D p, string id, Rect r)
        {
            p.strokeColor = Ink;
            p.fillColor = Ink;
            p.lineWidth = 2.2f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            var c = r.center;
            float s = Mathf.Min(r.width, r.height) * 0.36f;
            switch (id)
            {
                case "vc-punji":          // sharpened stakes in a row
                    for (int i = -2; i <= 2; i++)
                    {
                        float x = c.x + i * s * 0.32f, lean = i * 0.08f * s;
                        Line(p, new Vector2(x - lean, c.y + s * 0.7f), new Vector2(x + lean, c.y - s * 0.6f));
                    }
                    break;
                case "vc-tripwire":       // a grenade burst on a wire
                    p.BeginPath(); p.Arc(c + new Vector2(0, -s * 0.1f), s * 0.34f, 0, 360); p.Fill();
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(p, c + new Vector2(0, -s * 0.1f) + d * s * 0.5f, c + new Vector2(0, -s * 0.1f) + d * s * 0.75f);
                    }
                    Line(p, new Vector2(r.xMin + 8, c.y + s * 0.75f), new Vector2(r.xMax - 8, c.y + s * 0.75f));
                    break;
                case "vc-spider":         // a rifle over a hole's lid
                    Line(p, c + new Vector2(-s * 0.9f, s * 0.05f), c + new Vector2(s * 0.8f, -s * 0.25f));
                    Line(p, c + new Vector2(-s * 0.2f, -s * 0.07f), c + new Vector2(-s * 0.1f, s * 0.2f));
                    p.BeginPath(); p.MoveTo(c + new Vector2(-s * 0.9f, s * 0.6f));
                    p.BezierCurveTo(c + new Vector2(-s * 0.4f, s * 0.2f), c + new Vector2(s * 0.4f, s * 0.2f), c + new Vector2(s * 0.9f, s * 0.6f));
                    p.Stroke();
                    break;
                case "vc-tunnel":         // a mound with a mouth in it
                    p.BeginPath(); p.MoveTo(c + new Vector2(-s, s * 0.6f));
                    p.BezierCurveTo(c + new Vector2(-s * 0.5f, -s * 0.8f), c + new Vector2(s * 0.5f, -s * 0.8f), c + new Vector2(s, s * 0.6f));
                    p.Stroke();
                    p.BeginPath(); p.MoveTo(c + new Vector2(-s * 0.3f, s * 0.6f));
                    p.BezierCurveTo(c + new Vector2(-s * 0.3f, s * 0.05f), c + new Vector2(s * 0.3f, s * 0.05f), c + new Vector2(s * 0.3f, s * 0.6f));
                    p.Fill();
                    break;
                case "us-arty":           // a falling shell and its trail
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(s * 0.35f, s * 0.45f));
                    p.LineTo(c + new Vector2(-s * 0.15f, -s * 0.05f));
                    p.LineTo(c + new Vector2(0, -s * 0.2f));
                    p.LineTo(c + new Vector2(s * 0.5f, s * 0.3f));
                    p.ClosePath(); p.Fill();
                    for (int i = 0; i < 3; i++) Line(p, c + new Vector2(-s * (0.3f + i * 0.2f), -s * (0.35f + i * 0.2f) + i * s * 0.1f), c + new Vector2(-s * (0.6f + i * 0.2f), -s * (0.65f + i * 0.2f) + i * s * 0.1f));
                    break;
                case "us-frag":           // a grenade: a lemon with its lever and ring
                    p.BeginPath(); p.Arc(c + new Vector2(0, s * 0.15f), s * 0.5f, 0, 360); p.Fill();
                    Line(p, c + new Vector2(-s * 0.1f, -s * 0.35f), c + new Vector2(s * 0.45f, -s * 0.55f));
                    p.BeginPath(); p.Arc(c + new Vector2(-s * 0.35f, -s * 0.55f), s * 0.18f, 0, 360); p.Stroke();
                    break;
                case "vc-frag":           // a stick grenade
                    p.lineWidth = s * 0.22f;
                    Line(p, c + new Vector2(-s * 0.6f, s * 0.6f), c + new Vector2(s * 0.1f, -s * 0.1f));
                    p.BeginPath(); p.Arc(c + new Vector2(s * 0.3f, -s * 0.3f), s * 0.36f, 0, 360); p.Fill();
                    break;
                case "us-smoke":          // a canister and its cloud
                    Line(p, c + new Vector2(-s * 0.15f, s * 0.8f), c + new Vector2(-s * 0.15f, s * 0.25f));
                    Line(p, c + new Vector2(s * 0.15f, s * 0.8f), c + new Vector2(s * 0.15f, s * 0.25f));
                    Line(p, c + new Vector2(-s * 0.15f, s * 0.8f), c + new Vector2(s * 0.15f, s * 0.8f));
                    foreach (var (dx, dy, rr) in new[] { (-0.35f, -0.1f, 0.28f), (0.05f, -0.35f, 0.34f), (0.42f, -0.05f, 0.26f) })
                    {
                        p.BeginPath(); p.Arc(c + new Vector2(dx * s, dy * s), rr * s, 0, 360); p.Stroke();
                    }
                    break;
                case "us-medevac":        // a cross in a ring
                    p.BeginPath(); p.Arc(c, s * 0.8f, 0, 360); p.Stroke();
                    p.lineWidth = s * 0.28f;
                    Line(p, c + new Vector2(0, -s * 0.45f), c + new Vector2(0, s * 0.45f));
                    Line(p, c + new Vector2(-s * 0.45f, 0), c + new Vector2(s * 0.45f, 0));
                    break;
                case "us-napalm":         // flames, three tongues of them, over a line of trees
                    foreach (var (dx, hgt) in new[] { (-0.5f, 0.75f), (0f, 1.0f), (0.5f, 0.7f) })
                    {
                        var b = c + new Vector2(dx * s, s * 0.55f);
                        p.BeginPath(); p.MoveTo(b + new Vector2(-s * 0.24f, 0));
                        p.BezierCurveTo(b + new Vector2(-s * 0.3f, -s * hgt * 0.5f), b + new Vector2(s * 0.05f, -s * hgt * 0.6f), b + new Vector2(0, -s * hgt));
                        p.BezierCurveTo(b + new Vector2(s * 0.12f, -s * hgt * 0.55f), b + new Vector2(s * 0.3f, -s * hgt * 0.4f), b + new Vector2(s * 0.24f, 0));
                        p.ClosePath(); p.Fill();
                    }
                    Line(p, new Vector2(r.xMin + 8, c.y + s * 0.7f), new Vector2(r.xMax - 8, c.y + s * 0.7f));
                    break;
                case "us-airstrike":      // a swept-wing jet diving in
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(s * 0.9f, s * 0.35f));
                    p.LineTo(c + new Vector2(-s * 0.2f, -s * 0.1f));
                    p.LineTo(c + new Vector2(-s * 0.55f, -s * 0.7f));
                    p.LineTo(c + new Vector2(-s * 0.45f, -s * 0.05f));
                    p.LineTo(c + new Vector2(-s * 0.9f, -s * 0.1f));
                    p.LineTo(c + new Vector2(-s * 0.4f, s * 0.15f));
                    p.LineTo(c + new Vector2(-s * 0.6f, s * 0.75f));
                    p.ClosePath(); p.Fill();
                    break;
            }
        }

        private static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }
    }

    /// <summary>
    /// Stand-in portraits: head and shoulders in the unit's headgear. PLAN
    /// §12.4 has the real ones rendered from the finished soldiers and graded in
    /// Photoshop; until the soldiers exist these say which unit it is — the
    /// M1 helmet, the pith helmet, the bare head — and nothing more.
    /// </summary>
    public static class Portraits
    {
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _photos = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>The unit's portrait rendered from its man (Resources/Portraits, View.Portraiture), or null.</summary>
        public static Texture2D Photo(string id)
        {
            if (!_photos.TryGetValue(id, out var t)) _photos[id] = t = Resources.Load<Texture2D>("Portraits/" + id);
            return t;
        }

        public static void Draw(Painter2D p, string id, Side side, Rect r)
        {
            var c = r.center;
            float s = r.height * 0.5f;
            var back = side == Side.Us ? new Color32(44, 48, 34, 255) : new Color32(46, 38, 30, 255);
            p.fillColor = back;
            p.BeginPath(); p.MoveTo(new Vector2(r.xMin + 8, r.yMin)); p.LineTo(new Vector2(r.xMax - 8, r.yMin));
            p.LineTo(new Vector2(r.xMax - 8, r.yMax)); p.LineTo(new Vector2(r.xMin + 8, r.yMax)); p.ClosePath(); p.Fill();

            var uniform = side == Side.Us ? new Color32(78, 84, 56, 255)
                        : id == "vc-cell" || id == "vc-sapper" ? new Color32(24, 23, 24, 255) : new Color32(120, 108, 72, 255);
            var skin = new Color32(176, 132, 100, 255);

            // Shoulders.
            p.fillColor = uniform;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - s * 1.05f, r.yMax));
            p.BezierCurveTo(new Vector2(c.x - s * 1.0f, c.y + s * 0.35f), new Vector2(c.x - s * 0.5f, c.y + s * 0.3f), new Vector2(c.x, c.y + s * 0.3f));
            p.BezierCurveTo(new Vector2(c.x + s * 0.5f, c.y + s * 0.3f), new Vector2(c.x + s * 1.0f, c.y + s * 0.35f), new Vector2(c.x + s * 1.05f, r.yMax));
            p.ClosePath(); p.Fill();
            // Head.
            p.fillColor = skin;
            p.BeginPath(); p.Arc(new Vector2(c.x, c.y - s * 0.02f), s * 0.36f, 0, 360); p.Fill();

            // Headgear by unit.
            if (side == Side.Us)
            {
                p.fillColor = new Color32(88, 96, 62, 255);          // M1 helmet with cover
                p.BeginPath();
                p.Arc(new Vector2(c.x, c.y - s * 0.08f), s * 0.46f, 180, 360);
                p.ClosePath(); p.Fill();
                p.fillColor = new Color32(60, 64, 44, 255);          // the band
                p.BeginPath(); p.MoveTo(new Vector2(c.x - s * 0.46f, c.y - s * 0.12f)); p.LineTo(new Vector2(c.x + s * 0.46f, c.y - s * 0.12f));
                p.LineTo(new Vector2(c.x + s * 0.46f, c.y - s * 0.2f)); p.LineTo(new Vector2(c.x - s * 0.46f, c.y - s * 0.2f)); p.ClosePath(); p.Fill();
            }
            else if (id == "vc-cell" || id == "vc-sapper")
            {
                p.fillColor = new Color32(20, 18, 18, 255);          // bare head, black hair
                p.BeginPath(); p.Arc(new Vector2(c.x, c.y - s * 0.12f), s * 0.36f, 190, 350); p.ClosePath(); p.Fill();
            }
            else
            {
                p.fillColor = new Color32(150, 132, 88, 255);        // pith helmet
                p.BeginPath(); p.Arc(new Vector2(c.x, c.y - s * 0.1f), s * 0.44f, 180, 360); p.ClosePath(); p.Fill();
                p.BeginPath(); p.MoveTo(new Vector2(c.x - s * 0.6f, c.y - s * 0.08f)); p.LineTo(new Vector2(c.x + s * 0.6f, c.y - s * 0.08f));
                p.LineTo(new Vector2(c.x + s * 0.5f, c.y - s * 0.16f)); p.LineTo(new Vector2(c.x - s * 0.5f, c.y - s * 0.16f)); p.ClosePath(); p.Fill();
            }
        }
    }
}
