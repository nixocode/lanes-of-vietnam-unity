namespace LanesOfVietnam.Sim
{
    /// <summary>
    /// Every number the simulation balances on, in one place.
    ///
    /// Ported from the three.js build, where each of these was either measured
    /// with the balance harness over 48 seeds or found by ablation against a
    /// floor plan. They carry across rather than being re-guessed because the
    /// port is exact: the RNG was parity-checked at 31,500 draws, and the match
    /// itself is checked tick-for-tick against the original by
    /// <c>tools/parity</c>. Same seed, same match, same numbers.
    ///
    /// Constants, not a ScriptableObject. A designer-editable asset would be
    /// lovely and would also mean a match is no longer a pure function of
    /// (seed, plan, orders) — the balance harness would be measuring whatever
    /// happened to be on disk. If these need to vary, they get passed into the
    /// match as a parameter so they are part of the input, not ambient state.
    ///
    /// Integer tick counts are literals with the seconds beside them. The
    /// original computes them with <c>Math.round(seconds * TICK_HZ)</c>, and a
    /// C# cast truncates: <c>0.35 * 20</c> is 6.9999999 in float, which
    /// truncates to 6 where JavaScript rounds to 7. Literals cannot drift.
    /// </summary>
    public static class Tune
    {
        /// <summary>Simulation rate. The view interpolates between ticks.</summary>
        public const int TickHz = 20;

        /// <summary>1/20 s, in double exactly as the original computes it.</summary>
        public const double Dt = 1.0 / TickHz;

        /// <summary>
        /// A match is decided on morale past this, so a stalemate cannot run
        /// for ever. Twelve minutes, as the original: the time endings are
        /// part of what the audit proves reachable, and moving the cap moves
        /// them.
        /// </summary>
        public const int MaxTicks = TickHz * 60 * 12;

        // --- the map ---------------------------------------------------------

        /// <summary>
        /// Playable extent along X, each way from the centre.
        ///
        /// 45 m, not the 120 m this started at. A 240 m battlefield is six
        /// frames wide at a 19 degree lens, and two sides that open fire at
        /// 46 m stop closing at 46 m — the whole firefight settled just
        /// outside the picture. Found only once the sim was rendered.
        /// </summary>
        public const double HalfLength = 45;

        /// <summary>
        /// Z of each lane. <b>Two</b>, per §5: the near lane along the front of
        /// the position, the far lane along the track and the treeline. The
        /// track itself is not a lane; it is where crossing happens.
        /// </summary>
        public static readonly double[] Lanes = { 7.0, -6.0 };
        /// <summary>The most lanes a map may have (MapDef.Lanes): the lane index's stride.</summary>
        public const int MaxLanes = 4;

        // --- squads ----------------------------------------------------------

        public const int SquadMin = 3;
        public const int SquadMax = 6;

        /// <summary>Spacing between formation slots, along the lane.</summary>
        public const double SlotGap = 2.6;

        /// <summary>
        /// Men per side at the start, scaled with the lane count. Going from
        /// three lanes to two without touching this made the fighting half
        /// again as dense and the mirror matchup measurably unfair (29%, with
        /// an interval that excluded 50%).
        /// </summary>
        public const int OpeningStrength = 16;

        // --- movement --------------------------------------------------------

        public const double SpeedStand = 2.0;
        public const double SpeedCrouch = 1.1;
        public const double SpeedProne = 0.45;

        public static double Speed(Posture p) => p switch
        {
            Posture.Standing => SpeedStand,
            Posture.Crouched => SpeedCrouch,
            _ => SpeedProne,
        };

        /// <summary>
        /// How fast an anchor advances under orders, m/s. Slower than a man
        /// walks, so the formation keeps together.
        /// </summary>
        public const double MarchSpeed = 1.35;

        /// <summary>How far ahead of its lead man an anchor may get (§9 finding 1).</summary>
        public const double AnchorLeash = 3.0;

        /// <summary>
        /// Window for the "is moving" test, in ticks, and the distance that
        /// counts as progress across it. Motion this tick is not movement.
        /// </summary>
        public const int MoveWindow = 6;        // 0.3 s
        public const double MoveEpsilon = 0.12;

        // --- fire ------------------------------------------------------------

        /// <summary>
        /// Engagement range. 28 m, not the 46 m this started at — it decides
        /// where the fight happens, and at 46 the whole firefight settled just
        /// outside the frame.
        /// </summary>
        public const double Range = 28;

        public const int Cooldown = 22;         // 1.1 s

        /// <summary>
        /// How long a man with no target waits before looking again. Without
        /// it he rescans every living man twenty times a second for ever;
        /// profiled at 55% of the whole simulation.
        /// </summary>
        public const int ScanIdle = 5;          // 0.25 s

        public const double HitBase = 0.16;
        public const double HitAtRange = 0.22;

        /// <summary>
        /// The miss is the point. It buys pin on the man it passed and on
        /// everyone near him, which is how fire suppresses a position rather
        /// than a man.
        /// </summary>
        public const double PinPerNearMiss = 0.20;
        public const double PinSplash = 3.2;
        public const double PinDecay = 0.22;

        /// <summary>Prone men recover faster: getting down is what recovering is.</summary>
        public const double PinDecayProne = 1.45;

        /// <summary>Past this a man goes to ground and stops advancing.</summary>
        public const double PinDrop = 0.35;

        /// <summary>Past this he mostly stops shooting.</summary>
        public const double PinStop = 0.72;

        // --- grenades (MatchOptions.Frag, Part 2) --------------------------------
        // A design translation, not numbers from the 2D game (§12.8 item 5): it
        // gives cover a counter at close range, the way a real assault breaks
        // a position the rifles cannot.
        /// <summary>Carried per man: an M26 or a Chinese stick grenade or two.</summary>
        public const int GrenadesCarried = 2;
        /// <summary>A throw from cover, or from a knee: 20 m, and never at his own feet.</summary>
        public const double FragRange = 20, FragMin = 7;
        /// <summary>Emplace: ticks a mortar man has to be still before his first round (set up and laid), and ticks he takes to pack it up.</summary>
        public const int EmplaceTicks = TickHz * 3, PackTicks = TickHz * 2;
        /// <summary>
        /// Satchel: charges a sapper or an engineer carries; metres from a position he throws one into it from; the
        /// metres it lands off its middle at most; its fuse; its burst (metres, chance at its centre, what a
        /// position's protection is worth against it); the ticks between one man's throws; and the position it
        /// bursts within 3 m of: its protection down to four tenths, for twenty seconds.
        /// </summary>
        public const int SatchelsCarried = 2, SatchelFuse = TickHz * 2, SatchelGap = TickHz * 4, SatchelBreachTicks = TickHz * 20;
        public const double SatchelReach = 9, SatchelScatter = 1.5, SatchelRadius = 5.5, SatchelKill = 0.85, SatchelCoverFactor = 0.9,
                            SatchelBreachWithin = 3, SatchelBreachLeft = 0.4;
        /// <summary>
        /// Destruction: what a burst takes from a structure's strength (1 whole) at its foot or on its platform: a
        /// rocket's half, a mortar bomb's a quarter, a satchel charge's two thirds, an artillery shell's (at the
        /// barrage's power, TowerShellPower) a third, scaled by its power (an air strike's bomb, at twice and more,
        /// two thirds); within metres of its middle; the chance a man on it is killed when it falls; and how far off
        /// "away from the last burst" it may fall, radians either way.
        /// </summary>
        public const double TowerRocket = 0.5, TowerMortar = 0.25, TowerSatchel = 0.7, TowerShell = 0.34, TowerShellPower = 0.30,
                            TowerHitRadius = 4.0, TowerFallKill = 0.65, TowerFallSpread = 0.7;
        /// <summary>Destruction: metres from a tower's middle within which a round fired at the men up on it strikes the tower itself.</summary>
        public const double TowerStruck = 6.5;

        /// <summary>
        /// Water (MatchOptions.Water). A man in a river goes at SwimPace of a walk, cannot fire or throw, has no cover and
        /// is hit SwimExposed times as often. A bridge takes BridgeStrength (the tower 1; a rocket's burst on it 0.5, a
        /// satchel charge 0.7: two or three on its deck bring it down; the owner, 2026-10-17, "bridge needs to collapse if
        /// hit too much", where 1.4 had taken three to nine) from bursts within BridgeHitRadius of its deck; its fall kills BridgeFallKill of the men on
        /// it. Sappers or engineers at a fallen bridge's end rebuild it in BridgeRebuildSeconds while they are not pinned,
        /// and it stands again at BridgeRebuilt of its strength. A squad crossing makes for BridgeBank past the far edge.
        /// </summary>
        public const double SwimPace = 0.5, SwimExposed = 1.5, BridgeStrength = 1.0, BridgeHitRadius = 4.5, BridgeFallKill = 0.35,
                            BridgeRebuildSeconds = 25, BridgeRebuilt = 0.5, BridgeWorkReach = 4.5, BridgeBank = 2.5;

        /// <summary>
        /// Heights (MatchOptions.Heights): a man shooting at one higher than him hits Uphill less often a metre of it (but
        /// never under UphillFloor of what he would), and at one lower a little more, Downhill a metre to DownhillCap.
        /// </summary>
        public const double Uphill = 0.08, UphillFloor = 0.55, Downhill = 0.035, DownhillCap = 1.2;
        /// <summary>
        /// Slopes (MatchOptions.Slopes): going up a hill a man's pace is multiplied by 1 - Climb x its slope (metres up a
        /// metre along), never under ClimbFloor; a man higher than another sees him SightPerMetre further a metre of it.
        /// </summary>
        public const double Climb = 1.1, ClimbFloor = 0.5, SightPerMetre = 1.5;
        /// <summary>Slopes: what a metre of a hill's height is worth to a squad choosing cover (a position's quality counts 3).</summary>
        public const double HighGroundWorth = 0.3;
        /// <summary>FragCard: the most men of the nearest squad who throw when GRENADES is played.</summary>
        public const int FragCardThrowers = 3;
        /// <summary>With Arms, where every distance is the frame's: a throw is 12 m, and not inside 5.</summary>
        public const double ArmsFragRange = 12, ArmsFragMin = 5;
        /// <summary>Chance a tick, while he has a target, that he throws: about one second's hesitation.</summary>
        public const double FragThrowChance = 0.05;
        /// <summary>Ticks between one man's throws.</summary>
        public const int FragInterval = 160;
        /// <summary>Flight plus fuse: an M26's 4-5 s fuse, less the time he cooks it.</summary>
        public const int FragFuse = 50;
        /// <summary>Scatter of the landing point: a fixed part plus a share of the distance thrown.</summary>
        public const double FragScatterFixed = 0.7, FragScatterPerMetre = 0.1;
        /// <summary>Lethal radius, and the chance at the centre.</summary>
        public const double FragRadius = 5, FragKill = 0.6;
        /// <summary>What the burst suppresses.</summary>
        public const double FragPinRadius = 11, FragPin = 0.55;
        /// <summary>Cover barely helps against a grenade that comes down inside it; lying flat in the open helps more.</summary>
        public const double FragCoverFactor = 0.85, FragProneFactor = 0.55;

        // --- drill (MatchOptions.Drill, Part 2) ----------------------------------------
        /// <summary>Ticks an order stands once given (1.5 s), unless the new order is to fall back.</summary>
        public const int DrillDwell = 30;
        /// <summary>Metres from his place inside which a man does not move.</summary>
        public const double DrillSlack = 0.35;

        // --- fieldcraft (MatchOptions.Fieldcraft, Part 2) ------------------------------
        /// <summary>Metres from the middle of the lane to the file either side of it.</summary>
        public const double FileGap = 1.45;
        /// <summary>Metres between the men of a squad as it arrives.</summary>
        public const double SpawnGap = 1.3;
        /// <summary>Metres a man stands either side of his squad's file.</summary>
        public const double FileStagger = 0.45;
        /// <summary>A man whose place in the file is less than this behind him waits for the file to come up, rather than walk back to it.</summary>
        public const double FileWait = 6;
        /// <summary>A squad comes no nearer than this to an enemy it can see, unless it is assaulting.</summary>
        public const double StandOff = 12;
        /// <summary>How far ahead the enemy is counted when deciding to assault.</summary>
        public const double AssaultReach = 18;
        /// <summary>It assaults an enemy this far outnumbered (or one that is pinned: mean pin past PinDrop).</summary>
        public const double AssaultOdds = 2;
        /// <summary>A man this close to an enemy goes for him; half of it when he cannot see him (smoke, grass).</summary>
        public const double ChargeRange = 6;
        /// <summary>Hand to hand.</summary>
        public const double MeleeRange = 2.0;
        public const int MeleeCooldown = 18;
        /// <summary>The chance a blow kills, before the striker's suppression and the other man's state.</summary>
        public const double MeleeKill = 0.5;
        /// <summary>What a blow that does not kill does to the man it was aimed at.</summary>
        public const double MeleePin = 0.25;
        /// <summary>Inside this a shot is the likelier to hit the nearer it is: by CloseBonus at the muzzle.</summary>
        public const double CloseRange = 10, CloseBonus = 1.5;
        /// <summary>
        /// A rifle round goes through a man. One that kills carries on this far
        /// along its line, and a man within ThroughWidth of that line may be hit:
        /// ThroughChance that it reaches him, ThroughKill that it kills (it
        /// pins him and everyone by him regardless).
        /// </summary>
        public const double ThroughReach = 12, ThroughWidth = 0.6, ThroughChance = 0.5, ThroughKill = 0.5, ThroughPin = 0.35;
        /// <summary>A man killed beside you: every friend within FearRadius takes this much suppression.</summary>
        public const double FearRadius = 6, FearPin = 0.18;
        /// <summary>A man at rest sets off again when his place is this far from him, and is at rest again this near it.</summary>
        public const double SetOff = 0.9, Arrive = 0.12;
        /// <summary>A halted man further than this from his place gets up to go to it; nearer, he goes as he is.</summary>
        public const double KneelWithin = 4;
        /// <summary>How near the enemy has to be for a halted squad to go to ground: in contact, not on the march.</summary>
        public const double Contact = 45;
        /// <summary>Ticks a squad's decision to assault, or to close to its fighting distance, stands once made (3 s, 2 s).</summary>
        public const int ChargeTicks = TickHz * 3, ClosingTicks = TickHz * 2;
        /// <summary>Ticks a squad stays in cover it has reached before it makes for the next (3 s), and in a trench, which it had to climb into (8 s).</summary>
        public const int CoverPause = TickHz * 3, DugPause = TickHz * 8;
        /// <summary>A squad that fights from this near or nearer (sappers) comes up bent double while nobody has seen it.</summary>
        public const double Stalks = 8;
        /// <summary>A squad told to hold in the open makes for cover this near instead.</summary>
        public const double DashToCover = 12;
        /// <summary>Ticks a squad sent out of a position keeps going whatever its plan thinks (20 s), if it finds no cover sooner.</summary>
        public const int SentTicks = TickHz * 20;
        /// <summary>Ticks to climb into a trench, and out of one.</summary>
        public const int VaultInTicks = 14, VaultOutTicks = 18;
        /// <summary>Morale a side loses with a built position (about two men's worth), and with a crater or a bank.</summary>
        public const double PositionMorale = 0.05, GroundMorale = 0.02;

        // --- squad smoke (MatchOptions.SquadSmoke, Part 2) -----------------------------
        /// <summary>An M18 or two per squad.</summary>
        public const int SquadSmokeCarried = 1;
        /// <summary>
        /// A thrown canister: much less than the fire-mission screen (14 m,
        /// 22 s). Smoke here blocks every firing line through it outright, so
        /// it is kept small. Measured over 48 seeds, ceiling v ceiling: 7 m and
        /// 16 s on any advance halved the match (189 -> 84 s) and made ground
        /// the main cause of breaking (0.08 -> 0.79 morale). 3.5 m and 8 s on
        /// a stalled bound takes it to 148 s.
        /// </summary>
        public const double SquadSmokeRadius = 3.5;
        public const int SquadSmokeTicks = TickHz * 8;
        /// <summary>The squad's mean pin before it pops smoke: pinned past firing back, not merely down.</summary>
        public const double SquadSmokePin = PinStop;
        /// <summary>How far toward the enemy it lands, as a share of the distance.</summary>
        public const double SquadSmokeReach = 0.4;

        /// <summary>
        /// A pinned man fires this much as often, rather than not at all. A
        /// hard cutoff makes a firefight flip between two states.
        /// </summary>
        public const double PinnedFireRate = 0.18;

        /// <summary>
        /// Minimum ticks in a posture before it may change. Every input that
        /// picks a stance is a threshold, and in a firefight they chatter on
        /// it; one dwell where they funnel through beats debouncing each.
        /// </summary>
        public const int PostureDwell = 16;     // 0.8 s

        /// <summary>
        /// MatchOptions.Possess: the dwell for a man the player walks (0.3 s): he goes down or gets up when he is told, a
        /// little after, not the 0.8 s the squads' own chatter needs; how far beyond the outermost lanes he may go (m, sim z);
        /// and "on me": how far behind him his squad's nearest men keep, the gap between them, and how far to each side.
        /// </summary>
        public const int HeldDwell = 6;
        public const double HeldMargin = 6.0;
        public const double OnMeBehind = 2.0, OnMeGap = 1.6, OnMeSide = 1.4;

        /// <summary>
        /// MatchOptions.Possess, stage 2: the player's rifle. How far off a man's body the crosshair may be and the round still
        /// be meant for him, its scatter deciding whether it finds him (m: from the hip, down the sights, in the scope at its two powers); what the way he holds it
        /// does to the chance the rules give (the hip is a snapshot, the sights an aimed shot, the scope more); what is left
        /// of that on his feet (in place of the rules' third, which is a man in a firefight who has not chosen to stand) and
        /// walking; and how far past his weapon's own distance he may put a round (the scope further).
        /// </summary>
        public static readonly double[] AimWidth = { 1.0, 0.8, 0.6, 0.5 };
        /// <summary>
        /// Free aim (the owner, 2026-12-09: "no aim assist, will be played with mouse"): a man is hit where his body is, a
        /// round within this of the line of his body (m: half a man's breadth). The crosshair this far off it and a round
        /// still finds him only by its scatter.
        /// </summary>
        public const double AimHitRadius = 0.3;
        /// <summary>How far past the man a missed round of the player's may come down, beyond the metre and a half it always goes (m).</summary>
        public const double AimMissPast = 6.0;
        /// <summary>
        /// The player's rounds go where he aims, give or take (the owner's playtest, 2026-12-09: "i cant hit anything with
        /// any gun"): their scatter, metres at the man for every metre to him, from the hip, down the sights, in the scope at
        /// its two powers; more walking, more on his feet, more for each round of a burst held on. A round finds him with the chance a round
        /// scattered so lands within AimHitRadius of his body, then what his cover leaves of him.
        /// </summary>
        public static readonly double[] AimScatter = { 0.03, 0.008, 0.003, 0.002 };
        public static readonly double[] AimScatterWalking = { 0.015, 0.012, 0.020, 0.025 };
        public static readonly double[] AimScatterStanding = { 0.004, 0.002, 0.004, 0.005 };
        public const double AimScatterHeld = 0.006, AimScatterPinned = 0.02, AimMost = 0.95;
        /// <summary>
        /// Bringing the rifle onto a man takes a moment: his aim moved more than AimJump (m), or the sights just raised, the
        /// scatter is the more by AimSettling at first, gone over AimSettle ticks (0.75 s).
        /// </summary>
        public const double AimJump = 2.0;
        /// <summary>The sine of the turn (2 degrees) that brings his rifle onto somewhere new, from the line through his last aim.</summary>
        public const double AimJumpTurn = 0.035;
        public static readonly double[] AimSettling = { 0.02, 0.03, 0.03, 0.03 };
        public const int AimSettle = 15;
        /// <summary>How far he may put a round, times his weapon's own distance (which is the drill's, measured for men firing on their own).</summary>
        public const double AimReach = 3.0, AimReachScope = 4.0;
        /// <summary>A round that finds nobody still pins the men near where it comes down, by this much of a near miss.</summary>
        public const double AimLoosePin = 0.6;
        /// <summary>
        /// The player's rifle as fast as he works it: the ticks between two rounds of a rifle (0.3 s: the drill's second a
        /// round is a man choosing his shots, not the rifle), and a sniper's bolt (2 s, not the drill's four).
        /// </summary>
        public const int HeldRifleGap = 6, HeldBoltGap = 30;
        /// <summary>
        /// A sniper's bolt worked after his round (ticks, 0.8 s of HeldBoltGap's 1.5): his eye off the scope while he works
        /// it (the owner, 2026-12-10: no bolt cycle between shots), then back on and settling (AimSettle) for the rest.
        /// </summary>
        public const int HeldBoltWork = 16;
        /// <summary>A belt-fed gun or a sub-machine gun held on: a round every this many ticks (0.1 s, ten a second).</summary>
        public const int HeldAutoGap = 2;
        /// <summary>
        /// The player's rifle: a round fired this soon after his last (ticks) is not aimed as the first was; at once after it,
        /// it has <see cref="HeldQuickHit"/> of the chance, coming back to the whole over this second.
        /// </summary>
        public const int HeldSettle = 20;
        public const double HeldQuickHit = 0.6;
        /// <summary>The player's grenade: the ticks before he can throw another (2 s).</summary>
        public const int HeldThrowGap = 40;
        /// <summary>
        /// MatchOptions.Stride: how far the walked man throws, m. A soldier's throw with a lemon is thirty metres and more; the
        /// computer's men throw to FragRange (20) as they always did. PLAN §12.183.
        /// </summary>
        public const double HeldFragRange = 32;

        /// <summary>
        /// MatchOptions.Marksman (PLAN §12.169; the owner, 2026-12-20: "we really need to improve movement, shooting, (hits)").
        /// With the old dials a walked rifleman steady down his sights on a man found him with 16% of his rounds (`simcs
        /// scenario razorback 24 side=us level=veteran gunner=sights`): the man's cover took four fifths of the chance as a
        /// throw of a die whatever the crosshair was on, and the scatter at 32 m was half a man's breadth again. So: the
        /// scatter of a steady rifle (metres at the man for every metre to him, by the hold, as AimScatter, and the shake of
        /// fear and of a first sight picture, as AimScatterPinned and AimSettling); what a follow-up round at once after the
        /// last keeps of the chance (in place of HeldQuickHit); and a man in cover is a smaller mark, not a coin: the width of
        /// him the cover leaves is AimHitRadius less MarksCoverShrink of it for each whole of the cover's worth, but never less
        /// than MarksCoverLeast of it (a head and shoulders over a parapet), and a round that pierces still counts as before.
        /// </summary>
        public static readonly double[] MarksScatter = { 0.025, 0.004, 0.0015, 0.001 };
        public const double MarksScatterPinned = 0.012, MarksQuickHit = 0.85, MarksCoverShrink = 0.7, MarksCoverLeast = 0.4;
        public static readonly double[] MarksSettling = { 0.02, 0.015, 0.015, 0.015 };
        /// <summary>Marksman: walking, the scatter is the more by this (in place of AimScatterWalking): a moving rifle is not a steady one.</summary>
        public static readonly double[] MarksScatterWalking = { 0.02, 0.025, 0.03, 0.035 };

        /// <summary>
        /// MatchOptions.Stride (PLAN §12.169): the walked man's paces (m/s) on his feet at a walk and at a run (the run the
        /// quickest of the doubles' clips, 2.65 m/s, at 1.25 of its cadence: a soldier with his kit at a jog), on a knee and
        /// flat; down the sights or in a scope he goes no faster than MarksAimPace, and does not run; getting up takes this
        /// share of what it takes anyone (Gunnery.RiseTicks); up a hill, his pace is cut by StrideClimb a metre up a metre
        /// along (anyone's, Tune.Climb, is 1.1), never under StrideClimbFloor (0.5). The walk was 1.6 until the map thread's
        /// playtest of 2026-12-20 found the walk up The Razorback's stairs slow.
        /// </summary>
        public const double StrideClimb = 0.6, StrideClimbFloor = 0.7;
        public const double StrideWalk = 1.8, StrideRun = 3.3, StrideCrouch = 1.35, StrideProne = 0.6, StrideAimPace = 1.1, StrideRise = 0.5;

        /// <summary>
        /// Hit multiplier on a man moving with no cover. 1.4 by sweep: at 2.2
        /// the tool-using plan beat the floor 98% of the time, which makes the
        /// tools compulsory rather than valuable.
        /// </summary>
        public const double MovingInOpen = 1.4;

        public const double ExposureStand = 1.0;
        public const double ExposureCrouch = 0.68;
        public const double ExposureProne = 0.42;

        public static double Exposure(Posture p) => p switch
        {
            Posture.Standing => ExposureStand,
            Posture.Crouched => ExposureCrouch,
            _ => ExposureProne,
        };

        // --- cover -----------------------------------------------------------

        /// <summary>How close across the lane a man must tuck in to be behind cover.</summary>
        public const double CoverRadius = 2.2;
        public const double CoverLengthMin = 5;
        public const double CoverLengthMax = 15;

        /// <summary>
        /// How far a holding squad will go for better cover. Unbounded, "hold"
        /// walks a defender up the map one position at a time.
        /// </summary>
        public const double HoldRadius = 18;

        /// <summary>
        /// Each man past capacity costs everyone in the cover this much, or
        /// every squad piles into the single best berm.
        /// </summary>
        public const double CrowdingPenalty = 0.22;

        /// <summary>
        /// Multiplier on what cover is worth. 1.2 by sweep against the floor
        /// plan: 1.0 gives 52% (cover buys nothing net), 1.4 gives 90% and is
        /// dominant.
        /// </summary>
        public const double CoverBoost = 1.2;

        /// <summary>
        /// Holding one position this long gets it ranged in — a warning, then
        /// accurate fire — so holding ground is a timing decision, not a free
        /// win.
        /// </summary>
        public const double RangeInSeconds = 14;
        public const double RangedInBonus = 1.9;
        public const double RangeInDecay = 2.5;

        // --- bounding --------------------------------------------------------

        /// <summary>
        /// Nobody crosses swept ground unless someone is covering them. Swept
        /// means the side's mean pin in the lane is at least this.
        /// </summary>
        public const double BoundSweepPin = 0.18;

        // --- the arc ---------------------------------------------------------

        /// <summary>
        /// The opening cannot last for ever if neither side finds the other.
        /// Contact lands at 8-13 s across seeds; this is the guard.
        /// </summary>
        public const double OpeningMaxSeconds = 45;

        public const double MoralePerCasualty = 0.028;
        public const double MoralePerGround = 0.00022;
        public const double SquadBreak = 0.5;

        /// <summary>
        /// A withdrawn squad rallies once its mean pin falls below this.
        /// Without a rally, falling back was a one-way door and measured worse
        /// than never retreating at all.
        /// </summary>
        public const double RallyPin = 0.06;

        public const double CpPerSecond = 0.9;

        /// <summary>
        /// Most men a side may have alive at once. Also what a lane game is:
        /// the map holds what it holds.
        /// </summary>
        public const int ForceCap = 40;
        public const double CpPerSquad = 22;
        public const int ReinforceEvery = TickHz * 6;

        // --- concealment and veterancy ----------------------------------------

        /// <summary>
        /// How close before a concealed man is spotted, by posture. Concealment
        /// is a state a man is in and can lose, not a property of being VC.
        /// </summary>
        public const double SpotRangeProne = 9;
        public const double SpotRangeCrouch = 16;
        public const double SpotRangeStand = 26;
        public const double SpotMovingBonus = 9;

        public static double SpotRange(Posture p) => p switch
        {
            Posture.Standing => SpotRangeStand,
            Posture.Crouched => SpotRangeCrouch,
            _ => SpotRangeProne,
        };

        // --- senses (MatchOptions.Senses) ---------------------------------------

        /// <summary>A man kneeling or flat behind cover is seen from this fraction of the distance.</summary>
        public const double SightInCover = 0.75;
        /// <summary>A man who has just fired is seen from this far, for this long: the flash and the report.</summary>
        public const double SightFired = 40;
        public const int SightFiredTicks = 60;
        /// <summary>A man pinned flat has his face in the dirt; a sniper has a scope.</summary>
        public const double SightPinned = 0.6;
        public const double SightScope = 1.5;
        /// <summary>Ticks a squad keeps another in sight after it last saw it (3 s), and remembers where it was (15 s).</summary>
        public const int SenseKeep = 60, SenseMemory = 300;
        /// <summary>
        /// Eyes (PLAN §12.109): a man is seen from EyesProne flat, EyesCrouch kneeling and EyesStand on his feet, EyesMoving
        /// further moving, EyesFired for three seconds after he fires; and a squad keeps a squad in sight EyesKeep ticks
        /// after it last saw it (a man watches where the enemy went to ground).
        /// </summary>
        public const double EyesProne = 16, EyesCrouch = 26, EyesStand = 38, EyesMoving = 10, EyesFired = 55;
        public const int EyesKeep = 100;
        /// <summary>Night (PLAN §12.117): of the way a man is seen by day, how far he is seen at night, unless he has just fired.</summary>
        public const double NightSight = 0.6;
        /// <summary>
        /// Mist (PLAN §12.151, The Razorback): of the way a man is seen on a clear day, how far he is seen in a morning mist,
        /// unless he has just fired.
        /// </summary>
        public const double MistSight = 0.8;
        /// <summary>Rally (PLAN §12.155): how much of a squad's spread, across its lane and along it, its men keep as they come on in a cave's mouth.</summary>
        public const double CaveFile = 0.3;
        /// <summary>
        /// Screens (PLAN §12.151): a line of sight goes through at most BambooSeen metres of a bamboo stand; any more and the
        /// stand hides what is past it. (A man at a stand's edge sees out of it, and two men inside one see each other.)
        /// </summary>
        public const double BambooSeen = 1.5;
        /// <summary>Belts (PLAN §12.190): a line of sight shorter than this goes through a belt; a longer one through more
        /// than BambooSeen metres of it does not. Long sight down a lane is cut; a fight across the belt is not.</summary>
        public const double BeltNear = 30;
        /// <summary>
        /// Terraces (PLAN §12.151): a stair through a terrace wall is StairHalf metres either side of its middle; the wall's
        /// top stands WallLip over the ground above it (logs and earth along its edge).
        /// </summary>
        public const double StairHalf = 1.2, WallLip = 0.5;
        /// <summary>
        /// Rally (PLAN §12.151): a side musters at a position it holds, or at a cave mouth of its own, only with no enemy
        /// within RallyClear metres of it; and RallyBack metres behind the position, not in it.
        /// </summary>
        public const double RallyClear = 18, RallyBack = 3;
        public static double EyesRange(Posture p) => p == Posture.Standing ? EyesStand : p == Posture.Crouched ? EyesCrouch : EyesProne;
        /// <summary>
        /// Overwatch (PLAN §12.109): a squad of LeapMen or more with the enemy in sight and in reach never moves all at once
        /// further than LeapDash: it goes by halves. Going in, a half rushes LeapTicks while the other fires, and the
        /// squad's front comes on at LeapPace of its pace.
        /// </summary>
        public const int LeapMen = 3, LeapTicks = 60;
        public const double LeapDash = 4, LeapPace = 0.6;
        /// <summary>
        /// Overwatch: a rifle's, a machine gun's or a submachine gun's reach is OverFire times its own distance, OverMost
        /// metres further at most; a shot beyond its own distance waits OverCooldown times its pace (Tactics' 3.5).
        /// </summary>
        public const double OverFire = 1.7, OverMost = 14, OverCooldown = 2.0;
        /// <summary>Squads of a side this near each other pass the word of what they see.</summary>
        public const double WordRange = 30;
        /// <summary>An enemy squad in the other lane counts as this much further off when a squad picks the one it deals with.</summary>
        public const double LanePenalty = 6;
        /// <summary>Gunnery: as much, so that an enemy squad in its own lane it knows of is always the one a squad deals with.</summary>
        public const double LaneShun = 1000;
        /// <summary>
        /// A squad acts on an enemy it knows of inside this, or inside its own fighting distance and this much more if that is further.
        /// (At rifle range, 20 m, a squad coming up to a firefight strolled upright through its own
        /// firing line until it was itself that near; 28 is a machine gun's reach, near enough.)
        /// </summary>
        public const double ContactNear = 28, ContactPast = 6;
        /// <summary>How much faster than a march a squad moves between cover with the enemy in sight: a rush, not a walk.</summary>
        public const double RushPace = 1.45;
        /// <summary>Once in contact it stays in it until the enemy is this much further off again.</summary>
        public const double ContactSlack = 8;
        /// <summary>A squad fighting one in the other lane stays level with it until it is this far behind.</summary>
        public const double FlankPast = 4;
        /// <summary>Ticks at first contact before the squad moves: everyone drops where he is.</summary>
        public const int ContactTicks = 20;
        /// <summary>Ticks a task stands before the squad may take another (falling back is obeyed at once).</summary>
        public const int TaskMin = 40;
        /// <summary>Ticks in a firefight before it closes or goes in; ticks before it moves on from an enemy that is not in front of it.</summary>
        public const int FirefightMin = 80, FirefightMax = 240;
        /// <summary>Ticks a move forward under fire may last, and an assault before it is judged again.</summary>
        public const int CloseMax = 200, AssaultMax = 160;
        /// <summary>Ticks a squad runs for before it stops whether or not it has reached anything.</summary>
        public const int WithdrawMax = 300;
        /// <summary>At contact a squad takes cover within this of it, whichever way; falling back, the nearest behind it within this.</summary>
        public const double GroundReach = 10, WithdrawReach = 32;
        /// <summary>It takes no cover this near an enemy it knows of.</summary>
        public const double GroundClear = 6;
        /// <summary>How much faster than a march a squad falls back.</summary>
        public const double WithdrawPace = 1.5;
        /// <summary>A man firing at a squad his own has in sight, at a man of it he cannot himself see, fires this much slower; a machine gun's bursts on cover it has lost sight of pin this fraction.</summary>
        public const double BlindCooldown = 2.0, SuppressPin = 0.6;

        // --- gunnery (MatchOptions.Gunnery) ---------------------------------------

        /// <summary>A bullet is fired at a man no further across from the firer than this times how far he is along the lane.</summary>
        public const double ArcSlope = 0.5;
        /// <summary>Ticks a man has been still before he fires (0.2 s), and before he goes down from his feet (0.4 s).</summary>
        public const int SteadyTicks = 4, RestToKneel = 8;
        /// <summary>A man on his feet takes this share of his chances to fire, and hits this often against a man who is down.</summary>
        public const double StandingFire = 0.1, StandingHit = 0.33;
        /// <summary>A man on a knee or flat whose place is further off than this gets up and goes to it; nearer, he stays where he is.</summary>
        public const double GetUpBeyond = 1.5;
        /// <summary>Ticks to get to his feet: from a knee (0.6 s), from flat (1.2 s).</summary>
        public const int RiseFromKnee = 12, RiseFromProne = 24;
        /// <summary>
        /// A man's speed in contact, m/s, and how much faster than the baseline's march a squad's anchor
        /// goes when its men are at it (2.2 m/s). It was a run: 4.0, and the anchor at 2.8 times its march.
        /// The owner, playtest 7, the first he saw of it: "gameplay seems to go too fast now ... walk run
        /// is too quick (almost half)". At double time, then, not at a sprint: the walk's clip (1.8 m/s)
        /// played a third fast, which is a hurried man and not a run in slow motion. Playtest 8, on 2.4:
        /// "all speeds seem too fast now: running, walking and even gunfights". 1.9: the walk's clip at its
        /// own pace, a man going briskly; the anchor at 1.75.
        /// </summary>
        public const double SpeedRush = 1.9, RushPaceRun = 1.3;
        /// <summary>
        /// On the march: the anchor's pace against the baseline's 1.35 m/s (1.08), and a man's own
        /// speed coming up to his place in the file (it was the baseline's 2.0). The same note: a
        /// squad was in the fight too soon after it came on.
        /// </summary>
        public const double MarchPace = 0.7, SpeedWalk = 1.25;
        /// <summary>
        /// Ticks to climb into a trench, and out of one (0.95 and 1.2 s): a quarter slower than
        /// Fieldcraft's own (the same note: "climb animations need to be slowed by a quarter"). Each man
        /// takes up to two ticks more or less (Gunnery.VaultTicks): playtest 8, "all climb simultaneously".
        /// </summary>
        public const int SlowVaultInTicks = 19, SlowVaultOutTicks = 24;
        /// <summary>Ticks each man waits after the one ahead of him before he gets up or sets off (Gunnery.Stagger).</summary>
        public const int StaggerTicks = 4;
        /// <summary>Inside ten metres a pinned man still fires this share of his chances, and aims this well at worst; and nobody throws smoke at an enemy nearer than SmokeBeyond.</summary>
        public const double CloseSteady = 0.6, SmokeBeyond = 12;
        /// <summary>A miss lands up to this far past the man, and this far to a side plus this much a metre of range.</summary>
        public const double MissOver = 4, MissWide = 0.25, MissWidePerMetre = 0.02;

        // --- ammunition (MatchOptions.Ammo) ---------------------------------------------

        /// <summary>How much likelier a long burst, close in, is to hit than a short one; and ticks a squad leaves between one man's grenade and the next's (3 s).</summary>
        public const double LongBurstHit = 1.4;
        public const int SquadThrowGap = 60;

        // --- tactics (MatchOptions.Tactics) -------------------------------------------

        /// <summary>
        /// How much further than its own distance a rifle, a machine gun or a submachine gun fires at an
        /// enemy its squad has in sight, and by how many metres at most. A squad saw the enemy at 28 m
        /// with rifles that reached 20: both sides lay and looked at each other, then got up and ran to
        /// 12 m without a shot.
        /// </summary>
        public const double LongFire = 1.5, LongMost = 8;
        /// <summary>A long shot's chance against the same shot at the weapon's own distance; what its near miss pins; how much slower a man fires them.</summary>
        public const double LongHit = 0.15, LongPin = 0.35, LongCooldown = 3.5;
        /// <summary>Ticks one half of a squad in contact moves for, while the other half fires (4 s); and how near his place a man already running finishes his run, in the open and when it is a place in cover.</summary>
        public const int BoundTicks = 80;
        public const double BoundFinish = 2.5, BoundFinishCover = 6;
        /// <summary>A squad going in rushes the last of it, each man for his enemy, from this far. Further off it comes on by bounds.</summary>
        public const double RushFrom = 10;
        /// <summary>Grenades a man carries; and a sapper or an engineer, whose trade they are.</summary>
        public const int TacticsGrenades = 1, TacticsGrenadesClose = 2;
        /// <summary>Ticks before a squad that has thrown throws again (15 s).</summary>
        public const int TacticsThrowGap = 300;
        /// <summary>
        /// A team that fights from a long way off and does not go in (a sniper, the mortar: a distance
        /// of this or more) gives ground when an enemy it knows of is this much nearer than that.
        /// </summary>
        public const double FarTeam = 26, KeepOff = 5;
        /// <summary>Where a sniper team fights from, under this rule: inside a rifle's long shot, outside its own distance.</summary>
        public const double SniperReach = 26;
        /// <summary>Ticks after his shot that a sniper is the man a machine gun, another sniper, or a rifleman with nobody nearer fires at (6 s).</summary>
        public const int SniperMarked = 120;
        /// <summary>How much more a near miss pins a sniper than another man.</summary>
        public const double SniperShaken = 2.5;

        // --- fortune (MatchOptions.Fortune) -------------------------------------------

        /// <summary>How far a man's aim, his nerve and his quickness lie either side of the ordinary man's.</summary>
        public const double AimSpread = 0.3, NerveSpread = 0.3, QuickSpread = 0.2;
        /// <summary>
        /// Luck in a long shot: one that would have missed finds its man after all, this often. It is
        /// what kills a sniper at a distance no rifle has any business hitting at.
        /// </summary>
        public const double LuckyHit = 0.006;
        /// <summary>How much longer or shorter than its own time a pause between shots, or a reload, may be.</summary>
        public const double PauseSpread = 0.35;

        // --- fire control (MatchOptions.FireControl) ----------------------------------

        /// <summary>How much less a man is worth firing at for each of the firer's squad already on him; and ticks a man stays on the man he last fired at (3 s).</summary>
        public const double SpreadFire = 1.0;
        /// <summary>
        /// Soldiering (MatchOptions.Soldiering): a man of a squad fighting and holding (or one pinned SnapPin or more,
        /// flat) takes a free place in cover within SnapCover metres of him and no more than SnapBack back, and leaves it
        /// when his place in the squad's line is SnapLeave metres from it.
        /// </summary>
        public const double SnapCover = 6, SnapBack = 3, SnapPin = PinDrop, SnapLeave = 3;
        /// <summary>
        /// Soldiering: a squad come to a river the enemy covers waits BankBack metres short of the water, BankWait at most,
        /// and throws its smoke onto the far bank as it goes in.
        /// </summary>
        public const double BankBack = 1.5;
        public const int BankWait = TickHz * 20;
        /// <summary>Mind (PLAN §12.77): a squad going over the river gives it up after CrossMost if it is still not across.</summary>
        public const int CrossMost = TickHz * 30;
        /// <summary>Mind (PLAN §12.77): going in together, its side's men within MindTogether of it along its lane are counted.</summary>
        public const double MindTogether = 12;

        // --- MatchOptions.Mind ------------------------------------------------------------------
        /// <summary>
        /// Mind: a squad weighs where it could be every MindEvery ticks (each squad in its own tick of them), and keeps
        /// where it is going MindKeep ticks unless it loses men; another place wins only by MindMargin over it.
        /// </summary>
        public const int MindEvery = TickHz / 2, MindKeep = TickHz * 4;
        public const double MindMargin = 1, MindMarginGoing = 4;
        /// <summary>
        /// Mind: come to its cover in a fight a squad holds it MindSteady ticks before it may go on; and in a fight ground
        /// is worth MindTakeUnder of itself with the enemy's heads up, the whole with half of them down.
        /// </summary>
        public const int MindSteady = TickHz * 6;
        public const double MindTakeUnder = 0.35;
        /// <summary>
        /// Mind: what it weighs. Cover from MindBack metres behind it to MindAhead ahead; on the march a point MindMarch on.
        /// Flat in the open a man is worth MindOpen of cover. A way there costs its length over MindMetres, more under the
        /// enemy's guns, MindWater more over a river. Another squad's anchor within MindRoom takes the room. A squad alone in
        /// a lane where the enemy is more than MindOdds its side's strength values ground at MindAlone of what it would.
        /// </summary>
        public const double MindBack = 30, MindAhead = 45, MindMarch = 20, MindOpen = 0.15, MindMetres = 12, MindWater = 3,
                            MindRoom = 5, MindAlone = 0.3, MindOdds = 2;
        /// <summary>
        /// Mind: what it can do from a place is worth MindUse when every man of it has an enemy within his weapon's
        /// distance; ten metres taken MindTake to a side taking ground; a place with room for only part of it costs
        /// MindCrowd for the part left out (those men take places in cover within MindSpill of it).
        /// </summary>
        public const double MindUse = 1, MindTake = 3, MindCrowd = 1.2, MindSpill = 8;
        /// <summary>Mind: each gun of the enemy's that reaches a place, less what its cover turns, costs MindSafe (more to a squad that has lost men or is pinned).</summary>
        public const double MindSafe = 2;
        /// <summary>Mind: cover is worth MindCover times what it turns whether anyone is firing or not; a squad within MindSnap of cover is at it.</summary>
        public const double MindCover = 2.5, MindSnap = 3;
        /// <summary>
        /// Mind: a squad that is not pinned and has not lost half its men does not take cover that would send any man of
        /// it more than MindBackMost back for his place (half a pace: a man a step past his place is not past it).
        /// </summary>
        public const double MindBackMost = 0.5;
        /// <summary>
        /// Mind (PLAN §12.75): where it is, for a squad taking ground that cannot fire from there, is worth MindIdle less
        /// (taken only when there is nowhere else); a squad taking ground counts the enemy's guns on a place it can fire
        /// from at 1 - MindReturn of them, as many as its own fire there would match; and holding in the open, a man within
        /// MindHere of his place in the file goes down where he is.
        /// </summary>
        public const double MindIdle = 100, MindReturn = 0.7, MindHere = 3;
        /// <summary>Mind: the cover it is going to, with the enemy now at it, costs MindEnemyAt.</summary>
        public const double MindEnemyAt = 3;
        /// <summary>
        /// Mind: how it goes. A dash all together within MindDash metres, or with the enemy it is dealing with MindDown
        /// beaten down; crawling, pinned, within MindCrawl. By halves, bounds of MindBound metres, a half there when every
        /// man of it is within MindThere of his place, and the other half goes after MindBoundMost ticks in any case.
        /// </summary>
        public const double MindDash = 8, MindDown = 0.6, MindCrawl = 5, MindBound = 14, MindThere = 1.0;
        public const int MindBoundMost = TickHz * 7;
        /// <summary>
        /// Mind: its men. In cover every other place MindSide to the side (men lying side by side); in the open a line
        /// abreast MindAbreast apart, rows of four MindRow behind each other, no further than MindWide from the lane's middle.
        /// </summary>
        public const double MindSide = 0.6, MindAbreast = 2.4, MindRow = 3, MindWide = 3.8;
        /// <summary>
        /// Formation (PLAN §12.105): on line, LineGap between men where the lane is wide enough, every other man LineStagger
        /// back; on the march the file opens to FormationFile. A man has one of his own in his line of fire when one is
        /// MaskNear to MaskFar ahead of him and within CheckFireWide across; and he does not fire past one within
        /// CheckFireWide of the shot's line.
        /// </summary>
        public const double LineGap = 2.0, LineStagger = 0.9, FormationFile = 2.4, MaskNear = 0.5, MaskFar = 10, CheckFireWide = 0.6;
        public const int MarkTicks = 100;
        /// <summary>How much likelier a man is to stay on his own man than to change; and a machine gun, which traverses, to move on from him.</summary>
        public const double HoldMark = 1.3, Traverse = 0.6;
        /// <summary>A man of the squad his own is dealing with, against one of another.</summary>
        public const double ThreatFirst = 1.5;
        /// <summary>A sniper's eye for a crew (a machine gun, a launcher, the mortar, another sniper); a machine gun's for each further head near the one it fires at.</summary>
        public const double SniperCrew = 3, GunGroup = 0.3;
        /// <summary>Below this chance a rifleman's round is covering fire, not an aimed shot; and how much slower he fires it while nobody of his is moving under it.</summary>
        public const double AimedFloor = 0.02, CoverFireSlow = 2.0;
        /// <summary>Ticks after fire last came near a man in which he does not begin to get over it (0.6 s): fire that is kept up keeps him down.</summary>
        public const int PinHold = 12;
        /// <summary>A squad goes in when this share of the enemy in front of it is down, or when it has him this many to one; never with less than this share of his number (going in already, half that).</summary>
        public const double AssaultDown = 0.66, AssaultSure = 3, AssaultFew = 1.0;
        /// <summary>Ticks before a squad whose assault was stopped goes in again, unless it has him three to one (20 s).</summary>
        public const int AssaultAgain = 400;

        // --- ballistics (MatchOptions.Ballistics) ----------------------------------------

        /// <summary>Metres between one round of a burst and the next where they come down: a burst is walked along its own line (the view draws them so too).</summary>
        public const double StitchStep = 0.6;
        /// <summary>Over this many metres before it comes down a round is at the height of a man, and a man within this far of its line may be hit by it.</summary>
        public const double StrayReach = 4.0, StrayWidth = 0.6;
        /// <summary>A stray round's chance against the chance the firer would have had firing at that man (shared among a burst's rounds).</summary>
        public const double StrayShare = 1.0;

        // --- a squad that keeps together (MatchOptions.Cohesion) ----------------------------

        /// <summary>Metres from a man to the man behind him in his file: on the move, and closed up at a halt in the open (it was 2.6 either way).</summary>
        public const double FileMarch = 1.7, FileClosed = 1.3;
        /// <summary>The squad's anchor goes no further ahead of its last man than the file's own length and this.</summary>
        public const double TailSlack = 3.0;
        /// <summary>Moving by halves, the men of this rank and behind are the second half.</summary>
        public const int LeadElement = 2;
        /// <summary>Further than this from his place, a man on his feet runs to it.</summary>
        public const double RejoinBeyond = 3.5;
        /// <summary>Ticks a squad that has gone to ground stays before it closes or goes in (8 s; it was 4), and one that is spent and has run before it runs again (5 s; 2).</summary>
        public const int SteadyFirefight = TickHz * 8, SteadyRegroup = TickHz * 5;
        /// <summary>Closing or going in, and not this many metres further on in this many ticks (3.5 s): it goes to ground.</summary>
        public const double StallMetres = 1.0;
        public const int StallTicks = 70;

        // --- a call-in on its way (MatchOptions.Inbound) -------------------------------------
        /// <summary>Ticks from the call to the first rounds: the guns 3.5 s, the jet 5 s, smoke 2.5 s, the medevac 8 s.</summary>
        public const int GunsWait = TickHz * 7 / 2, JetWait = TickHz * 5, SmokeWait = TickHz * 5 / 2, DustoffWait = TickHz * 8;
        /// <summary>
        /// MatchOptions.Shootdown: ticks before the medevac is in that it is low and slow enough to be fired at; how far
        /// off a rocket man may be; how many fire; how often one hits; the ticks from the hit until it strikes the
        /// ground; how hard its crash bursts (a shell's 0.30, the jet's bomb's 0.62); the ticks a man who fired is busy.
        /// </summary>
        public const int ShootdownAt = TickHz * 3, ShootdownMen = 2, CrashTicks = TickHz * 3, ShootdownReload = TickHz * 3;
        public const double ShootdownRange = 60, ShootdownChance = 0.3, CrashPower = 0.5;
        /// <summary>Airframe: the share of hits on a medevac that do not bring it down (it limps home), and the ticks it is seen going.</summary>
        public const double LimpChance = 0.5;
        public const int LimpTicks = TickHz * 5;
        /// <summary>
        /// MatchOptions.AirCav: ticks a lift is on its way; how near the LZ an enemy makes it hot (m); the most a lift holds
        /// off a hot LZ, all told; how far ahead of the LZ the lead man of a squad off a helicopter is (m).
        /// </summary>
        public const int LiftWait = TickHz * 6, LiftHoldMax = TickHz * 6;
        public const double HotLz = 18, LiftSpread = 2.0;

        /// <summary>Doctrine's Hug the Belt: within this of the enemy, his own guns' shells and bombs are less to be feared (metres).</summary>
        public const double HugBelt = 10;
        /// <summary>Ticks before the guns' rounds that their one ranging round lands.</summary>
        public const int RangingAhead = TickHz;
        /// <summary>
        /// The jet's bombs: how many it drops in its one pass, the ticks between one bursting and the next,
        /// the metres between them along its line, and the metres they fall to either side of it. (Without
        /// the rule the strike is four seconds of bursts scattered over its circle, ten of them on average.)
        /// </summary>
        public const int StickBombs = 8, StickGap = 2;
        public const double StickStep = 3.0, StickSpread = 1.2;

        // --- how a man carries himself (MatchOptions.Bearing) --------------------------------

        /// <summary>Ticks a man who has gone flat stays flat before he comes back onto a knee, where he does at all (3 s).</summary>
        public const int StayFlat = TickHz * 3;
        /// <summary>Ticks a man who has got down stays down before he gets up to go again (2 s), and ticks after a round last came near him before he does (1 s).</summary>
        public const int StayDown = TickHz * 2, RiseClear = TickHz;
        /// <summary>Ticks a man out of contact has been at rest before he takes a knee (2 s; in contact it is RestToKneel).</summary>
        public const int RestToKneelQuiet = TickHz * 2;
        /// <summary>
        /// Ticks of running a man's getting up is for (1.5 s: three metres at the double): he does not get up with
        /// less of his half's turn left than it takes him to be on his feet and that; and once he is on them he has
        /// that long, though the turn ends under him.
        /// </summary>
        public const int BoundWorth = 30;
        /// <summary>Ticks a man on his feet waits for a man of his own who bars his way before he gets down where he is (0.4 s).</summary>
        public const int BalkTicks = 8;
        /// <summary>How fast a man gathers pace and how fast he slows, m/s a second; and the least he goes at while he is going, m/s.</summary>
        public const double Gather = 3.2, Ease = 4.0, PaceLeast = 0.5;

        // --- a post up high (MatchOptions.Vantage) -----------------------------------------

        /// <summary>Ticks a man takes up a post's ladder (8 s), and between one man starting up it and the next (3 s).</summary>
        public const int ClimbTicks = TickHz * 8, LadderGap = TickHz * 3;
        /// <summary>Within this of the ladder's foot a man is at it; and metres between men on the platform.</summary>
        public const double PostArrive = 0.35, PostSpacing = 1.0;
        /// <summary>Metres between the men waiting their turn at the ladder.</summary>
        public const double PostQueue = 0.9;
        /// <summary>From up there a rifle reaches this many times as far (an M16, 52 m) and a machine gun this many (an M60, 61 m); a sniper's rifle, the whole map.</summary>
        public const double PostReach = 2.6, PostGunReach = 2.05, PostSniperReach = 95;
        /// <summary>And hits this many times as often: a rifle, a machine gun (rested on the bags, firing down a lane), a sniper's rifle (no oftener: what he gains is the map).</summary>
        public const double PostHit = 1.25, PostGunHit = 1.4, PostSniperHit = 1.0;
        /// <summary>What is left of a sniper's accuracy at the far end of the map from up there, of what is left of it at his rifle's own distance on the ground.</summary>
        public const double PostSniperFar = 0.6;
        /// <summary>What cover is worth against a man firing down into it, of what it is worth from the ground.</summary>
        public const double PostOverCover = 0.6;
        /// <summary>What the bags round the platform are worth to the man behind them: less than a sandbag wall on the ground (0.5 to 0.6), he is against the sky.</summary>
        public const double PostCover = 0.35;
        /// <summary>Metres a rocket or a launcher's grenade is fired at a post from: it is a big thing that does not move (at a man on the ground, 24).</summary>
        public const double PostRocketReach = 60;
        /// <summary>Metres a man up there sees a man on the ground from, whatever he is behind, and is seen from himself.</summary>
        public const double PostSight = 60;
        /// <summary>A sniper's chance at a man up on a post from beyond his rifle's own distance, of what it is inside it (any other long shot: 0.15).</summary>
        public const double PostDuelHit = 0.55;
        /// <summary>What a man up on a post is worth to a sniper on the ground, against any other man he could fire at.</summary>
        public const double PostWorth = 3;
        /// <summary>A burst reaches a man within this many metres of its own height: one on the ground does not reach the platform, nor one up there the ground.</summary>
        public const double PostBlastHigh = 2.5;

        // --- the commander (MatchOptions.Commander) -------------------------------------

        /// <summary>Ticks between a side's thoughts (2 s; the two sides think a second apart).</summary>
        public const int CommandEvery = 40;
        /// <summary>How often it raises the next squad on its list instead of the one the lane wants.</summary>
        public const double CommandWhim = 0.25;
        /// <summary>This many of the enemy in cover and staying there is an enemy dug in; riflemen this many with no machine gun want one.</summary>
        public const int DugInMen = 3, GunForMen = 4;
        /// <summary>With fewer of its own men alive than this it buys men before any call-in, unless it has the points for both.</summary>
        public const int MenFirst = 6;
        /// <summary>It holds the positions it is in where the enemy has this many more men in the lane than it has, until he has no more than this many more.</summary>
        public const int HoldWhenShort = 3, HoldUntilShort = 1;
        /// <summary>Ticks a squad has sat in a position with nobody known ahead before it is sent on (5 s), and how far ahead "nobody" has to hold, metres.</summary>
        public const int GoAfter = 100;
        public const double GoClear = 30;
        /// <summary>
        /// An air strike: this many of the enemy within this far of one of them, none of its own within this far. With
        /// MatchOptions.Strike (Strike.Worth): along the lane, as its bombs and its fire run (the radius is along it, the
        /// clearance too); this many, or StrikeMenAt with a bridge or a watchtower on its line; and it saves its points
        /// for one while StrikeProspect are on a line.
        /// </summary>
        public const int StrikeMen = 5, StrikeMenAt = 3, StrikeProspect = 3;
        public const double StrikeRadius = 9, StrikeClear = 15;

        // --- the air strike, bombs and napalm (MatchOptions.Strike) ----------------------------

        /// <summary>What the air strike costs and how long it waits after, with the rule (40 and 45 s without).</summary>
        // (100 on 2026-10-17; 80 the next day, the owner: "make napalm available to buy at 80 points, same as airstrike".)
        public const int StrikeCost = 80, StrikeCooldown = TickHz * 90;
        /// <summary>
        /// A bomb: a man within BombKill metres of it is killed, in cover or not; out to BombReach he is put flat and killed
        /// at BombLethal times how near (BombCover of that in cover); a watchtower within BombTower of it falls, and a bridge
        /// it lands on or within BombBridge of; a position within BombWreck of it is wrecked.
        /// </summary>
        public const double BombKill = 6, BombReach = 12, BombLethal = 0.6, BombCover = 0.5, BombTower = 8, BombBridge = 6, BombWreck = 5;
        /// <summary>
        /// The napalm: lit NapalmDelay ticks after the last bomb, burning NapalmTicks, NapalmHalf metres either way along the
        /// lane from the strike's aim and NapalmWide across it; a man in it is killed at NapalmKill a tick (in a second,
        /// nineteen in twenty); a man higher than NapalmHigh (on a tower's platform) is above it; men hold NapalmShort
        /// metres short of it.
        /// </summary>
        public const int NapalmDelay = TickHz * 3 / 2, NapalmTicks = TickHz * 10;
        public const double NapalmHalf = 14, NapalmWide = 7, NapalmKill = 0.14, NapalmHigh = 3, NapalmShort = 2;
        /// <summary>
        /// NAPALM, on the forest: it costs ForestCost and waits as the air strike does (the owner, 2026-10-18: "make napalm
        /// available to buy at 80 points, same as airstrike"; it had been a last resort, 60 points, once a match). The
        /// computer counts itself losing (and so plays it on fewer) with its will under LastResortWill, or under
        /// LastResortHeld with the enemy ahead in every lane by LastResortAhead of the field. It burns ForestRun metres of the forest along the lanes, the
        /// whole of its depth, for ForestTicks, killing ForestKill a tick of the men in it (they run from it: some get out); the
        /// ground it burned hides nobody after: a man on it is seen from BurntSeen times as far. The computer plays it on
        /// ForestMen of the enemy it knows are in the forest within the run when it is losing, ForestMenAnyway when not.
        /// </summary>
        public const int ForestCost = 80, ForestTicks = TickHz * 25, ForestMen = 3, ForestMenAnyway = 6;
        public const double LastResortWill = 0.35, LastResortHeld = 0.7, LastResortAhead = 0.3, ForestRun = 30, ForestKill = 0.03, BurntSeen = 1.6;
        /// <summary>Artillery: this many, staying where they are, within this far of one of them; none of its own within this far.</summary>
        public const int BarrageMen = 7;
        public const double BarrageRadius = 13, BarrageClear = 21;
        /// <summary>A medevac: its will below this, and this many of its men down.</summary>
        public const double MedevacBelow = 0.5;
        public const int MedevacMen = 4;
        /// <summary>A tunnel: to a lane where it is this many men short, this far behind the position it comes up at.</summary>
        public const int TunnelWhenShort = 2;
        public const double TunnelBehind = 6;
        /// <summary>Traps: this many laid at once at most; this far in front of the squad they are for; no two nearer than this.</summary>
        public const int TrapsLaid = 3;
        public const double TrapAhead = 9, TrapApart = 7;
        /// <summary>Ticks between one trap and the next (25 s): a commander has a company to run.</summary>
        public const int TrapEvery = 500;
        /// <summary>A support team (a gun, a marksman, something that bursts) for every this many riflemen in the lane, no more.</summary>
        public const int RiflesToSupport = 4;

        public const double VetPerSecond = 0.010;
        public const double VetCap = 1.0;

        /// <summary>At full veterancy, pin builds this fraction as fast.</summary>
        public const double VetPinResist = 0.45;

        // --- called-in effects (§7's deck) ------------------------------------

        /// <summary>Ticks between salvos inside a barrage. 1.2 s.</summary>
        public const int SalvoEvery = 24;

        public const double ShellRadius = 9;
        public const double ShellPin = 0.85;
        public const double TrapPin = 0.7;

        // --- match length -----------------------------------------------------
        // §8 makes morale the clock, so a longer match is one where will lasts
        // longer, not one padded with a timer. Calibrated against the mirror
        // matchup, which averaged 204 s at 1.0.

        public const double LengthSkirmish = 1.55;  // ~2 min
        public const double LengthStandard = 1.0;   // ~3.5 min
        public const double LengthLong = 0.40;     // ~8 min

        // --- Flank (MatchOptions.Flank): cover faces the enemy -----------------------------------------
        /// <summary>A round from within this cosine of where a man in cover faces (sixty degrees) has all of his position against it.</summary>
        public const double FlankFront = 0.5;
        /// <summary>From beyond this cosine (behind him) only what the kind gives all round.</summary>
        public const double FlankRear = -0.3;
        /// <summary>What each kind of position keeps of its worth against a round from behind: a bowl, a roof, a parados, two returns, a heap.</summary>
        public const double FlankCrater = 0.7, FlankBunker = 0.5, FlankTrench = 0.4, FlankSandbag = 0.3, FlankBerm = 0.15;
        /// <summary>A round from the flank at a man in cover finds him this much more often (Warfare 1944's flank attack, +10%).</summary>
        public const double FlankHit = 0.10;
        /// <summary>A man killed from the flank costs his side this many times a casualty's morale.</summary>
        public const double FlankMorale = 1.5;
        /// <summary>Pin on each man of the squad of a man killed from the flank: taken in enfilade.</summary>
        public const double FlankPin = 0.25;
        /// <summary>Ticks between a squad's Flanked events (four seconds).</summary>
        public const int FlankEvery = TickHz * 4;
        /// <summary>A lane is turned when an enemy in the next lane is this far behind the last man of the side in it.</summary>
        public const double OutflankBy = 3;
        /// <summary>What a position is worth to a man in a turned lane.</summary>
        public const double OutflankCover = 0.75;
        /// <summary>The heart a side loses when one of its lanes is turned (a casualty's is 0.028), and the ticks before the same lane can cost it again.</summary>
        public const double OutflankMorale = 0.05;
        public const int OutflankRearm = TickHz * 20;
        /// <summary>Ticks between looks at whether a lane is turned (half a second).</summary>
        public const int OutflankEvery = TickHz / 2;

        // --- Shock (MatchOptions.Shock): the men a squad cannot spare ----------------------------------
        /// <summary>A squad leader's death costs his side this many times a man's morale; a VC cadre's, the second.</summary>
        public const double LeaderMorale = 1.5, CadreMorale = 1.5;
        /// <summary>Pin on each man of a squad whose leader is killed: heads down until somebody takes charge.</summary>
        public const double LeaderPin = 0.2;
        /// <summary>With the radio man killed, his side's call-ins take this many times as long, for this many ticks (twenty seconds).</summary>
        public const double NetDownWait = 1.6;
        public const int NetDownTicks = TickHz * 20;

        // --- Spread (MatchOptions.Spread, Sim.Spread) ---------------------------------------------------------------
        /// <summary>
        /// A man with no place in a trench, whose place to be is in it or within SpreadEnd of either end (m), goes on its lip
        /// instead: SpreadBank to one side of its line (outside the hole's 0.9), level with one of its places; not where a
        /// man of his side is or is going, as much room as a man lying takes: SpreadLong along the lane, SpreadWide across.
        /// </summary>
        public const double SpreadEnd = 2.0, SpreadBank = 1.6, SpreadLong = 1.9, SpreadWide = 0.8;
        /// <summary>
        /// Spread: on the side of a trench its parapet stands (-z), its lip is SpreadParapet out, clear of the parapet. No lip
        /// is within SpreadWallRoom (a man's room) of a position's wall: a trench's parapet ParapetBehind behind its line,
        /// ParapetHalf half as deep; a sandbag wall's or a bunker's WallBehind behind it, or WallBehindLane behind its lane's
        /// middle if that is further, WallHalf half as deep (a landing zone's mound, the deepest of what stands there). Where
        /// the view stands them: CoverView.Build and Grown, ArmyView.WallRoom (PLAN §12.104).
        /// </summary>
        public const double SpreadParapet = 2.0, SpreadWallRoom = 0.6, ParapetBehind = 1.05, ParapetHalf = 0.3,
                            WallBehind = 1.3, WallBehindLane = 2.75, WallHalf = 1.0;

        // --- Settle (MatchOptions.Settle, PLAN §12.201) ------------------------------------------------------------
        /// <summary>
        /// A squad that is near its cover, or in contact with the enemy, is so until it is this many metres further off again: the
        /// one keeps its men's places from being dealt and taken back by turns, the other the way it goes.
        /// </summary>
        public const double SettleNear = 2, SettleContact = 3, SettleFar = 1.5;
        /// <summary>
        /// A file going past a trench its own side is in goes beside it from SettlePast metres before it to as much after, and
        /// over to that side in the SettlePast metres before that.
        /// </summary>
        public const double SettlePast = 2;
        /// <summary>Metres clear of the river's edge a man stops.</summary>
        public const double SettleBank = 0.8;
        /// <summary>By halves, a half's turn is this long at the least: both held down, they had it by turns, tick about.</summary>
        public const int SettleTurn = TickHz;
        /// <summary>Nobody stops within SettleRoom of a man of his own side; asked of a man SettleShift or less from where he is to stop.</summary>
        public const double SettleRoom = 0.65, SettleShift = 2.5;
        /// <summary>Barred by men of his own side SettleJam ticks in all, a man squeezes past them for SettleSqueeze.</summary>
        public const int SettleJam = TickHz, SettleSqueeze = TickHz * 2;

        // --- Nook (MatchOptions.Nook, PLAN §12.202) ----------------------------------------------------------------
        /// <summary>
        /// A man who is to stop in the open takes a free place in cover within NookNear metres of where he is to stop, and up or
        /// down the lane NookAlong less than that; and goes the last NookNear + NookKeep to it bent double. While his half stays,
        /// or pinned in the open, it is within NookStay of where he is. On his feet and on his way, he does not turn back more
        /// than NookTurn for one.
        /// </summary>
        public const double NookNear = 3.5, NookStay = 2.5, NookAlong = 1, NookTurn = 1.2, NookKeep = 1.5;
        /// <summary>A squad that holds in the open holds until where it means to be is this far off (SettleFar without the rule).</summary>
        public const double NookFar = 3;
        /// <summary>A man who is down does not get up to go while he is pinned more than this.</summary>
        public const double NookRise = 0.12;
        /// <summary>Nor with less of his half's turn left than it takes him to be on his feet and this many ticks more.</summary>
        public const int NookWorth = 15;

        // --- Scatter (MatchOptions.Scatter, PLAN §12.203) --------------------------------------------------------------
        /// <summary>Ticks after a man pulls the pin that the grenade leaves his hand, and that it lands (as the view has it, Ordnance).</summary>
        public const int ScatterThrown = 9, ScatterLands = 29;
        /// <summary>
        /// Ticks after it that a man facing the thrower has seen it coming, and that one who is not has heard it land; and he is down
        /// this many before it bursts.
        /// </summary>
        public const int ScatterSees = ScatterThrown + 7, ScatterHears = ScatterLands + 5, ScatterFlat = 5;
        /// <summary>
        /// How fast he gets away from it over the ground, and bent double along his cover (m/s); how much further from it that has
        /// to put him to be worth his while; and within how many metres of it he goes at all, and leaves cover that is not dug.
        /// </summary>
        public const double ScatterPace = 2.6, ScatterLow = 1.9, ScatterWorth = 0.4, ScatterNear = 3.5, ScatterOut = 2;

        // --- Skirt (MatchOptions.Skirt, PLAN §12.204) ------------------------------------------------------------------
        /// <summary>
        /// A man goes round a carrier SkirtRoom metres off its hull, when the straight way comes within SkirtClear of it; and a place
        /// within SkirtClear of one that is standing is nobody's.
        /// </summary>
        public const double SkirtRoom = 0.4, SkirtClear = 0.25;
        /// <summary>It is standing when it has been this many ticks within SkirtDrift metres of where it stopped.</summary>
        public const int SkirtStands = TickHz;
        public const double SkirtDrift = 0.6;
        /// <summary>A man who has stepped out for SkirtTread ticks and is still within SkirtTreadIn metres of where he was gets nowhere.</summary>
        public const int SkirtTread = TickHz * 2;
        public const double SkirtTreadIn = 0.3;

        // --- Across (MatchOptions.Across, PLAN §12.205) ----------------------------------------------------------------
        /// <summary>A man in the next lane is fired at before one in his own who is worth this many times less (FireControl.Worth).</summary>
        public const double AcrossWorth = 3;

        // --- Pointman (MatchOptions.Pointman, PLAN §12.206) ------------------------------------------------------------
        /// <summary>How far short of a trap's edge the walked man sees it, in metres: going slowly, and at a walk. At a run he does not.</summary>
        public const double PointSlow = 4, PointWalk = 1.5;

        // --- Stones (MatchOptions.Stones, PLAN §12.207) ----------------------------------------------------------------
        /// <summary>
        /// A stone: thrown StoneReach metres at the most, StoneFlies ticks on its way (as a grenade is), the next StoneGap ticks
        /// after it, and his rifle down for StoneBusy. It is heard from StoneHeard metres, less over a bank and with fire close
        /// by (NoiseBank, NoiseMasked), and draws a squad by StoneNear at its feet, down to StoneFar at the end of that. All of it
        /// looks round for StoneTurn; the man who goes to see is there StoneLook, half of that looking past it. The same squad is
        /// fooled once in StoneWise ticks.
        /// </summary>
        public const double StoneReach = 25, StoneHeard = 16, StoneNear = 0.8, StoneFar = 0.45;
        public const int StoneFlies = ScatterLands, StoneGap = TickHz * 3, StoneBusy = TickHz, StoneWise = TickHz * 20, StoneTurn = TickHz * 4, StoneLook = TickHz * 4;

        // --- Armour (MatchOptions.Armour, Sim.Armour) ---------------------------------------------------------------
        /// <summary>The M113 card: its price and the wait after it (a carrier is worth a squad and a half).</summary>
        public const int VehicleCost = 48, VehicleCooldown = TickHz * 75;
        /// <summary>Its pace (m/s), at its squad's anchor this many metres ahead; and how near it is heard if not seen (m).</summary>
        public const double VehicleSpeed = 1.6, VehicleAhead = 0, VehicleHeard = 18;
        /// <summary>
        /// What the hull takes off a round at a man behind it, and the gun's shield at its gunner (each before a round's
        /// pierce); how near behind it a man is sheltered (m, along the lane and across it).
        /// </summary>
        public const double Hull = 0.8, GunShield = 0.55, HullBehind = 3.0;
        /// <summary>
        /// A burst's power at point blank against a carrier (1 is the whole of it), falling to nothing at ArmourHitRadius:
        /// two rockets close or one charge and a rocket burn it; a mortar bomb or a shell takes a little.
        /// </summary>
        public const double ArmourRocket = 0.55, ArmourSatchel = 0.8, ArmourMortar = 0.12, ArmourShell = 0.2, ArmourHitRadius = 3.0;
        /// <summary>Stopped at this strength; the gunner's chance of dying when it burns.</summary>
        public const double VehicleDisabledAt = 0.5, VehicleCrewKill = 0.5;
        /// <summary>The hull's half length and half width (m); a rocket's scatter at it, of what it is at men.</summary>
        public const double HullHalfLength = 2.4, HullHalfWidth = 1.35, RocketAtHull = 0.5;
        /// <summary>
        /// MatchOptions.Hulls (PLAN §12.111): a rocket man's reach at a carrier, against his reach at a man. Measured on the
        /// firebase with Eyes and Overwatch, the nearest rocket man to a carrier was 37 m off at the median and never within
        /// his 24: carriers stood behind their line with nothing to answer them.
        /// </summary>
        public const double HullReach = 1.6;
        /// <summary>How near the carrier a man of its squad has to be to take its gun, and how long climbing up takes him.</summary>
        public const double GunRelief = 8.0;
        public const int GunReliefTicks = TickHz * 2;

        // --- hearing, flanks, lanes (MatchOptions.Hearing, Refuse, Crossing; PLAN §12.200) ----------------
        /// <summary>
        /// The man by himself: further than AloneFrom metres from every man of his squad, until he is within AloneUntil of one.
        /// A squad that has found him has him for LoneKeep ticks after it last saw him (3 s), and shoots blind at where that was
        /// for LoneMemory (8 s) while he is within LoneStray metres of it; the squads within LoneWord of it look for him there.
        /// </summary>
        public const double AloneFrom = 8, AloneUntil = 6, LoneStray = 5, LoneWord = 22;
        public const int LoneKeep = 60, LoneMemory = 160;
        /// <summary>
        /// What a man sees of his sight away from his front: all of it within 53 degrees (the cosine ConeFront), ConeSide of it
        /// square to his side, ConeBack from 127 degrees round; up on a post, never less than ConePost.
        /// </summary>
        public const double ConeFront = 0.6, ConeSide = 0.35, ConeBack = 0.08, ConePost = 0.6;
        /// <summary>
        /// Noticing a man by himself: the ticks it takes one who sees him to be sure of him, under his nose (0.3 s) and at the end
        /// of what he sees of him (2 s); of one who keeps still, NoticeStill of that a tick, and flat as well, from NoticeFlat of
        /// the distance.
        /// </summary>
        public const double NoticeNear = 6, NoticeFar = 40, NoticeStill = 0.5, NoticeFlat = 0.6;
        /// <summary>
        /// How sure a squad is that somebody is there, 0 to 1: at WaryAt a man looks, at WaryMore half of it with no fight on its
        /// hands; what it hears takes it to HeedHeard and no further (he has to be seen to be found), another squad's word to
        /// HeedWord; with nothing more it fades by HeedFade a second. In a fight only what is within WaryInFight metres turns a head.
        /// </summary>
        public const double WaryAt = 0.35, WaryMore = 0.65, HeedHeard = 0.85, HeedWord = 0.6, HeedFade = 0.2, WaryInFight = 15;
        /// <summary>
        /// How far a man is heard, in metres: crawling, bent double, walking with his rifle up, walking, running; climbing,
        /// changing a magazine, wading. Of that, NoiseBank over a bank at least NoiseBankHigh tall, NoiseWall over a terrace's
        /// wall, NoiseMasked with fire close by.
        /// </summary>
        public const double NoiseCrawl = 2, NoiseCrouch = 3, NoiseStalk = 6, NoiseWalk = 10, NoiseRun = 18, NoiseClimb = 8, NoiseReload = 5, NoiseWater = 9;
        public const double NoiseBank = 0.75, NoiseBankHigh = 0.3, NoiseWall = 0.6, NoiseMasked = 0.5;
        /// <summary>How much surer a second of it makes a squad: at its feet, and as far off as it is heard.</summary>
        public const double HearNear = 1.0, HearFar = 0.4;
        /// <summary>A shot within DrownWithin metres of a squad drowns a step for DrownTicks, a blast within BlastDrown for BlastDrownTicks.</summary>
        public const double DrownWithin = 14, BlastDrown = 30;
        public const int DrownTicks = 15, BlastDrownTicks = 30;
        /// <summary>
        /// A shot by an enemy it does not know of makes a squad surer by ShotHeed within ShotNear metres, down to ShotHeedFar at
        /// ShotFar, and by ShotAtUs more if it is the one shot at; a blast within BlastHeard draws its eyes. A man of it falling
        /// within FallSeen metres of one looking that way: by FallHeed.
        /// </summary>
        public const double ShotNear = 20, ShotFar = 45, ShotHeed = 0.5, ShotHeedFar = 0.25, ShotAtUs = 0.5, BlastHeard = 25, FallSeen = 12, FallHeed = 0.6;
        /// <summary>Ticks a man set to look at something goes on looking; and faces the man he last fired at. Its last man looks round for GlanceTicks in GlanceEvery.</summary>
        public const int LookOn = 10, FaceMark = 60, ScanTurn = 2, GlanceEvery = TickHz * 15, GlanceTicks = TickHz * 3 / 2;
        /// <summary>On the march, as sure as ListenAt, it stops for ListenTicks to listen, and not again for ListenAgain.</summary>
        public const double ListenAt = 0.5;
        public const int ListenTicks = TickHz * 2, ListenAgain = TickHz * 10;
        /// <summary>
        /// Going to see: as sure as SendAt of a man by himself, with no fight on its hands and SendLeast men or more, a squad
        /// sends one SendWait after (two to where it has lost him, or after one who did not come back), SendLeash metres from
        /// where it stands at the most. There, within SendNear of it, he looks about him for SendLook ticks and goes back, after
        /// SendMost in any case; the next no sooner than SendEvery after. One who is killed out of its sight is missed after
        /// SendMissed. The second of two goes SendApart metres to one side of the first.
        /// </summary>
        public const double SendAt = 0.5, SendLeash = 14, SendNear = 1.5, SendApart = 2.5;
        public const int SendLeast = 3, SendWait = TickHz * 3 / 2, SendLook = TickHz * 5 / 2, SendMost = TickHz * 14, SendEvery = TickHz * 8, SendMissed = TickHz * 4;
        /// <summary>A tick's turn: nine degrees, or five lying flat (their cosines and sines, written out). A man fires at what is within 37 degrees of his front (BearCos).</summary>
        public const double TurnCos = 0.98768834059513777, TurnSin = 0.15643446504023087, TurnFlatCos = 0.99619469809174555, TurnFlatSin = 0.087155742747658166, BearCos = 0.8;
        /// <summary>
        /// Taken unawares (shot at from where he was not looking by a man his squad did not know of): hit AmbushHit as often, his
        /// cover worth AmbushCover against the player's aimed round, and his squad within AmbushWithin metres pinned by
        /// AmbushPin, once a squad in AmbushEvery ticks.
        /// </summary>
        public const double AmbushHit = 1.3, AmbushCover = 0.5, AmbushPin = 0.3, AmbushWithin = 8;
        public const int AmbushEvery = TickHz * 10;
        /// <summary>
        /// Refuse: an enemy on a squad's flank is answered within RefuseWithin metres if he is by himself, RefuseFiredWithin if he
        /// has fired at it in the last RefuseFired ticks, RefuseBehind if he is behind it in its lane; for RefuseHold ticks after
        /// he was last there. Looked for every RefuseEvery ticks. A man turned RefuseSettle ticks has RefuseCover of his cover on
        /// that side. Who turns: the nearest to him, a man who is pinned or could not see him taken for RefuseIdle metres further,
        /// the one he is firing at for RefuseShotAt nearer.
        /// </summary>
        public const double RefuseWithin = 35, RefuseFiredWithin = 45, RefuseBehind = 25, RefuseCover = 0.75, RefuseIdle = 20, RefuseShotAt = 10;
        public const int RefuseFired = TickHz * 4, RefuseHold = TickHz * 8, RefuseEvery = 4, RefuseSettle = TickHz * 2;
        /// <summary>Crossing: the walked man is in another lane once he is LaneNearer metres nearer it than the last; the foot of a stair is StairFoot from its wall.</summary>
        public const double LaneNearer = 3, StairFoot = 0.9;
        /// <summary>"On me": a man of the squad further than OnMeLag metres from his place goes OnMePace of the pace of the man it keeps with.</summary>
        public const double OnMeLag = 2.5, OnMePace = 1.1;
    }

    /// <summary>
    /// Per-kind cover characteristics. The kind decides these; they are not
    /// rolled independently of it.
    /// </summary>
    public static class CoverSpec
    {
        public static (double qLo, double qHi, double metresPerMan) For(CoverKind k) => k switch
        {
            CoverKind.Trench  => (0.58, 0.74, 1.8),
            CoverKind.Sandbag => (0.48, 0.64, 2.1),
            CoverKind.Bunker  => (0.70, 0.82, 3.4),
            CoverKind.Crater  => (0.34, 0.52, 2.6),
            _                 => (0.25, 0.44, 2.4),
        };
    }
}
