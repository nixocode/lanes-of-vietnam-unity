using System;
using System.Collections.Generic;

namespace LanesOfVietnam.Sim
{
    /// <summary>How hard the computer is: what a squad costs it (<see cref="Scenario.CostFor"/>).</summary>
    public enum Difficulty { Recruit, Veteran, Elite }

    /// <summary>
    /// A scenario, as data (PLAN §12.27, S2): something to play. What the
    /// player is told (its title, its date line, the briefing, his orders),
    /// the map it is fought on, how it is won and against what clock, which
    /// side comes on and which side is his, and what each side has that the
    /// other has not: the men it opens with, its points and its income, how
    /// long its will lasts, its cards.
    ///
    /// The game had one match, written inline where it was started
    /// (GameRoot.NewMatch): side, length and difficulty off the start screen,
    /// and every rule switched on there. <see cref="Options"/> gives that match
    /// now, for any scenario, and the headless tool builds the same one from
    /// the same place (<c>simcs scenario</c>), so what is measured is what is
    /// played.
    ///
    /// Weather and time of day are named here and do nothing yet: the rules
    /// they belong to come with the maps that need them (PLAN §12.27, Phase M).
    /// </summary>
    public sealed class Scenario
    {
        public string Id, Title, DateLine, Briefing;
        /// <summary>The player's orders, a line each: what he has to do to win, and what loses it.</summary>
        public string[] Orders = new string[0];

        public MapDef Map = Maps.Firebase;
        public MatchMode Mode;
        /// <summary>A siege's or an assault's clock, in seconds.</summary>
        public double ClockSeconds;
        /// <summary>The side that comes on. In a siege or an assault the other holds.</summary>
        public Side Attacker = Side.Vc;
        /// <summary>An assault's ground: the defender's position this many back from his last, in each lane (0: his last).</summary>
        public int LineBack;

        /// <summary>The side the player takes. Null: his to choose.</summary>
        public Side? Plays;
        /// <summary>How long will lasts. Null: his to choose on the start screen (a standard match); a clock is its own length.</summary>
        public MatchLength? Length;

        /// <summary>What each side has that the other has not.</summary>
        public Means Us = new Means(), Vc = new Means();
        /// <summary>
        /// What the Americans have when the player is them, if it is not <see cref="Us"/>. (The owner, 2026-10-15:
        /// "I think the game is too lobsided for US so try and balance it by having no or less spawns at the start for
        /// US". A player raises his first squad with his opening points the moment the match starts; the computer saves
        /// for its own, so a computer's Americans opening with nobody would hand the match to a VC player.)
        /// </summary>
        public Means UsPlaying;
        /// <summary>Each side's cards, by id. Null: all of its side's.</summary>
        public string[] UsDeck, VcDeck;

        /// <summary>
        /// The Americans have carriers here (MatchOptions.Armour, PLAN §12.102). Not where they are the 1st Cavalry, who
        /// came by helicopter and had none in the Highlands in 1965: of the operations so far, the firebase's four (since
        /// §12.111, when rockets could reach them, MatchOptions.Hulls; until then the firebase alone), and not Rice Fields
        /// or Ia Drang's three.
        /// </summary>
        public bool Carriers;

        /// <summary>
        /// Named, and the weather nothing yet: its rules come with the maps that need them. A TimeOfDay of "night" is
        /// MatchOptions.Night (PLAN §12.117).
        /// </summary>
        public string Weather = "", TimeOfDay = "";

        /// <summary>
        /// The pace of its fight, where it is not the game's (The Razorback, PLAN §12.151): command points a second, seconds
        /// between the computer's musters, and the most men a side may have alive. The game's: CpRate, 6 s, 40.
        /// </summary>
        public double Cp = CpRate, MusterSeconds = Tune.ReinforceEvery / (double)Tune.TickHz;
        public int Cap = Tune.ForceCap;

        public bool Timed => Mode != MatchMode.Standard;
        public Side Defender => Combat.Other(Attacker);

        // --- the game's dials ---------------------------------------------------------
        // The numbers the game is played at. They are kept here so the headless tool measures with the
        // ones the game uses; what each was measured at, and when it moved, is written where the game
        // names them (GameRoot.CostFor, GameRoot.RateFor).

        /// <summary>Command points a second and at the start, and the men each side opens with (at least).</summary>
        public const double CpRate = 1.6, StartCp = 20;
        public const int OpeningStrength = 4;

        /// <summary>What a squad costs the computer.</summary>
        public static double CostFor(Difficulty d) => d == Difficulty.Recruit ? 44 : d == Difficulty.Elite ? 29 : 35;

        /// <summary>How fast will runs out, against the length setting's own rate.</summary>
        public static double RateFor(MatchLength l) => l == MatchLength.Skirmish ? 1.25 : l == MatchLength.Long ? 1.5 : 0.95;

