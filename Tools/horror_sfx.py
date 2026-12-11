import os
import sys
import wave
import numpy as np

SR = 44100
OUT_SFX = sys.argv[1]
OUT_AMB = sys.argv[2]
os.makedirs(OUT_SFX, exist_ok=True)
os.makedirs(OUT_AMB, exist_ok=True)
rng = np.random.default_rng(1313)


def t_axis(sec):
    return np.arange(int(SR * sec)) / SR


def write(name, x, folder=OUT_SFX, peak=0.89, loop=False):
    x = np.asarray(x, dtype=np.float64)
    x = x - np.mean(x)
    m = np.max(np.abs(x)) + 1e-12
    x = x / m * peak
    if not loop:
        fade = min(len(x) // 4, int(0.012 * SR))
        x[:fade] *= np.linspace(0, 1, fade)
        x[-fade * 3:] *= np.linspace(1, 0, fade * 3)
    data = (np.clip(x, -1, 1) * 32767).astype('<i2')
    with wave.open(os.path.join(folder, name), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print('wrote', name, round(len(x) / SR, 2), 's')


def svf(x, f, q, mode='bp'):
    n = len(x)
    f = np.broadcast_to(np.asarray(f, dtype=np.float64), (n,))
    g = np.tan(np.pi * np.clip(f, 15.0, SR * 0.45) / SR)
    k = 1.0 / q
    a1 = 1.0 / (1.0 + g * (g + k))
    a2 = g * a1
    a3 = g * a2
    a1l, a2l, a3l, xl = a1.tolist(), a2.tolist(), a3.tolist(), x.tolist()
    out = [0.0] * n
    ic1 = ic2 = 0.0
    for i in range(n):
        v3 = xl[i] - ic2
        v1 = a1l[i] * ic1 + a2l[i] * v3
        v2 = ic2 + a2l[i] * ic1 + a3l[i] * v3
        ic1 = 2.0 * v1 - ic1
        ic2 = 2.0 * v2 - ic2
        if mode == 'bp':
            out[i] = v1
        elif mode == 'lp':
            out[i] = v2
        else:
            out[i] = xl[i] - k * v1 - v2
    return np.array(out)


def fft_eq(x, gain):
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X * gain(f), len(x))


def lowpass(x, fc, order=2):
    return fft_eq(x, lambda f: 1.0 / np.sqrt(1.0 + (f / fc) ** (2 * order)))


def highpass(x, fc, order=2):
    return fft_eq(x, lambda f: 1.0 / np.sqrt(1.0 + (fc / np.maximum(f, 1e-3)) ** (2 * order)))


def smooth_noise(n, rate, seed=None):
    r = np.random.default_rng(seed) if seed is not None else rng
    pts = int(n / SR * rate) + 3
    v = r.standard_normal(pts)
    xs = np.linspace(0, pts - 1, n)
    i = np.floor(xs).astype(int)
    fr = xs - i
    fr = fr * fr * (3 - 2 * fr)
    return v[i] * (1 - fr) + v[np.minimum(i + 1, pts - 1)] * fr


def env(n, attack, release, total=None):
    t = np.arange(n) / SR
    total = total or n / SR
    e = np.minimum(1.0, t / max(attack, 1e-4))
    e *= np.clip((total - t) / max(release, 1e-4), 0, 1)
    return e


def reverb(x, rt=1.8, mix=0.3, damp=3500.0, pre=0.012):
    n_ir = int(SR * rt * 1.2)
    t = np.arange(n_ir) / SR
    ir = rng.standard_normal(n_ir) * np.exp(-6.9 * t / rt)
    ir = lowpass(ir, damp, 1)
    ir[: int(pre * SR)] = 0
    for d, g in ((0.017, 0.5), (0.023, 0.4), (0.031, 0.35), (0.041, 0.3)):
        ir[int(d * SR)] += g * 3
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    y = np.fft.irfft(np.fft.rfft(np.concatenate([x, np.zeros(n_ir)])) * np.fft.rfft(np.concatenate([ir, np.zeros(len(x))])), len(x) + n_ir)
    wet = y[: len(x) + n_ir]
    dry = np.concatenate([x, np.zeros(n_ir)])
    wet *= np.max(np.abs(dry)) / (np.max(np.abs(wet)) + 1e-9)
    out = dry * (1 - mix) + wet * mix
    tail = np.max(np.abs(out[-int(0.05 * SR):]))
    cut = len(out)
    while cut > len(x) and np.max(np.abs(out[cut - 2000:cut])) < 1e-3 * np.max(np.abs(out)):
        cut -= 2000
    return out[:cut]


def glottal(n, f0, jitter=0.03, shimmer=0.2, doubling=0.0, width=0.35):
    f0 = np.broadcast_to(np.asarray(f0, dtype=np.float64), (n,))
    out = np.zeros(n)
    pos = 0.0
    k = 0
    while pos < n - 1:
        i = int(pos)
        period = SR / max(f0[i], 10.0) * (1 + rng.normal(0, jitter))
        amp = 1 + rng.normal(0, shimmer)
        if doubling > 0 and k % 2 == 1:
            amp *= 1 - doubling
        L = max(4, int(period * width))
        shape = np.sin(np.linspace(0, np.pi, L)) ** 2 * np.exp(-np.linspace(0, 3, L))
        end = min(n, i + L)
        out[i:end] += amp * shape[: end - i]
        pos += max(period, 8)
        k += 1
    return np.diff(out, prepend=0)


def formants(src, bands):
    y = np.zeros(len(src))
    for f, q, g in bands:
        y += svf(src, f, q) * g
    return y


def saw(freq, n, detune=0.0):
    freq = np.broadcast_to(np.asarray(freq, dtype=np.float64), (n,))
    ph = np.cumsum(freq * (1 + detune) / SR)
    return 2 * (ph - np.floor(ph)) - 1


def growl(sec, f0_base=58, vowel_from=(480, 950, 2400), vowel_to=(650, 1150, 2600), drive=3.0, seed=0):
    n = int(SR * sec)
    t = np.arange(n) / SR
    f0 = f0_base * (1 + 0.18 * smooth_noise(n, 3, seed) + 0.12 * np.sin(2 * np.pi * 0.6 * t))
    src = glottal(n, f0, jitter=0.06, shimmer=0.35, doubling=0.55)
    src += rng.standard_normal(n) * 0.25 * (0.6 + 0.4 * smooth_noise(n, 10, seed + 1))
    mix = np.clip(0.5 + 0.5 * np.sin(np.pi * (t / sec - 0.5)), 0, 1)
    bands = []
    for a, b, q, g in zip(vowel_from, vowel_to, (7, 9, 11), (1.0, 0.6, 0.35)):
        bands.append((a + (b - a) * mix, q, g))
    y = formants(src, bands)
    rattle = 1 + 0.45 * np.sin(2 * np.pi * (11 + 4 * smooth_noise(n, 2, seed + 2)) * t)
    y *= rattle
    y = np.tanh(drive * y / (np.max(np.abs(y)) + 1e-9))
    return lowpass(y, 4200)


def scream_voice(sec, f_from, f_to, seed=0):
    n = int(SR * sec)
    t = np.arange(n) / SR
    curve = f_from * (f_to / f_from) ** np.clip(t / (sec * 0.35), 0, 1)
    vib = 1 + 0.035 * np.sin(2 * np.pi * 6.3 * t) + 0.05 * smooth_noise(n, 14, seed)
    f0 = curve * vib
    a = saw(f0, n) + 0.6 * saw(f0, n, 0.011) + 0.4 * saw(f0 * 1.5, n, -0.007)
    y = formants(a, [(800, 6, 1.0), (1900, 8, 0.9), (3100, 9, 0.6), (4300, 10, 0.3)])
    fm = np.sin(2 * np.pi * np.cumsum(f0 * 3.1 + 3.0 * f0 * np.sin(2 * np.pi * np.cumsum(f0 * 0.47) / SR)) / SR)
    y = y / (np.max(np.abs(y)) + 1e-9) + 0.35 * fm
    y += 0.18 * highpass(rng.standard_normal(n), 2500) * (0.5 + 0.5 * smooth_noise(n, 20, seed + 3))
    return np.tanh(2.4 * y)


def thump(sec, f_start, f_end, decay):
    n = int(SR * sec)
    t = np.arange(n) / SR
    f = f_end + (f_start - f_end) * np.exp(-t / (decay * 0.6))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / decay)


