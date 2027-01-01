#!/usr/bin/env bash
# usage: Tools/shots.sh <set> <folder> [mode] [only]   (the scene must be open in the Editor, not playing)
set -u; cd "$(dirname "$0")/.."; W="$(pwd -W)"; export UNITY_PROJECT_PATH="$W"
mkdir -p "Captures/$2"; rm -f "Captures/$2/done.txt"
unity command script recompile --wait >/dev/null 2>&1 || { echo "COMPILE FAILED"; exit 2; }
unity command editor.playmode start --wait >/dev/null 2>&1; unity wait ready >/dev/null 2>&1
unity command script eval "return Pools.EditorTools.PoolsShots.Capture(\"$1\", \"$2\", \"${3:-Planar}\", \"${4:-}\");" --result-only
for i in $(seq 1 90); do [ -f "Captures/$2/done.txt" ] && break; sleep 1; done
[ -f "Captures/$2/done.txt" ] && cat "Captures/$2/done.txt" || echo "TIMEOUT"
[ "${KEEP_PLAYING:-0}" = 1 ] || unity command editor.playmode stop >/dev/null 2>&1
