"""Малює смужку завантаження: колба з синьою рідиною між кристалами обох команд, і затемнення низу екрана.

Розміри ті самі, що в BuilderLoadingScene (900×84, рідина від 72 до 842). Течія й бульбашки — спільні зі смужкою енергії.
Запуск: python3 Tools/art/make_loading.py <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import make_energy_bar as eb  # noqa: E402
from make_energy_bar import hp  # noqa: E402
from make_fx import over, save, smooth  # noqa: E402

W, H, MID = 900, 84, 42
BODY = [(42, 17), (W - 42, 17), (W - 42, 67), (42, 67)]
BLUE = [(0.0, (0.72, 0.97, 1.0)), (0.16, (0.45, 0.88, 1.0)), (0.45, (0.16, 0.62, 0.96)), (0.78, (0.07, 0.34, 0.78)), (1.0, (0.03, 0.17, 0.50))]


def tube():
    b = hp.Pad(W, H)
    hp.channel(b, (smooth(b.dist(BODY), 3.0, 3.4), (b.y - 21) / 42))
    p = hp.Pad(W, H)
    d = p.rim(BODY, 4.6, 16, 68)
    hole = smooth(d, 5.3, 5.6)
    p.cut(hole)
    p.put((0, 0, 0), hole * (1 - smooth(d, 5.4, 9.0)) * 0.42)
    ends = smooth(p.x, 84, 110) * (1 - smooth(p.x, W - 110, W - 84))
    p.put((1, 1, 1), hole * np.exp(-((p.y - 28.0) / 1.9) ** 2) * 0.42 * ends)
    p.put((0.85, 0.97, 1), hole * np.exp(-((p.y - 58.5) / 1.6) ** 2) * 0.13 * ends)
    for x in (42, W - 42):
        p.rim([(x, 2), (x + 38, MID), (x, H - 2), (x - 38, MID)], 5.6, 1, H - 1)
    img = p.out()
    g = cv2.resize(hp.gem(80), (int(62 * hp.SCALE), int(66 * hp.SCALE)), interpolation=cv2.INTER_AREA)
    for x, col in ((42, (0.35, 0.80, 1.0)), (W - 42, (1.0, 0.36, 0.28))):
        t = g.copy()
        t[..., :3] *= np.float32(col)
        y0, x0 = int(MID * hp.SCALE - g.shape[0] / 2), int(x * hp.SCALE - g.shape[1] / 2)
        part = img[y0:y0 + g.shape[0], x0:x0 + g.shape[1]]
        part[:] = over(part, t)
    return b.out(), img


def shade(n=256):
    """Плавне затемнення знизу, щоб текст читався на малюнку."""
    a = smooth(np.linspace(0, 1, n, dtype=np.float32)[:, None], 0, 0.75) * 0.86
    return np.dstack([np.full((n, 8, 3), (0.02, 0.025, 0.06), np.float32), np.repeat(a, 8, 1)]).astype(np.float32)


if __name__ == "__main__":
    out = Path(sys.argv[1])
    back, frame = tube()
    for name, im in {"back": back, "frame": frame, "liquid": eb.liquid(BLUE), "front": eb.front(BLUE), "shade": shade()}.items():
        save(im, out / f"ui_loading_{name}.png")