        /// <summary>
        /// The match: this scenario, on this seed, with the player on <paramref name="player"/> (null: nobody
        /// plays, and both sides raise their own) against a computer of this level. Every Part 2 rule is on, as
        /// the game has them. <paramref name="length"/> is the start screen's, used where the scenario leaves it
        /// to him.
        /// </summary>
        public MatchOptions Options(int seed, Side? player, Difficulty level, MatchLength length = MatchLength.Standard)
        {
            var len = Length ?? length;
            var o = new MatchOptions
            {
                Seed = seed, Map = Map, Cover = Map.Cover(), Length = len,
                Frag = true, SquadSmoke = true, Drill = true, Fieldcraft = true, Arms = true, Senses = true,
                Gunnery = true, Ammo = true, Tactics = true, Fortune = true, FireControl = true, Ballistics = true,
                Vantage = true, Commander = true, Cohesion = true, Bearing = true, Inbound = true, FragCard = true, Emplace = true, Satchel = true, Destruction = true, Shootdown = true, Water = true, Heights = true, Strike = true, Soldiering = true, Flank = true, Shock = true, Airframe = true, Mind = true, Slopes = true, AirCav = true, Armour = Carriers, Formation = true, Spread = true, Possess = true, Marksman = true, Stride = true, Eyes = true, Overwatch = true, Hulls = true, Night = TimeOfDay == "night",
                Terraces = true, Screens = true, Belts = true, Mist = Weather == "mist", Rally = true,
                Hearing = true, Refuse = true, Crossing = true, Settle = true, Nook = true, Scatter = true, Skirt = true, Across = true, Pointman = true, Stones = true,
                MusterEvery = (int)JsMath.Round(MusterSeconds * Tune.TickHz), ForceCap = Cap,
                CpRate = Cp, StartCp = StartCp, OpeningStrength = OpeningStrength,
                MusterCost = CostFor(level), MoraleRate = RateFor(len),
                Player = player,
                UsMeans = player == Side.Us && UsPlaying != null ? UsPlaying : Us, VcMeans = Vc, UsDeck = UsDeck, VcDeck = VcDeck,
                Mode = Mode, Attacker = Attacker, ClockSeconds = Timed ? ClockSeconds : 0,
                // Its role. In a standard match both sides take ground, as they always have. Against a clock
                // the side that comes on takes it and the other holds his: his squads go to cover and stay in it.
                Us = Role(Side.Us), Vc = Role(Side.Vc),
            };
            if (Mode == MatchMode.Assault) o.Objectives = Match.LastLine(o.Cover, Defender, LineBack, Map.UsEast ? -1 : 1, Map.Lanes);
            return o;
        }

        private Plan Role(Side side) => Timed && side != Attacker ? Plan.Defend : Plan.Ceiling;

        /// <summary>May the player take this side in it?</summary>
        public bool Offers(Side side) => Plays == null || Plays == side;
    }

    /// <summary>
    /// The scenarios there are (PLAN §12.27, S6): the firebase as it always was, and three more on the same
    /// ground. Each one's numbers were measured with <c>simcs scenario</c> against the player who buys a line
    /// squad whenever he can afford one and does nothing else: what he won is written by each (of 48 seeds
    /// when they were made, PLAN §12.39; of 192 since Bearing, PLAN §12.41, which moved every one of them).
    /// </summary>
    public static class Scenarios
    {
        /// <summary>
        /// The match the game had before there were scenarios: either side, any length, both sides alike, but that
        /// a player's Americans open with nobody (PLAN §12.52). (`simcs scenario firebase 192`, 2026-10-15: as the Americans
        /// 132, 122 and 108 of 192 against a Recruit, a Veteran and the Elite; as the VC 170, 136 and 98.) Since Soldiering
        /// (PLAN §12.64: the computer's men keep the positions they hold, and a player who only attacks breaks its will less
        /// by taking ground) a player's Americans lose three quarters of the will they did: as the Americans against a
        /// Veteran 79 of 192 without it, 113 at 0.8, 149 at 0.65.
        /// With the mind (PLAN §12.77) a player's Americans lose 0.85 of the will they would: at 0.75 he won 135 of 192 against a
        /// Veteran, at 0.85 122, at 0.9 112; a VC player wins 130 (the computer's Americans as they were: both sides alike
        /// with nobody playing, the match the game always had).
        /// With Formation (PLAN §12.105) a player's Americans lose 1.1 of the will they would: at 0.85 he won 154 of 192, at 1.0 137, at 1.1 122. As the VC, 130. With Eyes and Overwatch (§12.109) the computer's Americans' will is 1.15: as the VC he won 111 of 192 at 1, 128 at 1.15; as the US, 122.
        /// With the third lane (PLAN §12.124) a player's Americans lose 0.83 of the will they would: at 1.1 he won 81 of 192, at 0.9 107, at 0.83 122, at 0.8 127, at 0.7 145. As the VC, 128, unchanged.
        /// With Hearing and Refuse (PLAN §12.200) a player's Americans lose 0.92 of the will they would: at 0.83 he won 72 of 96, at 0.92 120 of 192, at 0.94 115, at 0.96 110. As the VC, 142, unchanged.
        /// With Settle (PLAN §12.201: nobody shuffles, no squad stands for good) 1.0: at 0.92 he won 68 of 96, at 0.98 63, at 1.0 124 of 192. As the VC, 142, unchanged.
        /// With Nook, Scatter and Skirt (PLAN §12.202 to §12.204: each man looks after himself under fire), unchanged: as the US 130, as the VC 122.
        /// </summary>
        public static readonly Scenario Firebase = new Scenario
        {
            Id = "firebase", Title = "THE FIREBASE", DateLine = "CENTRAL HIGHLANDS · 1965",
            Briefing = "A firebase on a red-dirt track, and the jungle that wants it back. Three lanes: the perimeter, dug in and built up; the track verge, where the only cover is what the fighting left; and the back lane, past the base's rear and along the scrub under the treeline.\n\nNo clock but the men's own will. Break theirs before they break yours.",
            Orders = new[] { "Break the enemy's will to fight", "Hold what you take: ground lost costs will", "Follow your field orders at the top of the screen" },
            UsPlaying = new Means { Opening = Means.None, Will = 1.0 },
            Us = new Means { Will = 1.15 },
            Carriers = true,
        };

