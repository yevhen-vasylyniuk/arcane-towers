"""Малює смужки здоров'я: латунна оправа, темний жолоб, гранований кристал команди.

Заливка й кристал сірі — колір команди додає гра (HealthBar). Відступи жолоба ті самі, що в BuilderPrefabs.MakeWorldBar.
Запуск: python3 Tools/art/make_hp_bars.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from make_fx import over, rgba, save, smooth  # noqa: E402

SCALE = 3                    # пікселів текстури на піксель інтерфейсу
SS = 4

BRASS = [(0.0, (0.99, 0.90, 0.66)), (0.30, (0.86, 0.66, 0.33)), (0.62, (0.58, 0.41, 0.19)), (1.0, (0.33, 0.21, 0.10))]
DARK = (0.075, 0.075, 0.11)


def ramp(stops, t):
    ks = [s[0] for s in stops]
    return np.dstack([np.interp(t, ks, [s[1][c] for s in stops]) for c in range(3)]).astype(np.float32)


class Pad:
    """Полотно w×h пікселів інтерфейсу; фігури задаються в цих самих пікселях."""

    def __init__(self, w, h):
        self.w, self.h, self.k = w, h, SCALE * SS
        self.img = np.zeros((h * self.k, w * self.k, 4), np.float32)
        self.y, self.x = np.mgrid[0:h * self.k, 0:w * self.k].astype(np.float32) / self.k

    def dist(self, poly):
        """Відстань до межі (додатна всередині), у пікселях інтерфейсу."""
        m = np.zeros(self.img.shape[:2], np.uint8)
        cv2.fillPoly(m, [np.int32(np.float32(poly) * self.k)], 1)
        return (cv2.distanceTransform(m, cv2.DIST_L2, 5) - cv2.distanceTransform(1 - m, cv2.DIST_L2, 5)) / self.k

    def put(self, rgb, a):
        self.img = over(self.img, np.dstack([np.broadcast_to(np.float32(rgb), a.shape + (3,)), a]).astype(np.float32))

    def rim(self, poly, width, top, bottom):
        """Латунний обідок зі скосом: світлий згори, темний знизу, з темним контуром по обидва боки."""
        d = self.dist(poly)
        self.put((0, 0, 0), smooth(self.dist(np.float32(poly) + (0, 1.6)), -2.2, 0.6) * 0.45)
        self.put(DARK, smooth(d, -1.3, -0.9))
        gy, gx = np.gradient(cv2.GaussianBlur(np.clip(d, 0, width), (0, 0), self.k * 0.35))
        bevel = np.clip((gy * 0.9 + gx * 0.45) * self.k, -1, 1)
        t = np.clip((self.y - top) / (bottom - top), 0, 1)
        metal = ramp(BRASS, t) * (0.86 + 0.34 * bevel)[..., None]
        shine = np.exp(-((d - width * 0.45) / 0.45) ** 2)[..., None] * np.clip(1.15 - 1.3 * t, 0, 1)[..., None]
        self.put(np.clip(metal + shine * 0.35, 0, 1), smooth(d, -0.2, 0.2))
        self.put(DARK, smooth(d, width - 0.2, width + 0.2))
        return d

    def cut(self, a):
        """Прозорий отвір (під ним видно заливку)."""
        self.img[..., 3] *= 1 - a

    def out(self):
        im = self.img.copy()
        im[..., :3] *= im[..., 3:]
        im = cv2.resize(im, (self.w * SCALE, self.h * SCALE), interpolation=cv2.INTER_AREA)
        im[..., :3] /= np.maximum(im[..., 3:], 1e-4)
        return im


def channel(p, d):
    """Темний жолоб із тінню згори."""
    img = ramp([(0, (0.03, 0.03, 0.05)), (0.35, (0.075, 0.08, 0.115)), (1, (0.13, 0.14, 0.19))], np.clip(d[1], 0, 1))
    p.put(img, d[0])


def fill(w, h, poly):
    """Сіра заливка-рідина: світла смуга згори, темніший низ."""
    p = Pad(w, h)
    d = p.dist(poly)
    t = p.y / h
    v = np.interp(t, [0, 0.14, 0.40, 0.46, 0.80, 1], [0.86, 1.0, 0.92, 0.72, 0.60, 0.44])
    v = v * (0.80 + 0.20 * smooth(d, 0, 2.2))
    p.put(np.dstack([v, v, v]), smooth(d, -0.15, 0.15))
    return p.out()


def tower_bar(w=200, h=52):
    p = Pad(w, h)
    body = [(26, 10), (186, 10), (197, 26), (186, 42), (26, 42)]
    d = p.rim(body, 4.2, 9, 43)
    hole = smooth(d, 4.9, 5.2)
    p.cut(hole)
    glass = hole * (np.exp(-((p.y - 17.2) / 1.5) ** 2) * 0.30) * smooth(p.x, 40, 60) * (1 - smooth(p.x, 176, 188))
    p.put((1, 1, 1), glass)
    p.put((0, 0, 0), hole * (1 - smooth(d, 5.0, 7.6)) * 0.42)                       # тінь від оправи
    for i in range(1, 4):                                                           # поділки по чверті
        x = 40 + (191 - 40) * i / 4
        p.put((0.02, 0.02, 0.04), hole * smooth(0.75 - np.abs(p.x - x), 0, 0.3) * 0.45)
    # заклепки на кінцях
    for x, y in ((183.5, 12.4), (183.5, 39.6)):
        r = np.hypot(p.x - x, p.y - y)
        p.put((0.30, 0.19, 0.09), 1 - smooth(r, 1.5, 1.8))
        p.put((1.0, 0.92, 0.70), 1 - smooth(np.hypot(p.x - x + 0.4, p.y - y + 0.5), 0.5, 1.0))
    # гніздо кристала
    p.rim([(25, 1.5), (48, 26), (25, 50.5), (2, 26)], 4.4, 1, 51)
    frame = p.out()

    b = Pad(w, h)
    db = b.dist(body)
    channel(b, (smooth(db, 3.0, 3.4), (b.y - 14) / 24))
    f = fill(w, h, [(30, 14.2), (184, 14.2), (192, 26), (184, 37.8), (30, 37.8)])
    x0, x1 = 40 * SCALE, 192 * SCALE                                                 # лише жолоб: 40..192 × 14..38
    y0, y1 = 14 * SCALE, 38 * SCALE
    return b.out(), frame, f[y0:y1, x0:x1]


def gem(n=36):
    """Гранований кристал сірим (колір команди множиться)."""
    p = Pad(n, n)
    c = n / 2
    r = n / 2 - 1
    top, right, bot, left = (c, c - r), (c + r * 0.94, c), (c, c + r), (c - r * 0.94, c)
    i = 0.46
    it, ir, ib, il = (c, c - r * i), (c + r * i * 0.94, c), (c, c + r * i), (c - r * i * 0.94, c)
    for poly, v in (((top, right, ir, it), 0.78), ((right, bot, ib, ir), 0.40), ((bot, left, il, ib), 0.54), ((left, top, it, il), 1.0),
                    ((it, ir, ib, il), 0.86)):
        d = p.dist(poly)
        p.put((v, v, v), smooth(d, -0.25, 0.1))
    d = p.dist((it, ir, ib, il))
    p.put((1, 1, 1), smooth(d, 0, 4) * 0.5)
    p.put((1, 1, 1), (1 - smooth(np.hypot(p.x - c + r * 0.36, p.y - c + r * 0.42), 0.4, 2.4)) * 0.95)
    return p.out()


def unit_bar(w=88, h=16):
    p = Pad(w, h)
    body = [(5, 2), (w - 5, 2), (w - 1.5, h / 2), (w - 5, h - 2), (5, h - 2), (1.5, h / 2)]
    d = p.dist(body)
    p.put((0, 0, 0), smooth(p.dist(np.float32(body) + (0, 0.8)), -1.4, 0.4) * 0.5)
    p.put(DARK, smooth(d, -0.8, -0.4))
    t = np.clip((p.y - 2) / (h - 4), 0, 1)
    p.put(ramp(BRASS, t * 0.85), smooth(d, -0.1, 0.2))
    p.put(DARK, smooth(d, 1.2, 1.5))
    p.cut(smooth(d, 1.9, 2.1))
    frame = p.out()
    b = Pad(w, h)
    channel(b, (smooth(b.dist(body), 1.0, 1.3), (b.y - 3) / (h - 6)))
    f = fill(w, h, [(6, 4), (w - 6, 4), (w - 3.5, h / 2), (w - 6, h - 4), (6, h - 4), (3.5, h / 2)])
    return b.out(), frame, f[4 * SCALE:(h - 4) * SCALE, 3 * SCALE:(w - 3) * SCALE]


def main():
    out = Path(sys.argv[1])
    for name, (back, frame, bar) in {"hp_tower": tower_bar(), "hp_unit": unit_bar()}.items():
        save(back, out / f"ui_{name}_back.png")
        save(frame, out / f"ui_{name}_frame.png")
        save(bar, out / f"ui_{name}_fill.png")
    save(gem(), out / "ui_hp_gem.png")


if __name__ == "__main__":
    main()
