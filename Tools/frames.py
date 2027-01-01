"""usage: frames.py <mp4> <out.jpg> <first frame> <count> [every=1] [width=640] [cols=4]   Consecutive frames of a 60 fps recording in one sheet."""
import subprocess, sys
import numpy as np
from PIL import Image, ImageDraw
mp4, out, first, count = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); every, w, cols = (int(a) for a in (sys.argv[5:] + ["1", "640", "4"][len(sys.argv) - 5:])); h = w * 9 // 16
raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-ss", f"{max(first - 0.5, 0) / 60:.5f}", "-i", mp4, "-vf", f"select='not(mod(n\\,{every}))',scale={w}:{h}:flags=area", "-vsync", "0", "-frames:v", str(count), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True).stdout
v = np.frombuffer(raw, np.uint8).reshape(-1, h, w, 3); sheet = Image.new("RGB", (w * cols, h * -(-len(v) // cols)))
for i, f in enumerate(v): im = Image.fromarray(f); ImageDraw.Draw(im).text((5, 3), f"{first + i * every}  {(first + i * every) / 60:.2f}s", fill=(255, 230, 60)); sheet.paste(im, (w * (i % cols), h * (i // cols)))
sheet.save(out, quality=88)
