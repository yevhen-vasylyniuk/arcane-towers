"""Кадри 4-8 атаки лучника: він цілиться й стріляє рівно на глядача (або рівно від нього).

Пози намальовано окремо: archer_source/aim.png і aim_back.png (зелений фон, геометрія як у make_refs.py).
Стрілу, що летить уздовж погляду, видно як світло, яке росте й спалахує в мить пострілу (кадр 8).
Запуск: python3 Tools/art/archer_shot.py      (після video_to_frames.py і back_from_front.py)
"""
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from video_to_frames import CANVAS, UNITS, feather, key, save, to_red, transform  # noqa: E402

SOURCE = Path(__file__).parent / "archer_source"
# кадр: (сила світла, розмір світла, промені, зсув тіла вниз — віддача)
STEPS = {4: (0.25, 9, 0, 0), 5: (0.55, 12, 0, 0), 6: (0.8, 15, 0.15, 1), 7: (1.0, 19, 0.35, 1), 8: (1.0, 40, 1.0, 3)}


def light(size, power, rays, cx, cy):
    """Блакитне світло з білою серединою; промені — хрестом. RGBA з множеною прозорістю."""
    y, x = np.mgrid[0:CANVAS * 2, 0:CANVAS * 2].astype(np.float32)
    x, y = (x - cx) / (size * 2), (y - cy) / (size * 2)
    r = np.sqrt(x * x + y * y)
    a = np.exp(-(r ** 1.5) * 1.5)
    star = np.exp(-np.abs(y) * 9 - np.abs(x) * 0.9) + np.exp(-np.abs(x) * 9 - np.abs(y) * 0.9)
    a = np.clip(a + star * rays, 0, 1) * power
    white = np.clip(1.25 - r * 1.6, 0, 1)[..., None]
    col = np.float32([0.25, 0.85, 1.0]) * (1 - white) + white
    return np.dstack([col * a[..., None], a]).astype(np.float32)


def build(back):
    name = "archer_back" if back else "archer"
    m = transform(name)
    pose = cv2.warpAffine(key(cv2.imread(str(SOURCE / ("aim_back.png" if back else "aim.png")))), m, (CANVAS * 2, CANVAS * 2))
    # Спереду світло на вістрі стріли біля руки з луком, ззаду — попереду лучника, за каптуром.
    spot = m @ np.float32([632 if back else 662, 262 if back else 303, 1])
    suffix = "_back" if back else ""
    for i, (power, size, rays, kick) in STEPS.items():
        body = np.roll(pose, kick * 2, 0)
        glow = light(size * (1.5 if back else 1), power, rays, *spot)
        top, low = (body, glow) if back else (glow, body)
        im = cv2.resize(top + low * (1 - top[..., 3:]), (CANVAS, CANVAS), interpolation=cv2.INTER_AREA)
        a = im[..., 3]
        rgb = np.clip(im[..., :3] / np.maximum(a[..., None], 0.004), 0, 1) * (a[..., None] > 0.004)
        a = np.clip((a - 0.03) / 0.97, 0, 1) * feather()
        save(np.dstack([rgb, a]), UNITS / "Anim" / f"archer_blue{suffix}_attack_{i}.png")
        save(np.dstack([to_red(rgb.astype(np.float32)), a]), UNITS / "Anim" / f"archer_red{suffix}_attack_{i}.png")


if __name__ == "__main__":
    build(False)
    build(True)
