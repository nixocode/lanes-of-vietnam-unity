# Lanes of Vietnam '65 — Unity / WebGL

A single-map, real-time lane-tactics game set in Vietnam, 1965, rebuilt in
Unity for the browser. `reference/TARGET.jpg` is the specification for the
look; `Docs/BUILD_BRIEF.md` is the original brief.

**The toolchain is installed and the project compiles.** Verified headless on
2026-09-29: Unity 6000.6.3f1 with Web Build Support, exit code 0, 0 compile
errors. See `PLAN.md` §0.

```bash
# compile check, no GUI
"/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -nographics -projectPath "$(pwd)" -logFile /tmp/unity.log
grep -c "error CS" /tmp/unity.log     # expect 0
```

## Running things

```bash
# project settings (URP, Linear, WebGL player) — idempotent
tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.ProjectSetup.Apply

# the simulation's tests, headless (PLAN §10 step 1's gate)
tools/unity.sh -nographics -runTests -testPlatform EditMode -testResults "$PWD/Logs/tests.xml"

# the simulation without Unity, on the editor's bundled .NET 8
tools/simcs/run.sh seeds 48 ceiling floor     # a balance block, with a Wilson interval
tools/simcs/run.sh audit                      # every event and ending reachable
tools/simcs/run.sh scenario 48                # every operation, side and difficulty: who wins, how, how long
tools/simcs/run.sh determinism
tools/simcs/run.sh bench

# parity against the TypeScript original (needs the sibling "Lanes of vietnam" folder)
node --experimental-strip-types tools/parity/trace.ts > /tmp/ts-trace.json
tools/simcs/run.sh parity /tmp/ts-trace.json

# play the demo locally (Brotli headers set correctly), then open http://127.0.0.1:8065/
tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL
python3 tools/serve.py Builds/web --port 8065

# stage the build for a static host, with its headers, and check what would go up; `prod` deploys it (PLAN §12.28)
tools/deploy.sh

# WebGL builds; each writes size.json beside itself
tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.EmptyFloor
tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL
```

## What is here

```
Assets/_Project/Scripts/Sim/     pure C#, no engine references — the whole game's rules
Assets/_Project/Scripts/View/    everything that draws. Reads sim state, never writes it
Assets/_Project/Scripts/Tools/   editor tooling: project setup, builds, capture
Assets/_Project/Tests/EditMode/  SimTests: determinism, parity, §9 findings as assertions
tools/simcs/                     the sim headless on .NET 8 (brief §10's simnode)
tools/parity/                    the TypeScript side of the parity check
PLAN.md                          the execution plan, budgets, findings and progress (§10a)
ASSETS.md                        asset ledger: licence, source, date, use
reference/TARGET.jpg             the specification for the look
```

## State

