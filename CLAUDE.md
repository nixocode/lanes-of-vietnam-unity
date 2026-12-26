# Working on Lanes of Vietnam '65

A real-time lane-tactics game in Unity 6 (6000.6.3f1), built for WebGL. Read
`README.md` first, then `PLAN.md` §12.17 onward: the sections after it are the
owner's playtests in order and what was built for each. The plan from here is
§12.27: polish, then scenarios on the firebase map, then maps one at a time,
and what the owner still has to decide. The latest work is §12.29 to §12.42 (fire control,
the Mixamo batches, rounds seen to land, ballistics, what a round and a burst do to a
man, the watchtower, the computer's commander, squads that keep together, and Phase S:
the map and the scenario as data, a siege and an assault, four operations on the firebase,
on the branch `scenarios`, which is what the demo serves; and the history rewritten on
2026-10-11 to take personal addresses out of it: a commit id written down before that day is
not one the repository has; Bearing, how a man carries himself, on the branch `smooth`; and §12.42, the
shot: fire and smoke from sheets, a kick and a report for every round, the barrel on the man fired at, on the
branch `shots`, and §12.43, the firebase's trucks, jeep, tower and bunker built as meshes, on `firebase`, and §12.44, the weapons sourced from Sketchfab (CC BY, credited), on `guns`, and §12.45, call-ins that take time to arrive (the rule `Inbound`), with the jet and the Huey sourced and seen arriving, on
`callins`: the first four of six stages whose plan the owner approved on 2026-10-12). The latest of all is §12.76 to
§12.79, on `warfare`: Warfare 1944's mechanics in the era's terms and a campaign, the mind on in the game, the camera,
and the player's lever with the mind.

## What runs where

The owner's Mac has Unity, the GPU, Chrome and the licensed assets. A cloud
session has none of them. It has the repository and can install the .NET 8 SDK.

| | cloud session | the Mac |
|---|---|---|
| the simulation (`Assets/_Project/Scripts/Sim/`): rules, AI, balance | yes, through `tools/simcs` | yes |
| `tools/simcs`: hashes, determinism, the audit, balance tables, the awareness measurements | yes | yes |
| everything in `Scripts/View/`, `Scripts/Tools/`, shaders, the scene | edit with care; cannot compile or test | yes |
| the EditMode suite (`SimTests.cs`, which tests only the simulation) | `tools/editrun/run.sh` (there through NUnit from NuGet: not yet run that way) | in Unity, or `tools/editrun/run.sh` without it (PLAN §12.73a) |
| PlayMode tests, captures, the motion audit, WebGL builds, frame times | no | yes |
| Mixamo clips and licensed audio (`Assets/_Licensed/`, `StreamingAssets/Audio/licensed/`) | not in the repository | yes |

So cloud work belongs in the simulation: the AI, the rules, balance,
measurements. View work done in the cloud is unverified until the Mac
compiles and plays it; say so in the commit message.

## The simulation, headless

`tools/simcs/run.sh` needs zsh and the editor's bundled .NET. Without them:

```bash
dotnet build tools/simcs/SimCs.csproj -c Release
dotnet tools/simcs/bin/Release/net8.0/simcs.dll determinism
dotnet tools/simcs/bin/Release/net8.0/simcs.dll audit
dotnet tools/simcs/bin/Release/net8.0/simcs.dll hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics map
dotnet tools/simcs/bin/Release/net8.0/simcs.dll player 48 35 rate=0.95 tactics fortune firecontrol ballistics vantage commander cohesion bearing
dotnet tools/simcs/bin/Release/net8.0/simcs.dll shape 20 2400 20 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion bearing tempo
dotnet tools/simcs/bin/Release/net8.0/simcs.dll smooth 20 2400 20 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion bearing tempo
dotnet tools/simcs/bin/Release/net8.0/simcs.dll scenario 48
dotnet tools/simcs/bin/Release/net8.0/simcs.dll scenario hash 1
dotnet tools/simcs/bin/Release/net8.0/simcs.dll aware 3 2400 6 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics tempo
dotnet tools/simcs/bin/Release/net8.0/simcs.dll muddle 3 2400 6 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics tempo
dotnet tools/simcs/bin/Release/net8.0/simcs.dll brain 3 2400 6 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics tempo
dotnet tools/simcs/bin/Release/net8.0/simcs.dll gunplay 3 2400 6 fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics tempo
```

Before changing anything, a build of `main` gives these; if it does not, stop
and say so:

