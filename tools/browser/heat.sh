#!/bin/zsh
# The heat bench (PLAN §12.168): how much power the Mac draws, and how warm it gets, while the game sits in each of a
# fixed set of scenes for a sustained run; and the same for any command of ours (a Unity build, a test suite).
#   tools/browser/heat.sh                          every scene below, DUR seconds each (default 300), a rest between
#   SCENES="start fight:firebase" DUR=120 tools/browser/heat.sh
#   CMD="tools/editrun/run.sh" NAME=editrun tools/browser/heat.sh      a command of ours instead of the game
#   POWERMETRICS=1 tools/browser/heat.sh           also the processor's and graphics' own watts and the thermal
#                                                  pressure, from powermetrics (sudo: run `sudo -v` first, the owner's yes)
#   HELD=1                                         a window on the screen at its own rate (headless Chrome is held to 60)
#   OLD=1                                          the game as it was before day 2: a still match not slowed (?still=0)
#   FRAMES=60                                      the game's FRAME RATE at 60 (or 30) instead of the screen's (?frames=)
# Scenes: start (the start screen), menu (the settings over a running match), paused (a match paused with P),
# fight:<scenario> (the stress match's fight, the battle view), soldier:<scenario> (the soldier's view, walked),
# background (a fight with a blank tab in front of it). The game runs with the browser's own throttles (drive.mjs REAL=1)
# and, in the probe's matches, AutoQuality held at the top step: the most the picture costs, and the same every run.
# Without sudo the power is the Mac's own count (ioreg's AppleSmartBattery: SystemLoad, what the whole Mac draws, in mW)
# and the warmth the battery's temperature, sampled every 2 and 10 s; neither needs a password.
# Plugged into the full charger, nothing else running, Energy Saver off. heatsum.py sums a run's folder.
set -e
cd "${0:A:h}/../.."
here="${0:A:h}"
URL=${URL:-http://127.0.0.1:8072/}
SEED=${SEED:-3}
DUR=${DUR:-300}
REST=${REST:-60}
OUT="Logs/heat/heat-$(date +%Y%m%d-%H%M%S)"
mkdir -p "$OUT"
(caffeinate -u -d -t 14400 &) 2>/dev/null || true

sample() {   # sample <file>: one line every 2 s until killed
  # (macOS 27: AppleSmartBattery's PowerTelemetryData has SystemLoad, what the whole Mac draws in mW, on the charger or the
  # battery; SystemPowerIn, what comes in from the charger, 0 on battery; BatteryPower, signed but printed unsigned. The
  # battery's temperature is not in that node: "Temperature"=2989 (0.01 °C) in the whole registry, read every 10 s.)
  print "t_s system_mW charger_mW battery_mW battery_cC charging therm chrome_cpu unity_cpu" > $1
  local t0=$(date +%s) n=0 tmp=NA
  while true; do
    local io=$(ioreg -rw0 -c AppleSmartBattery)
    local sys=$(print -r -- $io | grep -o '"SystemLoad"=[0-9]*' | head -1 | cut -d= -f2)
    local inn=$(print -r -- $io | grep -o '"SystemPowerIn"=[0-9]*' | head -1 | cut -d= -f2)
    local bat=$(print -r -- $io | grep -o '"BatteryPower"=[0-9]*' | head -1 | cut -d= -f2)
    (( n % 5 == 0 )) && tmp=$(ioreg -lw0 | grep -o '"Temperature" *= *[0-9]*' | head -1 | grep -o '[0-9]*$')
    local chg=$(print -r -- $io | grep -o '"ExternalConnected" = [A-Za-z]*' | head -1 | grep -o '[A-Za-z]*$')
    local th=$(pmset -g therm 2>/dev/null | grep -o 'CPU_Speed_Limit[^0-9]*[0-9]*' | grep -o '[0-9]*$')
    local cpu=$(ps -A -o %cpu=,comm= | awk '/Chrome|Chromium/ {s+=$1} END {printf "%.0f", s}')
    local uni=$(ps -A -o %cpu=,comm= | awk '/Unity/ {s+=$1} END {printf "%.0f", s}')
    print "$(( $(date +%s) - t0 )) ${sys:-NA} ${inn:-NA} ${bat:-NA} ${tmp:-NA} ${chg:-NA} ${th:-100} $cpu $uni" >> $1
    n=$(( n + 1 ))   # (not (( n++ )): under set -e its status 1 at n 0 ended the sampler)
    sleep 2
  done
}

measure() {  # measure <name> <command...>
  local name=$1; shift
  mkdir -p "$OUT/$name"
  echo "== $name ($(date +%H:%M:%S))"
  sample "$OUT/$name/power.txt" & local sp=$!
  local pm=
  if [[ -n $POWERMETRICS ]] && sudo -n true 2>/dev/null; then
    sudo -n powermetrics -i 2000 --samplers cpu_power,gpu_power,thermal > "$OUT/$name/powermetrics.txt" 2>/dev/null & pm=$!
  fi
  "$@" > "$OUT/$name/drive.txt" 2>&1 || true
  kill $sp 2>/dev/null || true
  [[ -n $pm ]] && sudo -n kill $pm 2>/dev/null || true
  grep -E 'eval|fast-forwarded|hidden|front|TIMED' "$OUT/$name/drive.txt" || true
}

steps() {    # steps <scene> > json
  local pre='{"waitFor": "\\[LOV\\] perf: fast-forwarded", "timeout": 240}, {"wait": 2},'
  local hz='{"eval": "window.lovHz ? window.lovHz() : 0"},'
  case $1 in
    start) print "[{\"waitFor\": \"\\\\[LOV\\\\] (ready|start screen)\", \"timeout\": 300}, {\"wait\": $DUR}, {\"shot\": \"end\"}]" ;;
    menu) print "[$pre {\"key\": \"Escape\"}, {\"wait\": 1}, {\"shot\": \"menu\"}, $hz {\"wait\": $DUR}, {\"shot\": \"end\"}]" ;;
    paused) print "[$pre {\"key\": \"p\"}, {\"wait\": 1}, {\"shot\": \"paused\"}, $hz {\"wait\": $DUR}, {\"shot\": \"end\"}]" ;;
    background) print "[$pre {\"shot\": \"before\"}, {\"hide\": true}, {\"wait\": $DUR}, {\"show\": true}, {\"wait\": 2}, {\"shot\": \"end\"}]" ;;
    *) print "[$pre {\"shot\": \"begin\"}, $hz {\"wait\": $DUR}, {\"shot\": \"end\"}]" ;;
  esac
}

