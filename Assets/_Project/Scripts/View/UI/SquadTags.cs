using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// A tag over a squad: what it is, how many of it are left, and what it is
    /// doing ("M60 TEAM 3/3 · IN A FIREFIGHT"). PLAN §12.18 phase 2: a match a
    /// new player can read. A squad's task is the one thing the simulation
    /// knows about it that the picture does not say.
    ///
    /// Not always there (the owner on the strongpoint plates: "too prominent
    /// and too many"). A squad's tag shows while the pointer is on the squad,
    /// while it is the selected squad, for a few seconds when it arrives, and
    /// for a few seconds when it makes contact, when the tag says so in red:
    /// the mark that a squad has seen the enemy. An enemy squad's tag, on the
    /// pointer only and only while it is in sight, has its name and its number
    /// and nothing of what it means to do.
    ///
    /// The thinking view (key I; W3, the owner 2026-10-19: "how they think"): every squad of both sides tagged, seen or
    /// not, with what it is doing and, under it, why (Sim/Thinking.cs), and a faint line from it to where it is going.
    /// </summary>
    public sealed class SquadTags
    {
        private readonly GameRoot _root;
        private readonly VisualElement _layer;
        private readonly Dictionary<int, Label> _tags = new Dictionary<int, Label>();
        /// <summary>What each tag last said, so its text is written when it changes and not every frame.</summary>
        private readonly Dictionary<int, (int live, int raised, string doing)> _said = new Dictionary<int, (int, int, string)>();
        /// <summary>Each squad's living men, by id as the simulation has them, gathered once a frame.</summary>
        private readonly List<List<Man>> _rosters = new List<List<Man>>();
        private readonly Dictionary<int, int> _contactAt = new Dictionary<int, int>();
        // When each squad was last taken in the flank (MatchOptions.Flank, §12.76): its tag says so, either side's.
        private readonly Dictionary<int, int> _flankedAt = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _raisedAt = new Dictionary<int, int>();
        private int _eventsRead;

        public const float HoverRadius = 46f;
        /// <summary>Ticks a tag stays up after its squad arrives, and after it makes contact.</summary>
        public const int ArrivedTicks = 50, ContactTicks = 70;

        /// <summary>Where the pointer is, in the panel. Null: the mouse. UIAudit sets it.</summary>
        public Vector2? Pointer;
        /// <summary>Every squad in sight tagged, pointer or no: for a capture (tags=1).</summary>
        public bool ShowAll;
        /// <summary>The selected squad, or -1.</summary>
        public System.Func<int> Selected = () => -1;
        /// <summary>The thinking view: every squad tagged with why it does what it does, and where it is going.</summary>
        public bool Thinking;

        // The lines from each squad to where it is going, in the thinking view: panel points, drawn by the layer's painter.
        private readonly VisualElement _lines;
        private readonly List<(Vector2 from, Vector2 to, bool us)> _segments = new List<(Vector2, Vector2, bool)>();

        public SquadTags(GameRoot root, VisualElement parent)
        {
            _root = root;
            _layer = new VisualElement { name = "squad-tags", pickingMode = PickingMode.Ignore };
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0; _layer.style.right = 0; _layer.style.top = 0; _layer.style.bottom = 0;
            parent.Add(_layer);
            _lines = new VisualElement { name = "think-lines", pickingMode = PickingMode.Ignore };
            _lines.style.position = Position.Absolute;
            _lines.style.left = 0; _lines.style.right = 0; _lines.style.top = 0; _lines.style.bottom = 0;
            _lines.generateVisualContent += DrawLines;
            _layer.Add(_lines);
            // (A tag made now and kept hidden: its text style is in the tree for GlyphPrimer at a match's start, before any
            // squad has a tag of its own.)
            var model = new Label { name = "squad-tag-model", pickingMode = PickingMode.Ignore };
            model.AddToClassList("squad-tag");
            model.style.display = DisplayStyle.None;
            _layer.Add(model);
        }

        private void DrawLines(MeshGenerationContext ctx)
        {
            if (!Thinking || _segments.Count == 0) return;
            var p = ctx.painter2D;
            p.lineWidth = 1.5f;
            foreach (var (from, to, us) in _segments)
            {
                p.strokeColor = us ? new Color(0.72f, 0.80f, 0.52f, 0.7f) : new Color(0.86f, 0.45f, 0.36f, 0.7f);
                p.BeginPath();
                p.MoveTo(from);
                p.LineTo(to);
                p.Stroke();
                // (Where it is going: a small ring.)
                p.BeginPath();
                p.Arc(to, 4f, 0f, 360f);
                p.Stroke();
            }
        }

        public Label Of(int squad) => _tags.TryGetValue(squad, out var l) ? l : null;

        /// <summary>What a squad is doing, in the player's words.</summary>
        public static string Doing(SimState st, Squad sq, IReadOnlyList<Man> live)
        {
            double pin = 0;
            for (int i = 0; i < live.Count; i++) pin += live[i].Pin;
            pin = live.Count > 0 ? pin / live.Count : 0;
            // On a post (the watchtower), or on its way up or down: MatchOptions.Vantage.
            if (st.Vantage && Vantage.Of(st, sq) is Post post)
            {
                bool up = false;
                for (int i = 0; i < live.Count; i++) up |= Vantage.Up(live[i]);
                if (sq.Leaving) return "COMING DOWN";
                if (!up) return "GOING UP THE " + post.Name;
                return pin >= Tune.PinStop ? "PINNED · ON THE " + post.Name : "ON THE " + post.Name;
            }
            if (sq.Order == Order.Fallback) return "FALLING BACK";
            if (pin >= Tune.PinStop) return "PINNED";
            if (!st.Senses) return sq.Order == Order.Hold ? "HOLDING" : sq.Order == Order.Bound ? "BOUNDING" : "ADVANCING";
            // Refuse: part of it, or all of it, turned to an enemy on its flank (PLAN §12.200).
            if (st.Refuse && sq.FlankMan >= 0) return "FACING ITS FLANK";
            bool held = sq.Order == Order.Hold && sq.Target >= 0 && sq.Target < st.Cover.Count
                        && Fieldcraft.LeverOf(st.Cover[sq.Target], sq.Side) == Lever.Hold;
            switch (sq.Task)
            {
                case SquadTask.Contact: return "CONTACT";
                case SquadTask.Firefight: return held ? "HOLDING · IN A FIREFIGHT" : "IN A FIREFIGHT";
                // (Closing, and half of it lying where it is because rounds are landing by it: it is not going
                // anywhere until they stop, and "CLOSING" alone over a squad lying still read as a squad that
                // would not do as it was told. Bearing, §12.41: a man gets up only for a move he can make.)
                case SquadTask.Close: return KeptDown(live) ? "CLOSING · UNDER FIRE" : "CLOSING";
                case SquadTask.Assault: return "GOING IN";
                case SquadTask.Withdraw: return "FALLING BACK";
                case SquadTask.Regroup: return "SPENT · HOLDING";
                // (Hearing: a man of it is looking round for what he heard.)
                default: return st.Hearing && sq.Looker >= 0 ? "HEARD SOMETHING"
                              : held || sq.Order == Order.Hold ? "HOLDING" : sq.Halted ? "WAITING" : "MOVING UP";
            }
        }

        /// <summary>Half of them or more are down and staying down for the fire (the simulation says why each man did not step: <see cref="Man.Idle"/>).</summary>
        private static bool KeptDown(IReadOnlyList<Man> live)
        {
            int down = 0;
            for (int i = 0; i < live.Count; i++)
                if (live[i].Idle == Idle.UnderFire || live[i].Idle == Idle.Pinned) down++;
            return live.Count > 0 && down * 2 >= live.Count;
        }

        public void Update()
        {
            var st = _root.Driver?.State;
            var cam = _root.CameraRig != null ? _root.CameraRig.Camera : null;
            if (st == null || cam == null || _layer.panel == null) return;
            float w = _layer.resolvedStyle.width, h = _layer.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0) return;
            var me = _root.PlayerSide;
            if (_eventsRead > st.Events.Count) { _eventsRead = 0; _contactAt.Clear(); _flankedAt.Clear(); _raisedAt.Clear(); foreach (var t in _tags.Values) t.RemoveFromHierarchy(); _tags.Clear(); _said.Clear(); }
            for (; _eventsRead < st.Events.Count; _eventsRead++)
            {
                var e = st.Events[_eventsRead];
                if (e.Kind == EventKind.Contact) _contactAt[e.Id] = e.Tick;
                else if (e.Kind == EventKind.Flanked) _flankedAt[e.Id] = e.Tick;
                else if (e.Kind == EventKind.SquadSpawned && e.Tick > 1) _raisedAt[e.Id] = e.Tick;
            }
            var mouse = Input.mousePosition;
            var pointer = Pointer ?? RuntimePanelUtils.ScreenToPanel(_layer.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            int selected = Selected();
            var eye = _root.CameraRig != null ? _root.CameraRig.Soldier : null;
            bool soldier = eye != null && eye.On;
            int eyeSquad = soldier && eye.Man >= 0 && eye.Man < st.Men.Count ? st.Men[eye.Man].Squad : -1;
            _segments.Clear();
            _lines.style.display = Thinking ? DisplayStyle.Flex : DisplayStyle.None;

            // Every squad's living men in one pass. (A roster a squad a frame was a list made and sorted
            // for every squad ever raised, the dead ones too.)
            while (_rosters.Count < st.Squads.Count) _rosters.Add(new List<Man>(Tune.SquadMax));
            for (int id = 0; id < st.Squads.Count; id++) _rosters[id].Clear();
            for (int i = 0; i < st.Men.Count; i++) if (st.Men[i].Alive) _rosters[st.Men[i].Squad].Add(st.Men[i]);

            for (int id = 0; id < st.Squads.Count; id++)
            {
                var sq = st.Squads[id];
                var live = _rosters[id];
                _tags.TryGetValue(id, out var tag);
                bool mine = sq.Side == me;
                bool seen = mine || Thinking;
                if (!seen) for (int i = 0; i < live.Count; i++) seen |= live[i].Seen;
                if (live.Count == 0 || !seen) { if (tag != null) tag.style.display = DisplayStyle.None; continue; }

                // Over the middle of the squad, above its tallest man; and is the pointer on any of them?
                float sx = 0, top = float.MaxValue;
                int inFront = 0;
                bool on = false, any = false;
                for (int i = 0; i < live.Count; i++)
                {
                    var (x, z) = _root.ArmyView.Where(_root.Driver, live[i].Id);
                    // (Up a post, he is that much higher.)
                    float y = (float)_root.Ground.HeightAt(x, z) + (float)live[i].High;
                    float tall = live[i].Posture == Posture.Prone ? 0.5f : live[i].Posture == Posture.Crouched ? 1.15f : 1.8f;
                    var vp = cam.WorldToViewportPoint(Coords.World(x, z, y + tall));
                    if (vp.z <= 0.5f) continue;
                    any = true;
                    var p = new Vector2(vp.x * w, (1 - vp.y) * h);
                    sx += p.x;
                    inFront++;
                    top = Mathf.Min(top, p.y);
                    var feet = cam.WorldToViewportPoint(Coords.World(x, z, y));
                    var mid = new Vector2(p.x, (p.y + (1 - feet.y) * h) * 0.5f);
                    if (Vector2.Distance(mid, pointer) < HoverRadius) on = true;
                }
                // (Walking a man, the pointer is his crosshair: the squads he aimed at hung their names over the man in his
                // sights, three of them stacked on the crosshair on Broken Arrow, 2026-12-12. There none is under the pointer.)
                if (soldier && eye.Controlling) on = false;
                // (Over the men in front of the lens only: over a man's shoulder some of a squad are behind it.)
                if (inFront > 0) sx /= inFront;
                bool contact = mine && _contactAt.TryGetValue(id, out int ct) && st.Tick - ct <= ContactTicks;
                bool arrived = mine && _raisedAt.TryGetValue(id, out int rt) && st.Tick - rt <= ArrivedTicks;
                bool flanked = _flankedAt.TryGetValue(id, out int ft) && st.Tick - ft <= ContactTicks;
                bool show = any && sx > -40 && sx < w + 40 && (on || contact || flanked || arrived || ShowAll || Thinking || (mine && id == selected));
                // Over a man's shoulder (PLAN §12.109): no tag on his own squad, which the HUD's row names, and on the others
                // only what is news (contact, a flank, a squad come in) or the one under the pointer: a label hanging in
                // the sky over every squad down the track is the battle view's, not this one's.
                if (soldier && (id == eyeSquad || !(on || contact || flanked || arrived || Thinking))) show = false;
                if (!show) { if (tag != null) tag.style.display = DisplayStyle.None; continue; }
                if (tag == null)
                {
                    tag = new Label { name = $"squad-tag-{id}", pickingMode = PickingMode.Ignore };
                    tag.AddToClassList("squad-tag");
                    tag.AddToClassList(sq.Side == Side.Us ? "us" : "vc");
                    // It follows its squad by a transform, not by its layout: moved by left and top, a tag
                    // over a squad on the march was the whole panel laid out again every frame.
                    tag.style.left = 0; tag.style.top = 0;
                    tag.usageHints = UsageHints.DynamicTransform;
                    _layer.Add(tag);
                    _tags[id] = tag;
                }
                int raised = 0;
                for (int i = 0; i < st.Men.Count; i++) if (st.Men[i].Squad == id) raised++;
                // (The mind's line carries what it weighed after a bar: shown for the squad under the pointer.)
                string why = Thinking ? Sim.Thinking.Why(st, sq) : "";
                int bar = why.IndexOf(" | ", System.StringComparison.Ordinal);
                if (bar >= 0) why = on || id == selected ? why.Substring(0, bar) + "\n" + why.Substring(bar + 3) : why.Substring(0, bar);
                string doing = Thinking ? Doing(st, sq, live) + "\n" + why : flanked ? "FLANKED" : !mine ? "" : contact ? "CONTACT" : Doing(st, sq, live);
                if (!_said.TryGetValue(id, out var said) || said.live != live.Count || said.raised != raised || said.doing != doing)
                {
                    string name = CardText.SquadName(sq);
                    tag.text = mine || Thinking ? $"{name} {live.Count}/{raised} · {doing}" : flanked ? $"{name} · {live.Count} · {doing}" : $"{name} · {live.Count}";
                    _said[id] = (live.Count, raised, doing);
                }
                tag.EnableInClassList("thinking", Thinking);
                if (Thinking)
                {
                    // From the squad's middle to where it is going: its cover's stopping place, or its anchor.
                    double mx = 0, mz = 0;
                    for (int i = 0; i < live.Count; i++) { var (lx, lz) = _root.ArmyView.Where(_root.Driver, live[i].Id); mx += lx / live.Count; mz += lz / live.Count; }
                    // (Mind: where it means to be, not its next bound.)
                    int goal = st.Mind ? sq.GoalCover : sq.Target;
                    var tc = goal >= 0 && goal < st.Cover.Count ? st.Cover[goal] : null;
                    double gx = tc != null ? Fieldcraft.StopX(tc, Combat.Advance(st, sq.Side)) : st.Mind && sq.GoalSince != Senses.Never ? sq.GoalX : sq.AnchorX,
                           gz = tc != null ? tc.Z : st.Mind && sq.GoalSince != Senses.Never ? sq.GoalZ : sq.AnchorZ;
                    var a = cam.WorldToViewportPoint(Coords.World(mx, mz, (float)_root.Ground.HeightAt(mx, mz) + 0.3f));
                    var b = cam.WorldToViewportPoint(Coords.World(gx, gz, (float)_root.Ground.HeightAt(gx, gz) + 0.3f));
                    if (a.z > 0.5f && b.z > 0.5f && System.Math.Abs(gx - mx) + System.Math.Abs(gz - mz) > 1.0)
                        _segments.Add((new Vector2(a.x * w, (1 - a.y) * h), new Vector2(b.x * w, (1 - b.y) * h), sq.Side == Side.Us));
                }
                tag.EnableInClassList("contact", contact || flanked);
                tag.style.display = DisplayStyle.Flex;
                tag.style.opacity = on || id == selected || contact || flanked ? 1f : 0.8f;
                float tw = tag.resolvedStyle.width;
                if (float.IsNaN(tw) || tw <= 0) tw = 180;
                tag.style.translate = new Translate(Mathf.Round(Mathf.Clamp(sx - tw * 0.5f, 40, w - tw - 12)), Mathf.Round(Mathf.Max(70, top - (Thinking ? 44 : 30))));
            }
            if (Thinking) _lines.MarkDirtyRepaint();
        }
    }
}
