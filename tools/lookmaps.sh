#!/bin/zsh
# The look checklist (Docs/audit/EARLY-ACCESS-AUDIT.md, "Tokens"): every map at the audit's frame, mid-fight with the HUD
# on, and a close-up of the men there, rendered by tools/capture.sh in Unity with the GPU. Each view change is checked
# against one set of these, rather than by pictures taken one at a time.
#
#   tools/lookmaps.sh base                      every scenario, both shots, to captures/maps/base/
#   tools/lookmaps.sh after lz-x-ray,creek-bed  only these scenarios
#   tools/lookmaps.py base after                captures/maps/base-after.html: the two sets side by side
#
# The frame is the audit's: scenario=<id>,seed=3,tick=1400,ui=1 (camera at x 0, the map's own battle view), except where
# the match is over by then (below). The close-up
# is the same moment with men=1: the field glasses on the thickest knot of living men. Each picture has its .json beside
# it, with menInFrame and manPixelsMedian (a standing man's height on the picture, in pixels), and a .txt of LookMeter.
set -u
here="${0:A:h}"
proj="${here:h}"
label="${1:?a label: tools/lookmaps.sh base}"
cd "$proj"
# The scenarios, in the game's order, from Sim/Scenario.cs: a new map is in the checklist without touching this file.
all=(${(f)"$(grep -o 'Id = "[a-z0-9-]*", Title' Assets/_Project/Scripts/Sim/Scenario.cs | sed 's/Id = "\(.*\)", Title/\1/')"})
if (( $# > 1 )); then ids=(${(s:,:)2}); else ids=($all); fi
# Where seed 3 is over before tick 1400, a tick mid-fight instead. Rice Fields: the Americans' will breaks at tick 1114
# with nobody playing them (simcs scenario hash 3, 2026-12-06), so the audit's own picture of it is the end screen.
typeset -A tick=(rice-fields 800)
out="captures/maps/$label"
mkdir -p "$out"
start=$(date +%s)
fail=0
for id in $ids; do
  (( ${all[(Ie)$id]} )) || { echo "lookmaps.sh: no scenario \"$id\" (there are: ${(j:, :)all})" >&2; fail=1; continue; }
  for shot in "frame|ui=1" "men|ui=0,men=1"; do
    name="${shot%%|*}"; extra="${shot#*|}"
    spec="scenario=$id,seed=3,tick=${tick[$id]:-1400},$extra,out=$out/$id-$name.png"
    rm -f "$out/$id-$name".{png,json,txt}   # a failed run must not leave the last set's picture standing in
    UNITY_LOG="$proj/Logs/lookmaps.log" "$here/capture.sh" "$spec" > "$out/$id-$name.txt" 2>&1
    if [[ -f "$out/$id-$name.png" && -f "$out/$id-$name.json" ]]; then
      px=$(grep -o '"manPixelsMedian": [0-9.]*' "$out/$id-$name.json" | grep -o '[0-9.]*$')
      n=$(grep -o '"menInFrame": [0-9]*' "$out/$id-$name.json" | grep -o '[0-9]*$')
      over=""; grep -q '"over": true' "$out/$id-$name.json" && over="  (THE MATCH IS OVER: pick an earlier tick)"
      printf "  %-14s %-5s tick %4s  %3s men in frame, a man %5s px tall%s\n" "$id" "$name" "${tick[$id]:-1400}" "$n" "$px" "$over"
    else
      echo "  $id $name FAILED (Logs/lookmaps.log, $out/$id-$name.txt)"; fail=1
    fi
  done
done
PY="${LOV_PYTHON:-$here/.venv/bin/python}"; [[ -x "$PY" ]] || PY=python3
"$PY" "$here/lookmaps.py" "$label"
echo "lookmaps.sh: $(( $(date +%s) - start ))s, in $out"
exit $fail
