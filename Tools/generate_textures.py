"""Procedural PBR maps for the 0.15 m tile module + channel packing of the CC0 sets.
Deterministic (fixed seeds). usage: python -I Tools/generate_textures.py <project root>"""
import sys, os
import numpy as np
from PIL import Image
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(sys.argv[1]); OUT = os.path.join(ROOT, "Assets/Pools/Art/Textures"); SRC = os.path.join(ROOT, "SourceAssets/ambientCG")

def periodic_noise(n, lo, hi, seed, falloff=1.0):
    """band limited periodic noise, lo..hi cycles per texture, unit std"""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n) * n
    k = np.hypot(*np.meshgrid(f, np.fft.rfftfreq(n) * n, indexing="ij"))
    amp = np.where((k >= lo) & (k <= hi), 1.0 / np.maximum(k, 1e-3) ** falloff, 0.0)
    spec = amp * np.exp(2j * np.pi * r.random(k.shape))
    x = np.fft.irfft2(spec, s=(n, n)); x -= x.mean()
    return (x / (x.std() + 1e-9)).astype(np.float32)

def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

def normal_from_height(h, metres):
    """+Y up (OpenGL / Unity) normal map from a periodic height field in metres"""
    px = metres / h.shape[0]
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px)
    dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / (2 * px)   # image row 0 = top = +v
    n = np.dstack([-dx, -dy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n

def save(name, a):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name), compress_level=3); print(name, a.shape)

def tiles(name, n, count, size, grout, edge, seed, glaze, pillow):
    metres = count * size
    c = (np.arange(n) + 0.5) / n * metres
    u, v = np.meshgrid(c, c)
    # slightly hand laid joints: the joint line wanders by a fraction of a millimetre
    wob = 0.00022 * periodic_noise(n, 2, 24, seed + 9)
    fu, fv = (u + wob) % size, (v + np.roll(wob, n // 3, 1)) % size
    du, dv = np.minimum(fu, size - fu) - grout / 2, np.minimum(fv, size - fv) - grout / 2
    r = edge                                             # rounded corner distance to the joint
    qx, qy = np.maximum(r - du, 0), np.maximum(r - dv, 0)
    d = np.where((du < r) & (dv < r), r - np.hypot(qx, qy), np.minimum(du, dv))
    tile = smooth(0.0, 0.0004, d)                        # 1 on glaze, 0 in joint
    shoulder = np.clip(1 - d / edge, 0, 1)
    h = -pillow * shoulder ** 2 * tile
    h += glaze * (0.75 * periodic_noise(n, metres / 0.060, metres / 0.018, seed, 1.5) + 0.25 * periodic_noise(n, metres / 0.018, metres / 0.006, seed + 1, 1.0)) * tile
    g = periodic_noise(n, metres / 0.006, metres / 0.0016, seed + 2, 0.3)
    h = np.where(tile > 0.5, h, -0.0011 + 0.00006 * g)
    nrm = normal_from_height(h, metres)
    m = periodic_noise(n, 1, 40, seed + 3, 1.2)
    base = np.clip(0.955 + 0.012 * m, 0, 1) * tile + (1 - tile) * np.clip(0.90 + 0.05 * g + 0.04 * m, 0, 1)
    ao = 1 - 0.22 * (1 - tile) - 0.06 * shoulder ** 3 * tile
    smoothness = tile * np.clip(0.93 + 0.018 * periodic_noise(n, 3, 90, seed + 4, 1.0), 0, 0.985) + (1 - tile) * (0.28 + 0.04 * g)
    height = np.clip((h + 0.0013) / 0.0016, 0, 1)
    save(f"{name}_BaseColor.png", np.dstack([base] * 3))
    save(f"{name}_Normal.png", nrm * 0.5 + 0.5)
    save(f"{name}_Mask.png", np.dstack([ao, smoothness, 1 - tile, height]))

def grate():
    n, metres = 512, 0.15
    c = (np.arange(n) + 0.5) / n * metres
    u, v = np.meshgrid(c, c)                              # slots run across u, pitch along v
    pitch = metres / 9
    fv = v % pitch; dv = np.minimum(fv, pitch - fv); du = np.minimum(u, metres - u)
    slot = smooth(0.0022, 0.0030, dv) * smooth(0.012, 0.0135, du)
    shoulder = np.clip(1 - np.abs(dv - 0.0022) / 0.0015, 0, 1)
    h = -0.006 * slot
    save("T_Grate_BaseColor.png", np.dstack([0.93 * (1 - slot) + 0.05 * slot] * 3))
    save("T_Grate_Normal.png", normal_from_height(h * 0.35, metres) * 0.5 + 0.5)
    save("T_Grate_Mask.png", np.dstack([1 - 0.9 * slot, 0.55 * (1 - slot) + 0.1 * slot, slot, 1 - slot]))

def cc0(asset, name, tint_neutral):
    d = os.path.join(SRC, asset)
    col = np.asarray(Image.open(f"{d}/{asset}_2K-JPG_Color.jpg").convert("RGB"), np.float32) / 255
    nrm = np.asarray(Image.open(f"{d}/{asset}_2K-JPG_NormalGL.jpg").convert("RGB"), np.float32) / 255
    rough = np.asarray(Image.open(f"{d}/{asset}_2K-JPG_Roughness.jpg").convert("L"), np.float32) / 255
    print(asset, "mean sRGB", col.mean((0, 1)), "rough mean/min/max", rough.mean(), rough.min(), rough.max())
    save(f"{name}_BaseColor.png", col); save(f"{name}_Normal.png", nrm)
    one = np.ones_like(rough)
    save(f"{name}_Mask.png", np.dstack([one, 1 - rough, 0 * one, one]))   # Unity smoothness = 1 - roughness

os.makedirs(OUT, exist_ok=True)
with ThreadPoolExecutor(5) as ex:
    for f in [ex.submit(tiles, "T_Tile15", 2048, 8, 0.15, 0.0030, 0.0030, 11, 0.000022, 0.00055),
              ex.submit(tiles, "T_Mosaic5", 2048, 16, 0.05, 0.0026, 0.0022, 47, 0.000016, 0.00045),
              ex.submit(grate), ex.submit(cc0, "Concrete034", "T_Concrete", 0)]: f.result()
