using System;
using System.Linq;
using System.Globalization;
using LanesOfVietnam.Sim;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// The game: builds the world from the map, runs the match, hands each
    /// frame to the views.
    ///
    /// The world is built at load from <see cref="Map"/> rather than baked into
    /// the scene — the ground, the cover, and (in the art pass) where every
    /// plant stands. It is all deterministic maths, it costs nothing to
    /// download, and the capture harness renders it through exactly this code
    /// rather than a copy of it: the three.js build's capture once aimed the
    /// camera 2.4 degrees lower than the game and made every band measurement
    /// meaningless.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        public CameraRig CameraRig;
        public GroundView GroundView;
        public CoverView CoverView;
        public ArmyView ArmyView;
        public WorldDressing Dressing;
        public MountainView Mountains;
        /// <summary>The country round the ground, the soldier's view's alone (built with the world).</summary>
        public OuterWorld Outer { get; private set; }
        /// <summary>The theatres a map can name (SceneBuilder: the Central Highlands, the firebase's).</summary>
        public Theatre[] Theatres = new Theatre[0];
        /// <summary>The map the world is built for now, and the theatre it is built in.</summary>
        public MapDef WorldMap { get; private set; }
        /// <summary>What a campaign has built on it (Sim.Works), as it was when the world was built; "" for the map as it is.</summary>
        public string WorldWorks { get; private set; } = "";
        /// <summary>What is dug in a battle, drawn (Digging).</summary>
        public DigView Digs { get; private set; }
        public BeltView Belts { get; private set; }
        public TowersView Towers { get; private set; }
        public Theatre WorldTheatre { get; private set; }
        /// <summary>The world's water and bridges (Rice Fields), made when the world is first built.</summary>
        public RiverView River { get; private set; }
        /// <summary>Times the world has been built since load: for the memory probe and the tests.</summary>
        public int WorldsBuilt { get; private set; }
        private readonly System.Collections.Generic.List<Mesh> _madeMeshes = new System.Collections.Generic.List<Mesh>();
        /// <summary>Meshes the world now standing made for itself (freed when it is taken down): for the tests.</summary>
        public int WorldMeshes => _madeMeshes.Count;

        /// <summary>The map's own seed: the dressing is part of the map and never changes with the match.</summary>
        public const int MapSeed = 20260929;

        public Side PlayerSide = Side.Us;

        public MatchDriver Driver { get; private set; }
        public MatchOptions Options { get; private set; }
        public GameSettings Settings { get; private set; }

        /// <summary>Raised whenever a new match (or a replay) replaces the old one.</summary>
        public event System.Action MatchStarted;
        public Ground Ground { get; private set; }
        public int Seed { get; private set; }

        /// <summary>Simulation speed: 1x, 2x, 3x. The sim still ticks at 20 Hz of match time.</summary>
        public float Speed = 1f;

        /// <summary>
        /// How fast the world goes at 1x (the owner, 2026-12-25: "its too fast for most maps, try reducing by 0,2"). It is
        /// the engine's own clock, so the match, the men's steps, their falls, the smoke and the fires slow together, and
        /// the simulation, its numbers and its balance are what they were. The camera, the mouse and the interface keep
        /// real time. <c>?pace=1</c> in the page address is the game as it was.
        /// </summary>
        public const float WorldPace = 0.8f;

        /// <summary>Match seconds to a real one: for a sound sent ahead of what it belongs to.</summary>
        public float Pace => Mathf.Max(0.25f, Speed * Time.timeScale);
        /// <summary>
        /// The man the player walks keeps the pace he had before the world was slowed (the owner, 2026-12-25: "Ship it,
        /// walked man at full"): so much faster in the match's time, so the same in real time.
        /// </summary>
        public float WalkHaste { get; private set; } = 1f;

        public bool Paused;

        /// <summary>The view's clock: wind, flicker, anything animated. Frozen in a capture.</summary>
        public float ViewTime { get; private set; }

        private static readonly int LovTime = Shader.PropertyToID("_LovTime");

        private void Awake()
        {
            Instance = this;
            var cap = CaptureSettings.Active;
            Application.targetFrameRate = -1;
            Time.timeScale = cap != null ? 1f : PagePace();
            WalkHaste = 1f / Time.timeScale;

            // A capture and the frame-time probe may name the scenario (scenario=the-wire); else the firebase. (The stress
            // match may open on another, from=firebase, to measure a change of map at DEPLOY.)
            var opening = Scenarios.ById(cap?.Scenario ?? PerfProbe.Param("from") ?? PerfProbe.Param("scenario") ?? "firebase") ?? Scenarios.Firebase;
            // (A capture of a marked moment, replay=marks.txt,mark=n: its operation, and its match as it was marked.)
            Mark marked = null;
            if (cap?.Replay != null)
            {
                var marks = Marks.Read(System.IO.File.ReadAllText(cap.Replay));
                marked = marks[Mathf.Clamp(cap.Mark, 0, marks.Count - 1)];
                opening = Scenarios.ById(marked.Scenario) ?? opening;
                cap.Tick = marked.Tick;
                cap.CameraX = (float)marked.CameraX;
                Debug.Log($"[LOV] capture: mark {cap.Mark} of {marks.Count}, {marked.Scenario} seed {marked.Seed} tick {marked.Tick}, {marked.Log.Count} commands");
            }
            BuildWorld(opening.Map);

            Settings = GameSettings.Load();
            Settings.ApplyQuality();

            if (marked != null) NewMatch(marked.Player ?? Side.Us, marked.Length, marked.Seed, marked.Log, marked.Level, opening, marked: marked);
            else NewMatch(cap?.Side == "vc" ? Side.Vc : PlayerSide, MatchLength.Standard, cap?.Seed, scenario: opening);
            // What a match will draw, drawn once while the page still covers the game (PLAN §12.81).
            Warmup.Begin(this, draw: cap == null && Application.platform == RuntimePlatform.WebGLPlayer);

            if (cap != null)
            {
                // Call-ins the capture asked for go in at their ticks, as the
                // player's would; the rest of the way is a plain fast-forward.
                int at = 0;
                foreach (var call in cap.Calls.OrderBy(c => c.tick))
                {
                    if (call.tick > at) { Driver.FastForward(call.tick - at); at = call.tick; }
                    var side = call.card.StartsWith("us-") ? Side.Us : Side.Vc;
                    var card = Deck.For(side).FirstOrDefault(c => c.Id == call.card);
                    // (A capture's call is to be looked at, not earned: it is paid for.)
                    if (card != null && Driver.State.Cp[(int)side] < Deck.CostOf(Driver.State, card)) Driver.State.Cp[(int)side] = Deck.CostOf(Driver.State, card);
                    string blocked = card == null ? "no such card" : Deck.Blocked(Driver.State, side, card);
                    Debug.Log($"[LOV] capture call-in {call.card} lane {call.lane} x {call.x} at tick {call.tick}: {blocked ?? "issued"}");
                    double callX = call.x;
                    int callLane = call.lane;
                    if (double.IsNaN(callX) && card != null)
                    {
                        // Wait for someone with a target, as a player would.
                        for (int w = 0; w < 4000 && double.IsNaN(callX); w++)
                        {
                            foreach (var man in Driver.State.Men)
                            {
                                if (!man.Alive || man.Side != side || man.Grenades <= 0 || man.High > 0) continue;
                                var target = Frag.PickTarget(Driver.State, man);
                                if (target == null) continue;
                                callX = target.X; callLane = Deployer.LaneNearest(target.Z);
                                break;
                            }
                            if (double.IsNaN(callX)) { Driver.FastForward(1); at++; }
                        }
                        Debug.Log($"[LOV] capture: grenades played at {callX:F1} in lane {callLane}, tick {Driver.State.Tick}");
                        if (!double.IsNaN(callX)) cap.CameraX = (float)callX;
                        if (Driver.State.Cp[(int)side] < Deck.CostOf(Driver.State, card)) Driver.State.Cp[(int)side] = Deck.CostOf(Driver.State, card);
                        blocked = Deck.Blocked(Driver.State, side, card) ?? (Frag.Throwers(Driver.State, side, callLane, callX).Count == 0 ? "nobody can reach it" : null);
                        Debug.Log($"[LOV] capture: grenades {blocked ?? "thrown"}");
                    }
                    // (A lane past the last is a post: call=us-sniper:2:0:5 sends a sniper team up the watchtower.)
                    if (blocked == null) Driver.Match.Issue(callLane >= Coords.Lanes.Length ? Command.BuyTo(side, call.card, callLane - Coords.Lanes.Length) : Command.Buy(side, call.card, callLane, callX));
                    // downed=1: the medevac brought down three seconds out, whatever the dice (Shootdown.Force); limp=1: hit
                    // there and limping home (Airframe).
                    if (blocked == null && (cap.Downed || cap.Limp) && call.card == "us-medevac")
                    {
                        Driver.FastForward(1); at++;
                        var relief = Driver.State.Areas.FirstOrDefault(a => a.Kind == AreaKind.Relief && a.Call == Inbound.Dustoff);
                        if (relief != null && relief.Wait > Tune.ShootdownAt + 1) { int k = relief.Wait - Tune.ShootdownAt - 1; Driver.FastForward(k); at += k; }
                        Debug.Log($"[LOV] capture: the medevac {(relief != null && Shootdown.Force(Driver.State, relief, cap.Limp) ? (cap.Limp ? "hit, limping home" : "brought down") : "not brought down")} at tick {Driver.State.Tick}");
                    }
                }
                if (cap.Build != WorkKind.None && cap.BuildTicks > 0)
                {
                    if (cap.Tick - cap.BuildTicks > at) { Driver.FastForward(cap.Tick - cap.BuildTicks - at); at = cap.Tick - cap.BuildTicks; }
                    Driver.State.Cp[(int)PlayerSide] += 50;
                    Debug.Log($"[LOV] capture: {cap.Build} in lane {cap.BuildLane} at {cap.BuildX}: {Building.Place(Driver.State, PlayerSide, cap.Build, cap.BuildLane, cap.BuildX).Why ?? "ordered"}");
                    Driver.Match.Issue(Command.Build(PlayerSide, cap.Build, cap.BuildLane, cap.BuildX));
                }
                if (cap.Tick > at) Driver.FastForward(cap.Tick - at);
                ViewTime = cap.ViewTime;
                if (CameraRig.LookNamed(cap.Look) is CameraRig.Look look) CameraRig.SetLook(look, instant: true);
                if (!float.IsNaN(cap.Drop)) CameraRig.FrameDrop = cap.Drop;
                if (!float.IsNaN(cap.Lift)) CameraRig.Lift = cap.Lift;
                if (!float.IsNaN(cap.Back)) CameraRig.Back = cap.Back;
                CameraRig.Focus(cap.CameraX, instant: true);
                CameraRig.SetZoom(cap.Dolly, instant: true);
                if (cap.Pick)
                {
                    var first = Driver.State.Squads.FirstOrDefault(q => q.Side == PlayerSide && Squads.AnyAlive(Driver.State, q.Id));
                    if (first != null) FindAnyObjectByType<Commander>()?.SelectSquad(first.Id);
                }
                if (cap.Arm != null)
                {
                    var held = Deck.For(cap.Arm.StartsWith("us-") ? Side.Us : Side.Vc).FirstOrDefault(c => c.Id == cap.Arm);
                    var dep = FindAnyObjectByType<Deployer>();
                    if (held != null && dep != null) dep.Hold(held, cap.ArmLane, cap.ArmX);
                }
                if (cap.Build != WorkKind.None && cap.BuildTicks == 0)
                {
                    var build = FindAnyObjectByType<Deployer>().Build;
                    build.Choose(cap.Build); build.At(cap.BuildLane, cap.BuildX);
                    Debug.Log($"[LOV] capture: {cap.Build} held in lane {cap.BuildLane} at {build.Site.X:F1}: {build.Site.Why ?? (build.Ready ? "ready" : build.Poor ? "no points" : "nobody")}");
                }
                gameObject.AddComponent<CaptureRunner>();
            }
            else if (PerfProbe.Param("perf") != null) gameObject.AddComponent<PerfProbe>();
        }

        /// <summary>
        /// Start a match on the world that is already built: the ground, cover and
        /// dressing stay; only the simulation is new. With a command log it is a
        /// replay of a match already played, on the same seed.
        /// </summary>
        /// <summary>Command points a second and at the start, and the men each side opens with (at least), in the game.</summary>
        public const double CpRate = Scenario.CpRate, StartCp = Scenario.StartCp;
        /// <summary>One squad a side (the first raised is five men). It was a squad a lane; the owner, 2026-10-02: "still too many soldiers at the start from both sides".</summary>
        public const int OpeningStrength = Scenario.OpeningStrength;

        /// <summary>
        /// How hard the computer is: what a squad costs it (40, 29, 22). Measured with
        /// `tools/simcs/run.sh player 24 N rate=0.8`, against a player who only ever buys line squads
        /// when he can afford one and never uses a call-in or a lever: against a Recruit he wins 23 of
        /// 24 as the Americans and 22 as the VC; against a Veteran 18 and 19; against the Elite 11 and 12
        /// (with ammunition and the pace of playtest 8, PLAN §12.24).
        /// (They were 30, 25 and 21 until the men were slowed, PLAN §12.22: at those he won 15, 14 and 5
        /// as the Americans, whose squads now take longer to come up from their end of the lane.)
        /// With Tactics and Fortune (PLAN §12.26) the same costs hold, measured over 48 seeds with
        /// `player 48 N rate=0.9 tactics fortune`: 46 and 48 of 48 against a Recruit, 40 and 37 against a
        /// Veteran, 21 and 24 against the Elite.
        /// With FireControl (PLAN §12.29) numbers tell for more, and the Elite at 22 was beaten 6 and 11 times in 48: it
        /// is 25. Measured with `player 48 N rate=0.9 tactics fortune firecontrol`: 44 and 46 of 48 against a Recruit, 36
        /// and 33 against a Veteran, 26 and 21 against the Elite.
        /// With the computer's commander (PLAN §12.36) the computer plays its cards and its levers, and a squad is
        /// worth more to it: at 29 the same player won 29 and 22 of 48. Measured over 96 seeds with `player 96 N
        /// rate=0.9 tactics fortune firecontrol ballistics vantage commander`: 78 and 83 of 96 against a Recruit
        /// (40), 62 and 71 against a Veteran (32), 54 and 44 against the Elite (26).
        /// With Cohesion (PLAN §12.37) the computer's squads fight as squads, and at 32 he won 53 and 48 of 96. Measured
        /// with the same and `cohesion`: 86 and 80 of 96 against a Recruit (42), 62 and 56 against a Veteran (34), 55
        /// and 39 against the Elite (28).
        /// With Bearing (PLAN §12.41) men stay down longer and a fight is slower to decide, and at 34 he won 110 and 109
        /// of 192. Measured over 192 seeds with `player 192 N rate=0.95 ... commander cohesion bearing`: 125 and 111
        /// against a Veteran (35), 96 and 76 against the Elite (29); and a Recruit is 44 (at 43, 151 and 139).
        /// </summary>
        /// <remarks>The numbers themselves are kept in Sim/Scenario.cs, where the headless tool reads the ones the game plays at.</remarks>
        public static double CostFor(Difficulty d) => Scenario.CostFor(d);

        /// <summary>
        /// How fast will runs out, against the length setting's own rate. The settings were calibrated
        /// when a standard match ran 204 s; with the game's tempo and the rules since, the three ran 91,
        /// 127 and 306 s against the start screen's 2, 3½ and 8 minutes. At these rates (`simcs player
        /// 24 29 [skirmish|siege] rate=N`: a player who buys, and the two plans left to themselves) a
        /// skirmish runs 95 to 130 s, a standard match 150 to 230, a siege five and a half to nine
        /// minutes. (0.68, 0.55 and 0.6 until the men were slowed, PLAN §12.22; then 0.75, 0.6 and 0.71;
        /// with ammunition and the slower pace of §12.24 a fight takes longer again, and at those the
        /// three ran to 176, 315 and 641 s. Then 1.0, 0.8 and 0.9 until Tactics, PLAN §12.26: a squad that
        /// closes by bounds, with fewer grenades, kills a quarter fewer men a minute, and at those a
        /// standard match with nobody playing ran 256 s. At these a skirmish runs 109 to 142 s, a standard
        /// match 167 to 242, a siege six to ten minutes. With FireControl, PLAN §12.29, the same rates hold:
        /// a skirmish 125 to 144 s, a standard match 200 to 241, a siege seven and a half to eight and a half
        /// minutes, one in six of them to the twelve-minute cap. With the commander, PLAN §12.36, a siege at 1.0 ran
        /// seven and three quarters to ten minutes, more of them to the cap; at 1.15 (`player 48 32 siege rate=1.15
        /// ... commander`) five and a half to nine. The other two hold: a skirmish 119 to 147 s, a standard match
        /// 187 to 226. With Cohesion, PLAN §12.37, squads stay longer where they have gone to ground: a siege at 1.15
        /// ran seven to nine and three quarter minutes again, and at 1.35 (`player 48 34 siege rate=1.35 ... commander
        /// cohesion`) five to eight and a half; a skirmish 127 to 147 s and a standard match 197 to 228 at the rates
        /// they had. With Bearing, PLAN §12.41, men who stay down are hit less and a match ran a tenth longer: the
        /// rates are 1.25, 0.95 and 1.5 (`player 96 35 [skirmish|long] rate=N ... cohesion bearing`), at which a
        /// skirmish runs 126 to 159 s, a standard match 201 to 296 with nobody buying and 201 to 242 with a player
        /// who does, a long one four and three quarters to seven and a half minutes.)
        /// </summary>
        public static double RateFor(MatchLength l) => Scenario.RateFor(l);

        public Difficulty Level { get; private set; } = Difficulty.Veteran;

        /// <summary>The scenario being played (PLAN §12.27, Phase S). The firebase, until another is chosen.</summary>
        public Scenario Scenario { get; private set; } = Scenarios.Firebase;

        /// <summary>
        /// Build the world for a map, in the theatre it names (PLAN §12.27, M0): its ground, its cover, its horizon and
        /// what stands on it. Whatever world there was is taken down first. The map's own seed places its plants, so
        /// the same map is the same world every time it is built.
        /// </summary>
        public void BuildWorld(MapDef map, System.Collections.Generic.IReadOnlyList<Work> built = null)
        {
            if (WorldMap != null) TeardownWorld();
            WorldMap = map;
            WorldWorks = Works.Write(built);
            WorldTheatre = TheatreFor(map);
            // (Its own art fetched first: under the card in the browser, Screens.Begin; at once in the editor.)
            WorldTheatre?.FetchNow();
            var before = new System.Collections.Generic.HashSet<Mesh>(Resources.FindObjectsOfTypeAll<Mesh>());
            WorldTheatre?.Dress(this);
            // (With what was built on it: its trenches dug, its walls up, no grass left where they are.)
            var cover = Works.On(map, built);
            Ground = map.Ground(cover);
            GroundView.Build(Ground);
            // (Nothing dug in it yet: DigView draws what is, in a battle.)
            if (Digs == null)
            {
                Digs = new GameObject("digs").AddComponent<DigView>();
                Digs.transform.SetParent(transform, false);
                Digs.Attach(this);
                Belts = new GameObject("belts").AddComponent<BeltView>();
                Towers = new GameObject("built towers").AddComponent<TowersView>();
                Towers.Attach(this);
                Belts.transform.SetParent(transform, false);
                Belts.Attach(this);
            }
            Digs.Clear();
            Belts.Clear();
            // (A landing zone has no base: its positions are termite mounds and holes, not sandbags.)
            // (LZ X-Ray's positions were termite mounds and thrown-up earth, PLAN §12.85; since the owner's pictures of
            // 2026-11-26 they are dug in as the firebase's are, sandbags and a log bunker, and the termite mounds stand
            // about the ground between them, WorldDressing.LandingZone.)
            CoverView.LandingZone = false;
            CoverView.Earth = GroundView.Material;
            CoverView.Build(cover, Ground);
            if (Mountains != null) Mountains.Build();
            if (Dressing != null)
            {
                Dressing.Bags = CoverView.Bags;
                Dressing.Earth = GroundView.Material;
                Dressing.Structures = CoverView.Structures;
                Dressing.Build(Ground, cover, MapSeed, map);
            }
            // Rice Fields: its river, its paddies' water and its bridge (none on the firebase).
            if (River == null)
            {
                River = new GameObject("river").AddComponent<RiverView>();
                River.transform.SetParent(transform, false);
            }
            River.Build(Ground, map, WorldTheatre != null && WorldTheatre.BridgeTimber != null ? WorldTheatre.BridgeTimber : Dressing != null ? Dressing.Timber : null,
                        Dressing != null ? Dressing.Vehicle : null,
                        WorldTheatre != null ? WorldTheatre.RiverWater : null, WorldTheatre != null ? WorldTheatre.PaddyWater : null);
            // The country past the ground, all the way round: drawn in the soldier's view alone (OuterWorld, PLAN §12.133).
            if (Outer == null)
            {
                Outer = new GameObject("outer world").AddComponent<OuterWorld>();
                Outer.transform.SetParent(transform, false);
                Outer.Rig = CameraRig;
            }
            Outer.Build(Ground, map, WorldTheatre, MapSeed);
            // A map whose ground climbs has the camera ride with it, and look down a little more (MapDef.CameraRides); and on
            // every map the ground view's eye stands on the ground where it is. Each a height along the line, built once
            // here and smoothed (CameraRig.Profile).
            if (CameraRig != null)
            {
                var g = Ground;
                double near = map.Lanes[0], far = map.Lanes[1];
                float reach = CameraRig.PanLimit + 40f;
                double back = map.Lanes[map.Lanes.Length - 1];
                CameraRig.LanesHeight = !map.CameraRides ? (System.Func<float, float>)null
                    : map.CameraFits ? new CameraRig.Profile(x => FitHeight(g, x, near, back), -reach, reach, RideSigma).At
                    : new CameraRig.Profile(x => 0.5 * (g.SurfaceAt(x, near) + g.SurfaceAt(x, far)), -reach, reach, RideSigma).At;
                CameraRig.EyeGround = new CameraRig.Profile(x => EyeGroundAt(g, x), -reach, reach, 1.5f).At;
                CameraRig.FrameDrop = (float)map.CameraDrop;
                CameraRig.Lift = (float)map.CameraLift;
                CameraRig.Back = (float)map.CameraBack;
            }
            // What this build made for itself, to be freed with it.
            _madeMeshes.Clear();
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) if (!before.Contains(m)) _madeMeshes.Add(m);
            WorldsBuilt++;
        }

        /// <summary>
        /// How far along the line the lanes' height is smoothed for the camera to ride at, metres (a Gaussian's): the
        /// surface (a deck, the ground, the water) under the near and the far lanes. About what the twenty metres the ride
        /// was averaged over before came to, without its steps. (A third lane behind them is framed higher in the picture,
        /// as it lies: the camera is not moved back for it.)
        /// </summary>
        public const float RideSigma = 6f;

        /// <summary>
        /// A hill's ride (MapDef.CameraFits): the middle of the lowest ground of the near lane and the highest of the back
        /// lane within FitReach of x, the picture's half width at the near lane. (The ground as it lies, without trenches:
        /// a man in a trench is in cover below it whatever the camera does.)
        /// </summary>
        public static double FitHeight(Ground g, double x, double near, double back)
        {
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            for (double dx = -FitReach; dx <= FitReach; dx += 1)
            {
                low = System.Math.Min(low, g.HeightAt(x + dx, near));
                high = System.Math.Max(high, g.HeightAt(x + dx, back));
            }
            return 0.5 * (low + high);
        }

        /// <summary>Half the picture's width at the near lane in the battle view, metres (HudTests looks this far either side).</summary>
        public const double FitReach = 14;

        /// <summary>The highest surface a metre or two either side of the ground view's eye, so the eye is never under a bank or a bund.</summary>
        public static double EyeGroundAt(Ground g, double x)
        {
            double top = double.NegativeInfinity;
            for (double dz = -2; dz <= 2; dz += 1)
                for (double dx = -1; dx <= 1; dx += 1)
                    top = System.Math.Max(top, g.SurfaceAt(x + dx, CameraRig.GroundEyeZ + dz));
            return top;
        }

        /// <summary>The theatre a map names, or the first there is (a map that names none is built in it).</summary>
        public Theatre TheatreFor(MapDef map)
        {
            foreach (var t in Theatres) if (t != null && t.Id == map.Theatre) return t;
            return Theatres.Length > 0 ? Theatres[0] : null;
        }

        /// <summary>
        /// Take the world down: every object the world's views built, and the meshes they made for it (an object's
        /// mesh made at run time is not freed with the object: three changes of operation were three worlds' meshes).
        /// </summary>
        public void TeardownWorld()
        {
            foreach (var view in new Component[] { GroundView, CoverView, Mountains, Dressing, River })
            {
                if (view == null) continue;
                foreach (Transform c in view.transform) Destroy(c.gameObject);
            }
            if (Outer != null) Outer.Teardown();
            foreach (var m in _madeMeshes) if (m != null) Destroy(m);
            _madeMeshes.Clear();
            if (CoverView != null) CoverView.Built.Clear();
            WorldMap = null;
        }

        /// <summary>The campaign this match is a battle of, or null (Screens gives its end to Campaign.After).</summary>
        public CampaignState Campaign { get; private set; }

        public void NewMatch(Side player, MatchLength length, int? seed = null,
                             System.Collections.Generic.IReadOnlyList<LiveMatch.Applied> replay = null,
                             Difficulty level = Difficulty.Veteran, Scenario scenario = null,
                             MatchOptions given = null, CampaignState campaign = null, Mark marked = null)
        {
            var made = System.Diagnostics.Stopwatch.StartNew();
            var cap = CaptureSettings.Active;
            // A campaign's battle (Sim.Campaign, PLAN §12.76): its operation, its side, its level, and the match the campaign
            // makes of it (the player's deck, both doctrines, his veterans). A replay of one is given the match it was.
            Campaign = campaign;
            if (campaign != null) { scenario = Sim.Campaign.Next(campaign); player = Sim.Campaign.Playing(campaign); level = campaign.Level; }
            Scenario = scenario ?? Scenarios.Firebase;
            // An operation on another map is fought in another world, and so is one on a map something was built on since.
            // (?built=us:Trench:1:-25,... puts works on it by hand: for a look, in the browser.)
            var built = given != null ? given.Built : campaign != null ? CampaignWorks.Standing(campaign) : null;
            string byHand = cap?.Built ?? PerfProbe.Param("built");
            if (byHand != null && given == null && marked == null) built = Works.Read(byHand);
            if (WorldMap != Scenario.Map || WorldWorks != Works.Write(built) || (Digs != null && Digs.Changed)) BuildWorld(Scenario.Map, built);
            // An operation fought at night is drawn at night (PLAN §12.119); the next by day again.
            var sky = FindAnyObjectByType<SkyLighting>();
            bool night = Scenario.TimeOfDay == "night";
            // And one fought in a mist (The Razorback's, PLAN §12.151), in the mist.
            bool mist = Scenario.Weather == "mist";
            if (sky != null && (sky.Night != night || sky.Mist != mist)) { sky.Night = night; sky.Mist = mist; sky.Apply(); }
            // A scenario that is one side's to play is played from that side.
            if (!Scenario.Offers(player)) player = Scenario.Plays.Value;
            PlayerSide = player;
            Level = level;
            Seed = seed ?? ChooseSeed();
            // The match is the scenario's (Sim/Scenario.cs): its map, its mode and clock, what each side has, every
            // Part 2 rule on (grenades and squad smoke, Drill, Fieldcraft, Arms, Senses, Gunnery, Ammo, Tactics,
            // Fortune, FireControl, Ballistics, Vantage, the computer's commander, Cohesion, Bearing) and the game's tempo
            // (the owner, playtest 4: "points are gained too slow. Too many soldiers at the start"): each side
            // opens with one squad, points come in at CpRate with StartCp in hand, and the player's own side
            // raises nothing by itself: it had been spending his points for him, a squad every time he reached
            // 22. A capture and the frame-time probe have no player, so there both sides raise their own.
            // (The computer does not man the watchtower itself: measured, a Vietnamese player's game goes from 17
            // wins in 24 to 5. It does raise a marksman against a tower the player has manned.)
            bool nobody = cap != null || PerfProbe.Param("perf") != null;
            Options = given ?? (campaign != null ? Sim.Campaign.Options(campaign, Seed) : Scenario.Options(Seed, nobody ? (Side?)null : player, level, length));
            Options.Built = built;
            // (A campaign's battle under the probe too: nobody plays it, so the computer raises the player's side as well.)
            if (given == null && campaign != null && nobody) Options.Player = null;
            // The simulation's default stays the parity baseline; a capture can turn any rule off (frag=0), and
            // give a side a plan by name.
            if (cap != null)
            {
                if (cap.UsPlan != null) Options.Us = Plan.ByName(cap.UsPlan);
                if (cap.VcPlan != null) Options.Vc = Plan.ByName(cap.VcPlan);
                Options.Frag = cap.Frag ?? true;
                Options.SquadSmoke = cap.SquadSmoke ?? true;
                Options.Drill = cap.Drill ?? true;
                Options.Fieldcraft = cap.Fieldcraft ?? true;
                Options.Arms = cap.Arms ?? true;
                Options.Senses = cap.Senses ?? true;
                Options.Gunnery = cap.Gunnery ?? true;
                Options.Ammo = cap.Ammo ?? true;
                Options.Tactics = cap.Tactics ?? true;
                Options.Fortune = cap.Fortune ?? true;
                Options.FireControl = cap.FireControl ?? true;
                Options.Ballistics = cap.Ballistics ?? true;
                Options.Vantage = cap.Vantage ?? true;
                Options.Commander = cap.Commander ?? true;
                Options.Cohesion = cap.Cohesion ?? true;
                Options.Bearing = cap.Bearing ?? true;
                Options.Inbound = cap.Inbound ?? true;
                Options.FragCard = cap.FragCard ?? true;
                Options.Emplace = cap.Emplace ?? true;
                Options.Satchel = cap.Satchel ?? true;
                Options.Destruction = cap.Destruction ?? true;
                Options.Shootdown = cap.Shootdown ?? true;
            }
            // (A marked moment is the match as it was marked: whoever was playing, with nothing a capture changes.)
            if (marked != null) Options = Marks.Options(marked);
            Driver = new MatchDriver(Options, replay);
            ArmyView.ResetView();
            MatchStarted?.Invoke();
            Debug.Log($"[LOV] match seed {Seed}, {Scenario.Id}, {player} ({Options.Length}){(replay != null ? ", replay" : "")}; made in {made.Elapsed.TotalMilliseconds:F0} ms");
        }

        /// <summary>
        /// The seed is chosen by the view, never by the simulation, and it is
        /// logged: a match anyone saw can be replayed. <c>?seed=N</c> in the
        /// page address picks one.
        /// </summary>
        private static int ChooseSeed()
        {
            string url = Application.absoluteURL ?? "";
            int q = url.IndexOf("seed=", StringComparison.Ordinal);
            if (q >= 0)
            {
                int end = q + 5;
                while (end < url.Length && char.IsDigit(url[end])) end++;
                if (int.TryParse(url.Substring(q + 5, end - q - 5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) return s;
            }
            return Environment.TickCount & 0x7fffffff;
        }

        /// <summary>The page's own pace, <c>?pace=0.9</c>, 0.5 to 1.5; else the game's.</summary>
        private static float PagePace()
            => float.TryParse(PerfProbe.Param("pace"), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
                ? Mathf.Clamp(v, 0.5f, 1.5f) : WorldPace;

        private void OnDestroy() { if (Instance == this) Time.timeScale = 1f; }

        /// <summary>Capture only: move the match and the view's clock on by some seconds, as a played frame would.</summary>
        public void AdvanceForCapture(float seconds)
        {
            // (In pieces the driver takes whole: it catches up no more than MaxCatchUp a call, and a movie of a frame a
            // second advanced the match 0.4 s a frame.)
            for (float left = seconds; left > 1e-6f; left -= 0.2f) Driver.Advance(Mathf.Min(left, 0.2f));
            ViewTime += seconds;
        }

        /// <summary>Milliseconds the simulation took in the last frame (none, on a frame with no tick in it). For the frame-time probe.</summary>
        public float LastSimMs { get; private set; }
        private readonly System.Diagnostics.Stopwatch _simClock = new System.Diagnostics.Stopwatch();

        private void Update()
        {
            if (CaptureSettings.Active == null)
            {
                _simClock.Restart();
                if (!Paused) Driver.Advance(Time.deltaTime * Speed);
                LastSimMs = (float)_simClock.Elapsed.TotalMilliseconds;
                ViewTime += Time.deltaTime;
            }
            Shader.SetGlobalFloat(LovTime, ViewTime);
            ArmyView.Draw(Driver, Ground);
        }
    }
}