        /// <summary>
        /// A siege, as the Americans: five minutes to hold against an enemy who opens with three times as many men
        /// (half as many again until 2026-10-15, PLAN §12.52) and is paid half as much again. Both sides' will lasts longer than in a standard match, so
        /// it is the clock that decides. (`simcs scenario the-wire 192`, 2026-10-15: 161, 124 and 86 of 192.)
        /// With the mind (PLAN §12.77) the Americans' will is 0.62: 127 of 192 at 0.6, 119 at 0.62, 110 at 0.65.
        /// With Formation (PLAN §12.105) the Americans' will is 0.64: 136 of 192 at 0.62, 124 at 0.64, 113 at 0.66, 99 at 0.7. With Eyes and Overwatch (§12.109) 0.8: 169 at 0.64, 141 at 0.75, 122 at 0.8.
        /// With the third lane (PLAN §12.124), a third lane to hold with the same men, 0.62: 52 at 0.8, 120 at 0.62, 128 at 0.6, 161 at 0.5 (and 118 with six men at 0.7).
        /// With Hearing and Refuse (PLAN §12.200) 0.64: 66 of 96 at 0.62, 125 of 192 at 0.64.
        /// With Nook and Scatter (PLAN §12.202, §12.203: the men who come on take the cover on the way) 0.6: 46 of 96 at 0.64, 125 of 192 at 0.6 (126 with Skirt, §12.204), 66 of 96 at 0.58.
        /// </summary>
        public static readonly Scenario TheWire = new Scenario
        {
            Id = "the-wire", Title = "THE WIRE", DateLine = "CENTRAL HIGHLANDS · OCTOBER 1965 · PLAYING: US INFANTRY",
            Briefing = "They came out of the treeline an hour before dawn, and they have not stopped coming. A main-force battalion against one company behind sandbags and a single strand of wire.\n\nThe relief column is on the track and five minutes out. You do not have to beat them. You have to be here when it arrives.",
            Orders = new[] { "Hold until the clock runs out", "If your will breaks first, the firebase falls", "They have the numbers: make every position cost them" },
            Mode = MatchMode.Siege, ClockSeconds = 300, Attacker = Side.Vc, Plays = Side.Us, Length = MatchLength.Standard,
            Carriers = true,
            Us = new Means { Opening = 4, Will = 0.6 },
            Vc = new Means { Opening = 12, Income = 1.5, Will = 0.6 },
        };

        /// <summary>
        /// An assault, as the Americans: seven minutes to take the line in front of the enemy's last, the
        /// trench in the far lane and the berm in the near (and since §12.124 the logs in the back lane), and have them all at once. They open dug in; the
        /// Americans open with two squads (three until 2026-10-15, PLAN §12.52) and are paid more. (`simcs scenario
        /// first-light 192`, 2026-10-15: 172, 128 and 117 of 192; against a Veteran 73 by taking the line, 55 by breaking
        /// him or leaving him no men.) Since Soldiering (PLAN §12.64: the men holding the line stay in it) the Americans'
        /// will is 0.4 and the VC's 0.55, not 0.5 each: at 0.5 a Veteran held 98 of 192 from them; with theirs at 0.4 and
        /// below it no longer breaks, and the VC's at 0.55 gives 126.
        /// With the mind (PLAN §12.77) the VC's will is 0.75: 95 of 192 at 0.55, 112 at 0.65, 115 at 0.75. A longer clock did
        /// not help the Americans (at 0.65: 114 with 480 s, 111 with 540 s); the line is taken early or not at all.
        /// With Formation (PLAN §12.105) the VC's will is 0.55: at 0.75 the Americans won 145 of 192, 121 at 0.55, 100 at 0.45; their own will moved it little (141 to 145 from 0.4 to 0.7). With Eyes and Overwatch (§12.109) 0.45: 135 at 0.55, 129 at 0.5, 126 at 0.45.
        /// With the third lane (PLAN §12.124) the line is three positions, and the VC hold it thin: as they were the Americans won 161
        /// of 192, most by leaving them no men. Their will moved it little (157 at 0.3; floored at 133 below 0.25, where it never
        /// breaks); their opening a great deal (143 with 10 men, 103 with 11); their pay most smoothly: with 10 men and a will of
        /// 0.25, 133 at 0.9, 123 at 0.93 (115 on the next 192 seeds), 120 at 0.95, 98 at 1.0.
        /// With Nook and Scatter (PLAN §12.202, §12.203: the men who hold the line look after themselves in it) nine men and 0.96:
        /// with ten, 110 of 192, and neither their pay (111 at 0.9), their will (111 at 0.29) nor the Americans' pay (111 at 1.5) moved it;
        /// with nine, 130 at 0.93, 126 at 0.95, 120 at 0.96, 115 at 0.97. With Skirt, and men who fire back at whoever fires at them from the
        /// side (§12.204, §12.202), 0.94: 129 at 0.93, 122 at 0.94, 111 at 0.96. With Across (PLAN §12.205: men in the line fire at whoever is
        /// nearest, in whichever lane) 0.9: at 0.94 he won 50 of 96, at 0.91 57, at 0.9 124 of 192, at 0.88 66 of 96.
        /// </summary>
        public static readonly Scenario FirstLight = new Scenario
        {
            Id = "first-light", Title = "FIRST LIGHT", DateLine = "CENTRAL HIGHLANDS · NOVEMBER 1965 · PLAYING: US INFANTRY",
            Briefing = "The patrols found where the mortars are coming from: a line of fighting positions dug into the treeline, eight hundred metres up the track. Battalion wants it gone before the sun is over the ridge.\n\nThey are dug in and they know you are coming. Take their line in all three lanes, the berm, the trench and the logs at the treeline, and hold it. A line with one position still in their hands is not taken.",
            Orders = new[] { "Take their line in all three lanes: the berm, the trench and the logs, ALL at once", "Or break their will", "When the clock runs out the attack is called off" },
            Mode = MatchMode.Assault, ClockSeconds = 420, Attacker = Side.Us, LineBack = 1, Plays = Side.Us, Length = MatchLength.Standard,
            Carriers = true,
            Us = new Means { Opening = 8, Income = 1.4, Will = 0.4 },
            Vc = new Means { Opening = 9, Income = 0.9, Will = 0.25 },
        };

