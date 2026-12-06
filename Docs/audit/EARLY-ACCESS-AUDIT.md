# What makes the game read as early access (2026-12-06)

The owner, 2026-12-06: "the game still looks relatively early access". This is what the pictures show, most
damaging first, with what each fix needs and where it can be done. Each map was captured mid-fight with the HUD on,
as the game shows it: `tools/capture.sh scenario=<id>,seed=3,tick=1400,ui=1`. The pictures are in this folder.

**Where.** *Cloud*: the simulation, tools and documents. A cloud session has the repository and .NET, nothing else.
*Mac*: anything seen (the view, shaders, art, the HUD), which only the Mac can compile, capture and play.

| # | What is wrong | Seen in | Fix | Where |
|---|---|---|---|---|
| 1 | **The fight is a strip along the bottom.** On the firebase four fifths of the frame is a wall of jungle and sky. The men are 40–60 px tall at 1843 x 1000 and read as specks. Nothing in the frame leads the eye to the fighting. | firebase.jpg | Frame the battle view on the lanes: lower and nearer, the far jungle as a band, not the picture. Measure the men's height on screen before and after. HudTests' rule of the lanes must still pass. | Mac |
| 2 | **The ground on the Ia Drang maps is flat brown with dark smears.** The worn ground (`GroundParams.Wear`) reads as stains, not trodden earth. Trench walls are the ground's texture stretched down a vertical face. Termite mounds read as orange cones. | lz-x-ray, creek-bed, broken-arrow | Proper ground and wall materials: a dirt set with scale variety, a trench-wall material mapped to the wall, mounds with their own texture. The owner opened Sketchfab for textures and models on 2026-12-04; 16 picks are waiting for his yes. | Mac (+ downloads) |
| 3 | **The dead look like dolls.** Splayed star shapes, helmets as round grey balls, blood as flat blotches under them. Bodies pile at a hole's end (§12.101). | creek-bed, broken-arrow | The dead already play death clips (`ArmyView.Dead`, `SoldierFigure.Settle`); what reads as a doll is limbs splayed on a slope and the helmet off the head. Look at the clips' end poses on sloped ground and keep the helmet on or beside the head. Blood as decals that follow the ground, darker and smaller. The pile at a hole's end is the simulation's (§12.101, item 2). | Mac; the pile is Cloud |
| 4 | **Smoke is a wall.** On Rice Fields one screen covers the whole frame edge to edge in flat white billboards. | rice-fields | Fewer, larger, softer puffs with depth fade, thinner at the edges, lit by the sun. | Mac |
| 5 | **The deck breaks on a short deck.** Broken Arrow's deck has no special cards, and its SPECIAL header is left hanging under the row. | broken-arrow | Hide a group with no cards. | Mac (small) |
| 6 | **Men in the ground and in each other.** Men kneeling and lying are in the ground 7–9% of their time on every map (§12.101). Men without a place pile at a full trench's end. | all | The pile: spread men along a full trench, behind a flag, with new pins and balance at 192. The ground: the view's feet and hips (§12.87). | Cloud (pile), Mac (ground) |
| 7 | **Three bodies a side.** Every man is one of six bodies, low detail at a distance, the same few faces up close. | all | More bodies and kit variants (pack, bandolier, sleeves rolled), from the licensed set or new downloads. | Mac (+ downloads) |
| 8 | **Where an order sends a squad is not shown.** The selected squad has rings (`SelectionRings`), but there is no marker on the ground for where it was sent, so an order is seen only in the HUD's text. | all | A marker where the squad was sent, in the rings' amber, fading as it arrives. | Mac |

What already reads well, and should be kept: the HUD's frame, cards and portraits; the haze and the far hills; the
sandbag and wire work; the M113 (m113.jpg); the end screen.

## Order

1. Items 1 and 5: cheap, and they change every first impression.
2. Items 2 and 4: the largest visual gain; item 2 needs the owner's word on the Sketchfab picks.
3. Item 3, then item 8.
4. Item 6's pile (Cloud, alongside), then item 7.

## Tokens

Most of a session goes on reading what has been done and on finding view faults by taking pictures one at a time.
Two things would cut that.

- **A short state-of-the-game page.** PLAN.md is 9,900 lines. A page of what is built and what is open, kept current
  and read first, with PLAN as the record behind it. This is Cloud work.
- **A look checklist per map**, captured by one command: the frames above plus a close-up of the men. Each view
  change is checked against it once, rather than by a round of guesses. This is Mac work.
