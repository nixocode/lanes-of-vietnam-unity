using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    // Everything here is plain data. The simulation owns no engine objects, no
    // time source and no global randomness: it advances by whole ticks and
    // takes its randomness from a seeded Rng, so a match is a pure function of
    // (seed, plan, orders) and runs headless in milliseconds.
    //
    // Positions and every quantity derived from them are double, not float.
    // The TypeScript original computes in double, and the balance numbers in
    // Tune were measured there over 48 seeds; they carry across only if a
    // seed plays out as the same match, which float arithmetic cannot do —
    // it rounds every position differently and the two diverge within a few
    // ticks. The view converts to float at the boundary.

    public enum Side { Us = 0, Vc = 1 }

    public enum Posture { Standing, Crouched, Prone }

    /// <summary>
    /// How the player's walked man holds his rifle (MatchOptions.Possess): from the hip, down its sights, or in a sniper's
    /// scope at its lower power or its higher.
    /// </summary>
    public enum Sight { Hip, Sights, Scope, ScopeHigh }

    /// <summary>What a squad is doing. The player picks from the same four.</summary>
    public enum Order { Advance, Hold, Bound, Fallback }

    /// <summary>
    /// Where the match is in its arc: brief §8's "authored opening and a real
    /// ending in both directions".
    ///
    /// The opening is the infiltration — the VC move up through the grass
    /// concealed and holding fire, the Americans sit in position — and the
    /// match proper starts the moment one side finds the other. Every
    /// mechanic in it is one the fight already uses, so it is a beat rather
    /// than a mode with its own rules to get wrong (§9 finding 4).
    /// </summary>
    public enum Phase { Opening, Fight, Over }

    /// <summary>
    /// §5's vocabulary of the ground, in the order a man would rather have it.
    ///
    /// The kind decides quality and capacity — it is not rolled beside them.
    /// Rolled independently, a berm could shelter a squad better than a
    /// trench.
    /// </summary>
    public enum CoverKind { Trench, Sandbag, Bunker, Crater, Berm }

    /// <summary>
    /// The standing order on a position, per side (MatchOptions.Fieldcraft):
    /// the lever over each trench in Warfare 1944. Auto leaves it to the plan,
    /// which is where every position starts and where a plan-driven side
    /// leaves it; Hold keeps the men who reach it in it; Go sends them out of
    /// it and lets the next squad pass through.
    /// </summary>
    public enum Lever { Auto, Hold, Go }

    /// <summary>
    /// The one thing a squad is doing (MatchOptions.Senses), decided from what
    /// it has spotted and held for a minimum time: on the march; going to
    /// ground at first contact; in a firefight from where it lies; closing to
    /// its weapons' distance; going in; pulling back to the strongpoint
    /// behind; holding there, spent.
    /// </summary>
    public enum SquadTask { March, Contact, Firefight, Close, Assault, Withdraw, Regroup }

    /// <summary>A called-in effect: a circle on the map with a clock on it.</summary>
    public enum AreaKind { Barrage, Smoke, Trap,
        /// <summary>MatchOptions.Inbound: a medevac on its way; when it is in, it steadies the line and is gone.</summary>
        Relief,
        /// <summary>MatchOptions.Strike: the air strike's napalm, along its stick's line: Radius metres either way along the lane, lit when Next reaches 0.</summary>
        Napalm,
        /// <summary>
        /// MatchOptions.Strike: the Americans' napalm on the forest: Radius metres either way along the lanes of
        /// X, across the whole of the forest it is in; it burns for its Ticks once it is in.
        /// </summary>
        Firestorm }

    /// <summary>Why a man did not take a step in a tick (<see cref="Man.Idle"/>).</summary>
    public enum Idle : byte
    {
        /// <summary>He stepped.</summary>
        No,
        /// <summary>Kept down by fire.</summary>
        Pinned,
        /// <summary>Climbing into a trench or out of one.</summary>
        Climbing,
        /// <summary>Getting to his feet; or down, and a man who is down stays where he is.</summary>
        Rising, Down,
        /// <summary>At his place, or near enough to it.</summary>
        AtPlace,
        /// <summary>His place is a few paces behind him: he waits for his file to come up.</summary>
        FileWait,
        /// <summary>The other half of his squad is moving, and he is covering it.</summary>
        OtherHalf,
        /// <summary>Waiting his turn to set off behind the man ahead.</summary>
        HisTurn,
        /// <summary>A man of his own side is in his way and there is no way round him.</summary>
        Blocked,
        /// <summary>Bearing: he has only just got down; rounds are landing by him; there is too little of his half's turn left to get up for.</summary>
        JustDown, UnderFire, TurnEnding,
    }

    public sealed class Man
    {
        public int Id;
        public int Squad;
        public Side Side;
        public double X;
        public double Z;
        public bool Alive = true;

        /// <summary>
        /// Suppression, 0..1. Incoming fire builds it; it decays. Past
        /// <see cref="Tune.PinDrop"/> a man drops and stops advancing, past
        /// <see cref="Tune.PinStop"/> he mostly stops shooting.
        ///
        /// §8 calls this the core mechanic and it is deliberately the only
        /// thing in the simulation with no hit points behind it. A man is
        /// alive or dead; everything between is whether he can act.
        /// </summary>
        public double Pin;

        /// <summary>
        /// Simulation state, not animation state: it changes hit chance,
        /// movement speed and how fast pin decays.
        /// </summary>
        public Posture Posture = Posture.Standing;

        /// <summary>Ticks until this man may fire again.</summary>
        public int Cooldown;

        /// <summary>
        /// Recent X, for the "is moving" test.
        ///
        /// Moving means measured progress over a window, not motion this tick
        /// (§9 finding 2). The 2D game's flag was true on any sub-pixel
        /// jitter, which bypassed every stance lock it had.
        /// </summary>
        public readonly List<double> Trail = new List<double>(Tune.MoveWindow + 1);

        /// <summary>Index into <see cref="SimState.Cover"/>, or -1.</summary>
        public int Cover = -1;

        /// <summary>Ticks in the current posture. §9 finding 3: dwell.</summary>
        public int Dwell;

        /// <summary>
        /// Tick this man was killed, or -1. The dead stay in the list; the
        /// renderer needs <i>when</i> to play a fall rather than a vanishing.
        /// </summary>
        public int DiedAt = -1;

        /// <summary>
        /// Whether the other side knows he is there. Firing sets it, and so
        /// does being found at close range. Concealment is most of what the VC
        /// buy with their opening.
        /// </summary>
        public bool Seen;

        /// <summary>0..1. Veterancy makes a man steadier, never stronger.</summary>
        public double Veterancy;

        /// <summary>Grenades left (MatchOptions.Frag). Two, as a rifleman carried.</summary>
        public int Grenades = Tune.GrenadesCarried;

        /// <summary>Ticks until he may throw again (MatchOptions.Frag).</summary>
        public int FragCooldown;

        // --- MatchOptions.Fieldcraft ---------------------------------------------
        /// <summary>His place in the squad's file, 0 the lead man. Closes up when a man ahead falls.</summary>
        public int Rank;
        /// <summary>The place he has taken in a piece of cover (<see cref="Fieldcraft.PlaceOf"/>), and which; -1 for none.</summary>
        public int Place = -1;
        public int PlaceCover = -1;
        /// <summary>Ticks left climbing into or out of a trench: he neither moves nor fires.</summary>
        public int Vault;

        /// <summary>What he carries (MatchOptions.Arms; the baseline's one rifle otherwise).</summary>
        public Weapon Weapon;

        /// <summary>At rest in his place: he sets off again only when it has moved a good pace from him (MatchOptions.Fieldcraft).</summary>
        public bool Still;
        /// <summary>Killed by a round from his flank, in cover (MatchOptions.Flank): his side's morale takes more for him.</summary>
        public bool Flanked;
        /// <summary>His squad's leader (an American squad's, a VC cell's cadre): its lead man as raised (MatchOptions.Shock).</summary>
        public bool Leader;

        /// <summary>Ticks he has been still, and the posture he last changed from (MatchOptions.Gunnery).</summary>
        public int Rest;
        /// <summary>A mortar man: ticks he has spent taking his tube down to move (MatchOptions.Emplace).</summary>
        public int Pack;
        /// <summary>Satchel charges he carries (-1: not yet counted), and ticks until he may throw another (MatchOptions.Satchel).</summary>
        public int Satchels = -1, SatchelWait;
        public Posture Before;

        /// <summary>The tick he last fired, threw or struck: a muzzle flash is seen from a long way off (<see cref="Senses.Sight"/>).</summary>
        public int FiredAt = -100000;

        /// <summary>Rounds left in his magazine (a launcher's: rounds carried), and ticks left of a reload (MatchOptions.Ammo).</summary>
        public int Rounds, Reloading;

        /// <summary>Ticks he still waits before he sets off, after the man ahead of him has (MatchOptions.Gunnery).</summary>
        public int Wait;

        /// <summary>How fast he is going, m/s: he gathers pace and slows into his place (MatchOptions.Bearing).</summary>
        public double Pace;
        /// <summary>Ticks he has been on his feet with a man of his own side in his way and no way round (MatchOptions.Bearing).</summary>
        public int Balk;

        // --- MatchOptions.Possess -------------------------------------------------
        /// <summary>The player has taken him and walks him himself (<see cref="Sim.Possess"/>): his squad's mind no longer moves him.</summary>
        public bool Held;
        /// <summary>Held: the way the player steers him (sim x and z, a unit length, or 0 and 0 to stand), whether he runs, and how he is to carry himself.</summary>
        public double SteerX, SteerZ;
        public bool SteerRun;
        /// <summary>
        /// Held: how much faster than his own pace he goes. 1, but in the game, whose world goes at 0.8 of the clock (PLAN
        /// §12.178) while the man the player walks keeps the pace he had (the owner, 2026-12-25): 1.25 there.
        /// </summary>
        public double Haste = 1;
        public Posture Stance;
        /// <summary>
        /// Held: where the player aims (a point on the ground, sim x and z, where the crosshair is), how (<see cref="Sim.Sight"/>:
        /// from the hip, down the sights, in the scope at either power), and whether his finger is on the trigger.
        /// </summary>
        public double AimX, AimZ;
        public Sight Sights;
        public bool Trigger;
        /// <summary>Held: the trigger was pulled since his last round, so one goes even if it was let go before he could fire (a click).</summary>
        public bool Shot;
        /// <summary>Held: the tick his aim last came onto somewhere new (more than Tune.AimJump from where it was, or the sights raised).</summary>
        public int AimFrom = -100000;
        /// <summary>
        /// Held: the enemy the crosshair is on, as the player sees him (-1 for nobody), and how far the crosshair is from his
        /// chest (m): what the player saw under his crosshair is what his round is meant for, not whoever the simulation finds
        /// on the line to the ground (the owner's playtest, 2026-12-09: "check enemy hitboxes").
        /// </summary>
        public int AimAt = -1;
        public double AimOff;

        // --- MatchOptions.Hearing, Refuse, Crossing ---------------------------------
        /// <summary>The way he faces, a unit length (0 and 0 until his first tick: the way his side fights), and what he turns to look at until which tick (<see cref="Sim.Hearing.Face"/>).</summary>
        public double FaceX, FaceZ;
        public double LookX, LookZ;
        public int LookUntil = Senses.Never;
        /// <summary>Gone to see what his squad has heard: the tick he set out, and the tick he got there; Senses.Never if he has not (<see cref="Sim.Hearing.Out"/>).</summary>
        public int SentAt = Senses.Never, ThereAt = Senses.Never;
        /// <summary>By himself: the player walks him and none of his squad is near him, so the enemy notices him for himself (<see cref="Sim.Hearing"/>).</summary>
        public bool Lone;
        /// <summary>The tick he turned to face an enemy on his squad's flank, or Senses.Never (<see cref="Sim.Refuse"/>).</summary>
        public int TurnedAt = Senses.Never;
        /// <summary>The lane he is in, where that is not his squad's to say: the man the player walks is in the one he stands in. -1: his squad's (<see cref="Sim.Crossing.Lane"/>).</summary>
        public int InLane = -1;

        /// <summary>
        /// Why he did not take a step this tick (<see cref="Idle"/>): for the measures (`simcs smooth`), which
        /// cannot see inside his move. No rule reads it and it is not hashed.
        /// </summary>
        public Idle Idle;

        /// <summary>
        /// Where he was making for this tick, once every rule had had its say (`simcs muddle ... how`): for the
        /// measures, which could tell that a man turned about but not whether it was his place that moved or him. No
        /// rule reads it and it is not hashed.
        /// </summary>
        public double GoX, GoZ;
        /// <summary>Which of the mind's formations put him there (`Mind.Places`; 0 when the mind is off): for the measures, not hashed.</summary>
        public byte GoKind;
        /// <summary>MatchOptions.Settle: where along a trench he has no place in he has been put (Sim.Spread), or -1.</summary>
        public int Spot = -1;
        /// <summary>MatchOptions.Settle: ticks he has been barred with somewhere to go; below nothing, the ticks he goes on squeezing past.</summary>
        public int Jam;
        /// <summary>MatchOptions.Settle: he is shifting over, off a man of his own side, and to where.</summary>
        public bool Shift;
        public double ShiftX, ShiftZ;
        /// <summary>MatchOptions.Skirt: ticks he has been stepping out and got nowhere, and where he was as they began (<see cref="Sim.Settle.Count"/>).</summary>
        public int Tread;
        public double TreadX, TreadZ;
        /// <summary>MatchOptions.Nook: his place (Place, PlaceCover) is in cover he found by him, not his squad's (<see cref="Sim.Nook"/>).</summary>
        public bool Nook;
        /// <summary>MatchOptions.Nook: the man he last fired at or toward, a machine gun's burst at the cover one was in and a launcher's round among it, or -1.</summary>
        public int On = -1;
        /// <summary>MatchOptions.Scatter: the grenade he is getting away from (its Id), or -1, and where to (<see cref="Sim.Scatter"/>).</summary>
        public int Dodge = -1;
        public double DodgeX, DodgeZ;

        /// <summary>
        /// What he is like, against the ordinary man's 1 (MatchOptions.Fortune): how well he shoots, how
        /// much fire it takes to put his head down, and how quick he is to fire again.
        /// </summary>
        public double Aim = 1, Nerve = 1, Quick = 1;

        /// <summary>The man he last fired at, or -1: the one he is on (MatchOptions.FireControl).</summary>
        public int Mark = -1;
        /// <summary>The tick fire last came near him: while it keeps coming he keeps his head down (MatchOptions.FireControl).</summary>
        public int UnderAt = -100000;
        /// <summary>Metres he is above the ground: on a post's platform, or part of the way up its ladder (MatchOptions.Vantage). 0 on the ground.</summary>
        public double High;
        /// <summary>Ticks of the ladder he has left: counting down to 0 going up, up to 0 coming down (MatchOptions.Vantage). 0 off it.</summary>
        public int Climb;
    }

    /// <summary>A grenade in the air or on the ground, fuse burning (MatchOptions.Frag).</summary>
    public sealed class Grenade
    {
        public int Id;
        public Side Side;
        public int Thrower;
        /// <summary>Where it came down, where it will go off.</summary>
        public double X, Z;
        /// <summary>Ticks until it detonates.</summary>
        public int Ticks;
        /// <summary>Its burst: a hand grenade's unless a launcher or a mortar fired it (MatchOptions.Arms).</summary>
        public double Radius = Tune.FragRadius, Kill = Tune.FragKill, CoverFactor = Tune.FragCoverFactor;
        public Weapon By;
        /// <summary>Metres up it bursts: a launcher's round fired at a man on a post (MatchOptions.Vantage). 0 on the ground.</summary>
        public double High;
        /// <summary>A satchel charge, not a grenade: it breaches the position it bursts in (MatchOptions.Satchel).</summary>
        public bool Satchel;
    }

    public sealed class Squad
    {
        public int Id;
        public Side Side;
        public Order Order;

        /// <summary>Smoke grenades the squad still has (MatchOptions.SquadSmoke).</summary>
        public int Smoke = Tune.SquadSmokeCarried;

        /// <summary>The tick its order last changed, and whether it broke and has steadied (MatchOptions.Drill).</summary>
        public int OrderSince;
        public bool Rallied;

        /// <summary>
        /// The point the formation hangs off. Persistent state that orders
        /// move (<see cref="Squads.March"/>), leashed to the living men every
        /// tick (<see cref="Squads.Reanchor"/>) — never snapped to them.
        /// </summary>
        public double AnchorX;
        public double AnchorZ;

        /// <summary>Which lane this squad works. Index into <see cref="SimState.Lanes"/>.</summary>
        public int Lane;

        /// <summary>MatchOptions.Possess: "on me": its men keep with the man of its the player has taken (<see cref="Sim.Possess.Rally"/>).</summary>
        public bool OnMe;

        /// <summary>Ticks since the squad last changed cover.</summary>
        public int Held;

        /// <summary>How far from an enemy in sight it fights, and whether it closes with him when he is beaten down (MatchOptions.Arms; its card's kit).</summary>
        public double Reach = Tune.StandOff;
        public bool Assaults = true;

        /// <summary>Which of the lane's three files the squad walks in, so two squads are never one column (MatchOptions.Fieldcraft).</summary>
        public int File;
        /// <summary>Stopped short of the enemy this tick, or in its cover: its men kneel and fight (MatchOptions.Fieldcraft).</summary>
        public bool Halted;
        /// <summary>Closing with the enemy this tick (MatchOptions.Fieldcraft).</summary>
        public bool Assault;
        /// <summary>Ticks its decision to assault, and to close to its fighting distance, still stands: made once, not every tick (MatchOptions.Fieldcraft).</summary>
        public int Charge, Closing;
        /// <summary>Metres along the lane to the nearest enemy it can see ahead, this tick; huge if none (MatchOptions.Fieldcraft).</summary>
        public double Gap = double.PositiveInfinity;
        /// <summary>Ticks left of being sent out of a position by its lever; it ends when the squad reaches its next cover (MatchOptions.Fieldcraft).</summary>
        public int Sent;
        /// <summary>Ticks it has waited on a river's bank for a crossing the enemy covers (MatchOptions.Soldiering).</summary>
        public int Bank;
        /// <summary>The tick it last had a man killed from its flank, for its Flanked event (MatchOptions.Flank).</summary>
        public int FlankedAt = Sim.Senses.Never;

        /// <summary>The card whose squad this is (MatchOptions.Arms; null in the baseline): what to call it.</summary>
        public string Card;

        // --- MatchOptions.Senses -----------------------------------------------------
        /// <summary>What it is doing, and since which tick.</summary>
        public SquadTask Task;
        public int TaskSince;
        /// <summary>By enemy squad id: the tick it last had that squad in sight with its own eyes, and the tick it last knew where it was (its own eyes, or word from a squad beside it).</summary>
        public readonly List<int> SawAt = new List<int>(), KnownAt = new List<int>();
        /// <summary>The tick an enemy squad last had this one in sight.</summary>
        public int SeenAt = Senses.Never;
        /// <summary>The enemy squad it is dealing with (the nearest it knows of), or -1; how far its nearest man is; whether it is in sight now.</summary>
        public int Threat = -1;
        public double ThreatGap = double.PositiveInfinity;
        public bool ThreatSeen;

        /// <summary>It means to go in, and is working up to it: its fire is poured on until the enemy's heads are down (MatchOptions.FireControl).</summary>
        public bool Prep;
        /// <summary>The tick it last went in and was stopped: it does not try again at once (MatchOptions.FireControl).</summary>
        public int StalledAt = Senses.Never;

        /// <summary>The cover the squad is making for, or -1.</summary>
        public int Target = -1;

        /// <summary>The tick a man of it last threw a grenade (MatchOptions.Ammo: one at a time).</summary>
        public int ThrewAt = Senses.Never;

        public bool Bounding;

        /// <summary>
        /// An order the player has given, which overrides the plan until
        /// cleared. Null means "the plan decides", which is every squad until
        /// a human touches it — so a headless match and a balance run are
        /// unaffected by this existing.
        ///
        /// Deliberately one of the four orders the simulation already models
        /// rather than a parallel command vocabulary: an order the AI could
        /// not also give would be a second set of rules to get wrong.
        /// </summary>
        public Order? PlayerOrder;
        /// <summary>Where its anchor last was a metre further on while it was closing or going in, and the tick it was (MatchOptions.Cohesion).</summary>
        public double ProgressX;
        public int ProgressAt;
        /// <summary>The post it is on or on its way to (an index into <see cref="SimState.Posts"/>), or -1 (MatchOptions.Vantage).</summary>
        public int Post = -1;
        /// <summary>Told to come down from its post, and doing so (MatchOptions.Vantage).</summary>
        public bool Leaving;

        // --- MatchOptions.Mind -----------------------------------------------------------
        /// <summary>Where it means to be: a piece of cover (or -1) and its point; since which tick, and what that was worth.</summary>
        public int GoalCover = -1;
        /// <summary>What kind of place in the open it is, when not cover (Mind.Open...): the same goal moved on is not a new one.</summary>
        public int GoalKind = -1;
        public double GoalX, GoalZ;
        public int GoalSince = Senses.Never;
        public double GoalWorth;
        /// <summary>How it goes there.</summary>
        public Way Way;
        /// <summary>Moving by halves: the half on the move (0 its lead element, 1 the rest), where it is going, and since which tick.</summary>
        public int Mover;
        public double BoundX, BoundZ;
        public int BoundCover = -1;
        /// <summary>MatchOptions.Settle: the cover it was near enough to at the last tick for its men to take places in it, or -1.</summary>
        public int NearCover = -1;
        public int BoundSince;
        /// <summary>The men it had when it last chose where to be (it has lost men since: it thinks again); and has this tick.</summary>
        public int HadMen, Men;
        /// <summary>Why, in a line, for the thinking view (Thinking.Why).</summary>
        public string Thought = "";

        // --- MatchOptions.Hearing ---------------------------------------------------------
        /// <summary>
        /// How sure it is that somebody is there it has not found (0 nothing, WaryAt it looks, 1 found), and where from: of
        /// the enemy's man who is by himself (LoneHeed), and of anything else it has heard (Wary).
        /// </summary>
        public double LoneHeed, LoneX, LoneZ;
        public double Wary, WaryX, WaryZ;
        /// <summary>The tick it last had that man in sight, its own or by a man of its who had; and with its own eyes.</summary>
        public int LoneKnownAt = Senses.Never, LoneSawAt = Senses.Never;
        /// <summary>The man of it who is looking for what it heard, or -1; and is it wary now (for the event, once each time)?</summary>
        public int Looker = -1;
        public bool Alarmed;
        /// <summary>Until which tick fire close by drowns a man's step; until which it has stopped on the march to listen; when it last did; when it was last fired on unawares.</summary>
        public int DeafUntil = Senses.Never, ListenUntil = Senses.Never, AmbushedAt = Senses.Never;
        /// <summary>Men of it gone to see what that was; the tick the last of them was back; the tick it sends the next, or Senses.Never.</summary>
        public int Scouts, ScoutsBack = Senses.Never, SendDue = Senses.Never;
        /// <summary>One it sent has not come back: it sends two.</summary>
        public bool Warned;
        /// <summary>
        /// MatchOptions.Stones: how much a stone the enemy's walked man threw draws it (as LoneHeed, and fading as that does), and
        /// where it came down; the tick it last heard one.
        /// </summary>
        public double Lure, LureX, LureZ;
        public int StoneAt = Senses.Never;

        // --- MatchOptions.Refuse ----------------------------------------------------------
        /// <summary>The tick it last had an enemy on its flank to answer, who he is and where he was (<see cref="Sim.Refuse"/>).</summary>
        public int FlankSeen = Senses.Never, FlankMan = -1;
        public double FlankX, FlankZ;
    }

    /// <summary>
    /// A piece of cover: a berm, a bank, a crater, a dug position.
    ///
    /// Capacity is limited and crowding costs, or every squad piles into the
    /// single best piece and the map stops mattering.
    ///
    /// <b>This is also what gets drawn.</b> In the three.js build the
    /// simulation generated sixteen to twenty-two of these a match and not
    /// one was ever built in the scene: squads crossed forty metres under fire
    /// to take cover in visibly open grass. Here the map's cover list is the
    /// single source of truth — the scene's cover geometry is generated from
    /// it, and a test holds the two together.
    /// </summary>
    public sealed class Cover
    {
        public int Id;
        public CoverKind Kind;

        /// <summary>Centre along the lane.</summary>
        public double X;
        public double Z;

        /// <summary>
        /// Extent along the lane, in metres.
        ///
        /// Cover is linear — a berm, a bank, a crater lip, a dug position —
        /// and a line of men gets behind it. Modelled as a point with a 2.2 m
        /// radius it sheltered one man of a squad spread thirteen metres along
        /// the lane: measured, 12% of the men of a side whose whole plan was
        /// taking cover were ever in any.
        /// </summary>
        public double Length;

        public int Capacity;

        /// <summary>Fraction of incoming fire it takes off, before crowding.</summary>
        public double Quality;

        /// <summary>
        /// Rises by <c>Dt / RangeInSeconds</c> while a side sits in it; at 1
        /// the enemy has ranged it in. A fraction, not a tick count — the last
        /// port had it as an int, which could never climb past zero.
        /// </summary>
        public double RangedIn;

        public Side? HeldBy;
        /// <summary>Ticks left of its protection being down: a satchel charge has burst in it (MatchOptions.Satchel).</summary>
        public int Breached;
        /// <summary>A bomb has wrecked it (MatchOptions.Strike): it is a bomb crater now, for the rest of the match.</summary>
        public bool Wrecked;

        /// <summary>Each side's standing order on it (MatchOptions.Fieldcraft; positions only).</summary>
        public Lever LeverUs, LeverVc;
        /// <summary>Whose position it is: the last side to have it to itself (MatchOptions.Fieldcraft).</summary>
        public Side? Owner;

        public Cover Clone() => (Cover)MemberwiseClone();
    }

    public sealed class Area
    {
        public int Id;
        public AreaKind Kind;

        /// <summary>Who called it in. A trap only catches the other side.</summary>
        public Side Side;

        public double X;
        public double Z;
        public double Radius;

        /// <summary>Ticks left. A trap waits this long to be walked into.</summary>
        public int Ticks;

        /// <summary>Ticks until the next salvo. Barrage only.</summary>
        public int Next;

        /// <summary>How hard it hits. Barrage and trap.</summary>
        public double Power;

        /// <summary>MatchOptions.Inbound: ticks until it arrives. Until then it is a call on the radio: it hits nobody and hides nobody.</summary>
        public int Wait;
        /// <summary>MatchOptions.Inbound: what was called (<see cref="Inbound"/>'s numbers), for the view: guns, a jet, smoke shells, a helicopter.</summary>
        public int Call;
        /// <summary>MatchOptions.Pointman: a trap the other side has seen (<see cref="Sim.Pointman"/>): it catches nobody.</summary>
        public bool Found;
    }

    /// <summary>
    /// A stone a side's walked man has thrown (MatchOptions.Stones, <see cref="Sim.Stones"/>): by whom, the tick he threw it, where
    /// from, where it comes down; whether it has; and how many squads of the enemy's heard it.
    /// </summary>
    public struct Stone
    {
        public int By, At, Heard;
        public double FromX, FromZ, X, Z;
        public bool Down;
    }

    public enum EventKind
    {
        // No 'hit'. A man is alive or dead, there are no wounds, so an event
        // for one could never fire — and an event that cannot happen does not
        // get declared. The 2D game shipped a dead message, a dead timer and a
        // dead win condition (§9 finding 5).
        Fire, Kill, Pinned, Unpinned, FirstContact,
        CoverTaken, CoverLeft, RangedIn,
        SquadSpawned, SquadBroke, BoundStart,
        MoraleLost, MatchOver,
        // Called-in effects. Shell is one detonation, not one barrage: the
        // renderer needs a position per burst and a barrage is a dozen.
        Shell, AreaStart, AreaEnd, TrapSprung,
        // Part 2, behind MatchOptions.Frag (PLAN §12.8). Appended, so every
        // earlier kind keeps its number.
        GrenadeThrown, GrenadeBlast,
        // MatchOptions.Fieldcraft. Melee: Id struck at Target, hand to hand.
        // Vault: a man (Id) climbing into or out of a trench (X, Z: where).
        // PositionTaken: cover Id is now Side's.
        Melee, VaultIn, VaultOut, PositionTaken,
        // Launch (MatchOptions.Arms): man Id fired a bursting round (an M79, a
        // rocket, a mortar bomb) that comes down at X, Z in Amount ticks. Its
        // burst is a GrenadeBlast, as a thrown grenade's is.
        // Through: the round that killed man Id went on into man Target
        // (Amount 1 if it killed him too). The view throws the first man's
        // blood out along it.
        Through, Launch,
        // Contact (MatchOptions.Senses): squad Id has just got its first
        // sight of the enemy, squad Target, at X, Z; Amount 1 if it learned of
        // him by being fired on.
        Contact,
        // Reload (MatchOptions.Ammo): man Id has started a reload of Amount ticks.
        Reload,
        // Stray (MatchOptions.Ballistics): a round man Id fired at somebody else has hit man Target, at X, Z, and
        // killed him: his Kill is the next event, as a shot's is.
        Stray,
        // Posted (MatchOptions.Vantage): squad Id has its first man up on post Target, at X, Z.
        Posted,
        // CallIn (MatchOptions.Inbound): side has called area Id in on X, Z; it arrives in Amount ticks; Rounds
        // says what it is (Inbound.Guns, Jet, SmokeShells, Dustoff). And, with Rounds = Inbound.Ranging, the
        // one round the guns drop first to see where they are landing: it hurts nobody.
        CallIn,
        // Satchel (MatchOptions.Satchel): man Id threw a satchel charge into position Target, landing at X, Z, going off
        // in Amount ticks; SatchelBlast: charge Id went off at X, Z (its GrenadeBlast is written before it); Breached:
        // position Id has its protection down for Amount ticks.
        SatchelThrown, SatchelBlast, Breached,
        // Destruction (MatchOptions.Destruction): post Id was hurt by a burst at X, Z, Amount of it left; Collapsed:
        // post Id fell, toward Amount degrees (0 along +x, 90 along +z), Rounds the seed of how it came apart.
        Damaged, Collapsed,
        // Shootdown (MatchOptions.Shootdown): man Id fired at the helicopter of call Target and hit it; it comes down
        // at X, Z in Amount ticks, Rounds the seed of how it goes down.
        ShotDown,
        // Water (MatchOptions.Water, with Destruction): bridge Id was hurt by a burst at X, Z, Amount of it left;
        // BridgeFell: bridge Id fell into the river (X, Z its middle, Rounds the seed of how it came apart; the men on it
        // went into the water, those it killed after it as Kill events); BridgeWork: squad Target of Side has started
        // rebuilding fallen bridge Id; BridgeRebuilt: it stands again, at Amount of its strength.
        BridgeHit, BridgeFell, BridgeWork, BridgeRebuilt,
        // Strike (MatchOptions.Strike): position Id was wrecked by a bomb (a crater now) at X, Z; NapalmLit: the napalm of
        // area Id is alight along its line, centred on X, Z, Amount metres either way along the lane; Burned: man Id burned
        // in the napalm of area Target (his Kill is the next event). A bomb's Shell event has Rounds = Inbound.Jet.
        Wrecked, NapalmLit, Burned,
        // Flank (MatchOptions.Flank): squad Id of Side had a man killed from its flank (at X, Z), by man Target: it is
        // taken in enfilade. Once a squad in four seconds.
        Flanked,
        // Outflanked (MatchOptions.Flank): Side's men in lane Id have an enemy in the next lane behind them (Rounds 1), and
        // lost Amount of morale for it (0 if the lane was turned too lately before); Rounds 0: it is no longer turned.
        Outflanked,
        // Shock (MatchOptions.Shock): LeaderDown: squad Id of Side has lost its leader, man Target, at X, Z; NetDown: man
        // Target of squad Id, Side's radio man, is dead, and its calls are slow for Amount ticks.
        LeaderDown, NetDown,
        // Airframe (MatchOptions.Airframe, with Shootdown): man Id's rocket hit the medevac of call Target but did not bring
        // it down: it turns for home at X, Z, trailing smoke, and is out of sight in Amount ticks. Nothing lands.
        LimpHome,
        // Campaign: squad Id of Side is raised from veterans of an earlier battle, their mean veterancy Amount.
        VeteransJoin,
        // AirCav (MatchOptions.AirCav): the lift of call Id, Side's, holds off the LZ at X, Z: there is an enemy too near it.
        // It comes in when the LZ is quiet, or in Amount ticks at the most.
        LzHot,
        // Armour (MatchOptions.Armour): carrier Id of Side comes on with squad Target at X, Z; is hit by a burst at X, Z
        // and has Amount of its strength left; is disabled (it stops; Amount left); is destroyed (it burns) at X, Z.
        VehicleIn, VehicleHit, VehicleDisabled, VehicleDestroyed,
        // Armour: man Target of its squad takes carrier Id's gun, its gunner dead.
        GunManned,
        // Hearing (MatchOptions.Hearing): squad Id of Side has heard or half seen something at X, Z, and man Target of it turns
        // to look; Spotted: squad Id of Side has found man Target of the enemy, who was by himself, at X, Z; Ambushed: squad
        // Id of Side is fired on, or a man of it struck down, by man Target, at X, Z, whom it did not know was there.
        Wary, Spotted, Ambushed,
        // Refuse (MatchOptions.Refuse): squad Id of Side turns Rounds of its men to face man Target on its flank, at X, Z.
        FlankFaced,
        // Crossing (MatchOptions.Crossing): man Id, whom the player walks, is in lane Rounds now, at X, Z; Target: his squad, if
        // it has come over with him (the event is written again when it has).
        LaneCrossed,
        // Hearing: man Target of squad Id of Side goes to see what it has heard of a man by himself, at X, Z; Rounds: how many
        // of it are out now, him with them.
        GoesToSee,
        // Pointman (MatchOptions.Pointman): man Target of Side, whom the player walks, has seen trap Id at X, Z before he was in
        // it, Amount metres across its middle to its edge: it catches nobody now.
        TrapFound,
        // Stones (MatchOptions.Stones): man Id of Side, whom the player walks, has thrown a stone, which comes down at X, Z; and it
        // has come down there, Rounds squads of the enemy's in earshot of it.
        StoneThrown, StoneLands,
    }

    /// <summary>A carrier (MatchOptions.Armour, <see cref="Sim.Armour"/>): an M113 and the squad it carries.</summary>
    public sealed class Vehicle
    {
        public int Id;
        public Side Side;
        /// <summary>The squad it came with, the lane it is in, and its gunner (a man's id; -1 none).</summary>
        public int Squad, Lane, Gunner = -1;
        public double X, Z;
        /// <summary>1 whole; at Tune.VehicleDisabledAt it stops; at nothing it burns.</summary>
        public double Strength = 1;
        public bool Disabled, Destroyed;
        /// <summary>MatchOptions.Skirt: how many ticks it has stood, and where (<see cref="Sim.Skirt"/>).</summary>
        public int Stood;
        public double StoodX;
    }

    public struct SimEvent
    {
        public EventKind Kind;
        public int Tick;
        public Side Side;

        /// <summary>Man, squad, cover or area id, depending on the kind.</summary>
        public int Id;

        /// <summary>Magnitude where there is one: morale lost.</summary>
        public double? Amount;

        /// <summary>
        /// Who the shot was aimed at. Set on <see cref="EventKind.Fire"/> so
        /// the view can draw a shot between two men rather than a flash in the
        /// dark. The simulation never reads it. (Null on a round the player's
        /// walked man fired at nobody, MatchOptions.Possess: X and Z say where it went.)
        /// </summary>
        public int? Target;

        /// <summary>Where it happened, for the events that are about a place.</summary>
        public double? X;
        public double? Z;

        /// <summary>Fire (MatchOptions.Ammo): the rounds the shot spent, one or a burst's worth; 0 without the rule.</summary>
        public int Rounds;
    }

    public sealed class SimState
    {
        public int Tick;
        public Phase Phase = Phase.Opening;

        /// <summary>Tick the first shot went off, or -1.</summary>
        public int ContactTick = -1;

        /// <summary>
        /// Multiplier on morale drain, from the match-length setting. §8 makes
        /// morale the clock, so a longer match is one where will lasts longer
        /// — not one padded with a timer.
        /// </summary>
        public double MoraleScale = 1;

        public readonly List<Man> Men = new List<Man>();
        public readonly List<Squad> Squads = new List<Squad>();
        public readonly List<Cover> Cover = new List<Cover>();
        public readonly List<Area> Areas = new List<Area>();

        /// <summary>
        /// Part 2 rule: men throw grenades at enemies in cover (PLAN §12.8,
        /// "frag: a close assault breaks a position that small arms cannot").
        /// Off is the parity baseline: with it off, nothing below is read.
        /// </summary>
        public bool Frag;
        /// <summary>Part 2 rule: a squad pinned down on the move pops smoke (PLAN §12.8). Off is the baseline.</summary>
        public bool SquadSmoke;
        /// <summary>Part 2 rule: orders that stand, broken squads that hold, men who keep their places (<see cref="Sim.Drill"/>). Off is the baseline.</summary>
        public bool Drill;
        /// <summary>Part 2 rule: men who fight as a squad — files, places in cover, a stand-off, the assault, melee, levers (<see cref="Sim.Fieldcraft"/>). Off is the baseline.</summary>
        public bool Fieldcraft;
        /// <summary>Part 2 rule: every man carries a weapon, every card buys its squad, every fight is at its weapons' distance (<see cref="Sim.Arms"/>). Off is the baseline.</summary>
        public bool Arms;
        /// <summary>Command points a second, each side (MatchOptions.CpRate), and what a squad costs a plan that raises its own (MatchOptions.MusterCost).</summary>
        public double CpRate = Tune.CpPerSecond, MusterCost = Tune.CpPerSquad;
        /// <summary>The side whose reinforcements are its player's to buy: its plan raises none for it (MatchOptions.Player).</summary>
        public Side? Player;
        /// <summary>
        /// A scenario's shares, a side each (MatchOptions.UsMeans, VcMeans): of the income, and of how fast will
        /// runs out. Ones: the two sides alike, the baseline.
        /// </summary>
        public readonly double[] Income = { 1, 1 }, Will = { 1, 1 };
        /// <summary>The cards a side has not got in this match, by the card's index (MatchOptions.UsDeck, VcDeck). None: the baseline.</summary>
        public readonly bool[][] Barred = { new bool[Deck.Us.Length], new bool[Deck.Vc.Length] };
        /// <summary>How the match is won (MatchOptions.Mode), and the side that comes on (MatchOptions.Attacker).</summary>
        public MatchMode Mode;
        public Side Attacker = Side.Vc;
        /// <summary>The tick a siege's or an assault's clock runs out at; 0 with no clock.</summary>
        public int ClockTicks;
        /// <summary>An assault's ground: the positions (cover ids) the attacker has to have, all at once.</summary>
        public int[] Objectives = new int[0];
        /// <summary>Part 2 rule: squads that spot each other, fire at what they have spotted, and react to it (<see cref="Sim.Senses"/>). Off is the baseline.</summary>
        public bool Senses;
        /// <summary>Part 2 rule: fire down the lane, from a knee or flat, never on the move, and every round lands somewhere (<see cref="Sim.Gunnery"/>). Off is the baseline.</summary>
        public bool Gunnery;
        /// <summary>Part 2 rule: rounds counted, magazines, reloads, bursts, launcher rounds carried (<see cref="Sim.Ammo"/>). Off is the baseline.</summary>
        public bool Ammo;
        /// <summary>Part 2 rule: fire at first sight, bounds with half a squad firing, the cover a squad stands in, a sniper's distance, fewer grenades (<see cref="Sim.Tactics"/>). Off is the baseline.</summary>
        public bool Tactics;
        /// <summary>Part 2 rule: men who differ, and luck in a firefight (<see cref="Sim.Fortune"/>). Off is the baseline.</summary>
        public bool Fortune;
        /// <summary>Part 2 rule: fire spread along the enemy's line, covering fire, guns that traverse, an assault on an enemy who is beaten down (<see cref="Sim.FireControl"/>). Off is the baseline.</summary>
        public bool FireControl;
        /// <summary>Part 2 rule: the computer's side commands: the lane and the squad it raises, its call-ins, its levers (<see cref="Sim.Captain"/>). Off is the baseline.</summary>
        public bool Commander;
        /// <summary>Part 2 rule: a round that misses goes somewhere, and whoever is there may be hit (<see cref="Sim.Ballistics"/>). Off is the baseline.</summary>
        public bool Ballistics;
        /// <summary>Part 2 rule: a squad can be posted up high, and sees and shoots from there as nobody on the ground can (<see cref="Sim.Vantage"/>). Off is the baseline.</summary>
        public bool Vantage;
        /// <summary>The bank between the lanes on the map this match is played on: where it runs, how high, where its gaps fall (<see cref="MapDef.Bank"/>).</summary>
        public double BankZ, BankHeight, BankPhase;
        /// <summary>The banks between its lanes beyond the first (<see cref="MapDef.MoreBanks"/>): a map of three lanes has two banks.</summary>
        public (double Z, double Height, double Phase)[] MoreBanks = new (double, double, double)[0];
        /// <summary>Where each of its lanes runs across the map (z): the map's own (<see cref="MapDef.Lanes"/>; the firebase's two, Tune.Lanes).</summary>
        public double[] Lanes = Tune.Lanes;
        /// <summary>How far the map runs each way along x from its middle: the map's own (<see cref="MapDef.HalfLength"/>; Tune.HalfLength but on The Razorback).</summary>
        public double HalfLength = Tune.HalfLength;
        /// <summary>The muster's clock (ticks between the computer's musters) and the most men a side may have alive: a scenario's (Tune.ReinforceEvery, Tune.ForceCap but where it says otherwise).</summary>
        public int MusterEvery = Tune.ReinforceEvery, ForceCap = Tune.ForceCap;
        /// <summary>Which way the Americans advance along x: +1, from the west (the firebase); -1, from the east (MapDef.UsEast).</summary>
        public double UsSign = 1;
        /// <summary>Part 2 rule: a squad keeps together and makes up its mind (<see cref="Sim.Cohesion"/>). Off is the baseline.</summary>
        public bool Cohesion;
        /// <summary>Part 2 rule: a man keeps the way he has gone down, gets up only for a move he can make, and gathers pace (<see cref="Sim.Bearing"/>). Off is the baseline.</summary>
        public bool Bearing;
        /// <summary>Part 2 rule: a call-in takes time to arrive (<see cref="Sim.Inbound"/>). Off is the baseline: it lands the tick it is called.</summary>
        public bool Inbound;
        /// <summary>Part 2 rule: hand grenades are a card, and a player's men throw none of their own (MatchOptions.FragCard). Off is the baseline.</summary>
        public bool FragCard;
        /// <summary>Part 2 rule: a mortar fires from where it is set up, and is packed up before it moves (<see cref="Sim.Emplace"/>). Off is the baseline.</summary>
        public bool Emplace;
        /// <summary>Part 2 rule: sappers and engineers carry satchel charges (<see cref="Sim.Satchel"/>). Off is the baseline.</summary>
        public bool Satchel;
        /// <summary>Part 2 rule: a structure can be broken, and the watchtower brought down (<see cref="Sim.Destruction"/>). Off is the baseline.</summary>
        public bool Destruction;
        /// <summary>Part 2: the medevac can be shot down as it comes in (MatchOptions.Shootdown, with Inbound).</summary>
        public bool Shootdown;
        /// <summary>Part 2: a man in a river swims, and its bridge can be brought down and rebuilt (MatchOptions.Water).</summary>
        public bool Water;
        /// <summary>Part 2: a man shooting up at higher ground hits less often, down from it a little more (MatchOptions.Heights).</summary>
        public bool Heights;
        /// <summary>Part 2: the air strike is bombs and then napalm, and wrecks what it falls on (MatchOptions.Strike, with Inbound).</summary>
        public bool Strike;
        /// <summary>Part 2: men take cover near them, advance in rushes and spread their fire (MatchOptions.Soldiering).</summary>
        public bool Soldiering;
        /// <summary>Part 2: cover faces the enemy, and a round from the flank finds its man (MatchOptions.Flank).</summary>
        public bool Flank;
        /// <summary>Part 2: a squad leader's death and a radio man's tell (MatchOptions.Shock).</summary>
        public bool Shock;
        /// <summary>Part 2: a medevac hit may limp home rather than fall (MatchOptions.Airframe, with Shootdown).</summary>
        public bool Airframe;
        /// <summary>Part 2: a hill is climbed slower, seen from further, and hides what is behind its crest (MatchOptions.Slopes).</summary>
        public bool Slopes;
        /// <summary>Part 2: the Americans' squads come in by helicopter to the map's LZ (MatchOptions.AirCav, with Inbound, on a map with one).</summary>
        public bool AirCav;
        /// <summary>AirCav: where the helicopters set down (x), and the squads on their way in.</summary>
        public double LzX;
        public List<Lift> Lifts = new List<Lift>();
        /// <summary>AirCav's own random stream: the men of a squad off a helicopter (a fork: no other stream moves).</summary>
        public Rng LiftRng;
        /// <summary>Part 2: a man with no place in a trench goes on its lip, not to its end (MatchOptions.Spread).</summary>
        public bool Spread;
        /// <summary>Part 2: the M113 (MatchOptions.Armour), and the carriers on the map.</summary>
        public bool Armour;
        public List<Vehicle> Vehicles = new List<Vehicle>();
        /// <summary>Each side's multiplier for each Doctrine Effect ([side][effect]); null when neither side has a perk.</summary>
        public double[][] Doctrine;
        /// <summary>Each side's veterans still waiting to be raised (Sim.Campaign), [side]; null when neither side had any.</summary>
        public List<Veteran>[] Veterans;
        /// <summary>MatchOptions.Shock: the tick until which each side's calls are slow, its radio man dead.</summary>
        public readonly int[] NetDown = { 0, 0 };
        /// <summary>God mode, for testing (CommandKind.God, PLAN §12.170): each side's walked man cannot be killed while it is on.</summary>
        public readonly bool[] God = { false, false };
        /// <summary>Part 2: one mind decides, for a squad and its men, where to be and how to get there (MatchOptions.Mind).</summary>
        public bool Mind;
        /// <summary>Part 2: on line in contact, the file opened on the march, no fire through a friend (MatchOptions.Formation).</summary>
        public bool Formation;
        /// <summary>Part 2: sight further, kept longer (MatchOptions.Eyes).</summary>
        public bool Eyes;
        /// <summary>Part 2: never all up at once in reach; going in by rushes (MatchOptions.Overwatch).</summary>
        public bool Overwatch;
        /// <summary>Part 2: rockets at a carrier from further (MatchOptions.Hulls).</summary>
        public bool Hulls;
        /// <summary>Part 2: fought at night, seen less far but for a muzzle flash (MatchOptions.Night).</summary>
        public bool Night;
        /// <summary>Part 2: the player may take one of his men and walk him himself (MatchOptions.Possess).</summary>
        public bool Possess;
        /// <summary>Part 2: the walked man's rounds go where his crosshair is (MatchOptions.Marksman), and he moves as a player wants him to (MatchOptions.Stride).</summary>
        public bool Marksman, Stride;
        /// <summary>Part 2: men face a way, see that way best, and hear (MatchOptions.Hearing); a squad turns men to its flank (Refuse); the walked man is in the lane he stands in (Crossing).</summary>
        public bool Hearing, Refuse, Crossing;
        /// <summary>Part 2: nobody goes to and fro at a trench's end (MatchOptions.Settle).</summary>
        public bool Settle;
        /// <summary>Part 2: each man finds the cover by him (MatchOptions.Nook).</summary>
        public bool Nook;
        /// <summary>Part 2: men get away from a grenade (MatchOptions.Scatter).</summary>
        public bool Scatter;
        /// <summary>Part 2: men go round a carrier (MatchOptions.Skirt).</summary>
        public bool Skirt;
        /// <summary>Part 2: the better mark, whichever lane he is in (MatchOptions.Across).</summary>
        public bool Across;
        /// <summary>Part 2: the walked man sees a trap in time (MatchOptions.Pointman).</summary>
        public bool Pointman;
        /// <summary>Part 2: the walked man throws a stone (MatchOptions.Stones); and the last of each side's.</summary>
        public bool Stones;
        public readonly Stone[] StoneOf = { new Stone { By = -1, At = Sim.Senses.Never, Down = true }, new Stone { By = -1, At = Sim.Senses.Never, Down = true } };
        /// <summary>MatchOptions.Hearing: each side's man who is by himself (Man.Lone), or -1.</summary>
        public readonly int[] LoneMan = { -1, -1 };
        /// <summary>Part 2: a morning mist, and forward musters (MatchOptions.Mist, Rally; PLAN §12.151). Terraces and Screens are their lists below.</summary>
        public bool Mist, Rally;
        /// <summary>MatchOptions.Terraces: each lane's height over the lowest (null: all level), and the walls between them.</summary>
        public double[] LaneRise;
        public List<TerraceWall> Walls = new List<TerraceWall>();
        /// <summary>MatchOptions.Screens: the map's rocks and bamboo.</summary>
        public List<SightScreen> Screens = new List<SightScreen>();
        /// <summary>MatchOptions.Rally: the cave mouths each side musters from.</summary>
        public List<Cave> Caves = new List<Cave>();
        /// <summary>MatchOptions.Strike: the map's forests, and what of them has burned (the napalm on the forest).</summary>
        public List<Forest> Forests = new List<Forest>();
        public List<Burn> Burnt = new List<Burn>();
        /// <summary>With Vantage: the computer's side mans its own posts (MatchOptions.ComputerPosts).</summary>
        public bool ComputerPosts;
        /// <summary>The map's posts (MatchOptions.Vantage); none without the rule.</summary>
        public List<Post> Posts = new List<Post>();
        /// <summary>MatchOptions.Water: where each lane crosses a river (the map's fords), and its bridges as they stand now.</summary>
        public List<Ford> Fords = new List<Ford>();
        public List<BridgeState> Bridges = new List<BridgeState>();
        /// <summary>MatchOptions.Heights: where each lane steps up (the map's terraces), for the height between two men.</summary>
        public List<Step> Steps = new List<Step>();
        /// <summary>The map's hills (MatchOptions.Heights or Slopes): the ground's height under each man. None on a flat map.</summary>
        public List<Hill> Hills = new List<Hill>();
        /// <summary>The commander's own random stream: one time in four, and a tie between lanes.</summary>
        public Rng CommandRng;
        /// <summary>The tick each side's commander last laid a trap: it does not lay them one on another (MatchOptions.Commander).</summary>
        public readonly int[] TrapAt = { Sim.Senses.Never, Sim.Senses.Never };
        /// <summary>Fortune's own random stream: what each man is like, and every stroke of luck.</summary>
        public Rng LuckRng;
        /// <summary>How far anyone sees, against a clear day's 1 (the weather's hook into <see cref="Sim.Senses.Sight"/>).</summary>
        public double Sight = 1;
        /// <summary>Gunnery's own random stream: the standing man's chance, and where a miss lands.</summary>
        public Rng GunRng;
        /// <summary>The grenades' own random stream, so the rule draws nothing from the sim's.</summary>
        public Rng FragRng;
        /// <summary>MatchOptions.Shootdown: the draws of the rockets fired at a medevac (a fork: no other stream moves).</summary>
        public Rng ShootRng;
        public readonly List<Grenade> Grenades = new List<Grenade>();
        public int GrenadeId;

        /// <summary>Next area id. Monotonic, so an id is never reused while one is on screen.</summary>
        public int AreaId;

        /// <summary>
        /// Id counters. Ids are list indices — a man's id is his index in
        /// <see cref="Men"/>, a squad's in <see cref="Squads"/> — because
        /// nothing is ever removed, only marked dead.
        /// </summary>
        public int NextManId;
        public int NextSquadId;

        /// <summary>0..1, per side. When a side's morale empties, that side breaks.</summary>
        public readonly double[] Morale = { 1, 1 };

        /// <summary>Command points, per side, which fund reinforcement and the deck.</summary>
        public readonly double[] Cp = { 0, 0 };

        /// <summary>
        /// Ticks until each card can be bought again, per side, indexed by
        /// <see cref="Card.Index"/>. In the state rather than the UI so a
        /// headless match plays the same economy the player does.
        /// </summary>
        public readonly int[][] CardCooldown = { new int[Deck.Us.Length], new int[Deck.Vc.Length] };

        /// <summary>How far each side has pushed, in world X. Ground is a morale term.</summary>
        public readonly double[] Front = { 0, 0 };

        /// <summary>MatchOptions.Flank: the tick each side's lane (side * Tune.MaxLanes + lane) was turned, or Senses.Never; and when it last cost morale.</summary>
        public readonly int[] Outflanked = Fill(2 * Tune.MaxLanes, Sim.Senses.Never), OutflankShockAt = Fill(2 * Tune.MaxLanes, Sim.Senses.Never);
        /// <summary>MatchOptions.Flank: for each side's lane, the enemy in the next lanes furthest into its ground, as x times the way the side fights (infinity: nobody).</summary>
        public readonly double[] FlankLine = FillD(2 * Tune.MaxLanes, double.PositiveInfinity);
        private static double[] FillD(int n, double v) { var a = new double[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }
        private static int[] Fill(int n, int v) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }

        /// <summary>
        /// Where each side's morale actually went. Balance without this is
        /// guesswork: "the defender loses" does not say whether he is being
        /// shot to pieces or bled by ground, and those want opposite fixes.
        /// </summary>
        public readonly double[] MoraleLostToCasualties = { 0, 0 };
        public readonly double[] MoraleLostToGround = { 0, 0 };

        public readonly List<SimEvent> Events = new List<SimEvent>();

        public bool Over;
        public Side? Winner;

        /// <summary>Why it ended, so a win condition can be audited (§9 finding 4).</summary>
        public string Reason = "";
    }
}
