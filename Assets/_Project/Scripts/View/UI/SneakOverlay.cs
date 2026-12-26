using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// What the player is told of being seen and heard while he walks a man (MatchOptions.Hearing, PLAN §12.200). The owner,
    /// 2026-12-25: "soldiers need to be radius aware especially of noise, so we can make sneaking a tactic". It is a tactic
    /// only if he can see it working: who has noticed him, how nearly, and what gave him away.
    ///
    ///   an arc        round the crosshair, on the side of each enemy squad that has seen or heard something of him. It fills
    ///                 as they grow surer: white, amber when one of them turns to look, red when they have him
    ///   ? and !       over the head of each man looking for him, and of the one who has found him; over one who is coming to
    ///                 see, how far off he is as well
    ///   three lines   over his rounds, at the lower right: the lane he is in (and his squad's, if it is in another); from how
    ///                 far off he is heard, by the way he is going now; and UNSEEN, THEY ARE LOOKING FOR YOU, ONE IS COMING
    ///                 TO LOOK or SEEN
    ///   the lane      its name in the middle of the picture for a moment when he comes into it, and where his squad is
    ///   the stairs    on the map with walls between its lanes: where the nearest stair is, while he pushes at a wall
    ///   a grenade     that comes down by him (PLAN §12.203): where, and how far off, as soon as one of his men would have
    ///                 noticed it: in the air if he is facing whoever threw it, as it lands if he is not
    ///   a trap        he has seen in time (MatchOptions.Pointman, PLAN §12.206): what it is and how far off, over it, while it
    ///                 is near him and in the picture. It is marked, and catches nobody
    ///   a stone       he has thrown (MatchOptions.Stones, PLAN §12.207): a ? in the quiet green over each man looking at that and
    ///                 not for him, how far off the one who goes to it is, and the third line says so, or that nobody heard it
    ///
    /// With his squad round him and the enemy fighting it, there is nothing to hide: only the lane is shown. Two dull beats,
    /// as of a heart, when a man turns to look for him or sets out to, and louder when he is found. Commander adds it to itself the first
    /// time a man is taken. It reads the simulation and never writes it.
    /// </summary>
    public sealed class SneakOverlay : MonoBehaviour
    {
        /// <summary>The arcs: how far from the crosshair, half as thick, and half as wide, on a screen 1080 lines high and in degrees.</summary>
        public const float ArcRadius = 132f, ArcHalf = 4.4f, ArcSpread = 17f;
        /// <summary>No more of them than this, the surest squads' first; and nothing under this sureness.</summary>
        public const int ArcsMost = 3;
        public const float ArcLeast = 0.04f;
        /// <summary>Seconds a found man's red arc and his finder's mark stay up, and a lane's name.</summary>
        public const float FoundShown = 1.6f, LaneShown = 3.2f, StairShown = 4f;
        /// <summary>A trap he has seen is pointed out from within this many metres.</summary>
        public const float TrapShown = 25f;

        private static readonly Color White = new Color(1f, 1f, 1f, 0.85f), Amber = new Color(1f, 0.72f, 0.25f, 0.95f),
                                      Red = new Color(0.95f, 0.27f, 0.2f, 0.95f), Quiet = new Color(0.8f, 0.88f, 0.66f, 0.95f),
                                      Grey = new Color(0.85f, 0.85f, 0.82f, 0.9f);

        /// <summary>One enemy squad's arc: how full it is drawn, when it found him (unscaled seconds), and who of it to point at.</summary>
        private sealed class Eye { public float Shown; public float FoundAt = -10f; public bool Found; public int Man = -1; }

        private readonly Dictionary<int, Eye> _eyes = new Dictionary<int, Eye>();
        private readonly List<int> _order = new List<int>();
        private readonly List<int> _looking = new List<int>(), _fooled = new List<int>();
        private SimState _of;
        private Commander _commander;
        private AudioView _audio;
        private bool _on;
        private int _held = -1, _lane = -1, _squadLane = -1, _notice, _coming, _going, _whereLane = -1, _whereTheirs = -1, _heardAt = -1;
        private float _beatAt = -10f;
        private string _laneName, _laneMore;
        private float _laneAt = -10f;
        private float _stairAt = -10f;
        private double _stairX, _stairZ;
        private Grenade _grenade;
        private int _traps;
        private string _where, _heard, _state;
        private int _bars;
        private bool _hiding;

        /// <summary>What the lines say now, and how many arcs are up: for a test, and the log.</summary>
        public string Told => _on ? $"{_where} | {_heard} | {_state} | arcs {_order.Count}{(_grenade != null ? " | grenade" : "")}{(_traps > 0 ? " | trap" : "")}{(_fooled.Count > 0 ? $" | fooled {_fooled.Count}" : "")}" : "off";

        // (Nothing here is laid out by Unity's old GUI: without its layout pass the picture is drawn once a frame and not gone through twice.)
        private void Awake() => useGUILayout = false;

        // (After Commander has taken the frame's keys.)
        private void LateUpdate()
        {
            var root = GameRoot.Instance;
            if (_commander == null) _commander = GetComponent<Commander>();
            _on = false;
            if (root == null || root.Driver == null || root.CameraRig == null || _commander == null) return;
            var eye = root.CameraRig.Soldier;
            var st = root.Driver.State;
            int held = _commander.Held;
            if (!eye.On || !eye.Controlling || held < 0 || held >= st.Men.Count || !st.Men[held].Alive) { _held = -1; return; }
            var me = st.Men[held];
            if (_of != st) { _of = st; _eyes.Clear(); _held = -1; _lane = _whereLane = -1; _laneAt = _stairAt = -10f; }
            _on = true;
            Lane(st, me);
            Stairs(st, me);
            By(st, me);
            if (!st.Hearing) { _order.Clear(); _looking.Clear(); _fooled.Clear(); _hiding = false; _held = held; return; }
            Eyes(st, me, held != _held);
            Lines(st, me);
            _held = held;
        }

        // --- the lane he is in ------------------------------------------------------------------------

        private void Lane(SimState st, Man me)
        {
            int lane = Crossing.Lane(st, me), lanes = st.Lanes.Length;
            var sq = me.Squad >= 0 && me.Squad < st.Squads.Count ? st.Squads[me.Squad] : null;
            int theirs = sq != null ? sq.Lane : lane;
            string name = Hud.LaneName(lane, lanes);
            if (lane != _whereLane || theirs != _whereTheirs)
            {
                _where = theirs == lane || sq == null ? name : $"{name} · YOUR SQUAD: {Hud.LaneName(theirs, lanes)}";
                _whereLane = lane; _whereTheirs = theirs;
            }
            bool first = _lane < 0;
            if (!first && lane != _lane)
            {
                _laneName = name;
                // (A man taken in another lane is his squad's; one who has walked over has left it or brought it.)
                _laneMore = me.Id != _held ? CardText.SquadTitle(st, sq)
                          : theirs == lane ? "YOUR SQUAD IS HERE"
                          : sq.OnMe ? "YOUR SQUAD IS COMING OVER"
                          : $"YOUR SQUAD STAYS IN THE {Hud.LaneName(theirs, lanes)} · {Controls.Short(Controls.Act.OnMe)}: BRING IT OVER";
                _laneAt = Time.unscaledTime;
            }
            else if (!first && me.Id == _held && theirs != _squadLane && theirs == lane)
            {
                _laneName = name; _laneMore = "YOUR SQUAD IS OVER WITH YOU"; _laneAt = Time.unscaledTime;
            }
            _lane = lane; _squadLane = theirs;
        }

        // Standing against a terrace's wall and still being walked at it: the stair that takes him through.
        private void Stairs(SimState st, Man me)
        {
            if (st.Walls.Count == 0) return;
            if (me.Rest > 2 && Mathf.Abs((float)me.SteerZ) > 0.3f)
            {
                // (The next lane the way he is pushing.)
                int to = -1;
                for (int k = 0; k < st.Lanes.Length; k++)
                {
                    double d = (st.Lanes[k] - me.Z) * System.Math.Sign(me.SteerZ);
                    if (d > 1 && (to < 0 || d < (st.Lanes[to] - me.Z) * System.Math.Sign(me.SteerZ))) to = k;
                }
                if (to >= 0 && Crossing.Stair(st, me, to, out double x, out double z))
                {
                    _stairX = x; _stairZ = z; _stairAt = Time.unscaledTime;
                }
            }
            if ((me.X - _stairX) * (me.X - _stairX) + (me.Z - _stairZ) * (me.Z - _stairZ) < 2.25) _stairAt = -10f;
        }

        // The grenade nearest him that would reach him, or that he is about to walk up to, once he has noticed it; and the traps he has seen.
        private void By(SimState st, Man me)
        {
            _grenade = null;
            double near = 0;
            foreach (var g in st.Grenades)
            {
                double d = JsMath.Hypot(g.X - me.X, g.Z - me.Z);
                if (d > g.Radius + 1.5 || _grenade != null && d >= near || !Scatter.Told(st, me, g)) continue;
                _grenade = g; near = d;
            }
            _traps = 0;
            foreach (var a in st.Areas) if (Pointed(a, me)) _traps++;
        }

        // A trap he has seen, and near enough to point out.
        private static bool Pointed(Area a, Man me) => a.Found && a.Side != me.Side && JsMath.Hypot(a.X - me.X, a.Z - me.Z) < TrapShown;

        // --- who has noticed him ------------------------------------------------------------------------

        private void Eyes(SimState st, Man me, bool fresh)
        {
            // (Another man taken: what they knew of the last is not news about this one.)
            if (fresh) { _eyes.Clear(); _notice = 2; _coming = 0; }
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            _order.Clear();
            _looking.Clear();
            _fooled.Clear();
            int notice = 0, coming = 0, going = 0;
            for (int id = 0; id < st.Squads.Count; id++)
            {
                var sq = st.Squads[id];
                if (sq.Side == me.Side || !Squads.AnyAlive(st, id)) { _eyes.Remove(id); continue; }
                // (Stones: it is a stone they look at, and gone to that is whoever has gone.)
                bool lured = st.Stones && Hearing.Lured(sq);
                if (lured) { going += sq.Scouts; Lookers(st, id, _fooled); }
                double sure = Hearing.Sure(st, sq, me);
                bool known = _eyes.TryGetValue(id, out var e);
                if (!known && sure < ArcLeast) continue;
                if (!known) _eyes[id] = e = new Eye { Found = fresh && sure >= 1 };
                bool found = sure >= 1;
                if (found && !e.Found) { e.FoundAt = now; e.Shown = 1f; }
                e.Found = found;
                e.Man = Watcher(st, sq, me, e.Man);
                // (Found, and said so: the arc goes. Lost again, it comes back as full as they are sure, and empties.)
                float want = !found ? (float)sure : now - e.FoundAt < FoundShown ? 1f : 0f;
                e.Shown = Mathf.MoveTowards(e.Shown, want, dt * (want > e.Shown ? 6f : 2.5f));
                notice = Mathf.Max(notice, found ? 2 : sure >= Tune.WaryAt ? 1 : 0);
                if (e.Shown < ArcLeast && sure < ArcLeast) { _eyes.Remove(id); continue; }
                if (e.Shown >= ArcLeast) _order.Add(id);
                if (found || lured) continue;
                if (sure >= Tune.WaryAt) Lookers(st, id, _looking);
                coming += sq.Scouts;
            }
            if (_order.Count > 1) _order.Sort((a, b) => _eyes[b].Shown.CompareTo(_eyes[a].Shown));
            if (_order.Count > ArcsMost) _order.RemoveRange(ArcsMost, _order.Count - ArcsMost);
            if (notice > _notice || coming > _coming) Beat(notice);
            _notice = notice; _coming = coming; _going = going;
        }

        /// <summary>The men of a squad who are looking at something they have been set to look at.</summary>
        private static void Lookers(SimState st, int squad, List<int> into)
        {
            for (int i = 0; i < st.Men.Count; i++)
                if (st.Men[i].Squad == squad && st.Men[i].Alive && st.Men[i].LookUntil >= st.Tick) into.Add(i);
        }

        /// <summary>The last stone he threw came down out of everybody's hearing, a moment ago.</summary>
        private static bool Unheard(SimState st, Man me)
        {
            var stone = st.StoneOf[(int)me.Side];
            return stone.By == me.Id && stone.Down && stone.Heard == 0 && st.Tick - stone.At < Tune.StoneFlies + 3 * Tune.TickHz;
        }

        /// <summary>Who of a squad to point at: the man looking for him, else the nearest; the same one while he is as near as makes no odds.</summary>
        private static int Watcher(SimState st, Squad sq, Man me, int was)
        {
            if (sq.Looker >= 0 && sq.Looker < st.Men.Count && st.Men[sq.Looker].Alive) return sq.Looker;
            int best = -1;
            double near = double.PositiveInfinity;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive || m.Squad != sq.Id) continue;
                double d = Combat.Dist(m, me) - (i == was ? 2 : 0);
                if (d < near) { near = d; best = i; }
            }
            return best;
        }

        // Two dull beats close in his ear, the second behind the first: his heart. Not oftener than every two seconds.
        private void Beat(int notice)
        {
            float now = Time.unscaledTime;
            if (now - _beatAt < (notice == 2 ? 0.8f : 2f)) return;
            _beatAt = now;
            if (_audio == null) _audio = FindAnyObjectByType<AudioView>();
            if (_audio == null) return;
            float gain = notice == 2 ? 0.6f : 0.32f;
            _audio.InHisEar("thump", gain, 0.55f);
            _audio.InHisEar("thump", gain * 0.75f, 0.5f, 0.2f);
        }

        // --- the lines over his rounds ------------------------------------------------------------------

        private void Lines(SimState st, Man me)
        {
            // Nothing to hide with his squad round him and an enemy in a fight with it, nor up in a tower.
            _hiding = me.High <= 0 && (me.Lone || _notice < 2);
            if (!_hiding) return;
            double heard = Hearing.Heard(st, me, out bool masked);
            _bars = heard <= 0 ? 0 : heard <= 3 ? 1 : heard <= 6 ? 2 : heard <= 10 ? 3 : heard <= 14 ? 4 : 5;
            // (Written again only when it says something else.)
            int says = Mathf.RoundToInt((float)heard) * 2 + (masked ? 1 : 0);
            if (says != _heardAt || _heard == null)
            {
                _heardAt = says;
                _heard = heard <= 0 ? "SILENT" : $"HEARD WITHIN {heard:0} m{(masked ? " · GUNFIRE COVERS YOU" : "")}";
            }
            _state = _notice == 2 ? "SEEN" : _coming > 1 ? "TWO ARE COMING TO LOOK" : _coming == 1 ? "ONE IS COMING TO LOOK"
                   : _notice == 1 ? "THEY ARE LOOKING FOR YOU"
                   : _going > 1 ? "TWO ARE GOING TO THE STONE" : _going == 1 ? "ONE IS GOING TO THE STONE" : _fooled.Count > 0 ? "THEY ARE LOOKING AT THE STONE"
                   : Unheard(st, me) ? "NOBODY HEARD THE STONE" : "UNSEEN";
        }

        // --- the drawing ----------------------------------------------------------------------------------

        private void OnGUI()
        {
            if (!_on || Event.current.type != EventType.Repaint) return;
            var root = GameRoot.Instance;
            if (root == null || root.Driver == null || root.Driver.State != _of) return;
            var st = _of;
            if (_commander.Held < 0 || _commander.Held >= st.Men.Count) return;
            var me = st.Men[_commander.Held];
            var eye = root.CameraRig.Soldier;
            var cam = root.CameraRig.Camera;
            float u = Screen.height / 1080f, cx = Screen.width * 0.5f, cy = Screen.height * 0.5f, now = Time.unscaledTime;

            // The arcs: straight up is the way the camera looks.
            foreach (int id in _order)
            {
                var e = _eyes[id];
                if (e.Man < 0 || e.Man >= st.Men.Count) continue;
                var (mx, mz) = root.ArmyView.Where(root.Driver, me.Id);
                var (x, z) = root.ArmyView.Where(root.Driver, e.Man);
                float to = Mathf.Atan2((float)(x - mx), (float)-(z - mz)) * Mathf.Rad2Deg;
                var ink = e.Found || e.Shown >= 0.995f ? Red : e.Shown >= Tune.WaryAt ? Color.Lerp(Amber, Red, Mathf.InverseLerp(0.7f, 1f, e.Shown) * 0.6f) : White;
                ink.a *= Mathf.Clamp01(e.Shown * 6f);
                Arc(cx, cy, Mathf.DeltaAngle((float)eye.Heading, to), e.Shown, ink, u);
            }

            // Over their heads.
            foreach (int id in _looking) Over(cam, id, "?", Amber, u, Hearing.Out(st.Men[id]) ? $"{Combat.Dist(st.Men[id], me):0} m" : null);
            foreach (int id in _fooled) Over(cam, id, "?", Quiet, u, Hearing.Out(st.Men[id]) ? $"{Combat.Dist(st.Men[id], me):0} m" : null);
            foreach (int id in _order)
                if (_eyes[id].Found && now - _eyes[id].FoundAt < FoundShown) Over(cam, _eyes[id].Man, "!", Red, u);

            // The lines: over his rounds (SightsOverlay's, at 150 from the bottom). On a phone his buttons are there: higher.
            float lx = Screen.width - 330f * u, ly = (root.CameraRig.Finger ? Screen.height * 0.42f : Screen.height - 180f * u);
            GUI.color = Grey;
            Say(lx, ly - (_hiding ? 52f : 0f) * u, _where, u, 15);
            if (_hiding)
            {
                float bx = lx, by = ly - 20f * u;
                for (int i = 0; i < 5; i++)
                {
                    float h = (6f + 3f * i) * u, w = 6f * u;
                    GUI.color = new Color(0f, 0f, 0f, 0.45f);
                    GUI.DrawTexture(new Rect(bx + i * 9f * u + 1.5f, by + 18f * u - h + 1.5f, w, h), Texture2D.whiteTexture);
                    GUI.color = i < _bars ? (_bars >= 5 ? Red : _bars >= 3 ? Amber : Quiet) : new Color(1f, 1f, 1f, 0.22f);
                    GUI.DrawTexture(new Rect(bx + i * 9f * u, by + 18f * u - h, w, h), Texture2D.whiteTexture);
                }
                GUI.color = Grey;
                Say(lx + 54f * u, ly - 24f * u, _heard, u, 15);
                GUI.color = _notice == 2 ? Red : _notice == 1 || _coming > 0 ? Amber : Quiet;
                Say(lx, ly, _state, u, 18);
            }

            // The lane he has come into.
            float t = now - _laneAt;
            if (t < LaneShown && _laneName != null)
            {
                float a = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((LaneShown - t) / 0.6f);
                GUI.color = new Color(1f, 0.94f, 0.78f, a);
                Say(cx, cy - 275f * u, _laneName, u, 32, true);
                GUI.color = new Color(0.9f, 0.9f, 0.86f, a * 0.95f);
                Say(cx, cy - 233f * u, _laneMore, u, 16, true);
            }

            // The stair, and a grenade by him.
            if (now - _stairAt < StairShown) At(root, cam, me, u, "STAIRS", _stairX, _stairZ, 1.4f, new Color(1f, 0.94f, 0.78f, 0.95f));
            if (_grenade != null) At(root, cam, me, u, "GRENADE", _grenade.X, _grenade.Z, 0.5f, Red);
            // The traps he has seen.
            foreach (var a in st.Areas) if (Pointed(a, me)) At(root, cam, me, u, TrapName(a), a.X, a.Z, 0.35f, Amber, false);
        }

        /// <summary>What a trap is called, by its size: the simulation knows it by nothing else.</summary>
        public static string TrapName(Area a) => a.Radius < 3 ? "SPIDER HOLE" : a.Radius < 4 ? "PUNJI PIT" : "TRIPWIRE";

        // A place, by name and how far off it is, over it in the picture; and out of the picture, at the edge of it, or not at all.
        private void At(GameRoot root, Camera cam, Man me, float u, string what, double atX, double atZ, float up, Color ink, bool edges = true)
        {
            double dx = atX - me.X, dz = atZ - me.Z;
            float far = Mathf.Sqrt((float)(dx * dx + dz * dz));
            var p = cam.WorldToScreenPoint(Coords.World(atX, atZ, (float)root.Ground.HeightAt(atX, atZ) + up));
            float x = p.x, y = Screen.height - p.y, edge = 110f * u;
            // (Out of the picture: at the edge of it on his side.)
            if (p.z <= 0f || x < edge || x > Screen.width - edge)
            {
                if (!edges) return;
                float turn = Mathf.DeltaAngle((float)root.CameraRig.Soldier.Heading, Mathf.Atan2((float)dx, (float)-dz) * Mathf.Rad2Deg);
                x = turn < 0f ? edge : Screen.width - edge;
                y = Screen.height * 0.5f;
            }
            y = Mathf.Clamp(y, 160f * u, Screen.height - 220f * u);
            GUI.color = ink;
            Say(x, y - 20f * u, $"{what} {far:0} m", u, 18, true);
            if (_down == null) _down = Pointer(32);
            GUI.DrawTexture(new Rect(x - 8f * u, y + 2f * u, 16f * u, 12f * u), _down);
        }

        private void Over(Camera cam, int man, string mark, Color ink, float u, string far = null)
        {
            if (man < 0 || man >= _of.Men.Count || !_of.Men[man].Alive) return;
            var p = cam.WorldToScreenPoint(_commander.BodyOf(man).head + Vector3.up * 0.4f);
            if (p.z <= 0.5f) return;
            GUI.color = ink;
            Say(p.x, Screen.height - p.y - (far == null ? 18f : 34f) * u, mark, u, 34, true);
            if (far != null) Say(p.x, Screen.height - p.y + 6f * u, far, u, 14, true);
        }

        private GUIStyle _left, _middle;

        // Text with its shadow, from its left edge, or about its middle.
        private void Say(float x, float y, string text, float u, int size, bool middle = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            _left ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _middle ??= new GUIStyle(_left) { alignment = TextAnchor.UpperCenter };
            var style = middle ? _middle : _left;
            style.fontSize = Mathf.RoundToInt(size * u);
            float w = 700f * u, h = 60f * u, left = middle ? x - w * 0.5f : x;
            var c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f * c.a);
            GUI.Label(new Rect(left + 2, y + 2, w, h), text, style);
            GUI.color = c;
            GUI.Label(new Rect(left, y, w, h), text, style);
        }

        // --- the arcs' pictures ------------------------------------------------------------------------------

        // One picture of the arc for each twelfth it can be filled by, drawn at the screen's own size the first time it is
        // wanted: its band faint, the part that is filled bright from the middle out, dark at its edges to stand on any
        // ground, and a small point outward, at whoever it is.
        private const int Steps = 12;
        private readonly Texture2D[] _arcs = new Texture2D[Steps + 1];
        private int _arcsFor;
        private Texture2D _down;

        private void Arc(float cx, float cy, float turn, float full, Color ink, float u)
        {
            if (_arcsFor != Screen.height)
            {
                for (int i = 0; i <= Steps; i++) { if (_arcs[i] != null) Destroy(_arcs[i]); _arcs[i] = null; }
                _arcsFor = Screen.height;
            }
            int k = Mathf.Clamp(Mathf.RoundToInt(full * Steps), 1, Steps);
            var tex = _arcs[k] != null ? _arcs[k] : _arcs[k] = Build(k / (float)Steps, u);
            GUI.color = ink;
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(turn, new Vector2(cx, cy));
            GUI.DrawTexture(new Rect(cx - tex.width * 0.5f, cy - (ArcRadius + ArcHalf + Point + 3f) * u, tex.width, tex.height), tex);
            GUI.matrix = keep;
        }

        private const float Point = 8f;

        private static Texture2D Build(float full, float u)
        {
            float spread = ArcSpread * Mathf.Deg2Rad, top = ArcRadius + ArcHalf + Point + 3f;
            float half = ArcRadius * Mathf.Sin(spread) + ArcHalf + 4f, low = ArcRadius * Mathf.Cos(spread) - ArcHalf - 4f;
            int w = Mathf.CeilToInt(half * 2f * u), h = Mathf.CeilToInt((top - low) * u);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "noticed" };
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    // (A texture's first row is its lowest: y counts up from the crosshair.)
                    float x = (i + 0.5f) / u - w * 0.5f / u, y = top - (h - 1 - j + 0.5f) / u;
                    float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Abs(Mathf.Atan2(x, y));
                    // How far outside the band: its two edges, round at its ends; and the point on its back.
                    float d = a <= spread ? Mathf.Abs(r - ArcRadius)
                            : Mathf.Sqrt(Sq(Mathf.Abs(x) - ArcRadius * Mathf.Sin(spread)) + Sq(y - ArcRadius * Mathf.Cos(spread)));
                    d -= ArcHalf;
                    float up = r - (ArcRadius + ArcHalf + 1.5f), across = Mathf.Abs(x) - (Point - up) * 0.8f;
                    float point = up < 0f ? 10f : Mathf.Max(across * 0.75f, up - Point);
                    float inside = Mathf.Clamp01(0.5f - Mathf.Min(d, point) * u), edge = Mathf.Clamp01(1.6f - Mathf.Min(d, point) * u * 0.8f);
                    bool lit = point < d || a <= spread * full;
                    float alpha = Mathf.Max(inside * (lit ? 1f : 0.32f), edge * 0.45f);
                    byte v = (byte)(255 * (alpha > 0f ? Mathf.Clamp01(inside * (lit ? 1f : 0.32f) / alpha) : 0f));
                    px[j * w + i] = new Color32(v, v, v, (byte)(alpha * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        private static float Sq(float v) => v * v;

        /// <summary>A triangle pointing down, its edges smooth.</summary>
        private static Texture2D Pointer(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Abs(x - (n - 1) * 0.5f) - (y + 0.5f) * 0.5f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        private void OnDestroy()
        {
            foreach (var t in _arcs) if (t != null) Destroy(t);
            if (_down != null) Destroy(_down);
        }
    }
}