        /// <summary>
        /// A standard match, as the VC, against an enemy with more of everything: the Americans are paid 1.15
        /// to the VC's 1 (a fifth more until Bearing, PLAN §12.41: at 1.2 the VC player won 108 of 192 against a
        /// Veteran). The VC open with twice the points, for the ground, and their will lasts longer.
        /// (`simcs scenario earth-fights 192`, 2026-10-15: 159, 148 and 113 of 192.) Since Soldiering (PLAN §12.64) their
        /// will is 0.5, not 0.65: at 0.65 the VC player won 105 of 192 against a Veteran, at 0.52 127.
        /// With the mind (PLAN §12.77) the VC's will is 0.55: 155 of 192 at 0.5, 149 at 0.55, 144 at 0.6.
        /// With Formation (PLAN §12.105) the VC's will is 0.7: at 0.55 the VC player won 164 of 192, 151 at 0.7, 143 at 0.8. With Eyes and Overwatch (§12.109) 0.4: 98 at 0.7, 112 at 0.5, 123 at 0.4.
        /// With the third lane (PLAN §12.124), unchanged: 125. With Across (PLAN §12.205) 0.3: at 0.4 he won 52 of 96, at 0.3 127 of 192, at 0.22 69 of 96.
        /// </summary>
        public static readonly Scenario EarthFights = new Scenario
        {
            Id = "earth-fights", Title = "THE EARTH FIGHTS", DateLine = "CENTRAL HIGHLANDS · DECEMBER 1965 · PLAYING: LOCAL FORCE VC",
            Briefing = "The Americans have built their firebase on ground your people have farmed, dug and fought over for twenty years. They have artillery on call and aircraft overhead, and more of everything except one thing: they do not know where you are.\n\nYou have no guns to answer theirs. You have the ground. Let them walk onto it.",
            Orders = new[] { "Break the Americans' will", "Lay traps ahead of their advance [Q] [W] [E]", "Dig a tunnel [R] to come up where they do not expect you" },
            Attacker = Side.Vc, Plays = Side.Vc, Length = MatchLength.Standard,
            Carriers = true,
            Us = new Means { Income = 1.15 },
            Vc = new Means { Purse = 2, Will = 0.3 },
        };

        /// <summary>
        /// Rice Fields (the owner, 2026-10-15; PLAN §12.55-56): a standard match, either side, on the lowlands map: the VC
        /// out of the forest in the west, the river and its bridge in the middle, the Americans' base at the top of the
        /// paddies in the east. The river (MatchOptions.Water) and the steps (Heights) are the defender's: the VC have to
        /// cross the one and climb the other, so they are paid more and their will lasts longer; a player's Americans,
        /// who leave their high ground with every squad they raise, open with two squads and their will lasts a little
        /// longer. (`simcs scenario rice-fields 192 level=veteran`, 2026-10-16: as the Americans 132 of 192, mean 251 s; as
        /// the VC 122, mean 220 s. Without its means: 158 and 80.) Since Soldiering (PLAN §12.64) a player's Americans lose
        /// 0.6 of the will they would (0.8 before: 76 of 192 at 0.8, 124 at 0.65), and the computer's lose a quarter more
        /// (a VC player won 92 against them as they were, 120 at 1.2).
        /// With the mind (PLAN §12.77) both sides' wills are shorter, so fewer matches run to the clock: the VC's 1.2, a
        /// player's Americans' 0.8 (123 of 192, mean 400 s, 27 at the clock; at 0.6 against the VC's 0.9, 120 with 65 at
        /// the clock), the computer's Americans' 2.4 (a VC player wins 139; 132 at 2.2, 143 at 2.6).
        /// With Formation (PLAN §12.105), unchanged: as the Americans 131 of 192, as the VC 144. With Eyes and Overwatch (§12.109) the VC's will is 1.0 and a player's Americans' 1.1: as the VC 114 at 1.2, 124 at 1.0; as the US 169 at 0.8 (the VC's 1.2), 129 at 1.0, 117 at 1.1, 107 at 1.2.
        /// With Settle (PLAN §12.201: squads no longer stand short of the river) a player's Americans lose 0.88 of the will they would: at 1.1 he won 39 of 96, at 0.88 123 of 192, at 0.82 67 of 96. As the VC, 129.
        /// With Nook and Scatter (PLAN §12.202, §12.203) 0.95: at 0.88 he won 139 of 192, at 0.95 121 (128 with the last of it, §12.204). As the VC, 140 (132).
        /// With Across (PLAN §12.205) 0.9, and the computer's Americans' 2.8: as the US 54 of 96 at 0.95, 121 of 192 at 0.9, 67 of 96 at 0.85; as the VC 56 of 96 at 2.4, 58 at 2.6, 128 of 192 at 2.8.
        /// </summary>
        public static readonly Scenario RiceFields = new Scenario
        {
            Id = "rice-fields", Title = "RICE FIELDS", DateLine = "BONG SON PLAIN · JANUARY 1966",
            Briefing = "The paddies step down from the base to the river, dike by dike, and the forest begins on the far bank. Two timber bridges carry the near and the back lanes over. Between them there is no bridge: men wade, chest deep, and a man in the water cannot fire back.\n\nWhoever holds the bridges holds the crossing. Break their will before they break yours.",
            Orders = new[] { "Break the enemy's will to fight", "Bridges carry the near and the back lanes: hold them", "The middle lane crosses through the water: a man in it is easily shot" },
            Map = Maps.RiceFields,
            Us = new Means { Will = 2.8 },
            Vc = new Means { Income = 1.4, Will = 1.0 },
            UsPlaying = new Means { Will = 0.9, Opening = 8 },
        };

