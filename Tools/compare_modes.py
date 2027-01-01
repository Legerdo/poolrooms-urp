"""usage: compare_modes.py <out folder> [probe ssr planar folders]   Same route, same frame numbers, three water reflection techniques.
Writes a side by side sheet of the sideways walk in B and measures how steady the picture is there."""
import os, re, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw
out = sys.argv[1]; dirs = sys.argv[2:] or [f"Captures/Video/{m}" for m in ("probe", "ssr", "planar")]; os.makedirs(out, exist_ok=True); names = [os.path.basename(d) for d in dirs]
route = [open(os.path.join(d, "route.txt"), encoding="utf8").read() for d in dirs]; print("identical route logs:", all(r == route[0] for r in route))
t = {m[1].strip(): float(m[0]) for m in re.findall(r"([\d.]+)s lap 0 (?:CHECKPOINT|point) (.+?) feet", route[0])}; a, b = t["B edge 1"], t["B edge 3"]; print(f"B sideways walk {a:.2f} .. {b:.2f} s")
def read(d, start, count, every, w, h):
    r = subprocess.run(["ffmpeg", "-loglevel", "error", "-ss", f"{start:.4f}", "-i", os.path.join(d, "route.mp4"), "-vf", f"select='not(mod(n\\,{every}))',scale={w}:{h}:flags=area", "-vsync", "0", "-frames:v", str(count), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True).stdout
    return np.frombuffer(r, np.uint8).reshape(-1, h, w, 3)
# sheet: 6 moments x modes
k = 6; w, h = 640, 360; step = int((b - a) * 60 / (k - 1)); ims = [read(d, a, k, step, w, h) for d in dirs]; sheet = Image.new("RGB", (w * len(dirs), h * k))
for c, v in enumerate(ims):
    for r, f in enumerate(v): im = Image.fromarray(f); ImageDraw.Draw(im).text((6, 4), f"{names[c]}  {a + r * step / 60:.2f}s", fill=(255, 230, 60)); sheet.paste(im, (c * w, r * h))
sheet.save(os.path.join(out, "modes.jpg"), quality=90)
# steadiness: only pixels that differ between techniques are reflections; second difference in time cancels steady motion
W, H = 640, 360; n = int((b - a) * 60); g = [read(d, a, n, 1, W, H).astype(np.float32).mean(3) for d in dirs]; n = min(len(x) for x in g)
mask = np.max([np.abs(g[i][:n] - g[j][:n]) for i in range(len(g)) for j in range(i)], axis=0) > 6; print(f"pixels where the techniques differ by more than 6/255: {mask.mean()*100:.1f} % of the picture")
for name, v in zip(names, g):
    v = v[:n]; acc = np.abs(2 * v[1:-1] - v[:-2] - v[2:])[:, :, :]; m = mask[1:-1]; per = np.array([x[q].mean() if q.any() else 0 for x, q in zip(acc, m)])
    d = np.abs(np.diff(v, axis=0)); pops = (np.abs(np.diff(v.mean((1, 2)))) > 1.0).sum(); print(f"  {name:7s} flicker mean {per.mean():.2f} P95 {np.percentile(per,95):.2f} max {per.max():.2f} /255; share of reflection pixels with flicker > 20: {(acc[m] > 20).mean()*100:.2f} %; whole-picture jumps > 1/255: {pops}")
