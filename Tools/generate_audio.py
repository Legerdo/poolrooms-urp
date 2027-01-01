"""Every sound of the game, synthesised from noise, damped sinusoids and bubble models. Deterministic, no samples.
usage: python -I Tools/generate_audio.py <project root>"""
import sys, os
import numpy as np, soundfile as sf
SR = 48000; OUT = os.path.join(os.path.abspath(sys.argv[1]), "Assets/Pools/Art/Audio"); os.makedirs(OUT, exist_ok=True)

def noise(n, r, lo, hi, tilt=0.0):
    """periodic (seamless) noise with a soft band edge; tilt in dB per octave"""
    f = np.fft.rfftfreq(n, 1 / SR); x = np.maximum(f, 1.0)
    a = 1 / np.sqrt(1 + (lo / x) ** 6) / np.sqrt(1 + (x / hi) ** 6) * (x / 1000) ** (tilt / 6.02); a[0] = 0
    s = np.fft.irfft(a * np.exp(2j * np.pi * r.random(len(f))), n); return s / (np.std(s) + 1e-12)

def env(n, attack, decay, power=1.0):
    t = np.arange(n) / SR; return np.clip(t / max(attack, 1e-5), 0, 1) ** 1.0 * np.exp(-np.maximum(t - attack, 0) / decay) ** power

def bubble(f, amp, rise, decay):
    """Minnaert bubble: decaying sine whose pitch rises while it nears the surface"""
    n = int(SR * decay * 7); t = np.arange(n) / SR; ph = 2 * np.pi * f * (t + 0.5 * rise * t * t); return amp * np.sin(ph) * np.exp(-t / decay) * np.clip(t / 0.0006, 0, 1)

def add(dst, src, at, wrap=False):
    i = int(at * SR); m = len(dst)
    if wrap: idx = (i + np.arange(len(src))) % m; np.add.at(dst, idx, src)
    elif i < m: k = min(len(src), m - i); dst[i:i + k] += src[:k]

def bubbles(dst, r, count, t0, t1, fmin, fmax, amp, wrap=False, shape=1.6):
    for _ in range(count):
        f = fmin * (fmax / fmin) ** (r.random() ** shape); t = t0 + (t1 - t0) * r.random()
        add(dst, bubble(f, amp * (fmin / f) ** 0.55 * r.uniform(0.3, 1), r.uniform(1, 9), r.uniform(4, 13) / f), t, wrap)

