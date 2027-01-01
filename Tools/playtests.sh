#!/usr/bin/env bash
# PlayMode tests in the open Editor; the result list is read from "test status" because the CLI wait can lose the connection during the reload.
set -u; cd "$(dirname "$0")/.."; export UNITY_PROJECT_PATH="$(pwd -W)"; mkdir -p TestResults
unity command test run --mode playmode --filter "${1:-Pools.Tests.PlayMode}" --filter-type "${2:-assembly}" --async-tests true --json > TestResults/play_start.json 2>&1
for i in $(seq 1 400); do sleep 2; unity command test status --json > TestResults/play.json 2>/dev/null; grep -q '"status":"completed"' TestResults/play.json && break; done
python -c "
import json,re
s=open('TestResults/play.json',encoding='utf8').read(); d=json.JSONDecoder().raw_decode(s[s.index('{'):])[0]; print(d['summary'])
for r in d['results']: print(r['status'], r['fullName'].split('.')[-1], round(r['duration'],1), (r['message'] or '').strip()[:300])
import sys; sys.exit(0 if d['summary']['failed']==0 and d['summary']['passed']>0 else 8)"