- `determinism`: ok.
- `hash 1` (the parity baseline, every flag off): 4390 ticks, final `2256114725u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo map` (every rule
  up to playtest 8): 2725 ticks, final `988759736u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune map`
  (every rule up to playtest 9): 2719 ticks, final `4215652832u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol map`
  (every rule up to fire control; on the branch `polish`, `main` does not have these flags
  yet): 5070 ticks, final `1731903378u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics map`
  (every rule up to ballistics, on `polish`): 3493 ticks, final `2457736883u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage map`
  (with the watchtower's rule, on `polish`; nobody is on it, so the match is the one above with
  more hashed): 3493 ticks, final `2586780023u`. With `aiposts` (the computer mans its tower,
  which the game does not do): 4236 ticks, final `1179344068u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander map`
  (every rule up to the commander, on `polish`): 5206 ticks, final `4057359457u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion map`
  (every rule up to cohesion, on `polish`): 2524 ticks, final `3667431746u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion bearing map`
  (the game, on `smooth`): 7104 ticks, final `465850309u`.
- `scenario hash 1` (each operation as the game plays it against a Veteran, with nobody playing).
  On `scenarios`: the firebase 5924 ticks, final `200793914u`; The Wire 6000, `3885593046u`;
  First Light 3709, `800917681u`; The Earth Fights 9080, `2805131492u`. On `smooth`, where a
  scenario is played with Bearing and at the costs and rates of §12.41: the firebase 4297,
  `3054897140u`; The Wire 5402, `3894234249u`; First Light 1370, `2733762918u`; The Earth
  Fights 3427, `3886742372u`.
- `hash 1 frag smoke drill fieldcraft arms senses gunnery ammo tactics fortune firecontrol ballistics vantage commander cohesion bearing inbound map`
  (the game, on `callins`): 5581 ticks, final `591451121u`. And `scenario hash 1` there, where a scenario is played
  with Inbound and the jet's bombs in one pass (2026-10-14): the firebase 4067, `1584519197u`; The Wire 5117,
  `162237126u`; First Light 6041, `3700407471u`; The Earth Fights 7821, `2404550293u`.
- `hash 1 ... bearing inbound map emplace satchel` (the game, on `classes`): 5581 ticks, final `1240054123u`; and
  `scenario hash 1` there: the firebase 4067 `3799276349u`; The Wire 4366 `1257355612u`; First Light 6303 `3833706783u`;
  The Earth Fights 9266 `1202707650u`.
- `hash 1 ... bearing inbound map emplace satchel destruction` (the game, on `destruction`): 5581 ticks, final `3526591710u`;
  and `scenario hash 1` there: the firebase 4075 `3782637812u`; The Wire 4366 `3110059397u`; First Light 6303
  `2115725450u`; The Earth Fights 9266 `3572325795u`.
- On `playtest-11` (the Americans open with fewer in The Wire and First Light, §12.52; every `hash` line above
  unmoved): `scenario hash 1`: the firebase 4075 `3782637812u`; The Wire 6000 `3538541992u`; First Light 6669
  `3007784689u`; The Earth Fights 9266 `3572325795u`.
- `hash 1 ... satchel destruction shootdown` (the game, on `playtest-12`): 5581 ticks, final `3526591710u` (seed 7:
  4870, `2300756334u`); `scenario hash 1` there: the firebase 4075 `3782637812u`; The Wire 6000 `708840890u`; First
  Light 6669 `3007784689u`; The Earth Fights 7735 `3312621114u`.
- On `ricefields-r1` (Rice Fields, PLAN §12.55-56; every line above unmoved, `water` and `heights` do nothing on the
  firebase): `scenario hash 1` rice-fields 7635 `279122041u`; `hash 1 ... shootdown water heights map=ricefields` 5402
  `1149155459u`. `simcs mirror 24` (a map turned end for end is the same match mirrored), `simcs river`, `simcs ground`.
