"""Малює логотип ARCANE TOWERS: латунний щит, металева табличка, кристали обох команд і об'ємні золоті літери.

Запуск: python3 Tools/art/make_logo.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import make_hp_bars as hp  # noqa: E402
from make_countdown import word  # noqa: E402
from make_fx import noise, over, save, smooth  # noqa: E402

hp.SCALE = 2
W, H = 920, 400
CX, CY = W / 2, 208
BLUE, RED, VIOLET = (0.35, 0.80, 1.0), (1.0, 0.36, 0.28), (0.80, 0.45, 1.0)


def iron(p, d, w, top, bottom, seed):
    """Темний метал усередині оправи: зерно, тінь від обідка, тонка латунна лінія."""
    inside = smooth(d, w, w + 0.4)
    base = hp.ramp([(0, (0.30, 0.35, 0.47)), (0.45, (0.17, 0.20, 0.29)), (1, (0.08, 0.09, 0.15))], np.clip((p.y - top) / (bottom - top), 0, 1))
    grain = noise(max(p.img.shape[:2]), 26, np.random.default_rng(seed), 5)[:p.img.shape[0], :p.img.shape[1], None]
    p.put(np.clip(base * (0.86 + 0.28 * grain), 0, 1), inside)
    p.put((0, 0, 0.02), inside * (1 - smooth(d, w, w + 12)) * 0.6)
    p.put((0.86, 0.66, 0.33), (1 - smooth(np.abs(d - w - 8), 0.5, 1.0)) * 0.8)


def stamp(img, pic, cx, cy, tint=None):
    """Кладе картинку центром у точку (cx, cy) інтерфейсу."""
    t = pic.copy()
    if tint is not None:
        t[..., :3] *= np.float32(tint)
    y0, x0 = int(cy * hp.SCALE - t.shape[0] / 2), int(cx * hp.SCALE - t.shape[1] / 2)
    ys, xs = max(0, -y0), max(0, -x0)
    ye, xe = min(t.shape[0], img.shape[0] - y0), min(t.shape[1], img.shape[1] - x0)
    part = img[y0 + ys:y0 + ye, x0 + xs:x0 + xe]
    part[:] = over(part, t[ys:ye, xs:xe])


def logo():
    p = hp.Pad(W, H)
    # Сяйво команд з боків.
    for x, col in ((170, (0.20, 0.68, 1.0)), (W - 170, (1.0, 0.34, 0.20))):
        r = np.hypot((p.x - x) / 168, (p.y - CY) / 176)
        p.put(col, np.clip(1 - r, 0, 1) ** 1.6 * 0.42)
    # Щит.
    shield = [(CX, 6), (CX + 176, 56), (CX + 176, 268), (CX, 394), (CX - 176, 268), (CX - 176, 56)]
    iron(p, p.rim(shield, 9, 6, 394), 9.4, 14, 380, 3)
    # Табличка.
    body = [(104, 96), (W - 104, 96), (W - 50, CY), (W - 104, 320), (104, 320), (50, CY)]
    iron(p, p.rim(body, 9, 94, 322), 9.4, 104, 312, 7)
    for x in (116, W - 116):
        for y in (104.5, 311.5):
            p.put((0.30, 0.19, 0.09), 1 - smooth(np.hypot(p.x - x, p.y - y), 2.6, 3.1))
            p.put((1.0, 0.92, 0.70), 1 - smooth(np.hypot(p.x - x + 0.7, p.y - y + 0.8), 0.8, 1.8))
    # Гнізда кристалів: команди з боків, магія вгорі.
    for x, y, a, b in ((66, CY, 46, 62), (W - 66, CY, 46, 62), (CX, 52, 30, 36)):
        p.rim([(x, y - b), (x + a, y), (x, y + b), (x - a, y)], 7.5, y - b, y + b)
    img = p.out()
    g = hp.gem(96)

    def crystal(x, y, w, h, col):
        stamp(img, cv2.resize(g, (int(w * 2), int(h * 2)), interpolation=cv2.INTER_AREA), x, y, col)

    crystal(66, CY, 70, 98, BLUE)
    crystal(W - 66, CY, 70, 98, RED)
    crystal(CX, 52, 40, 50, VIOLET)
    for text, y in (("ARCANE", 156), ("TOWERS", 270)):
        t = word(text, 214)
        stamp(img, t, CX, y + 8)
    return img


if __name__ == "__main__":
    save(logo(), Path(sys.argv[1]) / "logo.png")
