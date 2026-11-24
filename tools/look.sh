#!/bin/zsh
# Batch E, the look (PLAN §12.80): the same eight shots, seed, tick and camera fixed, rendered by tools/capture.sh in
# Unity with the GPU; LookMeter on the usual view; the flicker harness on two still scenes. Each set goes to
# captures/e/<label>/, and tools/pairs.py puts two sets side by side on one page.
#
#   tools/look.sh before                  the eight shots, LookMeter and flicker
#   tools/look.sh after 3,6               only shots 3 and 6 (while working on one thing)
#   tools/pairs.py before after           captures/e/pairs.html
set -u
here="${0:A:h}"
proj="${here:h}"
label="${1:?a label: tools/look.sh before}"
only=",${2:-1,2,3,4,5,6,7,8},"
out="captures/e/$label"
mkdir -p "$proj/$out"
cd "$proj"

# name|spec: what each shot is for, in the order a player sees them.
shots=(
  "1-firebase|seed=3,tick=700,x=0,ui=1"                       # the usual view, the cards: the grade against TARGET.jpg
  "2-firebase-high|seed=3,tick=700,x=0,look=high"             # the air: haze with distance and height
  "3-firebase-base|seed=3,tick=700,x=-38"                     # the firebase's own ground: its dressing
  "4-firebase-fight|seed=3,tick=1500,x=8"                     # the light on men in a fight
  "5-rice|scenario=rice-fields,seed=3,tick=700,x=0,ui=1"      # Rice Fields' usual view
  "6-rice-water|scenario=rice-fields,seed=3,tick=700,x=20,dolly=0.6"     # the paddies' water
  "7-closeup|seed=3,tick=700,x=16,dolly=1.9"                   # men close up: hands, faces, guns
  "8-firebase-ground|seed=3,tick=700,x=10,look=ground"        # low toward the mountains: the air again
)
PY="${LOV_PYTHON:-$here/.venv/bin/python}"; [[ -x "$PY" ]] || PY=python3
for s in $shots; do
  name="${s%%|*}"; spec="${s#*|}"; n="${name%%-*}"
  [[ "$only" == *",$n,"* ]] || continue
  w=1920 h=1080
  UNITY_LOG="$proj/Logs/look.log" "$here/capture.sh" "$spec,w=$w,h=$h,out=$out/$name.png" > "$out/$name.txt" 2>&1 \
    || { echo "look.sh: $name failed (Logs/look.log)"; continue; }
  echo "  $name"
done
# LookMeter on the usual view, against TARGET.jpg's table.
[[ "$only" == *",1,"* ]] && "$PY" "$here/lookmeter.py" "$out/1-firebase.png" --json > "$out/1-firebase.look.json"
# Flicker: three consecutive frames of a still scene, the firebase's usual view and Rice Fields' (≤ 1.30).
if [[ "$only" == *",1,"* ]]; then
  for f in "firebase|seed=3,tick=700,x=0" "rice|scenario=rice-fields,seed=3,tick=700,x=0"; do
    name="${f%%|*}"; spec="${f#*|}"
    UNITY_LOG="$proj/Logs/look.log" "$here/capture.sh" "$spec,w=1920,h=1080,frames=3,out=$out/flicker-$name.png" > /dev/null 2>&1
    "$PY" "$here/flicker.py" "$out/flicker-$name.0.png" "$out/flicker-$name.1.png" "$out/flicker-$name.2.png" > "$out/flicker-$name.txt"
    echo "  flicker $name: $(grep -o 'worst pair mean |dL\*| [0-9.]*' "$out/flicker-$name.txt")"
  done
fi
echo "(in $out)"
