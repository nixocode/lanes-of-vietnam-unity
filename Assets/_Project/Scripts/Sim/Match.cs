using System;
using System.Collections.Generic;
using System.Linq;

namespace LanesOfVietnam.Sim
{
    /// <summary>How a side plays. The balance harness brackets a real player with two of these.</summary>
    public sealed class Plan
    {
        public string Name;
        /// <summary>Spend command points on reinforcement at all?</summary>
        public bool Reinforce;
        /// <summary>Use cover, or walk up the lane?</summary>
        public bool UseCover;
        /// <summary>Bound by pairs, or advance everyone at once?</summary>
        public bool Bound;
        /// <summary>Pull broken squads back instead of feeding them in.</summary>
        public bool Withdraw;
        /// <summary>
        /// Take ground, or hold it? With every plan advancing, contact is
        /// guaranteed and both time endings were dead code (§9 finding 4).
        /// </summary>
        public bool Advance;

        /// <summary>The floor: buys men and walks them forward.</summary>
        public static readonly Plan Floor = new Plan
        {
            Name = "floor", Reinforce = true, UseCover = false, Bound = false, Withdraw = false, Advance = true,
        };

        /// <summary>The ceiling: uses everything the brief gives it.</summary>
        public static readonly Plan Ceiling = new Plan
        {
            Name = "ceiling", Reinforce = true, UseCover = true, Bound = true, Withdraw = true, Advance = true,
        };

        /// <summary>Holds what it has and wins only by bleeding the attacker.</summary>
        public static readonly Plan Defend = new Plan
        {
            Name = "defend", Reinforce = true, UseCover = true, Bound = false, Withdraw = true, Advance = false,
        };

        /// <summary>
        /// No replacements: the only plan under which a side can actually be
        /// wiped out, since morale empties at about 36 casualties.
        /// </summary>
        public static readonly Plan NoReinforce = new Plan
        {
            Name = "cut-off", Reinforce = false, UseCover = true, Bound = true, Withdraw = false, Advance = true,
        };

        public static Plan ByName(string name) => name switch
        {
            "floor" => Floor,
            "ceiling" => Ceiling,
            "defend" => Defend,
            "cut-off" => NoReinforce,
            _ => throw new ArgumentException($"unknown plan \"{name}\" (floor | ceiling | defend | cut-off)"),
        };
    }

    /// <summary>
    /// How long a match is meant to run — a setting, by the owner's answer of
    /// 2026-09-28. It scales morale drain, the clock the match runs on.
    /// </summary>
    public enum MatchLength { Skirmish, Standard, Long }

    /// <summary>
    /// How a match is won, besides breaking the enemy's will or killing his last man (PLAN §12.27, S3).
    ///
    ///   Standard  nothing else: the baseline
    ///   Siege     a clock, and it is the defender's: he wins when it runs out, and the attacker has to
    ///             break him first
    ///   Assault   a clock, the defender's again, and ground: the attacker wins the moment the positions
    ///             he was sent for are his in every lane at once (<see cref="MatchOptions.Objectives"/>)
    /// </summary>
    public enum MatchMode { Standard, Siege, Assault }

    /// <summary>
    /// What a scenario gives one side that it does not give the other (PLAN §12.27, S2). As shares of
    /// the match's own values, so the game's dials (difficulty, length) still turn the whole: its income
    /// against <see cref="MatchOptions.CpRate"/>, the points it opens with against
    /// <see cref="MatchOptions.StartCp"/>, how fast its will runs out against
    /// <see cref="MatchOptions.MoraleRate"/>; and the men it opens with, at least (0: the match's
    /// <see cref="MatchOptions.OpeningStrength"/>; <see cref="None"/>: none, everything it has it raises). As it
    /// stands here the two sides are alike, which is the baseline.
    /// </summary>
    public sealed class Means
    {
        public double Income = 1, Purse = 1, Will = 1;
        public int Opening;

        /// <summary>An opening of no men at all.</summary>
        public const int None = -1;
    }

    public sealed class MatchOptions
    {
        public int Seed;
        public Plan Us = Plan.Ceiling;
        public Plan Vc = Plan.Ceiling;
        public int? MaxTicks;
        public MatchLength Length = MatchLength.Standard;

        /// <summary>
        /// The map's cover. Null lays it out from the seed, as the original
        /// did — which is what the parity check compares against. The game
        /// passes the map's own list, the one its geometry is built from.
        /// </summary>
        public IReadOnlyList<Cover> Cover;

        /// <summary>Part 2: grenades (PLAN §12.8). False is the parity baseline.</summary>
        public bool Frag;
        /// <summary>Part 2: squads pinned on the move pop smoke (PLAN §12.8). False is the parity baseline.</summary>
        public bool SquadSmoke;
        /// <summary>Part 2: orders that stand, broken squads that hold, men who keep their places (Drill). False is the parity baseline.</summary>
        public bool Drill;
        /// <summary>Part 2: files, places in cover, the stand-off, the assault, melee, levers (Fieldcraft). False is the parity baseline.</summary>
        public bool Fieldcraft;
        /// <summary>Part 2: a weapon to every man, a squad to every card, a distance to every fight (Arms). False is the parity baseline.</summary>
        public bool Arms;
        /// <summary>Part 2: squads that spot each other, fire only at what they have spotted, and react to contact (Senses). False is the parity baseline.</summary>
        public bool Senses;
        /// <summary>Part 2: fire down the lane, from a knee or flat, never on the move; rounds that land somewhere (Gunnery). False is the parity baseline.</summary>
        public bool Gunnery;
        /// <summary>Part 2: rounds counted, magazines and reloads, bursts, launcher rounds carried (Ammo). False is the parity baseline.</summary>
        public bool Ammo;
        /// <summary>Part 2: fire at first sight, bounds with half a squad firing, the cover a squad is standing in, a sniper's distance, fewer grenades (Tactics). False is the parity baseline.</summary>
        public bool Tactics;
        /// <summary>Part 2: men who differ, and luck in a firefight (Fortune). False is the parity baseline.</summary>
        public bool Fortune;
        /// <summary>Part 2: fire spread along the enemy's line and at the man likeliest to be hit, covering fire, a machine gun that traverses, an assault on an enemy who is beaten down (FireControl). False is the parity baseline.</summary>
        public bool FireControl;
        /// <summary>Part 2: the computer's side chooses where its squads go and what they are, plays its call-ins and pulls its levers (Commander). False is the parity baseline.</summary>
        public bool Commander;
        /// <summary>Part 2: a round that misses its man may hit the man beside him, and a burst is so many rounds (Ballistics). False is the parity baseline.</summary>
        public bool Ballistics;
        /// <summary>Part 2: a squad can be posted up high (the firebase's watchtower), and sees and shoots from there as nobody on the ground can (Vantage). False is the parity baseline.</summary>
        public bool Vantage;
        /// <summary>The map the match is played on: its bank and its posts (its cover is <see cref="Cover"/>, as ever). Null is the firebase.</summary>
        public MapDef Map;
        /// <summary>Part 2: a squad keeps together (a closer file, a lead man who waits, stragglers who run, no walking into a friend) and makes up its mind (Cohesion). False is the parity baseline.</summary>
        public bool Cohesion;
        /// <summary>Part 2: a man keeps the way he has gone down, gets up only for a move he can make now, and gathers pace and slows into his place (Bearing). False is the parity baseline.</summary>
        public bool Bearing;
        /// <summary>Part 2: a call-in takes time to arrive: the guns have to be laid, the jet has to get there (Inbound).</summary>
        public bool Inbound;
        /// <summary>
        /// Part 2: hand grenades are a card (GRENADES, on both sides' decks), thrown by the squad nearest where it is
        /// placed, and a player's men throw none of their own (FragCard). The computer's side throws as it did.
        /// </summary>
        public bool FragCard;
        /// <summary>Part 2: a mortar fires only once it is set up, and is packed up before it moves (Emplace).</summary>
        public bool Emplace;
        /// <summary>Part 2: sappers and engineers carry satchel charges, and breach the positions they burst in (Satchel).</summary>
        public bool Satchel;
        /// <summary>Part 2: a structure can be broken: the watchtower falls to rockets, mortars, charges, shells and bombs (Destruction).</summary>
        public bool Destruction;
        /// <summary>Part 2 rule: the medevac's helicopter can be brought down by a rocket as it comes in (<see cref="Sim.Shootdown"/>; with Inbound). Off is the baseline.</summary>
        public bool Shootdown;
        /// <summary>Part 2: a man in a river swims (slow, cannot fire, easily hit), and its bridge can be brought down and rebuilt (Water). Nothing on a map without one.</summary>
        public bool Water;
        /// <summary>Part 2: the higher ground tells: shooting up at it hits less often, down from it a little more (Heights). Nothing on a flat map.</summary>
        public bool Heights;
        /// <summary>
        /// Part 2: the air strike is bombs and then napalm, costs StrikeCost, and destroys what is in its path (<see
        /// cref="Sim.Strike"/>; with Inbound). Off is the strike as it was.
        /// </summary>
        public bool Strike;
        /// <summary>Part 2: men take cover near them, advance in rushes and spread their fire (<see cref="Sim.Soldiering"/>). Off is the baseline.</summary>
        public bool Soldiering;
        /// <summary>Part 2: cover faces the enemy's end of the lane; from the flank it is worth less, and a man killed from there costs more (<see cref="Sim.Flank"/>). Off is the baseline.</summary>
        public bool Flank;
        /// <summary>Part 2: a squad leader's death costs more, and the radio man's slows his side's call-ins (<see cref="Sim.Shock"/>). Off is the baseline.</summary>
        public bool Shock;
        /// <summary>Part 2: half the rockets that hit a medevac do not bring it down: it limps home (<see cref="Sim.Shootdown"/>; with Shootdown). Off is the baseline.</summary>
        public bool Airframe;
        /// <summary>Part 2 rule: the Americans' squads come in by helicopter to the map's LZ (<see cref="Sim.AirCav"/>; with Inbound, on a map with an LZ). Off is the baseline.</summary>
        public bool AirCav;
        /// <summary>Part 2 rule: the M113, a carrier with a .50 cal that men shelter behind (<see cref="Sim.Armour"/>). Off is the baseline.</summary>
        public bool Armour;
        /// <summary>Part 2: a man with no place in a trench goes on its lip, not to its end (<see cref="Sim.Spread"/>; with Fieldcraft). Off is the baseline.</summary>
        public bool Spread;
        /// <summary>Part 2: a hill is climbed slower, its top sees further, and its crest hides what is behind it (<see cref="Sim.Slopes"/>). Nothing on a map without hills.</summary>
        public bool Slopes;
        /// <summary>Each side's doctrine: the ids of its perks (<see cref="Sim.Doctrine"/>), bought in a campaign. None is the match as it was.</summary>
        public string[] UsPerks, VcPerks;
        /// <summary>Each side's veterans waiting (<see cref="Sim.Campaign"/>): the first squad raised with a veteran's card is that squad. None is the match as it was.</summary>
        public List<Veteran> UsVeterans, VcVeterans;
        /// <summary>
        /// Part 2: one mind decides, for a squad and its men, where to be and how to get there, in place of the rules
        /// stacked on each other since playtest 5 (<see cref="Sim.Mind"/>; with Senses and Fieldcraft). Off is the match as
        /// it was.
        /// </summary>
        public bool Mind;
        /// <summary>
        /// Part 2: a squad in contact fights on line, its two fire teams side by side, its file opens on the march, and
        /// nobody fires through his own man (<see cref="Sim.Formation"/>; with the mind). Off is the baseline.
        /// </summary>
        public bool Formation;
        /// <summary>Part 2: men see each other from further off, and a squad keeps an enemy in sight longer (<see cref="Sim.Senses"/>; with Senses). Off is the baseline.</summary>
        public bool Eyes;
        /// <summary>Part 2: with the enemy in sight and in reach a squad never moves all at once, and goes in by rushes, one half firing (<see cref="Sim.Mind"/>; with the mind). Off is the baseline.</summary>
        public bool Overwatch;
        /// <summary>
        /// Part 2: a rocket is fired at a carrier from further than at a man, a hull being a bigger mark than a man in a hole
        /// (<see cref="Sim.Armour.Target"/>, PLAN §12.111; with Armour). Off is the baseline.
        /// </summary>
        public bool Hulls;
        /// <summary>
        /// Part 2: the match is fought at night (a scenario's TimeOfDay, PLAN §12.117): a man is seen from NightSight of the
        /// way he would be by day, but a man who has just fired is seen from as far as ever, his muzzle flash giving him
        /// away (<see cref="Sim.Senses.Sight"/>; with Senses). Off is the baseline, and every match by day.
        /// </summary>
        public bool Night;
        /// <summary>
        /// Part 2: the player may take one of his own men and walk him himself, and have his squad keep with him (<see
        /// cref="Sim.Possess"/>, PLAN §12.107). With nobody taken, nothing in a match moves: it is on in the game.
        /// </summary>
        public bool Possess;
        /// <summary>
        /// Part 2: the walked man's rifle as a shooter has it (<see cref="Sim.Possess.Chance"/>, PLAN §12.169): with the
        /// crosshair steady on a man he is hit nearly always; a man in cover shows less of himself, which is a smaller mark,
        /// not a coin thrown. With Possess. Nobody walked, nothing moves: it is on in the game.
        /// </summary>
        public bool Marksman;
        /// <summary>
        /// Part 2: the walked man moves as a player wants (<see cref="Sim.Possess.Move"/>, PLAN §12.169): a run that is a run,
        /// slower down the sights, up off the ground sooner, and his own men out of his way rather than he round them. With
        /// Possess. Nobody walked, nothing moves: it is on in the game.
        /// </summary>
        public bool Stride;
        /// <summary>
        /// Part 2: a man faces a way and sees that way best, and hears what is near him: a step, a run, a shot. The man the
        /// player walks, by himself, is noticed for himself, by how he moves and by where they are looking
        /// (<see cref="Sim.Hearing"/>, PLAN §12.200; with Senses). Off is the baseline.
        /// </summary>
        public bool Hearing;
        /// <summary>Part 2: a squad come at from its flank turns men to face it, and they fire back (<see cref="Sim.Refuse"/>; with Hearing, Fieldcraft and the mind). Off is the baseline.</summary>
        public bool Refuse;
        /// <summary>
        /// Part 2: the man the player walks is in the lane he stands in, not his squad's, and his squad "on me" comes over with
        /// him, round by the stairs where there is a wall (<see cref="Sim.Crossing"/>; with Possess). Off is the baseline.
        /// </summary>
        public bool Crossing;
        /// <summary>
        /// Part 2: nobody shuffles to and fro between two rules, and no squad stands for good where it means to leave
        /// (<see cref="Sim.Settle"/>, PLAN §12.201; with Spread and the mind). Off is the baseline.
        /// </summary>
        public bool Settle;
        /// <summary>
        /// Part 2: under fire each man looks after himself: he takes a free place in cover by him, stays down until he can go, and
        /// gets down when he is pinned (<see cref="Sim.Nook"/>, PLAN §12.202; with Settle and the mind). Off is the baseline.
        /// </summary>
        public bool Nook;
        /// <summary>
        /// Part 2: men get away from a grenade that comes down by them, sooner if they saw it thrown (<see cref="Sim.Scatter"/>,
        /// PLAN §12.203; with Hearing, Bearing and Fieldcraft). Off is the baseline.
        /// </summary>
        public bool Scatter;
        /// <summary>
        /// Part 2: men go round a carrier, and nobody's place is under one (<see cref="Sim.Skirt"/>, PLAN §12.204; with Armour,
        /// Settle and the mind). Off is the baseline.
        /// </summary>
        public bool Skirt;
        /// <summary>
        /// Part 2: a man fires at the one he can hit, whichever lane he is in: the much better mark in the next one comes before the
        /// one he can hardly hit in his own (<see cref="Sim.FireControl.Pick"/>, PLAN §12.205; with FireControl, Gunnery and Senses).
        /// Off is the baseline.
        /// </summary>
        public bool Across;
        /// <summary>
        /// Part 2: the man the player walks sees a booby trap before he is in it, if he goes slowly, and what he has seen catches
        /// nobody (<see cref="Sim.Pointman"/>, PLAN §12.206; with Possess). Nobody walked, nothing moves: it is on in the game.
        /// </summary>
        public bool Pointman;
        /// <summary>
        /// Part 2: the man the player walks throws a stone, and the enemy looks where it comes down, and goes to see (<see
        /// cref="Sim.Stones"/>, PLAN §12.207; with Hearing and Possess). Nobody walked, nothing moves: it is on in the game.
        /// </summary>
        public bool Stones;
        /// <summary>
        /// Part 2: a hillside in terraces, a lane on each, the walls between them climbed only at their stairs and not seen
        /// through (<see cref="Sim.Terraces"/>, PLAN §12.151). Nothing on a map without them: it is on in the game.
        /// </summary>
        public bool Terraces;
        /// <summary>Part 2: rocks stop sight and rounds, bamboo stops sight (<see cref="SightScreens"/>, PLAN §12.151). Nothing on a map without them.</summary>
        public bool Screens;
        /// <summary>Part 2: a belt of undergrowth across each lane at the jungle's end, so the two ends are not seen from each
        /// other (the owner, 2026-12-25; PLAN §12.190). Needs Screens; nothing on a map without belts.</summary>
        public bool Belts;
        /// <summary>Part 2: a morning mist; men seen at MistSight of the way, a muzzle flash as far as ever (a scenario's Weather "mist"; with Senses).</summary>
        public bool Mist;
        /// <summary>Part 2: squads muster at the ground their side holds and at its caves (<see cref="Sim.Rally"/>; on a map that musters forward, MapDef.Rally).</summary>
        public bool Rally;
        /// <summary>The muster's clock, ticks between the computer's musters, and the most men a side may have alive. The baseline's: Tune.ReinforceEvery, Tune.ForceCap.</summary>
        public int MusterEvery = Tune.ReinforceEvery, ForceCap = Tune.ForceCap;
        /// <summary>
        /// With Vantage: the computer's side mans its own posts too (its machine gun or its sniper). Off in the
        /// game: measured, it takes a Vietnamese player who buys line squads from 17 wins in 24 to 5 (PLAN §12.35).
        /// </summary>
        public bool ComputerPosts;

