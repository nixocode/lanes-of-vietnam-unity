#!/bin/zsh
# Batch D (PLAN §12.80): what the build costs, as a player would feel it.
#   tools/browser/perf.sh [maps...]      (default: firebase rice-fields; the build served on :8065)
# For each map, the stress match (PerfProbe, ?perf=1&stress=1) twice: at the owner's screen (2592 x 1370), and at
# 1920 x 1080 with the CPU slowed four times (a slower machine). Each opens on the firebase's start screen, as the game
# does (from=firebase), so another map is a change of map at DEPLOY. Then the load: the game shown, from a cold cache on
# a 25 Mbit/s line; then the memory run (PerfProbe, ?perf=1&memory=1). Every console line is kept under Logs/perf/<when>/; the [LOV] stress and start-screen lines are printed.
# Audio is muted (Chrome's --mute-audio, and the probe turns SND and MUS off).
set -e
cd "${0:A:h}/../.."
URL=${URL:-http://127.0.0.1:8065/}
SEED=${SEED:-3}
OUT="Logs/perf/$(date +%Y%m%d-%H%M%S)"
mkdir -p "$OUT"
if (( $# )); then maps=("$@"); else maps=(firebase rice-fields); fi
here="${0:A:h}"
(caffeinate -u -d -t 1800 &)
for map in $maps; do
  echo "== $map, 2592 x 1370"
  WIN=${WIN_FULL:-1728,1000} node "$here/drive.mjs" "${URL}?perf=1&stress=1&seed=$SEED&from=firebase&scenario=$map" "$here/stress.json" "$OUT/$map-full" | grep -v '^ *[0-9.]* waitFor'
  echo "== $map, 1920 x 1080, the CPU slowed 4x"
  WIN=${WIN_SLOW:-1280,807} CPU=4 node "$here/drive.mjs" "${URL}?perf=1&stress=1&seed=$SEED&from=firebase&scenario=$map" "$here/stress.json" "$OUT/$map-slow" | grep -v '^ *[0-9.]* waitFor'
done
echo "== the load: a cold cache, 25 Mbit/s"
NET=25 node "$here/drive.mjs" "$URL" "$here/load.json" "$OUT/load"
# (No seed: each match its own, or a campaign battle lost would be lost the same way every time it is fought again.)
echo "== memory: five changes of operation and a whole campaign"
WIN=${WIN_FULL:-1728,1000} node "$here/drive.mjs" "${URL}?perf=1&memory=1&from=firebase" "$here/memory.json" "$OUT/memory" | grep -v '^ *[0-9.]* waitFor'
echo "(all of it in $OUT)"
