#!/usr/bin/env bash
# The mending of PLAN 12.172 taken apart. An experiment: this branch is never to be merged.
# OFF: 0 as mended, 1 without the shelter beside a trench, 2 without the shorter pause, 3 neither (as it was), 4 mended and no climb for the builder.
# tools/works/parts.sh [masks]    192 seeds a battle, dig=3, five battles; compare with 613 (nothing built), 576 (before the mending)
cd "$(dirname "$0")/../.." || exit 1
dotnet build tools/simcs/SimCs.csproj -c Release -v q -nologo || exit 1
dll=tools/simcs/bin/Release/net8.0/simcs.dll
for o in ${@:-0 1 2 3 4}; do
  export OFF=$o; line=""; sum=0
  for op in firebase:us the-wire:us first-light:us the-crossing:us the-dikes:vc; do
    w=$(for f in 1 49 97 145; do dotnet $dll scenario 48 ${op%:*} side=${op#*:} level=veteran from=$f dig=3 & done | grep -oE 'wins +[0-9]+' | awk '{s+=$2} END {print s+0}')
    line="$line ${op%:*} $w"; sum=$((sum + w))
  done
  echo "OFF=$o:$line = $sum of 960"
done
