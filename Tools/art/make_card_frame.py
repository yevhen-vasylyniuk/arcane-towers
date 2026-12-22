"""Малює рамку картки в руці: латунний обідок зі зрізаними кутами, усе всередині — картинка (без місця для назви).

Розмір 200×262, вікно 11 px від краю — ті самі числа, що в BuilderArenaScene.MakeCardView.
Запуск: python3 Tools/art/make_card_frame.py <куди>
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import make_hp_bars as hp  # noqa: E402
from make_fx import save, smooth  # noqa: E402

W, H = 200, 262


def chamfer(m, c):
    return [(m + c, m), (W - m - c, m), (W - m, m + c), (W - m, H - m - c), (W - m - c, H - m), (m + c, H - m), (m, H - m - c), (m, m + c)]


def frame():
    p = hp.Pad(W, H)
    d = p.rim(chamfer(3, 15), 6.4, 2, H - 2)
    p.cut(smooth(d, 7.2, 7.6))
    inside = smooth(d, 7.2, 7.6)
    p.put((0.02, 0.01, 0.05), inside * (1 - smooth(d, 7.4, 17)) * 0.50)                 # тінь від рамки на картинці
    p.put((0.02, 0.01, 0.05), inside * smooth(p.y, H * 0.62, H) * 0.42)                 # темніший низ
    p.put((0.98, 0.80, 0.46), np.exp(-((d - 9.6) / 0.55) ** 2) * 0.75)                  # тонка внутрішня лінія
    for x, y in ((W - 16, 16), (16, H - 16), (W - 16, H - 16)):                         # кристалики в кутах (зліва згори — вартість)
        q = [(x, y - 8), (x + 8, y), (x, y + 8), (x - 8, y)]
        e = p.dist(q)
        p.put(hp.DARK, smooth(e, -1.6, -1.1))
        p.put((0.86, 0.66, 0.33), smooth(e, -0.3, 0.1))
        p.put(np.where((p.x < x)[..., None], np.float32((0.62, 0.95, 1.0)), np.float32((0.20, 0.62, 0.90))), smooth(e, 1.5, 1.9))
    return p.out()


if __name__ == "__main__":
    save(frame(), Path(sys.argv[1]) / "ui_card_frame_hand.png")