        /// <summary>Command points a second, each side, and what each starts with. The baseline's: 0.9 and nothing.</summary>
        public double CpRate = Tune.CpPerSecond, StartCp = 0;
        /// <summary>What a squad costs a side whose plan raises its own. The baseline's: 22.</summary>
        public double MusterCost = Tune.CpPerSquad;
        /// <summary>Men a side has on the map at the start, at least. The baseline's: 16.</summary>
        public int OpeningStrength = Tune.OpeningStrength;
        /// <summary>
        /// How fast will runs out, against the length setting's own rate. The settings were calibrated
        /// when a standard match ran 204 s; the tempo and the rules since have made it 128 s, and the
        /// game sets this so the lengths on the start screen are the lengths played. The baseline's: 1.
        /// </summary>
        public double MoraleRate = 1;
        /// <summary>What a scenario gives each side that it does not give the other. The baseline's: the two alike.</summary>
        public Means UsMeans = new Means(), VcMeans = new Means();
        /// <summary>Each side's cards, by id, where a scenario gives it fewer than its side has. Null: all of them.</summary>
        public string[] UsDeck, VcDeck;
        /// <summary>How the match is won. The baseline's: Standard.</summary>
        public MatchMode Mode;
        /// <summary>
        /// The side that comes on: it moves up while the other holds, in the opening of any match, and in a
        /// siege or an assault it is the one with something to take. The baseline's: the VC, who infiltrate
        /// while the Americans hold.
        /// </summary>
        public Side Attacker = Side.Vc;
        /// <summary>The clock of a siege or an assault, in seconds. When it runs out the defender has won.</summary>
        public double ClockSeconds;
        /// <summary>
        /// An assault's ground: the positions (cover ids) the attacker has to have, all at once. Null: the
        /// defender's last position in each lane (<see cref="Match.LastLine"/>).
        /// </summary>
        public int[] Objectives;
        /// <summary>
        /// The side a person is playing, if one is: its plan raises no squads
        /// for it, because its points are his to spend. (Left to the plan, a
        /// player's side bought a squad for him every time he reached 22: he
        /// could never save for a card that cost more, and men he had not
        /// asked for kept arriving.) Null: both sides raise their own.
        /// </summary>
        public Side? Player;
    }

    public sealed class MatchResult
    {
        public Side? Winner;
        public string Reason;
        public int Ticks;
        public double Seconds;
        public double[] Morale;
        public int[] Casualties;
        public double[] MoraleLostToCasualties;
        public double[] MoraleLostToGround;
        /// <summary>Count of every event kind that fired, for §9 finding 5.</summary>
        public Dictionary<EventKind, int> EventCounts;
        /// <summary>Kills made by grenade blasts (MatchOptions.Frag): each blast's kills follow it in the log.</summary>
        public int GrenadeKills;
    }

    /// <summary>
    /// The match: setup, the tick, and the win conditions.
    ///
    /// A match is a pure function of (seed, plans, commands). Nothing here
    /// reads a clock, a frame time or the engine. The view steps it at a fixed
    /// 20 Hz and interpolates between ticks.
    ///
    /// §9 finding 4 is why every ending is in one function with a stated
    /// reason: in the 2D game three separate rules silently made two missions
    /// unwinnable, lost 0 times in 24 before anyone found it.
    ///
    /// Ported line for line from the TypeScript original, in its evaluation
    /// order — including the order of random draws inside what were object
    /// literals there — because <c>tools/parity</c> checks this against the
    /// original tick by tick, and a single draw out of place is a different
    /// match from that tick on.
    /// </summary>
    public static class Match
    {
        public static readonly Side[] Sides = { Side.Us, Side.Vc };

        public static double LengthScale(MatchLength l) => l switch
        {
            MatchLength.Skirmish => Tune.LengthSkirmish,
            MatchLength.Long => Tune.LengthLong,
            _ => Tune.LengthStandard,
        };

        /// <summary>"us" / "vc", as the original's endings name them.</summary>
        public static string Name(Side s) => s == Side.Us ? "us" : "vc";

        // --- setup -------------------------------------------------------------

