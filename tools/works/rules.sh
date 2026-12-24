#!/usr/bin/env bash
# The five rules that ask a position's kind, each seeing a work's new kind alone, the other four the ground it was
# (PLAN 12.172 on claude/project-thread-works). An experiment: this branch is never to be merged.
# R is a mask of the rules shown the OLD ground: 1 morale, 2 climb, 4 flank, 8 trench's end, 16 wall.
# From the project folder: tools/works/rules.sh            (all; or tools/works/rules.sh 30 29: those masks)
set -e
cd "$(dirname "$0")/../.."
dotnet build tools/simcs/SimCs.csproj -c Release -v q -nologo
dll=tools/simcs/bin/Release/net8.0/simcs.dll
name() { case $1 in 0) echo "as built";; 31) echo "none";; 30) echo morale;; 29) echo climb;; 27) echo flank;; 23) echo "trench end";; 15) echo wall;; *) echo "mask $1";; esac; }
for r in ${@:-0 31 30 29 27 23 15}; do
  export R=$r; line=""; sum=0
  for op in firebase:us the-wire:us first-light:us the-crossing:us the-dikes:vc; do
    # 192 seeds, 1 to 192, in four blocks of 48 at once.
    w=$(for f in 1 49 97 145; do dotnet $dll scenario 48 ${op%:*} side=${op#*:} level=veteran from=$f dig=3 & done | grep -oE 'wins +[0-9]+' | awk '{s+=$2} END {print s}')
    line="$line ${op%:*} $w"; sum=$((sum + w))
  done
  echo "R=$r ($(name $r) sees the new kind):$line = $sum of 960"
done