def burst(sec, lo, hi, decay):
    n = int(SR * sec)
    t = np.arange(n) / SR
    x = rng.standard_normal(n)
    x = highpass(lowpass(x, hi), lo)
    return x * np.exp(-t / decay)


def place(dst, src, at, gain=1.0):
    i = int(at * SR)
    end = min(len(dst), i + len(src))
    if end > i:
        dst[i:end] += src[: end - i] * gain


def make_growl():
    y = growl(3.4, 52, seed=11)
    y += 0.5 * growl(3.4, 37, (380, 760, 2100), (520, 900, 2300), 4.0, seed=21)
    y *= env(len(y), 0.35, 0.9)
    write('monster_growl.wav', reverb(y, 1.3, 0.22))


def make_breath():
    sec = 5.6
    n = int(SR * sec)
    t = np.arange(n) / SR
    y = np.zeros(n)
    inh = int(2.2 * SR)
    noise = rng.standard_normal(inh)
    f = np.linspace(650, 1250, inh)
    a = svf(noise, f, 3.5) + 0.35 * svf(noise, 1850 + 120 * smooth_noise(inh, 4, 5), 28)
    a *= np.sin(np.linspace(0, np.pi, inh)) ** 1.5
    place(y, a * 0.8, 0.15)
    exh = int(2.6 * SR)
    te = np.arange(exh) / SR
    fry = glottal(exh, 34 + 8 * smooth_noise(exh, 2, 7), jitter=0.12, shimmer=0.5)
    src = fry * 1.6 + rng.standard_normal(exh) * 0.6
    b = formants(src, [(420, 4, 1.0), (980, 6, 0.5), (2300, 8, 0.25)])
    b *= np.sin(np.linspace(0, np.pi, exh)) ** 1.2
    b = np.tanh(2.5 * b / (np.max(np.abs(b)) + 1e-9))
    place(y, b, 2.75)
    for k in range(9):
        at = 2.9 + rng.uniform(0, 2.2)
        place(y, burst(0.03, 1800, 5200, 0.006), at, 0.25 * rng.uniform(0.4, 1))
    y *= np.minimum(1, np.minimum(t / 0.05, (sec - t) / 0.05))
    write('monster_breath.wav', y)