        internal static Squad SpawnSquad(SimState st, Side side, int lane, double x, Rng rng,
                                         int? size = null, string card = null)
        {
            // Arms: the squad its card names, or the one the side raises next by itself.
            Kit kit = st.Arms ? ((card != null ? Arms.For(card) : null) ?? Arms.Raised(st, side)) : null;
            if (kit != null) size = kit.Men.Length;
            var sq = new Squad
            {
                Id = st.NextSquadId++, Side = side, Order = Order.Advance,
                AnchorX = x, AnchorZ = st.Lanes[lane], Lane = lane,
                Held = 0, Target = -1, Bounding = false, PlayerOrder = null,
            };
            st.Squads.Add(sq);
            if (kit != null) { sq.Reach = kit.Reach; sq.Assaults = kit.Assaults; sq.Card = kit.Card; }
            // Tactics: a sniper fights from inside a rifle's long shot, where he can be kept down, not from beyond everything.
            if (st.Tactics && kit != null && !kit.Assaults && kit.Men[0] == Weapon.Sniper) sq.Reach = Tune.SniperReach;
            if (st.Fieldcraft) Fieldcraft.Raised(st, sq);
            int n = size ?? rng.Int(Tune.SquadMin, Tune.SquadMax + 1);
            double dir = Combat.Advance(st, side);
            for (int i = 0; i < n; i++)
            {
                // Draw order as the original's object literal: z, then cooldown.
                double mx = x - dir * i * Tune.SlotGap;
                double mz = st.Lanes[lane] + rng.Range(-1.2, 1.2);
                if (st.Fieldcraft) { mx = Fieldcraft.SpawnX(x, dir, i, n, st.HalfLength); mz = Fieldcraft.SpawnZ(st, sq, i); }
                int cd = rng.Int(0, Tune.Cooldown);
                st.Men.Add(new Man
                {
                    Id = st.NextManId++, Squad = sq.Id, Side = side,
                    X = mx, Z = mz, Alive = true, Pin = 0, Posture = Posture.Standing,
                    Cooldown = cd, Cover = -1, Dwell = 0,
                    // The Americans are visible; the VC are concealed until
                    // they fire or are found.
                    // (Senses: nobody is seen until an enemy squad has him in sight.)
                    Seen = side == Side.Us && !st.Senses,
                    Veterancy = 0, DiedAt = -1,
                    Rank = i,
                    Weapon = kit != null ? kit.Men[i] : Weapon.Rifle,
                    Grenades = Tactics.Grenades(st, kit != null ? kit.Men[i] : Weapon.Rifle),
                });
                if (st.Ammo) Ammo.Issue(st, st.Men[st.Men.Count - 1]);
                if (st.Fortune) Fortune.Issue(st, st.Men[st.Men.Count - 1]);
                // Shock: its lead man leads it (a squad of one has nobody to lead).
                if (st.Shock && i == 0 && n > 1) st.Men[st.Men.Count - 1].Leader = true;
            }
            // Campaign: a veteran squad of this card waiting is this one.
            if (st.Veterans != null && sq.Card != null) Campaign.Muster(st, side, sq.Card, st.Men.Count - n, n);
            // Tactics: the anchor a leash ahead of the lead man. (At the lead man, the file closed up at half its
            // marching distance, every man behind him waited for his place to come past: the last of five stood
            // five and a half seconds at the map's edge.)
            if (st.Tactics && st.Fieldcraft) sq.AnchorX = Fieldcraft.SpawnX(x, dir, 0, n, st.HalfLength) + dir * Tune.AnchorLeash;
            st.Events.Add(new SimEvent { Kind = EventKind.SquadSpawned, Tick = st.Tick, Side = side, Id = sq.Id });
            return sq;
        }

        public static SimState Create(MatchOptions opts)
        {
            var rng = new Rng(opts.Seed);
            var st = new SimState
            {
                Tick = 0, Phase = Phase.Opening, ContactTick = -1,
                MoraleScale = LengthScale(opts.Length) * opts.MoraleRate,
                Frag = opts.Frag,
                SquadSmoke = opts.SquadSmoke,
                Drill = opts.Drill,
                Fieldcraft = opts.Fieldcraft,
                Arms = opts.Arms,
                Senses = opts.Senses,
                Gunnery = opts.Gunnery,
                Ammo = opts.Ammo,
                Tactics = opts.Tactics,
                Fortune = opts.Fortune,
                FireControl = opts.FireControl,
                Commander = opts.Commander,
                Ballistics = opts.Ballistics,
                Vantage = opts.Vantage,
                Cohesion = opts.Cohesion,
                Bearing = opts.Bearing,
                Inbound = opts.Inbound,
                FragCard = opts.FragCard,
                Emplace = opts.Emplace,
                Satchel = opts.Satchel,
                Destruction = opts.Destruction,
                Shootdown = opts.Shootdown && opts.Inbound,
                Water = opts.Water,
                Heights = opts.Heights,
                Strike = opts.Strike && opts.Inbound,
                Soldiering = opts.Soldiering,
                Flank = opts.Flank,
                Shock = opts.Shock,
                Doctrine = Sim.Doctrine.Table(opts.UsPerks, opts.VcPerks),
                Veterans = (opts.UsVeterans?.Count ?? 0) + (opts.VcVeterans?.Count ?? 0) == 0 ? null
                    : new[] { new List<Veteran>(opts.UsVeterans ?? new List<Veteran>()), new List<Veteran>(opts.VcVeterans ?? new List<Veteran>()) },
                Airframe = opts.Airframe && opts.Shootdown && opts.Inbound,
                Slopes = opts.Slopes,
                AirCav = opts.AirCav && opts.Inbound && !double.IsNaN((opts.Map ?? Maps.FirebaseTwoLanes).Lz),
                Armour = opts.Armour && opts.Arms,
                Spread = opts.Spread && opts.Fieldcraft,
                LzX = (opts.Map ?? Maps.FirebaseTwoLanes).Lz,
                Mind = opts.Mind && opts.Senses && opts.Fieldcraft,
                Formation = opts.Formation && opts.Mind && opts.Senses && opts.Fieldcraft,
                Eyes = opts.Eyes && opts.Senses,
                Overwatch = opts.Overwatch && opts.Mind && opts.Senses && opts.Fieldcraft,
                Hulls = opts.Hulls && opts.Armour && opts.Arms,
                Night = opts.Night && opts.Senses,
                Possess = opts.Possess,
                Marksman = opts.Marksman && opts.Possess,
                Stride = opts.Stride && opts.Possess,
                Hearing = opts.Hearing && opts.Senses,
                Refuse = opts.Refuse && opts.Hearing && opts.Mind && opts.Senses && opts.Fieldcraft,
                Crossing = opts.Crossing && opts.Possess,
                Settle = opts.Settle && opts.Spread && opts.Mind && opts.Senses && opts.Fieldcraft,
                Nook = opts.Nook && opts.Settle && opts.Spread && opts.Mind && opts.Senses && opts.Fieldcraft && opts.Gunnery,
                Scatter = opts.Scatter && opts.Hearing && opts.Senses && opts.Bearing && opts.Fieldcraft,
                Skirt = opts.Skirt && opts.Armour && opts.Settle && opts.Spread && opts.Mind && opts.Senses && opts.Fieldcraft,
                Across = opts.Across && opts.FireControl && opts.Gunnery && opts.Senses,
                Pointman = opts.Pointman && opts.Possess,
                Stones = opts.Stones && opts.Possess && opts.Hearing && opts.Senses,
                Mist = opts.Mist && opts.Senses,
                Rally = opts.Rally && (opts.Map ?? Maps.FirebaseTwoLanes).Rally,
                MusterEvery = opts.MusterEvery, ForceCap = opts.ForceCap,
                ComputerPosts = opts.Vantage && opts.ComputerPosts,
                CpRate = opts.CpRate, MusterCost = opts.MusterCost, Player = opts.Player,
                Mode = opts.Mode, Attacker = opts.Attacker,
                ClockTicks = opts.Mode == MatchMode.Standard ? 0 : (int)JsMath.Round(opts.ClockSeconds * Tune.TickHz),
            };
            // (A share of one is the value itself, to the bit: with the two sides alike nothing here has moved.)
            foreach (var side in Sides)
            {
                var has = side == Side.Us ? opts.UsMeans : opts.VcMeans;
                st.Cp[(int)side] = opts.StartCp * has.Purse;
                st.Income[(int)side] = has.Income;
                st.Will[(int)side] = has.Will;
                // Its cards: those the scenario names, and no others.
                var deck = side == Side.Us ? opts.UsDeck : opts.VcDeck;
                if (deck != null)
                    foreach (var card in Deck.For(side)) st.Barred[(int)side][card.Index] = Array.IndexOf(deck, card.Id) < 0;
                // GRENADES is in every deck when its rule is on, and in none when it is off.
                st.Barred[(int)side][Deck.Grenades(side).Index] = !opts.FragCard;
                // NAPALM (on the forest) is the Americans', with MatchOptions.Strike, on a map with a forest.
                if (side == Side.Us) st.Barred[(int)side][Deck.Find(side, "us-napalm").Index] = !(opts.Strike && opts.Inbound && (opts.Map ?? Maps.FirebaseTwoLanes).Forests.Length > 0);
                // M113 (MatchOptions.Armour): the Americans', where they do not come by helicopter, and in a deck that names it.
                if (side == Side.Us)
                {
                    var m113 = Deck.Find(side, Armour.Card);
                    bool flies = opts.AirCav && opts.Inbound && !double.IsNaN((opts.Map ?? Maps.FirebaseTwoLanes).Lz);
                    st.Barred[(int)side][m113.Index] = !(opts.Armour && opts.Arms && !flies) || (deck != null && Array.IndexOf(deck, Armour.Card) < 0);
                }
            }
            // A fork reads the parent's state without drawing from it.
            if (opts.Frag || opts.Arms || opts.FragCard || opts.Satchel || opts.Destruction) st.FragRng = rng.Fork("frag");
            if (opts.Gunnery) st.GunRng = rng.Fork("gunnery");
            if (opts.Fortune) st.LuckRng = rng.Fork("fortune");
            if (opts.Commander) st.CommandRng = rng.Fork("commander");
            if (opts.Shootdown && opts.Inbound) st.ShootRng = rng.Fork("shootdown");
            if (st.AirCav) st.LiftRng = rng.Fork("aircav");
            var map = opts.Map ?? Maps.FirebaseTwoLanes;
            (st.BankZ, st.BankHeight, st.BankPhase) = map.Bank();
            // Its lanes, and the banks between them beyond the first (a map of three lanes has two).
            st.Lanes = map.Lanes;
            st.MoreBanks = map.MoreBanks();
            if (opts.Vantage) st.Posts = map.PostList();
            if (opts.Water) Water.Lay(st, map);
            if (opts.Heights) foreach (var s in map.Steps) st.Steps.Add(s);
            // (Its hills, for the higher ground and for climbing: none on a flat map.)
            if (opts.Heights || opts.Slopes) foreach (var h in map.Hills) st.Hills.Add(h.Clone());
            // Terraces: its lanes' heights and the walls between them; Screens: its rocks and bamboo; Rally: its caves.
            if (opts.Terraces) { st.LaneRise = map.LaneRise; foreach (var w in map.Walls) st.Walls.Add(w.Clone()); }
            if (opts.Screens) foreach (var s in map.Screens) if (!s.Belt || opts.Belts) st.Screens.Add(s.Clone());
            if (st.Rally) foreach (var k in map.Caves) st.Caves.Add(k.Clone());
            if (st.Strike) foreach (var f in map.Forests) st.Forests.Add(new Forest { X0 = f.X0, X1 = f.X1, Z0 = f.Z0, Z1 = f.Z1 });
            // Where each side's front starts: at its own end (MapDef.UsEast: a map may have the Americans in the east).
            st.UsSign = (opts.Map ?? Maps.FirebaseTwoLanes).UsEast ? -1 : 1;
            st.HalfLength = (opts.Map ?? Maps.FirebaseTwoLanes).HalfLength;
            st.Front[(int)Side.Us] = -st.UsSign * st.HalfLength * 0.6;
            st.Front[(int)Side.Vc] = st.UsSign * st.HalfLength * 0.6;

            // A fork reads the parent's state without drawing from it, so this
            // is the same whether or not the map supplies its own cover.
            var coverRng = rng.Fork("cover");
            var cover = opts.Cover != null
                ? opts.Cover.Select(c => c.Clone()).ToList()
                : CoverLayout(coverRng);
            for (int i = 0; i < cover.Count; i++) cover[i].Id = i;
            st.Cover.AddRange(cover);

            // Fortune: the lane the match opens in is drawn, the same for both sides, so that they meet in it.
            int opens = Fortune.OpeningLane(st);
            foreach (var side in Sides)
            {
                var has = side == Side.Us ? opts.UsMeans : opts.VcMeans;
                int strength = has.Opening > 0 ? has.Opening : has.Opening == Means.None ? 0 : opts.OpeningStrength;
                int placed = 0, lane = opens;
                while (placed < strength)
                {
                    double x = st.Front[(int)side] + Combat.Advance(st, side) * rng.Range(-6, 6);
                    var sq = SpawnSquad(st, side, lane % st.Lanes.Length, x, rng);
                    placed += Squads.Roster(st, sq.Id).Count;
                    lane++;
                    // Senses: the side that opens holding opens in its positions.
                    if (st.Senses && st.Fieldcraft && side != st.Attacker && (side == Side.Us ? opts.Us : opts.Vc).UseCover) Senses.Settle(st, sq);
                }
            }
            // An assault's ground: the positions it was given, or the defender's last in each lane.
            if (st.Mode == MatchMode.Assault) st.Objectives = opts.Objectives != null ? (int[])opts.Objectives.Clone() : LastLine(st, Combat.Other(st.Attacker));
            return st;
        }

