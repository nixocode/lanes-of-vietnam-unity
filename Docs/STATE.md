# The state of the game (2026-12-08; `main` at 7274602, every thread's work on `claude/project-thread-6r3nfo`)

Read this first. It says what is built and what is open, each line pointing to the `PLAN.md` section that is the
record behind it. `PLAN.md` is 9,900 lines and stays the record; this page is kept short and kept current: whoever
finishes a piece of work changes its line here in the same commit, and re-takes "Measured" when a pin moves.

## Where it stands

- **Live:** https://lanes-of-vietnam-65.vercel.app, deployed with `tools/deploy.sh prod` from the build of 1 December
  (§12.91). Every served file checked byte for byte against the staged copy.
- **Content:** three maps (the firebase, Rice Fields, LZ X-Ray), eight operations, a campaign through all eight in date
  order, alternating sides (§12.86). 33 rules, each behind its `MatchOptions` flag, all on in the game.
- **The look:** the owner, 2026-12-06: "still looks relatively early access". Ranked in `Docs/audit/EARLY-ACCESS-AUDIT.md`;
  its eight items are under "Open" below.

## The integration branch (2026-12-08)

`claude/project-thread-6r3nfo` is `main` with every thread's pushed work merged and checked together (PLAN §12.110,
§12.111): Spread, Formation, Eyes and Overwatch, Phones, the soldier's view and Possess with its rifle, the new clips, the
Mac's look checklist, framing, map dressing and plants, and Hulls with carriers on the firebase's four operations.
`determinism` ok; EditMode without Unity 189/189; `tools/viewcheck/run.sh` (the View compiled against Unity's engine
DLLs, without Unity) 0 errors. Its pins are CLAUDE.md's `claude/project-thread-6r3nfo` lines; the table below is `main`'s.

## Measured on `main` (2026-12-06, in a cloud session)

