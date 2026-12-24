# Frame times in the owner's own Chrome, 2026-12-24

The build of 6b0e59c (its game code is 51facaa's; only PLAN.md differs), in a visible, focused tab of his everyday Chrome,
at AUTO (what the live site has for him, nothing saved), on an M4 Pro running on battery. Silenced in the page. The canvas
was 2592 x 1377 in `stress1` and 2592 x 1293 in the rest, where Chrome's debugging bar took some height.

- `stress1`, `stress2`: `?perf=1&stress=1&seed=3&from=firebase&scenario=firebase`. `stress2` ends with the page's own
  record of frame gaps over 45 ms (GAPS) and main-thread long tasks (TASKS).
- `smoke-*`: `?perf=1&seed=3&scenario=firebase&call=us-smoke:0:0`, with `&soldier=30` and `&off=smoke`. The man taken in the
  soldier's runs was not in the smoke when looked at, so those two do not measure looking through it.

Only the game's own lines are kept. A match is not the same to the tick from run to run, so single moments differ.