        /// <summary>
        /// A side's position in each lane, counted from its own end of the map: its last (back = 0), the one
        /// before it (1), and so on. Cover ids, a lane each; a lane with none that far back is left out.
        /// </summary>
        public static int[] LastLine(SimState st, Side side, int back = 0) => LastLine(st.Cover, side, back, st.UsSign, st.Lanes);

        /// <param name="usSign">Which way the Americans advance on the map (SimState.UsSign): +1 from the west.</param>
        /// <param name="lanes">The map's lanes (MapDef.Lanes): the firebase's if none are given.</param>
        public static int[] LastLine(IReadOnlyList<Cover> cover, Side side, int back = 0, double usSign = 1, double[] lanes = null)
        {
            lanes ??= Tune.Lanes;
            var line = new List<int>();
            double dir = (side == Side.Us ? 1 : -1) * usSign;
            var inLane = new List<Cover>();
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                inLane.Clear();
                foreach (var c in cover) if (Math.Abs(c.Z - lanes[lane]) <= 4.5) inLane.Add(c);
                // From the side's own end: the Americans' is the west, the least x.
                inLane.Sort((a, b) => (a.X * dir).CompareTo(b.X * dir));
                if (back < inLane.Count) line.Add(inLane[back].Id);
            }
            return line.ToArray();
        }

        /// <summary>An assault's ground is taken: every position it is for is the attacker's, at once.</summary>
        public static bool Taken(SimState st)
        {
            if (st.Objectives.Length == 0) return false;
            foreach (int id in st.Objectives)
                if (id < 0 || id >= st.Cover.Count || st.Cover[id].Owner != st.Attacker) return false;
            return true;
        }

        /// <summary>Seconds left on a siege's or an assault's clock; -1 with no clock.</summary>
        public static double ClockLeft(SimState st) => st.ClockTicks <= 0 ? -1 : Math.Max(0, st.ClockTicks - st.Tick) * Tune.Dt;

        /// <summary>Original squad sizes, for the break test.</summary>
        public static Dictionary<int, int> OriginalStrengths(SimState st)
        {
            var m = new Dictionary<int, int>();
            foreach (var sq in st.Squads) m[sq.Id] = Squads.Roster(st, sq.Id).Count;
            return m;
        }

        // --- the tick ------------------------------------------------------------

        /// <summary>
        /// Pick a squad's order: the whole of a side's tactical policy. It takes
        /// the side's own plan because the 2D game ran one shared policy for
        /// two sides with different toolkits, and one side never used its own.
        /// </summary>
        private static Order DecideOrder(SimState st, Squad sq, Plan plan,
                                         Dictionary<int, int> original, Combat.LaneIndex ix)
        {
            var live = Squads.Roster(st, sq.Id);
            if (live.Count == 0) return sq.Order;

            int n0 = original.TryGetValue(sq.Id, out int v) ? v : live.Count;
            if (plan.Withdraw)
            {
                // Already pulling back: rally once steadied, rather than
                // retreating off the map for the rest of the match.
                if (sq.Order == Order.Fallback)
                {
                    double pin = 0;
                    for (int i = 0; i < live.Count; i++) pin += live[i].Pin;
                    if (pin / live.Count < Tune.RallyPin) return Order.Advance;
                    return Order.Fallback;
                }
                if ((double)live.Count / Math.Max(1, n0) < Tune.SquadBreak) return Order.Fallback;
            }

            if (plan.Bound)
            {
                // The tactical heart: do not cross swept ground unless someone
                // is covering you. This branch once read "in cover ? hold :
                // bound", which sent the squad caught in the open with nobody
                // covering it *across* — the opposite of the rule.
                bool swept = Combat.LaneSwept(ix, sq.Side, sq.Lane);
                bool covered = Combat.HasCoveringFire(ix, sq.Side, sq.Lane, sq.Id);
                if (swept && !covered) return Order.Hold;
                if (swept && covered) return Order.Bound;
            }

            // Held too long gets ranged in, so move on — even a defender has to
            // shift, which is what stops digging in being free.
            var c0 = Combat.CoverOf(st, live[0]);
            if (c0 != null && c0.RangedIn >= 0.85) return Order.Advance;
            if (!plan.Advance) return c0 != null ? Order.Hold : Order.Advance;
            return Order.Advance;
        }

