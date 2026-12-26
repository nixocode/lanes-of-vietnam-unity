#!/usr/bin/env bash
# Works (PLAN 12.180): are the thirteen operations unmoved with nothing built, and is building worth it in the ten campaign battles?
# tools/works/measure.sh [pins|none|mine|both|wire|foewire|punji|foepunji|raise|raiserear|raisenoheart|raisefree|raiseinstant|raisegift|raisehalf|towers]...    (nothing: the first four; the last four are three belts, the player's or his enemy's, and raise is four things built in the battle, raiserear has the hindmost squad build and not the foremost, raisenoheart that without the will it gives back, raisefree gives the points back, raiseinstant puts each up at once with no squad sent, raisegift both, raisehalf at half price, towers two towers). Needs the .NET 8 SDK as `dotnet`.
cd "$(dirname "$0")/../.." || exit 1
dotnet build tools/simcs/SimCs.csproj -c Release -v q -nologo || exit 1
dll=tools/simcs/bin/Release/net8.0/simcs.dll
pins="325337560 1387267203 2407942743 3114080040 3710774495 4193632190 1723099575 1434817279 2543591862 2001013511 2308789416 823024119 3505620870"
battles="firebase:us the-wire:us first-light:us lz-x-ray:us creek-bed:vc broken-arrow:us earth-fights:vc rice-fields:vc the-crossing:us the-dikes:vc"
for what in ${@:-pins none mine both}; do
  if [ "$what" = pins ]; then
    got=$(dotnet $dll scenario hash 1 | sed -nE 's/.*final ([0-9]+)u?.*/\1/p' | tr '\n' ' ')
    if [ "$got" = "$pins " ]; then echo "pins: all thirteen as recorded"; else echo "pins: MOVED"; echo "  recorded $pins"; echo "  got      $got"; fi
    continue
  fi
  case $what in none) words="";; mine) words="dig=3";; both) words="dig=3 foedig=3";; raise) words="raise=4";; raiserear) words="raise=4 rear";; raisenoheart) words="raise=4 rear heart=0";; raisefree) words="raise=4 free";; raiseinstant) words="raise=4 instant";; raisegift) words="raise=4 free instant";; raisehalf) words="raise=4 buildcp=0.5";; towers) words="raise=2 towers";; wire|foewire|punji|foepunji) words="$what=3";; *) echo "what is $what?"; exit 1;; esac
  line=""; sum=0
  for b in $battles; do
    w=$(for f in 1 49 97 145; do dotnet $dll scenario 48 ${b%:*} side=${b#*:} level=veteran from=$f $words & done | grep -oE 'wins +[0-9]+' | awk '{s+=$2} END {print s+0}')
    line="$line ${b%:*} $w"; sum=$((sum + w))
  done
  echo "$what:$line = $sum of 1920"
done
