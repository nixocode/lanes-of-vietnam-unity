#!/bin/zsh
# The frame's ledger (PLAN §12.142): what each part of the picture costs, as the difference between a run with it and a
# run without it, in one build.
#   tools/browser/ledger.sh                  every switch below, on the firebase and LZ X-Ray, battle view and soldier's view
#   SWITCHES="none soft mat:Ground" MAPS=firebase VIEWS=battle tools/browser/ledger.sh
#   HELD=1 tools/browser/ledger.sh           frames held to the display's own rate, in a window on the screen (headless
#                                            Chrome is held to 60 Hz whatever the screen; a ProMotion screen is 120)
# Each run is the plain probe (?perf=1: the US deployed at once, the match fast-forwarded into the fight), its first
# five-second line a warm-up and the next twelve summed by perfsum.py. Uncapped (the default) a frame's time is how fast
# the frame can be drawn; held, it is what the player sees, and a frame that misses its slot reads as two of them.
# The window is the owner's 2592 x 1370 (drive.mjs's WIN). AutoQuality is held off while the probe measures, so every run
# is at the top step: the full resolution, SMAA, shadows 110 m.
#
# In the owner's own Chrome instead (his rule: no other Chrome launched; Claude in Chrome drives the one open): open a tab
# at  http://127.0.0.1:8072/?perf=1&seed=3&scenario=<map>[&soldier=30][&off=<switch>|&scale=0.75]  and leave it in front
# for 70 s; then read the console lines matching "[LOV] perf" (the first, "fast-forwarded", names the screen's rate). The
# frames are held to the screen there, which is the HELD=1 run: what the player sees. A switch's saving then shows in the
# p95 and in frames that missed their slot more than in the mean. Paste the lines into a folder per run as console.txt
# (<map>-<view>-<switch>/console.txt) and ledgersum.py reads them as it reads this script's.
set -e
cd "${0:A:h}/../.."
URL=${URL:-http://127.0.0.1:8072/}
SEED=${SEED:-3}
OUT="Logs/perf/ledger-$(date +%Y%m%d-%H%M%S)"
mkdir -p "$OUT"
here="${0:A:h}"
maps=(${=MAPS:-firebase lz-x-ray})
views=(${=VIEWS:-battle soldier})
# none: the reference. scale=0.75: the cost of pixels alone (three quarters each way). dpr=2: the other way, a Retina
# screen at its full sharpness (the canvas at 2x, not the page's 1.5x: 3456 x 1827). A "saving" there is negative. The rest are PerfProbe's off= names.
switches=(${=SWITCHES:-none scale=0.75 dpr=2 post aa bloom hdr depth shadows soft cookie shader:Ground shader:Foliage outer combat hud})
(caffeinate -u -d -t 7200 &) 2>/dev/null || true
for map in $maps; do
  for view in $views; do
    for sw in $switches; do
      q="?perf=1&seed=$SEED&scenario=$map"
      [[ $view == soldier ]] && q="$q&soldier=30"
      dsf=1.5
      case $sw in
        none) ;;
        dpr=*) q="$q&$sw"; dsf=${sw#dpr=} ;;
        scale=*) q="$q&$sw" ;;
        *) q="$q&off=$sw" ;;
      esac
      name="$map-$view-${sw//[:=]/_}"
      echo "== $name"
      if [[ -n $HELD ]]; then
        DSF=$dsf HEADFUL=1 FPS60=1 node "$here/drive.mjs" "$URL$q" "$here/ledger.json" "$OUT/$name" > "$OUT/$name.txt" || true
      else
        DSF=$dsf node "$here/drive.mjs" "$URL$q" "$here/ledger.json" "$OUT/$name" > "$OUT/$name.txt" || true
      fi
      mkdir -p "$OUT/$name" && mv "$OUT/$name.txt" "$OUT/$name/drive.txt"
      grep -E 'eval|fast-forwarded' "$OUT/$name/drive.txt" || true
    done
  done
done
python3 "$here/ledgersum.py" "$OUT" | tee "$OUT/ledger.txt"
echo "(all of it in $OUT)"
