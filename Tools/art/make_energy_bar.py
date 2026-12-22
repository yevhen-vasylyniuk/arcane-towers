"""Малює смужку енергії: латунна колба з поділками, лілова рідина, гранований кристал і значок вартості карт.

Розміри й відступи ті самі, що в BuilderArenaScene.MakeEnergyBar (колба 948×80, рідина 78..930 × 19..61).
Запуск: python3 Tools/art/make_energy_bar.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import make_hp_bars as hp  # noqa: E402
from make_fx import save, smooth  # noqa: E402

hp.SCALE = 2                 # колба довга: ×2 вистачає, а текстура лишається меншою за 2048
W, H = 948, 80
X0, X1 = 78, 930             # де рідина починається (0) і закінчується (10)
Y0, Y1 = 19, 61
MID = 40
TUBE = [(40, 15), (926, 15), (942, MID), (926, 65), (40, 65)]
SOCKET = [(40, 2), (77, MID), (40, 78), (3, MID)]
LIQUID = [(0.0, (0.93, 0.62, 1.0)), (0.16, (0.90, 0.47, 1.0)), (0.45, (0.73, 0.27, 0.96)), (0.78, (0.50, 0.12, 0.80)), (1.0, (0.31, 0.05, 0.56))]
FACET = [(0.0, (0.20, 0.04, 0.38)), (0.40, (0.42, 0.12, 0.70)), (0.62, (0.62, 0.24, 0.93)), (0.86, (0.82, 0.48, 1.0)), (1.0, (1.0, 0.90, 1.0))]


def tube():
    b = hp.Pad(W, H)
    hp.channel(b, (smooth(b.dist(TUBE), 3.0, 3.4), (b.y - 19) / 40))
    p = hp.Pad(W, H)
    d = p.rim(TUBE, 4.6, 14, 66)
    hole = smooth(d, 5.3, 5.6)
    p.cut(hole)
    p.put((0, 0, 0), hole * (1 - smooth(d, 5.4, 9.0)) * 0.42)                          # тінь від оправи
    for i in range(1, 10):                                                             # поділки: риска й латунні зубці
        x = X0 + (X1 - X0) * i / 10
        p.put((0.05, 0.01, 0.10), hole * smooth(1.1 - np.abs(p.x - x), 0, 0.4) * 0.5)
        p.put((1, 0.9, 1), hole * smooth(0.6 - np.abs(p.x - x - 1.6), 0, 0.4) * 0.14)
        for y, s in ((19.0, 1), (61.0, -1)):
            tooth = smooth(6.4 - np.abs(p.x - x) * 1.25 - (p.y - y) * s, 0, 0.6) * smooth((p.y - y) * s, -0.4, 0)
            p.put(hp.DARK, tooth)
            inner = smooth(4.7 - np.abs(p.x - x) * 1.25 - (p.y - y) * s, 0, 0.6) * smooth((p.y - y) * s, -0.4, 0)
            p.put((0.93, 0.74, 0.40) if s > 0 else (0.62, 0.43, 0.20), inner)
    ends = smooth(p.x, 84, 110) * (1 - smooth(p.x, 896, 922))
    p.put((1, 1, 1), hole * np.exp(-((p.y - 26.0) / 1.9) ** 2) * 0.42 * ends)           # відблиск скла
    p.put((1, 0.85, 1), hole * np.exp(-((p.y - 56.5) / 1.6) ** 2) * 0.13 * ends)
    for x, y in ((921, 17.6), (921, 62.4)):
        p.put((0.30, 0.19, 0.09), 1 - smooth(np.hypot(p.x - x, p.y - y), 1.5, 1.9))
        p.put((1.0, 0.92, 0.70), 1 - smooth(np.hypot(p.x - x + 0.4, p.y - y + 0.5), 0.5, 1.1))
    p.rim(SOCKET, 5.2, 1, 79)
    ds = p.dist(SOCKET)
    p.put((0.09, 0.03, 0.15), smooth(ds, 5.9, 6.2))
    return b.out(), p.out()


def liquid(colors=LIQUID):
    """Основа рідини: вертикальний перехід, розтягується по ширині."""
    p = hp.Pad(8, Y1 - Y0)
    p.put(hp.ramp(colors, p.y / p.h), np.ones_like(p.y))
    return p.out()


def front(colors=LIQUID):
    """Опукла передня кромка рідини з яскравим краєм."""
    p = hp.Pad(16, Y1 - Y0)
    c = p.h / 2
    edge = 10.5 * np.sqrt(np.clip(1 - ((p.y - c) / (c + 1)) ** 2, 0, 1))
    p.put(hp.ramp(colors, p.y / p.h), smooth(edge - p.x, 0, 0.5))
    p.put((1, 0.90, 1), np.exp(-((p.x - edge + 1.6) / 1.5) ** 2) * smooth(edge - p.x, 0, 0.5) * 0.95)
    return p.out()


def flow(w=320, seed=3):
    """Світлі струмені, що повторюються по горизонталі без шва."""
    p = hp.Pad(w, Y1 - Y0)
    rng = np.random.default_rng(seed)
    a = np.zeros_like(p.x)
    u = 2 * np.pi * p.x / w
    for _ in range(7):
        k1, k2 = rng.integers(1, 3), rng.integers(2, 5)
        f1, f2, f3 = rng.uniform(0, 6.28, 3)
        y = rng.uniform(5, p.h - 5) + 4.5 * np.sin(k1 * u + f1) + 2.0 * np.sin(k2 * u + f2)
        thick = 1.1 + 1.5 * (0.5 + 0.5 * np.sin(k1 * u + f3))
        a += np.exp(-((p.y - y) / thick) ** 2) * (0.5 + 0.5 * np.sin(u * k1 + f2)) ** 1.5 * rng.uniform(0.5, 1)
    p.put((1, 0.86, 1), np.clip(a, 0, 1) * smooth(p.y, 0, 5) * (1 - smooth(p.y, p.h - 5, p.h)))
    return p.out()


def bubble(n=16):
    p = hp.Pad(n, n)
    r = np.hypot(p.x - n / 2, p.y - n / 2)
    R = n / 2 - 1.5
    p.put((1, 0.88, 1), smooth(R - r, 0, 0.5) * (0.22 + 0.70 * np.exp(-((r - R + 1.1) / 1.0) ** 2)))
    p.put((1, 1, 1), 1 - smooth(np.hypot(p.x - n * 0.37, p.y - n * 0.35), 0.7, 1.7))
    return p.out()


def glow(n=128):
    p = hp.Pad(n, n)
    r = np.hypot(p.x - n / 2, p.y - n / 2) / (n / 2)
    p.put((1, 1, 1), np.clip(1 - r, 0, 1) ** 2.2)
    return p.out()


def facets(p, cx, cy, rx, ry):
    """Гранований ліловий кристал; середина спокійна й темніша, бо на ній число."""
    i = 0.56
    t, r, b, l = (cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)
    it, ir, ib, il = (cx, cy - ry * i), (cx + rx * i, cy), (cx, cy + ry * i), (cx - rx * i, cy)
    for poly, v in (((t, r, ir, it), 0.76), ((r, b, ib, ir), 0.28), ((b, l, il, ib), 0.46), ((l, t, it, il), 0.92)):
        p.put(hp.ramp(FACET, np.full_like(p.x, v)), smooth(p.dist(poly), -0.3, 0.1))
    d = p.dist((it, ir, ib, il))
    shade = np.clip(0.66 - 0.30 * (p.y - cy + ry * i) / (2 * ry * i), 0, 1)
    p.put(hp.ramp(FACET, shade), smooth(d, -0.3, 0.1))
    p.put((1, 0.85, 1), np.exp(-(d / 0.6) ** 2) * 0.55)
    p.put((1, 1, 1), (1 - smooth(np.hypot(p.x - cx + rx * 0.36, p.y - cy + ry * 0.44), 0.4, 2.2)) * 0.95)


def gem():
    p = hp.Pad(64, 66)
    facets(p, 32, 33, 29.5, 30.5)
    return p.out()


def icon():
    """Значок вартості на картах: той самий кристал у латунній оправі."""
    p = hp.Pad(64, 64)
    r = np.hypot((p.x - 32) / 32, (p.y - 32) / 32)
    p.put((0.72, 0.30, 1.0), np.clip(1 - r, 0, 1) ** 1.3 * 0.75)
    p.rim([(32, 4), (56, 32), (32, 60), (8, 32)], 4.0, 3, 61)
    facets(p, 32, 32, 18.2, 21.2)
    return p.out()


def main():
    out = Path(sys.argv[1])
    back, frame = tube()
    for name, im in {"back": back, "frame": frame, "liquid": liquid(), "front": front(), "flow": flow(), "bubble": bubble(),
                     "glow": glow(), "gem": gem(), "icon": icon()}.items():
        save(im, out / f"ui_energy_{name}.png")


if __name__ == "__main__":
    main()
