"""Прибирає прямокутний обріз сяйва по краях спрайтів: напівпрозорі пікселі біля краю плавно згасають,
непрозорі (сама будівля, кристал) не змінюються. Запуск: python3 Tools/art/soften_edges.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ART = Path(__file__).resolve().parents[2] / "Assets" / "Art"
FILES = {"Buildings/tower_blue.png": 90, "Buildings/tower_red.png": 90, "Buildings/fortress_blue.png": 90,
         "Buildings/fortress_red.png": 90, "FX/fx_fireball.png": 16, "FX/fx_arrow.png": 10}

for name, width in FILES.items():
    im = np.array(Image.open(ART / name).convert("RGBA")).astype(np.float32)
    h, w = im.shape[:2]
    a = im[..., 3]
    y, x = np.mgrid[0:h, 0:w]
    ramp = np.clip(np.minimum.reduce([x, y, w - 1 - x, h - 1 - y]) / width, 0, 1)
    ramp = ramp * ramp * (3 - 2 * ramp)
    solid = np.clip((a - 110) / 90, 0, 1)
    im[..., 3] = a * (ramp + (1 - ramp) * solid)
    Image.fromarray((im + 0.5).clip(0, 255).astype(np.uint8), "RGBA").save(ART / name, optimize=True)
    print(name, "край:", im[0, :, 3].max())