def make_scream():
    y = scream_voice(2.9, 420, 610, seed=3)
    y += 0.7 * scream_voice(2.9, 300, 455, seed=9)
    low = growl(2.9, 95, (600, 1100, 2500), (700, 1250, 2700), 3.5, seed=4)
    y = y / np.max(np.abs(y)) + 0.6 * low / np.max(np.abs(low))
    n = len(y)
    t = np.arange(n) / SR
    e = np.minimum(1, t / 0.06) * (1 - 0.25 * t / 2.9) * np.clip((2.9 - t) / 0.55, 0, 1)
    e *= 1 + 0.25 * smooth_noise(n, 18, 8)
    y *= e
    swell = rng.standard_normal(int(0.35 * SR))
    swell = svf(swell, np.linspace(300, 4000, len(swell)), 2) * np.linspace(0, 1, len(swell)) ** 3
    y = np.concatenate([swell * 0.5, y])
    write('monster_scream.wav', reverb(lowpass(y, 5200, 2), 2.2, 0.33))


def make_attack():
    n = int(1.5 * SR)
    y = np.zeros(n)
    swish = rng.standard_normal(int(0.16 * SR))
    swish = svf(swish, np.linspace(500, 3500, len(swish)), 1.5) * np.sin(np.linspace(0, np.pi, len(swish)))
    place(y, swish, 0.0, 0.7)
    shriek = scream_voice(0.9, 520, 900, seed=13)
    shriek *= env(len(shriek), 0.02, 0.45)
    place(y, shriek, 0.06, 0.9)
    place(y, thump(0.6, 95, 38, 0.16), 0.15, 1.4)
    place(y, burst(0.25, 60, 900, 0.05), 0.15, 0.9)
    place(y, burst(0.08, 1500, 6000, 0.015), 0.15, 0.5)
    write('monster_attack.wav', reverb(lowpass(y, 6000, 2), 0.9, 0.2))