        /// <summary>
        /// LZ X-Ray (PLAN §12.85): a siege, as the Americans, on the map of the same name. The North Vietnamese come down
        /// off the mountain and over the knoll; the Americans have to hold until the relief walks in. The knoll is the
        /// fight: from its crest a side sees both slopes and shoots down them (Heights, Slopes). Its means are measured at
        /// 192 seeds against a Veteran (`simcs scenario lz-x-ray 192 side=us level=veteran`, 2026-11-26), the American player
        /// at the low end of the band (the owner, 2026-11-18): The Wire's means, the Americans' will 0.56. At The Wire's 0.62
        /// they held 87 of 192 on the first ground, with a 6 m knoll and a steeper mountain. On this one: at 0.55, 125; at
        /// 0.56, 119; at 0.57, 115; at 0.6, 105; at 0.56 with the hill's rules off (`noheights noslopes`),
        /// 132: the mountain helps the North Vietnamese more than the knoll helps the Americans.
        /// With Air Cav (MatchOptions.AirCav, Day 6: the Americans' squads come in by helicopter) the player's Americans
        /// held 155 of 192 at 0.56: a squad off a helicopter is on the knoll's back slope in a knot, not filing on from the
        /// map's end. At 0.66, 119; at 0.72, 94; at 0.78, 67 (and 118 at 0.66 once a lift brought down came down on the
        /// map, not past its end). Measured again for Day 6's batch B (PLAN §12.86) on the rules as committed: 128 at 0.66,
        /// 123 at 0.67, 115 at 0.68, 107 at 0.7; their will is 0.675, 119.
        /// With Formation (PLAN §12.105) the Americans' will is 0.58: at 0.675 they won 78 of 192, 113 at 0.6, 122 at 0.58, 135 at 0.55. With Eyes and Overwatch (§12.109) 0.7: 166 at 0.58, 124 at 0.7.
        /// With Spread (PLAN §12.104: nobody piled at a trench's end, the Americans' extras on a foxhole line's lip or on a
        /// knee in it) the 0.675 held 104 of 192, and 107 of the next 192 seeds (`from=193`), where without the rule they
        /// held 107 too: 113 a block without it, 105.5 with it. At 0.665, 109 and 109; at 0.66, 109 and 111; at 0.65, 117
        /// and 115; at 0.64, 122 and 120. Their will alone was 0.65.
        /// With Settle (PLAN §12.201) 0.75: at 0.7 he won 70 of 96, at 0.75 117 of 192.
        /// With Nook and Scatter (PLAN §12.202, §12.203) 0.72: at 0.75 he won 55 of 96, at 0.72 126 of 192 (128 with the last of it, §12.204), at 0.68 66 of 96.
        /// </summary>
        public static readonly Scenario LzXRay = new Scenario
        {
            Id = "lz-x-ray", Title = "LZ X-RAY", DateLine = "IA DRANG VALLEY · NOVEMBER 1965 · PLAYING: US INFANTRY",
            Briefing = "Eight Hueys at a time into a clearing at the foot of a mountain. By one in the afternoon the mountain is coming down on you: two North Vietnamese regiments against one battalion of the 7th Cavalry.\n\nBetween the clearing and the mountain there is a knoll. Whoever holds its crest sees both slopes. Hold the LZ until the relief walks in.",
            Orders = new[] { "Hold until the clock runs out", "If your will breaks first, X-Ray is overrun", "The knoll's crest sees both ways: men going up it are slow" },
            Map = Maps.LzXRay,
            Mode = MatchMode.Siege, ClockSeconds = 300, Attacker = Side.Vc, Plays = Side.Us, Length = MatchLength.Standard,
            Us = new Means { Opening = 4, Will = 0.72 },
            Vc = new Means { Opening = 12, Income = 1.5, Will = 0.6 },
        };

