using System;
using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// Building in a battle, the player's end of it (Sim.Building, PLAN §12.181; the owner, 2026-12-25: "make a NICE UI that
    /// previews the build and where you can cant build, then the soldiers build it fast").
    ///
    ///   open      U, or the BUILD card: the menu of what can be built (UI.BuildPanel). 1 to 5 choose one, or a click
    ///   in hand   every lane's ground is marked: clear where it can go, hatched red where it cannot. Under the pointer the
    ///             thing itself, see-through, at the place it would really take: green if it can be built, amber if it could
    ///             but for want of points or a squad, red if it cannot, and the tag says why
    ///   placed    a click, and a squad is sent. Its outline stays on the ground until the work is done. The thing stays in
    ///             hand for the next; right click or Escape puts it away
    ///   a finger  a tap shows it there, a second tap on it (or BUILD HERE) builds it; a drag pans
    ///
    /// What is shown is asked of the simulation (Building.Place), which decides again when the order reaches it.
    /// </summary>
    public sealed class BuildMode : MonoBehaviour
    {
        public GameRoot Root;
        public Deployer Deployer;
        /// <summary>The squad the player has selected, asked first (-1 none).</summary>
        public Func<int> Asked = () => -1;

        /// <summary>Is the menu up? And what is in hand (None: nothing yet).</summary>
        public bool Open { get; private set; }
        public WorkKind Kind { get; private set; }
        public bool InHand => Open && Kind != WorkKind.None;
        /// <summary>The frame it was last put away, so the same Escape or click is not read twice.</summary>
        public int ClosedFrame { get; private set; } = -1;

        /// <summary>Where it would go now, who would go, and how far they are. Good while HasSite.</summary>
        public BuildSite Site { get; private set; }
        public bool HasSite { get; private set; }
        public int Crew { get; private set; } = -1;
        public double Away { get; private set; }
        public bool Poor { get; private set; }
        /// <summary>Could it be built this moment?</summary>
        public bool Ready => HasSite && Site.Why == null && Crew >= 0 && !Poor;
        /// <summary>A finger has set it down, and it waits for the second tap.</summary>
        public bool Waiting => _pinned && HasSite;

        /// <summary>Raised when something is ordered built.</summary>
        public event Action<BuildSite> Ordered;

        private SimState State => Root != null && Root.Driver != null ? Root.Driver.State : null;
        public WorkKind[] Kinds => Building.For(Root.PlayerSide);
        public bool Allowed => State != null && State.Works && State.Mind && !State.Over && Root.CameraRig != null && !Root.CameraRig.Soldier.Controlling;

        public void Toggle() { if (Open) Close(); else Begin(); }

        public bool Begin()
        {
            if (!Allowed) return false;
            Deployer.Disarm();
            Open = true; Kind = WorkKind.None; HasSite = false; _pinned = false;
            return true;
        }

        public void Close()
        {
            if (Open) ClosedFrame = Time.frameCount;
            Open = false; Kind = WorkKind.None; HasSite = false; _pinned = false;
        }

        /// <summary>Take this in hand (again: put it back, the menu left up).</summary>
        public void Choose(WorkKind kind)
        {
            if (!Open && !Begin()) return;
            Kind = kind == Kind ? WorkKind.None : kind;
            HasSite = false; _pinned = false; _cell = 0; _round = 0; _placedAt = null;
        }

        private bool _pinned, _fingerDown, _fingerMoved;
        private int _laneBy = -1;
        private Vector2 _laneByAt;

        private void Update()
        {
            if (Root == null || State == null) return;
            if (Open && !Allowed) Close();
            if (CaptureSettings.Active != null || Root.Paused || !Deployer.enabled) return;
            if (Controls.Down(Controls.Act.BuildMenu)) Toggle();
            if (!Open) return;
            if (Deployer.Armed != null) { Close(); return; }
            if (!Controls.Rebinding.HasValue)
                for (int i = 0; i < Kinds.Length; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Choose(Kinds[i]);
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape) && UI.Hud.EscapeTakenFrame != Time.frameCount)
            {
                // (Out of the hand first, then the menu.)
                if (Kind != WorkKind.None) { Kind = WorkKind.None; HasSite = false; _pinned = false; ClosedFrame = Time.frameCount; }
                else Close();
                return;
            }
            if (Kind == WorkKind.None) return;
            if (Controls.Down(Controls.Act.LaneUp) || Controls.Down(Controls.Act.LaneDown))
            {
                int now = _laneBy >= 0 ? _laneBy : HasSite ? Site.Lane : 0;
                _laneBy = Mathf.Clamp(now + (Controls.Down(Controls.Act.LaneUp) ? 1 : -1), 0, Coords.Lanes.Length - 1);
                _laneByAt = Input.mousePosition;
            }
            if (Root.CameraRig.Finger) Finger();
            else
            {
                if (Deployer.HudHasPointer()) { HasSite = false; return; }
                Aim(Input.mousePosition);
                if (Input.GetMouseButtonDown(0)) Place();
            }
        }

        /// <summary>A finger: a tap sets it down to be looked at, a second one on it builds it; a finger that moves pans.</summary>
        private void Finger()
        {
            if (Input.GetMouseButtonDown(0)) { _fingerDown = !Deployer.HudHasPointer(); _fingerMoved = false; }
            if (_fingerDown && Root.CameraRig.BrowserDragging) _fingerMoved = true;
            if (_fingerDown && Input.GetMouseButtonUp(0))
            {
                _fingerDown = false;
                if (_fingerMoved || Deployer.HudHasPointer()) return;
                var was = Site; bool had = Waiting;
                Aim(Input.mousePosition);
                if (had && HasSite && Site.Lane == was.Lane && Math.Abs(_pointX - was.X) <= Math.Max(1.5, was.Length * 0.5)) { Site = was; Place(); }
                else _pinned = HasSite;
            }
            else if (Waiting) At(Site.Lane, Site.X);
        }

        private double _pointX;
        /// <summary>Where the pointer was when something was ordered: nothing is held out again until it has moved off. (Left
        /// up, it stood red over the work just begun, "being built already", and read as a refusal.)</summary>
        private Vector2? _placedAt;

        public void Aim(Vector2 screen)
        {
            if (_placedAt.HasValue)
            {
                if ((screen - _placedAt.Value).sqrMagnitude < Screen.height * 0.03f * Screen.height * 0.03f) { HasSite = false; return; }
                _placedAt = null;
            }
            if (!Deployer.Point(screen, _laneBy, out int lane, out double x)) { HasSite = false; return; }
            if (_laneBy >= 0 && (screen - _laneByAt).sqrMagnitude > Deployer.ChoiceHolds * Deployer.ChoiceHolds) _laneBy = -1;
            // (In open ground it goes by half metres: it does not creep under the pointer.)
            _pointX = x;
            At(lane, Math.Round(x * 2) * 0.5);
        }

        /// <summary>Hold what is in hand over this place: for the pointer, a capture and the tests.</summary>
        public void At(int lane, double x)
        {
            var st = State;
            Site = Building.Place(st, Root.PlayerSide, Kind, lane, x);
            if (Site.Why == null && Towers.Is(Kind)) { var s = Site; s.Why = TowersView.InTheWay(Root, s.X, s.Z); Site = s; }
            HasSite = true;
            double away = 0;
            Crew = Site.Why == null ? Building.Crew(st, Root.PlayerSide, Site, Asked(), out away) : -1;
            Away = away;
            Poor = st.Cp[(int)Root.PlayerSide] < Building.Cost(Site);
        }

        /// <summary>Order it built where it is held. False if it cannot be.</summary>
        public bool Place()
        {
            if (!InHand || !Ready) return false;
            Root.Driver.Match.Issue(Command.Build(Root.PlayerSide, Kind, Site.Lane, Site.X, Asked()));
            Ordered?.Invoke(Site);
            _pinned = false; HasSite = false; _cell = 0;
            if (!Root.CameraRig.Finger) _placedAt = Input.mousePosition;
            return true;
        }

        // --- what is drawn ---------------------------------------------------------------------

        private static readonly Color Good = new Color(0.52f, 1f, 0.42f), Wait = new Color(1f, 0.74f, 0.24f), Bad = new Color(1f, 0.27f, 0.16f), Under = new Color(0.95f, 0.86f, 0.55f);
        private static readonly int ColorId = Shader.PropertyToID("_Color"), ShapeId = Shader.PropertyToID("_Shape"), FocusId = Shader.PropertyToID("_Focus"), SizeId = Shader.PropertyToID("_Size");

        private Ghost _hand;
        private readonly Dictionary<DigWork, Ghost> _ordered = new Dictionary<DigWork, Ghost>();
        private readonly List<DigWork> _gone = new List<DigWork>();
        private Material _model, _foot, _lanes;
        private MeshRenderer[] _ribbons;
        private Color32[][] _marks;
        private Ground _ground;
        private int _cell, _round;
        private float _shown;
        /// <summary>For the tests: the lanes' ground is marked now.</summary>
        public bool Marked => _shown > 0.5f;

        /// <summary>A see-through model of one thing at one place.</summary>
        private sealed class Ghost
        {
            public GameObject At;
            public BuildSite Site;
            public readonly List<Renderer> Parts = new List<Renderer>();
            public readonly List<Mesh> Made = new List<Mesh>();
            public Material Model, Foot;
            public void Paint(Color c, float a)
            {
                Model.SetColor(ColorId, new Color(c.r, c.g, c.b, a)); Foot.SetColor(ColorId, new Color(c.r, c.g, c.b, a));
            }
            public void Free()
            {
                if (At != null) Destroy(At);
                foreach (var m in Made) if (m != null) Destroy(m);
                if (Model != null) Destroy(Model);
                if (Foot != null) Destroy(Foot);
            }
        }

        private bool Materials()
        {
            if (_model != null) return true;
            var shader = Resources.Load<Shader>("Build/Ghost");
            if (shader == null) return false;
            _model = new Material(shader) { name = "Ghost" };
            _foot = new Material(shader) { name = "Ghost footprint" }; _foot.SetFloat(ShapeId, 2);
            _lanes = new Material(shader) { name = "Ghost lanes" }; _lanes.SetFloat(ShapeId, 1); _lanes.SetFloat("_Occluded", 0.1f);
            return true;
        }

        private Ghost Raise(in BuildSite at)
        {
            var g = new Ghost { Site = at, At = new GameObject($"ghost {at.Kind}"), Model = new Material(_model), Foot = new Material(_foot) };
            g.At.transform.SetParent(transform, false);
            var st = State;
            if (Belts.Is(at.Kind))
                Root.Belts.Model(new Belt { Id = st.Belts.Count, Kind = at.Kind, Side = Root.PlayerSide, Lane = at.Lane, X = at.X, Z = at.Z }, g.At, g.Parts, g.Parts, g.Made, earth: false);
            else if (Towers.Is(at.Kind)) TowersView.Model(Root, at.X, at.Z, g.At, g.Parts);
            else
                Model(Root, at, at.Cover >= 0 ? at.Cover : st.Cover.Count, g.At, 1f).ForEach(g.Parts.Add);
            foreach (var r in g.Parts)
            {
                if (r == null) continue;
                var all = r.sharedMaterials;
                for (int i = 0; i < all.Length; i++) all[i] = g.Model;
                r.sharedMaterials = all;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            // The ground it takes.
            bool belt = Belts.Is(at.Kind);
            float half = (float)at.Length * 0.5f + (belt ? 0.15f : 0.1f);
            float near = belt ? (float)Tune.BeltHalf : 1.5f, far = belt ? (float)Tune.BeltHalf : 1.9f;
            if (Towers.Is(at.Kind)) { near = 0.4f; far = 2.7f; }
            g.Foot.SetVector(SizeId, new Vector4(half * 2, near + far, 0, 0));
            var mesh = Patch(Root.Ground, at.X - half, at.X + half, at.Z - far, at.Z + near);
            g.Made.Add(mesh);
            var go = new GameObject("ground"); go.transform.SetParent(g.At.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Plain(go.AddComponent<MeshRenderer>(), g.Foot);
            return g;
        }

        private static void Plain(MeshRenderer r, Material m)
        {
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>The walls and roof of a position as it will stand (CoverView's own), up to a part of their height, under `at`.</summary>
        public static List<Renderer> Model(GameRoot root, in BuildSite site, int id, GameObject at, float part, bool earth = false)
        {
            var real = root.CoverView;
            var view = at.GetComponent<CoverView>();
            if (view == null) view = at.AddComponent<CoverView>();
            view.enabled = false;
            view.SandbagMaterial = real.SandbagMaterial; view.TimberMaterial = real.TimberMaterial; view.Earth = earth ? real.Earth : null;
            view.Bags = real.Bags; view.Structures = real.Structures; view.LandingZone = real.LandingZone;
            // (Its walls first; a roof goes on when they are up.)
            var kind = site.Kind == WorkKind.Bunker && part < 0.75f ? CoverKind.Sandbag : Works.KindOf(site.Kind);
            view.Build(new[] { new Cover { Id = id, Kind = kind, X = site.X, Z = site.Z, Length = site.Length } }, root.Ground);
            float tall = site.Kind == WorkKind.Bunker ? Mathf.Clamp01(part / 0.75f) : part;
            if (tall < 0.999f)
                foreach (var r in view.Built) if (r.name != Footing.Name) { var s = r.transform.localScale; s.y *= Mathf.Max(0.12f, tall); r.transform.localScale = s; }
            return view.Built;
        }

        /// <summary>A piece of the ground itself between these, a hand's breadth up.</summary>
        private static Mesh Patch(Ground g, double x0, double x1, double z0, double z1)
        {
            int cols = Mathf.Max(2, Mathf.CeilToInt((float)(x1 - x0) / 0.5f)), rows = Mathf.Max(2, Mathf.CeilToInt((float)(z1 - z0) / 0.5f));
            var verts = new Vector3[(cols + 1) * (rows + 1)]; var uv = new Vector2[verts.Length]; var normals = new Vector3[verts.Length];
            var tris = new int[cols * rows * 6];
            for (int i = 0, t = 0; i <= cols; i++)
                for (int j = 0; j <= rows; j++)
                {
                    int a = i * (rows + 1) + j;
                    double x = x0 + (x1 - x0) * i / cols, z = z0 + (z1 - z0) * j / rows;
                    verts[a] = Coords.World(x, z, (float)g.SurfaceAt(x, z) + 0.08f);
                    uv[a] = new Vector2(i / (float)cols, j / (float)rows); normals[a] = Vector3.up;
                    if (i == cols || j == rows) continue;
                    int b = a + rows + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1; tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            // (Facing up, whichever way the simulation's z runs in the world.)
            if (Vector3.Cross(verts[rows + 1] - verts[0], verts[1] - verts[0]).y < 0)
                for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            var m = new Mesh { name = "build footprint", vertices = verts, uv = uv, normals = normals, triangles = tris };
            m.RecalculateBounds();
            return m;
        }

        private void LateUpdate()
        {
            var st = State;
            if (st == null || Root.Ground == null || !st.Works) { Drop(); return; }
            if (!InHand && _shown <= 0f && st.Digs.Count == 0 && _ordered.Count == 0) { Unhand(); return; }
            if (!Materials()) return;
            if (!ReferenceEquals(_ground, Root.Ground)) { Drop(); _ground = Root.Ground; }

            // In hand.
            if (InHand && HasSite)
            {
                if (_hand != null && !Same(_hand.Site, Site)) Unhand();
                _hand ??= Raise(Site);
                float beat = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 4f);
                _hand.Paint(Site.Why != null ? Bad : Ready ? Good : Wait, beat);
            }
            else Unhand();

            // Ordered, and not done.
            for (int i = 0; i < st.Digs.Count; i++)
            {
                var d = st.Digs[i];
                if (d.Side != Root.PlayerSide || _ordered.ContainsKey(d)) continue;
                _ordered[d] = Raise(new BuildSite { Kind = d.Kind, Lane = d.Lane, Cover = d.Cover, X = d.X, Z = d.Z, Length = d.Length });
            }
            _gone.Clear();
            foreach (var kv in _ordered)
            {
                if (!st.Digs.Contains(kv.Key)) { _gone.Add(kv.Key); continue; }
                kv.Value.Paint(kv.Key.At || st.Squads[kv.Key.Squad].Job == kv.Key ? Under : Wait, 0.5f);
            }
            foreach (var d in _gone) { _ordered[d].Free(); _ordered.Remove(d); }

            Mark(st);
        }

        private static bool Same(in BuildSite a, in BuildSite b)
            => a.Kind == b.Kind && a.Lane == b.Lane && a.Cover == b.Cover && a.X == b.X && a.Length == b.Length;

        /// <summary>Metres of a lane asked about a frame: the three of them in about a quarter of a second.</summary>
        private const int CellsAFrame = 32;

        /// <summary>The lanes' ground: where it can go, and where it cannot.</summary>
        private void Mark(SimState st)
        {
            _shown = Mathf.MoveTowards(_shown, InHand ? 1f : 0f, (CaptureSettings.Active != null ? 1f : Time.unscaledDeltaTime * 5f));
            if (_ribbons == null)
            {
                if (!InHand) return;
                _ribbons = new MeshRenderer[Coords.Lanes.Length]; _marks = new Color32[Coords.Lanes.Length][];
                for (int l = 0; l < _ribbons.Length; l++)
                {
                    var mesh = LaneMarks.Ribbon(_ground, Coords.Lanes[l]);
                    var up = new Vector3[mesh.vertexCount]; Array.Fill(up, Vector3.up); mesh.normals = up;
                    var tris = mesh.triangles; var v = mesh.vertices;
                    if (Vector3.Cross(v[tris[1]] - v[tris[0]], v[tris[2]] - v[tris[0]]).y < 0)
                    {
                        for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                        mesh.triangles = tris;
                    }
                    mesh.MarkDynamic();
                    _marks[l] = new Color32[mesh.vertexCount];
                    var go = new GameObject($"build lane {l}"); go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    _ribbons[l] = go.AddComponent<MeshRenderer>();
                    Plain(_ribbons[l], _lanes);
                }
                _round = 0; _cell = 0;
            }
            if (InHand)
            {
                int along = (int)(Coords.HalfLength * 2) + 1, all = along * _ribbons.Length;
                // (All of it at once the first time, so that it does not fill in from one end.)
                int n = _round == 0 ? all : Mathf.Min(CellsAFrame, all - _cell);
                for (int k = 0; k < n; k++, _cell++)
                {
                    int lane = _cell / along, i = _cell % along;
                    byte can = (byte)(Building.Place(st, Root.PlayerSide, Kind, lane, -Coords.HalfLength + i).Why == null ? 255 : 0);
                    int rows = _marks[lane].Length / along;
                    for (int j = 0; j < rows; j++) _marks[lane][i * rows + j] = new Color32(can, 0, 0, 255);
                }
                if (_cell >= all)
                {
                    _cell = 0; _round++;
                    for (int l = 0; l < _ribbons.Length; l++) _ribbons[l].GetComponent<MeshFilter>().sharedMesh.colors32 = _marks[l];
                }
            }
            _lanes.SetColor(ColorId, new Color(Good.r, Good.g, Good.b, _shown));
            _lanes.SetFloat(FocusId, HasSite ? (float)Site.X : Root.CameraRig.X);
            for (int l = 0; l < _ribbons.Length; l++) _ribbons[l].enabled = _shown > 0.01f;
        }

        private void Unhand() { if (_hand != null) { _hand.Free(); _hand = null; } }

        /// <summary>All of it taken away: the match or its ground is another.</summary>
        private void Drop()
        {
            Unhand();
            foreach (var g in _ordered.Values) g.Free();
            _ordered.Clear();
            if (_ribbons != null)
                foreach (var r in _ribbons) if (r != null) { Destroy(r.GetComponent<MeshFilter>().sharedMesh); Destroy(r.gameObject); }
            _ribbons = null; _shown = 0; _ground = null;
        }

        private void OnDestroy()
        {
            Drop();
            if (_model != null) { Destroy(_model); Destroy(_foot); Destroy(_lanes); }
        }
    }
}
