#!/usr/bin/env python3
"""
Arcane Towers - procedural audio generator.

Synthesises every sound effect and music loop of the game from scratch with
pure-Python DSP (standard library only) plus ffmpeg for Vorbis encoding and
loudness measurement. No samples, no downloads: everything is oscillators,
envelopes, filtered noise, FM bells, feedback delays and a Schroeder reverb.

Usage:
    python3 Tools/generate_audio.py                 # build everything
    python3 Tools/generate_audio.py --only sfx_click music_menu
    python3 Tools/generate_audio.py --only sfx      # all sound effects
    python3 Tools/generate_audio.py --only music    # all three music loops
    python3 Tools/generate_audio.py --list

Output goes to Assets/Audio/ (relative to the project root, the parent of Tools/).

Design notes
  * SFX: mono, 44.1 kHz, 16-bit WAV, peak -3 dBFS, short fades, silent tails trimmed.
  * Music: stereo Vorbis OGG rendered at 32 kHz (keeps pure-Python rendering fast).
    Compose in whole bars; every note, delay and reverb tail WRAPS around the loop
    end (notes are mixed circularly, delay/reverb run on a doubled buffer and the
    second pass is kept), so the last sample flows into the first.
  * Music is scaled to about -14 LUFS (menu a bit quieter) and soft-clipped (tanh).
"""
import argparse
import array
import math
import os
import random
import re
import shutil
import subprocess
import sys
import tempfile
import time
import wave
from math import sin, cos, pi, exp, tanh, sqrt

FFMPEG = "/opt/homebrew/bin/ffmpeg"
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Audio")
SR = 44100      # sfx sample rate
MSR = 32000     # music sample rate
VERBOSE = False


# ----------------------------------------------------------------------------
# basic helpers
# ----------------------------------------------------------------------------
def R(seed):
    return random.Random(seed)


def nsamp(sec, sr=SR):
    return int(round(sec * sr))