        private static void MoveMan(SimState st, Man m, Squad sq, Slot slot, Plan plan)
        {
            // Part 2 (MatchOptions.Possess): the man the player has taken goes where he is steered.
            if (st.Possess && m.Held) { Possess.Move(st, m, sq, plan); return; }
            // Part 2 (MatchOptions.Scatter): a man by a grenade gets away from it, and does nothing else.
            if (Sim.Scatter.Move(st, m, sq, plan)) return;
            double dir = Combat.Advance(st, m.Side);
            m.Idle = Idle.No;
            // Water: in the river he swims, on to his place: no waiting his turn, no going to ground, no cover.
            bool swim = st.Water && Water.In(st, m);
            // Strike: in fire, he runs out of it: nothing else, no waiting his turn, no going to ground.
            bool flee = st.Strike && Sim.Strike.Burning(st, m.X, m.Z) != null;

            // Posture, with one dwell where every input funnels through
            // (§9 finding 3).
            m.Dwell++;
            // Fieldcraft: climbing a parapet, and the enemy he is going for with his hands.
            bool climbing = false;
            Man quarry = null;
            if (st.Fieldcraft)
            {
                if (m.Vault > 0)
                {
                    m.Vault--; climbing = true;
                    // Bearing: over the parapet, he goes on: he does not wait his turn again on the far side of it.
                    if (st.Bearing && st.Gunnery) m.Wait = -1;
                }
                quarry = Fieldcraft.Quarry(st, m, sq);
                // Water: a man in the river does not go for anyone with his hands (nobody fights hand to hand in it): he
                // makes for the bank. (Going for one, he stopped a rifle's length from him, and the two stood in the water.)
                // (Across: but for one a stroke or two from him, now that they can fight there.)
                if (flee || swim && !(st.Across && quarry != null && Combat.Dist(m, quarry) < Tune.ChargeRange * 0.5)) quarry = null;
            }
            // Hearing: a man gone to see what his squad heard makes for that, not for his place.
            bool seeks = st.Hearing && Hearing.Out(m) && quarry == null && !swim && !flee;
            if (seeks) slot = Hearing.Spot(st, sq, m);
            // Always the slot. Cover is reached by moving the anchor.
            double tx = slot.X, tz = slot.Z;
            // (Senses: a squad falling back to a strongpoint runs to its places in it, not twelve metres.)
            if (sq.Order == Order.Fallback && !st.Mind && !(st.Senses && st.Fieldcraft && sq.Target >= 0)) tx = m.X - dir * 12;
            if (quarry != null)
            {
                // To within a rifle's length of him, and no further.
                double qx = quarry.X - m.X, qz = quarry.Z - m.Z, qd = JsMath.Hypot(qx, qz);
                double reach = Math.Max(0, qd - 1.2);
                tx = qd > 0 ? m.X + qx / qd * reach : m.X;
                tz = qd > 0 ? m.Z + qz / qd * reach : m.Z;
            }
            else if (st.Fieldcraft && !seeks && sq.Order != Order.Fallback && (!st.Mind || sq.Way == Way.March))
            {
                // His place is a few paces behind him: the file comes up to him. (Mind: on the march; a place in cover
                // behind him he goes back to.)
                double behind = (m.X - tx) * dir;
                // (Tactics: and waiting, he stands where he is. Following his file's line across the lane while
                // it came up to him, he shuffled a pace to one side and back.)
                // (Settle: but he does go back to a place in cover, and with his squad when it is the file that is going back.)
                if (behind > 0 && behind < Tune.FileWait && !(st.Settle && (slot.InCover || Sim.Settle.Back(st, sq, dir)))) { tx = m.X; if (st.Tactics) tz = m.Z; m.Idle = Idle.FileWait; }
            }
            // Tactics: in contact a squad moves by halves. It is the other half's turn: he stays where he is, down, and fires.
            if (st.Tactics && !st.Mind && quarry == null && !swim && !flee && Tactics.Waits(st, sq, m, tx, tz, slot.InCover)) { tx = m.X; tz = m.Z; m.Idle = Idle.OtherHalf; }
            // Mind: his half stays, down, and fires (its slot is where he is).
            if (st.Mind && quarry == null && Mind.Stays(st, sq, m)) m.Idle = Idle.OtherHalf;
            // Water: in the river, his place is out of it: he does not stop in it.
            if (swim && quarry == null) tx = Water.Out(st, sq, tx, dir);
            // (Soldiering: and a place a few centimetres up the bank is a pace up it: he stood at the water's edge, in it.)
            if (st.Soldiering && swim && quarry == null) tx = Sim.Soldiering.UpBank(st, sq, tx);
            // Strike: nobody goes into the fire, and a man in it gets out of it.
            if (st.Strike) tx = Sim.Strike.Short(st, m, tx, dir);
            // Soldiering: in contact he takes the cover by him; and with his squad holding, he does not wade the river to his place.
            bool covering = st.Soldiering && !st.Mind && quarry == null && !swim && !flee && Sim.Soldiering.Cover(st, m, sq, ref tx, ref tz);
            // Nook: the last few metres to the cover he found by him, as he is.
            bool nook = quarry == null && !swim && !flee && !seeks && Sim.Nook.Goes(st, m, JsMath.Hypot(tx - m.X, tz - m.Z));
            covering |= nook;
            if (st.Soldiering && quarry == null && !swim && !flee && !covering) tx = Sim.Soldiering.Shore(st, m, sq, tx, dir);
            // Bearing: down, he gets up only for a move he can make now; on his feet with his way barred, he does not stand there.
            bool sapper = st.Arms && sq.Reach <= Tune.Stalks && !m.Seen;
            if (st.Bearing && quarry == null && !sapper && !swim && !flee && !covering)
            {
                var why = st.Mind ? Sim.Nook.Waits(st, sq, m, tx, tz) : Bearing.WhyDown(st, sq, m, tx, tz, slot.InCover);
                if (why != Idle.No) { tx = m.X; tz = m.Z; m.Idle = why; }
                else if (!Sim.Settle.Squeezes(st, m) && Bearing.Balked(st, sq, m, tx, tz)) { tx = m.X; tz = m.Z; m.Idle = Idle.Blocked; }
            }
            // Settle: falling back, nobody turns round for his place in the file: he waits for the rest to come up with him.
            if (st.Settle && sq.Order == Order.Fallback && quarry == null && !swim && !flee && !slot.InCover && (tx - m.X) * dir > 0) { tx = m.X; tz = m.Z; m.Idle = Idle.FileWait; }
            // Skirt: nor under a carrier that is standing there. (Nor does he go at a man on the far side of one through it.)
            if (st.Skirt && !swim && !flee) Sim.Skirt.Out(st, m, dir, ref tx, ref tz);
            // Settle: and nobody stops on a man of his own side: he shifts over, as he is.
            bool shifts = st.Settle && quarry == null && !swim && !flee && !seeks && Sim.Settle.Room(st, sq, m, dir, ref tx, ref tz);
            if (shifts) m.Still = false;
            // Crossing: with a terrace's wall between him and his place, he goes round by its stairs.
            if (st.Crossing && st.Walls.Count > 0 && quarry == null) Crossing.Round(st, m, ref tx, ref tz);
            // (For the measures: where he is making for, every rule having had its say.)
            m.GoX = tx; m.GoZ = tz;
            // Skirt: and with a carrier on his way there he goes round it.
            if (st.Skirt) Sim.Skirt.Round(st, m, ref tx, ref tz);

            // Hearing: a squad "on me" goes as quietly as the man it keeps with. (Crossing: and as fast.)
            double with = 0;
            bool hushed = sq.OnMe && quarry == null && !swim && !flee && m.Pin < Tune.PinDrop && Possess.Quietly(st, sq, out with);

            var want = Posture.Standing;
            // Mind: how he carries himself is the mind's.
            if (st.Mind)
                want = Mind.Carry(st, m, sq, shifts ? 0 : JsMath.Hypot(tx - m.X, tz - m.Z), quarry != null,
                                  hushed || st.Arms && sq.Reach <= Tune.Stalks && !m.Seen && quarry == null && m.Pin < Tune.PinDrop);
            else if (m.Pin >= Tune.PinStop) want = Posture.Prone;
            else if (m.Pin >= Tune.PinDrop) want = Posture.Crouched;
            else if (sq.Order == Order.Hold && Combat.CoverOf(st, m) != null) want = Posture.Crouched;
            // Arms: sappers come up bent double while they are unseen, which is how they get inside a
            // rifle's reach (a crouching man is found at 16 m, a walking one at 26).
            else if (st.Arms && sq.Reach <= Tune.Stalks && !m.Seen && quarry == null && sq.Order != Order.Fallback) want = Posture.Crouched;
            // Senses: what the squad knows decides how its men carry themselves. With an enemy it is
            // dealing with, nobody stands unless he is running: a squad on the move runs, a man whose
            // place is a few paces off runs to it, and a man at his place is on a knee behind cover,
            // flat in the open, and flat behind a machine gun or a scope either way. Out of contact, a
            // squad paused in cover takes a knee in it.
            else if (st.Senses && st.Fieldcraft && quarry == null && sq.Order != Order.Fallback && (Senses.InContact(sq) || sq.Task != SquadTask.March))
            {
                double away = JsMath.Hypot(tx - m.X, tz - m.Z);
                bool gun = st.Arms && (m.Weapon == Weapon.M60 || m.Weapon == Weapon.Rpd || m.Weapon == Weapon.Sniper);
                bool there = away <= (m.Posture == Posture.Standing ? Tune.SetOff : Tune.KneelWithin);
                // (A squad on the move whose lead man was pinned stood behind him, upright, fifteen
                // metres from the enemy: a man with nowhere to go this second is down, whatever his squad is doing.)
                if (!there) want = Posture.Standing;
                else if (sq.Halted && (gun || m.Cover < 0)) want = Posture.Prone;
                else want = Posture.Crouched;
            }
            else if (st.Senses && st.Fieldcraft && quarry == null && sq.Order != Order.Fallback && sq.Halted
                     && JsMath.Hypot(tx - m.X, tz - m.Z) <= Tune.KneelWithin) want = Posture.Crouched;
            // Fieldcraft: a squad that has halted in contact goes to ground: a knee for a rifleman, flat
            // behind his gun for a machine-gunner or a sniper. On the march, or out of contact, they stand:
            // kneeling at every pause, a man changed posture twenty times a minute.
            else if (st.Fieldcraft && quarry == null && sq.Order != Order.Fallback && sq.Halted && sq.Gap < Tune.Contact)
            {
                double away = JsMath.Hypot(tx - m.X, tz - m.Z);
                bool gun = st.Arms && (m.Weapon == Weapon.M60 || m.Weapon == Weapon.Rpd || m.Weapon == Weapon.Sniper);
                want = away > Tune.KneelWithin ? Posture.Standing : gun && away <= Tune.SetOff ? Posture.Prone : Posture.Crouched;
            }
            // Gunnery: up to move, down when he has stopped; and nobody travels on a knee or flat
            // except a sapper coming up unseen.
            bool stalking = hushed || st.Arms && sq.Reach <= Tune.Stalks && !m.Seen && quarry == null && sq.Order != Order.Fallback && m.Pin < Tune.PinDrop;
            // (Mind: nor a man crawling to his place a few paces off.)
            if (st.Gunnery) want = Gunnery.Carry(st, m, sq, want, quarry != null, stalking || (nook && want != Posture.Standing) || (st.Mind && quarry == null && Mind.Crawls(st, m, sq, JsMath.Hypot(tx - m.X, tz - m.Z))), JsMath.Hypot(tx - m.X, tz - m.Z));
            // Bearing: and a man who is flat is not got onto a knee and put flat again.
            if (st.Bearing) want = Bearing.Keep(st, m, sq, want, quarry == null && sq.Order != Order.Fallback && !stalking && !(nook && m.Cover != m.PlaceCover));
            // Nook: and pinned on his feet, or falling back and not going this moment, he gets down.
            if (st.Nook && quarry == null) want = Sim.Nook.Knee(st, sq, m, Sim.Nook.Low(st, sq, m, want, JsMath.Hypot(tx - m.X, tz - m.Z)));
            // Spread: a man between two places in a trench is on a knee there.
            if (st.Spread) want = Spread.Kneel(st, m, want);
            // Water: a man in the river is upright in it, and at once.
            if (swim || flee) want = Posture.Standing;
            if (want != m.Posture && (m.Dwell >= Tune.PostureDwell || swim || flee))
            {
                // Gunnery: getting up to go, a man waits his turn, the lead man first: a squad does not rise as one.
                bool turn = true;
                if (st.Gunnery && !swim && want == Posture.Standing && quarry == null && sq.Order != Order.Fallback && m.Pin < Tune.PinDrop)
                {
                    if (m.Wait == 0) m.Wait = Gunnery.Stagger(m) > 0 ? Gunnery.Stagger(m) : -1;
                    if (m.Wait > 0) { if (--m.Wait == 0) m.Wait = -1; turn = false; }
                }
                if (turn)
                {
                    m.Before = m.Posture;
                    m.Posture = want;
                    m.Dwell = 0;
                }
            }

            // Pinned men drop, shoot less and stop advancing. He still has to be
            // placed in whatever he is lying behind, so only movement is skipped.
            // (Soldiering: pinned in the open by cover, he crawls to it.)
            bool pinnedDown = m.Pin >= Tune.PinDrop && sq.Order != Order.Fallback && !swim && !flee && !covering;
            double wasX = m.X, wasZ = m.Z;
            bool stepped = false, waited = false;
            // Gunnery: getting to his feet takes its time, and a man who is down stays where he is.
            // (Mind: and a man down a few paces from his place crawls to it.)
            bool crawls = shifts || st.Mind && quarry == null && !swim && !flee && Mind.Crawls(st, m, sq, JsMath.Hypot(tx - m.X, tz - m.Z));
            bool held = st.Gunnery && !swim && !flee && !(covering && m.Posture != Posture.Standing) && !crawls && (m.Posture == Posture.Standing ? m.Dwell < Gunnery.RiseTicks(m.Before) : !stalking);
            if (!pinnedDown && !climbing && !held)
            {
                double speed = Tune.Speed(m.Posture);
                if (st.Gunnery && m.Posture == Posture.Standing) speed = Gunnery.Pace(sq);
                // Doctrine: a side that hustles.
                speed *= Doctrine.Pace(st, m.Side, sq);
                double dx = tx - m.X, dz = tz - m.Z;
                double d = JsMath.Hypot(dx, dz);
                // Cohesion: a man left behind runs to his place.
                if (st.Cohesion && m.Posture == Posture.Standing && quarry == null && !seeks && d > Tune.RejoinBeyond) speed = Math.Max(speed, Tune.SpeedRush);
                // (Crossing: "on me", as fast as the man he keeps with, and a little more.)
                if (st.Crossing && with > 0 && (hushed || m.Posture == Posture.Standing && d > Tune.OnMeLag)) speed = Math.Max(speed, with * Tune.OnMePace);
                // Water: swimming, a third of a walk.
                if (swim) speed = Tune.SpeedWalk * Tune.SwimPace;
                // Strike: out of the fire at a run.
                else if (flee) speed = Tune.SpeedRush;
                // Slopes: up a hill, slower the steeper.
                if (st.Slopes && !swim && st.Hills.Count > 0 && d > 1e-9) speed *= Slopes.Pace(st.Hills, m.X, m.Z, dx / d, dz / d);
                // With drill a man close enough to his place stays put (falling back, he always moves).
                // Fieldcraft: and once at rest he stays at rest until his place has moved a good pace off,
                // then goes all the way to it: no shuffling a step at a time after a slot that drifts.
                double slack = (st.Drill || st.Fieldcraft) && sq.Order != Order.Fallback && quarry == null ? Tune.DrillSlack : 0.05;
                if (st.Fieldcraft && sq.Order != Order.Fallback && quarry == null)
                {
                    slack = m.Still ? Tune.SetOff : Tune.Arrive;
                    // Gunnery: up with a squad that is moving, he keeps its pace. (Stopping when he
                    // reached his place and setting off again when it was a pace ahead, a marching man
                    // walked a second and stood two thirds of one, all the way up the lane.)
                    if (st.Gunnery && !sq.Halted && sq.Order != Order.Hold && d <= Tune.SetOff) slack = 0.02;
                    // (Nook: a pace from it is not in it.)
                    if (nook && m.Cover != m.PlaceCover) slack = Tune.Arrive;
                    m.Still = d <= slack;
                }
                else m.Still = false;
                // Water: in the river nobody is near enough his place to stay where he is.
                if (swim || flee) { slack = 0.05; m.Still = false; }
                // Gunnery: on his feet and at rest, he sets off in his turn too (one already up waits no longer).
                bool waiting = false;
                if (st.Gunnery && !swim && !flee && d > slack && quarry == null && sq.Order != Order.Fallback)
                {
                    if (m.Wait == 0 && m.Rest >= Tune.RestToKneel) m.Wait = Gunnery.Stagger(m) > 0 ? Gunnery.Stagger(m) : -1;
                    if (m.Wait > 0) { if (--m.Wait == 0) m.Wait = -1; waiting = true; }
                }
                // Emplace: a mortar that is set up is taken down before it goes anywhere.
                if (d > slack && !waiting && st.Emplace && Emplace.Packing(st, m)) waiting = true;
                waited = waiting && d > slack;
                if (d > slack && !waiting)
                {
                    stepped = true;
                    // Bearing: he gathers pace, and slows into his place.
                    double stepLen = st.Bearing && !swim ? Bearing.Stride(m, speed, d) : Math.Min(d, speed * Tune.Dt);
                    // (Senses: men running to their places in the strongpoint behind go round each other too.)
                    // (Water: not in the river, where they get past each other as they can, and nobody waits.)
                    // (Settle: nor a man who has waited long enough for the men in his way, till he is a pace from his place.)
                    if (st.Fieldcraft && !swim && (sq.Order != Order.Fallback || (st.Senses && sq.Target >= 0)) && !shifts && !(Sim.Settle.Squeezes(st, m) && (d > Tune.SetOff + 0.7 || st.Nook && !Sim.Nook.Full(st, m, tx, tz))))
                    {
                        double nx = m.X + (dx / d) * stepLen, nz = m.Z + (dz / d) * stepLen;
                        bool blocked = Fieldcraft.Clear(st, m, ref nx, ref nz, stepLen);
                        // Senses: a friend is on the spot he is a pace from (his squad's lead man, pinned
                        // where the squad's next place is): he waits beside him. Sliding round him to a
                        // place he could not take, he swung about sixty times a minute.
                        if (blocked && st.Senses && quarry == null && d <= Tune.SetOff + 0.7) { nx = m.X; nz = m.Z; m.Still = true; }
                        // Bearing: going round a man he loses pace, and gathers it again.
                        if (blocked && st.Bearing) m.Pace = Math.Min(m.Pace, JsMath.Hypot(nx - m.X, nz - m.Z) / Tune.Dt);
                        m.X = nx; m.Z = nz;
                    }
                    else
                    {
                    m.X += (dx / d) * stepLen;
                    m.Z += (dz / d) * stepLen;
                    }
                }
                m.X = Math.Max(-st.HalfLength, Math.Min(st.HalfLength, m.X));
            }
            // Terraces: nobody goes up or down a wall but at its stairs.
            if (st.Walls.Count > 0) Terraces.Keep(st, m, wasX, wasZ);
            // Armour: nobody walks into a carrier, and a carrier that comes onto a man puts him off its side.
            if (st.Armour) Armour.Keep(st, m, wasX, wasZ);
            m.Rest = m.X != wasX || m.Z != wasZ ? 0 : m.Rest + 1;
            if (st.Bearing && m.Rest > 0) m.Pace = 0;
            // (For the measures: why he did not step.)
            if (m.Rest == 0) m.Idle = Idle.No;
            else if (pinnedDown) m.Idle = Idle.Pinned;
            else if (climbing) m.Idle = Idle.Climbing;
            else if (held) m.Idle = m.Posture == Posture.Standing ? Idle.Rising : m.Idle == Idle.No ? Idle.Down : m.Idle;
            else if (m.Idle == Idle.No) m.Idle = stepped ? Idle.Blocked : waited ? Idle.HisTurn : Idle.AtPlace;
            if (st.Settle) Sim.Settle.Count(st, m, m.Rest > 0 && m.Idle == Idle.Blocked);
            // (On his way: his turn is spent, and he waits again the next time his squad stops and goes.)
            if (m.Rest == 0 && m.Wait < 0) m.Wait = 0;
            Squads.PushTrail(m);
            TakeCover(st, m, plan, swim);
        }