        /// <summary>
        /// The Creek Bed (Day 6 of PLAN §12.80): an assault, as the North Vietnamese, on LZ X-Ray the next morning. Up the
        /// dry creek bed and onto the knoll: seven minutes to take the Americans' line on its crest, the foxholes in the
        /// near lane and the big termite mound in the far, and hold both. The Americans open dug in on the knoll, and their
        /// squads come in by helicopter (AirCav): a rocket man near the LZ can bring one down with its squad aboard.
        /// Measured at 192 seeds against a Veteran (`simcs scenario creek-bed 192 level=veteran`, 2026-11-26), a PAVN player
        /// higher in the band than an American (the owner, 2026-11-18): with the Americans' will 0.6 and his 0.75, 110; 0.6
        /// and 0.6, 116; 0.6 and 0.5, 125; 0.7 and 0.6, 130; 0.7 and 0.5, 141 (98 by taking the crest); 0.75 and 0.5, 144.
        /// At 0.7 and 0.5 once a lift brought down came down on the map, not past its end: 139.
        /// With Formation (PLAN §12.105) the PAVN's will is 0.7: at 0.5 he won 166 of 192, 148 at 0.6, 138 at 0.7. With Eyes and Overwatch (§12.109), unchanged: 123.
        /// With Spread (§12.104) merged with Eyes and Overwatch (§12.110) the Americans' will is 0.8: at 0.7 he won 110 of 192,
        /// 103 at 0.62, 108 at 0.66, 116 at 0.76, 132 at 0.82; his own at 0.76 (theirs 0.7), 107.
        /// With Nook, Scatter and Skirt (PLAN §12.202 to §12.204) the Americans' will is 0.86: at 0.8 he won 110 of 192, 122 at 0.86, and 120
        /// with his own at 0.6. With Across (PLAN §12.205) 1.0: at 0.86 he won 53 of 96, at 0.95 58, at 1.0 128 of 192, at 1.05 65 of 96.
        /// </summary>
        public static readonly Scenario CreekBed = new Scenario
        {
            Id = "creek-bed", Title = "THE CREEK BED", DateLine = "IA DRANG VALLEY · 15 NOVEMBER 1965 · PLAYING: PAVN",
            Briefing = "Before dawn the regiment came down off the mountain into the dry creek bed. It runs to the foot of the knoll, and the Americans' foxholes are on its crest, with their helicopters setting down behind it.\n\nGo up the creek bed and take the crest: the foxholes and the great termite mound beside them, and hold both. Their helicopters fly in low over the clearing: a rocket can bring one down with its squad aboard.",
            Orders = new[] { "Take the crest: the foxholes in the near lane and the termite mound in the far: hold BOTH at once", "Or break their will", "RPG teams near their LZ fire on the helicopters coming in" },
            Map = Maps.LzXRay,
            Mode = MatchMode.Assault, ClockSeconds = 420, Attacker = Side.Vc, LineBack = 2, Plays = Side.Vc, Length = MatchLength.Standard,
            Us = new Means { Opening = 8, Will = 1.0 },
            Vc = new Means { Opening = 8, Income = 1.4, Will = 0.7 },
        };

        /// <summary>
        /// Broken Arrow (Day 6 of PLAN §12.80): a siege, as the Americans, on LZ X-Ray on the morning of the 15th, when C
        /// Company's line was overrun and every aircraft in the country was sent to it. Five minutes to hold against more
        /// men than The Wire's, with the air: the strike, napalm on the mountain's forest, the guns, and the points to call
        /// them. Measured with a player who calls them (`simcs scenario`'s stand-in calls the aircraft in this one), at 192
        /// seeds against a Veteran (2026-11-26): with the Americans' income 1.6 and twice the points to open with, he won
        /// 184, the air breaking the North Vietnamese in 183; their will at 0.35 or 0.25 changed little (179, 179). With
        /// theirs at 0.3 it is the Americans' income: at 1.2, 128; 1.15, 107; 1.1, 114 (one block of seeds is ten off another).
        /// Day 6's batch B on the rules as committed (PLAN §12.86): 118 at 1.2, the band's low end, where it stays.
        /// With Formation (PLAN §12.105) the Americans' will is 0.62: at 0.66 they won 111 of 192, 120 at 0.62. With Eyes and Overwatch (§12.109) 0.76: 164 at 0.62, 144 at 0.72, 127 at 0.76, 112 at 0.8.
        /// With Settle (PLAN §12.201) 0.88: at 0.76 he won 69 of 96, at 0.8 67, at 0.84 63, at 0.88 114 of 192.
        /// With Nook and Scatter (PLAN §12.202, §12.203) 0.82: at 0.88 he won 106 of 192, at 0.82 119 (123 with the last of it, §12.204).
        /// With Across (PLAN §12.205) 0.8: at 0.82 he won 57 of 96, at 0.8 129 of 192.
        /// </summary>
        public static readonly Scenario BrokenArrow = new Scenario
        {
            Id = "broken-arrow", Title = "BROKEN ARROW", DateLine = "IA DRANG VALLEY · 15 NOVEMBER 1965 · PLAYING: US INFANTRY",
            Briefing = "At first light they came through C Company's line. The battalion has sent the code word: Broken Arrow, an American unit about to be overrun. Every aircraft in Vietnam that can reach X-Ray is on its way.\n\nYou have the air. Call it close and call it often. Hold until the relief walks in.",
            Orders = new[] { "Hold until the clock runs out", "Call the air strike [R] and napalm on the forest [Y]: your points come fast", "Danger close: bombs and napalm do not know whose men are under them" },
            Map = Maps.LzXRay,
            Mode = MatchMode.Siege, ClockSeconds = 300, Attacker = Side.Vc, Plays = Side.Us, Length = MatchLength.Standard,
            UsDeck = new[] { "us-rifle", "us-weapons", "us-mg", "us-arty", "us-smoke", "us-medevac", "us-airstrike", "us-napalm", "us-frag" },
            Us = new Means { Opening = 4, Income = 1.2, Purse = 2, Will = 0.8 },
            Vc = new Means { Opening = 16, Income = 1.8, Will = 0.3 },
        };