def save(name, x, peak_db, fade=0.004):
    x = np.asarray(x, np.float64)
    if fade: k = int(SR * fade); w = np.linspace(0, 1, k); x = x.copy(); x[:k // 8] *= np.linspace(0, 1, k // 8); x[-k:] *= w[::-1] if x.ndim == 1 else w[::-1, None]
    x = x / np.max(np.abs(x)) * 10 ** (peak_db / 20); sf.write(os.path.join(OUT, name + ".wav"), x, SR, subtype="PCM_16"); print(f"{name:22s} {len(x)/SR:5.2f}s rms {20*np.log10(np.sqrt(np.mean(x**2))+1e-9):6.1f} dB")

def step_dry(r, wet=0.0):
    n = int(SR * (0.24 + 0.16 * wet)); x = np.zeros(n); t = np.arange(n) / SR
    for at, g in ((0.0, 1.0), (r.uniform(0.055, 0.085), 0.55)):                      # heel, then ball of the foot
        m = n - int(at * SR); tt = t[:m]; f0 = r.uniform(85, 120)
        hit = 0.9 * np.sin(2 * np.pi * f0 * tt * (1 - 0.8 * tt)) * np.exp(-tt / 0.022) + 0.16 * noise(m, r, 500, 2600, -3) * env(m, 0.0008, 0.011) + 0.05 * noise(m, r, 2500, 7000) * env(m, 0.0004, 0.004)
        add(x, hit * g, at)
    if wet: x += wet * 0.10 * noise(n, r, 1400, 7500, -3) * env(n, 0.012, 0.045); bubbles(x, r, 14, 0.01, 0.16, 1100, 5200, 0.10 * wet)
    return x

def splash(r, dur, size):
    n = int(SR * dur); x = np.zeros(n)
    x += 0.30 * noise(n, r, 350 / size, 4200, -3) * env(n, 0.010 * size, 0.055 * size); x += 0.12 * noise(n, r, 2200, 9000, -4) * env(n, 0.02, 0.10 * size)
    x += 0.35 * noise(n, r, 60, 260 / size ** 0.5, -3) * env(n, 0.008, 0.06 * size)
    bubbles(x, r, int(55 * size), 0.005, dur * 0.55, 420 / size ** 0.4, 3800, 0.16); bubbles(x, r, int(18 * size), dur * 0.25, dur * 0.85, 900, 4200, 0.05); return x

def wade(r, dur=0.95):
    n = int(SR * dur); t = np.arange(n) / SR; swell = np.exp(-((t - 0.20) / 0.14) ** 2) + 0.45 * np.exp(-((t - 0.52) / 0.16) ** 2)
    x = 0.28 * noise(n, r, 130, 1100, -4) * swell + 0.07 * noise(n, r, 900, 4200, -4) * swell; bubbles(x, r, 46, 0.06, 0.7, 260, 2300, 0.13); return x

def under(r, dur=1.25):
    n = int(SR * dur); t = np.arange(n) / SR; e = np.exp(-((t - 0.34) / 0.22) ** 2); x = 0.5 * noise(n, r, 45, 330, -5) * e; bubbles(x, r, 22, 0.15, 0.95, 190, 950, 0.10); return x

R = lambda k: np.random.default_rng(9000 + k)
for i in range(6): save(f"step_dry_{i}", step_dry(R(i)), -9)
for i in range(6): save(f"step_wet_{i}", step_dry(R(20 + i), 1.0), -8)
for i in range(6): save(f"step_water_{i}", splash(R(40 + i), 0.55, 0.8), -9, 0.05)
for i in range(6): save(f"wade_{i}", wade(R(60 + i)), -10, 0.08)
for i in range(5): save(f"stroke_{i}", under(R(80 + i)), -12, 0.1)
save("enter_small", splash(R(100), 0.9, 1.3), -7, 0.1); save("enter_big", splash(R(101), 2.0, 3.2), -3, 0.2)
x = np.zeros(int(SR * 1.3)); bubbles(x, R(102), 60, 0.0, 0.9, 800, 4200, 0.2, shape=1.0); x += 0.12 * noise(len(x), R(103), 900, 5000, -4) * env(len(x), 0.05, 0.22); save("exit", x, -12, 0.1)
r = R(104); n = int(SR * 1.9); x = 0.55 * noise(n, r, 40, 420, -5) * env(n, 0.05, 0.38) + 0.10 * noise(n, r, 500, 2400, -5) * env(n, 0.01, 0.09); bubbles(x, r, 95, 0.02, 1.25, 180, 1500, 0.17); save("submerge", x, -6, 0.2)
x = splash(R(105), 1.5, 1.5); bubbles(x, R(106), 40, 0.25, 1.2, 1100, 4800, 0.07); save("surface", x, -7, 0.15)
for i in range(6):
    r = R(120 + i); n = int(SR * 0.45); x = np.zeros(n); f = r.uniform(900, 1900); add(x, 0.25 * noise(300, r, 2000, 9000) * env(300, 0.0002, 0.0012), 0); add(x, bubble(f, 1.0, r.uniform(5, 14), 0.017), r.uniform(0.010, 0.022)); add(x, bubble(f * r.uniform(1.25, 1.6), 0.35, 8, 0.010), r.uniform(0.045, 0.085)); save(f"drip_{i}", x, -9, 0.02)

# ---- seamless loops
n = SR * 8; t = np.arange(n) / SR; r = R(200)
hum = sum(a * np.sin(2 * np.pi * 100 * k * t + r.uniform(0, 6.28)) for k, a in ((1, 1.0), (2, 0.42), (3, 0.30), (4, 0.12), (5, 0.17), (7, 0.10), (9, 0.06), (11, 0.045), (14, 0.03), (19, 0.018)))
hum *= 1 + 0.05 * np.sin(2 * np.pi * 0.375 * t) + 0.03 * np.sin(2 * np.pi * 1.25 * t + 1); hum += 0.05 * noise(n, r, 2500, 9000); save("loop_hum", hum, -14, 0)
def air(seed, lo, hi, tilt, rumble, secs=14):
    n = SR * secs; t = np.arange(n) / SR; ch = []
    for c in range(2):
        r = R(seed + c); x = noise(n, r, lo, hi, tilt) + rumble * noise(n, r, 22, 70, -3); x *= 1 + 0.12 * np.sin(2 * np.pi * t / secs * 2 + c * 1.3) + 0.07 * np.sin(2 * np.pi * t / secs * 5 + c); ch.append(x)
    return np.stack(ch, 1)
save("loop_air_hall", air(210, 60, 900, -5, 0.9), -16, 0); save("loop_air_corridor", air(220, 120, 1700, -4, 0.35), -18, 0); save("loop_air_tank", air(230, 40, 420, -6, 1.3), -16, 0)
n = SR * 16; ch = []
for c in range(2):
    r = R(240 + c); x = np.zeros(n)
    for _ in range(26):
        d = int(SR * r.uniform(0.5, 1.3)); e = np.hanning(d) ** 2; add(x, 0.20 * noise(d, r, 180, 1300, -5) * e * r.uniform(0.3, 1), r.uniform(0, 16), True)
    bubbles(x, r, 210, 0, 16, 420, 2600, 0.14, True); ch.append(x)
save("loop_lapping", np.stack(ch, 1), -14, 0)
n = SR * 16; t = np.arange(n) / SR; ch = []
for c in range(2):
    r = R(250 + c); x = noise(n, r, 24, 170, -5) * (1 + 0.25 * np.sin(2 * np.pi * t / 16 * 3 + c)) + 0.16 * noise(n, r, 150, 700, -7) + 0.20 * np.sin(2 * np.pi * 49.5 * t + c * 0.7) + 0.07 * np.sin(2 * np.pi * 148.5 * t); bubbles(x, r, 34, 0, 16, 210, 900, 0.5, True); ch.append(x)
save("loop_underwater", np.stack(ch, 1), -12, 0)
r = R(260); n = SR * 10; x = 0.05 * noise(n, r, 300, 2200, -4); bubbles(x, r, 1500, 0, 10, 260, 2600, 0.16, True, 1.2); save("loop_drain", x, -12, 0)
