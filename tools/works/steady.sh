#!/usr/bin/env bash
# How much should each work steady its side (PLAN 12.172)? An experiment: this branch is never to be merged.
# tools/works/steady.sh [values]    (nothing: 0 0.06 0.12). Nothing built: 1239 of 1920.
cd "$(dirname "$0")/../.." || exit 1
for v in ${@:-0 0.06 0.12}; do echo "STEADY=$v"; STEADY=$v tools/works/measure.sh mine both | grep ' = '; done
