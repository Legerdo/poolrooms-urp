"""usage: python sheet.py out.jpg cols width img [img...]  - labelled contact sheet for visual review"""
import sys
from PIL import Image, ImageDraw
out, cols, w = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); paths = sys.argv[4:]
ims = [Image.open(p).convert("RGB") for p in paths]; h = round(w * ims[0].height / ims[0].width); rows = -(-len(ims) // cols)
s = Image.new("RGB", (cols * w, rows * h)); d = ImageDraw.Draw(s)
for i, (p, im) in enumerate(zip(paths, ims)):
    x, y = (i % cols) * w, (i // cols) * h; s.paste(im.resize((w, h), Image.LANCZOS), (x, y)); d.rectangle((x, y, x + 260, y + 14), fill=(0, 0, 0)); d.text((x + 3, y + 1), "/".join(p.replace("\\", "/").split("/")[-2:]), fill=(255, 255, 0))
s.save(out, quality=90)