def make_steps():
    for k in range(4):
        n = int(0.6 * SR)
        y = np.zeros(n)
        place(y, thump(0.4, 70 + k * 6, 42, 0.09), 0.0, 1.3)
        slap = burst(0.06, 250, 3200, 0.012)
        place(y, slap, 0.0, 0.9)
        squelch = rng.standard_normal(int(0.12 * SR))
        squelch = svf(squelch, 420 + 380 * smooth_noise(len(squelch), 40, k), 6) * np.exp(-np.arange(len(squelch)) / SR / 0.04)
        place(y, squelch, 0.012, 0.6)
        if k % 2 == 1:
            for c in range(rng.integers(3, 6)):
                click = burst(0.012, 1800, 7000, 0.0018)
                place(y, click, 0.02 + rng.uniform(0, 0.05), rng.uniform(0.3, 0.7))
        write(f'monster_step_{k + 1}.wav', reverb(y, 0.6, 0.15, 2500))


def make_heartbeat():
    n = int(1.1 * SR)
    y = np.zeros(n)
    place(y, thump(0.35, 62, 36, 0.085), 0.0, 1.0)
    place(y, burst(0.04, 30, 300, 0.01), 0.0, 0.5)
    place(y, thump(0.3, 70, 44, 0.06), 0.27, 0.65)
    place(y, burst(0.03, 30, 300, 0.008), 0.27, 0.3)
    y = np.tanh(1.8 * y)
    y = lowpass(y, 260)
    write('heartbeat_deep.wav', reverb(y, 0.5, 0.12, 900))


def make_creak():
    sec = 2.2
    n = int(SR * sec)
    t = np.arange(n) / SR
    rate = 55 + 70 * np.clip(smooth_noise(n, 2.5, 31), -1, 1) + 25 * np.sin(2 * np.pi * 0.7 * t)
    rate = np.clip(rate, 18, 200)
    imp = np.zeros(n)
    pos = 0.0
    while pos < n - 1:
        i = int(pos)
        imp[i] = rng.uniform(0.5, 1.0) * (1 if rng.random() > 0.08 else 2.2)
        pos += SR / rate[i] * (1 + rng.normal(0, 0.15))
    body = formants(imp, [(310, 18, 1.0), (740, 16, 0.8), (1480, 14, 0.6), (2650, 12, 0.35), (3900, 10, 0.2)])
    body *= env(n, 0.12, 0.35)
    body *= 0.6 + 0.4 * np.abs(smooth_noise(n, 3, 32))
    y = np.zeros(n + int(0.3 * SR))
    place(y, burst(0.05, 2000, 7000, 0.006), 0.0, 0.6)
    place(y, burst(0.08, 100, 1200, 0.02), 0.01, 0.4)
    place(y, body, 0.05, 1.0)
    write('door_creak.wav', reverb(lowpass(y, 4500, 2), 1.1, 0.2))


def whisper_phrase(sec, seed):
    r = np.random.default_rng(seed)
    n = int(SR * sec)
    y = np.zeros(n)
    pos = 0.05
    vowels = [(600, 1700), (400, 2200), (700, 1100), (350, 900), (500, 1500)]
    while pos < sec - 0.2:
        syl = r.uniform(0.09, 0.22)
        m = int(syl * SR)
        f1, f2 = vowels[r.integers(len(vowels))]
        src = r.standard_normal(m)
        v = svf(src, f1 * r.uniform(0.9, 1.1), 5) + 0.8 * svf(src, f2 * r.uniform(0.9, 1.1), 7) + 0.3 * svf(src, 2900, 6)
        v *= np.sin(np.linspace(0, np.pi, m)) ** 1.4
        place(y, v, pos, r.uniform(0.6, 1.0))
        if r.random() < 0.45:
            s = highpass(r.standard_normal(int(0.07 * SR)), r.choice([3800, 5200]))
            s *= np.sin(np.linspace(0, np.pi, len(s)))
            place(y, s, pos + (syl if r.random() < 0.5 else -0.05), 0.5)
        pos += syl + r.uniform(0.0, 0.06)
    return y