        /// <summary>
        /// Which cover a man is in now he has moved, and the climb into a trench or out of it that changes it (and the
        /// events): for every man every tick, pinned or not, after his step (MoveMan; Possess.Move for a man the player walks).
        /// </summary>
        internal static void TakeCover(SimState st, Man m, Plan plan, bool swim)
        {
            // Cover, for every man every tick, pinned or not. This once sat
            // after an early return taken by exactly the men being shot at, so
            // cover was never applied in the one moment it mattered: it cut
            // casualties by 3% where it should have cut them by about 25.
            int was = m.Cover;
            m.Cover = -1;
            if (plan.UseCover && !swim)
            {
                for (int i = 0; i < st.Cover.Count; i++)
                {
                    bool inside = st.Fieldcraft ? Fieldcraft.In(m.X, m.Z, st.Cover[i]) : Combat.InCover(m.X, m.Z, st.Cover[i]);
                    if (inside) { m.Cover = st.Cover[i].Id; break; }
                }
            }
            if (st.Fieldcraft && m.Cover != was)
            {
                // Into a trench or out of one is a climb.
                bool into = m.Cover >= 0 && Fieldcraft.Dug(st.Cover[m.Cover]);
                bool outOf = was >= 0 && Fieldcraft.Dug(st.Cover[was]);
                if (into || outOf)
                {
                    m.Vault = Gunnery.VaultTicks(st, into, m);
                    st.Events.Add(new SimEvent
                    {
                        Kind = into ? EventKind.VaultIn : EventKind.VaultOut,
                        Tick = st.Tick, Side = m.Side, Id = m.Id, X = m.X, Z = m.Z,
                    });
                }
            }
            if (m.Cover != was)
            {
                st.Events.Add(new SimEvent
                {
                    Kind = m.Cover >= 0 ? EventKind.CoverTaken : EventKind.CoverLeft,
                    Tick = st.Tick, Side = m.Side, Id = m.Id,
                });
            }
        }

        [ThreadStatic] private static List<Slot> _slots;
        [ThreadStatic] private static List<Man> _shooters;

        public static void Step(SimState st, Plan us, Plan vc, Rng rng,
                                Dictionary<int, int> original, int cap = Tune.MaxTicks)
        {
            if (st.Over) return;
            st.Tick++;
            int eventsAtTickStart = st.Events.Count;
            var slots = _slots ??= new List<Slot>(Tune.SquadMax);
            var shooters = _shooters ??= new List<Man>(128);

            // --- the opening ---------------------------------------------------
            // The infiltration: the VC move up concealed, the Americans hold,
            // nobody fires. The match proper begins when one side finds the
            // other. `opening` is read once, so the rest of this tick still
            // behaves as the opening even if contact happens now.
            bool opening = st.Phase == Phase.Opening;
            // Part 2 (MatchOptions.Crossing): the lane the man the player walks is in, and his squad with him.
            if (st.Crossing) Crossing.Step(st);
            // Part 2 (MatchOptions.Senses): who has whom in sight, before anyone acts on it.
            if (st.Senses) Senses.Look(st);
            // Part 2 (MatchOptions.Scatter): who has noticed a grenade by him, and where he goes.
            Scatter.Tick(st);
            if (opening)
            {
                bool spotted = false;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (m.Alive && m.Side == st.Attacker && m.Seen) { spotted = true; break; }
                    // (Hearing: or the man the player walks, with an enemy in his sights, has pulled his trigger: that begins it.
                    // With nobody in them nothing goes, and no round is kept for later.)
                    if (!st.Hearing || !m.Alive || !m.Held || !(m.Trigger || m.Shot)) continue;
                    if (Hearing.MayOpen(st, m)) { spotted = true; break; }
                    m.Shot = false;
                }
                if (spotted || st.Tick >= Tune.OpeningMaxSeconds * Tune.TickHz)
                {
                    st.Phase = Phase.Fight;
                    st.ContactTick = st.Tick;
                    st.Events.Add(new SimEvent
                    {
                        Kind = EventKind.FirstContact, Tick = st.Tick,
                        Side = spotted ? Combat.Other(st.Attacker) : st.Attacker, Id = -1,
                    });
                }
            }

            // --- squads: anchor, slots, orders ---------------------------------
            var ix = Combat.BuildLaneIndex(st);
            for (int si = 0; si < st.Squads.Count; si++)
            {
                var sq = st.Squads[si];
                // (Asked before the roster is made: by the end of a match most squads have nobody
                // left, and a list was made and sorted for each of them every tick to find that out.)
                if (!Squads.AnyAlive(st, sq.Id)) continue;
                var live = Squads.Roster(st, sq.Id);
                // Part 2 (MatchOptions.Vantage): a squad on a post, or on its way up or down, is not its own master.
                if (st.Vantage && sq.Post >= 0) { Vantage.Move(st, sq, live); continue; }
                var plan = sq.Side == Side.Us ? us : vc;
                var prev = sq.Order;
                // The player's order wins over the plan and over the opening
                // script. It does not survive the squad breaking — see OrderSquad.
                sq.Order = sq.PlayerOrder
                    ?? (opening
                        ? (sq.Side != st.Attacker ? Order.Hold : Order.Advance)
                        : st.Senses ? sq.Order : DecideOrder(st, sq, plan, original, ix));
                // Part 2 (MatchOptions.Senses): the squad's own task, from what it has spotted, in place of the policy.
                if (st.Senses && !opening)
                {
                    // It decides from where its living men are. The anchor is leashed to them after
                    // the squad moves, and men fall after that: a squad whose lead man had just been
                    // shot twelve metres ahead of the rest broke, chose the cover "behind it" from
                    // where he had been, and ran forward to it, toward the enemy (review, PLAN §12.23).
                    Squads.Reanchor(st, sq, live);
                    // Part 2 (MatchOptions.Mind): one mind decides where it means to be and how it goes, in place of the tasks.
                    sq.Order = st.Mind ? Mind.Decide(st, sq, live, plan, original.TryGetValue(sq.Id, out int was1) ? was1 : live.Count, prev)
                                       : Senses.Decide(st, sq, live, plan, original.TryGetValue(sq.Id, out int was0) ? was0 : live.Count, prev);
                }
                // Part 2 (MatchOptions.Drill): the policy's order, steadied.
                else if (st.Drill && sq.PlayerOrder == null && !opening)
                    sq.Order = Drill.Steady(st, sq, prev, sq.Order, live, original.TryGetValue(sq.Id, out int raised) ? raised : live.Count);
                if (sq.Order == Order.Fallback && prev != Order.Fallback)
                {
                    st.Events.Add(new SimEvent { Kind = EventKind.SquadBroke, Tick = st.Tick, Side = sq.Side, Id = sq.Id });
                }
                if (sq.Order == Order.Bound && prev != Order.Bound)
                {
                    sq.Bounding = true;
                    st.Events.Add(new SimEvent { Kind = EventKind.BoundStart, Tick = st.Tick, Side = sq.Side, Id = sq.Id });
                }

                if (st.Fieldcraft)
                {
                    // Part 2 (MatchOptions.Fieldcraft): the squad's cover, anchor and places, its own way. (Mind: the mind's.)
                    // Part 2 (MatchOptions.Refuse): an enemy on its flank, and who of it turns to him.
                    if (st.Refuse && !opening) Refuse.Step(st, sq, live);
                    if (st.Mind && !opening) Mind.Move(st, sq, live, plan, slots);
                    else Fieldcraft.Move(st, sq, live, plan, prev, slots);
                    // Part 2 (MatchOptions.Possess): a squad told "on me" keeps with the man the player walks.
                    if (st.Possess) Possess.Rally(st, sq, live, slots);
                    for (int i = 0; i < live.Count; i++) MoveMan(st, live[i], sq, slots[i], plan);
                    continue;
                }

                bool needCover = false;
                if (plan.UseCover)
                {
                    var tc = sq.Target >= 0 && sq.Target < st.Cover.Count ? st.Cover[sq.Target] : null;
                    if (tc == null) needCover = true;
                    else
                    {
                        double dx = sq.AnchorX - tc.X, dz = sq.AnchorZ - tc.Z;
                        needCover = dx * dx + dz * dz < Tune.CoverRadius * Tune.CoverRadius;
                    }
                }
                if (needCover)
                {
                    sq.Target = Combat.BestCover(st, sq.AnchorX, sq.Lane, Combat.Advance(st, sq.Side), plan.Advance);
                }
                // Order, then march, then leash to the live roster (§9 finding 1).
                var coverTarget = plan.UseCover && sq.Target >= 0 ? st.Cover[sq.Target] : null;
                Squads.March(st, sq, coverTarget);
                Squads.Reanchor(st, sq, live);
                if (st.Drill) Drill.SlotsFor(st, sq, live, sq.AnchorX, sq.AnchorZ, slots);
                else Squads.SlotsFor(st, sq, live, sq.AnchorX, sq.AnchorZ, slots);
                if (st.Possess) Possess.Rally(st, sq, live, slots);
                for (int i = 0; i < live.Count; i++) MoveMan(st, live[i], sq, slots[i], plan);
            }

