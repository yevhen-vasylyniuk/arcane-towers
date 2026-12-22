"""Малює відлік перед боєм: цифри 3, 2, 1, напис «БІЙ!» і спалах позаду.

Літери власні, у формі логотипа гри: товсті, із засічками, золоті, з темною обводкою та об'ємним краєм.
Запуск: python3 Tools/art/make_countdown.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from make_fx import noise, over, polar, save, smooth  # noqa: E402

SS = 3
DARK = (0.055, 0.06, 0.11)

# Літери в умовних одиницях: висота великої літери 100. (ширина, контури, отвори)
L_STEM = [(0, 0), (42, 0), (42, 18), (36, 22), (36, 100), (0, 100), (0, 80), (8, 76), (8, 24), (0, 20)]
GLYPHS = {
    "Б": (84, [[(0, 0), (76, 0), (80, 30), (66, 30), (61, 21), (37, 21), (37, 38), (62, 38), (77, 45), (84, 58), (84, 80), (77, 93),
                (62, 100), (0, 100), (0, 80), (9, 76), (9, 24), (0, 20)]],
          [[(37, 57), (50, 57), (56, 62), (56, 76), (50, 81), (37, 81)]]),
    "І": (46, [[(0, 0), (46, 0), (46, 20), (37, 24), (37, 76), (46, 80), (46, 100), (0, 100), (0, 80), (9, 76), (9, 24), (0, 20)]], []),
    "Й": (96, [L_STEM, [(96 - x, 100 - y) for x, y in L_STEM], [(30, 92), (30, 56), (66, 8), (66, 44)],
               [(22, -32), (39, -32), (43, -24), (53, -24), (57, -32), (74, -32), (67, -15), (58, -9), (38, -9), (29, -15)]], []),
    "!": (36, [[(2, 0), (34, 0), (25, 63), (11, 63)], [(18, 68), (35, 84), (18, 100), (1, 84)]], []),
    "1": (62, [[(20, 0), (46, 0), (46, 76), (61, 80), (61, 100), (1, 100), (1, 80), (17, 76), (17, 32), (2, 37), (0, 18)]], []),
    "2": (80, [[(3, 14), (18, 0), (62, 0), (78, 13), (78, 42), (70, 54), (42, 77), (60, 77), (64, 67), (80, 67), (78, 100), (0, 100),
                (0, 77), (46, 43), (50, 37), (50, 26), (45, 21), (33, 21), (28, 26), (28, 37), (3, 37)]], []),
    "3": (78, [[(3, 13), (17, 0), (61, 0), (76, 12), (76, 38), (66, 49), (78, 60), (78, 87), (63, 100), (15, 100), (0, 87), (0, 63),
                (25, 63), (25, 74), (30, 79), (46, 79), (51, 74), (51, 64), (46, 59), (27, 59), (27, 40), (44, 40), (49, 36),
                (49, 26), (45, 21), (32, 21), (27, 26), (27, 35), (3, 35)]], []),
}


def shift(m, dy):
    return cv2.warpAffine(m, np.float32([[1, 0, 0], [0, 1, dy]]), (m.shape[1], m.shape[0]))


def word(text, cap, gap=9):
    """Напис: cap — висота великої літери в пікселях."""
    k = cap / 100 * SS
    pad, top = 26, (34 if "Й" in text else 0) + 24
    width = sum(GLYPHS[c][0] for c in text) + gap * (len(text) - 1)
    # Розмір готової картинки кратний цілому, щоб зменшення було точним.
    w, h = int((width + 2 * pad) * cap / 100), int((top + 100 + 40) * cap / 100)
    W, H = w * SS, h * SS
    m = np.zeros((H, W), np.uint8)
    x = pad
    for c in text:
        adv, polys, holes = GLYPHS[c]
        for group, v in ((polys, 255), (holes, 0)):
            for p in group:
                cv2.fillPoly(m, [np.int32((np.float32(p) + (x, top)) * k)], v)
        x += adv + gap
    m = cv2.GaussianBlur(m, (0, 0), 1.5 * k)                       # трохи скруглити кути
    m = (m > 127).astype(np.uint8)
    d = cv2.distanceTransform(m, cv2.DIST_L2, 5) / k              # у тих самих одиницях
    out = cv2.distanceTransform(1 - m, cv2.DIST_L2, 5) / k

    # Об'єм: літера, протягнута вниз.
    depth = 8
    ext = m.copy()
    for i in range(1, int(depth * k) + 1, 2):
        ext |= shift(m, i)
    ext |= shift(m, int(depth * k))
    ext_out = cv2.distanceTransform(1 - ext, cv2.DIST_L2, 5) / k

    # Дрібні просвіти всередині літер просто темні, без латунного обідка.
    _, lab, stats, _ = cv2.connectedComponentsWithStats((ext_out >= 3.5).astype(np.uint8))
    small = np.isin(lab, [i for i in range(1, len(stats)) if stats[i, cv2.CC_STAT_AREA] < 260 * k * k])
    small = cv2.dilate(small.astype(np.uint8), np.ones((3, 3), np.uint8), iterations=int(3.5 * k)) * (1 - ext)

    img = np.zeros((H, W, 4), np.float32)

    def put(rgb, a):
        nonlocal img
        rgb = np.broadcast_to(np.float32(rgb), (H, W, 3))
        img = over(img, np.dstack([rgb, a]).astype(np.float32))

    put((0, 0, 0.02), cv2.GaussianBlur(shift((ext_out < 6).astype(np.float32), int(5 * k)), (0, 0), 5 * k) * 0.6)
    aa = 0.5 / k * SS / 2
    put(DARK, 1 - smooth(ext_out, 7 - aa, 7 + aa))
    put(DARK, small.astype(np.float32))
    put((0.80, 0.61, 0.30), (1 - smooth(np.abs(ext_out - 5.0), 0.7, 1.0 + aa)) * (1 - small))          # тонкий латунний обідок
    y = (np.arange(H, dtype=np.float32)[:, None] / k - top) / 100
    side = np.dstack([np.interp(y, [0, 1.08], [a, b]) for a, b in ((0.62, 0.40), (0.38, 0.20), (0.13, 0.07))])
    put(np.broadcast_to(side, (H, W, 3)), ext.astype(np.float32))
    put((0.16, 0.08, 0.04), (1 - smooth(out, 0.9 - aa, 0.9 + aa)) * ext)                 # лінія між гранню й боком

    # Лице: золотий перехід, скошені грані й рівна середина.
    t = np.clip(y, -0.32, 1)
    face = np.dstack([np.interp(t, [-0.32, 0.0, 0.47, 0.53, 1.0], c) for c in
                      ((1.0, 1.0, 1.0, 0.95, 0.99), (0.95, 0.93, 0.80, 0.66, 0.80), (0.72, 0.66, 0.40, 0.24, 0.42))])
    face = np.broadcast_to(face, (H, W, 3)).copy()
    bevel = 6.0
    hgt = cv2.GaussianBlur(np.clip(d, 0, bevel), (0, 0), 0.35 * k)
    gy, gx = np.gradient(hgt * k)
    light = np.clip(gy * 0.85 + gx * 0.5, -1, 1)[..., None]
    face = np.where(light > 0, face + (1 - face) * light * 0.75, face * (1 + light * 0.48) + np.float32((0.02, 0, 0)) * -light)
    grain = noise(max(H, W), 90, np.random.default_rng(4))[:H, :W, None] - 0.5
    face = np.clip(face * (1 + grain * 0.10), 0, 1)
    put(face, m.astype(np.float32))
    edge = np.exp(-((d - bevel) / 0.55) ** 2) * (1 - smooth(y, 0.1, 0.75)) * m           # блик на зламі грані
    put((1, 1, 0.93), edge * 0.55)

    img[..., :3] *= img[..., 3:]
    img = cv2.resize(img, (w, h), interpolation=cv2.INTER_AREA)
    img[..., :3] /= np.maximum(img[..., 3:], 1e-4)
    return img


def burst(n=768):
    """Спалах позаду: промені, зліва сині, справа червоні, у центрі біле сяйво."""
    x, y, r, a = polar(n)
    rng = np.random.default_rng(11)
    rays = np.zeros_like(r)
    for i in range(26):
        c = (i + rng.uniform(-0.3, 0.3)) / 26 * 2 * np.pi
        wide, length = rng.uniform(0.035, 0.09), rng.uniform(0.6, 0.98)
        da = np.abs(np.angle(np.exp(1j * (a - c))))
        rays = np.maximum(rays, (1 - smooth(da / wide, 0.35, 1)) * (1 - smooth(r / length, 0.25, 1)) * rng.uniform(0.6, 1))
    halo = np.exp(-(r / 0.40) ** 2)
    alpha = np.clip(rays * 0.62 + halo * 0.62, 0, 1) * (1 - smooth(r, 0.8, 1.0))
    side = smooth(x, -0.22, 0.22)[..., None]
    col = np.float32((0.22, 0.66, 1.0)) * (1 - side) + np.float32((1.0, 0.36, 0.20)) * side
    core = np.exp(-(r / 0.30) ** 2)[..., None]
    return np.dstack([col * (1 - core * 0.75) + np.float32((1, 0.95, 0.8)) * core * 0.75, alpha]).astype(np.float32)


def main():
    out = Path(sys.argv[1])
    for c in "123":
        save(word(c, 330), out / f"ui_count_{c}.png")
    save(word("БІЙ!", 262), out / "ui_count_go.png")
    save(burst(), out / "ui_count_burst.png")


if __name__ == "__main__":
    main()