def make_whisper():
    sec = 2.6
    n = int(SR * sec)
    y = np.zeros(n)
    for k, (at, g) in enumerate(((0.0, 1.0), (0.35, 0.7), (0.8, 0.55))):
        ph = whisper_phrase(sec - at, 100 + k)
        place(y, ph, at, g)
    low = whisper_phrase(sec * 1.4, 207)
    low = np.interp(np.linspace(0, len(low) - 1, n), np.arange(len(low)), low)
    y += 0.4 * low
    y *= env(n, 0.08, 0.4)
    write('Whisper.wav', reverb(y, 1.9, 0.45, 5000), OUT_AMB)


def make_sting():
    sec = 4.2
    n = int(SR * sec)
    t = np.arange(n) / SR
    cluster = [116.5, 123.5, 174.6, 185.0, 233.1, 246.9, 349.2, 370.0, 493.9]
    swell = np.zeros(n)
    for i, f in enumerate(cluster):
        trem = 1 + 0.3 * np.sin(2 * np.pi * (8 + i * 0.7) * t + i)
        s = saw(f, n, 0.004 * (i % 3 - 1)) + saw(f, n, -0.006)
        swell += s * trem
    cutoff = 300 * (5000 / 300) ** np.clip(t / 1.75, 0, 1)
    swell = svf(swell, cutoff, 0.9, 'lp')
    swell *= np.clip(t / 1.75, 0, 1) ** 2.5 * (t < 1.8)
    hit = np.zeros(n)
    place(hit, thump(2.0, 60, 30, 0.6), 1.78, 2.0)
    place(hit, burst(1.2, 40, 2500, 0.25), 1.78, 0.9)
    metal = np.zeros(int(2.2 * SR))
    tm = np.arange(len(metal)) / SR
    for f, d, g in ((523, 1.6, 1.0), (1187, 1.1, 0.7), (1873, 0.8, 0.5), (2711, 0.6, 0.4), (3527, 0.4, 0.3)):
        metal += g * np.sin(2 * np.pi * f * tm * (1 - 0.01 * tm)) * np.exp(-tm / d)
    place(hit, metal, 1.78, 0.45)
    scrape = rng.standard_normal(int(1.6 * SR))
    scrape = svf(scrape, 1400 + 900 * smooth_noise(len(scrape), 6, 77), 9) * np.exp(-np.arange(len(scrape)) / SR / 0.6)
    place(hit, scrape, 1.8, 0.5)
    y = swell / (np.max(np.abs(swell)) + 1e-9) * 0.8 + hit / (np.max(np.abs(hit)) + 1e-9)
    write('Sting.wav', reverb(y, 3.0, 0.4), OUT_AMB)


def make_drone():
    sec = 18.0
    n = int(SR * sec)
    t = np.arange(n) / SR
    y = np.zeros(n)
    for f, g, lf in ((41.2, 1.0, 0.05), (43.65, 0.8, 0.07), (61.7, 0.5, 0.04), (87.3, 0.3, 0.09), (92.5, 0.25, 0.11)):
        y += g * np.sin(2 * np.pi * f * t + 0.3 * np.sin(2 * np.pi * 0.13 * t)) * (0.7 + 0.3 * np.sin(2 * np.pi * lf * t))
    wind = rng.standard_normal(n)
    wind = svf(wind, 260 + 140 * smooth_noise(n, 0.3, 41), 2.5) * (0.5 + 0.5 * smooth_noise(n, 0.2, 42))
    y += 0.6 * wind / (np.max(np.abs(wind)) + 1e-9)
    for at, f0 in ((3.0, 130), (10.5, 98)):
        m = int(4.5 * SR)
        g = rng.standard_normal(m)
        g = svf(g, f0 * (1 - 0.25 * np.linspace(0, 1, m)), 40)
        g *= np.sin(np.linspace(0, np.pi, m)) ** 2
        place(y, g / (np.max(np.abs(g)) + 1e-9), at, 0.5)
    wh = whisper_phrase(3.0, 555)
    place(y, wh / (np.max(np.abs(wh)) + 1e-9), 7.0, 0.12)
    y = reverb(y, 2.5, 0.35, 2000)[:n]
    fade = int(2.5 * SR)
    head = y[:fade].copy()
    w = np.linspace(0, 1, fade)
    y[-fade:] = y[-fade:] * (1 - w) + head * w
    y = y[fade:]
    write('BasementDrone.wav', y, OUT_AMB, 0.8, True)