def pitch(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def noise(n, rng):
    r = rng.random
    return [r() * 2.0 - 1.0 for _ in range(n)]


def mul(a, b):
    return [x * y for x, y in zip(a, b)]


def scale(a, g):
    return [x * g for x in a]


def add_into(dst, src, start=0, gain=1.0, wrap=False):
    """dst[start:start+len(src)] += gain*src. With wrap=True the part that runs past
    the end of dst re-enters at index 0 (used for seamless loops)."""
    n = len(src)
    N = len(dst)
    if n == 0:
        return
    if wrap:
        start %= N
        if start + n > N:
            k = N - start
            add_into(dst, src[:k], start, gain)
            add_into(dst, src[k:], 0, gain, True)
            return
    end = min(start + n, N)
    if end <= start:
        return
    if gain == 1.0:
        dst[start:end] = [a + b for a, b in zip(dst[start:end], src)]
    else:
        dst[start:end] = [a + b * gain for a, b in zip(dst[start:end], src)]


def layers(parts, n=None):
    """parts: list of (buf, gain, offset_samples)."""
    if n is None:
        n = max(o + len(b) for b, g, o in parts)
    out = [0.0] * n
    for b, g, o in parts:
        add_into(out, b, o, g)
    return out


def fades(x, fi, fo, sr):
    n = len(x)
    a = min(n // 2, max(1, int(fi * sr)))
    b = min(n // 2, max(1, int(fo * sr)))
    y = list(x)
    for i in range(a):
        y[i] *= 0.5 - 0.5 * cos(pi * i / a)
    for i in range(b):
        y[n - 1 - i] *= 0.5 - 0.5 * cos(pi * i / b)
    return y


def exp_env(n, tau, sr, atk=0.001):
    na = max(1, int(atk * sr))
    return [min(1.0, i / na) * exp(-i / (tau * sr)) for i in range(n)]


_env_cache = {}


def adsr(n, a, d, s, r, sr):
    """Cached ADSR envelope of exactly n samples (release is included in n)."""
    key = (n, a, d, s, r, sr)
    e = _env_cache.get(key)
    if e is not None:
        return e
    na, nd, nr = max(1, int(a * sr)), int(d * sr), int(r * sr)
    tot = na + nd + nr
    if tot > n:
        f = n / tot
        na, nd, nr = max(1, int(na * f)), int(nd * f), int(nr * f)
    ns = max(0, n - na - nd - nr)
    e = [i / na for i in range(na)]
    if nd:
        e += [s + (1 - s) * exp(-4.6 * i / nd) for i in range(nd)]
    e += [s] * ns
    if nr:
        e += [s * (1 - i / nr) ** 2 for i in range(nr)]
    e = (e + [0.0] * n)[:n]
    _env_cache[key] = e
    return e


# ----------------------------------------------------------------------------
# oscillators (wavetables)
# ----------------------------------------------------------------------------
TS = 4096
TM = TS - 1


def make_table(harm):
    t = [sum(a * sin(2 * pi * k * i / TS) for k, a in harm) for i in range(TS)]
    m = max(abs(v) for v in t)
    return [v / m for v in t]


SINE = make_table([(1, 1.0)])
SAW = make_table([(k, 1.0 / k) for k in range(1, 9)])          # soft, band-limited saw
SAWB = make_table([(k, 1.0 / k) for k in range(1, 5)])         # mellow saw
SQR = make_table([(k, 1.0 / k) for k in range(1, 10, 2)])      # soft square
TRI = make_table([(k, (-1) ** ((k - 1) // 2) / (k * k)) for k in range(1, 12, 2)])


def osc(tbl, f, n, sr, ph=0.0):
    inc = f * TS / sr
    return [tbl[int(ph + i * inc) & TM] for i in range(n)]


def osc_f(tbl, freqs, sr, ph=0.0):
    out = []
    ap = out.append
    k = TS / sr
    for f in freqs:
        ph += f * k
        ap(tbl[int(ph) & TM])
    return out


def osc_vib(tbl, f, n, sr, det=1.0, rate=5.3, depth=0.004, delay=0.25, ph=0.0):
    """Oscillator with delayed vibrato."""
    nd = max(1, int(delay * sr))
    k = TS / sr
    w = 2 * pi * rate / sr
    out = []
    ap = out.append
    for i in range(n):
        v = 1.0 + depth * sin(w * i) * (i / nd if i < nd else 1.0)
        ph += f * det * v * k
        ap(tbl[int(ph) & TM])
    return out


def fm_bell(f, n, sr, ratio=3.5, idx=2.0, tau_a=0.25, tau_i=0.12):
    w = 2 * pi * f / sr
    wr = w * ratio
    ka = 1.0 / (tau_a * sr)
    ki = 1.0 / (tau_i * sr)
    return [exp(-i * ka) * sin(w * i + idx * exp(-i * ki) * sin(wr * i)) for i in range(n)]


# ----------------------------------------------------------------------------
# filters / effects
# ----------------------------------------------------------------------------
def lp1(x, fc, sr, circ=False):
    a = 1.0 - exp(-2 * pi * fc / sr)
    y = 0.0
    if circ:
        warm = min(len(x), int(8.0 / a) + 1)
        for v in x[-warm:]:
            y += a * (v - y)
    out = []
    ap = out.append
    for v in x:
        y += a * (v - y)
        ap(y)
    return out


def hp1(x, fc, sr, circ=False):
    return [a - b for a, b in zip(x, lp1(x, fc, sr, circ))]


def lp_var(x, fcs, sr):
    y = 0.0
    out = []
    ap = out.append
    k = 2 * pi / sr
    for v, fc in zip(x, fcs):
        a = 1.0 - exp(-k * fc)
        y += a * (v - y)
        ap(y)
    return out


def svf(x, fcs, q, sr, mode="bp"):
    """Chamberlin state-variable filter with per-sample cutoff (keep fc < sr/6.5)."""
    ic = 1.0 / q
    low = band = 0.0
    out = []
    ap = out.append
    kk = pi / sr
    isbp = mode == "bp"
    for v, fc in zip(x, fcs):
        f = 2.0 * sin(kk * fc)
        low += f * band
        high = v - low - ic * band
        band += f * high
        ap(band if isbp else low)
    return out


def biquad(x, kind, fc, q, sr, circ=False):
    w = 2 * pi * fc / sr
    c, s = cos(w), sin(w)
    al = s / (2 * q)
    if kind == "lp":
        b0, b1, b2 = (1 - c) / 2, 1 - c, (1 - c) / 2
    elif kind == "hp":
        b0, b1, b2 = (1 + c) / 2, -(1 + c), (1 + c) / 2
    else:
        b0, b1, b2 = al, 0.0, -al
    a0, a1, a2 = 1 + al, -2 * c, 1 - al
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    x1 = x2 = y1 = y2 = 0.0
    if circ:
        for v in x[-min(len(x), int(10 * sr / fc) + 50):]:
            y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
            x2, x1, y2, y1 = x1, v, y1, y
    out = []
    ap = out.append
    for v in x:
        y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, y
        ap(y)
    return out


def comb(x, D, g):
    """y[n] = x[n] + g*y[n-D], computed block-wise (fast in pure Python)."""
    n = len(x)
    y = list(x)
    for s in range(D, n, D):
        e = min(s + D, n)
        y[s:e] = [a + g * b for a, b in zip(x[s:e], y[s - D:e - D])]
    return y


def allpass(x, D, g):
    n = len(x)
    y = [0.0] * n
    for s in range(0, n, D):
        e = min(s + D, n)
        xb = x[s:e]
        if s == 0:
            y[s:e] = [-g * a for a in xb]
        else:
            y[s:e] = [-g * a + b + g * c for a, b, c in zip(xb, x[s - D:e - D], y[s - D:e - D])]
    return y


def echo(x, d, fb, mix, tail=0):
    """One-shot feedback delay for SFX (output is extended by `tail` samples)."""
    x = list(x) + [0.0] * tail
    y = comb(x, d, fb)
    out = list(x)
    out[d:] = [a + mix * b for a, b in zip(x[d:], y)]
    return out


def echo_loop(x, d, fb):
    """Wet-only feedback delay that wraps around the loop."""
    n = len(x)
    y = comb(x + x, d, fb)
    return y[n - d:2 * n - d]


def reverb_loop(x, sr, rt60):
    """Stereo Schroeder reverb (6 combs + 2 allpass per channel), wet only, wrapping
    around the loop. Output RMS is normalised to the input RMS."""
    n = len(x)
    src = x + x
    outs = []
    for ch in (0, 1):
        acc = None
        for dms in (29.7, 37.1, 41.1, 43.7, 50.3, 56.9):
            D = int(dms * sr / 1000) + ch * 17
            g = 10 ** (-3.0 * D / (rt60 * sr))
            y = comb(src, D, g)
            acc = y if acc is None else [a + b for a, b in zip(acc, y)]
        for D, g in ((int(0.0051 * sr) + ch * 5, 0.5), (int(0.0017 * sr) + ch * 3, 0.5)):
            acc = allpass(acc, D, g)
        w = acc[n:]
        w = lp1(w, 5500, sr, circ=True)
        w = hp1(w, 180, sr, circ=True)
        outs.append(w)
    rd = sqrt(sum(v * v for v in x) / n) or 1.0
    rw = sqrt(sum(v * v for v in outs[0]) / n) or 1.0
    k = rd / rw
    return [scale(o, k) for o in outs]


# ----------------------------------------------------------------------------
# file output
# ----------------------------------------------------------------------------
def to_int16(x):
    a = array.array("h", [max(-32768, min(32767, int(round(v * 32767.0)))) for v in x])
    if sys.byteorder == "big":
        a.byteswap()
    return a


def write_wav(path, chans, sr):
    n = len(chans[0])
    if len(chans) == 1:
        data = to_int16(chans[0])
    else:
        inter = [0.0] * (n * 2)
        inter[0::2] = chans[0]
        inter[1::2] = chans[1]
        data = to_int16(inter)
    with wave.open(path, "wb") as w:
        w.setnchannels(len(chans))
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(data.tobytes())


def finalize_sfx(x, peak_db=-3.0, fi=0.0015, fo=0.012, sr=SR):
    pk = max(abs(v) for v in x)
    thr = pk * 0.004
    last = len(x) - 1
    while last > 0 and abs(x[last]) < thr:
        last -= 1
    x = x[:min(len(x), last + 1 + int(0.004 * sr))]
    x = fades(x, fi, fo, sr)
    pk = max(abs(v) for v in x)
    g = 10 ** (peak_db / 20.0) / pk
    return [v * g for v in x]


# ============================================================================
# SOUND EFFECTS
# ============================================================================
S = SR


def note_buf(notes, spb, voice, total, sr=SR, g=1.0):
    buf = [0.0] * total
    for b, m, d in notes:
        add_into(buf, voice(pitch(m), int(d * spb * sr), sr), int(b * spb * sr), g)
    return buf


def v_brass(f, n, sr):
    N = n + int(0.18 * sr)
    o = [a + b + 0.5 * c for a, b, c in zip(osc(SAW, f * 0.997, N, sr), osc(SAW, f * 1.003, N, sr),
                                           osc(SQR, f * 0.5, N, sr))]
    y = mul(o, adsr(N, 0.035, 0.12, 0.8, 0.18, sr))
    return lp1(lp1(y, 2600, sr), 3800, sr)


def v_soft(f, n, sr):
    N = n + int(0.25 * sr)
    o = [a + 0.5 * b + 0.35 * c for a, b, c in zip(osc_vib(TRI, f, N, sr, delay=0.3, depth=0.003),
                                                   osc_vib(SAWB, f * 1.002, N, sr, delay=0.3, depth=0.003),
                                                   osc(SINE, f, N, sr))]
    return lp1(mul(o, adsr(N, 0.08, 0.15, 0.75, 0.25, sr)), 1700, sr)


def v_pad(f, n, sr):
    N = n + int(0.3 * sr)
    o = [a + b + c for a, b, c in zip(osc(SAWB, f * 0.997, N, sr), osc(SAWB, f * 1.003, N, sr, TS * 0.4),
                                      osc(SAWB, f, N, sr, TS * 0.7))]
    return lp1(mul(o, adsr(N, 0.12, 0.2, 0.8, 0.3, sr)), 1400, sr)


def v_bellsoft(f, n, sr):
    return fm_bell(f, n + int(0.3 * sr), sr, ratio=2.0, idx=1.4, tau_a=0.5, tau_i=0.2)


def tim(sr, f0=100, f1=55, tau=0.25, dur=0.6, seed=3, thump=0.5):
    rng = R(seed)
    n = int(dur * sr)
    fr = [f1 + (f0 - f1) * exp(-i / (0.05 * sr)) for i in range(n)]
    b = osc_f(SINE, fr, sr)
    e = exp_env(n, tau, sr, 0.002)
    th = lp1(noise(n, rng), 300, sr)
    th = [v * exp(-i / (0.02 * sr)) for i, v in enumerate(th)]
    return [x * y + thump * z * 2 for x, y, z in zip(b, e, th)]


def sfx_click():
    rng = R(1)
    n = nsamp(0.08)
    a = osc_f(SINE, [1400 - 500 * min(1.0, i / (0.02 * S)) for i in range(n)], S)
    a = [v * exp(-i / (0.014 * S)) for i, v in enumerate(a)]
    nb = hp1([(rng.random() * 2 - 1) * exp(-i / (0.0018 * S)) for i in range(n)], 2500, S)
    low = [sin(2 * pi * 620 * i / S) * exp(-i / (0.02 * S)) for i in range(n)]
    return [0.8 * x + 0.5 * y + 0.35 * z for x, y, z in zip(a, nb, low)]


def sfx_error():
    n = nsamp(0.25)

    def buzz(f0, dur):
        m = nsamp(dur)
        o = osc_f(SAW, [f0 * (1 - 0.06 * i / m) for i in range(m)], S)
        sub = osc_f(SINE, [f0 * 0.5 * (1 - 0.06 * i / m) for i in range(m)], S)
        o = [a + 0.8 * b for a, b in zip(o, sub)]
        return mul(o, adsr(m, 0.008, 0.02, 0.85, 0.03, S))

    y = layers([(buzz(150, 0.115), 1.0, 0), (buzz(118, 0.12), 0.9, nsamp(0.13))], n)
    return lp1(lp1(y, 900, S), 1200, S)


def sfx_card_play():
    rng = R(3)
    n = nsamp(0.42)
    fcs = [450 * (5200 / 450) ** (i / n) for i in range(n)]
    w = svf(noise(n, rng), fcs, 1.6, S)
    pk = max(abs(v) for v in w)
    env = [sin(pi * (i / n) ** 0.7) ** 1.3 for i in range(n)]
    w = [v / pk * e for v, e in zip(w, env)]
    parts = [(w, 0.8, 0)]
    for k, f in enumerate((1175, 1568, 1760, 2349, 3136)):
        m = nsamp(0.26)
        parts.append((fm_bell(f, m, S, 3.0, 1.2, 0.08, 0.05), 0.38 - k * 0.03, nsamp(0.09 + 0.045 * k)))
    return layers(parts, n)


def sfx_spawn():
    rng = R(4)
    n = nsamp(0.55)
    pop = osc_f(SINE, [180 * 3.6 ** min(1.0, i / (0.05 * S)) for i in range(n)], S)
    pop = [v * exp(-i / (0.05 * S)) * min(1, i / 40) for i, v in enumerate(pop)]
    puff = lp1(noise(n, rng), 1800, S)
    puff = [v * exp(-i / (0.03 * S)) for i, v in enumerate(puff)]
    parts = [(pop, 1.0, 0), (puff, 1.4, 0)]
    for k, f in enumerate((1568, 1976, 2349, 2637, 3136)):
        parts.append((fm_bell(f, nsamp(0.28), S, 3.5, 1.5, 0.1, 0.06), 0.38 - k * 0.04, nsamp(0.06 + 0.05 * k)))
    return layers(parts, n)


def sfx_melee_hit():
    rng = R(5)
    n = nsamp(0.22)
    thud = osc_f(SINE, [50 + 120 * exp(-i / (0.03 * S)) for i in range(n)], S)
    thud = [v * exp(-i / (0.05 * S)) for i, v in enumerate(thud)]
    nz = lp1(noise(n, rng), 1800, S)
    nz = [v * exp(-i / (0.012 * S)) for i, v in enumerate(nz)]
    tick = [sum(sin(2 * pi * f * i / S) * a for f, a in ((2400, 1.0), (3330, 0.8), (4710, 0.6)))
            * exp(-i / (0.02 * S)) for i in range(n)]
    return layers([(thud, 1.0, 0), (nz, 2.0, 0), (tick, 0.16, 0)], n)


def grains(n, rng, t0, t1, count, fc_lo, fc_hi, tau=0.003):
    """Розсип дрібних тріщин/камінців: короткі сплески шуму між t0 і t1 (с), густіші на початку."""
    out = [0.0] * n
    for _ in range(count):
        t = t0 + (t1 - t0) * rng.random() ** 1.8
        st = int(t * S)
        m = nsamp(tau * 6)
        g = noise(m, rng)
        g = hp1(lp1(g, rng.uniform(fc_lo, fc_hi), S), fc_lo * 0.5, S)
        amp = rng.uniform(0.3, 1.0) * (1.0 - 0.7 * (t - t0) / max(1e-6, t1 - t0))
        for i, v in enumerate(g):
            if st + i < n:
                out[st + i] += v * amp * exp(-i / (tau * S))
    return out


def sfx_metal_hit(variant=0):
    """Меч лицаря б'є по каменю: дзвінкий удар металу, скол і дрібна кам'яна крихта."""
    rng = R(40 + variant)
    k = (1.0, 0.94, 1.07)[variant % 3]          # кожен варіант трохи іншої висоти
    n = nsamp(0.42)
    # неоднорідні обертони, як у сталевої смуги; високі згасають швидше
    ring = [0.0] * n
    for f, a, tau in ((1180, 1.0, 0.16), (1840, 0.8, 0.12), (2630, 0.65, 0.09),
                      (3470, 0.5, 0.07), (4920, 0.35, 0.05), (6300, 0.2, 0.035)):
        f *= k * rng.uniform(0.985, 1.015)
        ph = rng.random() * 2 * pi
        for i in range(n):
            ring[i] += a * sin(2 * pi * f * i / S + ph) * exp(-i / (tau * S))
    # клацання в момент удару
    click = hp1(noise(nsamp(0.03), rng), 2500, S)
    click = [v * exp(-i / (0.0025 * S)) for i, v in enumerate(click)]
    # глухий поштовх каменю
    thud = osc_f(SINE, [70 + 110 * exp(-i / (0.015 * S)) for i in range(n)], S)
    thud = [v * exp(-i / (0.035 * S)) for i, v in enumerate(thud)]
    # скол: крихта, що сиплеться
    chips = grains(n, rng, 0.01, 0.2, 14, 1800, 5000, 0.0025)
    return layers([(ring, 0.42, 0), (click, 1.3, 0), (thud, 0.75, 0), (chips, 0.55, nsamp(0.004))], n)


def sfx_stone_hit(variant=0):
    """Кулак голема б'є по каменю: важкий глухий удар, тріск і уламки, що осипаються."""
    rng = R(50 + variant)
    k = (1.0, 0.9, 1.1)[variant % 3]
    n = nsamp(0.6)
    # важкий удар: синус, що падає зі 140 до 42 Гц
    boom = osc_f(SINE, [42 * k + 100 * k * exp(-i / (0.025 * S)) for i in range(n)], S)
    boom = [v * exp(-i / (0.11 * S)) * min(1.0, i / 30) for i, v in enumerate(boom)]
    # тріск каменю в момент удару
    crack = lp1(noise(nsamp(0.08), rng), 2600 * k, S)
    crack = [v * exp(-i / (0.009 * S)) for i, v in enumerate(crack)]
    # низький гул пилу й каміння
    rumble = lp1(lp1(noise(n, rng), 260, S), 260, S)
    rumble = [v * exp(-i / (0.09 * S)) for i, v in enumerate(rumble)]
    # уламки, що падають і стукають
    debris = grains(n, rng, 0.03, 0.38, 16, 600, 2400, 0.006)
    return layers([(boom, 1.0, 0), (crack, 1.5, 0), (rumble, 2.2, 0), (debris, 0.7, nsamp(0.02))], n)


def ks_pluck(f, n, sr, rng, damp=0.997):
    L = int(sr / f)
    buf = lp1([rng.uniform(-1, 1) for _ in range(L)], 4000, sr)
    out = []
    i = 0
    for _ in range(n):
        v = buf[i]
        buf[i] = damp * 0.5 * (v + buf[(i + 1) % L])
        out.append(v)
        i = (i + 1) % L
    return out


def sfx_arrow():
    rng = R(6)
    n = nsamp(0.3)
    tw = ks_pluck(290, nsamp(0.24), S, rng)
    tw = [v * exp(-i / (0.07 * S)) for i, v in enumerate(tw)]
    wn = nsamp(0.26)
    fcs = [4200 * (1500 / 4200) ** (i / wn) for i in range(wn)]
    w = svf(noise(wn, rng), fcs, 1.2, S)
    pk = max(abs(v) for v in w)
    w = [v / pk * sin(pi * (i / wn) ** 0.5) ** 1.5 for i, v in enumerate(w)]
    snap = hp1([(rng.random() * 2 - 1) * exp(-i / (0.0015 * S)) for i in range(200)], 1500, S)
    return layers([(tw, 1.0, 0), (w, 0.55, nsamp(0.03)), (snap, 0.5, 0)], n)


def sfx_tower_shot():
    rng = R(8)
    n = nsamp(0.32)
    freqs = [320 + 1700 * exp(-i / (0.07 * S)) for i in range(n)]
    ph = 0.0
    out = []
    for i, f in enumerate(freqs):
        ph += 2 * pi * f / S
        out.append(sin(ph + 1.8 * exp(-i / (0.08 * S)) * sin(ph * 2.0)))
    env = [min(1.0, i / 60) * exp(-i / (0.09 * S)) for i in range(n)]
    out = mul(out, env)
    sp = osc_f(SINE, [f * 3.0 for f in freqs], S)
    sp = [v * exp(-i / (0.05 * S)) for i, v in enumerate(sp)]
    zap = hp1([(rng.random() * 2 - 1) * exp(-i / (0.004 * S)) for i in range(n)], 3000, S)
    return layers([(out, 1.0, 0), (sp, 0.25, 0), (zap, 0.3, 0)], n)


def sfx_fire_shot():
    rng = R(9)
    n = nsamp(0.37)
    fcs = [350 + 800 * sin(pi * i / n) for i in range(n)]
    w = svf(noise(n, rng), fcs, 0.9, S)
    pk = max(abs(v) for v in w)
    env = [(1 - exp(-i / (0.05 * S))) * exp(-i / (0.2 * S)) for i in range(n)]
    w = [v / pk * e for v, e in zip(w, env)]
    body = lp1(noise(n, rng), 600, S)
    pk = max(abs(v) for v in body)
    body = [v / pk * e for v, e in zip(body, env)]
    out = layers([(w, 1.0, 0), (body, 0.7, 0)], n)
    for _ in range(18):
        t = 0.02 + rng.random() * 0.28
        ln = int((0.002 + 0.004 * rng.random()) * S)
        b = [(rng.random() * 2 - 1) * exp(-j / (ln / 3.0)) for j in range(ln)]
        add_into(out, b, int(t * S), 0.3 * rng.random() + 0.1)
    return out


def sfx_explosion():
    rng = R(7)
    n = nsamp(1.22)
    boom = osc_f(SINE, [26 + 120 * exp(-i / (0.11 * S)) for i in range(n)], S)
    env = [min(1.0, i / (0.004 * S)) * exp(-i / (0.42 * S)) for i in range(n)]
    boom = [tanh(2.0 * b * e) for b, e in zip(boom, env)]
    body = lp_var(noise(n, rng), [150 + 4500 * exp(-i / (0.18 * S)) for i in range(n)], S)
    body = [v * min(1.0, i / (0.002 * S)) * exp(-i / (0.3 * S)) for i, v in enumerate(body)]
    out = [0.9 * a + 1.6 * b for a, b in zip(boom, body)]
    for _ in range(70):
        t = rng.random() ** 1.5 * 1.15 + 0.03
        amp = (0.25 + 0.5 * rng.random()) * (1 - t / 1.4)
        ln = int((0.002 + 0.008 * rng.random()) * S)
        add_into(out, [(rng.random() * 2 - 1) * exp(-j / (ln / 3.0)) for j in range(ln)], int(t * S), amp)
    return [tanh(1.2 * v) for v in out]


def sfx_heal():
    n = nsamp(1.05)
    parts = []
    for k, f in enumerate((523.25, 659.25, 783.99, 1046.5, 1318.5)):
        parts.append((fm_bell(f, nsamp(0.9), S, 2.0, 1.2, 0.45, 0.18), 0.5, nsamp(0.09 * k)))
    sw = [(sin(2 * pi * 523.25 * i / S) + sin(2 * pi * 783.99 * i / S) + 0.6 * sin(2 * pi * 1046.5 * i / S))
          * sin(pi * i / n) ** 2 for i in range(n)]
    parts.append((sw, 0.22, 0))
    sp = fm_bell(2093, nsamp(0.5), S, 3.0, 0.8, 0.2, 0.1)
    parts.append((sp, 0.15, nsamp(0.4)))
    y = layers(parts, n)
    return echo(y, nsamp(0.13), 0.35, 0.35)[:n]


def sfx_freeze():
    rng = R(10)
    n = nsamp(0.95)
    wn = nsamp(0.3)
    sw = hp1(noise(wn, rng), 5000, S)
    sw = [v * sin(pi * (i / wn) ** 0.6) for i, v in enumerate(sw)]
    parts = [(sw, 0.7, 0)]
    pent = (2093, 2637, 3136, 3520, 4186, 5274, 6272)
    for _ in range(14):
        t = rng.random() * 0.68
        parts.append((fm_bell(rng.choice(pent), nsamp(0.22), S, 2.76, 3.0, 0.07, 0.03), 0.18 + 0.15 * rng.random(),
                      nsamp(t)))
    sh = [(sin(2 * pi * 3951 * i / S) + sin(2 * pi * 4186 * i / S) + 0.5 * sin(2 * pi * 5588 * i / S))
          * (0.6 + 0.4 * sin(2 * pi * 9 * i / S)) * min(1.0, i / (0.1 * S)) * exp(-i / (0.5 * S)) for i in range(n)]
    parts.append((sh, 0.12, 0))
    out = layers(parts, n)
    for _ in range(28):
        t = 0.05 + rng.random() * 0.8
        ln = int(0.0015 * S)
        b = hp1([(rng.random() * 2 - 1) * exp(-j / (ln / 2.5)) for j in range(ln * 2)], 3500, S)
        add_into(out, b, int(t * S), 0.4)
    return out


def sfx_unit_death():
    rng = R(11)
    n = nsamp(0.32)
    body = lp_var(noise(n, rng), [250 + 3000 * exp(-i / (0.07 * S)) for i in range(n)], S)
    body = [v * min(1.0, i / (0.006 * S)) * exp(-i / (0.08 * S)) for i, v in enumerate(body)]
    pk = max(abs(v) for v in body)
    body = [v / pk for v in body]
    t = osc_f(SINE, [90 + 170 * exp(-i / (0.06 * S)) for i in range(n)], S)
    t = [v * exp(-i / (0.06 * S)) * min(1.0, i / 100) for i, v in enumerate(t)]
    return layers([(body, 1.0, 0), (t, 0.5, 0)], n)


def sfx_tower_destroyed():
    rng = R(12)
    n = nsamp(2.0)
    boom = osc_f(SINE, [22 + 80 * exp(-i / (0.2 * S)) for i in range(n)], S)
    boom = [tanh(2.0 * b * min(1.0, i / (0.004 * S)) * exp(-i / (0.8 * S))) for i, b in enumerate(boom)]
    rum = lp1(lp1(noise(n, rng), 170, S), 220, S)
    pk = max(abs(v) for v in rum)
    rum = [v / pk * min(1.0, i / (0.05 * S)) * exp(-i / (0.9 * S)) * (0.65 + 0.35 * sin(2 * pi * 13 * i / S + 3 * sin(2 * pi * 2.1 * i / S)))
           for i, v in enumerate(rum)]
    cr = biquad(noise(nsamp(0.3), rng), "bp", 1500, 0.8, S)
    pk = max(abs(v) for v in cr)
    cr = [v / pk * exp(-i / (0.06 * S)) for i, v in enumerate(cr)]
    parts = [(boom, 0.9, 0), (boom, 0.45, nsamp(0.45)), (rum, 1.0, 0), (cr, 0.7, 0)]
    out = layers(parts, n)
    for _ in range(46):
        t = 0.15 + rng.random() ** 1.3 * 1.8
        amp = (1 - t / 2.2) * (0.3 + 0.7 * rng.random())
        f = 90 + rng.random() * 170
        ln = int(0.07 * S)
        th = [sin(2 * pi * f * j / S) * exp(-j / (0.03 * S)) for j in range(ln)]
        nz = lp1([(rng.random() * 2 - 1) * exp(-j / (0.01 * S)) for j in range(ln)], 2500, S)
        add_into(out, [a + 1.5 * b for a, b in zip(th, nz)], int(t * S), amp * 0.6)
    return [tanh(1.3 * v) for v in out]


def sfx_victory():
    spb = 0.5
    total = nsamp(3.05)
    mel = [(0, 67, 0.5), (0.5, 72, 0.5), (1, 76, 0.5), (1.5, 79, 1.0), (2.5, 76, 0.5), (3, 79, 0.5), (3.5, 84, 2.3)]
    harm = [(0, 64, 0.5), (0.5, 67, 0.5), (1, 72, 0.5), (1.5, 76, 1.0), (2.5, 72, 0.5), (3, 76, 0.5), (3.5, 79, 2.3)]
    lead = note_buf(mel, spb, v_brass, total, S, 1.0)
    hm = note_buf(harm, spb, v_brass, total, S, 0.6)
    chords = [(0, 1.5, (48, 55)), (1.5, 1.0, (53, 57)), (2.5, 1.0, (55, 59)), (3.5, 2.3, (48, 55, 60, 64))]
    pad = [0.0] * total
    for b, d, ms in chords:
        for m in ms:
            add_into(pad, v_pad(pitch(m), int(d * spb * S), S), int(b * spb * S), 0.35)
    tp = [0.0] * total
    for b, g in ((0, 0.9), (1.5, 0.6), (3.5, 1.0)):
        add_into(tp, tim(S, 110, 60, 0.3, 0.8, 5 + int(b * 2)), int(b * spb * S), g)
    rng = R(20)
    cym = hp1(noise(nsamp(1.4), rng), 5000, S)
    cym = [v * exp(-i / (0.5 * S)) * 0.5 for i, v in enumerate(cym)]
    sp = [0.0] * total
    for k, f in enumerate((2093, 2637, 3136, 4186)):
        add_into(sp, fm_bell(f, nsamp(1.0), S, 3.0, 1.2, 0.4, 0.15), int((3.5 * spb + 0.05 * k) * S), 0.2)
    y = layers([(lead, 0.7, 0), (hm, 0.7, 0), (pad, 0.6, 0), (tp, 0.8, 0), (cym, 0.35, int(3.5 * spb * S)), (sp, 0.8, 0)], total)
    y = echo(y, nsamp(0.16), 0.3, 0.25)[:total]
    return y


def sfx_defeat():
    spb = 0.6
    total = nsamp(3.05)
    mel = [(0, 69, 0.95), (1, 67, 0.95), (2, 65, 0.95), (3, 64, 0.45), (3.5, 62, 1.4)]
    lead = note_buf(mel, spb, v_soft, total, S, 1.0)
    pad = [0.0] * total
    for b, d, ms in ((0, 2, (50, 53, 57)), (2, 1.5, (46, 53, 58)), (3.5, 1.5, (38, 50, 53, 57))):
        for m in ms:
            add_into(pad, v_pad(pitch(m), int(d * spb * S), S), int(b * spb * S), 0.4)
    tp = tim(S, 80, 45, 0.5, 1.2, 8)
    y = layers([(lead, 0.9, 0), (pad, 0.55, 0), (tp, 0.6, int(3.5 * spb * S))], total)
    return echo(y, nsamp(0.2), 0.3, 0.3)[:total]


def sfx_draw():
    spb = 0.5
    total = nsamp(2.05)
    mel = [(0, 67, 0.5), (0.5, 69, 0.5), (1, 72, 0.5), (1.5, 74, 2.4)]
    lead = note_buf(mel, spb, v_bellsoft, total, S, 1.0)
    pad = [0.0] * total
    for m in (48, 55, 62):
        add_into(pad, v_pad(pitch(m), int(3.5 * spb * S), S), 0, 0.5)
    y = layers([(lead, 0.8, 0), (pad, 0.5, 0)], total)
    return echo(y, nsamp(0.22), 0.3, 0.3)[:total]


def sfx_last_minute():
    rng = R(13)
    total = nsamp(1.3)

    def horn(f, n):
        N = n + int(0.05 * S)
        o = [a + b + 0.4 * c for a, b, c in zip(osc(SAW, f * 0.996, N, S), osc(SAW, f * 1.004, N, S), osc(SQR, f, N, S))]
        o = mul(o, adsr(N, 0.015, 0.05, 0.9, 0.05, S))
        return lp1(lp1(o, 1700, S), 2600, S)

    parts = []
    for t, m in ((0, 62), (0.27, 65), (0.54, 69)):
        parts.append((horn(pitch(m), nsamp(0.2)), 0.8, nsamp(t)))
        parts.append((tim(S, 120, 70, 0.1, 0.25, 4), 0.5, nsamp(t)))
    big = [(a + 0.8 * b) * (0.82 + 0.18 * sin(2 * pi * 14 * i / S))
           for i, (a, b) in enumerate(zip(horn(pitch(69), nsamp(0.45)), horn(pitch(74), nsamp(0.45))))]
    parts.append((big, 0.85, nsamp(0.81)))
    rn = nsamp(1.2)
    fcs = [250 * (3500 / 250) ** (i / rn) for i in range(rn)]
    ris = svf(noise(rn, rng), fcs, 2.5, S)
    pk = max(abs(v) for v in ris)
    ris = [v / pk * (i / rn) ** 1.5 for i, v in enumerate(ris)]
    parts.append((ris, 0.45, 0))
    return [tanh(1.2 * v) for v in layers(parts, total)]


def sfx_countdown():
    n = nsamp(0.2)
    o = [(sin(2 * pi * 880 * i / S) + 0.3 * sin(2 * pi * 1760 * i / S)) * min(1.0, i / (0.0015 * S)) * exp(-i / (0.05 * S))
         for i in range(n)]
    return o


SFX = {
    "sfx_click": (sfx_click, {}),
    "sfx_error": (sfx_error, {}),
    "sfx_card_play": (sfx_card_play, {}),
    "sfx_spawn": (sfx_spawn, {}),
    "sfx_melee_hit": (sfx_melee_hit, {}),
    "sfx_arrow": (sfx_arrow, {}),
    "sfx_tower_shot": (sfx_tower_shot, {}),
    "sfx_fire_shot": (sfx_fire_shot, {}),
    "sfx_explosion": (sfx_explosion, {"fo": 0.06}),
    "sfx_heal": (sfx_heal, {"fo": 0.15}),
    "sfx_freeze": (sfx_freeze, {"fo": 0.05}),
    "sfx_unit_death": (sfx_unit_death, {}),
    "sfx_tower_destroyed": (sfx_tower_destroyed, {"fo": 0.1}),
    "sfx_victory": (sfx_victory, {"fo": 0.25}),
    "sfx_defeat": (sfx_defeat, {"fo": 0.3}),
    "sfx_draw": (sfx_draw, {"fo": 0.25}),
    "sfx_last_minute": (sfx_last_minute, {"fo": 0.1}),
    "sfx_countdown": (sfx_countdown, {"fo": 0.02}),
    # удари лицаря (метал об камінь) і голема (камінь об камінь), по 3 варіанти
    "sfx_metal_hit": (lambda: sfx_metal_hit(0), {"fo": 0.05}),
    "sfx_metal_hit_1": (lambda: sfx_metal_hit(1), {"fo": 0.05}),
    "sfx_metal_hit_2": (lambda: sfx_metal_hit(2), {"fo": 0.05}),
    "sfx_stone_hit": (lambda: sfx_stone_hit(0), {"fo": 0.08}),
    "sfx_stone_hit_1": (lambda: sfx_stone_hit(1), {"fo": 0.08}),
    "sfx_stone_hit_2": (lambda: sfx_stone_hit(2), {"fo": 0.08}),
}


def build_sfx(name):
    fn, kw = SFX[name]
    t = time.time()
    x = finalize_sfx(fn(), **kw)
    write_wav(os.path.join(OUT, name + ".wav"), [x], SR)
    print("  %-22s %.2fs  (%.1fs to render)" % (name + ".wav", len(x) / SR, time.time() - t))


# ============================================================================
# MUSIC
# ============================================================================
class Bus:
    """Stereo dry bus plus reverb / delay send buses; every put() wraps around the loop."""

    def __init__(self, N):
        self.N = N
        self.L = [0.0] * N
        self.R = [0.0] * N
        self.rev = [0.0] * N
        self.dly = [0.0] * N
        self.energy = {}

    def _stat(self, tag, note, g):
        if VERBOSE:
            self.energy[tag] = self.energy.get(tag, 0.0) + sum(v * v for v in note) * g * g

    def put(self, tag, note, start, g=1.0, pan=0.0, rev=0.0, dly=0.0):
        ang = (pan + 1.0) * pi / 4.0
        add_into(self.L, note, start, g * cos(ang) * 1.4142, True)
        add_into(self.R, note, start, g * sin(ang) * 1.4142, True)
        if rev:
            add_into(self.rev, note, start, g * rev, True)
        if dly:
            add_into(self.dly, note, start, g * dly, True)
        self._stat(tag, note, g)

    def put_st(self, tag, nl, nr, start, g=1.0, rev=0.0):
        add_into(self.L, nl, start, g, True)
        add_into(self.R, nr, start, g, True)
        if rev:
            add_into(self.rev, nl, start, g * rev * 0.5, True)
            add_into(self.rev, nr, start, g * rev * 0.5, True)
        self._stat(tag, nl, g)


def measure_lufs(path):
    p = subprocess.run([FFMPEG, "-nostats", "-i", path, "-af", "ebur128=peak=true", "-f", "null", "-"],
                       capture_output=True, text=True)
    m = re.findall(r"I:\s+(-?[\d.]+) LUFS", p.stderr)
    return float(m[-1])


def encode_ogg(wav, ogg):
    base = [FFMPEG, "-y", "-loglevel", "error", "-i", wav, "-map_metadata", "-1"]
    p = subprocess.run(base + ["-c:a", "libvorbis", "-q:a", "5", ogg], capture_output=True, text=True)
    if p.returncode != 0:
        # Homebrew ffmpeg without libvorbis: use the native (experimental) Vorbis encoder.
        p = subprocess.run(base + ["-c:a", "vorbis", "-strict", "-2", "-b:a", "192k", ogg],
                           capture_output=True, text=True)
        if p.returncode != 0:
            raise RuntimeError(p.stderr)


def finish_music(bus, sr, name, rt60, rev_wet, d1, d2, dly_fb, dly_wet, target_lufs):
    wl, wr = reverb_loop(bus.rev, sr, rt60)
    if any(bus.dly):
        dl = echo_loop(bus.dly, d1, dly_fb)
        dr = echo_loop(bus.dly, d2, dly_fb)
    else:
        dl = dr = [0.0] * bus.N
    L = [a + rev_wet * b + dly_wet * c for a, b, c in zip(bus.L, wl, dl)]
    Rr = [a + rev_wet * b + dly_wet * c for a, b, c in zip(bus.R, wr, dr)]
    if VERBOSE:
        N = bus.N
        for k, v in sorted(bus.energy.items()):
            print("      layer %-6s rms %.1f dB" % (k, 10 * math.log10(v / N + 1e-12)))
    pk = max(max(map(abs, L)), max(map(abs, Rr)))
    g = 0.5 / pk
    tmpdir = tempfile.mkdtemp(prefix="arcane_audio_")
    tmp = os.path.join(tmpdir, "m.wav")
    try:
        for _ in range(4):
            l = [0.89 * tanh(v * g) for v in L]
            r = [0.89 * tanh(v * g) for v in Rr]
            write_wav(tmp, [l, r], sr)
            i = measure_lufs(tmp)
            if abs(i - target_lufs) < 0.25:
                break
            g *= 10 ** ((target_lufs - i) / 20.0)
        encode_ogg(tmp, os.path.join(OUT, name + ".ogg"))
    finally:
        shutil.rmtree(tmpdir, ignore_errors=True)
    return i


# ---- harmony ---------------------------------------------------------------
PADV = {"Dm": (50, 53, 57), "Bb": (50, 53, 58), "F": (53, 57, 60), "C": (52, 55, 60), "Gm": (50, 55, 58),
        "A": (52, 57, 61)}
BASSR = {"Dm": 38, "Bb": 34, "F": 41, "C": 36, "Gm": 43, "A": 33}

# melody phrases: (beat in 4-bar phrase, midi, length in beats)
MEL = {
    "A1": [(0, 69, 1), (1, 74, .5), (1.5, 77, .5), (2, 81, 1.5), (3.5, 77, .5),
           (4, 79, 1.5), (5.5, 77, .5), (6, 74, 1), (7, 77, 1),
           (8, 81, 1.5), (9.5, 79, .5), (10, 77, 1), (11, 72, 1),
           (12, 76, 1.5), (13.5, 79, .5), (14, 76, 1), (15, 74, 1)],
    "A2": [(0, 69, 1), (1, 74, .5), (1.5, 77, .5), (2, 81, 1.5), (3.5, 84, .5),
           (4, 82, 1.5), (5.5, 81, .5), (6, 79, 1), (7, 77, 1),
           (8, 81, 1), (9, 79, .5), (9.5, 77, .5), (10, 76, 1), (11, 77, 1),
           (12, 76, 1), (13, 74, 1), (14, 72, 2)],
    "A2e": [(0, 69, 1), (1, 74, .5), (1.5, 77, .5), (2, 81, 1.5), (3.5, 84, .5),
            (4, 82, 1.5), (5.5, 81, .5), (6, 79, 1), (7, 77, 1),
            (8, 81, 1), (9, 79, .5), (9.5, 77, .5), (10, 76, 1), (11, 77, 1),
            (12, 73, 1), (13, 76, 1), (14, 81, 2)],
    "B1": [(0, 74, 1.5), (1.5, 79, .5), (2, 82, 2),
           (4, 81, 1.5), (5.5, 77, .5), (6, 74, 1), (7, 77, 1),
           (8, 79, 1.5), (9.5, 76, .5), (10, 79, 1.5), (11.5, 84, .5),
           (12, 81, 1), (13, 85, 1), (14, 88, 1.5), (15.5, 86, .5)],
    "B2": [(0, 74, 1), (1, 77, .5), (1.5, 79, .5), (2, 82, 1), (3, 86, 1),
           (4, 84, 1.5), (5.5, 82, .5), (6, 81, 1), (7, 77, 1),
           (8, 79, 1), (9, 76, .5), (9.5, 72, .5), (10, 76, 1), (11, 79, 1),
           (12, 85, 1), (13, 81, 1), (14, 76, 1), (15, 73, 1)],
}

_memo = {}


def memo(key, fn):
    v = _memo.get(key)
    if v is None:
        v = _memo[key] = fn()
    return v


# ---- instruments (music sample rate) ----------------------------------------
def pad_chord(ch, n, sr, shift=0, atk=0.3, rel=0.5, bright=1.0):
    def mk():
        L = [0.0] * n
        Rr = [0.0] * n
        for m in PADV[ch]:
            f = pitch(m + shift)
            a = osc(SAWB, f * 0.9963, n, sr, TS * 0.3)
            b = osc(SAWB, f * 1.0037, n, sr, TS * 0.6)
            c = osc(SAWB, f, n, sr)
            L = [x + y + 0.5 * z for x, y, z in zip(L, a, c)]
            Rr = [x + y + 0.5 * z for x, y, z in zip(Rr, b, c)]
        e = adsr(n, atk, 0.3, 0.85, rel, sr)
        return (lp1(mul(L, e), 1800 * bright, sr), lp1(mul(Rr, e), 1800 * bright, sr))

    return memo(("pad", ch, n, shift, atk, rel, bright, sr), mk)


def bass_note(m, n, sr):
    def mk():
        f = pitch(m)
        o = [0.55 * a + 0.9 * b for a, b in zip(osc(SAW, f, n, sr), osc(SINE, f, n, sr))]
        return lp1(lp1(mul(o, adsr(n, 0.004, 0.06, 0.75, 0.04, sr)), 800, sr), 1100, sr)

    return memo(("bass", m, n, sr), mk)


def pluck_note(m, n, sr, tau=0.2, bright=3500):
    def mk():
        f = pitch(m)
        o = [a + 0.35 * b for a, b in zip(osc(TRI, f, n, sr), osc(SINE, f * 2, n, sr))]
        e = exp_env(n, tau, sr, 0.002)
        return fades(lp1(mul(o, e), bright, sr), 0.001, 0.02, sr)

    return memo(("pluck", m, n, tau, bright, sr), mk)


def lead_note(m, n, sr, bright=1.0):
    def mk():
        f = pitch(m)
        o = [a + b + 0.4 * c for a, b, c in zip(osc_vib(SAW, f, n, sr, 0.997), osc_vib(SAW, f, n, sr, 1.003, ph=TS * 0.5),
                                                osc(TRI, f * 0.5, n, sr))]
        o = mul(o, adsr(n, 0.02, 0.1, 0.82, 0.12, sr))
        return lp1(lp1(o, 2800 * bright, sr), 3600 * bright, sr)

    return memo(("lead", m, n, bright, sr), mk)


def bell_note(m, n, sr, ratio=3.0, idx=1.5, tau_a=0.5, tau_i=0.15):
    return memo(("bell", m, n, ratio, idx, tau_a, tau_i, sr),
                lambda: fades(fm_bell(pitch(m), n, sr, ratio, idx, tau_a, tau_i), 0.0005, 0.05, sr))


def ost_note(m, n, sr):
    def mk():
        f = pitch(m)
        o = [a + b for a, b in zip(osc(SAW, f * 0.998, n, sr), osc(SAW, f * 1.002, n, sr, TS * 0.5))]
        e = [min(1.0, i / 40) * exp(-i / (0.05 * sr)) for i in range(n)]
        return lp1(lp1(mul(o, e), 2200, sr), 3000, sr)

    return memo(("ost", m, n, sr), mk)


def make_drums(sr):
    rng = R(99)
    D = {}
    n = int(0.3 * sr)
    ph = 0.0
    k = 2 * pi / sr
    kick = []
    for i in range(n):
        t = i / sr
        ph += k * (46 + 120 * exp(-t / 0.028))
        kick.append(sin(ph) * exp(-t / 0.10))
    click = [(rng.random() * 2 - 1) * exp(-i / (0.0015 * sr)) * 0.3 for i in range(int(0.01 * sr))]
    add_into(kick, click, 0)
    D["kick"] = fades(kick, 0.0003, 0.03, sr)
    n = int(0.22 * sr)
    nz = hp1(lp1(noise(n, rng), 8000, sr), 1800, sr)
    sn = [v * exp(-i / (0.07 * sr)) * 1.6 + 0.6 * sin(2 * pi * 190 * i / sr) * exp(-i / (0.045 * sr))
          for i, v in enumerate(nz)]
    D["snare"] = fades(sn, 0.0003, 0.03, sr)
    n = int(0.07 * sr)
    D["hat"] = fades([v * exp(-i / (0.018 * sr)) * 1.5 for i, v in enumerate(hp1(noise(n, rng), 7000, sr))], 0.0003, 0.01, sr)
    n = int(0.3 * sr)
    D["ohat"] = fades([v * exp(-i / (0.09 * sr)) * 1.2 for i, v in enumerate(hp1(noise(n, rng), 6500, sr))], 0.0003, 0.08, sr)
    for nm, f0 in (("tom1", 175), ("tom2", 130), ("tom3", 95)):
        n = int(0.4 * sr)
        b = osc_f(SINE, [f0 * (1 + 0.6 * exp(-i / (0.04 * sr))) for i in range(n)], sr)
        D[nm] = fades([v * exp(-i / (0.14 * sr)) for i, v in enumerate(b)], 0.0003, 0.05, sr)
    D["taiko"] = fades(tim(sr, 100, 50, 0.25, 0.7, 31, 0.4), 0.0003, 0.1, sr)
    n = int(2.2 * sr)
    D["crash"] = fades([v * exp(-i / (0.7 * sr)) * 0.8 for i, v in enumerate(hp1(noise(n, rng), 4500, sr))], 0.0003, 0.3, sr)
    return D


def riser(n, sr, seed):
    rng = R(seed)
    fcs = [300 * (5000 / 300) ** (i / n) for i in range(n)]
    w = svf(noise(n, rng), fcs, 1.5, sr)
    pk = max(abs(v) for v in w)
    return [v / pk * (i / n) ** 2 for i, v in enumerate(w)]


# ---- battle theme --------------------------------------------------------------
SEC_CH = [["Dm", "Bb", "F", "C"] * 2,
          ["Dm", "Bb", "F", "C"] * 2,
          ["Gm", "Bb", "C", "A"] * 2,
          ["Dm", "Bb", "F", "C", "Dm", "Bb", "F", "A"]]
SEC_MEL = [[None, "A1"], ["A1", "A2"], ["B1", "B2"], ["A1", "A2e"]]

KICK = {1: {0: .8, 8: .55}, 2: {0: 1, 6: .45, 8: .9, 10: .6}, 3: {0: 1, 4: .9, 8: 1, 10: .5, 12: .9, 14: .5}}
SNARE = {1: {12: .35}, 2: {4: .8, 12: .9}, 3: {4: 1, 7: .2, 12: 1, 15: .3}}


def build_battle(name, bpm, intense):
    sr = MSR
    _memo.clear()
    spb = 60.0 / bpm * sr
    bars = 32
    N = int(round(bars * 4 * spb))
    bus = Bus(N)
    D = make_drums(sr)
    nbar = int(round(4 * spb))

    def t(bar, beat):
        return int(round((bar * 4 + beat) * spb))

    chords = [c for s in SEC_CH for c in s]
    LV = [2, 3, 3, 3] if intense else [1, 2, 2, 2]
    LEADG = [0.55, 0.8, 0.85, 0.9]
    ARPG = [0.21, 0.16, 0.16, 0.18]
    for b in range(bars):
        sec = b // 8
        ch = chords[b]
        lvl = LV[sec]
        # pad
        n = nbar + int(0.55 * sr)
        pl, pr = pad_chord(ch, n, sr, atk=0.15 if intense else 0.25)
        bus.put_st("pad", pl, pr, t(b, 0), 0.12, 0.5)
        if sec == 2 or (sec == 3 and intense):
            pl, pr = pad_chord(ch, n, sr, shift=12, atk=0.3, bright=1.3)
            bus.put_st("pad", pl, pr, t(b, 0), 0.06, 0.5)
        # bass
        root = BASSR[ch]
        if intense:
            pat = {0: 0, 2: 0, 3: 0, 4: 0, 6: 0, 7: 12, 8: 0, 10: 0, 11: 0, 12: 0, 14: 0, 15: 12}
            bl = int(spb * 0.25 * 0.95) + int(0.03 * sr)
        else:
            pat = {0: 0, 2: 0, 4: 0, 6: 12, 8: 0, 10: 0, 12: 0, 14: 12}
            bl = int(spb * 0.5 * 0.9) + int(0.03 * sr)
        for st, off in pat.items():
            bus.put("bass", bass_note(root + off, bl, sr), t(b, st / 4.0), 0.18)
        # arp
        tones = [PADV[ch][0] + 12, PADV[ch][1] + 12, PADV[ch][2] + 12, PADV[ch][0] + 24]
        if intense:
            seq = [0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 1, 3, 2]
            for e, ix in enumerate(seq):
                bus.put("arp", pluck_note(tones[ix], int(0.3 * sr), sr, 0.1), t(b, e * 0.25), ARPG[sec] * 0.8,
                        pan=0.45 if e % 2 else -0.45, rev=0.4, dly=0.15)
        else:
            seq = [0, 1, 2, 3, 2, 1, 2, 1]
            for e, ix in enumerate(seq):
                bus.put("arp", pluck_note(tones[ix], int(0.5 * sr), sr, 0.17), t(b, e * 0.5), ARPG[sec],
                        pan=0.45 if e % 2 else -0.45, rev=0.4, dly=0.15)
        # ostinato (urgent layer, intense only)
        if intense:
            offs = [0, 0, 12, 0, 0, 7, 0, 12, 0, 0, 12, 0, 0, 7, 12, 7]
            on = int(spb * 0.25 * 0.8) + int(0.02 * sr)
            for st, off in enumerate(offs):
                bus.put("ost", ost_note(root + 12 + off, on, sr), t(b, st / 4.0), 0.28 if st % 4 else 0.38,
                        pan=-0.25 if st % 2 else 0.25, rev=0.15)
        # lead melody
        if b % 4 == 0:
            ph = SEC_MEL[sec][(b % 8) // 4]
            if ph:
                for beat, m, d in MEL[ph]:
                    ln = int(d * spb) + int(0.06 * sr)
                    s0 = t(b, beat)
                    bus.put("lead", lead_note(m, ln, sr), s0, LEADG[sec] * 0.3, pan=0.0, rev=0.35, dly=0.3)
                    if sec == 3:
                        bus.put("lead", lead_note(m - 12, ln, sr, 0.6), s0, 0.085, pan=-0.2, rev=0.3)
                    if sec == 3 or (sec == 2 and intense):
                        bus.put("bell", bell_note(m + 12, int(1.2 * sr), sr, tau_a=0.3), s0, 0.2, pan=0.35, rev=0.5, dly=0.3)
        # drums
        hat = {}
        if lvl == 1:
            hat = {s: 0.18 for s in range(0, 16, 2)}
        elif lvl == 2:
            hat = {s: (0.22 if s % 4 == 0 else 0.14) for s in range(0, 16, 2)}
        else:
            hat = {s: (0.3, 0.12, 0.22, 0.12)[s % 4] for s in range(16)}
        fill = (b % 8 == 7) and lvl >= 2
        for st, g in KICK[lvl].items():
            bus.put("kick", D["kick"], t(b, st / 4.0), (0.75 if intense else 1.15) * g)
        for st, g in SNARE[lvl].items():
            if fill and st >= 8:
                continue
            bus.put("snare", D["snare"], t(b, st / 4.0), 1.0 * g, rev=0.2)
        for st, g in hat.items():
            bus.put("hat", D["hat"], t(b, st / 4.0), g * 2.0, pan=0.4)
        if lvl == 2 and not intense:
            bus.put("hat", D["ohat"], t(b, 3.5), 0.45, pan=0.4)
        if lvl >= 2 and b % 2 == 0:
            bus.put("taiko", D["taiko"], t(b, 0), 0.5 if intense else 0.75, rev=0.3)
        if lvl == 3 and b % 2 == 1:
            bus.put("taiko", D["taiko"], t(b, 2), 0.6, rev=0.3)
        if fill:
            for k in range(8):
                bus.put("snare", D["snare"], t(b, 2 + k * 0.25), 1.0 * (0.3 + 0.7 * k / 7), rev=0.2)
            if lvl == 3:
                for k, tn in enumerate(("tom1", "tom2", "tom3", "tom3")):
                    bus.put("tom", D[tn], t(b, 3 + k * 0.25), 0.8, pan=(-0.4, 0.0, 0.4, 0.0)[k], rev=0.2)
            bus.put("fx", riser(int(2 * spb), sr, 50 + b), t(b, 2), 0.6, rev=0.3)
        if b % 8 == 0:
            bus.put("fx", D["crash"], t(b, 0), 0.45 if not intense else 0.55, pan=0.2, rev=0.4)
    d1, d2 = int(0.75 * spb), int(1.0 * spb)
    return finish_music(bus, sr, name, 2.0, 0.28, d1, d2, 0.38, 0.22, -14.0)


# ---- menu theme -----------------------------------------------------------------
def build_menu(name):
    sr = MSR
    _memo.clear()
    bpm = 76
    spb = 60.0 / bpm * sr
    bars = 16
    N = int(round(bars * 4 * spb))
    bus = Bus(N)
    D = make_drums(sr)
    chords = ["Dm", "Bb", "F", "C", "Gm", "Bb", "C", "A"]
    cn = int(round(8 * spb))
    rng = R(77)

    def t(beat):
        return int(round(beat * spb))

    for c, ch in enumerate(chords):
        b0 = c * 8
        n = cn + int(1.4 * sr)
        pl, pr = pad_chord(ch, n, sr, atk=1.1, rel=1.3, bright=0.65)
        bus.put_st("pad", pl, pr, t(b0), 0.22, 0.7)
        pl, pr = pad_chord(ch, n, sr, shift=12, atk=1.6, rel=1.3, bright=0.5)
        bus.put_st("pad", pl, pr, t(b0), 0.07, 0.8)
        # drone
        def mkd(m=BASSR[ch] - 12 if BASSR[ch] > 40 else BASSR[ch]):
            f = pitch(m)
            o = [a + 0.25 * b for a, b in zip(osc(SINE, f, n, sr), osc(SINE, f * 2, n, sr))]
            return mul(o, adsr(n, 1.0, 0.2, 0.9, 1.3, sr))
        bus.put("drone", memo(("drone", ch, n), mkd), t(b0), 0.17, rev=0.2)
        # harp arpeggio
        tones = [PADV[ch][0] + 12, PADV[ch][1] + 12, PADV[ch][2] + 12, PADV[ch][0] + 24]
        seq = [0, 1, 2, 3, 2, 1, 2, 3]
        for e in range(16):
            ix = seq[e % 8]
            vel = 1.0 if e % 4 == 0 else 0.7
            bus.put("harp", pluck_note(tones[ix], int(1.1 * sr), sr, 0.35, 3000), t(b0 + e * 0.5), 0.3 * vel,
                    pan=0.5 if e % 2 else -0.5, rev=0.7, dly=0.35)
        # wind
        wn = cn + int(1.0 * sr)
        fc0 = 450 + 80 * c

        def mkw(c=c, fc0=fc0, wn=wn):
            r2 = R(300 + c)
            fcs = [fc0 + 350 * sin(2 * pi * i / (sr * 5.0) + c) for i in range(wn)]
            w = svf(noise(wn, r2), fcs, 3.0, sr)
            pk = max(abs(v) for v in w)
            return [v / pk * sin(pi * i / wn) ** 2 for i, v in enumerate(w)]
        bus.put("wind", memo(("wind", c), mkw), t(b0) - int(0.5 * sr), 0.26, pan=0.5 if c % 2 else -0.5, rev=0.5)
        # timpani on every 4 bars
        if c % 2 == 0:
            bus.put("taiko", D["taiko"], t(b0), 0.45, rev=0.6)
    # melody: motif stretched x2 (bells + soft flute)
    for half, ph in ((0, "A1"), (8, "B1")):
        for beat, m, d in MEL[ph]:
            s0 = t(half * 4 + beat * 2)
            ln = int(d * 2 * spb) + int(0.15 * sr)
            bus.put("bell", bell_note(m, int(2.6 * sr), sr, ratio=2.0, idx=1.3, tau_a=0.9, tau_i=0.25), s0, 0.28, pan=0.15, rev=0.8, dly=0.4)
            bus.put("flute", lead_note(m, ln, sr, 0.35), s0, 0.12, pan=-0.1, rev=0.7)
    # sparkles
    for _ in range(14):
        m = rng.choice((86, 89, 91, 93, 96, 98))
        s0 = rng.randrange(N)
        bus.put("spark", bell_note(m, int(2.0 * sr), sr, ratio=2.76, idx=2.0, tau_a=0.5, tau_i=0.1), s0, 0.2,
                pan=rng.uniform(-0.8, 0.8), rev=0.8, dly=0.4)
    return finish_music(bus, sr, name, 3.6, 0.38, int(0.75 * spb), int(1.5 * spb), 0.4, 0.28, -15.0)


MUSIC = {
    "music_menu": lambda n: build_menu(n),
    "music_battle": lambda n: build_battle(n, 116, False),
    "music_battle_intense": lambda n: build_battle(n, 138, True),
}


def build_music(name):
    t = time.time()
    lufs = MUSIC[name](name)
    print("  %-22s done (%.0fs to render, %.1f LUFS)" % (name + ".ogg", time.time() - t, lufs))


# ============================================================================
def main():
    global VERBOSE, OUT
    ap = argparse.ArgumentParser(description="Procedural audio generator for Arcane Towers")
    ap.add_argument("--only", nargs="+", metavar="NAME",
                    help="names to build (e.g. sfx_click, click, music_menu, or groups: sfx, music)")
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--verbose", action="store_true", help="print music layer levels")
    ap.add_argument("--out", help="output directory (default: <project>/Assets/Audio)")
    a = ap.parse_args()
    VERBOSE = a.verbose
    if a.out:
        OUT = os.path.abspath(a.out)
    allnames = list(SFX) + list(MUSIC)
    if a.list:
        print("\n".join(allnames))
        return
    names = []
    if not a.only:
        names = allnames
    else:
        for w in a.only:
            w = re.sub(r"\.(wav|ogg)$", "", w)
            if w == "sfx":
                names += list(SFX)
            elif w == "music":
                names += list(MUSIC)
            else:
                hit = [x for x in allnames if x == w or x == "sfx_" + w or x == "music_" + w]
                if not hit:
                    sys.exit("unknown name: %s (try --list)" % w)
                names += hit
    os.makedirs(OUT, exist_ok=True)
    t0 = time.time()
    print("Writing to %s" % OUT)
    for nm in dict.fromkeys(names):
        if nm in SFX:
            build_sfx(nm)
        else:
            build_music(nm)
    print("Done in %.0fs" % (time.time() - t0))


if __name__ == "__main__":
    main()