            // --- grenades (Part 2, MatchOptions.Frag) -------------------------------
            // --- carriers (Part 2, MatchOptions.Armour) ------------------------------
            if (st.Armour) Armour.Tick(st);
            if ((st.Frag || st.Arms || st.FragCard || st.Satchel) && !opening) Frag.Tick(st);
            if (st.Satchel && !opening) Satchel.Tick(st);
            if (st.Water && !opening) Water.Tick(st);
            if (st.SquadSmoke && !opening) SquadSmoke.Tick(st);

            // --- the way each man faces (Part 2, MatchOptions.Hearing) ----------------
            if (st.Hearing) Hearing.Face(st);

            // --- fire ------------------------------------------------------------
            // The shooter list is taken once, before anyone fires, as the
            // original does: a man killed earlier in this loop still has his
            // cooldown ticked (harmlessly) and his Fire returns at once.
            shooters.Clear();
            for (int i = 0; i < st.Men.Count; i++) if (st.Men[i].Alive) shooters.Add(st.Men[i]);
            for (int i = 0; i < shooters.Count; i++)
            {
                var m = shooters[i];
                if (m.Cooldown > 0) m.Cooldown--;
                if (st.Ammo) Ammo.Tick(st, m);
                // Nobody fires during the infiltration. That is the whole beat.
                if (!opening) Combat.Fire(st, m, rng);
            }

            // --- suppression, veterancy, concealment -----------------------------
            for (int i = 0; i < st.Men.Count; i++)
            {
                var m = st.Men[i];
                if (!m.Alive) continue;
                Combat.Relax(st, m);
                // Steadier, not stronger, and only earned under fire.
                if (m.Pin > 0.05) m.Veterancy = Math.Min(Tune.VetCap, m.Veterancy + Tune.VetPerSecond * Tune.Dt);
                // Found at close range. Staggered across four ticks by id: this
                // is a scan over every enemy for every unseen man, 27% of the
                // sim unstaggered, and a fifth of a second late is not
                // observable.
                if (!st.Senses && !m.Seen && (st.Tick + m.Id) % 4 == 0)
                {
                    // Concealment is a state, not a side: flat and still is hard
                    // to find, up and walking is not.
                    double reach = Tune.SpotRange(m.Posture) + (Squads.IsMoving(m) ? Tune.SpotMovingBonus : 0);
                    // (Strike: the burned forest hides nobody.)
                    if (st.Strike && st.Burnt.Count > 0 && Sim.Strike.InBurnt(st, m.X, m.Z)) reach *= Tune.BurntSeen;
                    double r2 = reach * reach;
                    for (int j = 0; j < st.Men.Count; j++)
                    {
                        var e = st.Men[j];
                        if (!e.Alive || e.Side == m.Side) continue;
                        double dx = e.X - m.X, dz = e.Z - m.Z;
                        if (dx * dx + dz * dz < r2) { m.Seen = true; break; }
                    }
                }
            }

            Combat.UpdateRangedIn(st);
            if (st.Fieldcraft) Fieldcraft.Positions(st);