def make_chase():
    beat = 0.6
    cycle = beat * 16
    sec = cycle * 2 + 1.0
    n = int(SR * sec)
    t = np.arange(n) / SR
    y = np.zeros(n)
    phase = (t % cycle) / cycle
    drone = saw(41.2, n, 0.003) + saw(43.65, n, -0.004) + 0.6 * saw(82.4, n, 0.002)
    u = t % (beat / 2)
    gate = 0.35 + 0.65 * np.minimum(1, u / 0.008) * (1 - u / (beat / 2)) ** 3
    cutoff = 180 + 520 * (0.5 - 0.5 * np.cos(2 * np.pi * phase)) * gate
    y += 0.9 * svf(drone, cutoff, 1.2, 'lp') * gate
    strings = np.zeros(n)
    for i, f in enumerate((622.3, 659.3, 698.5, 932.3, 987.8)):
        trem = 0.55 + 0.45 * np.sin(2 * np.pi * (11 + i * 0.9) * t + i * 1.7)
        strings += (saw(f, n, 0.003 * (i % 2)) + saw(f, n, -0.005)) * trem
    strings = svf(strings, 2400, 0.8, 'lp')
    swell = 0.35 + 0.65 * np.sin(np.pi * phase) ** 2
    y += 0.22 * strings / (np.max(np.abs(strings)) + 1e-9) * swell
    for k in range(32):
        at = k * beat
        place(y, thump(0.5, 95, 42, 0.12), at, 1.4)
        place(y, thump(0.4, 80, 38, 0.09), at + 0.19, 0.9)
        if k % 2 == 1:
            place(y, burst(0.25, 1800, 9000, 0.03), at + beat * 0.5, 0.25)
        if k % 4 == 3:
            place(y, burst(0.5, 300, 3000, 0.12), at + beat * 0.75, 0.3)
    for k in range(2):
        rise = np.zeros(int(beat * 4 * SR))
        tr = np.arange(len(rise)) / SR
        rs = rng.standard_normal(len(rise))
        rise = svf(rs, 400 + 3500 * (tr / tr[-1]) ** 2, 6) * (tr / tr[-1]) ** 2
        place(y, rise / (np.max(np.abs(rise)) + 1e-9), k * cycle + beat * 12, 0.35)
    y = reverb(y, 1.6, 0.25, 4000)
    start = int(cycle * SR)
    end = start + int(cycle * SR)
    xf = int(0.35 * SR)
    out = y[start:end].copy()
    w = np.linspace(0, 1, xf)
    out[:xf] = y[end:end + xf] * (1 - w) + y[start:start + xf] * w
    write('Chase.wav', out, OUT_AMB, 0.85, True)


OUT_VOICE = os.path.join(os.path.dirname(os.path.normpath(OUT_AMB)), 'Voices')

VOWELS = [(730, 1090, 2440), (570, 840, 2410), (300, 870, 2240), (530, 1840, 2480), (270, 2290, 3010), (440, 1300, 2500)]

VOICES = {
    'Sasha': dict(f0=122, fscale=1.0, breath=0.12, fry=0.05, glide=0.12, dur=(0.075, 0.14), seed=11),
    'Arkady': dict(f0=104, fscale=0.97, breath=0.3, fry=0.12, glide=0.1, dur=(0.09, 0.17), seed=12),
    'ArkadyTape': dict(f0=104, fscale=0.97, breath=0.3, fry=0.15, glide=0.1, dur=(0.09, 0.17), seed=13, post='tape'),
    'Regular': dict(f0=78, fscale=0.86, breath=0.5, fry=0.4, glide=0.08, dur=(0.11, 0.21), seed=14, post='beast'),
    'Vera': dict(f0=205, fscale=1.16, breath=0.18, fry=0.04, glide=0.16, dur=(0.07, 0.13), seed=15, post='phone'),
    'Machine': dict(f0=188, fscale=1.12, breath=0.02, fry=0.0, glide=0.0, dur=(0.08, 0.12), seed=16, post='phone', flat=True),
    'Supplier': dict(f0=74, fscale=0.92, breath=0.16, fry=0.22, glide=0.04, dur=(0.1, 0.18), seed=17, post='phone'),
}