        /// <summary>
        /// The Crossing (PLAN §12.113): an assault, as the Americans, on Rice Fields, the 1st Cavalry on the Bong Son plain in
        /// Operation Masher, early 1966. The other way from Rice Fields: down off their own steps, over both bridges and through
        /// the ford, to take the VC's line on the west bank, the trench short of each bridge and the reeds above the ford, and
        /// hold all three at once. Its numbers are measured in §12.113 (`simcs scenario the-crossing 192 level=veteran`).
        /// With Hearing and Refuse (PLAN §12.200) the VC's will is 0.54: at 0.45 he won 51 of 96, at 0.54 125 of 192, at 0.57 135.
        /// With Settle (PLAN §12.201) 0.58: at 0.54 he won 55 of 96, at 0.58 131 of 192, at 0.6 66 of 96.
        /// With Across (PLAN §12.205) 0.7: at 0.58 he won 46 of 96, at 0.68 56, at 0.7 128 of 192, at 0.75 134.
        /// </summary>
        public static readonly Scenario TheCrossing = new Scenario
        {
            Id = "the-crossing", Title = "THE CROSSING", DateLine = "BONG SON PLAIN · FEBRUARY 1966 · PLAYING: US INFANTRY",
            Briefing = "For a week they have shot at your patrols from across the river and slipped back into the forest. Now they have dug in along the west bank to hold the crossings: a trench short of each bridge, and the reeds above the ford between them.\n\nGo down the steps and over. Take the west bank, all three, and hold them together: a crossing they still hold is a crossing they can come back over.",
            Orders = new[] { "Take the west bank: the trench at each bridge and the reeds at the ford: hold ALL THREE at once", "Or break their will", "A man wading the ford cannot fire back: cross at the bridges, or under smoke" },
            Map = Maps.RiceFields,
            Mode = MatchMode.Assault, ClockSeconds = 480, Attacker = Side.Us, LineBack = 2, Plays = Side.Us, Length = MatchLength.Standard,
            Us = new Means { Opening = 12, Income = 1.4, Will = 0.4 },
            Vc = new Means { Opening = 10, Income = 0.97, Will = 0.7 },
        };

        /// <summary>
        /// The Dikes (PLAN §12.114): an assault, as the North Vietnamese, on Rice Fields, the other way from The Crossing. Out of
        /// the forest at night, over the bridges and the ford, and up the paddies' steps to take the Americans' line on them:
        /// the shell holes on the third step in the near and the back lanes and the sluice gate in the far (`LineBack = 3`),
        /// and hold all three at once; nine minutes. Measured at 192 seeds against a Veteran (`simcs scenario the-dikes 96
        /// level=veteran [from=97]`, 2026-12-08), a PAVN player higher in the band than an American, as The Creek Bed's: with
        /// the line on the fourth step (`back=2`) and eight minutes he won 21 to 49 of 96, the clock running out on him; on the
        /// third step, nine minutes, the Americans opening with 6 men to his 14, their income 0.8 to his 1.4 and their will
        /// 0.5 to his 0.3, 61 and 77 of 96, 138 (the line taken in 46 and 59); at their income 0.75, 62 and 70, 132.
        /// At night (MatchOptions.Night, PLAN §12.117), as it is fought: 54 and 70, 124; his men are seen less far, but every
        /// one who fires is seen as far as ever, and it is he who has to fire to take a hole.
        /// With Settle (PLAN §12.201) the Americans' income is 0.9: at 0.8 he won 78 of 96, at 0.9 122 of 192. (Their will does not move
        /// it, for he wins by taking the line: 78 of 96 at 0.46, 81 at 0.43. Opening with 8, 75.)
        /// </summary>
        public static readonly Scenario TheDikes = new Scenario
        {
            Id = "the-dikes", Title = "THE DIKES", DateLine = "BONG SON PLAIN · MARCH 1966 · PLAYING: PAVN",
            Briefing = "The Americans crossed the river last month and called the plain theirs. Tonight the regiment comes back over it. Their base is on the top step; below it they hold the paddies, dike by dike, down to the water.\n\nCross where you can, and climb. Take their line on the third step, all three lanes of it, and hold it: from there their base is under your guns.",
            Orders = new[] { "Take their line on the steps: the shell holes in the near and back lanes, the sluice gate in the far: hold ALL THREE at once", "Or break their will", "It is night: a man is hard to see until he fires, and then his flash gives him away" },
            Map = Maps.RiceFields,
            Mode = MatchMode.Assault, ClockSeconds = 540, Attacker = Side.Vc, LineBack = 3, Plays = Side.Vc, Length = MatchLength.Standard,
            TimeOfDay = "night",
            Us = new Means { Opening = 6, Income = 0.9, Will = 0.5 },
            Vc = new Means { Opening = 14, Income = 1.4, Will = 0.3 },
        };

        /// <summary>
        /// The Sappers (PLAN §12.125): a siege, as the Americans, on the firebase at night (MatchOptions.Night). A local-force
        /// battalion's sappers come through the wire in the dark with satchel charges, cells and rocket teams behind them, up
        /// all three lanes and the new one under the treeline (§12.124); the Americans hold until first light. No aircraft at
        /// night and no carriers inside the wire: the guns, the mortars of the weapons squads, the machine guns and the medevac.
        /// Measured at 192 seeds against a Veteran (`simcs scenario sappers 192 level=veteran [will=]`, 2026-12-08), a player's
        /// Americans at the band's low end: with The Wire's means and six minutes they held 24 of 96. With the VC's riflemen their
        /// deck's cells (Captain.Raise; before, the commander's fallback raised NVA squads anyway): the Americans' will at 0.45,
        /// 136 of 192; 0.5, 119; 0.55, 98; 0.6, 73.
        /// With Hearing and Refuse (PLAN §12.200) the Americans' will is 0.53: at 0.5 he won 72 of 96, at 0.53 123 of 192, at 0.55 113.
        /// With Nook and Scatter (PLAN §12.202, §12.203) 0.5: at 0.53 he won 53 of 96, at 0.5 115 of 192 (131 with the last of it, §12.204).
        /// With Across (PLAN §12.205) 0.53: at 0.5 he won 72 of 96, at 0.53 128 of 192, at 0.55 53 of 96, at 0.6 37.
        /// </summary>
        public static readonly Scenario TheSappers = new Scenario
        {
            Id = "sappers", Title = "THE SAPPERS", DateLine = "CENTRAL HIGHLANDS · MARCH 1966 · PLAYING: US INFANTRY",
            Briefing = "Two in the morning, and the trip flares are going up along the wire. Sappers: stripped to their shorts, satchel charges on their backs, and a battalion in the treeline waiting for them to open the way.\n\nNo aircraft will come before dawn. Keep them out of your positions, and hold until first light.",
            Orders = new[] { "Hold until first light: the clock", "It is night: they are close before you see them, and a muzzle flash gives a man away", "Sappers throw satchel charges into a position they reach: keep them off it" },
            Mode = MatchMode.Siege, ClockSeconds = 360, Attacker = Side.Vc, Plays = Side.Us, Length = MatchLength.Standard,
            TimeOfDay = "night",
            UsDeck = new[] { "us-rifle", "us-weapons", "us-mg", "us-sniper", "us-arty", "us-smoke", "us-medevac", "us-frag" },
            VcDeck = new[] { "vc-cell", "vc-rpg", "vc-sapper", "vc-marksman", "vc-spider", "vc-frag" },
            Us = new Means { Opening = 4, Will = 0.53 },
            Vc = new Means { Opening = 12, Income = 1.5, Will = 0.6 },
        };

