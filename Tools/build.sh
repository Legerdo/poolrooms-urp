#!/usr/bin/env bash
# Windows x64, DX12, Mono, non-development build into Builds/Windows (Editor must be open on this project)
set -u; cd "$(dirname "$0")/.."; export UNITY_PROJECT_PATH="$(pwd -W)"
unity command script recompile --wait >/dev/null 2>&1 || exit 2
unity command script eval 'return Pools.EditorTools.PoolsBuild.Configure();' --result-only
unity command build run --target StandaloneWindows64 --output-path Builds/Windows/Poolrooms.exe --confirm true --wait --timeout 300 "$@"