            // --- morale, ground and command points -------------------------------
            foreach (var side in Sides)
            {
                double dir = Combat.Advance(st, side);
                double lead = double.NegativeInfinity;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    // (Hearing: one man who has slipped past them has taken no ground from them.)
                    if (m.Alive && m.Side == side && !m.Lone) lead = Math.Max(lead, m.X * dir);
                }
                if (lead > double.NegativeInfinity) st.Front[(int)side] = lead * dir;
                st.Cp[(int)side] += st.CpRate * st.Income[(int)side] * Tune.Dt;
            }
            // Ground conceded costs morale: how far the enemy's lead man has come
            // past the midline into my half. Comparing the two fronts directly
            // read 144 m of deficit for both sides on tick 0 and drained both
            // to zero before anyone was in range. None is conceded during the
            // infiltration — charging the Americans for it handed the VC five
            // seeds of six.
            foreach (var side in Sides)
            {
                if (st.Phase == Phase.Opening) break;
                var enemy = Combat.Other(side);
                double penetration = Math.Max(0, st.Front[(int)enemy] * Combat.Advance(st, enemy));
                if (penetration > 0)
                {
                    double loss = penetration * Tune.MoralePerGround * Tune.Dt * st.MoraleScale * st.Will[(int)side];
                    st.Morale[(int)side] = Math.Max(0, st.Morale[(int)side] - loss);
                    st.MoraleLostToGround[(int)side] += loss;
                }
            }

            // Pointman: the traps the walked man has come on, before he is in them.
            if (st.Pointman) Pointman.Look(st);
            StepAreas(st, rng);
            // Flank: which lanes are turned.
            if (st.Flank) Flank.Step(st);

            // Casualties this tick drain morale — from this tick's events only.
            // Scanning the whole history every tick put a long match at 2.7 s.
            for (int i = eventsAtTickStart; i < st.Events.Count; i++)
            {
                var e = st.Events[i];
                if (e.Kind != EventKind.Kill) continue;
                double hit = Tune.MoralePerCasualty * st.MoraleScale * st.Will[(int)e.Side];
                // Flank: a man killed from the flank costs more.
                if (st.Flank && st.Men[e.Id].Flanked) hit *= Tune.FlankMorale * Doctrine.M(st, e.Side, Effect.FlankMorale);
                // Doctrine: a side taught to take its losses.
                hit *= Doctrine.M(st, e.Side, Effect.MoraleLoss);
                // Shock: and a squad leader more; his squad's heads go down, and with the radio man the net.
                if (st.Shock) { hit *= Sim.Shock.Weight(st.Men[e.Id]); Sim.Shock.Fell(st, st.Men[e.Id]); }
                st.Morale[(int)e.Side] = Math.Max(0, st.Morale[(int)e.Side] - hit);
                st.MoraleLostToCasualties[(int)e.Side] += hit;
                st.Events.Add(new SimEvent
                {
                    Kind = EventKind.MoraleLost, Tick = st.Tick, Side = e.Side, Id = e.Id, Amount = hit,
                });
            }

            // --- the computer's commander (Part 2, MatchOptions.Commander) ---------
            if (st.Commander)
                foreach (var side in Sides)
                {
                    var plan = side == Side.Us ? us : vc;
                    if (st.Player == side || !plan.Reinforce) continue;
                    if (!Captain.Think(st, side, plan, rng)) continue;
                    foreach (var sq in st.Squads)
                        if (!original.ContainsKey(sq.Id)) original[sq.Id] = Squads.Roster(st, sq.Id).Count;
                }

            // --- reinforcement ----------------------------------------------------
            if (st.Tick % st.MusterEvery == 0)
            {
                foreach (var side in Sides)
                {
                    var plan = side == Side.Us ? us : vc;
                    if (!plan.Reinforce || st.Player == side || st.Cp[(int)side] < st.MusterCost) continue;
                    if (AliveCount(st, side) + (st.AirCav ? AirCav.Aboard(st, side) : 0) >= st.ForceCap) continue;
                    // Commander: saving its points for a strike it has a target for.
                    if (st.Commander && Captain.Saving(st, side)) continue;
                    st.Cp[(int)side] -= st.MusterCost;
                    // Commander: to the lane that is shortest of men, and the squad that lane wants.
                    int lane = st.Commander ? Captain.Lane(st, side) : rng.Int(0, st.Lanes.Length);
                    // Rally: at the ground it holds, or its caves, on a map that musters forward; else the map's end.
                    double x = Rally.EntryX(st, side, lane);
                    string card = st.Commander && st.Arms ? Captain.Raise(st, side, lane) : null;
                    // Armour: a carrier costs it what the card does, and waits as the card does; short of either, riflemen.
                    if (card == Armour.Card) card = Armour.Afford(st, side) ? card : "us-rifle";
                    // AirCav: by helicopter, to the LZ.
                    if (AirCav.Flies(st, side)) { AirCav.Call(st, side, lane, card); continue; }
                    var raised = SpawnSquad(st, side, lane, x, rng, card: card);
                    Rally.OutOfCave(st, raised, x);
                    if (card == Armour.Card) Armour.Raise(st, raised, x);
                    // Vantage: against men up on a post, the squad brings a marksman of its own.
                    if (st.Vantage && st.Arms) Vantage.Answer(st, raised);
                    // Vantage: its machine gun or its sniper goes up its post, if nobody is on it.
                    if (st.ComputerPosts) Vantage.Offer(st, raised);
                    foreach (var sq in st.Squads)
                    {
                        if (!original.ContainsKey(sq.Id)) original[sq.Id] = Squads.Roster(st, sq.Id).Count;
                    }
                }
            }

            Deck.TickCooldowns(st);

            CheckOver(st, cap);
            // After, not before: CheckOver is what sets Over, so testing first
            // leaves the phase a tick behind — and on the last tick there is no
            // next one to catch up in.
            if (st.Over) st.Phase = Phase.Over;
        }

        public static int AliveCount(SimState st, Side side)
        {
            int n = 0;
            for (int i = 0; i < st.Men.Count; i++) if (st.Men[i].Alive && st.Men[i].Side == side) n++;
            return n;
        }

        /// <summary>
        /// Every way a match can end, in one place, each naming itself. The
        /// audit asserts each is reachable.
        /// </summary>
        private static void CheckOver(SimState st, int cap)
        {
            foreach (var side in Sides)
            {
                if (st.Morale[(int)side] <= 0)
                {
                    End(st, Combat.Other(side), $"{Name(side)} morale broke");
                    return;
                }
                // (Once it has had men: a side that opens with none is not wiped out before it has raised any.)
                if (AliveCount(st, side) == 0 && st.Men.Exists(m => m.Side == side))
                {
                    End(st, Combat.Other(side), $"{Name(side)} wiped out");
                    return;
                }
            }
            // An assault: the ground it was for is the attacker's, in every lane at once.
            if (st.Mode == MatchMode.Assault && Taken(st))
            {
                End(st, st.Attacker, $"{Name(st.Attacker)} took the line");
                return;
            }
            // A siege or an assault: the clock is the defender's. He is still there when it runs out.
            if (st.ClockTicks > 0 && st.Tick >= st.ClockTicks)
            {
                var held = Combat.Other(st.Attacker);
                End(st, held, st.Mode == MatchMode.Assault ? $"{Name(held)} held the line" : $"{Name(held)} held out");
                return;
            }
            if (st.Tick >= cap)
            {
                // A draw is decided on morale, so the timeout is not a coin flip.
                double d = st.Morale[(int)Side.Us] - st.Morale[(int)Side.Vc];
                Side? w = Math.Abs(d) < 0.02 ? (Side?)null : (d > 0 ? Side.Us : Side.Vc);
                st.Over = true;
                st.Winner = w;
                st.Reason = w != null ? "time, on morale" : "time, drawn";
                st.Events.Add(new SimEvent { Kind = EventKind.MatchOver, Tick = st.Tick, Side = w ?? Side.Us, Id = -1 });
            }
        }

        private static void End(SimState st, Side winner, string reason)
        {
            st.Over = true;
            st.Winner = winner;
            st.Reason = reason;
            st.Events.Add(new SimEvent { Kind = EventKind.MatchOver, Tick = st.Tick, Side = winner, Id = -1 });
        }

        // --- whole matches ------------------------------------------------------

        /// <summary>Run a whole match headless and report it. Pure in (seed, plans).</summary>
        public static MatchResult Run(MatchOptions opts)
        {
            var st = Create(opts);
            var rng = new Rng(opts.Seed).Fork("sim");
            var original = OriginalStrengths(st);
            int cap = opts.MaxTicks ?? Tune.MaxTicks;
            while (!st.Over && st.Tick < cap) Step(st, opts.Us, opts.Vc, rng, original, cap);
            if (!st.Over) { st.Over = true; st.Reason = "tick cap"; }
            return Summarise(st);
        }

        public static MatchResult Summarise(SimState st)
        {
            var counts = new Dictionary<EventKind, int>();
            foreach (var e in st.Events) counts[e.Kind] = counts.TryGetValue(e.Kind, out int c) ? c + 1 : 1;
            int grenadeKills = 0;
            for (int i = 0; i < st.Events.Count; i++)
            {
                if (st.Events[i].Kind != EventKind.GrenadeBlast) continue;
                for (int j = i + 1; j < st.Events.Count && st.Events[j].Kind == EventKind.Kill && st.Events[j].Tick == st.Events[i].Tick; j++)
                    grenadeKills++;
            }
            var cas = new int[2];
            foreach (var m in st.Men) if (!m.Alive) cas[(int)m.Side]++;
            return new MatchResult
            {
                Winner = st.Winner, Reason = st.Reason, Ticks = st.Tick,
                Seconds = (double)st.Tick / Tune.TickHz,
                Morale = (double[])st.Morale.Clone(),
                Casualties = cas,
                MoraleLostToCasualties = (double[])st.MoraleLostToCasualties.Clone(),
                MoraleLostToGround = (double[])st.MoraleLostToGround.Clone(),
                EventCounts = counts,
                GrenadeKills = grenadeKills,
            };
        }

        /// <summary>
        /// Give a squad an order, as the player. Touches no RNG, so orders
        /// cannot shift the simulation's stream. Null hands the squad back to
        /// its plan.
        /// </summary>
        public static bool OrderSquad(SimState st, int squadId, Order? order)
        {
            if (squadId < 0 || squadId >= st.Squads.Count) return false;
            var sq = st.Squads[squadId];
            // (An order given ends "on me": MatchOptions.Possess.)
            Crossing.Leave(st, sq);
            sq.OnMe = false;
            // A broken squad is not taking orders. Letting the player override
            // a fallback would make morale a suggestion, and §8 makes it the clock.
            if (sq.Order == Order.Fallback && order != Order.Fallback && sq.PlayerOrder == null) return false;
            sq.PlayerOrder = order;
            return true;
        }

        /// <summary>
        /// Cover laid out from one forked stream, as the original generated it.
        ///
        /// The near lane is the firebase's own ground — dug in and built up, so
        /// trenches and sandbags dominate. The far lane is the track and the
        /// treeline, where the only cover is what the fighting left: craters
        /// and banks. That difference is the map's argument for why the two
        /// lanes play differently.
        /// </summary>
        public static List<Cover> CoverLayout(Rng rng)
        {
            var outv = new List<Cover>();
            int coverId = 0;
            for (int lane = 0; lane < Tune.Lanes.Length; lane++)
            {
                int n = rng.Int(7, 11);
                for (int i = 0; i < n; i++)
                {
                    bool near = lane == 0;
                    double roll = rng.Next();
                    CoverKind kind = near
                        ? (roll < 0.34 ? CoverKind.Trench : roll < 0.62 ? CoverKind.Sandbag
                            : roll < 0.74 ? CoverKind.Bunker : roll < 0.88 ? CoverKind.Berm : CoverKind.Crater)
                        : (roll < 0.40 ? CoverKind.Crater : roll < 0.74 ? CoverKind.Berm
                            : roll < 0.90 ? CoverKind.Trench : CoverKind.Sandbag);
                    var spec = CoverSpec.For(kind);
                    // A bunker is a position, not a line: short whatever the roll.
                    double length = kind == CoverKind.Bunker
                        ? rng.Range(3.0, 4.5)
                        : rng.Range(Tune.CoverLengthMin, Tune.CoverLengthMax);
                    // Draw order as the original's literal: x, z, then quality.
                    double x = rng.Range(-Tune.HalfLength * 0.85, Tune.HalfLength * 0.85);
                    double z = Tune.Lanes[lane] + rng.Range(-2.5, 2.5);
                    double quality = rng.Range(spec.qLo, spec.qHi);
                    outv.Add(new Cover
                    {
                        Id = coverId++, Kind = kind, X = x, Z = z, Length = length,
                        Capacity = Math.Max(2, (int)JsMath.Round(length / spec.metresPerMan)),
                        Quality = quality, RangedIn = 0, HeldBy = null,
                    });
                }
            }
            // Stable, as JavaScript's sort is.
            outv = outv.OrderBy(c => c.X).ToList();
            for (int i = 0; i < outv.Count; i++) outv[i].Id = i;
            return outv;
        }

        /// <summary>
        /// Advance every called-in effect by one tick. After movement and fire,
        /// so a barrage lands on where men are now and a squad that walked
        /// into a tripwire this tick springs it this tick.
        /// </summary>
        /// <summary>One round of a barrage bursting on the ground: every man near it is pinned, and may be killed.</summary>
        internal static void Burst(SimState st, Area a, double bx, double bz, Rng rng)
        {
            // Strike: the jet's bomb is a 500 lb bomb.
            if (Sim.Strike.Jet(st, a)) { Sim.Strike.Bomb(st, a, bx, bz, rng); return; }
            st.Events.Add(new SimEvent
            {
                Kind = EventKind.Shell, Tick = st.Tick, Side = a.Side, Id = a.Id, X = bx, Z = bz,
            });
            // Destruction: a shell's or a bomb's burst at a structure's foot (a bomb has twice a shell's power and more).
            if (st.Destruction) Destruction.Burst(st, bx, bz, 0, Tune.TowerShell * a.Power / Tune.TowerShellPower);
            if (st.Armour) Armour.Burst(st, bx, bz, Tune.ArmourShell * a.Power / Tune.TowerShellPower);
            for (int j = 0; j < st.Men.Count; j++)
            {
                var m = st.Men[j];
                if (!m.Alive) continue;
                // Vantage: a shell bursts on the ground.
                if (st.Vantage && !Vantage.Reaches(0, m)) continue;
                double d = JsMath.Hypot(m.X - bx, m.Z - bz);
                if (d > Tune.ShellRadius) continue;
                double f = 1 - d / Tune.ShellRadius;
                // Cover is most of what artillery is answered with.
                bool inCover = m.Cover >= 0;
                Combat.ApplyPin(st, m, Tune.ShellPin * f * (inCover ? 0.55 : 1));
                double lethal = a.Power * f * f * (inCover ? 0.22 : 1);
                // Doctrine: men taught to hug the enemy's belt, too close for his guns.
                if (st.Doctrine != null) lethal *= Doctrine.Belt(st, m);
                if (rng.Next() < lethal) Combat.Kill(st, m);
            }
        }

        private static void StepAreas(SimState st, Rng rng)
        {
            for (int i = st.Areas.Count - 1; i >= 0; i--)
            {
                var a = st.Areas[i];
                // Inbound: on its way. Nothing of it is on the ground yet.
                if (a.Wait > 0)
                {
                    Inbound.Wait(st, a, i);
                    continue;
                }
                a.Ticks--;

                if (a.Kind == AreaKind.Barrage && st.Inbound && a.Call == Inbound.Jet)
                {
                    // Inbound: the jet's bombs, in the one pass it makes: a stick of them along its line.
                    int gone = Tune.StickBombs * Tune.StickGap - 1 - a.Ticks;
                    if (gone >= 0 && gone % Tune.StickGap == 0 && gone / Tune.StickGap < Tune.StickBombs)
                    {
                        Inbound.Stick(st, a.Side, a.Id, a.X, a.Z, gone / Tune.StickGap, out double bx, out double bz);
                        Burst(st, a, bx, bz, rng);
                    }
                }
                else if (a.Kind == AreaKind.Barrage)
                {
                    a.Next--;
                    if (a.Next <= 0)
                    {
                        a.Next = Tune.SalvoEvery;
                        // Several rounds walking across the target, not one big
                        // one on the aim point — that is what makes it an area.
                        int rounds = 2 + (int)Math.Floor(rng.Next() * 2);
                        for (int k = 0; k < rounds; k++)
                        {
                            double ang = rng.Next() * Math.PI * 2;
                            double r = a.Radius * Math.Sqrt(rng.Next());
                            double bx = a.X + JsMath.Cos(ang) * r * st.UsSign;     // (along x as seen from the Americans' end)
                            double bz = a.Z + JsMath.Sin(ang) * r;
                            Burst(st, a, bx, bz, rng);
                        }
                    }
                }

                // Strike: the napalm, lit and burning; and on the forest.
                if (a.Kind == AreaKind.Napalm) Sim.Strike.Tick(st, a, rng);
                if (a.Kind == AreaKind.Firestorm) Sim.Strike.Firestorm(st, a, rng);

                if (a.Kind == AreaKind.Trap && !a.Found)
                {
                    // Springs on the first enemy inside it, then it is gone. (Pointman: but not once it has been seen.)
                    Man hit = null;
                    for (int j = 0; j < st.Men.Count; j++)
                    {
                        var m = st.Men[j];
                        if (!m.Alive || m.Side == a.Side) continue;
                        if (JsMath.Hypot(m.X - a.X, m.Z - a.Z) <= a.Radius) { hit = m; break; }
                    }
                    if (hit != null)
                    {
                        st.Events.Add(new SimEvent
                        {
                            Kind = EventKind.TrapSprung, Tick = st.Tick, Side = a.Side, Id = a.Id, X = a.X, Z = a.Z,
                        });
                        for (int j = 0; j < st.Men.Count; j++)
                        {
                            var m = st.Men[j];
                            if (!m.Alive || m.Side == a.Side) continue;
                            if (st.Vantage && !Vantage.Reaches(0, m)) continue;
                            double d = JsMath.Hypot(m.X - a.X, m.Z - a.Z);
                            if (d > a.Radius * 2.2) continue;
                            // A trap's real weapon is the pin: everyone near it
                            // goes flat and stops, which is what an ambush is for.
                            Combat.ApplyPin(st, m, Tune.TrapPin * (1 - d / (a.Radius * 2.2)));
                        }
                        if (rng.Next() < a.Power) Combat.Kill(st, hit);
                        a.Ticks = 0;
                    }
                }

                if (a.Ticks <= 0)
                {
                    // Strike: the jet comes round again with the napalm.
                    if (Sim.Strike.Jet(st, a)) Sim.Strike.Lay(st, a);
                    st.Events.Add(new SimEvent
                    {
                        Kind = EventKind.AreaEnd, Tick = st.Tick, Side = a.Side, Id = a.Id, X = a.X, Z = a.Z,
                    });
                    st.Areas.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Who holds each lane, and by how much: whose front is further up it.
        /// §7's objective diamonds are coloured by this.
        /// </summary>
        public static (Side? side, double margin)[] LaneControl(SimState st) => LaneControl(st, new (Side?, double)[st.Lanes.Length]);

        /// <summary>The same, into an array the caller keeps: the HUD asks every frame.</summary>
        public static (Side? side, double margin)[] LaneControl(SimState st, (Side? side, double margin)[] result)
        {
            for (int lane = 0; lane < st.Lanes.Length; lane++)
            {
                double fu = double.NegativeInfinity, fv = double.NegativeInfinity;
                for (int i = 0; i < st.Men.Count; i++)
                {
                    var m = st.Men[i];
                    if (!m.Alive) continue;
                    if (st.Squads[m.Squad].Lane != lane) continue;
                    double f = m.X * Combat.Advance(st, m.Side);
                    if (m.Side == Side.Us) fu = Math.Max(fu, f); else fv = Math.Max(fv, f);
                }
                if (double.IsNegativeInfinity(fu) && double.IsNegativeInfinity(fv))
                {
                    result[lane] = (null, 0);
                    continue;
                }
                double d = fu - fv;
                double margin = Math.Min(1, Math.Abs(d) / st.HalfLength);
                result[lane] = (Math.Abs(d) < 3 ? (Side?)null : (d > 0 ? Side.Us : Side.Vc), margin);
            }
            return result;
        }
    }
}