- On `strike` (PLAN §12.61: the air strike is bombs then napalm at 100 points, `MatchOptions.Strike`; every line above
  with it off is unmoved, and the firebase without it is still `3782637812u`): `hash 1 ... shootdown strike` 5581
  `3126363294u`; `scenario hash 1`: the firebase 6448 `373562849u`; The Wire 6000 `1636961866u`; First Light 3838
  `107507981u`; The Earth Fights 9185 `4104309849u`; rice-fields 6942 `2233128180u` (with napalm on the forest, §12.62,
  men running from fire, and since §12.63 the strike and the napalm 80 points, the napalm any time); and `hash 1 ... shootdown water
  heights map=ricefields` 5402 `1969199554u` (the bridge's strength 1.0; nobody fights hand to hand in the river).
  `simcs strikes N` (what the computer's strikes do).
- On `ai` (PLAN §12.64: the soldiers take cover and keep it, a closing half gets up under fire, the river crossed as
  soldiers cross it, the commander's smoke and bridgework, `MatchOptions.Soldiering`; every line above with it off is
  unmoved, and the firebase and Rice Fields without it, Rice Fields' Americans at their old will, are the `strike` pins):
  `hash 1 ... shootdown strike soldiering` 3726 `699726964u`; `hash 1 ... shootdown water heights strike soldiering
  map=ricefields` 5687 `2710823986u`; `scenario hash 1` (with the operations' new wills, Scenario.cs): the firebase 5081
  `839800063u`; The Wire 4669 `1669970029u`; First Light 5648 `582254779u`; The Earth Fights 8463 `270294147u`;
  rice-fields 4095 `3543735617u`. `simcs follow` (a man or a squad tick by tick); `simcs scenario ... nosoldiering`.
- On `lanes` (W2: a map's lanes are its own, `MapDef.Lanes` → `SimState.Lanes`, and the banks between them; Rice Fields'
  third lane, behind the far one, over a second bridge; every line above with the firebase or its four operations is
  unmoved): `scenario hash 1` rice-fields 5035 `3595252491u` (without Soldiering, `scenario rice-fields hash 1
  nosoldiering`, 2566 `11572162u`); `hash 1 ... shootdown water heights map=ricefields` 4146 `4094085984u`; with `strike
  soldiering` as well 2724 `4191710836u`. `simcs mirror 12 rice-fields`: a mirror throughout 12/12.
- On `mind` (W3 M, PLAN §12.69: one place decides where a squad means to be and how it goes, `MatchOptions.Mind`,
  **on in the game since §12.77**, every operation balanced with it; every line above with it off is unmoved, which is
  the point of the flag): `hash 1 ... shootdown mind` seed 1 1918 `2084746949u`, seed 7 5702 `2341797018u` (re-taken in
  §12.77, when its squads began to cross rivers, go in together and obey Advance; §12.79's lever call is the player's
  alone and moves neither; before §12.77, 2864 `669838008u` and 3661 `4212840284u`).
  The mind needs Senses and Fieldcraft both, or it does not come on at all. Note `simcs hash` was
  blind to `mind` until §12.69 fixed it, and that **zsh does not word-split an unquoted `$BASE`** — write `${=BASE}`,
  or every flag goes in as one argument and the run is the baseline with a convincing command line.
- On `warfare` (PLAN §12.76-79: Warfare 1944's mechanics, each behind its flag, `Flank`, `Shock` and `Airframe`; perks
  (`UsPerks`, `VcPerks`), veterans (`UsVeterans`, `VcVeterans`) and the campaign (`Sim/Campaign.cs`); the mind on in
  the game; every line above with the new flags off is unmoved): `hash 1|7 ... shootdown strike soldiering flank` 4358
  `3672172536u` / 5298 `2638242403u`; with `shock` as well 5061 `3035439900u` / 4411 `1805613440u` (with `airframe`
  the same: no medevac is hit in them). `scenario hash 1`, the game as it is: the firebase 3969 `1078453695u`; The Wire
  4830 `3054509907u`; First Light 3790 `85097931u`; The Earth Fights 8241 `1357472542u`; rice-fields 1743
  `4017562159u`. A doctrine, `scenario firebase hash 1 usperks=us-marksmanship,us-hustle,us-sights
  vcperks=vc-fieldcraft,vc-cadre,vc-hug-belt,vc-night`: 5568 `68315786u`. Veterans, `scenario firebase hash 1
  usvets=us-rifle:0.7:0.6:0.5:0.4,us-mg:0.8:0.8:0.6 vcvets=vc-cell:0.6:0.6:0.5`: 4551 `3273219849u`. Balance, `simcs
  scenario 192 <id> [side=us|vc] level=veteran` (the band 112 to 160 of 192; the US player at its low end, the owner
  2026-11-18): the firebase as the US 122, as the VC 130; The Wire 119; First Light 115; The Earth Fights 149; Rice
  Fields as the US 123, as the VC 139.
- On `release` (PLAN §12.85, Day 5: LZ X-Ray and the rule `Slopes`, `MatchOptions.Slopes`, on in the game; it does
  nothing on a map without hills, so every line above is unmoved): `scenario hash 1` lz-x-ray 5125 `2532023065u` (the
  other five as on `warfare`). Balance, `simcs scenario lz-x-ray 192 side=us level=veteran`: 119 (the Americans' will
  0.56; 132 with `noheights noslopes`). `simcs mirror 12 lz-x-ray`: a mirror throughout 12/12.
- On `release` (PLAN §12.86, Day 6: the rule `AirCav`, `MatchOptions.AirCav`, on in the game; it is on only on a map with
  a landing zone, `MapDef.Lz`, so the firebase's four and Rice Fields are unmoved): `scenario hash 1` lz-x-ray 3794
  `2845835949u` (its Americans' will 0.675, 119 of 192); creek-bed 4848 `2958443235u`; broken-arrow 6000 `2341637465u`. `simcs lifts <id> <seed>` (each lift, as
  it comes in). LZ X-Ray's look (worn ground, `GroundParams.Wear`) is the view's alone and moves nothing.
- On `release` (PLAN §12.102-103: the rule `Armour`, `MatchOptions.Armour`, on in the game; carriers only where a
  scenario has them, `Scenario.Carriers`, which is the firebase alone): `scenario hash 1` the firebase 5064
  `2772541688u`, the other seven unmoved. Balance at 192: the firebase as the US 122 (124 buying carriers all match),
  as the VC 132. `simcs carriers <id> <seed> [seeds=N]` (what the carriers did); the stand-in word `carrier`.
- On `claude/project-thread-gqpxvn` (PLAN §12.105: the rule `Formation`, `MatchOptions.Formation`, on in the game and
  needing the mind: on line in contact, the file opened on the march, no fire through a friend; every line above with it
  off is unmoved, but six operations' wills moved, so their `scenario hash` lines did): `hash 1|7 ... shootdown mind
  formation` 3264 `1299946958u` / 3350 `1373989630u`; `scenario hash 1`: the firebase 4557 `1077417118u`; The Wire 5788
  `1759816388u`; First Light 6117 `4157502125u`; The Earth Fights 4481 `1500532467u`; rice-fields 1852 `2144900058u`;
  lz-x-ray 2411 `1024323722u`; creek-bed 5433 `82020370u`; broken-arrow 4461 `401715983u`. Balance at 192: the firebase
  US 122 / VC 130; The Wire 124; First Light 121; The Earth Fights 151; Rice Fields 131 / 144; LZ X-Ray 122; The Creek
  Bed 138; Broken Arrow 120. `simcs muddle` reports `masked` (a squadmate in a man's line of fire).
- On `cloud/trench-spread` (PLAN §12.104: the rule `Spread`, `MatchOptions.Spread`, on in the game: a man with no place in
  a trench goes on its lip, clear of its parapet and of any wall, or kneels in it between two places, not at its end; LZ
  X-Ray's Americans at will 0.65; every line above with it off is unmoved): `scenario hash 1` the firebase 4187
  `3765478600u`; The Wire 5714 `3520004652u`; First Light 5775 `1210800753u`; The Earth Fights 6923 `133334266u`;
  rice-fields 1865 `1657042758u`; lz-x-ray 6000 `234991123u`; creek-bed 2483 `3600126075u`; broken-arrow 6000
  `3751252099u`. `hash 1|7 ... shootdown mind spread` 2225 `3767564528u` / 3648 `2853772957u`. `simcs ends [id] [seed]
  seeds=N [nospread] [where down]` (the pile at a trench's end); `simcs overlap <id> <seeds> [kinds|upright]` (men into
  each other); `simcs holes <id> <seed> seeds=N` (where the rule put men); `simcs scenario ... from=N` (a second block).
- On `claude/project-thread-mucfl4` (PLAN §12.106-107: the soldier's view, and the rule `Possess`, `MatchOptions.Possess`,
  on in the game: the player takes a man and walks him, and since §12.108 aims and fires his rifle, down the sights and
  in a sniper's scope; with nobody taken nothing moves, so every line above holds, `scenario hash 1` included). Its pins
  are a scripted walk and a scripted fight in `SimTests` (on its own branch before the merge with `claude/project-thread-6r3nfo`; merged, see that branch's line below);
  `simcs scenario ... gunner=hip|sights|scope` measures a walked man's rifle.
- On `claude/project-thread-gqpxvn` (PLAN §12.109: the rules `Eyes` (men seen at 16/26/38 m flat/kneeling/standing, 55 m
  when they fire; needs Senses) and `Overwatch` (a squad in reach goes by bounds, the assault by rushes of a half, long
  fire and fire at where the enemy is; needs the mind), `MatchOptions.Eyes` and `.Overwatch`, on in the game; every line
  above with them off is unmoved; simcs words `eyesight` and `overwatch`): `hash 1|7 ... shootdown mind formation
  eyesight overwatch` 4784 `904948524u` / 3351 `2342513562u`; `scenario hash 1`: the firebase 5172 `2111541741u`; The
  Wire 3804 `2166750926u`; First Light 5858 `3162068760u`; The Earth Fights 7109 `1038264017u`; rice-fields 2949
  `3269296277u`; lz-x-ray 5230 `910482292u`; creek-bed 1919 `1899028783u`; broken-arrow 6000 `1043982542u`. Balance at
  192: the firebase US 122 / VC 128; The Wire 122; First Light 126; The Earth Fights 123; Rice Fields 117 / 124; LZ X-Ray
  124; The Creek Bed 123; Broken Arrow 127. `simcs eyes` (first sight, blind in reach, seeing and silent, and why).
- On `claude/project-thread-6r3nfo` (PLAN §12.110: every pushed thread in one build: Spread with Formation, Eyes and
  Overwatch, Phones and Possess; The Creek Bed's Americans at will 0.8; with `nospread` the match is §12.109's to the bit):
  `scenario hash 1`: the firebase 4443 `4269887499u`; The Wire 2639 `4161512650u`; First Light 2569 `1082955251u`; The
  Earth Fights 14400 `540638357u`; rice-fields 3985 `3710774495u`; lz-x-ray 2581 `4193632190u`; creek-bed 7012
  `1723099575u`; broken-arrow 2246 `1434817279u`. Balance at 192: the firebase US 122 / VC 119; The Wire 119; First Light
  124; The Earth Fights 124; Rice Fields 121 / 125; LZ X-Ray 121; The Creek Bed 127; Broken Arrow 128. `tools/viewcheck/run.sh`
  compiles Sim and View against Unity's engine DLLs, without Unity. Here the Possess pins are `PossessWalkPin`
  `1641197880u` and `PossessFirePin` `1076413057u` (the match they are walked in has every rule on).
- Also on `claude/project-thread-6r3nfo` (PLAN §12.111: the rule `Hulls`, `MatchOptions.Hulls`, on in the game: a rocket
  reaches a carrier from 1.6 times its reach at a man; carriers on The Wire, First Light and The Earth Fights): `scenario
  hash 1` The Earth Fights 4970 `731153574u`, the other seven as above. Balance: The Wire 119 (buying carriers 112), First
  Light 124 (135), The Earth Fights 126, the firebase 122 / 119.
- Also on `claude/project-thread-6r3nfo` (PLAN §12.113: a ninth operation, The Crossing, `the-crossing`, an assault over
  Rice Fields' river; an assault's line now found in its map's lanes, which moves no other operation): `scenario hash 1`
  the-crossing 7397 `2543591862u`. Balance at 192: 124 (Recruit 90/96, Elite 35/96).
- Also on `claude/project-thread-6r3nfo` (PLAN §12.114: a tenth operation, The Dikes, `the-dikes`, the PAVN's assault the
  other way over the same river): `scenario hash 1` the-dikes 10800 `2877606063u`. Balance at 192: 138 (Recruit 84/96, Elite 48/96).
- Also on `claude/project-thread-6r3nfo` (PLAN §12.117: the rule `Night`, `MatchOptions.Night`, on where a scenario's
  `TimeOfDay` is "night", The Dikes alone: men seen at 0.6 of the way, a muzzle flash as far as ever; simcs words `night`,
  `nonight`): `scenario hash 1` the-dikes 5982 `2001013511u`, the other nine unmoved. Balance: The Dikes 124 (Recruit 79/96, Elite 42/96).
- Also on `claude/project-thread-6r3nfo` (PLAN §12.124: the firebase's third lane, a back lane at z -19 behind the far one
  with a bank between; `Maps.Firebase` is the three-lane map the game plays, `Maps.FirebaseTwoLanes` (`firebase-two`) the
  firebase as it was, which `Map.*` and every `hash ... map` line still read, so **no `hash` line moved**; a player's
  Americans on the firebase at will 0.83, The Wire's at 0.62, First Light's VC with 10 men at pay 0.93 and will 0.25):
  `scenario hash 1` the firebase 3322 `325337560u`; The Wire 3050 `1387267203u`; First Light 8400 `2407942743u`; The Earth
  Fights 5144 `3114080040u`; the other six unmoved. Balance at 192: the firebase US 122 / VC 128; The Wire 120; First Light
  123; The Earth Fights 125. `simcs scenario <id> ... map=firebase-two` (an operation on the two-lane firebase); `simcs
  follow ... scenario=<id> told=<tick>`. The Possess pins here: `PossessWalkPin` `1316189929u` (since §12.156), `PossessFirePin` `224730844u` (since his rifle settles on a man whatever the ground behind him does, PLAN §12.143).
- Also on `claude/project-thread-6r3nfo` (PLAN §12.125: an eleventh operation, The Sappers, `sappers`, a siege at night on
  the firebase; `Captain.Raise` raises cells for a VC deck without NVA squads, which moves no other operation): `scenario
  hash 1` sappers 7200 `2308789416u`. Balance at 192: 119 (the Americans' will 0.5).
- On `claude/project-thread-dnorzj` (PLAN §12.151: The Razorback, a terraced karst ridge 68 m long for the soldier's view;
  the rules `Terraces`, `Screens`, `Mist` and `Rally`, on in the game and doing nothing on a map without their data, so
  **every line above is unmoved**; a map's own length, `MapDef.HalfLength`; since §12.155 a cave's squad comes on in its
  mouth, `Cave.Z`): `scenario hash 1` razorback 6124 `823024119u` (seed 7: 3150 `223349351u`; since §12.156, the bamboo beside the trails). Balance at 192: as the US
  125, as the PAVN 142. `simcs pace` (kills a minute,
  range, muster to first shot), `simcs sightlines [map] [ground]`; words `terraces screens mist rally` and `no...`.
  And (§12.152) the assault Up the Steps, `up-the-steps`: since §12.156 `scenario hash 1` 2794 `3505620870u`; 130 of 192
  (Recruit 86/96, Elite 50/96; the PAVN open with 14).
- On `claude/project-thread-6rjy0g` (PLAN §12.169: the rules `Marksman` (the walked man's steady rifle finds its man; cover a
  smaller mark, not a coin) and `Stride` (his walk 1.8 and run 3.3 m/s, slower down the sights, up sooner, his own men out of his way),
  `MatchOptions.Marksman` and `.Stride`, needing Possess, on in the game (Marksman off a while and on again, §12.171); nobody walked, nothing moves, so every line above holds, `scenario hash 1` included; simcs
  words `marksman`, `stride`): `PossessWalkPin` `2260269183u` (the walk 1.8 m/s), `PossessFirePin`
  `3994774223u` (`224730844u`, main's, with Marksman off). `simcs scenario razorback 48 side=us level=veteran gunner=sights clear`: 46.6% of his rounds at a man (16.4%
  with `nomarksman nostride`).
- On `claude/project-thread-6r3nfo` (PLAN §12.190: the rule `Belts`, `MatchOptions.Belts`, on in the game and needing
  Screens: a belt of undergrowth across each lane at the jungle's end on the firebase, Rice Fields and LZ X-Ray, which hides
  one end from the other past `Tune.BeltNear`, 30 m, and not from a post; every `hash` line above unmoved, `scenario hash 1`
  with `nobelts` the pins before it): `scenario hash 1` the firebase 2628 `3814091595u`; The Wire 3729 `2538645822u`; First
  Light 8400 `678320080u`; The Earth Fights 7569 `2444059305u`; rice-fields 3029 `2906931947u`; lz-x-ray 4481 `3075466314u`;
  creek-bed 3568 `2665208064u`; broken-arrow 4600 `216530967u`; the-crossing 4442 `3395859460u`; sappers 7200 `3474516485u`;
  the other three unmoved. Balance at 192: the firebase US 121 / VC 137; The Wire 120; First Light 122; The Earth Fights 138;
  Rice Fields 114 / 119; LZ X-Ray 115; The Creek Bed 128; Broken Arrow 129; The Crossing 117; The Dikes 119; The Sappers 117.
  `PossessWalkPin` `4180231529u`, `PossessFirePin` `4184551165u`. Words `belts`, `nobelts`.
- On `claude/project-thread-7afv9o` (PLAN §12.200: the rules `Hearing` (each man has a front, sees that way best and hears what
  is near him; the man the player walks by himself is noticed for himself, by degrees, and one of them goes to see; needs Senses),
  `Refuse` (a squad turns men to an enemy on its flank; needs Hearing and the mind) and `Crossing` (the walked man is in the lane he
  stands in; needs Possess), `MatchOptions.Hearing`, `.Refuse` and `.Crossing`, on in the game; every line above with them off is
  unmoved, words `hearing refuse crossing` and `no...`): `hash 1|7 ... shootdown mind formation eyesight overwatch hearing refuse` 3562
  `2777472465u` / 5599 `3880348596u`; `scenario hash 1`: the firebase 3001 `1104167918u`; The Wire 2328 `3378452957u`; First Light
  8400 `3834581694u`; The Earth Fights 4579 `2904117325u`; rice-fields 2617 `1446129711u`; lz-x-ray 5623 `116860906u`; creek-bed 5279
  `2999592045u`; broken-arrow 6000 `511509510u`; the-crossing 3992 `679027964u`; the-dikes 2870 `596336706u`; sappers 5804
  `3300445478u`; razorback 4967 `2905172982u`; up-the-steps 7054 `4208922519u`. Balance at 192: the firebase US 120 / VC 142; The
  Wire 125; First Light 126; The Earth Fights 129; Rice Fields 119 / 121; LZ X-Ray 123; The Creek Bed 116; Broken Arrow 125; The
  Crossing 125; The Dikes 124; The Sappers 123; The Razorback 117 / 143; Up the Steps 140. `PossessWalkPin` `1384065020u`,
  `PossessFirePin` `3389383467u`. `simcs sneak [id] [seeds=N] [by=us|vc] [fire|lure]` (one man coming up on a squad), `simcs flanked
  [id] [seeds=N] [why]` (how a squad answers fire from off its front).
- Also on `claude/project-thread-7afv9o` (PLAN §12.201: the rule `Settle`, `MatchOptions.Settle`, on in the game and needing the mind
  and Spread: no man goes to and fro on the spot, no squad stands for good short of where it means to be, nobody stops on a man of his
  own side; every line above with it off is unmoved, words `settle`, `nosettle`, seven sides at new means): `scenario hash 1`: the
  firebase 3989 `2099266184u`; The Wire 3356 `2976291023u`; First Light 3566 `1494775563u`; The Earth Fights 3913 `2496715531u`;
  rice-fields 4590 `1144909872u`; lz-x-ray 3345 `2952849510u`; creek-bed 5921 `3726925956u`; broken-arrow 3174 `3965539158u`;
  the-crossing 5726 `4199857971u`; the-dikes 4850 `1835165089u`; sappers 5159 `2938416499u`; razorback 3741 `1239978397u`;
  up-the-steps 3829 `2706747526u`. Balance at 192: the firebase US 124 / VC 142; The Wire 121; First Light 116; The Earth Fights 131;
  Rice Fields 123 / 129; LZ X-Ray 117; The Creek Bed 115; Broken Arrow 114; The Crossing 131; The Dikes 122; The Sappers 121; The
  Razorback 121 / 129; Up the Steps 130. `PossessWalkPin` `2228327268u`, `PossessFirePin` `2231934629u`. `simcs muddle ... scenario=<id>`
  reports men going to and fro (`shuffling`) and squads getting nowhere (`how`, `ontop`: which rule, and who stands on whom).
- Also on `claude/project-thread-7afv9o` (PLAN §12.202 to §12.204: the rules `Nook` (under fire a man takes the cover by him, gets up when he
  can go and down when he cannot, and fires back at one firing at him from the next lane; needs Settle, the mind and Gunnery), `Scatter` (men
  get away from a grenade; needs Hearing and Bearing) and `Skirt` (men go round a carrier, and nobody's place is under one; needs Armour and
  Settle), `MatchOptions.Nook`, `.Scatter` and `.Skirt`, on in the game; every line above with them off is unmoved, words `nook scatter
  skirt` and `no...`, eight sides at new means): `scenario hash 1`: the firebase 4565 `3410930295u`; The Wire 4854 `2618935325u`; First Light
  8400 `1442116146u`; The Earth Fights 7180 `1036864586u`; rice-fields 4084 `1062538087u`; lz-x-ray 5828 `476933244u`; creek-bed
  6381 `282951768u`; broken-arrow 5146 `1741144955u`; the-crossing 2621 `2743851035u`; the-dikes 7953 `806295632u`; sappers
  6744 `1628028623u`; razorback 4775 `2122281798u`; up-the-steps 7200 `4268890587u`. Balance at 192: the firebase US 130 / VC
  122; The Wire 126; First Light 122; The Earth Fights 122; Rice Fields 128 / 132; LZ X-Ray 128; The Creek Bed 122;
  Broken Arrow 123; The Crossing 128; The Dikes 123; The Sappers 131; The Razorback 129 / 118; Up the Steps 124. `PossessWalkPin`
  `1172091573u`, `PossessFirePin` `893150760u`. `simcs underfire [id…] seeds=N [list]` (what men do where an enemy can reach them), `simcs
  grenades [id…] seeds=N` (who is by one when it goes off), `simcs sneak <id> frag` (one thrown at a squad from its front, side and rear);
  `simcs muddle` reports men walking on the spot.
- Also on `claude/project-thread-7afv9o` (PLAN §12.205, §12.206: the rules `Across` (a man fires at the better mark, whichever lane he
  is in, and two who meet in the river fight there; needs FireControl, Gunnery and Senses) and `Pointman` (the man the player walks sees
  a trap in time if he goes slowly, and it is marked; needs Possess; with nobody walked nothing moves), `MatchOptions.Across` and
  `.Pointman`, on in the game; every line above with them off is unmoved, words `across pointman` and `no...`, nine sides at new means):
  `scenario hash 1`: the firebase 4496 `2783870763u`; The Wire 6000 `1740972536u`; First Light 4938 `691346304u`; The Earth Fights 6134
  `1734705619u`; rice-fields 2821 `598264420u`; lz-x-ray 2915 `1188837479u`; creek-bed 4902 `1526487437u`; broken-arrow 6000
  `3780996517u`; the-crossing 3011 `3446877834u`; the-dikes 8810 `2983092420u`; sappers 7200 `2724436729u`; razorback 4886
  `3947158151u`; up-the-steps 5846 `188027925u`. Balance at 192: the firebase US 118 / VC 127; The Wire 133; First Light 133; The Earth
  Fights 120; Rice Fields 125 / 126; LZ X-Ray 124; The Creek Bed 128; Broken Arrow 128; The Crossing 123; The Dikes 121; The Sappers
  128; The Razorback 114 / 131; Up the Steps 120. `PossessWalkPin` `1829653542u`, `PossessFirePin` `893150760u`. `simcs near [id…]
  seeds=N [list]` (what a man does about an enemy close by), `simcs stalk [id…] seeds=N [stay|none]` (one man going round their flank
  through whole battles, or firing from his place, or nobody walked); `simcs flanked` tells squads in their place from those on the run.
- Also on `claude/project-thread-7afv9o` (PLAN §12.207: the rule `Stones`, `MatchOptions.Stones`, on in the game and needing Possess, Hearing
  and Senses: the man the player walks throws a stone (T), every squad that hears it looks round at it for four seconds and sends one man to
  see; words `stones`, `nostones`; nobody walked, nothing moves, so every line above holds, the Possess pins too). `simcs stalk <id> seeds=N
  stone` and `simcs sneak <id> lure stone` (what it is worth: whole battles, and one squad by itself).
- **To find out why a squad does something, use `simcs follow`, not the `turn=`/`why` sample lines.**
  `tools/simcs/run.sh follow <seed> <squad> <from> <to> <every> squad think ${=BASE} mind` prints the whole squad
  tick by tick — anchor, every man's X/Z, his place and cover, and the squad's line as the thinking view shows it.
  The sample lines tell you that a man reversed; `follow` tells you what his squad was doing for the thirty ticks
  before it. Two sessions (§12.69, §12.70) were spent reasoning from samples and the diagnosis they produced was
  wrong. Ten fixes were measured against it before `follow` showed the real cause in one run.

## Rules this project keeps

- **The simulation is deterministic and ported line for line** from a
  TypeScript original. It owns no engine objects, reads no clock, and draws
  randomness only from its seeded `Rng`. Positions are `double`.
- **Every Part 2 rule sits behind a `MatchOptions` flag** (Frag, SquadSmoke,
  Drill, Fieldcraft, Arms, Senses, Gunnery, Ammo, Tactics, Fortune, FireControl, Ballistics,
  Vantage, Commander, Cohesion, Bearing, Inbound, FragCard, Emplace, Satchel, Destruction, Shootdown, Water, Heights, Strike, Soldiering,
  Flank, Shock, Airframe, Mind, Slopes, AirCav, Armour, Formation, Eyes, Overwatch, Spread, Possess, Marksman, Stride, Hulls, Belts, Hearing, Refuse, Crossing, Settle, Nook, Scatter, Skirt, Across, Pointman, Stones, Night: all on in the game, Night where a scenario is at night: The Dikes and The Sappers). With a
  flag off the match is what it was to the bit: check with `simcs hash` that
  only the layers you meant to change have moved.
- **A scenario is data** (`Sim/Scenario.cs`, on a map from `Sim/Maps.cs`), and
  what it changes in a match is an option that defaults to the baseline: a
  side's `Means`, its deck, the `Attacker`, the `MatchMode` and its clock. The
  game's dials (cost by difficulty, rate by length, the economy) are kept in
  `Scenario`, so `simcs scenario` measures with the numbers the game plays at.
  A scenario's numbers are measured with it (28 to 40 wins of 48 against a
  Veteran; a rule that moves how men fight moves every one of them, and one
  seed block of 48 can be ten wins off another: use 192, §12.41) and its pin
  recorded with `simcs scenario hash`.
- **Pinned hashes** in `Assets/_Project/Tests/EditMode/SimTests.cs` are
  recorded with `simcs hash`. When a change is meant to move a layer, record
  the new values and say why in the commit; the Mac runs the tests.
- **Balance** (`GameRoot.CostFor`, `RateFor`) is measured with `simcs player`;
  a change to pace or fire is followed by measuring it again.
- **Never commit licensed files.** The repository is public. Mixamo FBX files
  and Sonniss audio stay in ignored folders; only their `.meta` files are
  committed. Check before every push.
- **No new downloads** (Mixamo clips, audio, models) without the owner's yes.
- **`Main.unity` and `Post.asset` come out of a batch run modified; discard it.**
  Unity renumbers their local file ids every time it reserializes, which moves
  every document and reference — 1,392 lines, the colour grade among them, and
  not one setting changed. Measured three times over (PLAN §12.88): compared by
  their scalar settings alone, 132 value lines before and after in `Post.asset`,
  640 and 640 in `Main.unity`, none lost or gained. `git checkout --` them
  rather than committing the churn.
- **Rebuilding the audio (`tools/audio/slice_shots.py`) rewrites all of it.**
  It is deterministic — a rebuild with nothing changed moves no recording — but
  every `.m4a`'s *bytes* change, because an MP4 carries a timestamp. Compare
  what the files decode to, not their bytes, and restore the ones that only
  moved in the container (PLAN §12.88).
- **The demo goes up with `tools/deploy.sh` and nothing else** (PLAN §12.28),
  on the owner's word each time. It stages the build alone, checks every file
  against what a build is made of, and writes the headers. Never run `vercel`
  from the project folder: that uploads the project.
- **Measure, then say what was measured.** Numbers in `PLAN.md` come from a
  tool and say which. Frame times are taken in the WebGL build at the owner's
  screen (2592 x 1370), on the Mac.
- **Comments and docs** are plain prose in the owner's terms; write in the
  style of the surrounding code.
- Work on a branch; the owner decides what reaches `main`.

## A cloud session's hand-over

The Mac has to finish what a cloud session starts, so leave it what it needs:

- A branch named `cloud/<what it is>`, pushed, never merged into `main`.
- New pins recorded in `SimTests.cs`, with the `simcs hash` line that gave each
  one in the commit message, and a test for each new rule beside the others.
- A new section at the end of `PLAN.md` §12 in the style of §12.24: what was
  asked, what was built, the measurements before and after and the command
  that gave each, and what is left for the Mac (tests to run, what the view
  needs to show the rule, what to look at in a playtest).
- A new `EventKind` goes at the end of the enum, and anything the view will
  have to draw is listed in that section rather than guessed at in `View/`.
- A new `.cs` file comes without its `.meta`; Unity on the Mac makes it. Name
  the new files in the section so they are not missed.

The briefs for cloud work are in `Docs/cloud/`, one a session. From the
project folder, in a terminal of its own: `claude --cloud "Do the work in
Docs/cloud/m1-sim.md"`.
