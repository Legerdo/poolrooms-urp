"""usage: review.py <folder with route.mp4 + route.txt> <out folder>
Frame differences (flashes), one frame per route point, and the sound as spectrogram + level curve with the route points marked."""
import os, re, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageDraw
src, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True); mp4 = os.path.join(src, "route.mp4")
pts = [(float(m[1]), m[2]) for m in (re.match(r"([\d.]+)s lap \d+ (?:CHECKPOINT|point) (.+?) feet", l) for l in open(os.path.join(src, "route.txt"), encoding="utf8")) if m]
# --- video: 320x180 grey, every frame
W, H = 320, 180; p = subprocess.Popen(["ffmpeg", "-loglevel", "error", "-i", mp4, "-vf", f"scale={W}:{H}:flags=area", "-f", "rawvideo", "-pix_fmt", "gray", "-"], stdout=subprocess.PIPE)
v = np.frombuffer(p.stdout.read(), np.uint8).reshape(-1, H, W).astype(np.float32); n = len(v); mean = v.mean((1, 2))
step = np.abs(np.diff(mean)); diff = np.abs(np.diff(v, axis=0)).mean((1, 2)); second = np.abs(2 * mean[1:-1] - mean[:-2] - mean[2:])   # a flash goes up and back down
print(f"{n} frames, {n/60:.2f} s; largest jump of the mean level {step.max():.2f}/255 at {step.argmax()/60:.2f} s; largest flash {second.max():.2f} at {(second.argmax()+1)/60:.2f} s; largest frame difference {diff.max():.1f} at {diff.argmax()/60:.2f} s")
for name, a in (("jump", step), ("flash", second)): print("  top", name, [(round(float(a[i]), 2), round(i / 60, 2)) for i in np.argsort(-a)[:8]])
print("  black or frozen frames:", int((mean < 2).sum()), int((diff == 0).sum()))
# --- sound
raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", mp4, "-f", "f32le", "-ac", "2", "-ar", "48000", "-"], capture_output=True).stdout; a = np.frombuffer(raw, np.float32).reshape(-1, 2); m = a.mean(1); sr = 48000
hop, win = 1200, 4800; k = (len(m) - win) // hop; idx = np.arange(k) * hop; fr = np.stack([m[i:i + win] for i in idx]) * np.hanning(win); sp = np.abs(np.fft.rfft(fr)) / (win / 4); f = np.fft.rfftfreq(win, 1 / sr)
rms = np.sqrt((fr ** 2).mean(1) * 8 / 3); db = 20 * np.log10(np.maximum(rms, 1e-6)); cen = (sp ** 2 * f).sum(1) / np.maximum((sp ** 2).sum(1), 1e-12); d = np.abs(np.diff(m)); print(f"sound {len(m)/sr:.2f} s, peak {np.abs(a).max():.3f}, clipped samples {(np.abs(a) >= 0.999).sum()}, silent windows {(db < -70).sum()}, largest sample step {d.max():.3f} at {d.argmax()/sr:.2f} s")
edges = [t for t, _ in pts]
for i, (t, name) in enumerate(pts[:-1]):
    s = (idx / sr >= t) & (idx / sr < pts[i + 1][0]); hi = sp[:, f > 3000]; lo = sp[:, (f > 60) & (f <= 3000)]
    if s.sum() > 2: print(f"  {t:6.1f}s after {name:28s} level {db[s].mean():6.1f} dB (floor {np.percentile(db[s], 10):6.1f})  centroid {cen[s].mean():6.0f} Hz  >3 kHz share {(hi[s]**2).sum()/max((hi[s]**2).sum()+(lo[s]**2).sum(),1e-12)*100:5.2f} %")
S = 20 * np.log10(np.maximum(sp, 1e-7)); rows = np.geomspace(40, 16000, 300); img = np.stack([S[:, np.abs(f - r).argmin()] for r in rows[::-1]]); img = np.clip((img + 110) / 80, 0, 1); im = Image.fromarray((img * 255).astype(np.uint8)).resize((1800, 420)).convert("RGB"); dr = ImageDraw.Draw(im); T = len(m) / sr
for j, (t, name) in enumerate(pts): x = t / T * 1800; dr.line((x, 0, x, 420), fill=(255, 90, 40)); dr.text((x + 2, 2 + (j % 12) * 12), name, fill=(255, 230, 90))
y = 418 - np.clip((db + 80) / 80, 0, 1) * 200; dr.line([(i * hop / sr / T * 1800, float(y[i])) for i in range(k)], fill=(90, 220, 255)); im.save(os.path.join(out, "sound.png"))
# --- a frame shortly after every route point
with tempfile.TemporaryDirectory() as tmp:
    ims = []
    for j, (t, name) in enumerate(pts): q = os.path.join(tmp, f"{j:02}.jpg"); subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-ss", f"{max(t - 0.15, 0):.2f}", "-i", mp4, "-frames:v", "1", "-vf", "scale=480:-1", q]); ims.append((q, f"{t:.1f}s {name}"))
    cols = 5; h = 270; sheet = Image.new("RGB", (480 * cols, h * ((len(ims) + cols - 1) // cols)))
    for j, (q, l) in enumerate(ims):
        if os.path.exists(q): c = Image.open(q); ImageDraw.Draw(c).text((6, 4), l, fill=(255, 230, 90)); sheet.paste(c, (480 * (j % cols), h * (j // cols)))
    sheet.save(os.path.join(out, "route.jpg"), quality=88)
