"""Малює екран результату бою: металеву табличку під заголовок і промені позаду.

Табличка в тому ж стилі, що й смужки здоров'я: латунна оправа, темний метал, кристали обох команд.
Промені сірі — відтінок (золотий, червоний, срібний) додає гра.
Запуск: python3 Tools/art/make_result.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from make_fx import noise, over, polar, save, smooth  # noqa: E402
from make_hp_bars import SCALE, Pad, gem, ramp  # noqa: E402


def plate(w=344, h=92):
    p = Pad(w, h)
    cy = h / 2
    body = [(40, 8), (w - 40, 8), (w - 14, cy), (w - 40, h - 8), (40, h - 8), (14, cy)]
    d = p.rim(body, 4.6, 8, h - 8)
    inside = smooth(d, 5.0, 5.3)
    iron = ramp([(0, (0.27, 0.32, 0.43)), (0.45, (0.17, 0.20, 0.29)), (1, (0.09, 0.10, 0.16))], np.clip((p.y - 12) / (h - 24), 0, 1))
    size = max(p.img.shape[:2])
    grain = noise(size, 26, np.random.default_rng(7), 5)[:p.img.shape[0], :p.img.shape[1], None]
    p.put(np.clip(iron * (0.86 + 0.28 * grain), 0, 1), inside)
    p.put((0, 0, 0.02), inside * (1 - smooth(d, 5.0, 11)) * 0.55)                          # тінь від оправи
    p.put((0.86, 0.66, 0.33), (1 - smooth(np.abs(d - 9.6), 0.25, 0.55)) * 0.75)            # тонка внутрішня лінія
    p.put((1, 1, 1), inside * np.exp(-((p.y - 17) / 3.2) ** 2) * 0.10)
    for x in (46, w - 46):                                                                 # заклепки
        for y in (12.2, h - 12.2):
            p.put((0.30, 0.19, 0.09), 1 - smooth(np.hypot(p.x - x, p.y - y), 1.6, 1.9))
            p.put((1.0, 0.92, 0.70), 1 - smooth(np.hypot(p.x - x + 0.4, p.y - y + 0.5), 0.5, 1.1))
    for x in (24, w - 24):                                                                 # гнізда кристалів
        p.rim([(x, cy - 24), (x + 22, cy), (x, cy + 24), (x - 22, cy)], 4.2, cy - 24, cy + 24)
    img = p.out()
    g = gem(36)
    for x, col in ((24, (0.35, 0.80, 1.0)), (w - 24, (1.0, 0.36, 0.28))):
        t = g.copy()
        t[..., :3] *= np.float32(col)
        y0, x0 = int(cy * SCALE - g.shape[0] / 2), int(x * SCALE - g.shape[1] / 2)
        part = img[y0:y0 + g.shape[0], x0:x0 + g.shape[1]]
        part[:] = over(part, t)
    return img


def rays(n=1024, count=16):
    """Широкі м'які промені, що повільно обертаються за заголовком."""
    _, _, r, a = polar(n)
    wave = 0.5 + 0.5 * np.cos(a * count)
    fan = smooth(wave, 0.35, 0.75) * (0.75 + 0.25 * np.cos(a * 5 + 1))
    fade = (1 - smooth(r, 0.25, 1.0)) * smooth(r, 0.0, 0.12)
    halo = np.exp(-(r / 0.42) ** 2)
    alpha = np.clip(fan * fade * 0.55 + halo * 0.45, 0, 1) * (1 - smooth(r, 0.85, 1.0))
    v = np.clip(0.78 + 0.22 * halo, 0, 1)
    return cv2.GaussianBlur(np.dstack([v, v, v, alpha]).astype(np.float32), (0, 0), 1.2)


def main():
    out = Path(sys.argv[1])
    save(plate(), out / "ui_result_plate.png")
    save(rays(), out / "ui_result_rays.png")


if __name__ == "__main__":
    main()
