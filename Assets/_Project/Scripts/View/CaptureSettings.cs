using System;
using System.Globalization;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// A frozen moment to render: which match, which tick, where the camera is.
    ///
    /// Brief §10: every visual change is A/B'd from an identical frozen frame,
    /// because half the three.js project's visual arguments were lost to
    /// comparing two different moments. When this is set, the game does not
    /// advance on its own: it fast-forwards the simulation to <see cref="Tick"/>,
    /// holds it there, fixes the view clock (wind, flicker, anything animated)
    /// at <see cref="ViewTime"/>, and renders the same frame every time.
    ///
    /// Set by the capture harness from <c>-lovCapture key=value,...</c>.
    /// </summary>
    public sealed class CaptureSettings
    {
        public int Seed = 3;
        public int Tick = 700;
        public float CameraX;
        /// <summary>The zoom: 0..1 the dolly, past 1 the lens alone (to 2: CameraRig.SetZoom).</summary>
        public float Dolly;
        /// <summary>
        /// Degrees the battle view looks further down than the authored one, in place of the map's (MapDef.CameraDrop):
        /// `drop=0` is the firebase as it was framed before PLAN §12.84. NaN: the map's own.
        /// </summary>
        public float Drop = float.NaN;
        /// <summary>Metres the battle view's eye is raised, in place of the map's (MapDef.CameraLift). NaN: the map's own.</summary>
        public float Lift = float.NaN;
        /// <summary>Metres the battle view's eye stands back, in place of the map's (MapDef.CameraBack). NaN: the map's own.</summary>
        public float Back = float.NaN;
        /// <summary>The camera's view (CameraRig.Look: battle, high, ground, along), or null for the battle view.</summary>
        public string Look;
        /// <summary>Reference aspect: TARGET.jpg is 2772 x 1504.</summary>
        public int Width = 1843;
        public int Height = 1000;
        /// <summary>Frames rendered before the one kept, so temporal effects have converged.</summary>
        public int Warmup = 48;
        public float ViewTime = 10f;
        public string Out = "captures/frame.png";
        /// <summary>Frames to keep: 2 or more for the flicker measurement.</summary>
        public int Frames = 1;
        /// <summary>Render with no post-processing, for isolating a change.</summary>
        public bool NoPost;
        /// <summary>Hide the interface.</summary>
        public bool NoUi = true;
        /// <summary>The soldier's view over the shoulder of the player's man nearest the camera's x, looking this many degrees
        /// further down (soldier=0, soldier=20; the ground's near layer, PLAN §12.126). NaN: the view asked for, not his.</summary>
        public float Soldier = float.NaN;
        /// <summary>And turned this many degrees round him (180: his front); and the man taken (walked), as U takes him. PLAN §12.130.</summary>
        public float SoldierYaw;
        /// <summary>The soldier's view's grade in place of SoldierLook's: eye=stops:contrast:lift:gamma (PLAN §12.211). Null: its own.</summary>
        public float[] Eye;
        /// <summary>How much of the contact shade the sun's light takes (contactsun=0.5); null keeps ContactShade's.</summary>
        public float? ContactSun;
        /// <summary>The soldiers' edge light in place of SkyLighting's (edge=0: none).</summary>
        public float? Edge;
        /// <summary>The glasses on the dead man with the most dead round him (dead=1), as men=1 for the living.</summary>
        public bool Dead;
        public bool Take;
        /// <summary>near=0: the ground's near detail off (PLAN §12.127), for a before and after from one build.</summary>
        public bool NoNear;
        /// <summary>
        /// Antialiasing for the capture: smaa (the game's), taa, fxaa, none.
        /// "none" is the flicker instrument's zero: two renders of a frozen
        /// scene with nothing temporal on must be identical.
        /// </summary>
        public string Aa = "smaa";
        /// <summary>Select this squad (id) before rendering, to see its rings; -1 for none, -2 for Tab's first pick.</summary>
        public int Select = -1;
        /// <summary>The HUD's sheet of the keys open (H), for a picture of it.</summary>
        public bool Keys;

        /// <summary>The settings' credits shown (their button pressed), for a picture of them (PLAN §12.135).</summary>
        public bool Credits;
        /// <summary>A card under the pointer (its id): its tip over it, for a picture of it.</summary>
        public string HoverCard;
        /// <summary>The pointer at a point of the picture (0..1 across, 0..1 down): the plates and the tags near it open.</summary>
        public float[] Pointer;
        /// <summary>Raise the field glasses toward this viewport point (x,y in 0..1); null for none.</summary>
        public float[] Glasses;
        /// <summary>Find the machine gunner who fired last and raise the field glasses on him (gunner=1): to look at a burst close.</summary>
        public bool Gunner;
        /// <summary>Raise the field glasses on the radio man who answers the last call (radioman=1).</summary>
        public bool RadioMan;
        /// <summary>
        /// Raise the field glasses on the thickest knot of living men at the tick (men=1): a close-up of the men on any map,
        /// for the look checklist (tools/lookmaps.sh), without knowing where they are.
        /// </summary>
        public bool Men;

        /// <summary>
        /// Run the match on until a man spread along a trench (MatchOptions.Spread, Man.GoKind: 8 on its lip, 9 in its hole
        /// between two places) has kept still there for a second, then raise the field glasses on him (spread=8).
        /// </summary>
        public int SpreadKind = -1;
        /// <summary>
        /// Run the match on until a man on his feet has gone up ground at least this steep for a second (slope=0.35), or
        /// down it for a slope below naught (slope=-0.25), then raise the field glasses on him: his feet on the slope, PLAN
        /// §12.87. With movie= and frames= he is seen going on.
        /// </summary>
        public float? Slope;
        /// <summary>
        /// Renderers not drawn, by a piece of their material's name, joined by '+' (hide=alathea+nthurium+ern+roid: LZ X-Ray's
        /// broad leaves, which hide a man's feet; as the frame-time probe's off=mat:). Taken out once the match is on.
        /// </summary>
        public string[] Hide;
        /// <summary>The men's feet where their clips put them, not on the ground (feet=0; ArmyView.NoFeet: §12.87's before).</summary>
        public bool NoFeet;

        /// <summary>Every man put at this point of going over a trench's lip, 0 to 1, to see it (mantle=; ArmyView.ShowMantle).</summary>
        public float Mantle = -1f;
        /// <summary>Run the match on until a mortar is set up, then raise the field glasses on it (mortar=1).</summary>
        public bool Mortar;
        /// <summary>Run the match on until a satchel charge is thrown, then raise the field glasses on where it lands (satchel=1).</summary>
        public bool SatchelThrow;
        /// <summary>
        /// Bring the watchtower down (MatchOptions.Destruction), then run this many ticks on and raise the field glasses on
        /// it (towerfall=30); towerfrom=degrees is the side the burst that brings it down is on (the simulation's: 0 is +x).
        /// With call=us-mg:2:0:5 a squad is posted up it first, and comes down with it. towerbuckle=1 has it break at its
        /// first girt, towerbuckle=0 go over whole; left out, its dice say.
        /// </summary>
        public int TowerFall = -1;
        public float TowerFrom;
        public int TowerBuckle = -1;
        /// <summary>The fall's own dice (its event's seed) in place of the match's, for a heap seen again (towerseed=127706).</summary>
        public int TowerSeed = -1;
        /// <summary>Bring the bridge down (MatchOptions.Water, Rice Fields), then run this many ticks on (bridgefall=40).</summary>
        public int BridgeFall = -1;
        /// <summary>Hit the bridge this many times with a rocket's burst, at places along its deck, short of bringing it down (bridgehits=2).</summary>
        public int BridgeHits;
        /// <summary>
        /// Keep both sides' will whole through a movie (holdwill=1), so the match does not end in it: to film what a
        /// match leaves behind (the forest after napalm) when the thing that left it would have ended the match.
        /// </summary>
        public bool HoldWill;
        /// <summary>The way it goes over (the simulation's degrees, 0 is +x) in place of its event's (towerway=90).</summary>
        public float? TowerWay;
        /// <summary>Run the match on until a squad throws its smoke grenade, then raise the field glasses on it (squadthrow=1), plus this many ticks.</summary>
        public int SquadThrow = -1;
        /// <summary>Show a screen for the capture: start, settings, end (the match must be over for end), or a campaign's: campaign, requisition.</summary>
        public string Screen;
        /// <summary>Post exposure in stops, replacing the profile's for this capture; null keeps it. For tuning by measurement.</summary>
        public float? Ev;
        /// <summary>A colour filter (linear r:g:b) replacing the profile's, for tuning white balance; null keeps it.</summary>
        public float[] Tint;
        /// <summary>Tonemapper for this capture: aces or neutral; null keeps the profile's.</summary>
        public string Tone;
        /// <summary>The ground shader's debug view (1 albedo, 2 normal, 3 layers, 4 lit without normal map, 5 grey card, 6 the
        /// contact shade alone); 0 off.</summary>
        public int GroundDebug;
        /// <summary>The contact shade's strength (ContactShade, PLAN §12.210): 0 without it; null keeps the game's.</summary>
        public float? Contact;
        /// <summary>The ground shader's texture gradient scale (mip bias); 0 keeps the material's.</summary>
        public float GroundGrad;
        /// <summary>The plants' far mip bias (every map); negative keeps the material's.</summary>
        public float PlantBias = -1;
        /// <summary>
        /// Call-ins to play during the fast-forward, through the same command
        /// the player's card goes through: (card id, lane, x, tick). For
        /// looking at shells and smoke, which the computer's plans never call.
        /// </summary>
        public readonly System.Collections.Generic.List<(string card, int lane, double x, int tick)> Calls =
            new System.Collections.Generic.List<(string, int, double, int)>();
        /// <summary>The plans each side plays in the capture's match (Plan.ByName); null keeps the game's ceiling.</summary>
        public string UsPlan, VcPlan;
        /// <summary>The scenario to play, by its id (scenario=first-light); the firebase if not given.</summary>
        public string Scenario;
        /// <summary>
        /// A marked moment to film (W3, the mark key): replay=marks.txt,mark=2 puts the match back as it was marked (its
        /// operation, seed, sides and commands, Sim/Marks.cs) at its tick and its camera; thinking=1 films it with the
        /// thinking view on.
        /// </summary>
        public string Replay;
        public int Mark;
        public bool Thinking;
        /// <summary>Grenades on or off for the capture's match; null keeps the game's (on).</summary>
        public bool? Frag;
        /// <summary>Frames per second of match time between frames, for watching motion; 0 freezes time (the default).</summary>
        public float Movie;
        /// <summary>Lift, gamma, gain (their w: -1..1) for the grade, replacing the profile's; null keeps it.</summary>
        public float[] Lgg;
        /// <summary>The sky's reflection (SkyLighting.ReflectSky) off: Unity's own flat one, as before §12.83.</summary>
        public bool NoSkyReflection;
        /// <summary>Grade saturation (-100..100), replacing the profile's; null keeps it.</summary>
        public float? Sat;
        /// <summary>Fog density (exponential squared), replacing the scene's; null keeps it.</summary>
        public float? Fog;
        /// <summary>The light's levers (SkyLighting): the sun's share, the sky's share, the sun's warmth; null keeps each.</summary>
        public float? SunShare, AmbShare, Warm;
        /// <summary>Linear fog from and to these distances (m) in place of the scene's; null keeps it.</summary>
        public float? FogFrom, FogTo;
        /// <summary>The haze (SkyLighting.HazeFrom, HazeDensity, HazeMost) in place of the scene's; null keeps it.</summary>
        public float[] Haze;
        /// <summary>The cards' portraits (Portraiture) written to this folder, and nothing else captured.</summary>
        public string Portraits;
        /// <summary>The hands on each gun (Portraiture.Grips) written to this folder, and nothing else captured.</summary>
        public string Grips;
        /// <summary>A reload drawn as it plays (Portraiture.Reloads) written to this folder, and nothing else captured.</summary>
        public string Reloads;
        /// <summary>The side the player has (side=vc: the VC's deck on the HUD); null: the Americans.</summary>
        public string Side;
        /// <summary>Extra stops on the sky alone (a graduated filter), on top of the scene's; null keeps it.</summary>
        public float? SkyEv;
        /// <summary>Squad smoke on or off for the capture's match; null keeps the game's (on).</summary>
        public bool? SquadSmoke;
        /// <summary>Part 2: drill (steady orders and places). Null: the game's default (on).</summary>
        public bool? Drill;
        /// <summary>Part 2: fieldcraft (stand-off, places, melee, levers). Null: the game's default (on).</summary>
        public bool? Fieldcraft;
        /// <summary>Part 2: arms (a weapon to every man, a squad to every card). Null: the game's default (on).</summary>
        public bool? Arms;
        /// <summary>Squads that spot each other and act on it (MatchOptions.Senses); the game's default (on) if not given.</summary>
        public bool? Senses;
        /// <summary>A card held in the hand for the picture (its id), the lane it is on and where along it.</summary>
        /// <summary>Tag every squad in sight, for a picture of the squad tags.</summary>
        public bool Tags;
        /// <summary>Each man's own wear on his kit (ArmyView.WearKit). On by default; <c>wear=0</c> shoots the frame without it.</summary>
        public bool Wear = true;
        public string Arm;
        public int ArmLane;
        public double ArmX;
        /// <summary>Fire down the lane, from a knee or flat, never on the move (MatchOptions.Gunnery); the game's default (on) if not given.</summary>
        public bool? Gunnery;
        /// <summary>Rounds counted, magazines and reloads, bursts (MatchOptions.Ammo); the game's default (on) if not given.</summary>
        public bool? Ammo;
        /// <summary>Fire at sight, bounds by halves, a sniper's distance, fewer grenades (MatchOptions.Tactics); the game's default (on) if not given.</summary>
        public bool? Tactics;
        /// <summary>Men who differ, and luck (MatchOptions.Fortune); the game's default (on) if not given.</summary>
        public bool? Fortune;
        /// <summary>Fire spread and aimed at the man likeliest to be hit, heads kept down, an assault on a beaten enemy (MatchOptions.FireControl); the game's default (on) if not given.</summary>
        public bool? FireControl;
        /// <summary>A round that misses may hit the man beside its target (MatchOptions.Ballistics); the game's default (on) if not given.</summary>
        public bool? Ballistics;
        /// <summary>A squad can be posted up the watchtower (MatchOptions.Vantage); the game's default (on) if not given.</summary>
        public bool? Vantage;
        /// <summary>The computer's side commands (MatchOptions.Commander); the game's default (on) if not given.</summary>
        public bool? Commander;
        /// <summary>A squad keeps together and makes up its mind (MatchOptions.Cohesion); the game's default (on) if not given.</summary>
        public bool? Cohesion;
        /// <summary>A man keeps the way he has gone down, gets up only for a move he can make, and gathers pace (MatchOptions.Bearing); the game's default (on) if not given.</summary>
        public bool? Bearing;
        /// <summary>A call-in takes time to arrive (MatchOptions.Inbound); null: on, as in the game.</summary>
        public bool? Inbound;
        /// <summary>Hand grenades are a card (MatchOptions.FragCard); null: on, as in the game.</summary>
        public bool? FragCard;
        /// <summary>A mortar fires from where it is set up (MatchOptions.Emplace); null: on, as in the game.</summary>
        public bool? Emplace;
        /// <summary>Sappers and engineers carry satchel charges (MatchOptions.Satchel); null: on, as in the game.</summary>
        public bool? Satchel;
        /// <summary>A structure can be broken (MatchOptions.Destruction); null: on, as in the game.</summary>
        public bool? Destruction;
        /// <summary>The medevac can be shot down (MatchOptions.Shootdown); null: on, as in the game.</summary>
        public bool? Shootdown;
        /// <summary>A medevac called in the capture is brought down three seconds out, whatever the dice (downed=1; Shootdown.Force).</summary>
        public bool Downed;
        /// <summary>limp=1: the medevac hit three seconds out and limping home (MatchOptions.Airframe, §12.76), whatever the dice.</summary>
        public bool Limp;
        /// <summary>TAA base blend factor, variance clamp scale, and optionally jitter scale and quality (0-4); null keeps the camera's.</summary>
        public float[] Taa;

        /// <summary>The active capture, or null when the game is being played.</summary>
        public static CaptureSettings Active;

        public static CaptureSettings Parse(string spec)
        {
            var c = new CaptureSettings();
            if (string.IsNullOrWhiteSpace(spec)) return c;
            foreach (var part in spec.Split(','))
            {
                var kv = part.Split(new[] { '=' }, 2);
                if (kv.Length != 2) throw new ArgumentException($"capture: \"{part}\" is not key=value");
                string k = kv[0].Trim(), v = kv[1].Trim();
                var inv = CultureInfo.InvariantCulture;
                switch (k)
                {
                    case "seed": c.Seed = int.Parse(v, inv); break;
                    case "tick": c.Tick = int.Parse(v, inv); break;
                    case "x": c.CameraX = float.Parse(v, inv); break;
                    case "dolly": c.Dolly = float.Parse(v, inv); break;
                    case "drop": c.Drop = float.Parse(v, inv); break;
                    case "lift": c.Lift = float.Parse(v, inv); break;
                    case "back": c.Back = float.Parse(v, inv); break;
                    case "look": c.Look = v; break;
                    case "w": c.Width = int.Parse(v, inv); break;
                    case "h": c.Height = int.Parse(v, inv); break;
                    case "warmup": c.Warmup = int.Parse(v, inv); break;
                    case "time": c.ViewTime = float.Parse(v, inv); break;
                    case "out": c.Out = v; break;
                    case "portraits": c.Portraits = v; break;
                    case "grips": c.Grips = v; break;
                    case "reloads": c.Reloads = v; break;
                    case "side": c.Side = v; break;
                    case "frames": c.Frames = int.Parse(v, inv); break;
                    case "ev": c.Ev = float.Parse(v, inv); break;
                    case "ground": c.GroundDebug = int.Parse(v, inv); break;
                    case "contact": c.Contact = float.Parse(v, inv); break;
                    case "groundgrad": c.GroundGrad = float.Parse(v, inv); break;
                    case "plantbias": c.PlantBias = float.Parse(v, inv); break;
                    case "usplan": c.UsPlan = v; break;
                    case "scenario": c.Scenario = v; break;
                    case "frag": c.Frag = v == "1" || v == "true"; break;
                    case "movie": c.Movie = float.Parse(v, inv); break;
                    case "sat": c.Sat = float.Parse(v, inv); break;
                    case "fog": c.Fog = float.Parse(v, inv); break;
                    case "sun": c.SunShare = float.Parse(v, inv); break;
                    case "amb": c.AmbShare = float.Parse(v, inv); break;
                    case "warm": c.Warm = float.Parse(v, inv); break;
                    case "fogfrom": c.FogFrom = float.Parse(v, inv); break;
                    case "fogto": c.FogTo = float.Parse(v, inv); break;
                    case "haze":
                        {
                            var hz = v.Split(':');
                            c.Haze = new[] { float.Parse(hz[0], inv), float.Parse(hz[1], inv), float.Parse(hz[2], inv) };
                            break;
                        }
                    case "skyev": c.SkyEv = float.Parse(v, inv); break;
                    case "skyrefl": c.NoSkyReflection = v == "0" || v == "false"; break;
                    case "refltest": SkyLighting.ReflectionTest = v == "1" || v == "true"; break;
                    case "lgg":
                        var lg = v.Split(':');
                        c.Lgg = new[] { float.Parse(lg[0], inv), float.Parse(lg[1], inv), float.Parse(lg[2], inv) };
                        break;
                    case "squadsmoke": c.SquadSmoke = v == "1" || v == "true"; break;
                    case "drill": c.Drill = v == "1" || v == "true"; break;
                    case "fieldcraft": c.Fieldcraft = v == "1" || v == "true"; break;
                    case "arms": c.Arms = v == "1" || v == "true"; break;
                    case "senses": c.Senses = v == "1" || v == "true"; break;
                    case "tags": c.Tags = v == "1" || v == "true"; break;
                    case "replay": c.Replay = v; break;
                    case "mark": c.Mark = int.Parse(v, inv); break;
                    case "thinking": c.Thinking = v == "1" || v == "true"; break;
                    case "arm":
                        // arm=us-rifle:0:-10  a card held on a lane at an x, to look at the lane selector.
                        var arm = v.Split(':');
                        c.Arm = arm[0];
                        c.ArmLane = arm.Length > 1 ? int.Parse(arm[1], inv) : 0;
                        c.ArmX = arm.Length > 2 ? double.Parse(arm[2], inv) : 0;
                        break;
                    case "gunnery": c.Gunnery = v == "1" || v == "true"; break;
                    case "ammo": c.Ammo = v == "1" || v == "true"; break;
                    case "tactics": c.Tactics = v == "1" || v == "true"; break;
                    case "fortune": c.Fortune = v == "1" || v == "true"; break;
                    case "firecontrol": c.FireControl = v == "1" || v == "true"; break;
                    case "ballistics": c.Ballistics = v == "1" || v == "true"; break;
                    case "vantage": c.Vantage = v == "1" || v == "true"; break;
                    case "commander": c.Commander = v == "1" || v == "true"; break;
                    case "cohesion": c.Cohesion = v == "1" || v == "true"; break;
                    case "bearing": c.Bearing = v == "1" || v == "true"; break;
                    case "inbound": c.Inbound = v == "1" || v == "true"; break;
                    case "fragcard": c.FragCard = v == "1" || v == "true"; break;
                    case "emplace": c.Emplace = v == "1" || v == "true"; break;
                    case "satchel": c.Satchel = v == "1" || v == "true"; break;
                    case "destruction": c.Destruction = v == "1" || v == "true"; break;
                    case "shootdown": c.Shootdown = v == "1" || v == "true"; break;
                    case "downed": c.Downed = v == "1" || v == "true"; break;
                    case "limp": c.Limp = v == "1" || v == "true"; break;
                    case "vcplan": c.VcPlan = v; break;
                    case "call":
                        // call=card:lane:x:tick, repeatable
                        var cl = v.Split(':');
                        // (x "auto": GRENADES played at an enemy in cover one of the side's men can reach, as simcs plays it.)
                        c.Calls.Add((cl[0], int.Parse(cl[1], inv), cl[2] == "auto" ? double.NaN : double.Parse(cl[2], inv), int.Parse(cl[3], inv)));
                        break;
                    case "wear": c.Wear = v == "1" || v == "true"; break;
                    case "taa":
                        var ta = v.Split(':');
                        c.Taa = System.Array.ConvertAll(ta, t => float.Parse(t, inv));
                        break;
                    case "tint":
                        var t = v.Split(':');
                        c.Tint = new[] { float.Parse(t[0], inv), float.Parse(t[1], inv), float.Parse(t[2], inv) };
                        break;
                    case "tone": c.Tone = v; break;
                    case "nopost": c.NoPost = v == "1" || v == "true"; break;
                    case "ui": c.NoUi = !(v == "1" || v == "true"); break;
                    case "sel": c.Select = v == "tab" ? -2 : int.Parse(v, inv); break;
                    case "keys": c.Keys = v == "1" || v == "true"; break;
                    case "credits": c.Credits = v == "1" || v == "true"; break;
                    case "hovercard": c.HoverCard = v; break;
                    case "pointer":
                        var pt = v.Split(':');
                        c.Pointer = new[] { float.Parse(pt[0], inv), float.Parse(pt[1], inv) };
                        break;
                    case "gunner": c.Gunner = v == "1" || v == "true"; break;
                    case "radioman": c.RadioMan = v == "1" || v == "true"; break;
                    case "men": c.Men = v == "1" || v == "true"; break;
                    case "spread": c.SpreadKind = int.Parse(v, inv); break;
                    case "slope": c.Slope = float.Parse(v, inv); break;
                    case "hide": c.Hide = v.Split('+'); break;
                    case "feet": c.NoFeet = v == "0" || v == "false"; break;
                    case "mantle": c.Mantle = float.Parse(v, inv); break;
                    case "mortar": c.Mortar = v == "1" || v == "true"; break;
                    case "satchelthrow": c.SatchelThrow = v == "1" || v == "true"; break;
                    case "squadthrow": c.SquadThrow = int.Parse(v, inv); break;
                    case "towerfall": c.TowerFall = int.Parse(v, inv); break;
                    case "towerfrom": c.TowerFrom = float.Parse(v, inv); break;
                    case "towerbuckle": c.TowerBuckle = int.Parse(v, inv); break;
                    case "towerseed": c.TowerSeed = int.Parse(v, inv); break;
                    case "bridgefall": c.BridgeFall = int.Parse(v, inv); break;
                    case "bridgehits": c.BridgeHits = int.Parse(v, inv); break;
                    case "holdwill": c.HoldWill = v == "1" || v == "true"; break;
                    case "towerway": c.TowerWay = float.Parse(v, inv); break;
                    case "glasses":
                    {
                        var xy = v.Split(':');
                        c.Glasses = new[] { float.Parse(xy[0], inv), float.Parse(xy[1], inv) };
                        break;
                    }
                    case "soldier": c.Soldier = float.Parse(v, inv); break;
                    case "eye": c.Eye = System.Array.ConvertAll(v.Split(':'), t => float.Parse(t, inv)); break;
                    case "edge": c.Edge = float.Parse(v, inv); break;
                    case "contactsun": c.ContactSun = float.Parse(v, inv); break;
                    case "dead": c.Dead = v == "1" || v == "true"; break;
                    case "soldieryaw": c.SoldierYaw = float.Parse(v, inv); break;
                    case "take": c.Take = v == "1" || v == "true"; break;
                    case "near": c.NoNear = v == "0" || v == "false"; break;
                    // (A phone held sideways, PLAN §12.129: its HUD and its camera, at the size w and h say.)
                    case "phone": { bool on = v == "1" || v == "true"; UI.Hud.ForcePhone = on; Page.TouchOverride = on; break; }
                    case "screen":
                        if (v != "start" && v != "settings" && v != "end" && v != "campaign" && v != "requisition")
                            throw new ArgumentException($"capture: screen must be start, settings, end, campaign or requisition, not \"{v}\"");
                        c.Screen = v;
                        break;
                    case "aa":
                        if (v != "taa" && v != "smaa" && v != "fxaa" && v != "none")
                            throw new ArgumentException($"capture: aa must be taa, smaa, fxaa or none, not \"{v}\"");
                        c.Aa = v;
                        break;
                    // An unknown key is an error, not a no-op. The three.js
                    // harness silently dropped "--wind 0" ('0' is falsy) and
                    // three flicker diagnoses in a row were wrong because of it.
                    default: throw new ArgumentException($"capture: unknown key \"{k}\"");
                }
            }
            return c;
        }

        public override string ToString()
            => $"seed={Seed},tick={Tick},x={CameraX.ToString(CultureInfo.InvariantCulture)},"
             + $"w={Width},h={Height},warmup={Warmup},time={ViewTime.ToString(CultureInfo.InvariantCulture)},aa={Aa}";
    }
}