def consonant(r):
    kind = r.integers(4)
    if kind == 0:
        b = highpass(r.standard_normal(int(r.uniform(0.008, 0.016) * SR)), r.choice([1800, 2600, 3400]))
        return b * np.exp(-np.linspace(0, 5, len(b))) * 0.9
    if kind == 1:
        m = int(r.uniform(0.035, 0.065) * SR)
        f = r.choice([2500, 4300, 5600])
        b = svf(r.standard_normal(m), f, 3) * np.sin(np.linspace(0, np.pi, m)) ** 0.7
        return b * 0.55
    if kind == 2:
        m = int(r.uniform(0.03, 0.05) * SR)
        t = np.arange(m) / SR
        b = np.sin(2 * np.pi * r.uniform(180, 260) * t) * np.sin(np.linspace(0, np.pi, m)) ** 0.5
        return lowpass(b, 900, 2) * 0.5
    return np.zeros(int(0.012 * SR))


def syllable(r, v):
    dur = r.uniform(*v['dur'])
    n = int(dur * SR)
    if v.get('flat'):
        f0 = np.full(n, v['f0'] * r.choice([1.0, 1.0, 0.94, 1.06]))
        src = glottal(n, f0, jitter=0.0, shimmer=0.0)
    else:
        start = v['f0'] * (1 + r.uniform(-v['glide'], v['glide']))
        f0 = start * np.linspace(1, r.uniform(0.86, 1.08), n) * (1 + 0.012 * np.sin(2 * np.pi * 5.3 * np.arange(n) / SR))
        src = glottal(n, f0, jitter=0.015 + v['fry'] * 0.05, shimmer=0.1 + v['fry'] * 0.35, doubling=v['fry'])
    src = src / (np.max(np.abs(src)) + 1e-9)
    src += v['breath'] * 0.35 * r.standard_normal(n)
    a = VOWELS[r.integers(len(VOWELS))]
    b = VOWELS[r.integers(len(VOWELS))]
    w = np.linspace(0, 1, n) ** 1.5 * 0.35
    bands = []
    for k, (q, g) in enumerate(((6, 1.0), (9, 0.55), (11, 0.25))):
        f = (a[k] * (1 - w) + b[k] * w) * v['fscale']
        bands.append((f, q, g))
    y = formants(src, bands)
    y *= env(n, 0.014, min(0.05, dur * 0.45))
    if r.random() < 0.72:
        c = consonant(r)
        y = np.concatenate([c * np.max(np.abs(y)) / (np.max(np.abs(c)) + 1e-9) * 0.7, y])
    return np.concatenate([y, np.zeros(int(0.03 * SR))])


def voice_post(x, kind, r):
    if kind == 'phone':
        x = lowpass(highpass(x, 330, 4), 3300, 4)
        x = np.tanh(x / (np.max(np.abs(x)) + 1e-9) * 1.8)
        x += 0.012 * highpass(r.standard_normal(len(x)), 2000)
    elif kind == 'tape':
        n = len(x)
        wow = np.cumsum(1 + 0.006 * np.sin(2 * np.pi * 0.9 * np.arange(n) / SR) + 0.003 * np.sin(2 * np.pi * 7.1 * np.arange(n) / SR))
        x = np.interp(np.clip(wow, 0, n - 1), np.arange(n), x)
        x = lowpass(highpass(x, 160, 2), 4200, 4)
        x = np.tanh(x / (np.max(np.abs(x)) + 1e-9) * 1.5)
        x += 0.03 * lowpass(r.standard_normal(n), 7000, 1)
    elif kind == 'beast':
        n = len(x)
        sub = lowpass(x * np.sin(2 * np.pi * 39 * np.arange(n) / SR), 700, 2)
        x = x + 0.55 * sub
        x = np.tanh(x / (np.max(np.abs(x)) + 1e-9) * 2.2)
        x = reverb(x, 0.6, 0.18, 2600)
    return x


def make_voices():
    os.makedirs(OUT_VOICE, exist_ok=True)
    for name, v in VOICES.items():
        r = np.random.default_rng(v['seed'])
        for i in range(10):
            y = voice_post(syllable(r, v), v.get('post'), r)
            write(f'{name}_{i}.wav', y, OUT_VOICE, 0.8)


for fn in (make_growl, make_breath, make_scream, make_attack, make_steps, make_heartbeat, make_creak, make_whisper, make_sting, make_drone, make_chase, make_voices):
    fn()
