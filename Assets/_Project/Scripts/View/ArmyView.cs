using System.Collections.Generic;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The men, drawn where the simulation says they are, between its ticks.
    ///
    /// Each man is a <see cref="SoldierFigure"/> (SoldierBuilder: a skinned
    /// body on a Humanoid avatar, three bodies a side, PLAN §12.3), stepped by
    /// match time: he turns to where he is going, to the man he is shooting
    /// at, and at rest to the enemy; his gait is played at the speed he is
    /// drawn moving at; his rifle kicks on every shot the sim fired.
    ///
    /// (Until the 3D men there were two stand-ins here: a baked sprite a man,
    /// and before that a capsule. Both went in the review of §12.23: nothing
    /// had drawn them since the figures came in.)
    /// </summary>
    public sealed class ArmyView : MonoBehaviour
    {
        /// <summary>Each side's bodies (three a side, SoldierBuilder): a man is one of his side's, by his id.</summary>
        public SoldierFigure[] UsFigures = new SoldierFigure[0];
        /// <summary>
        /// The mortar set up on its baseplate and bipod (tools/blender/mortar_mesh.py), where its bomb leaves it in its
        /// own space, and what it wears: drawn on the ground before a mortar man while his tube is set up
        /// (MatchOptions.Emplace), and his carried tube put away.
        /// </summary>
        public Mesh MortarSet;
        public Vector3 MortarMuzzle;
        public Material MortarMaterial;
        /// <summary>How far before a mortar man his set-up tube stands, metres.</summary>
        public const float MortarAhead = 0.55f;
        private readonly Dictionary<int, Transform> _sets = new Dictionary<int, Transform>();
        // (Built firing toward the mesh's -x.)
        private static readonly Quaternion FiresAhead = Quaternion.Inverse(Quaternion.LookRotation(Vector3.left, Vector3.up));

        /// <summary>A mortar man's set-up tube, if it is out: for the tests.</summary>
        public Transform SetOf(int id) => _sets.TryGetValue(id, out var t) && t.gameObject.activeSelf ? t : null;

        /// <summary>
        /// Emplace: a mortar man whose tube is set up (or still being taken down) has it on the ground before him,
        /// pointing at the enemy's end, and not in his hands.
        /// </summary>
        private void MortarStand(SimState st, Man m, SoldierFigure f, Vector3 at, Ground g)
        {
            _sets.TryGetValue(m.Id, out var set);
            // (Killed at it, he leaves it standing where it is.)
            bool up = st.Emplace && m.Weapon == Weapon.Mortar && MortarSet != null
                      && (m.Alive ? m.Rest >= Tune.EmplaceTicks : set != null && set.gameObject.activeSelf);
            if (up && set == null)
            {
                var go = new GameObject($"mortar {m.Id}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = MortarSet;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MortarMaterial;
                set = _sets[m.Id] = go.transform;
            }
            if (set != null && set.gameObject.activeSelf != up) set.gameObject.SetActive(up);
            // (A mortar man's rifle only: a carrier's gunner has put his away, Armour.)
            if (f != null && f.Rifle != null && f.Rifle.enabled == up && m.Alive && m.Weapon == Weapon.Mortar) f.Rifle.enabled = !up;
            if (!up || !m.Alive) return;
            var ahead = new Vector3((float)Combat.Advance(st, m.Side), 0, 0);
            var p = at + ahead * MortarAhead;
            p.y = (float)g.HeightAt(p.x, Coords.SimZ(p.z));
            set.SetPositionAndRotation(p, Quaternion.LookRotation(ahead, Vector3.up) * FiresAhead);
        }
        public SoldierFigure[] VcFigures = new SoldierFigure[0];

        /// <summary>Armour: is he a carrier's gunner, in its hatch (ArmourView)? Where his feet are, and his gun's way.</summary>
        private bool Hatched(SimState st, int man, out Vector3 at, out float yaw) => Hatched(st, man, out at, out yaw, out _, out _);
        private bool Hatched(SimState st, int man, out Vector3 at, out float yaw, out Vector3 gripL, out Vector3 gripR)
        {
            at = default; yaw = 0f; gripL = gripR = default;
            _armour ??= FindAnyObjectByType<ArmourView>();
            return _armour != null && _armour.Hatch(st, man, out at, out yaw, out gripL, out gripR);
        }
        private ArmourView _armour;
        private bool HasFigures => UsFigures != null && VcFigures != null && UsFigures.Length > 0 && VcFigures.Length > 0;

        public int Drawn { get; private set; }
        /// <summary>Milliseconds the last Draw took: stepping every Animator and its IK.</summary>
        public float LastDrawMs { get; private set; }
        /// <summary>Step every figure every frame, on screen or off: for the motion audit, which measures feet frame to frame.</summary>
        public bool StepAll;

        /// <summary>The figure drawn for a man, or null (not drawn yet).</summary>
        public SoldierFigure FigureOf(int id) => id >= 0 && id < _figures.Count ? _figures[id] : null;
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

        /// <summary>A new match: every man drawn so far belonged to the old one.</summary>
        public void ResetView()
        {
            foreach (var f in _figures) if (f != null) Destroy(f.gameObject);
            _figures.Clear();
            _matchTime = -1f;
            System.Array.Clear(_vz, 0, _vz.Length);
            System.Array.Clear(_shot, 0, _shot.Length);
            System.Array.Clear(_pinnedAt, 0, _pinnedAt.Length);
            System.Array.Clear(_rounds, 0, _rounds.Length);
            System.Array.Clear(_threw, 0, _threw.Length);
            System.Array.Clear(_bag, 0, _bag.Length);
            System.Array.Clear(_stone, 0, _stone.Length);
            System.Array.Clear(_talkUntil, 0, _talkUntil.Length);
            System.Array.Clear(_burned, 0, _burned.Length);
            foreach (var set in _sets.Values) if (set != null) Destroy(set.gameObject);
            _sets.Clear();
            System.Array.Clear(_reload, 0, _reload.Length);
            System.Array.Clear(_fall, 0, _fall.Length);
            System.Array.Clear(_blown, 0, _blown.Length);
            System.Array.Clear(_struck, 0, _struck.Length);
            System.Array.Clear(_climbUntil, 0, _climbUntil.Length);
            System.Array.Clear(_climbStart, 0, _climbStart.Length);
            System.Array.Clear(_climbWay, 0, _climbWay.Length);
            System.Array.Clear(_turned, 0, _turned.Length);
            for (int k = 0; k < _target.Length; k++) _target[k] = -1;
            System.Array.Clear(_speed, 0, _speed.Length);
            System.Array.Clear(_vx, 0, _vx.Length);
            System.Array.Clear(_moving, 0, _moving.Length);
            System.Array.Clear(_pace, 0, _pace.Length);
            System.Array.Clear(_going, 0, _going.Length);
            System.Array.Clear(_pivot, 0, _pivot.Length);
            System.Array.Clear(_drawn, 0, _drawn.Length);
            _speedTick = -1;
            for (int k = 0; k < _firedAt.Length; k++) _firedAt[k] = -1000;
            _eventCursor = 0;
            // Everything else the view keeps for each man, given back empty: Track makes it again for the new match's men,
            // each with its first value. Only some of it used to be cleared above, and man 7 of the next match inherited
            // the rest from man 7 of the last: how he lay, how far he was let down, how far slid, whether he had settled.
            // A man killed early in a second match, whose number had settled in the first, counted as settled the moment
            // he was frozen, was never laid on the ground, and lay in the air wherever his death left him: the clip audit
            // plays LZ X-Ray third, which is why it floated its dead there and nowhere else (§12.93, §12.100).
            _speed = new float[0]; _vx = new float[0]; _vz = new float[0]; _yaw = new float[0];
            _target = new int[0]; _shot = new bool[0]; _pinnedAt = new bool[0]; _rounds = new int[0];
            _threw = new bool[0]; _bag = new bool[0]; _stone = new bool[0]; _talkUntil = new int[0]; _reload = new bool[0];
            _fall = new SoldierFigure.Fall[0]; _push = new float[0]; _burst = new Vector2[0]; _blown = new bool[0];
            _burned = new bool[0]; _shook = new byte[0]; _hitBy = new float[0]; _hitWay = new Vector2[0];
            _stood = new sbyte[0]; _idled = new int[0]; _task = new SquadTask[0]; _signal = new string[0];
            _pending = new float[0]; _bornAt = new float[0]; _ownGait = new int[0]; _settled = new bool[0]; _moving = new bool[0]; _front = new float[0]; _facing = new int[0];
            _shotRounds = new int[0]; _turned = new bool[0]; _struck = new bool[0]; _climbUntil = new int[0];
            _climbTicks = new int[0]; _climbStart = new int[0]; _climbWay = new int[0]; _climbFrom = new Vector2[0];
            _drawn = new Vector2[0]; _pace = new Vector2[0]; _going = new bool[0]; _pivot = new bool[0];
            _height = new float[0]; _high = new float[0]; _settle = new Quaternion[0]; _lift = new float[0];
            _lying = new bool[0]; _wallOff = new float[0]; _hullOff = new Vector2[0]; _sep = new Vector2[0]; _onLine = new bool[0]; _sepWant = new Vector2[0];
            _slide = new Vector3[0]; _slideTo = new Vector3[0]; _turnOff = new Vector3[0]; _layAt = new float[0];
            _layTo = new Quaternion[0]; _stepFrom = new Vector2[0]; _stepLeft = new float[0]; _wasOnLadder = new bool[0];
            _tumbleFrom = new Vector3[0]; _tumbleAt = new float[0]; _firedAt = new int[0];
        }

        private float[] _speed = new float[0], _vx = new float[0], _vz = new float[0], _yaw = new float[0];
        /// <summary>Whom each man last fired at (-1 no one), and whether he fired since the last frame.</summary>
        private int[] _target = new int[0];
        private bool[] _shot = new bool[0];
        /// <summary>Whether the sim pinned each man since the last frame: rounds close enough to put him down.</summary>
        private bool[] _pinnedAt = new bool[0];
        /// <summary>Shots each man has fired since he last reloaded.</summary>
        private int[] _rounds = new int[0];
        /// <summary>Whether each man threw a grenade since the last frame, and how each man fell.</summary>
        private bool[] _threw = new bool[0];
        /// <summary>What he threw was a satchel charge (MatchOptions.Satchel).</summary>
        private bool[] _bag = new bool[0];
        /// <summary>What he threw was a stone (MatchOptions.Stones).</summary>
        private bool[] _stone = new bool[0];
        /// <summary>The tick until which a radio man is on the handset (a call of his side's, MatchOptions.Inbound's CallIn).</summary>
        private int[] _talkUntil = new int[0];
        /// <summary>Seconds a radio man is on the handset for a call.</summary>
        public const float CallSeconds = 4.5f;

        /// <summary>
        /// The man of a US squad who carries its radio: the second raised, if he carries a rifle (the first is its
        /// point man). One a squad; the computer's and the player's alike.
        /// </summary>
        public static bool RadioMan(SimState st, Man m) => Shock.RadioMan(st, m);

        /// <summary>Who is on the radio now, for the tests: a man's id, or -1.</summary>
        public int Talking { get; private set; } = -1;
        /// <summary>Whether the simulation started a reload for each man since the last frame (MatchOptions.Ammo).</summary>
        private bool[] _reload = new bool[0];
        private SoldierFigure.Fall[] _fall = new SoldierFigure.Fall[0];
        /// <summary>For a man shot or struck: how far along his facing the blow was travelling (1 from behind, -1 into his front).</summary>
        private float[] _push = new float[0];
        /// <summary>For a man a burst killed: where it went off (the simulation's x and z), until his body has been told.</summary>
        private Vector2[] _burst = new Vector2[0];
        private bool[] _blown = new bool[0];
        /// <summary>By man: he burned (MatchOptions.Strike's napalm): his body is charred.</summary>
        private bool[] _burned = new bool[0];
        /// <summary>
        /// A burst went off by a man and did not kill him: 1, near enough to knock him over; 2, to fill his eyes
        /// with dirt. And how he stood when he was last drawn, to know a man who goes to ground at a run.
        /// </summary>
        private byte[] _shook = new byte[0];
        /// <summary>A round killed him: how heavy a round (CombatView.Calibre; 0, none or seen to already), and the way it was going.</summary>
        private float[] _hitBy = new float[0];
        private Vector2[] _hitWay = new Vector2[0];
        /// <summary>
        /// From this calibre a round may take a part of a man off (a belt-fed gun's, a sniper's): the owner,
        /// 2026-10-10, "body disfigurement and gore (with high cal + explosions)". A sniper's takes his head off
        /// one time in three and a machine gun's one in eight; either a forearm or a lower leg one time in five.
        /// And a burst within this of him may take two parts, within the nearer three.
        /// </summary>
        public const float HeavyRound = 1.25f, TwoOffWithin = 1.9f, ThreeOffWithin = 1.2f;
        /// <summary>The chances a heavy round takes a man's head off (a sniper's, a machine gun's), and a forearm or a lower leg (either's).</summary>
        public const float HeadOffSniper = 0.33f, HeadOffGun = 0.125f, LimbOffRound = 0.2f;
        private sbyte[] _stood = new sbyte[0];
        private int[] _idled = new int[0];
        /// <summary>By squad: what it was doing when last drawn, and the hand signal one of its men owes for the change.</summary>
        private SquadTask[] _task = new SquadTask[0];
        private string[] _signal = new string[0];
        /// <summary>A burst knocks a man over inside this, and fills his eyes inside this (metres).</summary>
        public const float KnockedWithin = 3.5f, DazedWithin = 8f;
        /// <summary>
        /// A burst within this many metres throws a man it kills (further, he falls where he stood); within
        /// <see cref="SeverWithin"/> it may take a limb off him, this often.
        /// </summary>
        public const float ThrowWithin = 7f, SeverWithin = 2.6f, SeverChance = 0.7f;
        /// <summary>A man reloads after this many shots, once he has not fired for LullTicks.</summary>
        public const int ReloadAfter = 6, LullTicks = 50;
        private readonly List<SoldierFigure> _figures = new List<SoldierFigure>();
        private float _matchTime = -1f;
        /// <summary>Match time each figure is owed, when it is stepped less than every frame.</summary>
        private float[] _pending = new float[0];
        /// <summary>
        /// When each man was first drawn (match seconds), and his own march (SoldierFigure.Gait). Past ReadyAfter he is on the
        /// field and not on a stroll: he walks with his rifle up (the last of the marches, the point man's) and stooped by
        /// ReadyStoop. The owner, 2026-12-25: "the walk is like a walk in the park, immediately after spawn ok but very soon after
        /// they should military walk". Drawn only; the simulation's posture is its own. PLAN §12.183.
        /// </summary>
        private float[] _bornAt = new float[0];
        private int[] _ownGait = new int[0];
        private bool[] _settled = new bool[0];
        /// <summary>Has he been on the field long enough to walk with his rifle up (for the tests)?</summary>
        public bool RifleReady(int man) => man >= 0 && man < _settled.Length && _settled[man];
        public const float ReadyAfter = 6f, ReadyStoop = 11f, ReadyEase = 1.5f;
        private Camera _cam;
        /// <summary>A man drawn this many pixels tall or more is animated every frame; and so is every man in sight unless the frames come faster than this (seconds).
        /// 75 a second (PLAN §12.166; it was 90): a small man every other frame is then posed 37 times a second or more. At 90,
        /// a fight's frames of 12 to 16 ms (the owner's Chrome, 2026-12-24) were not brisk, so every small man was posed every
        /// frame just when the frames were slowest, and that made them slower.</summary>
        public const float NearPixels = 110f, BriskFrame = 1f / 75f;
        /// <summary>
        /// Figures made in one frame, at most (PLAN §12.166). A figure is a copy of a rigged body with its animator, made the
        /// frame its man first appears; a squad raised is ten of them in one frame, and in the owner's Chrome that frame took
        /// 64 ms in the men alone. The rest are made in the frames after, one or two a frame, where they stand: a man appears
        /// a frame or a few late, at the place he was raised. Not in a jump (a fast-forward, a capture) or before the game
        /// is shown, where every man is made at once as before.
        /// </summary>
        public const int FreshPerFrame = 2;
        /// <summary>How many figures were stepped in the last Draw.</summary>
        public int Stepped { get; private set; }
        private bool[] _moving = new bool[0];
        /// <summary>
        /// Where each man's front is (a yaw): toward the nearest enemy he can see,
        /// else up the lane. And whether he has turned to the way he is walking.
        /// </summary>
        private float[] _front = new float[0];
        /// <summary>The enemy each man's front is: the nearest he can see, or of the squad his own is dealing with; -1 none. And the rounds of the shot he has just fired.</summary>
        private int[] _facing = new int[0], _shotRounds = new int[0];
        private bool[] _turned = new bool[0];
        /// <summary>Whether each man struck a blow since the last frame, and the tick his climb into or out of a trench ends.</summary>
        private bool[] _struck = new bool[0];
        private int[] _climbUntil = new int[0];
        /// <summary>A climb: how long it is (ticks), which way (1 in, -1 out; 0 none to start), and where he was drawn when it began.</summary>
        private int[] _climbTicks = new int[0], _climbStart = new int[0];
        /// <summary>Which way a climb goes, kept for the whole of it (1 in, -1 out): _climbStart is cleared once it has begun.</summary>
        private int[] _climbWay = new int[0];
        private Vector2[] _climbFrom = new Vector2[0], _drawn = new Vector2[0];
        /// <summary>
        /// How each 3D man is moving as drawn (sim x and z, metres a second), and whether his legs
        /// are going. The simulation moves a man in steps of a twentieth of a second and at one
        /// speed: at rest, then four metres a second, then at rest. Drawn so, he slid: carried at
        /// a sprint while he was still getting off his knee, his legs a tenth of a second behind
        /// his body at every start and still running after it had stopped. The drawn man follows
        /// the simulation's instead: he waits until he is on his feet, gathers speed, catches up,
        /// and slows into his place; and his gait is played at the speed he is drawn moving at,
        /// so his feet go at the speed the ground does.
        /// </summary>
        private Vector2[] _pace = new Vector2[0];
        private bool[] _going = new bool[0];
        /// <summary>Whether each man's feet are turning to where his upper body cannot reach.</summary>
        private bool[] _pivot = new bool[0];
        /// <summary>
        /// How fast his feet turn at rest (degrees a second), and the gait he turns with: a walk, a crouched
        /// walk or a crawl, played slowly (m/s), so he steps round rather than being turned on his heels.
        /// </summary>
        public const float PivotRate = 170f;
        private static readonly float[] PivotStep = { 0.75f, 0.6f, 0.2f };
        /// <summary>
        /// Seconds the drawn man is behind the simulation's (a sprint is half a metre behind; a
        /// march a hand's breadth); the fastest he is drawn, catching up (the run clip plays at up
        /// to 1.8 times its 4.5 m/s); and how far behind he may get waiting to stand before he is
        /// moved anyway.
        /// </summary>
        public const float Follow = 0.13f, MaxPace = 6.5f, LetGo = 2.5f;
        /// <summary>
        /// The same for the man the player walks (MatchOptions.Stride): the camera is on his figure, and 0.13 s behind his
        /// place was a fifth of a second from the key to the picture with the tick between (PLAN §12.169).
        /// </summary>
        public const float HeldFollow = 0.04f, HeldMaxPace = 9f;
        /// <summary>His legs go above this speed, and stop below the other (m/s).</summary>
        public const float GoAbove = 0.4f, StopBelow = 0.3f;
        /// <summary>Each man's height as drawn: it follows the ground, but over a parapet it takes a moment.</summary>
        private float[] _height = new float[0];
        /// <summary>Metres above the ground he is drawn: up a post's ladder or on its platform (MatchOptions.Vantage).</summary>
        private float[] _high = new float[0];
        /// <summary>
        /// A man lying, crawling or dead lies on the ground under him (W3 C; the owner, 2026-10-19: "clipping ... when
        /// prone"): tilted to its slope where his body is, and lifted or let down so that no part of him is in it and he
        /// does not float over it. Measured from his bones after each pose and put on the next (Lie).
        /// </summary>
        private Quaternion[] _settle = new Quaternion[0];
        private float[] _lift = new float[0];
        /// <summary>Whether each man was laid on the ground as he was last drawn (Lie ran for him). For the tests.</summary>
        private bool[] _lying = new bool[0];
        /// <summary>
        /// Drawn clear of the walls (CoverView.Walls): a man walking in his file along the back of a trench walked through its
        /// parapet, and a man at a wall's end knelt in it. How far across the lane he is drawn from where the simulation has
        /// him to be out of a wall, eased in and out; and the room a man takes beside one (his body's half and a hand).
        /// </summary>
        private float[] _wallOff = new float[0];
        private Vector2[] _hullOff = new Vector2[0];
        /// <summary>Drawn on a trench's line as he was last drawn: across the lane he is where the trench is, whatever he was put aside by.</summary>
        private bool[] _onLine = new bool[0];
        public const double WallRoom = 0.3;
        /// <summary>
        /// Drawn clear of each other: where two men's bodies would be drawn into one another (on their feet or a knee a disc
        /// on the ground; lying, his length), each a little aside, the living all of it from the dead (W3 C). How far, eased,
        /// and never more than SeparateMost from where the simulation has him.
        /// </summary>
        private Vector2[] _sep = new Vector2[0];
        public const float SeparateMost = 0.5f;
        /// <summary>The room two men on their feet keep between them as they are drawn, m (Separate).</summary>
        public const float KeepApart = 0.8f;
        [System.NonSerialized] public string HeldTold = "";
        /// <summary>
        /// How fast a man on a knee is put aside, from the others or out of a wall, metres a second. He has no step for it, so
        /// it is a glide: at 0.15 it was half of all the gliding on LZ X-Ray's knoll (19 of 37 man-seconds, the simulation
        /// holding him still and the view sliding him); at this it is a settling under the pace a man is seen to travel at.
        /// PLAN §12.129.
        /// </summary>
        public const float KneelAside = 0.07f;

        /// <summary>And slid along his length (a pace at most) to lie on one level, not across a step's edge with his middle in the air.</summary>
        private Vector3[] _slide = new Vector3[0];
        public const float SlideMost = 0.8f;
        /// <summary>Where a body may be slid to: along his length (metres), and aside.</summary>
        private static readonly (float along, float aside)[] Slides =
            { (0f, 0f), (-0.4f, 0f), (0.4f, 0f), (-SlideMost, 0f), (SlideMost, 0f), (0f, -0.4f), (0f, 0.4f), (-0.4f, -0.4f), (-0.4f, 0.4f), (0.4f, -0.4f), (0.4f, 0.4f) };
        private Vector3[] _slideTo = new Vector3[0];
        /// <summary>
        /// And his root put where the tilt turns him about his body, not about his feet's place: a fall throws a man two or
        /// three metres from it, and tilted about that he was lifted into the air, or put into the ground, by a metre or two.
        /// </summary>
        private Vector3[] _turnOff = new Vector3[0];
        /// <summary>A dead man frozen as he lies (SoldierFigure.Baked) who has been laid on the ground, and slid where he lies: nothing more to do for him.</summary>
        private bool Settled(int i) => i >= _layAt.Length || (_layAt[i] == float.MaxValue && (_slide[i] - _slideTo[i]).sqrMagnitude < 1e-4f);
        /// <summary>The turn he is lying toward (Lay), and when it is looked for again (match seconds).</summary>
        private Quaternion[] _layTo = new Quaternion[0];
        private float[] _layAt = new float[0];
        /// <summary>The most a lying body is tilted to the ground (degrees), and how fast it is let down or lifted (m/s).</summary>
        public const float LieTilt = 50f, LieRate = 1.5f;
        /// <summary>How far round his own up the lie may take a living man. Lay composes a turn about his across with
        /// one about his along, and that product carries a twist about the vertical; `_layTo = turn * was` multiplies
        /// another onto the last one every quarter second, and only the *tilt* was ever gated, so the twist walked
        /// away unbounded and his drawn facing with it (§12.99). Held, not removed: the lie still needs some of it to
        /// put him on the ground, and taking all of it away left a man off the tower 9 cm clear of it.</summary>
        public const float LieTwist = 10f, LieTwistRate = 12f;
        /// <summary>The most he is lifted (metres): out of a trench, whose floor is a man's height under the ground beside it; let down, half as
        /// far again (thrown off the top of a berm).</summary>
        public const float LieMost = 2f;
        /// <summary>Stepping off the top of a ladder onto the platform: where he was drawn against where he now is, and the seconds of it left.</summary>
        private Vector2[] _stepFrom = new Vector2[0];
        private float[] _stepLeft = new float[0];
        private bool[] _wasOnLadder = new bool[0];
        /// <summary>Seconds a man takes from the top rung to his place on the platform.</summary>
        public const float StepOff = 0.6f;
        /// <summary>
        /// Destruction: up on the tower when it went, he comes down with it, from where he was drawn (x, height, z)
        /// and from when (match seconds; -1, he is not falling); carried a moment as it starts to go, then falling
        /// clear, to where the simulation has put him.
        /// </summary>
        private Vector3[] _tumbleFrom = new Vector3[0];
        private float[] _tumbleAt = new float[0];
        public const float Carried = 0.35f;
        /// <summary>
        /// How large the men are drawn, against the clips' and the bodies' own size. The owner, 2026-10-15: "also make
        /// the chopper smaller in scale. Also do it with the soldiers, reduce overall size 1/5" (PLAN §12.52).
        /// </summary>
        public const float FigureSize = 0.8f;
        /// <summary>How far an enemy counts as his front, and how fast his drawn height may change (m/s).</summary>
        public const float FrontRange = 45f, ClimbRate = 3.2f;
        /// <summary>Degrees his front has to move before he turns to it, and how fast he turns (degrees a second).</summary>
        public const float FrontSlack = 22f, TurnRate = 240f;
        /// <summary>How fast a man on his belly comes round where he lies. He used to do it at PivotRate, half a turn
        /// a second, which no man does and no clip carries: 170 deg/s is 4x the rate his shuffle was authored at, past
        /// even the prone ceiling on SpeedScale. His aim still leads his legs, through SoldierFigure.Twist (§12.98).</summary>
        public const float PronePivotRate = 80f;
        private int _speedTick = -1;
        /// <summary>Metres a second: above this a standing man jogs rather than walks.</summary>
        public const float RunAbove = 1.7f, RunTurnRate = 600f;
        /// <summary>The tick each man last fired, from the sim's events; -1 never.</summary>
        private int[] _firedAt = new int[0];
        private int _eventCursor;
        /// <summary>How long a man who has fired stays in his aim, in ticks: 3 s.</summary>
        public const int AimTicks = 60;

        // --- how worn each man's kit is -------------------------------------------------------------
        //
        // Three bodies a side is three faces for twenty-seven men, and the eye picks that up at once: a
        // platoon of triplets. Each man's cloth is therefore multiplied by one of eight wears, so a side
        // has twenty-four looks rather than three, and no two men beside each other are the same.
        //
        // These are MULTIPLIERS on his albedo, so (1,1,1) is the texture as the artist left it, and the
        // range is deliberately narrow: this is one platoon in one country on one afternoon, not a parade
        // of different armies. It falls on his face as well as his cloth, which is wanted — at this range
        // a man a shade darker or dustier than the next man reads as a different man.
        //
        // Done by swapping his material and NOT with a MaterialPropertyBlock, which is how the charred and
        // bloodied bodies do it. A property block takes a renderer out of the SRP Batcher, and these are
        // skinned bodies on a WebGL build: fifty-four of them out of the batch is not worth a tint. Separate
        // materials over the same shader batch together, and the textures are shared, so the whole set costs
        // forty-eight tiny material headers and no memory worth counting.

        /// <summary>US olive drab: as issued, worn in, bleached by the sun, dusted, sweated through.</summary>
        private static readonly Color[] UsWear =
        {
            new Color(1.00f, 1.00f, 1.00f),   // as issued
            new Color(0.88f, 0.90f, 0.86f),   // worn in
            new Color(1.11f, 1.09f, 1.00f),   // bleached
            new Color(0.99f, 0.93f, 0.80f),   // dusted
            new Color(0.84f, 0.89f, 0.89f),   // sweated through, darker and cooler
            new Color(1.05f, 1.00f, 0.88f),   // dry season
            new Color(0.93f, 0.97f, 0.94f),   // damp
            new Color(1.13f, 1.08f, 0.97f),   // longest in the sun
        };

        /// <summary>VC black and khaki: a wider spread, because theirs is not one issue but whatever they have.</summary>
        private static readonly Color[] VcWear =
        {
            new Color(1.00f, 1.00f, 1.00f),
            new Color(0.80f, 0.82f, 0.86f),   // black cloth, deeper
            new Color(1.16f, 1.12f, 1.02f),   // khaki, gone pale
            new Color(0.97f, 0.91f, 0.79f),   // mud of the paddy
            new Color(1.07f, 1.04f, 1.00f),
            new Color(0.86f, 0.89f, 0.93f),
            new Color(1.02f, 0.95f, 0.84f),
            new Color(0.91f, 0.95f, 0.97f),
        };

        // One material per (his body's material, his wear), made once and kept: two men of the same body and
        // the same wear share it.
        private readonly System.Collections.Generic.Dictionary<(Material, int), Material> _worn
            = new System.Collections.Generic.Dictionary<(Material, int), Material>();

        /// <summary>
        /// Off, every man of a body wears the one material the artist made. Only a capture turns it off
        /// (<c>wear=0</c>), to shoot the same frame with and without and have the difference be the wear and
        /// nothing else: without that the change cannot be told from a rebuild of the scene.
        /// </summary>
        public static bool WearKit = true;

        /// <summary>His kit, as worn as his id says: the same man is the same every match from the same seed.</summary>
        private void WearIn(SoldierFigure f, Man m)
        {
            if (!WearKit || f.Body == null) return;
            var wears = m.Side == Side.Us ? UsWear : VcWear;
            int k = (int)(Hash(m.Id, 41) * wears.Length) % wears.Length;
            if (k == 0) return;                                  // as issued: his body's own material, untouched
            var mats = f.Body.sharedMaterials;
            if (mats == null || mats.Length == 0) return;
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null || !src.HasProperty(BaseColor)) continue;
                if (!_worn.TryGetValue((src, k), out var worn))
                {
                    worn = new Material(src) { name = $"{src.name} worn {k}" };
                    // Multiplied into whatever the material already carries, not set over it: a body whose own
                    // base colour is not white keeps its own colour, shaded.
                    worn.SetColor(BaseColor, src.GetColor(BaseColor) * wears[k]);
                    _worn[(src, k)] = worn;
                }
                if (mats[i] != worn) { mats[i] = worn; any = true; }
            }
            if (any) f.Body.sharedMaterials = mats;
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void OnDestroy()
        {
            foreach (var m in _worn.Values) if (m != null) Destroy(m);
            _worn.Clear();
        }

        private static float Hash(int id, int salt)
        {
            float h = Mathf.Sin(id * 12.9898f + salt * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>
        /// What the view knows of each man beyond the sim's state: who fired and
        /// at whom, read once from the sim's events; and his speed and heading,
        /// from the sim's own steps, once a tick, smoothed over ~0.3 s and
        /// started and stopped at different speeds.
        /// </summary>
        private void Track(MatchDriver d)
        {
            var st = d.State;
            if (_speed.Length < st.Men.Count)
            {
                int n = st.Men.Count * 2;
                System.Array.Resize(ref _speed, n);
                System.Array.Resize(ref _vx, n);
                System.Array.Resize(ref _vz, n);
                System.Array.Resize(ref _yaw, n);
                System.Array.Resize(ref _moving, n);
                System.Array.Resize(ref _shot, n);
                System.Array.Resize(ref _pinnedAt, n);
                System.Array.Resize(ref _rounds, n);
                System.Array.Resize(ref _threw, n);
                System.Array.Resize(ref _bag, n);
                System.Array.Resize(ref _stone, n);
                System.Array.Resize(ref _talkUntil, n);
                System.Array.Resize(ref _reload, n);
                System.Array.Resize(ref _fall, n);
                System.Array.Resize(ref _push, n);
                System.Array.Resize(ref _burst, n);
                System.Array.Resize(ref _blown, n);
                System.Array.Resize(ref _burned, n);
                System.Array.Resize(ref _shook, n);
                System.Array.Resize(ref _hitBy, n);
                System.Array.Resize(ref _hitWay, n);
                System.Array.Resize(ref _stood, n);
                System.Array.Resize(ref _idled, n);
                System.Array.Resize(ref _front, n);
                System.Array.Resize(ref _facing, n);
                System.Array.Resize(ref _shotRounds, n);
                System.Array.Resize(ref _turned, n);
                System.Array.Resize(ref _struck, n);
                System.Array.Resize(ref _climbUntil, n);
                System.Array.Resize(ref _climbTicks, n);
                System.Array.Resize(ref _climbStart, n);
                System.Array.Resize(ref _climbWay, n);
                System.Array.Resize(ref _climbFrom, n);
                System.Array.Resize(ref _drawn, n);
                System.Array.Resize(ref _pace, n);
                System.Array.Resize(ref _going, n);
                System.Array.Resize(ref _pivot, n);
                System.Array.Resize(ref _height, n);
                System.Array.Resize(ref _high, n);
                int had = _settle.Length;
                System.Array.Resize(ref _settle, n);
                System.Array.Resize(ref _lift, n);
                System.Array.Resize(ref _lying, n);
                System.Array.Resize(ref _slide, n);
                System.Array.Resize(ref _turnOff, n);
                System.Array.Resize(ref _slideTo, n);
                System.Array.Resize(ref _layTo, n);
                System.Array.Resize(ref _layAt, n);
                System.Array.Resize(ref _wallOff, n);
                System.Array.Resize(ref _hullOff, n);
                System.Array.Resize(ref _onLine, n);
                System.Array.Resize(ref _sep, n);
                for (int k = had; k < n; k++) _settle[k] = _layTo[k] = Quaternion.identity;
                System.Array.Resize(ref _stepFrom, n);
                System.Array.Resize(ref _stepLeft, n);
                System.Array.Resize(ref _wasOnLadder, n);
                int old = _firedAt.Length;
                System.Array.Resize(ref _firedAt, n);
                System.Array.Resize(ref _target, n);
                System.Array.Resize(ref _tumbleFrom, n);
                System.Array.Resize(ref _tumbleAt, n);
                for (int k = old; k < n; k++) { _firedAt[k] = -1000; _target[k] = -1; _tumbleAt[k] = -1f; }
            }
            if (_eventCursor > st.Events.Count) _eventCursor = 0;
            for (; _eventCursor < st.Events.Count; _eventCursor++)
            {
                var e = st.Events[_eventCursor];
                if (e.Kind == EventKind.Pinned && e.Id < _pinnedAt.Length) { _pinnedAt[e.Id] = true; continue; }
                // Destruction: the tower going over: whoever is drawn up on it, alive or not, comes down with it.
                if (e.Kind == EventKind.Collapsed)
                {
                    for (int k = 0; k < st.Men.Count && k < _high.Length && k < _drawn.Length; k++)
                    {
                        if (_high[k] < 1f || _drawn[k] == default) continue;
                        _tumbleAt[k] = (float)(e.Tick * Tune.Dt);
                        _tumbleFrom[k] = new Vector3(_drawn[k].x, _height[k] + _high[k], _drawn[k].y);
                        // (Thrown as he goes: a man knocked over, not one standing in the air.)
                        if (k < _shook.Length) _shook[k] = 1;
                    }
                    continue;
                }
                if (e.Kind == EventKind.GrenadeThrown && e.Id < _threw.Length) { _threw[e.Id] = true; continue; }
                // Satchel: the throw, with the bag in his hand.
                if (e.Kind == EventKind.SatchelThrown && e.Id < _threw.Length) { _threw[e.Id] = true; _bag[e.Id] = true; continue; }
                // Stones: the same throw, with a stone in it.
                if (e.Kind == EventKind.StoneThrown && e.Id < _threw.Length) { _threw[e.Id] = true; _stone[e.Id] = true; continue; }
                // A call going out (not the ranging round, which is the guns' own): the radio man nearest where it is
                // called to puts the handset to his ear.
                if (e.Kind == EventKind.CallIn && e.Rounds != Inbound.Ranging && e.X != null)
                {
                    int best = -1;
                    double bd = double.MaxValue;
                    for (int j = 0; j < st.Men.Count; j++)
                    {
                        var o = st.Men[j];
                        if (!o.Alive || o.Side != e.Side || o.High > 0 || !RadioMan(st, o)) continue;
                        double far = (o.X - e.X.Value) * (o.X - e.X.Value) + (o.Z - e.Z.Value) * (o.Z - e.Z.Value);
                        if (far < bd) { bd = far; best = j; }
                    }
                    if (best >= 0 && best < _talkUntil.Length) _talkUntil[best] = e.Tick + (int)(CallSeconds * Tune.TickHz);
                    continue;
                }
                if (e.Kind == EventKind.Reload && e.Id < _reload.Length) { _reload[e.Id] = true; continue; }
                if ((e.Kind == EventKind.GrenadeBlast || e.Kind == EventKind.Shell) && e.X != null)
                {
                    // A burst: the men it does not kill it knocks over, or fills their eyes. (Those it kills are
                    // written after it; a dead man's mark is never read.)
                    for (int j = 0; j < st.Men.Count && j < _shook.Length; j++)
                    {
                        var o = st.Men[j];
                        if (!o.Alive) continue;
                        double bx = o.X - e.X.Value, bz = o.Z - e.Z.Value, b2 = bx * bx + bz * bz;
                        if (b2 < KnockedWithin * KnockedWithin) _shook[j] = 1;
                        else if (b2 < DazedWithin * DazedWithin && _shook[j] == 0) _shook[j] = 2;
                    }
                    continue;
                }
                if ((e.Kind == EventKind.VaultIn || e.Kind == EventKind.VaultOut) && e.Id < _climbUntil.Length)
                {
                    _climbTicks[e.Id] = Gunnery.VaultTicks(st, e.Kind == EventKind.VaultIn, st.Men[e.Id]);
                    _climbUntil[e.Id] = e.Tick + _climbTicks[e.Id];
                    _climbStart[e.Id] = e.Kind == EventKind.VaultIn ? 1 : -1;
                    _climbFrom[e.Id] = _drawn[e.Id];
                    continue;
                }
                if (e.Kind == EventKind.Melee && e.Id < _struck.Length)
                {
                    // A blow: he turns on his man as he would to shoot him.
                    _struck[e.Id] = true;
                    _firedAt[e.Id] = e.Tick;
                    _target[e.Id] = e.Target ?? -1;
                    continue;
                }
                if (e.Kind == EventKind.Kill && e.Id < _fall.Length)
                {
                    // The sim writes a kill straight after the shot, the blow or the
                    // round through another man that made it; a kill with none of
                    // those before it was a shell or a grenade.
                    var prev = _eventCursor > 0 ? st.Events[_eventCursor - 1] : default;
                    bool shot = (prev.Kind == EventKind.Fire || prev.Kind == EventKind.Melee || prev.Kind == EventKind.Through || prev.Kind == EventKind.Stray)
                                && prev.Target == e.Id && prev.Tick == e.Tick;
                    // Which way it threw him: from the man who fired (or, for a round that
                    // had already gone through someone, from that man) across his own facing.
                    _push[e.Id] = 0f;
                    if (shot && prev.Id >= 0 && prev.Id < st.Men.Count && e.Id < _yaw.Length)
                    {
                        var by = st.Men[prev.Id]; var him = st.Men[e.Id];
                        var way = new Vector2((float)(him.X - by.X), (float)-(him.Z - by.Z));
                        float yaw = _yaw[e.Id] * Mathf.Deg2Rad;
                        if (way.sqrMagnitude > 0.01f) _push[e.Id] = Vector2.Dot(way.normalized, new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)));
                        // The round itself, for the hole it makes in him: a shot's or a stray's is the firer's; one that
                        // came through another man is a rifle's.
                        if (prev.Kind != EventKind.Melee && way.sqrMagnitude > 0.01f)
                        {
                            _hitBy[e.Id] = prev.Kind == EventKind.Through ? 1f : CombatView.Calibre(by.Weapon);
                            _hitWay[e.Id] = way.normalized;
                        }
                    }
                    _fall[e.Id] = !shot ? SoldierFigure.Fall.Blast
                                : _moving[e.Id] && _speed[e.Id] > RunAbove ? SoldierFigure.Fall.Running
                                : _moving[e.Id] && _speed[e.Id] > 0.5f ? SoldierFigure.Fall.Walking : SoldierFigure.Fall.Shot;
                    // Strike: burned in the napalm (its Burned event is written just before his Kill).
                    if (prev.Kind == EventKind.Burned && prev.Id == e.Id && prev.Tick == e.Tick) { _burned[e.Id] = true; _fall[e.Id] = SoldierFigure.Fall.Running; continue; }
                    // A burst: where it went off (the shell or the grenade whose event comes before its kills, this tick).
                    if (!shot)
                        for (int k = _eventCursor - 1; k >= 0 && st.Events[k].Tick == e.Tick; k--)
                        {
                            var b = st.Events[k];
                            if ((b.Kind != EventKind.GrenadeBlast && b.Kind != EventKind.Shell && b.Kind != EventKind.TrapSprung) || b.X == null) continue;
                            _burst[e.Id] = new Vector2((float)b.X.Value, (float)b.Z.Value);
                            _blown[e.Id] = true;
                            // (And which way it throws him across his own facing: a burst behind him, forward.)
                            if (e.Id < _yaw.Length)
                            {
                                var man = st.Men[e.Id];
                                var from = new Vector2((float)(man.X - b.X.Value), (float)-(man.Z - b.Z.Value));
                                float facing = _yaw[e.Id] * Mathf.Deg2Rad;
                                if (from.sqrMagnitude > 0.01f) _push[e.Id] = Vector2.Dot(from.normalized, new Vector2(Mathf.Sin(facing), Mathf.Cos(facing)));
                            }
                            break;
                        }
                    // (And with room for it: not thrown into a wall or a bank, if there is more room the other way.)
                    if (e.Id < _yaw.Length) _push[e.Id] = Clear(st, e.Id, _push[e.Id], _fall[e.Id]);
                    continue;
                }
                if (e.Kind != EventKind.Fire || e.Id >= _firedAt.Length) continue;
                _firedAt[e.Id] = e.Tick;
                _target[e.Id] = e.Target ?? -1;
                if (e.Id < _rounds.Length) _rounds[e.Id]++;
                _shot[e.Id] = true;
                _shotRounds[e.Id] = e.Id < st.Men.Count ? CombatView.Rounds(e, st.Men[e.Id]) : 1;
            }
            if (st.Tick != _speedTick)
            {
                int ticks = _speedTick < 0 || st.Tick < _speedTick ? 1 : st.Tick - _speedTick;
                // His speed follows the sim's within a tenth of a second. (Over three tenths, a man who
                // set off slid for half a second before his legs caught up, and one who stopped walked
                // on the spot for most of a second: the motion audit's "standing at rest", skating.)
                float k = 1f - Mathf.Exp(-ticks * (float)Tune.Dt / 0.1f);
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var (dx, dz) = d.LastStep(i);
                    float v = (float)(System.Math.Sqrt(dx * dx + dz * dz) / Tune.Dt);
                    _speed[i] += (v - _speed[i]) * k;
                    _vx[i] += ((float)(dx / Tune.Dt) - _vx[i]) * k;
                    _vz[i] += ((float)(dz / Tune.Dt) - _vz[i]) * k;
                    // Stopped in the sim is stopped: no walking on after the ground has.
                    if (v < 1e-3f) { _speed[i] = 0f; _moving[i] = false; }
                    else if (_moving[i]) { if (_speed[i] < 0.15f) _moving[i] = false; }
                    else if (_speed[i] > 0.35f) _moving[i] = true;
                }
                // Each man's front: the nearest enemy he can see, else up the lane.
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (!m.Alive) continue;
                    double best = FrontRange * FrontRange;
                    // (Up the lane is the way his side goes on this map: on Rice Fields the Americans face west.)
                    float front = Combat.Advance(st, m.Side) > 0 ? 90f : -90f;
                    // Senses: the squad his own is dealing with comes first, in sight or not: a squad
                    // that has gone to ground faces what put it there.
                    int threat = st.Senses && m.Squad < st.Squads.Count ? st.Squads[m.Squad].Threat : -1;
                    bool onThreat = false;
                    int facing = -1;
                    for (int j = 0; j < st.Men.Count; j++)
                    {
                        var o = st.Men[j];
                        if (!o.Alive || o.Side == m.Side) continue;
                        bool theirs = o.Squad == threat;
                        if (!theirs && (!o.Seen || onThreat)) continue;
                        double dx = o.X - m.X, dz = o.Z - m.Z, d2 = dx * dx + dz * dz;
                        if (d2 < 0.01 || d2 >= FrontRange * FrontRange) continue;
                        if (theirs == onThreat && d2 >= best) continue;
                        best = d2; onThreat = theirs; facing = j;
                        front = Mathf.Atan2((float)dx, (float)-dz) * Mathf.Rad2Deg;
                    }
                    _facing[i] = facing;
                    // Hearing (PLAN §12.200): the simulation has him facing a way, sees that way best and is come up on from behind,
                    // so he is drawn facing it: a man seen looking away is looking away, and the one who turns round to a noise is
                    // seen to. His rifle comes up only for a man that way.
                    if (st.Hearing && !m.Held && (m.FaceX != 0 || m.FaceZ != 0))
                    {
                        float faces = Mathf.Atan2((float)m.FaceX, (float)-m.FaceZ) * Mathf.Rad2Deg;
                        if (facing >= 0 && Mathf.Abs(Mathf.DeltaAngle(faces, front)) > 60f) _facing[i] = -1;
                        front = faces;
                    }
                    // He does not swing his whole body for a few degrees: the nearest enemy changing
                    // between two men side by side had him twitching from one to the other.
                    if (Mathf.Abs(Mathf.DeltaAngle(_front[i], front)) > FrontSlack || _front[i] == 0f) _front[i] = front;
                }
                _speedTick = st.Tick;
            }
        }

        /// <summary>The muzzle of a man's rifle, where there is a 3D man to have one.</summary>
        public bool TryMuzzle(int id, out Vector3 p)
        {
            var f = id >= 0 && id < _figures.Count ? _figures[id] : null;
            p = f != null ? f.MuzzlePosition : default;
            // Armour: a carrier's gunner fires its .50, not a rifle he has put away.
            var st = GameRoot.Instance != null && GameRoot.Instance.Driver != null ? GameRoot.Instance.Driver.State : null;
            if (st != null && st.Armour)
            {
                _armour ??= FindAnyObjectByType<ArmourView>();
                if (_armour != null && _armour.Muzzle(st, id, out var gun)) { p = gun; return true; }
            }
            // A mortar set up: its bomb leaves the tube on the ground, not the one he no longer holds.
            if (_sets.TryGetValue(id, out var set) && set.gameObject.activeSelf) { p = set.TransformPoint(MortarMuzzle); return true; }
            return f != null;
        }

        /// <summary>
        /// Where a man is on the screen (sim x and z): where his 3D figure is drawn, which follows
        /// the simulation's place for him by a moment; without a figure, the simulation's place.
        /// Everything drawn about a man (his shadow, his tag, his ring, the round that hits him)
        /// is drawn here, so it is on him.
        /// </summary>
        public (double x, double z) Where(MatchDriver d, int id)
        {
            if (id >= 0 && id < _figures.Count && _figures[id] != null && id < _drawn.Length) return (_drawn[id].x, _drawn[id].y);
            return d.Position(id);
        }

        /// <summary>Where a man's body is, where there is a 3D man (a fallen one lies where his fall took him).</summary>
        public bool TryBody(int id, out Vector3 p)
        {
            var f = id >= 0 && id < _figures.Count ? _figures[id] : null;
            p = f != null ? f.Centre : default;
            return f != null && p != default;
        }

        /// <summary>Where what a burst took off a man lies, once it has landed.</summary>
        public bool TryLimb(int id, out Vector3 p) => TryLimb(id, 0, out p);

        /// <summary>Where the <paramref name="k"/>th part to come off a man lies, once it has landed.</summary>
        public bool TryLimb(int id, int k, out Vector3 p)
        {
            p = default;
            var f = id >= 0 && id < _figures.Count ? _figures[id] : null;
            return f != null && f.TryLimb(k, out p);
        }

        /// <summary>Where the <paramref name="k"/>th part came off him: the stump, as his body lies now.</summary>
        public bool TryStump(int id, int k, out Vector3 p)
        {
            p = default;
            var f = id >= 0 && id < _figures.Count ? _figures[id] : null;
            return f != null && f.TryStump(k, out p);
        }

        private void DrawFigures(MatchDriver d, Ground g)
        {
            var st = d.State;
            Track(d);
            // The men move on match time: still when paused, faster at 3x. A
            // jump (a fast-forward, a capture) settles them where the sim is.
            float now = (float)((st.Tick + d.Alpha) * Tune.Dt);
            bool jump = _matchTime >= 0 && now - _matchTime > 0.5f;
            float dt = _matchTime < 0 || now < _matchTime ? 0f : Mathf.Min(now - _matchTime, 0.25f);
            _matchTime = now;
            while (_figures.Count < st.Men.Count) _figures.Add(null);
            while (_pending.Length < _figures.Count) System.Array.Resize(ref _pending, _figures.Count * 2);
            if (_bornAt.Length < _pending.Length) { System.Array.Resize(ref _bornAt, _pending.Length); System.Array.Resize(ref _ownGait, _pending.Length); System.Array.Resize(ref _settled, _pending.Length); }
            Separate(st, jump ? 1f : dt);
            // A squad that changes what it is doing: one of its men, on a knee and at rest, says so with his hand.
            // Going forward (closing, going in), its second man waves the rest on; gone to ground at first sight of
            // the enemy, its lead man holds them where they are.
            if (_task.Length < st.Squads.Count) { System.Array.Resize(ref _task, st.Squads.Count * 2); System.Array.Resize(ref _signal, st.Squads.Count * 2); }
            for (int s = 0; s < st.Squads.Count; s++)
            {
                var task = st.Squads[s].Task;
                _signal[s] = null;
                if (task == _task[s]) continue;
                if (st.Senses && !jump)
                {
                    if (task == SquadTask.Close || task == SquadTask.Assault) _signal[s] = SoldierFigure.SignalFollow;
                    else if (task == SquadTask.Firefight && _task[s] == SquadTask.Contact) _signal[s] = SoldierFigure.SignalStay;
                }
                _task[s] = task;
            }
            _cam ??= Camera.main;
            float pxPerMetre = _cam != null ? Screen.height / (2f * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) : 1000f;
            int frame = Time.frameCount;
            bool brisk = Time.smoothDeltaTime < BriskFrame;
            int madeNow = 0;
            // The man the soldier's view is over: stepped every frame, whatever the camera makes of him (PLAN §12.142). The
            // camera stands on his figure (SoldierView), and down his sights the lens is at his eye, so the point a man is
            // judged by, his chest, is behind it: he read as off the screen and was moved every fourth frame (sixth when
            // thrifty), and the camera with him. At sixty frames a second that was a picture that moved fifteen times a second
            // ("it feels like we're playing at 15 FPS", the owner, 2026-12-10, with the sniper's scope).
            var rig = GameRoot.Instance != null ? GameRoot.Instance.CameraRig : null;
            int eyeMan = rig != null && rig.SoldierWeight > 0f ? rig.Soldier.Man : -1;
            Drawn = 0;
            Stepped = 0;
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                // A dead man who has fallen and lies still is a mesh where he lies: there is nothing to do for him.
                // (Unless he lay on the tower, and it is going over; or he is still settling onto the ground: Lie.)
                if (!m.Alive && !jump && _figures[i] != null && _figures[i].Baked && _tumbleAt[i] < 0f && Settled(i)) { Drawn++; continue; }
                // (The man the player walks, a tick ahead: where the keys will have him; PLAN §12.169.)
                bool walked = st.Stride && m.Held && m.Alive && m.Climb == 0 && m.High == 0;
                var (x, z) = walked ? d.Ahead(i) : d.Position(i);
                // Clear of the others (Separate, from where they were drawn the frame before).
                if (m.Alive) { x += _sep[i].x; z += _sep[i].y; }
                // Out of the walls: across the lane to the nearer side of any he would be drawn in. (Not moved lying down,
                // where it would be gliding: he got down where he was put.)
                {
                    float want = (float)OutOfWalls(x, z + _wallOff[i], g) + _wallOff[i];
                    bool flat = m.Alive && m.Posture == Posture.Prone;
                    if (jump || _figures[i] == null) _wallOff[i] = want;
                    else if (!flat) _wallOff[i] = Mathf.MoveTowards(_wallOff[i], want, (m.Posture == Posture.Crouched ? KneelAside : 2.5f) * dt);
                    z += _wallOff[i];
                }
                // Armour: out of a carrier's hull, to its nearer side. The simulation lets a man stand where one is, and
                // nothing here kept him out: a VC rifleman was drawn standing in a glacis (a capture, seed 3, tick 1800).
                // Not its gunner, who is in its hatch; the dead stay where they fell.
                if (st.Armour && st.Vehicles.Count > 0)
                {
                    var want = OutOfHulls(st, m.Id, x + _hullOff[i].x, z + _hullOff[i].y) + _hullOff[i];
                    if (jump || _figures[i] == null) _hullOff[i] = want;
                    else if (m.Alive) _hullOff[i] = Vector2.MoveTowards(_hullOff[i], want, 2.5f * dt);
                    x += _hullOff[i].x; z += _hullOff[i].y;
                }
                // Vantage: off the top of a post's ladder he steps over onto its platform; he is not put there.
                bool laddered = m.Alive && m.Climb != 0;
                if (_wasOnLadder[i] && !laddered && m.Alive && m.High > 0 && !jump && i < _drawn.Length)
                {
                    _stepFrom[i] = new Vector2(_drawn[i].x - (float)x, _drawn[i].y - (float)z);
                    _stepLeft[i] = StepOff;
                }
                _wasOnLadder[i] = laddered;
                if (_stepLeft[i] > 0f)
                {
                    _stepLeft[i] = jump || !m.Alive ? 0f : Mathf.Max(0f, _stepLeft[i] - dt);
                    float k = _stepLeft[i] / StepOff;
                    k = k * k * (3f - 2f * k);
                    x += _stepFrom[i].x * k; z += _stepFrom[i].y * k;
                }
                if (m.Alive)
                {
                    // A trench is one man wide: in it he is drawn on its line, and while he
                    // climbs he is carried over its lip (the simulation holds him at the lip
                    // for the climb, then walks him in).
                    _onLine[i] = m.Cover >= 0 && m.Cover < st.Cover.Count && Fieldcraft.Dug(st.Cover[m.Cover]);
                    if (_onLine[i]) z = st.Cover[m.Cover].Z;
                    // A bridge is a deck wide (PLAN §12.119): the simulation carries a man over the river by where he is along
                    // his lane alone, so on a line abreast he can stand a little off the deck's edge (The Dikes: 1.9 m off a
                    // 3.4 m deck, prone and firing), and he was drawn in the river beside it, a rifle firing out of the water.
                    // He is drawn on the deck.
                    if (st.Water && g != null && m.Squad >= 0 && m.Squad < st.Squads.Count && m.High <= 0)
                    {
                        int lane = st.Squads[m.Squad].Lane;
                        if (lane >= 0 && lane < st.Lanes.Length && Water.Carried(st, lane, m.X))
                            foreach (var deck in g.Decks)
                                if (System.Math.Abs(deck.Z - st.Lanes[lane]) < 0.5 && x >= deck.X0 && x <= deck.X1)
                                {
                                    double half = System.Math.Max(0.2, deck.Width * 0.5 - 0.35);
                                    z = System.Math.Max(deck.Z - half, System.Math.Min(deck.Z + half, z));
                                }
                    }
                    float left = _climbUntil[i] - (st.Tick + (float)d.Alpha);
                    bool carried = false;
                    // (Only from somewhere a climb could start: after a jump in time the place he was
                    // last drawn is where he stood many seconds ago, and he was carried seven metres.)
                    if (left > 0 && _climbTicks[i] > 0 && !jump
                        && (_climbFrom[i] - new Vector2((float)x, (float)z)).sqrMagnitude < 9f)
                    {
                        float w = Mathf.SmoothStep(0f, 1f, 1f - left / _climbTicks[i]);
                        x = Mathf.Lerp(_climbFrom[i].x, (float)x, w);
                        z = Mathf.Lerp(_climbFrom[i].y, (float)z, w);
                        carried = true;
                    }
                    var place = new Vector2((float)x, (float)z);
                    var body = _figures[i];
                    if (body == null || jump || carried || _drawn[i] == default) { _drawn[i] = place; _pace[i] = Vector2.zero; }
                    else if (dt > 0f)
                    {
                        // He follows his place. Told to be on his feet and not on them yet, he waits
                        // (unless it has got away from him): nobody is carried along while he gets up.
                        bool getting = m.Posture == Posture.Standing && !body.OnFeet && (place - _drawn[i]).sqrMagnitude < LetGo * LetGo;
                        _drawn[i] = Vector2.SmoothDamp(_drawn[i], place, ref _pace[i], walked ? HeldFollow : Follow, getting ? 0f : walked ? HeldMaxPace : MaxPace, dt);
                    }
                    x = _drawn[i].x; z = _drawn[i].y;
                }
                // He lies where he was drawn when he fell (unless this frame is a jump in time).
                else if (jump || _figures[i] == null || _drawn[i] == default) { _drawn[i] = new Vector2((float)x, (float)z); _pace[i] = Vector2.zero; }
                else { x = _drawn[i].x; z = _drawn[i].y; _pace[i] = Vector2.zero; }
                // Destruction: coming down with the tower, from where he was on it to where he lands.
                float tumbling = -1f;
                if (_tumbleAt[i] >= 0f)
                {
                    float t = now - _tumbleAt[i];
                    var (lx, lz) = d.Position(i);
                    float landY = (float)g.HeightAt(lx, lz);
                    float takes = Carried + Mathf.Sqrt(2f * Mathf.Max(0f, _tumbleFrom[i].y - landY) / 9.81f);
                    if (jump || t < 0f || t >= takes) { _tumbleAt[i] = -1f; _drawn[i] = new Vector2((float)lx, (float)lz); x = lx; z = lz; }
                    else
                    {
                        float k = t / takes;
                        x = Mathf.Lerp(_tumbleFrom[i].x, (float)lx, k * k * (3f - 2f * k));
                        z = Mathf.Lerp(_tumbleFrom[i].z, (float)lz, k * k * (3f - 2f * k));
                        _drawn[i] = new Vector2((float)x, (float)z);
                        _pace[i] = Vector2.zero;
                        float down = Mathf.Max(0f, t - Carried);
                        tumbling = Mathf.Max((float)g.HeightAt(x, z), _tumbleFrom[i].y - 4.905f * down * down);
                    }
                }
                // His legs go when he is drawn moving, and until he has all but stopped. The simulation
                // may have set him off before he is: on his way, he turns to it and takes his rifle down.
                // (A man going down as he arrives finishes his last pace in the going down; only one the
                // simulation is moving on a knee or flat, a sapper coming up bent double, has a gait for it.)
                // (The man the player walks goes faster in the match's time, GameRoot.WalkHaste: his legs are chosen for his own
                // pace and played faster by as much, or his run would be over the fastest his clip may be played, and skate.)
                float haste = st.Possess && m.Held && m.Alive && m.Haste > 0 ? (float)m.Haste : 1f;
                float pace = _pace[i].magnitude / haste;
                // Armour: a carrier's gunner stands in its hatch, facing his gun, and goes where it goes without a step.
                bool mounted = false;
                Vector3 hatch = default, gripL = default, gripR = default;
                float hatchYaw = 0f;
                if (st.Armour && m.Alive) mounted = Hatched(st, m.Id, out hatch, out hatchYaw, out gripL, out gripR);
                if (mounted) { _pace[i] = Vector2.zero; pace = 0f; }
                _going[i] = m.Alive && pace > (_going[i] ? StopBelow : GoAbove) && (m.Posture == Posture.Standing || _moving[i]);
                bool going = _going[i], away = going || (m.Alive && _moving[i]);
                var way = going ? _pace[i] : new Vector2(_vx[i], _vz[i]);
                // His rifle comes up before his first round goes, not with it: his squad is in a fight with an
                // enemy it has in sight, and he is at rest, not hiding from fire, not reloading, with something to
                // fire. (It came up only once he had fired: the first round of every fight left a rifle that was
                // pointing at the ground.)
                var sq = st.Senses && m.Squad < st.Squads.Count ? st.Squads[m.Squad] : null;
                bool ready = m.Alive && !away && sq != null && sq.ThreatSeen && sq.Threat >= 0 && _facing[i] >= 0
                             && (sq.Task == SquadTask.Contact || sq.Task == SquadTask.Firefight || sq.Task == SquadTask.Close || sq.Task == SquadTask.Assault)
                             && m.Pin < Tune.PinStop && m.Climb == 0 && m.Vault == 0 && (!st.Ammo || (m.Rounds > 0 && m.Reloading == 0))
                             && m.Weapon != Weapon.Mortar && m.Weapon != Weapon.M79 && m.Weapon != Weapon.Rpg;
                bool fired = st.Tick - _firedAt[i] <= AimTicks;
                // (Gunnery: nobody fires on the move, and nobody walks with his rifle in his shoulder either.)
                bool aiming = m.Alive && (fired || ready) && (st.Gunnery ? !away : !away || pace < RunAbove);
                // (In the hatch his hands are on his gun's grips, not up in a rifle's aim: SoldierFigure.Grip.)
                if (mounted) aiming = false;
                // (Possess, PLAN §12.108: the man the player walks has his rifle up while the player's sights are, on the move
                // too, and points it where the player aims. The clips are the ones every man aims with: the Aim layer.)
                bool held = st.Possess && m.Held && m.Alive && !mounted;
                // (And from the hip too, PLAN §12.130: in the soldier's view the crosshair is always up, and his gun hung at his
                // side 30 to 60 degrees off it and 27 down, in the clip's carry, until the right button was pressed (the owner,
                // 2026-12-08, "the gun holding issue ... in gta perspective mode"). It is on the crosshair now, at his
                // shoulder, unless he runs, crawls, climbs or changes his magazine.)
                if (held) aiming = m.Sights != Sight.Hip || fired
                                   || (!(away && (m.SteerRun || m.Posture == Posture.Prone)) && m.Climb == 0 && m.Vault == 0
                                       && (!st.Ammo || m.Reloading == 0));
                // Where he looks and points his rifle, in the world's yaw (0 = +z, 90 = +x; the sim's z runs the other way).
                float yaw = _yaw[i];
                int posture = m.Posture == Posture.Prone ? 2 : m.Posture == Posture.Crouched ? 1 : 0;
                if (mounted) posture = 0;
                // (Standing still where he holds, nobody on him and his rifle down, about a third of men are drawn on a knee, by
                // their ids: a squad at a halt stood in a crowd of the same pose (the owner, 2026-12-11). The simulation has him
                // on his feet, and up he gets the moment he moves, aims or is shot at.)
                if (posture == 0 && m.Alive && !away && !aiming && !held && m.High == 0 && m.Climb == 0 && m.Pin < 0.05
                    && Hash(m.Id, 12) < 0.35f && m.Squad < st.Squads.Count && st.Squads[m.Squad].Task != SquadTask.March)
                    posture = 1;
                // (Falling with the tower he is not lying flat in the air: he is thrown, and lies flat once he lands.)
                if (tumbling >= 0f) posture = 0;
                if (m.Alive)
                {
                    int tg = _target[i];
                    if (held && aiming)
                        yaw = Mathf.Atan2((float)(m.AimX - x), (float)-(m.AimZ - z)) * Mathf.Rad2Deg;
                    else if (aiming && fired && tg >= 0 && tg < st.Men.Count)
                    {
                        var (tx, tz) = Where(d, tg);
                        yaw = Mathf.Atan2((float)(tx - x), (float)-(tz - z)) * Mathf.Rad2Deg;
                    }
                    else
                    {
                        // His front is the enemy. He turns to the way he is going when he
                        // is going somewhere: running from the fight, or travelling within
                        // a quarter turn of his front. A few paces sideways or back he
                        // takes as he stands, facing the enemy: the baseline's men spun on
                        // the spot for every one of them.
                        yaw = _front[i];
                        if (away)
                        {
                            float travel = Mathf.Atan2(way.x, -way.y) * Mathf.Rad2Deg;
                            float off = Mathf.Abs(Mathf.DeltaAngle(_front[i], travel));
                            bool fleeing = m.Squad < st.Squads.Count && st.Squads[m.Squad].Order == Order.Fallback;
                            // (Gunnery: a man who is moving is on his feet and going somewhere: he faces it.)
                            _turned[i] = st.Gunnery || fleeing || off < (_turned[i] ? 100f : 70f);
                            if (_turned[i]) yaw = travel;
                        }
                        else _turned[i] = false;
                    }
                }
                var f = _figures[i];
                bool fresh = f == null;
                // (Too many new this frame: this one next frame, or the one after.)
                // (In a browser only: the editor's tests count the men on the field the frame they are raised.)
                if (fresh && !jump && Warmup.Done && CaptureSettings.Active == null && !Application.isEditor && madeNow >= FreshPerFrame) continue;
                if (fresh)
                {
                    madeNow++;
                    var bodies = m.Side == Side.Us ? UsFigures : VcFigures;
                    var made = bodies[(int)(Hash(m.Id, 5) * bodies.Length) % bodies.Length];
                    f = _figures[i] = Instantiate(made, transform);
                    f.Kind = made.name;
                    f.Tempo = 0.95f + 0.1f * Hash(m.Id, 11);
                    f.name = $"man {i}";
                    f.Carry(AudioView.Model(m));
                    if (RadioMan(st, m)) f.WearRadio();
                    // His cloth as worn as his id says: three bodies a side is not three men a side.
                    WearIn(f, m);
                    // His own height (and with it his stride), his own carriage on the march.
                    f.transform.localScale = Vector3.one * FigureSize * (0.95f + 0.09f * Hash(m.Id, 2));
                    f.Carriage = new Vector2(-2f + 8f * Hash(m.Id, 11), -3f + 6f * Hash(m.Id, 12));
                    // His own walk, on the march and at the double, of those there are. The last of the marches is a
                    // man walking with his rifle up: the first man raised of each squad, its point man, has that
                    // one, and nobody else.
                    int marches = f.MarchSpeeds.Length, others = marches >= 3 ? marches - 1 : marches;
                    bool point = m.Id == 0 || st.Men[m.Id - 1].Squad != m.Squad;
                    f.Gait = marches == 0 ? 0 : point && marches >= 3 ? marches - 1 : (int)(Hash(m.Id, 30) * others) % others;
                    f.Pace = f.DoubleSpeeds.Length == 0 ? 0 : (int)(Hash(m.Id, 31) * f.DoubleSpeeds.Length) % f.DoubleSpeeds.Length;
                    _ownGait[i] = f.Gait;
                    // (Raised at the start of a match or by a jump, he has been on the field a while.)
                    _bornAt[i] = jump || st.Tick < 40 ? now - ReadyAfter * Hash(m.Id, 32) : now;
                }
                // On the field a few seconds: his rifle up and his back bent, not a stroll (ReadyAfter). Each man in his own
                // second of it, so a squad does not change step as one.
                {
                    bool settled = m.Alive && now - _bornAt[i] > ReadyAfter * (0.8f + 0.4f * Hash(m.Id, 33));
                    int marchesHad = f.MarchSpeeds.Length;
                    _settled[i] = settled;
                    f.Gait = settled && marchesHad >= 3 ? marchesHad - 1 : _ownGait[i];
                    f.Stoop = jump ? (settled ? ReadyStoop : 0f) : Mathf.MoveTowards(f.Stoop, settled ? ReadyStoop : 0f, ReadyStoop * dt / ReadyEase);
                }
                // His feet. Going somewhere, they face it: turned at most TurnRate degrees a second of match
                // time (a man setting off turns to where he is going at once, not over the first three paces
                // of it). At rest they stay where they are while his upper body turns to his man (SoldierFigure
                // .Twist); only when his man is further round than that do his feet turn, and he steps round.
                float feet = yaw;
                // (Set off by the simulation and still getting up, he is at rest too: he turns to where he is
                // going with his first steps, not on his knees.)
                bool atRest = m.Alive && !going && !fresh && !jump;
                if (atRest)
                {
                    float off = Mathf.DeltaAngle(_yaw[i], yaw);
                    if (Mathf.Abs(off) > f.TwistRoom(posture)) _pivot[i] = true;
                    else if (Mathf.Abs(off) < 4f) _pivot[i] = false;
                    feet = _pivot[i] ? yaw : _yaw[i];
                }
                else _pivot[i] = false;
                // On a post's ladder he faces it: away from the camera, which the ladder is on the side of.
                bool onLadder = m.Alive && m.Climb != 0;
                if (onLadder) { feet = 0f; _pivot[i] = false; }
                float wasYaw = _yaw[i];
                float pivot = posture == 2 ? PronePivotRate : PivotRate;
                _yaw[i] = jump ? feet : Mathf.MoveTowardsAngle(_yaw[i], feet, (onLadder ? 360f : atRest ? pivot : st.Gunnery && going ? RunTurnRate : TurnRate) * dt);
                if (mounted) _yaw[i] = hatchYaw;
                bool stepping = atRest && !mounted && Mathf.Abs(Mathf.DeltaAngle(wasYaw, _yaw[i])) > pivot * dt * 0.25f;
                // What his shuffle round is played at, on his belly and still: his own turn, in degrees a second.
                f.Turning = posture == 2 && atRest && !jump && m.Alive
                    ? Mathf.DeltaAngle(wasYaw, _yaw[i]) / Mathf.Max(1e-4f, dt) : 0f;
                f.Rested = atRest; f.Swung = Mathf.DeltaAngle(wasYaw, _yaw[i]) / Mathf.Max(1e-4f, dt);
                f.Twist(atRest && !mounted ? Mathf.Clamp(Mathf.DeltaAngle(_yaw[i], yaw), -f.TwistRoom(posture), f.TwistRoom(posture)) : 0f);
                // Over a parapet his height takes a moment to follow the ground: he climbs, he does not snap.
                float ground = (float)g.FootAt(x, z);
                // (Killed in the river beside a bridge, under the edge of its deck: what is under the deck, not the deck.)
                if (!m.Alive && !fresh && !jump) ground = (float)Floor(g, x, z, _height[i]);
                // Water: a man killed in the river floats, face down, at its top (one wading walks on its bed, the water
                // to his chest).
                if (!m.Alive)
                {
                    double water = g.WaterAt(x, z);
                    if (!double.IsNaN(water) && water - ground > 0.4) ground = (float)water - 0.12f;
                }
                _height[i] = fresh || jump || !m.Alive ? (m.Alive || fresh || jump ? ground : _height[i])
                                                       : Mathf.MoveTowards(_height[i], ground, ClimbRate * dt);
                // (On a map with a river the dead go with what is under them: up to float, down when the bridge they lay on
                // is gone.)
                if (!m.Alive && !double.IsNaN(g.Params.RiverX0))
                    _height[i] = Mathf.MoveTowards(_height[i], ground, (_height[i] > ground ? 7f : 0.8f) * dt);
                // Vantage: up a post's ladder, or on its platform. (Killed on the ladder, he comes off it.)
                float high = (float)m.High;
                // (Followed a little faster than he climbs, to smooth the simulation's twenty steps a second; more than
                // half a metre behind, as after a long frame, he is put where he is.)
                _high[i] = fresh || jump || (m.Alive && Mathf.Abs(high - _high[i]) > 0.5f) ? high
                         : m.Alive || m.Climb == 0 ? Mathf.MoveTowards(_high[i], high, 1.6f * dt) : Mathf.MoveTowards(_high[i], 0f, 9f * dt);
                if (tumbling >= 0f) { _height[i] = ground; _high[i] = Mathf.Max(0f, tumbling - ground); }
                if (onLadder) f.Twist(0f);
                f.Ladder(onLadder, m.Climb < 0);
                var at = Coords.World(x, z, _height[i] + _high[i]);
                // PLAN §12.3's mitigations 2 and 3: a man small on the screen is
                // stepped every other frame and skinned with two bones a vertex;
                // one off it, every fourth. Staggered by id, so the work is even.
                // (Every other frame only while the frames come fast: at sixty a second
                // that was a man animated thirty times a second.)
                int every = 1;
                bool seenClose = true;
                if (!fresh && !jump && _cam != null)
                {
                    var vp = _cam.WorldToViewportPoint(at + Vector3.up);
                    float px = vp.z > 0.1f ? 1.8f * FigureSize * pxPerMetre / vp.z : 0f;
                    bool seen = vp.z > 0.1f && vp.x > -0.08f && vp.x < 1.08f && vp.y > -0.1f && vp.y < 1.2f;
                    // (Thrifty, QUALITY LOW and AUTO's lower steps: every third frame when small, whatever the pace, and every
                    // sixth off the screen. PLAN §12.82.)
                    bool thrifty = GameSettings.Now.Thrifty;
                    bool always = StepAll || i == eyeMan;
                    every = always ? 1 : !seen ? (thrifty ? 6 : 4) : px < NearPixels && (brisk || thrifty) ? (thrifty ? 3 : 2) : 1;
                    f.Body.quality = px >= NearPixels || always ? SkinQuality.Bone4 : SkinQuality.Bone2;
                    seenClose = px >= NearPixels || always;
                }
                bool step = (frame + i) % every == 0 || tumbling >= 0f;
                // He is moved when he is posed, and not between: moved every frame and posed every
                // other, his body went on without his legs and the foot he had on the ground slid
                // forward and was put back, twenty-five times a second.
                // (Lying, crawling or dead, on the ground under him: Lie. Not in the river, where the dead float; not on a post.
                // At rest on his feet or a knee, set on it where he touches it: Rest.)
                bool lies = (posture == 2 || !m.Alive) && tumbling < 0f && !onLadder && _high[i] < 0.05f && !Floating(g, x, z, _height[i]) && !mounted;
                bool rests = !lies && m.Alive && tumbling < 0f && !onLadder && _high[i] < 0.05f && m.Climb == 0 && !Water.In(st, m) && !mounted;
                // (Armour: in the hatch, his legs in the hull; the gun is the carrier's, so his own is put away.)
                if (mounted) { at = hatch; _height[i] = hatch.y; }
                f.OnGrips = mounted; f.GripAtL = gripL; f.GripAtR = gripR;
                if (f.Rifle != null && m.Alive && m.Weapon == Weapon.M2 && f.Rifle.enabled == mounted) f.Rifle.enabled = !mounted;
                if (!lies) { _settle[i] = Quaternion.identity; _slide[i] = _slideTo[i] = Vector3.zero; _turnOff[i] = Vector3.zero; _layAt[i] = 0f; }
                if (!lies && !rests) _lift[i] = Mathf.MoveTowards(_lift[i], 0f, 2f * dt);
                if (step) f.transform.SetPositionAndRotation(at + _slide[i] + _turnOff[i] + Vector3.up * _lift[i], _settle[i] * Quaternion.Euler(0, _yaw[i], 0));
                // Going over a trench's lip (§12.89): his own crouch, leaned out over the lip with a hand on it
                // (SoldierFigure.Mantle), and no clip. Mixamo's wall climb played here until now — both arms reaching
                // overhead, hand over hand, and clear above a lip that stands at his waist — and it read as a ladder
                // on every map that has a trench. The rise and the travel are the lerp above, as they were.
                bool climbing = m.Alive && st.Tick < _climbUntil[i];
                if (_climbStart[i] != 0) { _climbWay[i] = _climbStart[i]; _climbStart[i] = 0; }
                float climbPace = -1f;
                if (climbing && !jump && m.Alive && _climbTicks[i] > 0)
                {
                    f.ClimbAt = 1f - Mathf.Clamp01((_climbUntil[i] - (st.Tick + (float)d.Alpha)) / _climbTicks[i]);
                    f.ClimbDown = _climbWay[i] > 0;
                    // And his legs carry him over it. The lerp above draws him across the lip whether or not the
                    // simulation has him walking, and the simulation does not: it has him climbing. Left at the gait
                    // that gave, his feet stood still while he crossed a metre of ground, which the motion audit reads
                    // as gliding (Men_walk_where_they_go: it went from 1.6% to 3.5% of the firebase's travel the first
                    // time this was written). So the crossing's own speed is what his gait is played at.
                    float secs = Mathf.Max(0.05f, f.ClimbAt * _climbTicks[i] * (float)Tune.Dt);
                    climbPace = Mathf.Clamp((_climbFrom[i] - new Vector2((float)x, (float)z)).magnitude / secs, 0.4f, 2f);
                }
                else f.ClimbAt = -1f;
                // A still of the crossing for the eye, every man at the same point of it (capture mantle=).
                if (ShowMantle >= 0f && m.Alive) { f.ClimbAt = ShowMantle; f.ClimbDown = false; posture = 1; }
                // His gait, at the speed he is drawn moving at; and turning where he stands, a few steps round.
                float speed = climbPace >= 0f ? climbPace : going ? pace : stepping ? PivotStep[Mathf.Clamp(posture, 0, 2)] : 0f;
                // Stepping back or across while he faces the enemy: the backward clips, not a moonwalk.
                float sideways = 0f;
                f.SideWant = 0f; f.SideCarry = 0f;
                if (going)
                {
                    float travel = Mathf.Atan2(way.x, -way.y) * Mathf.Rad2Deg;
                    float off = Mathf.DeltaAngle(_yaw[i], travel);
                    float along = Mathf.Cos(off * Mathf.Deg2Rad);
                    if (along < -0.3f) speed = -speed;
                    else if (along < 0.3f)
                    {
                        // More than 72 degrees off his front: he goes across it, and used to play his forward walk
                        // at 0.6 while he slid along it — the crab the audit counts (§12.97: 8.1 man-seconds, every
                        // one of them a standing man). His own side step instead, if he has the pair, is on his feet,
                        // and it can carry him at that rate; past that the clip would be stretched further than its
                        // feet survive and the walk is the better lie.
                        float across = Mathf.Sin(off * Mathf.Deg2Rad) * Mathf.Abs(speed);
                        float carries = posture == 0 && f.SideSpeeds.Length == 2
                            ? f.SideSpeeds[across < 0f ? 0 : 1] * Mathf.Max(0.1f, f.transform.lossyScale.y) : 0f;
                        f.SideWant = across; f.SideCarry = carries;
                        if (carries > 0f && Mathf.Abs(across) >= carries * SoldierFigure.ScaleFloor
                                         && Mathf.Abs(across) <= carries * SoldierFigure.ScaleCeiling) sideways = across;
                        else speed *= 0.6f;
                    }
                }
                f.Sideways = sideways;
                int death = (int)(Hash(m.Id, 1) * 16);
                if (m.Alive)
                {
                    // His eyes: on the man he is shooting at, else along his front. Not when he is flat and
                    // hiding from fire, nor at a run (he looks where he is going).
                    Vector3 eyes = at + Vector3.up * (posture == 2 ? 0.35f : posture == 1 ? 1.0f : 1.6f);
                    // (Along his front, and about: each man looks a little to one side and the other, in his own time.)
                    float about = 28f * Mathf.Sin(now * (0.5f + 0.5f * Hash(m.Id, 20)) + 6.28f * Hash(m.Id, 21));
                    Vector3 look = eyes + Quaternion.Euler(0, _front[i] + about, 0) * Vector3.forward * 20f;
                    // What his barrel is brought onto, and his eyes with it: the man he is firing at; before his
                    // first round, the nearest he can see.
                    int tg = _target[i];
                    int onto = !aiming || held ? -1 : fired && tg >= 0 && tg < st.Men.Count ? tg : _facing[i];
                    if (held && aiming)
                    {
                        // (Where the player aims: a man's chest is at the height of a crouch, the ground a metre up.)
                        float under = (float)g.HeightAt(m.AimX, m.AimZ);
                        look = Coords.World(m.AimX, m.AimZ, under + 1.0f);
                        f.Aim(look);
                    }
                    else if (onto >= 0 && onto < st.Men.Count)
                    {
                        var o = st.Men[onto];
                        var (tx, tz) = Where(d, onto);
                        float under = (float)g.HeightAt(tx, tz) + (float)o.High;
                        look = Coords.World(tx, tz, under + 1.0f);
                        f.Aim(Coords.World(tx, tz, under + (o.Posture == Posture.Prone ? 0.3f : o.Posture == Posture.Crouched ? 0.95f : 1.35f)));
                    }
                    else f.Aim(default, false);
                    bool hiding = m.Pin >= Tune.PinStop;
                    bool running = going && pace > RunAbove;
                    // (Kept down by fire he keeps his head down, unless he is behind his sights; and lying flat it stays
                    // low but his eyes are up: he is not face down in the dirt.)
                    f.Look(look, running ? 0f : hiding && !aiming ? (posture == 2 ? 0.75f : 0f) : posture == 0 ? 0.6f : 1f);
                }
                if (_shot[i])
                {
                    int rounds = Mathf.Max(1, _shotRounds[i]);
                    f.Fire(rounds, CombatView.RoundGap(m.Weapon, m.Side, rounds));
                    // A sniper's rifle is a bolt action: he works it after each round (SoldierFigure.Bolt).
                    if (m.Weapon == Weapon.Sniper) f.Bolt();
                    _shot[i] = false;
                }
                // Pinned while still: he flinches (a moving man keeps moving; the clip would slide him).
                // On his feet and on the move, the round makes him jerk and stumble on at his pace (2026-12-07: hit at a run,
                // hit walking with his rifle up, their travel left in the root so he runs on where he is).
                if (_pinnedAt[i])
                {
                    // (Not the man the player walks while his rifle is up: the flinch, on the layer over the aim, put him on a
                    // knee with his rifle upright and threw him on his back as his rounds went, pinned at 1.0 on Broken Arrow,
                    // 2026-12-12.)
                    if (!away && !jump && !(held && aiming)) f.React();
                    else if (away && !jump && posture == 0 && m.Alive && m.Vault == 0 && f.Doing == null)
                        f.Act(pace > 2.2f ? SoldierFigure.HitRun : SoldierFigure.HitWalk, 0.1f);
                    _pinnedAt[i] = false;
                }
                // His reload. With the ammunition rule it is the simulation's: his magazine is empty, or low in a
                // lull, and he does not fire until it is done. Without it, a lull after shooting, for the look of it.
                if (st.Ammo) { if (_reload[i]) { if (m.Alive && !jump) f.Reload(); _reload[i] = false; } }
                else if (m.Alive && !away && _rounds[i] >= ReloadAfter && st.Tick - _firedAt[i] >= LullTicks)
                {
                    f.Reload();
                    _rounds[i] = 0;
                }
                Drawn++;
                if (m.Alive && !jump && !fresh && !mounted)
                {
                    // A burst that did not kill him: over he goes, or he has the dirt out of his eyes (not flat
                    // already, not in the middle of a climb, and nobody rubs his eyes on the move).
                    // (Half the time knocked flat on his face and getting up again, 2026-12-07; the other half thrown over.)
                    // (Not the man the player walks with his rifle up: thrown over as his rounds went, the flash nowhere near
                    // his muzzle, Broken Arrow 2026-12-12, PLAN §12.150. The camera's shake tells him of the burst.)
                    if (held && aiming) { }
                    else if (_shook[i] == 1 && posture != 2 && m.Vault == 0)
                    {
                        if (!(Hash(m.Id + st.Tick, 44) < 0.5f && f.Act(SoldierFigure.KnockDown))) f.Act(SoldierFigure.BlastFall);
                    }
                    else if (_shook[i] == 2 && posture != 2 && !away && m.Vault == 0 && Hash(m.Id + st.Tick, 41) < 0.6f)
                        f.Act(SoldierFigure.RubEyes, 0.15f, posture == 1 ? 0.45f : 0f);
                    // Going to ground at a run: a dive, not a man lowering himself.
                    if (_stood[i] == 0 && posture == 2 && pace > 0.9f && _shook[i] != 1) f.Act(SoldierFigure.Dive, 0.1f);
                    // His squad's signal, if he is the man to give it: on a knee, at rest, his head up.
                    string sign = m.Squad < _signal.Length ? _signal[m.Squad] : null;
                    if (sign != null && posture == 1 && !away && !aiming && m.Pin < Tune.PinDrop && m.Rank == (sign == SoldierFigure.SignalFollow ? 1 : 0))
                    {
                        // The lead man holding them where they are points out what he has seen half the time (2026-12-07).
                        if (!(sign == SoldierFigure.SignalStay && Hash(m.Id + st.Tick, 45) < 0.5f && f.Act(SoldierFigure.KneelPoint, 0.2f))) f.Act(sign, 0.2f);
                    }
                    // Going in, the leader on his feet sends them on with his arm (2026-12-07).
                    else if (sign == SoldierFigure.SignalFollow && posture == 0 && !away && !aiming && m.Rank == 0 && m.Pin < Tune.PinDrop)
                        f.Act(SoldierFigure.Charge, 0.2f);
                    // Standing about, out of the fight: now and then he looks behind him, or at his rifle.
                    if (posture == 0 && !away && !aiming && m.Pin < 0.05 && f.Doing == null && (!st.Senses || st.Squads[m.Squad].Task == SquadTask.March))
                    {
                        int turn = (int)(now / 5f) + m.Id * 7;
                        if (turn != _idled[i]) { _idled[i] = turn; if (Hash(m.Id + turn, 42) < 0.3f) f.Act(Hash(m.Id + turn, 43) < 0.65f ? SoldierFigure.LookAbout : SoldierFigure.Inspect, 0.3f); }
                    }
                }
                _shook[i] = 0;
                _stood[i] = (sbyte)posture;
                MortarStand(st, m, f, f.transform.position, g);
                bool talking = m.Alive && i < _talkUntil.Length && st.Tick < _talkUntil[i];
                f.Talk(talking);
                if (talking) Talking = i; else if (Talking == i) Talking = -1;
                if (_threw[i]) { if (!jump) f.Throw(Ordnance.Get(_stone[i] ? Ordnance.Kind.Stone : _bag[i] ? Ordnance.Kind.Satchel : m.Side == Side.Us ? Ordnance.Kind.Lemon : Ordnance.Kind.Stick), _moving[i] && _speed[i] > RunAbove); _threw[i] = _bag[i] = _stone[i] = false; }
                if (_struck[i]) { if (!jump) f.Strike((int)(Hash(m.Id + st.Tick, 6) * 2)); _struck[i] = false; }
                // Burned: what is left of him is black.
                if (_burned[i] && !m.Alive) { f.Char(); _burned[i] = false; }
                // A burst killed him: it throws him, and close enough may take a limb off him.
                if (_blown[i] && !m.Alive)
                {
                    _blown[i] = false;
                    var from = Coords.World(_burst[i].x, _burst[i].y, at.y);
                    var flung = at - from; flung.y = 0;
                    float far = flung.magnitude;
                    if (!jump && far < ThrowWithin)
                    {
                        flung = far > 0.05f ? flung / far : Quaternion.Euler(0, 360f * Hash(m.Id, 13), 0) * Vector3.forward;
                        float near = 1f - far / ThrowWithin;
                        bool gore = GameRoot.Instance == null || GameRoot.Instance.Settings == null || GameRoot.Instance.Settings.Gore;
                        f.Blown(flung * (0.5f + 2.6f * near * (0.7f + 0.6f * Hash(m.Id, 14))), 0.2f + 0.8f * near);
                        // (One part of him, seven times in ten; close to it two, and closer three: an arm, a leg, his head.)
                        int parts = far < ThreeOffWithin ? 3 : far < TwoOffWithin ? 2 : 1;
                        for (int k = 0; k < parts && gore && far < SeverWithin; k++)
                        {
                            if (Hash(m.Id, 15 + 20 * k) >= SeverChance) continue;
                            var thrown = Quaternion.Euler(0, (k == 0 ? 0f : k == 1 ? 50f : -65f), 0) * flung;
                            f.Sever((int)(Hash(m.Id, 16 + 20 * k) * 97), thrown * (2.5f + 3f * Hash(m.Id, 17 + 20 * k)) + Vector3.up * (3.5f + 2.5f * Hash(m.Id, 18 + 20 * k))
                                                                        + Vector3.Cross(Vector3.up, thrown) * (2f * Hash(m.Id, 19 + 20 * k) - 1f));
                        }
                        // And what its splinters did to the rest of him.
                        if (gore && !fresh && far < SeverWithin)
                        {
                            f.Wound(flung, 0.09f, (int)(Hash(m.Id, 51) * 1000));
                            if (far < TwoOffWithin) f.Wound(Quaternion.Euler(0, 35f, 0) * flung, 0.1f, (int)(Hash(m.Id, 52) * 1000));
                        }
                    }
                }
                // A round killed him: the hole it went in by, and the bigger one it came out by. A heavy round may take
                // a part of him with it: his head, a forearm, a lower leg.
                if (_hitBy[i] > 0f && !m.Alive)
                {
                    float cal = _hitBy[i];
                    _hitBy[i] = 0f;
                    // (A man first drawn as he dies has not been posed: nothing to find his skin by. With the setting
                    // off, none of it.)
                    bool bloody = GameRoot.Instance == null || GameRoot.Instance.Settings == null || GameRoot.Instance.Settings.Gore;
                    if (!jump && !fresh && bloody)
                    {
                        var along = new Vector3(_hitWay[i].x, 0, _hitWay[i].y);
                        f.Wound(along, 0.045f + 0.035f * cal, (int)(Hash(m.Id, 44) * 1000));
                        // (A belt-fed gun's burst puts two rounds in him.)
                        if (cal >= HeavyRound && cal < 1.7f) f.Wound(Quaternion.Euler(0, 12f, 0) * along, 0.045f + 0.035f * cal, (int)(Hash(m.Id, 53) * 1000));
                        if (cal >= HeavyRound)
                        {
                            float roll = Hash(m.Id, 45), head = cal >= 1.7f ? HeadOffSniper : HeadOffGun;
                            var up = Vector3.up * (2.2f + 1.8f * Hash(m.Id, 47));
                            var aside = Vector3.Cross(Vector3.up, along) * (1.6f * Hash(m.Id, 48) - 0.8f);
                            if (roll < head) f.Sever("head", along * (1.5f + 2.5f * Hash(m.Id, 46)) + up + aside);
                            else if (roll < head + LimbOffRound)
                                f.Sever(new[] { "lowerarm_l", "lowerarm_r", "calf_l", "calf_r" }[(int)(Hash(m.Id, 49) * 4) % 4], along * (2f + 2f * Hash(m.Id, 46)) + up + aside);
                        }
                    }
                }
                // Destruction: thrown off the tower he falls flailing (the falling clip), and dies, or lands hurt, as he
                // strikes the ground, not in the air.
                bool flying = tumbling >= 0f && _high[i] > 0.3f;
                f.Hold(flying ? SoldierFigure.Held.Falling : SoldierFigure.Held.None);
                bool dead = !m.Alive && !flying;
                // (?trace=1: the walked man's figure as it is told, for the Shoot hook's frozen round, PLAN §12.150.)
                if (held && SoldierLook.Trace) HeldTold = $"posture {posture} aiming {aiming} away {away} going {going} sights {m.Sights} pin {m.Pin:F2} reloading {m.Reloading} climb {m.Climb} vault {m.Vault} sim {m.Posture} aimW {f.AimWeight:F2} doing {f.Doing ?? "-"} tumbling {tumbling:F2} react {f.ReactNow}";
                if (fresh || jump)
                {
                    f.Settle(speed, posture, aiming, dead, death, _fall[i], _push[i]);
                    // (Not all in step: each man a part of a second into his idle and his stride.)
                    if (fresh) f.Offbeat(1.7f * Hash(m.Id, 10));
                    _pending[i] = 0; Stepped++; continue;
                }
                _pending[i] += dt;
                if (!step) continue;
                // The ground's grade the way he is going (a hill, a bank, a crater's lip): his gait for a slope, how he leans
                // into it, his stride on it; and his feet put on the ground one by one where they can be seen (§12.87).
                if (going && _pace[i].sqrMagnitude > 0.01f)
                {
                    var u = _pace[i].normalized;
                    f.Grade = (float)(g.HeightAt(x + u.x * 0.6, z + u.y * 0.6) - g.HeightAt(x - u.x * 0.6, z - u.y * 0.6)) / 1.2f;
                    f.Going = new Vector3(u.x, 0f, -u.y);
                }
                else { f.Grade = 0f; f.Going = Vector3.zero; }
                _floorGround = g;
                f.FloorAt = _floorAt ??= FloorAtWorld;
                f.PlaceFeetOn = !NoFeet && seenClose && rests && posture <= 1;
                f.PlaceLegsOn = !NoFeet && seenClose && lies && m.Alive;
                f.Haste = going ? haste : 1f;
                f.Step(_pending[i], speed, posture, aiming, dead, death, _fall[i], _push[i]);
                _pending[i] = 0;
                Stepped++;
                _lying[i] = lies;
                if (lies) Lie(i, f, g, dt * every, !m.Alive);
                else if (rests) Rest(i, f, g, dt * every, posture, going, f.FeetPlaced);
            }
        }

        private readonly List<(int id, Vector2 a, Vector2 b, float r, bool fixedPlace)> _bodies = new List<(int, Vector2, Vector2, float, bool)>();
        private Vector2[] _sepWant = new Vector2[0];
        /// <summary>Who is stepping out of the walked man's way this frame (MatchOptions.Stride), and how quick (m/s, drawn).</summary>
        private bool[] _aside = new bool[0];
        public const float StepAside = 3.5f;

        /// <summary>Whether he is drawn on his way (his legs going), as of the frame before.</summary>
        private bool Going(int i) => i < _going.Length && _going[i] || i < _moving.Length && _moving[i];

        /// <summary>Each man's body on the ground as drawn last frame, and how far aside each living man goes to be clear of the rest.</summary>
        private void Separate(SimState st, float dt)
        {
            int n = Mathf.Min(st.Men.Count, Mathf.Min(_drawn.Length, _figures.Count));
            if (_sep.Length < n) return;
            if (_sepWant.Length < n) System.Array.Resize(ref _sepWant, n);
            _bodies.Clear();
            _pressing.Clear();
            for (int i = 0; i < n; i++)
            {
                _sepWant[i] = Vector2.zero;
                var f = _figures[i];
                if (f == null || _drawn[i] == default) continue;
                var m = st.Men[i];
                if (!m.Alive || m.High > 0 || m.Climb != 0) { if (!m.Alive && f.Animator != null) Dead(i, f, m.High == 0); continue; }
                // (Armour: nobody is pressed out of a carrier's hatch, nor pressed by the man in it.)
                if (st.Armour && Hatched(st, m.Id, out _, out _)) continue;
                var at = _drawn[i];
                if (m.Posture == Posture.Prone && f.Down && f.Animator != null)
                {
                    // (Lying, his length, by his bones: his body lies off his feet's place, as a fall's does.)
                    int before = _bodies.Count;
                    Dead(i, f, true);
                    if (_bodies.Count > before) _bodies[before] = (i, _bodies[before].a, _bodies[before].b, _bodies[before].r, false);
                }
                // (The man the player walks is not pressed: the camera is over his shoulder and he goes where the keys say,
                // MatchOptions.Stride. The others step out of his way; PLAN §12.169.)
                else _bodies.Add((i, at, at, m.Posture == Posture.Crouched ? 0.3f : 0.26f, st.Stride && m.Held));
            }
            for (int j = 0; j < _bodies.Count; j++)
                for (int k = j + 1; k < _bodies.Count; k++)
                {
                    var p = _bodies[j]; var q = _bodies[k];
                    if (p.fixedPlace && q.fixedPlace) continue;
                    if ((p.a - q.a).sqrMagnitude > 9f) continue;
                    Closest(p.a, p.b, q.a, q.b, out var cp, out var cq);
                    var gap = cp - cq;
                    float d = gap.magnitude, over = p.r + q.r - d;
                    // (Two men up on their feet or a knee keep a little room between them, not only clear of each other: a
                    // squad drawn shoulder to shoulder read as a crowd over a man's shoulder (the owner, 2026-12-11). Drawn only;
                    // the simulation's places are its own, and the crosshair finds a man where he is drawn.)
                    bool walked = st.Stride && (p.fixedPlace && st.Men[p.id].Held || q.fixedPlace && st.Men[q.id].Held);
                    // (Who is on his way: a man moved while he stands still glides, legs still, so the one walking takes the
                    // step aside in his stride, and two men both at rest are only kept out of each other, not apart: the
                    // Razorback's audit, standing men moved at a quarter of a metre a second with nothing walking them, PLAN §12.172.)
                    bool goesP = Going(p.id), goesQ = Going(q.id);
                    bool upright = p.a == p.b && q.a == q.b && (walked || !p.fixedPlace && !q.fixedPlace) && (walked || goesP || goesQ);
                    if (upright) over = Mathf.Max(over, (KeepApart - d) * (walked ? 1f : 0.5f));
                    if (over <= 0f) continue;
                    var away = d > 1e-4f ? gap / d : new Vector2(0f, p.id < q.id ? 1f : -1f);
                    float shareP = q.fixedPlace ? 1f : p.fixedPlace ? 0f : goesP == goesQ ? 0.5f : goesP ? 1f : 0f;
                    if (!p.fixedPlace) _sepWant[p.id] += away * over * shareP;
                    if (!q.fixedPlace) _sepWant[q.id] -= away * over * (1f - shareP);
                    if (walked) { if (_aside.Length < n) System.Array.Resize(ref _aside, n); _aside[p.fixedPlace ? q.id : p.id] = true; }
                }
            for (int i = 0; i < n; i++)
            {
                // (Put clear on his feet, walking up; a little on a knee, or crawling; lying still not at all: moved then, he
                // glides.)
                var m = st.Men[i];
                bool crawling = m.Posture == Posture.Prone && i < _moving.Length && _moving[i];
                if (!m.Alive || (m.Posture == Posture.Prone && !crawling)) continue;
                float rate = crawling ? 0.25f : m.Posture == Posture.Crouched ? KneelAside : 1.2f;
                // (Out of the walked man's way as quick as he comes on: he runs at 3.3 m/s.)
                if (i < _aside.Length && _aside[i]) { rate = Mathf.Max(rate, StepAside); _aside[i] = false; }
                var want = _sep[i] + _sepWant[i];
                if (want.magnitude > SeparateMost) want = want.normalized * SeparateMost;
                // (Back to where the simulation has him when there is room: on his way, in his stride. Standing still, he is left
                // where he was put, which is a few centimetres from his place, not a glide back to it.)
                if (_sepWant[i] == Vector2.zero) want = Going(i) ? Vector2.MoveTowards(_sep[i], Vector2.zero, 0.3f * dt) : _sep[i];
                _sep[i] = Vector2.MoveTowards(_sep[i], want, rate * dt);
            }
            Press();
        }

        // --- the grass pressed flat under them (LOV/Foliage) --------------------------------------------------------
        private const int PressMost = 48;
        private readonly Vector4[] _press = new Vector4[PressMost];
        private readonly List<(float far, Vector4 line)> _pressing = new List<(float, Vector4)>();
        private static readonly int PressId = Shader.PropertyToID("_LOV_Press"), PressCountId = Shader.PropertyToID("_LOV_PressCount");

        /// <summary>
        /// The bodies on the ground, for the low plants to lie flat under (the owner, 2026-10-19: soldiers clipping "with
        /// other textures, when prone"): each a line from the head to the feet in the world, the nearest the camera first.
        /// </summary>
        private void Press()
        {
            if (_pressing.Count > PressMost) _pressing.Sort((p, q) => p.far.CompareTo(q.far));
            int n = Mathf.Min(PressMost, _pressing.Count);
            for (int k = 0; k < PressMost; k++) _press[k] = k < n ? _pressing[k].line : Vector4.zero;
            Shader.SetGlobalVectorArray(PressId, _press);
            Shader.SetGlobalFloat(PressCountId, n);
        }

        /// <summary>A man's body lying on the ground, from his bones (he lies where his fall took him): the dead are not moved for anyone.</summary>
        private void Dead(int i, SoldierFigure f, bool presses)
        {
            var hips = f.Animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            if (hips == null || head == null) return;
            var a = new Vector2(head.position.x, (float)Coords.SimZ(head.position.z));
            var h = new Vector2(hips.position.x, (float)Coords.SimZ(hips.position.z));
            _bodies.Add((i, a, h + (h - a) * 0.9f, 0.22f, true));
            // (The grass under him lies flat: on the ground, not on the tower.)
            if (!presses) return;
            Vector2 hw = new Vector2(head.position.x, head.position.z), bw = new Vector2(hips.position.x, hips.position.z);
            var feet = bw + (bw - hw) * 0.9f;
            var eye = Camera.main;
            float far = eye != null ? Mathf.Abs(bw.x - eye.transform.position.x) : 0f;
            _pressing.Add((far, new Vector4(hw.x, hw.y, feet.x, feet.y)));
        }

        /// <summary>How far a body lying from a to b (the simulation's x and z) is into the others lying down (Separate's), metres.</summary>
        private float Into(int id, Vector2 a, Vector2 b)
        {
            float most = 0f;
            foreach (var q in _bodies)
            {
                if (q.id == id || q.a == q.b || (q.a - a).sqrMagnitude > 9f) continue;
                Closest(a, b, q.a, q.b, out var ca, out var cb);
                most = Mathf.Max(most, 0.22f + q.r - (ca - cb).magnitude);
            }
            return most;
        }

        /// <summary>The nearest points of two segments in the plane (sampled finely enough for bodies).</summary>
        private static void Closest(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, out Vector2 ca, out Vector2 cb)
        {
            float best = float.MaxValue;
            ca = a0; cb = b0;
            for (int s = 0; s <= 6; s++)
            {
                var p = Vector2.Lerp(a0, a1, s / 6f);
                var ab = b1 - b0;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - b0, ab) / ab.sqrMagnitude);
                var q = b0 + ab * t;
                float d = (p - q).sqrMagnitude;
                if (d < best) { best = d; ca = p; cb = q; }
            }
        }

        /// <summary>
        /// How far across the lane a man at (x, z) must go to be out of every wall (CoverView.Walls): nothing, if he is in
        /// none. To its nearer side; given the ground, not down into a trench beside it if the other side is not one.
        /// </summary>
        private static double OutOfWalls(double x, double z, Ground g = null)
        {
            var cv = GameRoot.Instance != null ? GameRoot.Instance.CoverView : null;
            if (cv == null) return 0;
            foreach (var (x0, x1, wz, half) in cv.Walls)
            {
                if (x < x0 - WallRoom || x > x1 + WallRoom) continue;
                double reach = half + WallRoom, dz = z - wz;
                if (System.Math.Abs(dz) >= reach) continue;
                double near = (dz >= 0 ? reach : -reach) - dz, far = (dz >= 0 ? -reach : reach) - dz;
                if (g != null)
                {
                    double here = g.FootAt(x, z);
                    if (g.FootAt(x, z + near) < here - 0.3 && g.FootAt(x, z + far) >= here - 0.3) return far;
                }
                return near;
            }
            return 0;
        }

        /// <summary>
        /// Which way a man killed falls, given the room there is (W3 C: the dead were drawn with their heads in a wall of
        /// bags, or a metre into the bank behind them): a fall that would put him into a wall or into ground a knee's height
        /// over where he stood goes the other way, if there is more room that way. A death thrown by a burst goes furthest.
        /// </summary>
        private float Clear(SimState st, int id, float push, SoldierFigure.Fall fall)
        {
            var g = GameRoot.Instance != null ? GameRoot.Instance.Ground : null;
            if (g == null) return push;
            var m = st.Men[id];
            float yaw = _yaw[id] * Mathf.Deg2Rad;
            // (His facing in the simulation's x and z: the world's z turned over.)
            double fx = Mathf.Sin(yaw), fz = -Mathf.Cos(yaw);
            float need = fall == SoldierFigure.Fall.Blast ? 3.5f : 2f;
            float ahead = Room(g, m.X, m.Z, fx, fz, need), behind = Room(g, m.X, m.Z, -fx, -fz, need);
            if (push > 0.2f) return ahead >= need || behind <= ahead ? push : -Mathf.Max(0.6f, push);
            if (push < -0.2f) return behind >= need || ahead <= behind ? push : Mathf.Max(0.6f, -push);
            // (Hit from the side, or by a burst nobody placed: his own fall, unless it has no room one way.)
            if (ahead < need && behind > ahead) return -0.6f;
            if (behind < need && ahead > behind) return 0.6f;
            return push;
        }

        /// <summary>How far from (x, z) along (dx, dz) a fallen man has, up to <paramref name="most"/> metres: to a wall, or to ground a knee's height up.</summary>
        private static float Room(Ground g, double x, double z, double dx, double dz, float most)
        {
            double floor = g.FootAt(x, z);
            for (float d = 0.5f; d <= most; d += 0.25f)
            {
                double px = x + dx * d, pz = z + dz * d;
                if (g.FootAt(px, pz) - floor > 0.45 || OutOfWalls(px, pz) != 0) return d - 0.25f;
            }
            return most;
        }

        /// <summary>
        /// For the tests: how far from where the simulation has man <paramref name="i"/> the view has put him on purpose
        /// (W3 C), in the simulation's x and z: aside from the others (the living) and out of the walls.
        /// </summary>
        public Vector2 PutAside(int i, bool alive)
        {
            if (i < 0 || i >= _lift.Length) return Vector2.zero;
            var aside = (alive ? _sep[i] : Vector2.zero) + new Vector2(0f, _wallOff[i]) + (i < _hullOff.Length ? _hullOff[i] : Vector2.zero);
            // (On a trench's line he is drawn where it is across the lane: put aside along it, never across. Reported across
            // as well, a man in a trench by a wall was looked for on its lip, 0.75 m off and 1.3 m higher, in one match in
            // three. PLAN §12.129.)
            if (alive && i < _onLine.Length && _onLine[i]) aside.y = 0f;
            return aside;
        }

        /// <summary>How far a man at (x, z) has to be moved to be out of every carrier's hull, and a hand's breadth clear (sim x, z).</summary>
        private static Vector2 OutOfHulls(SimState st, int man, double x, double z)
        {
            const double clear = 0.3;
            double hl = ArmourView.HalfLength + clear, hw = ArmourView.HalfWidth + clear;
            var push = Vector2.zero;
            foreach (var v in st.Vehicles)
            {
                if (v.Gunner == man && !v.Destroyed) continue;
                double dx = x + push.x - v.X, dz = z + push.y - v.Z;
                if (System.Math.Abs(dx) >= hl || System.Math.Abs(dz) >= hw) continue;
                // (Out the nearer way: across it, or off an end.)
                if (hw - System.Math.Abs(dz) <= hl - System.Math.Abs(dx)) push.y += (float)((dz >= 0 ? 1 : -1) * hw - dz);
                else push.x += (float)((dx >= 0 ? 1 : -1) * hl - dx);
            }
            return push;
        }

        /// <summary>And, from there, how he is laid on the ground: slid, turned about his body, lifted or let down (the world's metres).</summary>
        public Vector3 Laid(int i) => i < 0 || i >= _lift.Length ? Vector3.zero : _slide[i] + _turnOff[i] + Vector3.up * _lift[i];

        /// <summary>For the clip audit: how far a man lying down has been lifted (negative: let down) onto the ground.</summary>
        public float LiftOf(int i) => i >= 0 && i < _lift.Length ? _lift[i] : 0f;

        /// <summary>Whether he was laid on the ground as he was last drawn (Lie ran for him), for the tests.</summary>
        public bool LyingOf(int i) => i >= 0 && i < _lying.Length && _lying[i];

        /// <summary>How far he must be lifted (or let down, negative) for nothing of him to be in the ground, for the tests.</summary>
        public float NeedOf(SoldierFigure f, Ground g) => Need(f, g);

        /// <summary>
        /// How far each part of a man lying down reaches below its bone (metres, at the size he is drawn): his skin; and
        /// whether it is a limb, which may go a little into a bank (LimbIn) before the whole of him is lifted for it. (Lifted
        /// clear for a foot on a dike, a man killed across a paddy's step lay with his middle in the air over the lower one.)
        /// </summary>
        private static readonly (HumanBodyBones bone, float skin, bool limb)[] Lying =
        {
            (HumanBodyBones.Head, 0.085f, false), (HumanBodyBones.Chest, 0.10f, false), (HumanBodyBones.Hips, 0.09f, false),
            (HumanBodyBones.LeftUpperArm, 0.06f, false), (HumanBodyBones.RightUpperArm, 0.06f, false),
            (HumanBodyBones.LeftUpperLeg, 0.07f, false), (HumanBodyBones.RightUpperLeg, 0.07f, false),
            (HumanBodyBones.LeftHand, 0.03f, true), (HumanBodyBones.RightHand, 0.03f, true),
            (HumanBodyBones.LeftLowerLeg, 0.045f, true), (HumanBodyBones.RightLowerLeg, 0.045f, true),
            (HumanBodyBones.LeftFoot, 0.045f, true), (HumanBodyBones.RightFoot, 0.045f, true),
        };
        public const float LimbIn = 0.025f;
        /// <summary>
        /// And how far a living man's may be while his legs are bent to the ground by themselves (SoldierFigure.PlaceLegs): his
        /// legs do not hold him up at all. (His hands, a hand's breadth in at first: every man lying down sank 5 cm to his wrists.)
        /// </summary>
        public const float KneeIn = 0.04f, FootIn = 0.10f;
        private static float In(SoldierFigure f, HumanBodyBones bone, bool limb) =>
            !limb ? 0f : !f.LegsPlaced ? LimbIn : bone == HumanBodyBones.LeftFoot || bone == HumanBodyBones.RightFoot ? FootIn
            : bone == HumanBodyBones.LeftLowerLeg || bone == HumanBodyBones.RightLowerLeg ? KneeIn : LimbIn;

        /// <summary>A man on his feet or a knee, where he touches the ground: his feet, and on a knee his knees.</summary>
        private static readonly (HumanBodyBones bone, float skin, bool limb)[] Standing =
        {
            (HumanBodyBones.LeftFoot, 0.045f, false), (HumanBodyBones.RightFoot, 0.045f, false),
            (HumanBodyBones.LeftToes, 0.02f, false), (HumanBodyBones.RightToes, 0.02f, false),
        };
        private static readonly (HumanBodyBones bone, float skin, bool limb)[] Kneeling =
        {
            (HumanBodyBones.LeftFoot, 0.045f, false), (HumanBodyBones.RightFoot, 0.045f, false),
            (HumanBodyBones.LeftLowerLeg, 0.045f, false), (HumanBodyBones.RightLowerLeg, 0.045f, false),
        };
        private static readonly (HumanBodyBones bone, float skin, bool limb)[] Knees =
        {
            (HumanBodyBones.LeftLowerLeg, 0.045f, false), (HumanBodyBones.RightLowerLeg, 0.045f, false),
        };

        /// <summary>The floor under a point in the world, for a man's feet (SoldierFigure.FloorAt): the ground being drawn, or a bridge's deck.</summary>
        public float FloorAtWorld(Vector3 p) => (float)Floor(_floorGround, p.x, Coords.SimZ(p.z), p.y);
        /// <summary>The men's feet left where their clips have them, not put on the ground (the motion audit's before, and the frame-time probe's off=feet).</summary>
        public static bool NoFeet;

        /// <summary>Every man on his feet put at this point of the crossing of a trench's lip, 0 to 1, for a still of it
        /// (capture mantle=; below 0, off). §12.89's before and after, as NoFeet is §12.87's.</summary>
        public static float ShowMantle = -1f;
        private Ground _floorGround;
        private System.Func<Vector3, float> _floorAt;

        /// <summary>Is (x, z) in water deep enough that the dead float in it (as drawn: RiverView)? (At y: under a bridge's deck, the water under it.)</summary>
        private static bool Floating(Ground g, double x, double z, double y)
        {
            double w = g.WaterAt(x, z);
            return !double.IsNaN(w) && w - Floor(g, x, z, y) > 0.4;
        }

        /// <summary>The ground under something at height y over (x, z): a bridge's deck if it is on it or above it, what is under the deck if it is half a metre or more below.</summary>
        private static double Floor(Ground g, double x, double z, double y)
        {
            double foot = g.FootAt(x, z);
            if (y > foot - 0.5) return foot;
            double under = g.HeightAt(x, z);
            return foot > under + 0.3 ? under : foot;
        }

        /// <summary>
        /// A man lying down, from the pose he is in now: the slope of the ground under him where his body is (not where
        /// his feet would be standing: a death throws him a metre or two), and how far he is into it, or above it. The
        /// next time he is posed he is tilted to it (at most LieTilt) and lifted or let down by that much.
        /// </summary>
        private void Lie(int i, SoldierFigure f, Ground g, float dt, bool dead)
        {
            var a = f.Animator;
            if (a == null) return;
            var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            var head = a.GetBoneTransform(HumanBodyBones.Head);
            var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || head == null || lf == null || rf == null) return;
            // (Only once he is down: going down, or a death not yet played out, his hips are still over his feet, and let
            // down then he went into the ground on his way to it.)
            // (His hips from his root as he would lie untilted: the tilt turns him about them.)
            var was = _settle[i];
            var hipsFlat = Quaternion.Inverse(was) * (hips.position - f.transform.position);
            if (!f.Down)
            {
                _layAt[i] = 0f;
                _settle[i] = Quaternion.RotateTowards(_settle[i], Quaternion.identity, 90f * dt);
                _turnOff[i] = dead ? hipsFlat - _settle[i] * hipsFlat : Vector3.zero;
                // (Falling, a dead man is lifted out of what he would go through, quickly: thrown by a burst out of a
                // trench, or back against a bank, he went through the earth. Never let down: that waits until he is down.
                // A man going down onto a slope, his head and hands reaching into it, is lifted too, gently and a little: lifted
                // all the way he rose most of a metre on his way down, and sank again once he lay along it.)
                float rise = Need(f, g);
                _lift[i] = rise > 0.05f ? Mathf.MoveTowards(_lift[i], Mathf.Min(_lift[i] + rise, dead ? LieMost : 0.3f), (dead ? 6f : 2f) * dt)
                                        : dead ? _lift[i] : Mathf.MoveTowards(_lift[i], 0f, LieRate * dt);
                return;
            }
            // Along his body and across it.
            Vector3 along = head.position - (lf.position + rf.position) * 0.5f;
            along.y = 0f;
            if (along.sqrMagnitude < 0.09f) { along = f.transform.forward; along.y = 0f; }
            along.Normalize();
            var across = Vector3.Cross(Vector3.up, along);
            var slideBefore = _slide[i];
            // Where he lies on one level, clear of the walls and of the other bodies: of a few places a pace or less forward or
            // back, or half a pace aside, the one where his middle is nearest the ground under it once nothing of him is in
            // it (the nearest to where he is, of equals). Eased there, as a body settling.
            // (The dead only: a living man moved along the ground while he lies there glides, legs still: the motion
            // audit's "gliding". He lies as he went down.)
            if (dead && _matchTime >= _layAt[i])
            {
                float size = f.transform.lossyScale.y / FigureSize, best = float.MaxValue;
                Vector3 pick = Vector3.zero;
                var feetAt = (lf.position + rf.position) * 0.5f;
                foreach (var (d, w) in Slides)
                {
                    var off = along * d + across * w;
                    float lift = Need(f, g, null, off);
                    if (float.IsInfinity(lift)) continue;
                    var h = hips.position + off;
                    float over = h.y + lift - (float)Floor(g, h.x, Coords.SimZ(h.z), h.y) - 0.2f * size;
                    float score = Mathf.Max(0f, over) + 0.12f * Mathf.Sqrt(d * d + w * w);
                    // (In a wall of bags, or through another man lying there.)
                    var hp = head.position + off;
                    if (OutOfWalls(hp.x, Coords.SimZ(hp.z)) != 0 || OutOfWalls(h.x, Coords.SimZ(h.z)) != 0) score += 0.6f;
                    score += 2f * Into(i, new Vector2(hp.x, (float)Coords.SimZ(hp.z)), new Vector2(feetAt.x + off.x, (float)Coords.SimZ(feetAt.z + off.z)));
                    if (score < best) { best = score; pick = off; }
                }
                var to = _slide[i] + pick;
                if (to.magnitude > SlideMost) to = to.normalized * SlideMost;
                _slideTo[i] = to;
            }
            if (dead) _slide[i] = Vector3.MoveTowards(_slide[i], _slideTo[i], 1.2f * dt);
            // How he lies: of a few turns about his hips, the one that puts his body down on the ground with nothing of him in
            // it (Lay). The living turn to it as they lie there, looked for again four times a second; the dead are put there
            // at once, and looked at again until they are still.
            if (_matchTime >= _layAt[i])
            {
                var turn = Lay(f, g, hips.position, _slideTo[i] - slideBefore, along, across, was, dead ? 5 : 3, dead ? 5f : 6f, dead ? 0.25f : 0.5f);
                // Tilt only, for a man who is alive. Lay composes a turn about his across with one about his
                // along, and the product of two turns about two level axes carries a twist about the vertical that
                // nobody asked for — a few degrees of it at LieTilt, picked afresh four times a second and then
                // slewed at 90 deg/s. That is what was swinging a lying man's facing at up to 73 deg/s with the
                // view's own yaw not moving at all, and reading as a planted foot sliding (§12.99). Which way a
                // living man faces is the view's to own. A body may lie however it fell.
                _layTo[i] = dead ? turn * was : Flat(turn * was, LieTwist);
                _layAt[i] = dead && f.Baked && Quaternion.Angle(_settle[i], _layTo[i]) < 1f ? float.MaxValue : _matchTime + 0.25f;
            }
            // (The dead put there now, and turned onto the ground as a body settles: a man fallen and still is frozen as he
            // lies.)
            if (dead)
            {
                var root = f.transform;
                var flat = Quaternion.Euler(0, _yaw[i], 0);
                var at = root.position - Vector3.up * _lift[i] - slideBefore - _turnOff[i] + _slide[i];
                _settle[i] = Quaternion.RotateTowards(_settle[i], _layTo[i], 120f * dt);
                _turnOff[i] = hipsFlat - _settle[i] * hipsFlat;
                root.SetPositionAndRotation(at + _turnOff[i] + Vector3.up * _lift[i], _settle[i] * flat);
                float down = Need(f, g);
                if (!float.IsInfinity(down)) _lift[i] = Mathf.Clamp(_lift[i] + down, -LieMost * 1.5f, LieMost);
                root.SetPositionAndRotation(at + _turnOff[i] + Vector3.up * _lift[i], _settle[i] * flat);
                return;
            }
            // Flat on the way in as well as at the target, or there is no fixed point to reach: RotateTowards walks
            // the geodesic between two leans and puts a little twist back as it goes, the next Lay reads that twist
            // as `was`, and the man settles for ever — his foot still creeping while the match is paused, and a man
            // off the tower never quite reaching the ground. Flat is idempotent, so flattening here makes
            // _settle == _layTo a place the slew can actually stop (§12.99).
            // His lean follows the ground at once. The twist in it comes round slowly, because it is a by-product
            // of composing two tilts and not a turn anybody asked for: held to LieTwist of arc and LieTwistRate of
            // speed, so the lie can still put him down without whipping his drawn facing round at 73 deg/s (§12.99).
            var want = Flat(_layTo[i], LieTwist);
            var lean = Flat(Quaternion.RotateTowards(_settle[i], want, 90f * dt));
            var spun = Quaternion.RotateTowards(Quaternion.Inverse(Flat(_settle[i])) * _settle[i],
                                                Quaternion.Inverse(Flat(want)) * want, LieTwistRate * dt);
            _settle[i] = lean * spun;
            // (A living man's hips are over his root: turned about it, the root, and the place he is drawn at, stay put.)
            _turnOff[i] = Vector3.zero;
            float need = Need(f, g);
            if (float.IsInfinity(need)) return;
            _lift[i] = Mathf.MoveTowards(_lift[i], Mathf.Clamp(_lift[i] + need, -LieMost * 1.5f, LieMost), LieRate * dt);
        }

        private readonly float[] _layGround = new float[13 * 13];
        private readonly Vector3[] _layPart = new Vector3[16];
        private readonly float[] _laySkin = new float[16], _layWeight = new float[16], _layOver = new float[16];
        private readonly float[] _layIn = new float[16];

        /// <summary>
        /// Of the turns about his hips, where they are to be (along his length and across it, every <paramref name="step"/> degrees, up to
        /// <paramref name="steps"/> each way; the ground under him read every <paramref name="cell"/> metres a metre and a half
        /// round his hips), the one that lays his body down: once he is let down or lifted until nothing of
        /// him is in the ground, his trunk nearest to resting on it, the least turned of equals. (A fall's last pose is seldom
        /// level: a body tilted only to the slope lay on one hand or one foot, its middle in the air.)
        /// </summary>
        private Quaternion Lay(SoldierFigure f, Ground g, Vector3 hips, Vector3 shift, Vector3 along, Vector3 across, Quaternion was, int steps, float step, float cell)
        {
            var a = f.Animator;
            // (Where he will lie: slid there.)
            var pivot = hips + shift;
            float size = f.transform.lossyScale.y / FigureSize;
            // (The ground round him: the height under a part of him, turned, is read off these. A paddy's dike is half a
            // metre across.)
            int half = Mathf.RoundToInt(1.5f / cell), side = 2 * half + 1;
            for (int u = 0; u < side; u++)
                for (int v = 0; v < side; v++)
                    _layGround[u * side + v] = (float)Floor(g, pivot.x + (u - half) * cell, Coords.SimZ(pivot.z + (v - half) * cell), pivot.y);
            float Under(Vector3 p)
            {
                float fu = Mathf.Clamp((p.x - pivot.x) / cell + half, 0f, side - 1.001f), fv = Mathf.Clamp((p.z - pivot.z) / cell + half, 0f, side - 1.001f);
                int u = (int)fu, v = (int)fv;
                fu -= u; fv -= v;
                return Mathf.Lerp(Mathf.Lerp(_layGround[u * side + v], _layGround[(u + 1) * side + v], fu),
                                  Mathf.Lerp(_layGround[u * side + v + 1], _layGround[(u + 1) * side + v + 1], fu), fv);
            }
            int n = 0;
            foreach (var (bone, skin, limb) in Lying)
            {
                var t = a.GetBoneTransform(bone);
                if (t == null) continue;
                _layPart[n] = t.position - hips;
                _laySkin[n] = skin * size;
                _layIn[n] = In(f, bone, limb);
                // (His trunk is what lies on the ground; his head is held up a little, and his arms and legs reach.)
                _layWeight[n] = limb ? 0f : bone == HumanBodyBones.Chest || bone == HumanBodyBones.Hips ? 1f
                              : bone == HumanBodyBones.LeftUpperLeg || bone == HumanBodyBones.RightUpperLeg ? 0.5f : 0.3f;
                n++;
            }
            float best = float.MaxValue;
            var pick = Quaternion.identity;
            for (int ia = -steps; ia <= steps; ia++)
                for (int ib = -steps; ib <= steps; ib++)
                {
                    var turn = Quaternion.AngleAxis(ia * step, across) * Quaternion.AngleAxis(ib * step, along);
                    if ((ia != 0 || ib != 0) && Quaternion.Angle(Quaternion.identity, turn * was) > LieTilt) continue;
                    float need = float.NegativeInfinity;
                    for (int k = 0; k < n; k++)
                    {
                        var p = pivot + turn * _layPart[k];
                        _layOver[k] = p.y - Under(p) - _laySkin[k];
                        need = Mathf.Max(need, -_layOver[k] - _layIn[k]);
                    }
                    float cost = 0.002f * (Mathf.Abs(ia) + Mathf.Abs(ib)) * step;
                    for (int k = 0; k < n; k++) cost += _layWeight[k] * Mathf.Max(0f, _layOver[k] + need);
                    if (cost < best) { best = cost; pick = turn; }
                }
            return pick;
        }

        /// <summary>The same lean with the twist about the vertical taken out of it: he leans as he did and faces
        /// where he did. See §12.99 — the twist is a by-product of composing two tilts, not a turn anyone asked for.</summary>
        private static Quaternion Flat(Quaternion q)
        {
            var up = q * Vector3.up;
            return up.sqrMagnitude < 1e-8f ? q : Quaternion.FromToRotation(Vector3.up, up);
        }

        /// <summary>The same lean, with the twist about his own up held to `most` degrees of it. Idempotent, which is
        /// what lets the slew have a fixed point to stop at.</summary>
        private static Quaternion Flat(Quaternion q, float most)
        {
            var level = Flat(q);
            var twist = Quaternion.Inverse(level) * q;
            return level * Quaternion.RotateTowards(Quaternion.identity, twist, most);
        }

        /// <summary>Into the ground, or above it: how far the part of him furthest in (or, if none is, the nearest to it) is from resting on it.</summary>
        private static float Need(SoldierFigure f, Ground g, (HumanBodyBones bone, float skin, bool limb)[] parts = null, Vector3 off = default)
        {
            float need = float.NegativeInfinity;
            float size = f.transform.lossyScale.y / FigureSize;
            foreach (var (bone, skin, limb) in parts ?? Lying)
            {
                var t = f.Animator.GetBoneTransform(bone);
                if (t == null) continue;
                var p = t.position + off;
                need = Mathf.Max(need, (float)Floor(g, p.x, Coords.SimZ(p.z), p.y) + skin * size - p.y - In(f, bone, limb));
            }
            return need;
        }

        /// <summary>
        /// A man at rest on his feet or a knee, set on the ground where he touches it (his feet, his knee): the ground a
        /// pace across is not the ground under his middle, and his feet went into a bank or a rut by a hand's breadth.
        /// Not tilted (a man stands upright on a slope); lifted or let down, slowly, as a man lying is.
        /// </summary>
        private void Rest(int i, SoldierFigure f, Ground g, float dt, int posture, bool going, bool feetPlaced = false)
        {
            if (f.Animator == null) return;
            // (Thrown on his back by a burst: all of him is set on the ground, not his knees, PLAN §12.177.)
            if (f.Sprawled)
            {
                float all = Need(f, g);
                if (!float.IsInfinity(all)) _lift[i] = Mathf.MoveTowards(_lift[i], Mathf.Clamp(_lift[i] + all, -0.4f, 1f), 2f * dt);
                return;
            }
            // (His feet put on the ground by his own legs, SoldierFigure.PlaceFeet: on his feet he stands where the ground
            // under his middle is, and is not lifted for them; on a knee, set on it by his knees alone.)
            if (feetPlaced && posture == 0) { _lift[i] = Mathf.MoveTowards(_lift[i], 0f, 1.2f * dt); return; }
            float need = Need(f, g, posture == 1 ? (feetPlaced ? Knees : Kneeling) : Standing);
            if (float.IsInfinity(need)) return;
            // (On a knee across a steep slope, let down onto it only as far as his feet can follow: a leg folded as far as
            // it goes left the foot uphill of him in the ground.)
            if (feetPlaced && posture == 1) { float shortBy = f.FootShort(); if (shortBy > 0.005f) need = Mathf.Max(need, shortBy); }
            // (Walking, only lifted, out of a rise his stride took him into: let down to his lower foot, his upper one was
            // in the bank. Seen close, his feet are put on the ground one by one by his legs, above: this is a man further off.)
            _lift[i] = Mathf.MoveTowards(_lift[i], Mathf.Clamp(_lift[i] + need, going ? 0f : -0.4f, going ? 0.25f : 0.4f), (going ? 1.2f : 0.8f) * dt);
        }

        public void Draw(MatchDriver d, Ground g)
        {
            // No bodies (SoldierBuilder has not been run): nothing to draw them with.
            if (!HasFigures) return;
            _clock.Restart();
            DrawFigures(d, g);
            LastDrawMs = (float)_clock.Elapsed.TotalMilliseconds;
        }
    }
}