| | |
|---|---|
| Toolchain | Unity 6000.6.3f1 + Web Build Support, verified headless |
| Step 0 — empty WebGL build | **7.34 MB** initial with physics removed (was 8.00), the floor |
| Step 1 — simulation | ported and **proven exact**: 22 matches identical to the TypeScript original at every tick; 60/60 tests |
| Step 2 — harnesses | capture, LookMeter, Flicker, Budget: running, zeros proven |
| Step 2a — technology decisions | editor, physics, modules, streaming: decided and measured — PLAN §12.9a |
| Step 3 — grey-box map | lanes readable; the map's layout rules kept under the art |
| Step 5/5a — command and interface | selection, orders, field glasses, the HUD to TARGET.jpg, a hold/go lever over every strongpoint; UIAudit 11/11 |
| Step 6a/6b — art | photographed sky that lights the scene; scanned ground; 13 baked plant species; palms, bamboo, grass; the real Chu Pong massif (SRTM); sandbags, tower, trucks; cloud shadows; a measured grade |
| Soldiers | six rebuilt bodies (three a side) on a Humanoid avatar, 70 Mixamo clips (each man his own walk, and what he does besides walk, fire and die; PLAN §12.30), stepped by match time (~0.35 ms a frame in WebGL); twelve built weapon models, one for every class |
| Step 7 — the fighting | tracers, flashes, dust, shells, smoke, scorch marks, all from the sim's events |
| Step 9 — audio | sourced recordings through a Web Audio port of the measured distance model |
| Part 2 | grenades, squad smoke, drill and fieldcraft (stand-off, strongpoints with limited room and Warfare 1944's lever, melee, rounds through men), and arms (a weapon and a model for every class, a sniper team, fights at each weapon's distance), each behind a match option; parity baseline tagged and unchanged |
| Playtest 9 | squads that open fire when they see each other and close by bounds, fewer grenades, a sniper's distance (Tactics); men who differ, and luck (Fortune); bodies thrown by a burst, limbs taken off, more blood, twice the deaths (PLAN §12.26) |
| Fire control | a man fires at the enemy he is likeliest to hit and a squad spreads its fire; fire that is kept up keeps heads down; a squad works up to an assault and goes in by halves on a beaten enemy; a rocket is for a group (PLAN §12.29) |
| Build | 40.76 MB initial (≤ 45), 50.68 MB in all (≤ 80), 2026-11-20 |
| Frame | 4.1 to 5.4 ms mean at 2592 x 1370 in WebGL (M4 Pro), by view and map, 2026-11-20 (PLAN §12.78); 4.6 to 4.9 on 2026-10-14; the review that got it there is `Docs/CODE-REVIEW-2026-10-02.md` |
| Demo | on Vercel since 2026-10-09, after a security check: only the build goes up, under a content policy that lets it call nobody (PLAN §12.28) |
| Ballistics | a round that misses its man comes down somewhere and may hit the man who is there; a burst is its rounds, walked along its line (PLAN §12.33) |
| Wounds and gore | a round leaves its mark on the man; a heavy round or a burst close by can take a part of him: nine can come off; a GORE switch (PLAN §12.34) |
| Vantage | a rifle squad, an M60 team or a sniper team can be sent up the firebase's watchtower from the lane selector, and sees and shoots from there as nobody on the ground can; a sniper or a rocket answers it (PLAN §12.35) |
| Commander | the computer's side commands as the player does: where its next squad goes and which, its cards (artillery, air strikes, smoke, a medevac; traps and tunnels), its levers (PLAN §12.31, §12.36) |
| Cohesion | a squad keeps together: a closer file, a lead man who waits for the last, stragglers who run, halves that are two groups, an assault that is everyone at once (PLAN §12.37) |
| Full screen | FULL on the top bar, on the start screen and in the settings; Alt+Enter (PLAN §12.37) |
| Scenarios | the map and the scenario as data; a siege (a clock that is the defender's) and an assault (a line to take in both lanes at once); four operations on the firebase, chosen on the start screen with their briefings: the firebase, The Wire, First Light, The Earth Fights; each measured winnable (PLAN §12.39) |
| Bearing | how a man carries himself: one who is flat stays flat until he gets up to go, he gets up for a move he can make now and has his run, he makes for cover that is close, and he gathers pace and slows into his place; half as many changes of posture a minute (PLAN §12.41) |
| The shot | fire and smoke from sheets of frames, not computed shapes; a flash, a kick, a case and a report for every round, at the weapon's own rate; every round seen going; a man's barrel on the man he fires at (1.8 degrees off at the middle, from 19.4), his rifle up before his first round; a man lying flat with his face up (PLAN §12.42) |
| The firebase, built | the two M35 trucks, the M151 jeep, the watchtower in its members and a bunker's log roof as meshes built in Blender by script, on weathered atlases (PLAN §12.43) |
| The guns, sourced | eleven Sketchfab models (CC BY 4.0, credited in the settings) in the men's hands, turned, scaled, thinned and baked to one atlas (PLAN §12.44) |
| Call-ins | a call takes time to arrive, under the rule `Inbound`: the guns' ranging round a second ahead of the rest and their rounds heard coming in, the jet (an F-100, sourced) seen coming in low with its bombs in one pass, the medevac's Huey (a UH-1B, sourced) setting down on violet smoke and leaving, a tag on the HUD counting each call down over its target (PLAN §12.45) |
| The tower comes down | the watchtower can be brought down, and comes apart as it falls; timber heard; the medevac can be shot down by a rocket, and men are thrown off (PLAN §12.51 to §12.54) |
| Rice Fields | a second map: paddies and their banks, a river with a bridge brought down and put back, men who wade and swim, high ground, three lanes (PLAN §12.55 to §12.60, §12.65) |
| LZ X-Ray | a third map, the Ia Drang valley, 14 November 1965: a knoll men climb and fight from (slower going up it, seen from further off its top, its far side and its foot out of sight), the dry creek bed at its foot, the foot of Chu Pong; sandbagged positions, no base; a camera that fits the hill in the frame; the operation LZ X-Ray, a siege as the Americans (PLAN §12.85); since 2026-11-26 a living ground: paths trodden to mud, puddles holding the sky, broad-leaved undergrowth, termite mounds and ammunition stores about, mist in the trees and the smoke of fires beyond (PLAN §12.86) |
| Air Cav | on a map with a landing zone the Americans come in by Huey, under the rule `AirCav`: a squad raised is a lift on its way, shot at coming in, brought down short with its men or limping home with them, held off a hot LZ (PLAN §12.86) |
| Ia Drang's operations and the campaign | The Creek Bed, an assault as the North Vietnamese, and Broken Arrow, the Americans holding out on a clock with every aircraft called; the campaign is eight battles in date order, Ia Drang's three among them (PLAN §12.86) |
| The air strike and napalm | bombs then napalm at 80 points, napalm on the forest, men who run from fire (PLAN §12.61 to §12.63) |
| Soldiering | cover kept, a closing half that gets up under fire, a river crossed as soldiers cross it (PLAN §12.64) |
| The mind | one place decides where a squad means to be and how it goes; a thinking view (I) and a mark key (M); on in the game since 2026-11-19, every operation balanced at 192 seeds (PLAN §12.66 to §12.77, §12.79) |
| Warfare 1944's mechanics | cover that faces the enemy and lanes that can be turned (Flank); a squad leader's and a radio man's deaths (Shock); a Huey hit may limp home (Airframe); two upgrade trees a side (Doctrine); a campaign of the five operations with veterans (PLAN §12.76) |
| The camera | four views (L or VIEW), a zoom to one man, field glasses that stay up (F), follow the selected squad (Space), Rice Fields without a jolt (PLAN §12.78) |
| The interactive HUD | everything by the mouse: your squads in a column at the left with their orders under the selected one, a larger strip to click or drag along with the calls coming in, positions' plates that open under the pointer, a tip on every card that says why it can't be bought, the radio's last four calls to click, the objective and the clock in every operation, H for the keys, the end screen in figures (PLAN §12.84) |
| Sneaking and flanks | men face a way, see that way best and hear what is near them; the man the player walks by himself is noticed for himself, by degrees, and can come up on a squad from behind; a squad that hears him sends a man to look; a squad fired on from its flank turns men to it; he can walk over to another lane and bring his squad (PLAN §12.200) |
| Men who settle | nobody goes to and fro on the spot, a squad gets where it means to go, back as well as on, and nobody stops on a man of his own side (PLAN §12.201) |
| Men who look after themselves | under fire a man takes the free cover by him, stays down until he can go, drops when he is pinned, and fires back at whoever is firing at him from the side (PLAN §12.202) |
| Grenades men get away from | seen coming, or heard to land, a grenade is run from or gone flat for; the man you walk is warned of one on screen (PLAN §12.203) |
| Men who go round a carrier | nobody walks up against a parked M113, and nobody's place is under one (PLAN §12.204) |
| The better mark, whichever lane he is in | a man fires at the enemy he can hit, also over the bank in the next lane, and two who meet in the river fight there (PLAN §12.205) |
| Traps you can see in time | the man you walk sees a booby trap before he is in it if he goes slowly; it is marked and catches nobody after that (PLAN §12.206) |
| A stone to fool them with | the man you walk throws one (T): every squad that hears it looks round at it, and sends a man to see; twice running, and they look for you (PLAN §12.207) |
| Tests | EditMode 159/159, PlayMode 59/59 (the 60th runs only under a capture), 2026-11-26 (PLAN §12.85) |

The measured detail, step by step, is in PLAN §10a. What is next: PLAN §12.80, the plan to a release (seven days, performance first; the owner approved it on 2026-11-20). Its first five days are §12.81 to §12.85 (the frame time, the download, the look, the interactive HUD, Ia Drang's map); before them, §12.76 to §12.79 (Warfare 1944's mechanics and the campaign, the mind on in the game, the camera, the player's lever with the mind).

## Playing

A or D (or ← →), the screen's edges, or a drag with the right or middle button: pan · wheel: zoom (toward the pointer) · L or VIEW: the next view (Shift+L the one before) · F: field glasses (tapped they stay up; held, until let go) · click: select a squad · Tab: the next squad · Space: follow it · 1 advance · 2 hold · 3 fall back · 0 let them decide · Z X C V B N: squads (↑ ↓ for the lane) · Q W E R T Y: call-ins · J or G over a position: its lever to HOLD or GO (or point at it and press its plate's HOLD, GO or AUTO) · P: pause · Esc: put a card away, lower the glasses, deselect, the settings · I: what each squad is thinking · M: mark this moment (MARKS · SAVE downloads `marks.txt`, for `simcs replay`) · Alt+Enter: full screen · H: every key on one sheet. Everything can be done with the mouse too (PLAN §12.84): the squads' rows at the left, a click to go to one and twice to follow it, its orders under its row; a click or a drag on the strip to look there; a click on a line of the radio to look where it happened.

## Direction

**Photoreal** — decided 2026-09-29. Scanned PBR materials, `TARGET.jpg` as the
bar. The build-size budget moved to 45 MB initial / 80 MB total to pay for it;
the frame budget did not move, so the look is bought with material quality
rather than triangles. `PLAN.md` §2 and §11.

## The rules this project runs under

- Assets: free, highest quality, reputable sources, every one logged in
  `ASSETS.md` with its licence. Adobe tools (Mixamo, Photoshop) are in scope.
  Owner's decision, 2026-09-29 — see `PLAN.md` §8.
- The simulation imports nothing from the renderer. There is a test.
- A match is a pure function of (seed, plan, orders).
- **Measure before claiming.** Nothing is done until it has run in a browser.
- Never push or deploy without asking.
