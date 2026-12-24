using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// The plate over one position (PLAN §12.80, Day 4). Most of the time a small mark: whose it is (its colour), how
    /// full (a pip for each man's place in it, lit for the men in it), and HOLD or GO when the player has pulled its
    /// lever. "0/2 AUTO" hung over every position before; nothing is said of a lever nobody has pulled. With the pointer
    /// on it, it opens: what it is and whose, the player's men in it against its room, the way it faces, and the lever,
    /// a button for each setting: HOLD, GO, AUTO.
    /// </summary>
    public sealed class PositionPlate : VisualElement
    {
        /// <summary>Over a man's shoulder, how far off a position's plate is still shown (m).</summary>
        public const float SoldierReach = 45f;
        /// <summary>The most places drawn as pips; a position with more room says it in figures.</summary>
        public const int MaxPips = 8;

        public readonly int Cover;
        /// <summary>The lane it is in (the nearest), for "near the selected squad".</summary>
        public readonly int Lane;
        /// <summary>The mark: shown while it is not open.</summary>
        public readonly VisualElement Mark;
        /// <summary>The plate opened by the pointer.</summary>
        public readonly VisualElement Card;
        public readonly Label Title, Count, Warning;
        public readonly Button HoldButton, GoButton, AutoButton;
        /// <summary>The way the position faces, beside its count (MatchOptions.Flank, §12.76): red while the enemy is behind it.</summary>
        public Glyph Facing { get; private set; }
        public Lever Shown { get; private set; } = Lever.Auto;
        /// <summary>One of the positions an assault is for (SimState.Objectives).</summary>
        public bool Objective { get; internal set; }
        /// <summary>Whether the pointer is on it: on its mark, or on it while it is open.</summary>
        public bool Hovered { get; internal set; }
        /// <summary>Open: the pointer is on it, and it is the nearest the pointer is on.</summary>
        public bool Open { get; private set; }
        /// <summary>Where it stands in the panel (the point over the position its mark sits on), shown or not.</summary>
        public Vector2 Centre { get; internal set; }

        private readonly VisualElement _flag;
        private readonly VisualElement[] _slots = new VisualElement[MaxPips];
        private readonly Label _markCount, _markLever;
        private readonly Glyph _markTurned;
        private int _mine = -1, _theirs = -1, _capacity = -1;
        private Side? _owner;
        private bool _ownerSet, _turned, _enemyHeld;
        private string _warning = "";

        public PositionPlate(Cover c, int lane, string kind, System.Action<int, Lever> pull)
        {
            Cover = c.Id;
            Lane = lane;
            name = $"plate-{c.Id}";
            AddToClassList("plate");
            pickingMode = PickingMode.Ignore;
            // A point, placed by a transform (it moves whenever the camera does, and a plate moved by left and top is the
            // whole panel laid out again); the mark and the card hang from it, centred over it.
            style.left = 0; style.top = 0;
            usageHints = UsageHints.DynamicTransform;

            Mark = new VisualElement { name = "plate-mark", pickingMode = PickingMode.Ignore };
            Mark.AddToClassList("plate-mark");
            _flag = new VisualElement { pickingMode = PickingMode.Ignore }; _flag.AddToClassList("plate-flag");
            Mark.Add(_flag);
            var slots = new VisualElement { pickingMode = PickingMode.Ignore }; slots.AddToClassList("plate-slots");
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = new VisualElement { pickingMode = PickingMode.Ignore };
                s.AddToClassList("plate-slot");
                s.style.display = DisplayStyle.None;
                slots.Add(s);
                _slots[i] = s;
            }
            Mark.Add(slots);
            _markCount = new Label("") { pickingMode = PickingMode.Ignore }; _markCount.AddToClassList("plate-mark-count");
            _markCount.style.display = DisplayStyle.None;
            Mark.Add(_markCount);
            _markTurned = new Glyph(Glyph.Shape.None, "plate-mark-turned");
            _markTurned.style.display = DisplayStyle.None;
            Mark.Add(_markTurned);
            _markLever = new Label("") { pickingMode = PickingMode.Ignore }; _markLever.AddToClassList("plate-mark-lever");
            _markLever.style.display = DisplayStyle.None;
            Mark.Add(_markLever);
            Add(Mark);

            Card = new VisualElement { name = "plate-card" };
            Card.AddToClassList("plate-card");
            var head = new VisualElement { pickingMode = PickingMode.Ignore }; head.AddToClassList("plate-head");
            Title = new Label(kind) { pickingMode = PickingMode.Ignore }; Title.AddToClassList("plate-title");
            Facing = new Glyph(Glyph.Shape.None, "plate-facing");
            head.Add(Title); head.Add(Facing);
            Card.Add(head);
            Count = new Label("0/0") { pickingMode = PickingMode.Ignore }; Count.AddToClassList("plate-count");
            Card.Add(Count);
            Warning = new Label("") { pickingMode = PickingMode.Ignore }; Warning.AddToClassList("plate-warning");
            Warning.style.display = DisplayStyle.None;
            Card.Add(Warning);
            var levers = new VisualElement { pickingMode = PickingMode.Ignore }; levers.AddToClassList("plate-levers");
            HoldButton = LeverButton(levers, "HOLD", Lever.Hold, pull);
            GoButton = LeverButton(levers, "GO", Lever.Go, pull);
            AutoButton = LeverButton(levers, "AUTO", Lever.Auto, pull);
            AutoButton.AddToClassList("on");
            Card.Add(levers);
            // Right click on it gives it back to the squads' own judgement, as AUTO does.
            Card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 1) return;
                pull(Cover, Lever.Auto);
                e.StopPropagation();
            });
            Card.style.display = DisplayStyle.None;
            Add(Card);
        }

        private Button LeverButton(VisualElement parent, string text, Lever lever, System.Action<int, Lever> pull)
        {
            var b = new Button(() => pull(Cover, lever)) { name = $"lever-{Cover}-{text.ToLowerInvariant()}", text = text, focusable = false };
            b.AddToClassList("plate-lever");
            b.AddToClassList(text.ToLowerInvariant());
            parent.Add(b);
            return b;
        }

        public void SetFacing(Glyph.Shape arrow, bool turned)
        {
            Facing.Kind = arrow;
            Facing.style.display = arrow == Glyph.Shape.None ? DisplayStyle.None : DisplayStyle.Flex;
            if (turned != _turned)
            {
                _turned = turned;
                Facing.EnableInClassList("turned", turned); Facing.MarkDirtyRepaint();
                _markTurned.Kind = turned ? arrow : Glyph.Shape.None;
                _markTurned.style.display = turned ? DisplayStyle.Flex : DisplayStyle.None;
            }
            else if (turned && _markTurned.Kind != arrow) _markTurned.Kind = arrow;
        }

        /// <summary>What it shows: whose it is, the player's men and the enemy's seen in it, its room, his lever on it.</summary>
        public void Set(Side? owner, Side me, int mine, int theirs, int capacity, Lever lever, bool enemyHeld, string warning)
        {
            if (!_ownerSet || owner != _owner)
            {
                _ownerSet = true; _owner = owner;
                _flag.EnableInClassList("us", owner == Side.Us);
                _flag.EnableInClassList("vc", owner == Side.Vc);
                Title.EnableInClassList("us", owner == Side.Us);
                Title.EnableInClassList("vc", owner == Side.Vc);
            }
            // (Written when it changes: every frame, it was a string a plate a frame for the collector.)
            if (mine != _mine || theirs != _theirs || capacity != _capacity)
            {
                _mine = mine; _theirs = theirs; _capacity = capacity;
                Count.text = $"{mine}/{capacity} MEN IN IT";
                bool pips = capacity <= MaxPips;
                for (int i = 0; i < _slots.Length; i++)
                {
                    _slots[i].style.display = pips && i < capacity ? DisplayStyle.Flex : DisplayStyle.None;
                    // His men first, in his colour; then the enemy's he can see, in theirs.
                    _slots[i].EnableInClassList(me == Side.Us ? "us" : "vc", i < mine);
                    _slots[i].EnableInClassList(me == Side.Us ? "vc" : "us", i >= mine && i < mine + theirs);
                }
                _markCount.style.display = pips ? DisplayStyle.None : DisplayStyle.Flex;
                if (!pips) _markCount.text = $"{mine}/{capacity}";
            }
            if (lever != Shown)
            {
                Shown = lever;
                _markLever.text = lever == Lever.Hold ? "HOLD" : lever == Lever.Go ? "GO" : "";
                _markLever.style.display = lever == Lever.Auto ? DisplayStyle.None : DisplayStyle.Flex;
                _markLever.EnableInClassList("hold", lever == Lever.Hold);
                _markLever.EnableInClassList("go", lever == Lever.Go);
                HoldButton.EnableInClassList("on", lever == Lever.Hold);
                GoButton.EnableInClassList("on", lever == Lever.Go);
                AutoButton.EnableInClassList("on", lever == Lever.Auto);
            }
            // The enemy's position shows whose it is; the lever on it is for when it is the player's.
            if (enemyHeld != _enemyHeld) { _enemyHeld = enemyHeld; Card.EnableInClassList("theirs", enemyHeld); }
            if (!ReferenceEquals(warning, _warning))
            {
                _warning = warning;
                Warning.text = warning;
                Warning.style.display = warning.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>Open it (the card), or close it to its mark.</summary>
        internal void SetOpen(bool open)
        {
            if (open == Open) return;
            Open = open;
            Card.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            Mark.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            EnableInClassList("open", open);
            // (Over every other plate.)
            if (open) BringToFront();
        }

        /// <summary>Put it at a point of the panel: the point its mark and card hang from.</summary>
        internal void MoveTo(float x, float y) => style.translate = new Translate(Mathf.Round(x), Mathf.Round(y));
    }

    /// <summary>
    /// Warfare 1944's lever, on every strongpoint: any piece of cover, built (a wall, the bunker, a trench) or natural (a
    /// crater, a bank). A plate floats over each (<see cref="Fieldcraft"/>), placed from the world every frame.
    ///
    ///   HOLD   squads that reach it stay in it, and the next squad up the lane makes for it
    ///   GO     the squad in it goes over the top, and squads behind pass through
    ///   AUTO   the squad's own judgement, which is where every position starts
    ///
    /// Only some are shown (PLAN §12.80, Day 4: "shown only near the pointer, near the selected squad, or on a position
    /// whose lever is pulled"; and the line an assault is for, always): as a small mark, which opens into the whole plate
    /// when the pointer is on it. Every pull is a simulation command, applied at the next tick and written to the
    /// match's log, so a replay pulls the same levers.
    /// </summary>
    public sealed class PositionPlates
    {
        public readonly List<PositionPlate> Plates = new List<PositionPlate>();
        /// <summary>Every lever pulled, for UIAudit.</summary>
        public readonly List<string> Log = new List<string>();
        /// <summary>Raised when a lever is pulled, with what it was set to.</summary>
        public event System.Action<Lever> Pulled;

        private readonly GameRoot _root;
        private readonly VisualElement _layer;
        /// <summary>Metres above the ground the mark floats.</summary>
        public const float Height = 2.7f;
        /// <summary>
        /// Panel pixels: within NearRadius of the pointer a position shows its mark; within OpenRadius of its mark, it
        /// opens (and stays open while the pointer is on the open plate). Metres: a position this near the selected squad
        /// along its lane shows its mark.
        /// </summary>
        public const float NearRadius = 190f, OpenRadius = 30f, NearSquad = 26f;
        /// <summary>Where the pointer is, in the panel. Null: the mouse. UIAudit sets it.</summary>
        public Vector2? Pointer;
        /// <summary>The selected squad, or -1.</summary>
        public System.Func<int> Selected = () => -1;
        /// <summary>The open plate, or null.</summary>
        public PositionPlate OpenPlate { get; private set; }
        private int[] _mine = new int[0], _theirs = new int[0];

        public PositionPlates(GameRoot root, VisualElement parent)
        {
            _root = root;
            _layer = new VisualElement { name = "plates", pickingMode = PickingMode.Ignore };
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0; _layer.style.right = 0; _layer.style.top = 0; _layer.style.bottom = 0;
            parent.Add(_layer);
            var st = root.Driver?.State;
            if (st == null || !st.Fieldcraft) return;
            foreach (var c in st.Cover) Add(c, st);
        }

        /// <summary>A position's plate made (again, if what it is has changed: a hole dug out to a trench, Digging).</summary>
        private void Add(Cover c, SimState st)
        {
            {
                if (!Fieldcraft.IsPosition(c)) return;
                int lane = 0;
                for (int k = 1; k < st.Lanes.Length; k++) if (System.Math.Abs(c.Z - st.Lanes[k]) < System.Math.Abs(c.Z - st.Lanes[lane])) lane = k;
                var p = new PositionPlate(c, lane, KindName(c.Kind), Pull);
                // An assault's ground: the positions it is for wear a gold edge, and are always shown.
                p.Objective = System.Array.IndexOf(st.Objectives, c.Id) >= 0;
                if (p.Objective) p.AddToClassList("objective");
                _layer.Add(p);
                Plates.Add(p);
            }
            _plated[c.Id] = c.Kind;
        }

        private readonly Dictionary<int, CoverKind> _plated = new Dictionary<int, CoverKind>();
        private int _built;

        /// <summary>What a position is, in a word: TRENCH, SANDBAGS, BUNKER, CRATER, BANK.</summary>
        public static string KindName(CoverKind k) => k switch
        {
            CoverKind.Trench => "TRENCH", CoverKind.Sandbag => "SANDBAGS", CoverKind.Bunker => "BUNKER",
            CoverKind.Crater => "CRATER", _ => "BANK",
        };

        /// <summary>Set the player's lever on a position.</summary>
        public void Pull(int cover, Lever lever)
        {
            _root.Driver.Match.Issue(Command.SetLever(_root.PlayerSide, cover, lever));
            Log.Add($"lever {cover}: {lever}");
            Pulled?.Invoke(lever);
        }

        /// <summary>The plate under a panel point, or the nearest one within reach of it; null if none.</summary>
        public PositionPlate Near(Vector2 panel, float reach = 120f)
        {
            if (OpenPlate != null) return OpenPlate;
            PositionPlate best = null;
            float bestD = reach;
            foreach (var p in Plates)
            {
                if (p.style.display == DisplayStyle.None) continue;
                float d = Vector2.Distance(p.Centre, panel);
                if (d < bestD) { best = p; bestD = d; }
            }
            return best;
        }

        public PositionPlate Of(int cover) => Plates.Find(p => p.Cover == cover);

        public void Update()
        {
            var st = _root.Driver?.State;
            var cam = _root.CameraRig != null ? _root.CameraRig.Camera : null;
            if (st == null || cam == null || _layer.panel == null) return;
            // (Works finished in the battle: their plates say what they are now.)
            int dug = st.Dug[0] + st.Dug[1];
            if (st.Fieldcraft && dug != _built)
            {
                _built = dug;
                foreach (var c in st.Cover)
                {
                    if (_plated.TryGetValue(c.Id, out var kind) && kind == c.Kind) continue;
                    var old = Of(c.Id);
                    if (old != null) { if (OpenPlate == old) OpenPlate = null; old.RemoveFromHierarchy(); Plates.Remove(old); }
                    Add(c, st);
                }
            }
            var me = _root.PlayerSide;
            var mouse = Input.mousePosition;
            var pointer = Pointer ?? RuntimePanelUtils.ScreenToPanel(_layer.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            int selected = Selected();
            var sq = selected >= 0 && selected < st.Squads.Count && st.Squads[selected].Side == me ? st.Squads[selected] : null;
            // Who is in each position, in one pass over the men.
            if (_mine.Length < st.Cover.Count) { _mine = new int[st.Cover.Count]; _theirs = new int[st.Cover.Count]; }
            System.Array.Clear(_mine, 0, _mine.Length); System.Array.Clear(_theirs, 0, _theirs.Length);
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Cover < 0 || m.Cover >= st.Cover.Count) continue;
                if (m.Side == me) _mine[m.Cover]++; else if (m.Seen) _theirs[m.Cover]++;
            }
            // From the viewport, not from screen pixels: the panel is scaled, and a capture's lens draws to its own texture.
            float w = _layer.resolvedStyle.width, h = _layer.resolvedStyle.height;
            PositionPlate open = null;
            float openD = float.MaxValue;
            foreach (var p in Plates)
            {
                var c = st.Cover[p.Cover];
                // What it says, shown or not (each part written only when it changes): a lever pulled on a position off
                // the screen is on its plate when it comes back.
                var lever = Fieldcraft.LeverOf(c, me);
                int mine = _mine[c.Id], theirs = _theirs[c.Id];
                var owner = c.Owner ?? (mine > 0 ? me : theirs > 0 ? Combat.Other(me) : (Side?)null);
                // Flank: a position held is turned while the enemy is behind its lane.
                bool turned = st.Flank && owner.HasValue && st.Outflanked[(int)owner.Value * Tune.MaxLanes + p.Lane] != Senses.Never;
                string warning = turned ? "TURNED: THE ENEMY IS BEHIND IT"
                               : c.Wrecked ? "WRECKED: A BOMB CRATER NOW"
                               : c.Breached > 0 ? "BREACHED"
                               : c.RangedIn >= 1 && c.HeldBy == me ? "RANGED IN: MOVE, OR THE NEXT ROUNDS LAND ON IT" : "";
                p.Set(owner, me, mine, theirs, c.Capacity, lever, owner.HasValue && owner != me && mine == 0, warning);

                var world = Coords.World(c.X, c.Z, (float)_root.Ground.HeightAt(c.X, c.Z) + Height);
                var vp = cam.WorldToViewportPoint(world);
                bool seen = vp.z > 0.5f && vp.x > -0.05f && vp.x < 1.05f && vp.y > 0.05f && vp.y < 1.0f;
                if (!seen || float.IsNaN(w) || w <= 0) { Hide(p); continue; }
                p.Centre = new Vector2(vp.x * w, (1 - vp.y) * h);
                float d = Vector2.Distance(p.Centre, pointer);
                // On it: on its mark, or (open) anywhere on the plate it has opened into, and a little round it.
                // (Walking a man, the pointer is his crosshair, in the middle of the picture: a position under it opened its card
                // over what he aimed at (the firebase, 2026-12-11). There nothing opens under the pointer.)
                bool on = !_root.CameraRig.Soldier.Controlling && (d < OpenRadius || p.Open && Inside(p.Card.worldBound, pointer, 10f));
                p.Hovered = on;
                bool nearSquad = sq != null && (c.Id == sq.Target || c.Id == sq.GoalCover
                                 || p.Lane == sq.Lane && System.Math.Abs(c.X - sq.AnchorX) < NearSquad);
                bool shown = on || lever != Lever.Auto || d < NearRadius || nearSquad || p.Objective;
                // Over a man's shoulder (PLAN §12.109) the track runs to the horizon and every position down it is a plate
                // stacked in the sky: there only those within reach of him, or the one under the pointer.
                if (shown && !on && _root.CameraRig.Soldier.On && (world - cam.transform.position).sqrMagnitude > PositionPlate.SoldierReach * PositionPlate.SoldierReach) shown = false;
                if (!shown) { Hide(p); continue; }
                if (p.style.display != DisplayStyle.Flex) p.style.display = DisplayStyle.Flex;
                if (on && d < openD) { open = p; openD = d; }

                // The way it faces: toward its holder's enemy, as the picture has it.
                if (st.Flank && owner.HasValue)
                {
                    double ahead = Combat.Advance(st, owner.Value);
                    float gy = (float)_root.Ground.HeightAt(c.X, c.Z);
                    var a = cam.WorldToViewportPoint(Coords.World(c.X, c.Z, gy));
                    var b = cam.WorldToViewportPoint(Coords.World(c.X + ahead * 5, c.Z, gy));
                    p.SetFacing(b.x >= a.x ? Glyph.Shape.Right : Glyph.Shape.Left, turned);
                }
                else p.SetFacing(Glyph.Shape.None, false);
                p.MoveTo(p.Centre.x, p.Centre.y);
                float alpha = p.Hovered || p.Objective || lever != Lever.Auto ? 1f : 0.86f;
                if (p.style.opacity != alpha) p.style.opacity = alpha;
            }
            foreach (var p in Plates) p.SetOpen(p == open);
            OpenPlate = open;
        }

        private static bool Inside(Rect r, Vector2 p, float margin)
            => !float.IsNaN(r.width) && p.x >= r.xMin - margin && p.x <= r.xMax + margin && p.y >= r.yMin - margin && p.y <= r.yMax + margin;

        private static void Hide(PositionPlate p)
        {
            p.Hovered = false;
            if (p.style.display != DisplayStyle.None) p.style.display = DisplayStyle.None;
        }
    }
}