if [[ -n $CMD ]]; then
  measure ${NAME:-cmd} zsh -c "$CMD"
else
  scenes=(${=SCENES:-start menu paused background fight:firebase fight:rice-fields fight:lz-x-ray fight:razorback soldier:firebase})
  # A rest first, so the first scene starts from the same cool Mac as the rest do.
  echo "== rest ($(date +%H:%M:%S))"; mkdir -p "$OUT/rest"; sample "$OUT/rest/power.txt" & rp=$!; sleep $REST; kill $rp
  for sc in $scenes; do
    kind=${sc%%:*}; map=${sc#*:}; [[ $map == $sc ]] && map=firebase
    q="?seed=$SEED&scenario=$map"
    case $kind in
      start) q="?seed=$SEED" ;;
      fight|background) q="?perf=1&stress=1&seed=$SEED&scenario=$map" ;;
      soldier) q="?perf=1&soldier=30&seed=$SEED&scenario=$map" ;;
      menu|paused) q="?perf=1&seed=$SEED&scenario=$map" ;;
    esac
    [[ -n $FRAMES ]] && q="$q&frames=$FRAMES"
    [[ -n $OLD ]] && q="$q&still=0"
    steps $kind > "$OUT/$kind.json"
    name=${sc//:/-}${FRAMES:+-f$FRAMES}${OLD:+-old}
    if [[ -n $HELD ]]; then
      measure $name env REAL=1 HEADFUL=1 FPS60=1 node "$here/drive.mjs" "$URL$q" "$OUT/$kind.json" "$OUT/$name/run"
    else
      measure $name env REAL=1 FPS60=1 node "$here/drive.mjs" "$URL$q" "$OUT/$kind.json" "$OUT/$name/run"
    fi
    # Between scenes the Mac cools again, measured too: how far it comes back down says how much a scene left behind.
    mkdir -p "$OUT/$name-rest"; sample "$OUT/$name-rest/power.txt" & rp=$!; sleep $REST; kill $rp
  done
fi
python3 "$here/heatsum.py" "$OUT" | tee "$OUT/heat.txt"
echo "(all of it in $OUT)"