`dotnet build tools/simcs/SimCs.csproj -c Release` on .NET 8.0.134 (Ubuntu's `dotnet-sdk-8.0`), then each line of
CLAUDE.md's pins through `simcs.dll`. **`determinism`: ok. Every pin below matches, ticks and final hash.**

| CLAUDE.md line (flags added each step) | seed | ticks, final | |
|---|---|---|---|
| `hash` (parity baseline, every flag off) | 1 | 4390 `2256114725u` | match |
| `frag smoke drill fieldcraft arms senses gunnery ammo map` (playtest 8) | 1 | 2725 `988759736u` | match |
| + `tactics fortune` (playtest 9) | 1 | 2719 `4215652832u` | match |
| + `firecontrol` | 1 | 5070 `1731903378u` | match |
| + `ballistics` | 1 | 3493 `2457736883u` | match |
| + `vantage` / with `aiposts` | 1 | 3493 `2586780023u` / 4236 `1179344068u` | match |
| + `commander` | 1 | 5206 `4057359457u` | match |
| + `cohesion` | 1 | 2524 `3667431746u` | match |
| + `bearing` | 1 | 7104 `465850309u` | match |
| + `inbound` | 1 | 5581 `591451121u` | match |
| + `emplace satchel` | 1 | 5581 `1240054123u` | match |
| + `destruction` | 1 | 5581 `3526591710u` | match |
| + `shootdown` | 1 / 7 | 5581 `3526591710u` / 4870 `2300756334u` | match |
| + `strike` | 1 | 5581 `3126363294u` | match |
| + `strike soldiering` | 1 | 3726 `699726964u` | match |
| + `mind` (without strike, soldiering) | 1 / 7 | 1918 `2084746949u` / 5702 `2341797018u` | match |
| + `strike soldiering flank` | 1 / 7 | 4358 `3672172536u` / 5298 `2638242403u` | match |
| + `... flank shock`, and with `airframe` | 1 / 7 | 5061 `3035439900u` / 4411 `1805613440u` | match |
| `shootdown water heights map=ricefields` (no `map`) | 1 | 4146 `4094085984u` | match |
| the same + `strike soldiering` | 1 | 2724 `4191710836u` | match |

`scenario hash 1`, the game as it is (the latest pin for each operation, §12.86 and §12.103): all eight match.

| operation | ticks, final | | operation | ticks, final | |
|---|---|---|---|---|---|
| the firebase | 5064 `2772541688u` | match | rice-fields | 1743 `4017562159u` | match |
| The Wire | 4830 `3054509907u` | match | lz-x-ray | 3794 `2845835949u` | match |
| First Light | 3790 `85097931u` | match | creek-bed | 4848 `2958443235u` | match |
| The Earth Fights | 8241 `1357472542u` | match | broken-arrow | 6000 `2341637465u` | match |

Also matching: the doctrine pin (`scenario firebase hash 1 usperks=… vcperks=…`, 5568 `68315786u`), the veterans pin
(`usvets=… vcvets=…`, 4551 `3273219849u`), the firebase without the rules after Strike (`nosoldiering noflank noshock
noairframe nomind noarmour`, 6448 `373562849u`) and Rice Fields the same without `noarmour` (1975 `2845348889u`).

The `scenario hash 1` lines CLAUDE.md gives for `scenarios`, `smooth`, `callins`, `classes`, `destruction`,
`playtest-11`, `playtest-12`, `strike`, `ai` and `lanes` are those branches' history: each operation has been re-pinned
since, so they are not expected to match `main` and were not taken. One is out of date in CLAUDE.md itself: `scenario
rice-fields hash 1 nosoldiering` (2566 `11572162u`) was before Rice Fields' wills moved in §12.77; `SimTests` now pins
the line above (1975 `2845348889u`), and the old command alone gives 1737 `416863790u` on `main`.

**EditMode without Unity:** `tools/editrun` built and run with the same `dotnet` (its `run.sh` needs zsh, so by hand):
**165 passed, 0 failed, 0 skipped**, 2 min 39 s. The first time it has been run in a cloud session.

Not re-taken here (each needs the Mac, or is a balance run): PlayMode (65/0/1 last, §12.101), frame times, the
download, the 192-seed balance (last numbers below).

## Built

### The rules (each a `MatchOptions` flag; off, the match is what it was to the bit)

| rules | PLAN |
|---|---|
| Frag, SquadSmoke, Drill, Fieldcraft (stand-off, strongpoints, melee), Arms (a weapon to every class) | §10a, §12.15, §12.16 |
| Senses (who sees whom), Gunnery, Ammo | §12.18, §12.19, §12.24 |
| Tactics (open fire on sight, close by bounds), Fortune (men who differ, luck) | §12.26 |
| FireControl (the likeliest target, kept-up fire, assault by halves) | §12.29 |
| Ballistics (a miss goes somewhere), Vantage (the watchtower) | §12.33, §12.35 |
| Commander (the computer's), Cohesion (squads keep together) | §12.31, §12.36, §12.37 |
| Bearing (how a man carries himself) | §12.41 |
| Inbound (call-ins take time to arrive), FragCard | §12.45, §12.47 |
| Emplace, Satchel (every class its job), Destruction (the tower comes down), Shootdown (the medevac) | §12.48, §12.51, §12.53 |
| Water, Heights (Rice Fields' river and terraces) | §12.56 |
| Strike (bombs then napalm; napalm on the forest) | §12.61 to §12.63 |
| Soldiering (cover kept, the river crossed as soldiers cross it) | §12.64 |
| Mind (where a squad means to be and how it goes; on in the game since §12.77) | §12.69 to §12.75, §12.77, §12.79 |
| Flank, Shock, Airframe; perks (`UsPerks`, `VcPerks`), veterans, the campaign | §12.76 |
| Slopes (a hill men climb), AirCav (lifts into a landing zone) | §12.85, §12.86 |
| Armour (the M113 and its .50; nobody in its hull) | §12.102, §12.103 |
| Spread (nobody piled at a trench's end); Formation (on line in contact) | §12.104, §12.105 |
| Possess (take a man and walk him, aim and fire his rifle) | §12.106 to §12.108 |
| Marksman (his steady rifle finds its man), Stride (his run, his own men out of his way) | §12.169 |
| Eyes (seen from further), Overwatch (half covers while half goes) | §12.109 |
| Hulls (rockets reach a carrier from further; carriers on the firebase's four) | §12.111 |
| Hearing (a front, eyes that way, ears all round; a man by himself noticed for himself), Refuse (a squad turns men to its flank), Crossing (the walked man's lane is the one he stands in) | §12.200 |
| Settle (nobody to and fro on the spot, no squad standing for good, nobody stopped on his own man) | §12.201 |
| Nook (the cover by him, up when he can go, down when he cannot, back at whoever fires at him from the side) | §12.202 |
| Scatter (men get away from a grenade; the walked man is warned of one) | §12.203 |
| Skirt (men go round a carrier, nobody's place is under one) | §12.204 |
| Across (the better mark, whichever lane he is in; two who meet in the river fight there) | §12.205 |
| Pointman (the walked man sees a trap in time, going slowly) | §12.206 |
| Stones (the walked man throws one: they look round at it, and one goes to see) | §12.207 |

### Content and balance

- **Maps:** the firebase (two lanes, the tower, the bunker, trucks and jeep built as meshes, §12.43); Rice Fields (three
  lanes, the river, two bridges, §12.55 to §12.60, §12.65); LZ X-Ray (the knoll, the creek bed, termite mounds, worn
  ground, §12.85, §12.86, §12.101).
- **Operations at 192 seeds against a Veteran** (band 112 to 160, the US player at its low end), on the integration
  branch with every rule on (§12.110, §12.111): the firebase US 122 / VC 119, The Wire 119, First Light 124, The Earth
  Fights 126, Rice Fields US 121 / VC 125, LZ X-Ray 121, The Creek Bed 127, Broken Arrow 128.
- **Carriers** on the firebase's four operations, with rockets that reach them (Hulls, §12.111); not on the 1st Cavalry's (Rice Fields, Ia Drang).

### The view (built and verified on the Mac)

- **Soldiers:** six bodies (three a side), each man his own kit and stance (§12.72); 105 Mixamo clips (their `.meta` files in
  `Assets/_Licensed/Mixamo`), each man his own walk chosen by speed (§12.30, §12.95, §12.96); climbing trenches, ladders and the knoll (§12.87, §12.89).
- **The shot:** fire and smoke from sheets, a report and a kick for every round (§12.42); sourced weapons, CC BY
  (§12.44); rounds seen to land (§12.32).
- **Call-ins seen arriving:** the jet, the Huey, the medevac that can be brought down (§12.45, §12.53, §12.54).
- **Camera:** four views, a zoom to a man, follow (§12.78); a camera that follows the fight, LZ X-Ray seen from higher
  (§12.101).
- **HUD by mouse and keys:** the squad roster, orders by click, card tips (§12.84); the thinking view and the mark key
  (§12.66).
- **The look, Day 3:** haze with distance, a warmer sun, the grade, the sky in reflections (§12.83).
- **Performance:** the stress match and its driver (§12.81); 28.6 MiB before the start screen, Rice Fields' art fetched
  when chosen (§12.82); no frame over 33 ms in the stress match, mean about 6 ms at 2592x1370 (§12.92, §12.101).
- **Audio:** sourced recordings through a Web Audio port of the measured distance model; launcher reports and two
  pieces of music, credited (§12.6, §12.28 P7, §12.88).

## Open

### The audit's eight, in its order (`Docs/audit/EARLY-ACCESS-AUDIT.md`)

| # | what | where | status |
|---|---|---|---|
| 1 | The fight is a strip along the bottom of the frame; men 40 to 60 px tall | Mac | framed nearer on the firebase and Rice Fields (§12.105, the Mac's) |
| 5 | Broken Arrow's deck: the SPECIAL header hangs with no cards | Mac | done (§12.105, the Mac's) |
| 2 | Ia Drang's ground: flat brown with smears; trench walls stretched; mounds as cones | Mac, downloads | waits on the owner's yes to 16 Sketchfab picks (their list is not in the repository) |
| 4 | Smoke is a wall of flat billboards on Rice Fields | Mac | open |
| 3 | The dead look like dolls: splayed on slopes, helmets off, flat blood | Mac | open |
| 8 | No marker on the ground where an order sent a squad | Mac | built and compiled (§12.110); the Mac to look at it |
| 6 | Men pile at a full trench's end (the simulation's); men in the ground 7 to 9% kneeling and lying (the view's) | Cloud (pile), Mac | the pile: Spread (§12.104); the ground: open |
| 7 | Three bodies a side, the same faces | Mac, downloads | open |

The audit's token item, this page, is done; its other, a look checklist per map captured by one command, is Mac work.

### Known faults, measured and left

- **The pile at a trench's end** is the simulation's: a man with no place in cover lies where his squad stands
  (`Match.cs`, `m.Cover < 0`). A fix spreads them along the line or kneels them in the hole, behind a flag, with new pins
  and balance at 192 (§12.101). The branch `lz-lie` tried it in the view and lost on LZ X-Ray; not merged, not on GitHub.
- **Men in the ground:** kneeling 4 to 7% and lying 5 to 9% of their time (§12.177, on `x8o3r8`; 5 to 9 and 7 to 13 before); shoulders into steep banks with the
  head (§12.87, §12.93 no. 47, §12.101).
- **The dead on LZ X-Ray:** floating 3.4 man-seconds of 3,084 (25.4 in §12.100): done with, unless seen (§12.177).
- **The rifle's butt through the right sleeve** of an American on the run, in the soldier's view (§12.179): not looked into.
- **The prone slide:** 65 cm of the original 681 left; the fix costs ground conformance (§12.99).
- **Mixamo turns, halts and cover clips** fetched and measured; the turns cannot be wired, the others reach little of
  what they were for (§12.97, §12.98).
- **A flaky PlayMode test seen once:** `StrikeTests.Napalm_on_the_forest_burns_it_and_it_stays_burned` (§12.100).
- **The simulation lets men stand in a carrier's hull: fixed** (`Armour.Keep`, §12.103).

### Release targets (§12.80), as last measured

- Hitches and frame time: the two misses of §12.90 were the uncapped harness, not the player's game (§12.92).
- Download 28.6 MiB against 30: met (§12.82).
- Content: 3 maps (the firebase with three lanes since §12.124), 11 operations (The Sappers, §12.125) (The Crossing and The Dikes, §12.113-114), the campaign through all ten (§12.116): met (§12.86).
- **Still open:** the stranger test (someone new finishes the first operation); Safari, Firefox and Edge a minute each;
  the owner's batch and his yes on `captures/e/pairs.html` (§12.90, §12.91).

### Planned, in the owner's order

0. **The next goal (the owner, 2026-12-09): the most frames the screen can show, the picture as sharp as it is** (§12.142):
   the owner's screen held to its own rate (120 Hz on ProMotion), p95 within 8.3 ms, nothing given up at the top step.
   Stage 1, the ledger (`tools/browser/ledger.sh`), built; the Mac to run it. Stage 3, Auto aimed at the screen's own rate
   with the resolution given up last, built (not yet compiled).
1. The audit's items in its order, above.
2. The firebase's third lane: built and balanced (§12.124); the Mac to capture and play it.
3. Carriers on the other maps: done for the firebase's four with Hulls (§12.111); the 1st Cavalry's maps stay without.
4. More maps, each with what it brings: Khe Sanh, Cu Chi, Hill 937, the Mekong (§12.27, §12.80).
5. Voices; the .50's own recording (a download, the owner's word) (§12.80, §12.103).

### Waiting on the owner

- The 16 Sketchfab picks (audit item 2), and any other download.
- His yes on the look pairs; the stranger test; the other browsers (§12.90).
- Every push and every deploy.

## Keeping this page

- A change to a rule, a pin or a balance number: change its line here and in CLAUDE.md in the same commit.
- A new PLAN section: add its line under "Built" or "Open", and take it out of "Open" when it closes.
- "Measured" is re-taken whole when any pin moves, with the date and the command.

## Difficulty with every rule on (PLAN §12.112)

Recruit 73-94 of 96, Veteran 60-64 of 96 (the 192 balance halved), Elite 33-57 of 96; every side Recruit > Veteran > Elite. Steepest: The Earth Fights as the VC (94/63/33). Measured with `simcs scenario <id> 96 side=<s> level=recruit|elite`.

## Night (PLAN §12.117)

The rule `Night` (MatchOptions.Night): on where a scenario's TimeOfDay is "night" (The Dikes). Men seen at 0.6 of the way; a muzzle flash as far as ever. The view has no night grade yet (Mac).

## The firebase's third lane (PLAN §12.124)

A back lane at z -19, behind the far lane and the base's rear, with a bank between. `Maps.FirebaseTwoLanes` keeps the old
map for every pinned `hash ... map` line. Balance at 192 against a Veteran: the firebase US 122 (will 0.83) / VC 128; The
Wire 120 (the Americans' will 0.62); First Light 123 (the VC 10 men, pay 0.93, will 0.25; 115 on a second block); The Earth
Fights 125. Open: a squad told to advance in the middle lane is pinned in its rushes more often (`simcs advance`: 6 of 12
went further than untold, 9 of 11 on two lanes).

## The Sappers (PLAN §12.125)

An eleventh operation: a siege at night on the firebase, the Americans' to play, six minutes to first light; no aircraft,
no carriers, no NVA squads. 119 of 192 against a Veteran (the Americans' will 0.5). Not in the campaign.

## Sneaking, flanks and lanes (PLAN §12.200)

Three rules on `claude/project-thread-7afv9o`, on in the game. Hearing: each man has a front, sees that way best and hears what is
near him; the man the player walks by himself is noticed by degrees (a man looks, one comes to see, they have him). Refuse: a squad
turns men to an enemy on its flank. Crossing: the walked man is in the lane he stands in, and his squad comes over with him; X takes
his man in the next lane. And Settle (§12.201): men who went to and fro on the spot and squads that stood for good short of where they meant
to be do neither. Under fire each man looks after himself (Nook, §12.202), men get away from a grenade (Scatter, §12.203) and go round a
carrier (Skirt, §12.204). They fire at the better mark whichever lane he is in (Across, §12.205), and the walked man sees a trap in time
if he goes slowly (Pointman, §12.206). T throws a stone, and they look at that and send a man to see (Stones, §12.207; nobody walked,
nothing moves). The words over his view are in the HUD's lettering, and on a phone a finger turns him, which it did not (§12.208).
Balance at 192 against a Veteran with them on: the firebase US 118 / VC 127, The Wire 133, First Light 133, The Earth Fights 120, Rice
Fields US 125 / VC 126, LZ X-Ray 124, The Creek Bed 128, Broken Arrow 128, The Crossing 123, The Dikes 121, The Sappers 128, The
Razorback US 114 / PAVN 131, Up the Steps 120. Played out by a stand-in in 264 battles, one man going round their flank wins 185, 200
with a stone each time, the same man firing from the trench 207, nobody walked 133.
Open: the Mac to compile, test (`-testCategory Sneak`) and play it (in `tools/browser`: `sneak.json`, `grenade.json`, `trap.json`,
`stone.json`, and as on a phone `phone.json`); footsteps (the game has no recording of any). The computer's squads do not
go round a flank: measured, the chance comes too seldom to be worth a rule (§12.201).