        /// <summary>
        /// The Razorback (PLAN §12.151): a standard match on the terraced ridge, either side, built for the soldier's view:
        /// short sight (the terraces, the rocks and bamboo, a morning mist), musters at the ground a side holds and the PAVN's
        /// caves, points at 2.0 a second and a muster every 4 s, 32 men a side at most. Its numbers are measured in §12.151.
        /// With Settle (PLAN §12.201) a player's Americans lose 0.84 of the will they would: at 0.9 he won 111 of 192, at 0.86 115, at 0.84 121. As the PAVN, 129.
        /// With Nook and Scatter (PLAN §12.202, §12.203) 0.92: at 0.8 he won 135 of 192, at 0.83 131, at 0.87 127, at 0.92 121 (129 with the last of it, §12.204). As the PAVN, 119 (118).
        /// </summary>
        public static readonly Scenario Razorback = new Scenario
        {
            Id = "razorback", Title = "THE RAZORBACK", DateLine = "QUANG TRI · SEPTEMBER 1966",
            Briefing = "A ridge of grey rock over three valleys, its slope cut into terraces, and caves in its face that the PAVN have held since the summer. The mist lies on it until the sun is high.\n\nThree lanes up the steps: the paddy trail at the foot, the trench terrace, the cliff path under the rock. Hold the banyan in the middle and you come into the fight there. No clock but the men's own will.",
            Orders = new[] { "Break the enemy's will to fight", "Your squads come in at the furthest position you hold with no enemy near it", "The PAVN come out of their caves: take the ground in front of a cave to shut it" },
            Map = Maps.Razorback,
            Weather = "mist",
            Cp = 2.0, MusterSeconds = 4, Cap = 32,
            UsPlaying = new Means { Opening = Means.None, Will = 0.92 },
            Us = new Means { Will = 0.65 },
        };

        /// <summary>
        /// Up the Steps (PLAN §12.152): an assault, as the Marines, on The Razorback. Past the banyan and over the gully, take
        /// the PAVN's second line (`LineBack = 1`: the log revetment on the paddy trail, the trench behind the step on the
        /// terrace, the trench under the cliff) and hold all three at once, while their caves keep sending men down the slope
        /// behind it. Its numbers are measured in §12.152; since §12.153 the PAVN open with 15 and are paid 0.9 (12 and 1.1 before,
        /// when a Recruit was no easier than a Veteran): 86 of 96 against a Recruit, 129 of 192 a Veteran, 40 of 96 the Elite.
        /// Since a cave's men come on in its mouth (§12.155) they open with 14: 86 of 96, 131 of 192, 50 of 96.
        /// With Across (PLAN §12.205) they are paid 0.88: at 0.9 he won 113 of 192, at 0.88 118, at 0.87 128. (Their will does not move it: 58 of 96 at 0.33, 59 at 0.36.)
        /// </summary>
        public static readonly Scenario UpTheSteps = new Scenario
        {
            Id = "up-the-steps", Title = "UP THE STEPS", DateLine = "QUANG TRI · SEPTEMBER 1966 · PLAYING: US MARINES",
            Briefing = "Two days of air strikes on the ridge, and the PAVN are still in it. Their works are dug into the terraces above the gully, two lines of them, and the caves behind feed them men faster than the bombs take them away.\n\nGo up the steps. Take their second line, in all three lanes, and hold it: once it is yours, the caves are shut.",
            Orders = new[] { "Take their second line: the logs on the paddy trail, the trench on the terrace, the trench under the cliff: hold ALL THREE at once", "Or break their will", "They come out of the caves while no Marine is near them: the closer you get, the fewer come" },
            Map = Maps.Razorback,
            Weather = "mist",
            Mode = MatchMode.Assault, ClockSeconds = 360, Attacker = Side.Us, LineBack = 1, Plays = Side.Us, Length = MatchLength.Standard,
            Cp = 2.0, MusterSeconds = 4, Cap = 32,
            Us = new Means { Opening = 8, Income = 1.4, Will = 0.4 },
            Vc = new Means { Opening = 14, Income = 0.88, Will = 0.3 },
        };

        public static readonly Scenario[] All = { Firebase, TheWire, FirstLight, EarthFights, RiceFields, LzXRay, CreekBed, BrokenArrow, TheCrossing, TheDikes, TheSappers, Razorback, UpTheSteps };

        /// <summary>The scenario of that name, or null.</summary>
        public static Scenario ById(string id)
        {
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }
    }
}
