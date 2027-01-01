#!/usr/bin/env bash
# usage: Tools/bake.sh "<static builder call>"   e.g. Tools/bake.sh "Pools.EditorTools.PoolsLevel.Build(true)"
set -u; cd "$(dirname "$0")/.."; export UNITY_PROJECT_PATH="$(pwd -W)"; S=$SECONDS
ev(){ unity command script eval "$1" --result-only --timeout 280; }
# An edited script only takes effect after a compile, so always compile before building.
unity command script recompile --wait >/dev/null 2>&1 || { echo "COMPILE FAILED"; unity command script recompile --wait; exit 2; }
unity wait ready >/dev/null 2>&1
[ -n "${1:-}" ] && ev "$1; return \"built\";"
# Unity 6000.7.1f1 silently skips the probe volume on the first bake of a new baking set, so the result is checked and baked once more.
for attempt in 1 2; do
  ev 'Pools.EditorTools.PoolsLighting.Bake(); return "baking";' >/dev/null; sleep 1
  for i in $(seq 1 580); do r=$(ev 'return UnityEditor.Lightmapping.isRunning+" "+UnityEditor.Lightmapping.buildProgress.ToString("0.00");' 2>/dev/null); echo "$r" | grep -q False && break; sleep 1; done
  v=$(ev 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); UnityEditor.AssetDatabase.SaveAssets(); return Pools.EditorTools.PoolsLighting.Verify();'); echo "attempt $attempt: $v after $((SECONDS-S)) s"
  echo "$v" | grep -q '"OK' && exit 0
done
exit 1
