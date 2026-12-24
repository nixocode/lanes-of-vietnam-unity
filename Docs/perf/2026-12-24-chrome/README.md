# Frame times in the owner's own Chrome, 2026-12-24

The build of 6b0e59c (its game code is 51facaa's; only PLAN.md differs), in a visible, focused tab of his everyday Chrome,
at AUTO (what the live site has for him, nothing saved), on an M4 Pro running on battery. Silenced in the page. The canvas
was 2592 x 1377 in `stress1` and 2592 x 1293 in the rest, where Chrome's debugging bar took some height.

- `stress1`, `stress2`: `?perf=1&stress=1&seed=3&from=firebase&scenario=firebase`. `stress2` ends with the page's own
  record of frame gaps over 45 ms (GAPS) and main-thread long tasks (TASKS).
- `smoke-*`: `?perf=1&seed=3&scenario=firebase&call=us-smoke:0:0`, with `&soldier=30` and `&off=smoke`. The man taken in the
  soldier's runs was not in the smoke when looked at, so those two do not measure looking through it.

Only the game's own lines are kept. A match is not the same to the tick from run to run, so single moments differ.

## The pair, 11:49 to 11:55 the same day

- `pair1-old`: the same build as above. `pair1-new`: 987e872 (at most two figures made a frame; small men posed every other
  frame from 75 fps). The same stress match, one after the other, visible and focused throughout, on a 65 W charger at 46 to
  47% and charging, the other threads' work paused. Canvas 2592 x 1377 and 2592 x 1293.
- Frames over 33 ms: 0 and 1. The same old build had 48 and 37 that morning, on battery, and its men took 1.3 to 2.8 ms
  a frame in the fights then, 0.4 to 1.0 ms now. So the morning's hitches were the state of the Mac, battery power or
  other work on it; the two were not told apart.
