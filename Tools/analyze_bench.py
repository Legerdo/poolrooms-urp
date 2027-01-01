"""usage: analyze_bench.py Bench/run1 Bench/run2 ...   Recomputes every statistic from the raw frames.csv and checks the gates."""
import csv, json, math, sys, os
import numpy as np
GB = 2 ** 30
def pct(v, q): v = np.sort(v); return float(v[min(len(v) - 1, math.ceil(q * len(v)) - 1)])
allok = True
for d in sys.argv[1:]:
    s = json.load(open(os.path.join(d, "summary.json"))); f = np.genfromtxt(os.path.join(d, "frames.csv"), delimiter=",", names=True); m = np.genfromtxt(os.path.join(d, "memory.csv"), delimiter=",", names=True)
    ms, gpu, main = f["ms"], f["gpu"], f["cpuMain"]; valid = ~np.isnan(gpu) & (gpu > 0) & (main > 0); run = m[m["measuring"] == 1]; ded = run["dedicatedBytes"]; ded = ded[ded > 0]
    gates = {"frame P95 <= 16.67 ms": (pct(ms, .95), 16.67), "GPU P95 <= 14 ms": (pct(gpu[valid], .95) if valid.any() else float("nan"), 14), "CPU main P95 <= 12 ms": (pct(main[valid], .95) if valid.any() else float("nan"), 12), "dedicated VRAM max <= 14 GiB": (ded.max() / GB if len(ded) else float("nan"), 14)}
    print(f"== {d}: {s['result']}, failure {s['failure']}, {s['gpu']}, {s['api']}, {s['resolution']} x{s['renderScale']}, dev {s['developmentBuild']}, vSync {s['vSync']}, cap {s['targetFps']}, {s['reflection']}")
    print(f"   frames {len(ms)} in {ms.sum()/1000:.1f} s, avg {len(ms)/(ms.sum()/1000):.1f} fps, frame P50/P95/P99/max {pct(ms,.5):.2f}/{pct(ms,.95):.2f}/{pct(ms,.99):.2f}/{ms.max():.2f} ms, >33.3 ms: {(ms>33.3).sum()}, without timings {(~valid).sum()}")
    for n, v in (("GPU", gpu), ("CPU main", main), ("CPU render", f["cpuRender"])): w = v[valid]; print(f"   {n}: mean {w.mean():.2f} P50 {pct(w,.5):.2f} P95 {pct(w,.95):.2f} P99 {pct(w,.99):.2f} max {w.max():.2f} ms")
    print(f"   VRAM dedicated max {ded.max()/GB:.2f} GiB mean {ded.mean()/GB:.2f} ({len(ded)} samples), RAM working set max {run['workingSetBytes'].max()/GB:.2f} private max {run['privateBytes'].max()/GB:.2f} GiB, private first/last minute {run['privateBytes'][:50].mean()/GB:.3f}/{run['privateBytes'][-50:].mean()/GB:.3f}; GC {s.get('gcCollections')}")
    assert abs(pct(ms, .95) - s["frameMs"]["p95"]) < 0.01, "the player's own P95 differs from the raw data"
    complete = s["failure"] is None and s["result"].startswith("completed") and ms.sum() / 1000 >= 300 and (~valid).sum() < 0.01 * len(ms)
    for g, (v, lim) in gates.items(): ok = v <= lim; allok &= bool(ok and complete); print(f"   {'PASS' if ok else 'FAIL'} {g}: {v:.2f}")
    print("   run complete and >= 300 s:", complete)
print("ALL PASS" if allok else "NOT ALL PASS")
