"""Вирізає персонажів із картинок на зеленому тлі й робить із них спрайти 512×512, сині та червоні.

Картинки звуться <юніт>[_back].jpeg. Зріст і місце ніг беруться з наявного спрайта, тож у грі розмір не змінюється.
Запуск: python3 Tools/art/straight_sprites.py <тека з картинками> <куди>
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from video_to_frames import NATIVE, UNITS, key, save, to_red  # noqa: E402


def sprite(path, old):
    """RGBA 512×512: персонаж того ж зросту, що й на старому спрайті, по центру, ноги на тій самій лінії."""
    pic = key(cv2.imread(str(path)))
    _, lab, stats, _ = cv2.connectedComponentsWithStats((pic[..., 3] > 0.3).astype(np.uint8))
    big = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    x, y, w, h = stats[big, :4]
    _, y0, _, y1 = Image.open(old).convert("RGBA").getbbox()
    k = (y1 - y0) / h
    if w * k > NATIVE - 8:
        k = (NATIVE - 8) / w
    core = np.float32([[k, 0, NATIVE / 2 - (x + w / 2) * k], [0, k, y1 - (y + h) * k]])
    # Зменшення в кілька разів: спершу розмити, щоб не було зубців.
    soft = cv2.GaussianBlur(pic, (0, 0), max(0.01, 0.42 / k))
    im = cv2.warpAffine(soft, core, (NATIVE, NATIVE), flags=cv2.INTER_LINEAR)
    a = im[..., 3]
    rgb = np.clip(im[..., :3] / np.maximum(a[..., None], 0.004), 0, 1) * (a[..., None] > 0.02)
    return np.dstack([rgb, np.clip((a - 0.05) / 0.95, 0, 1)])


def main():
    src, out = Path(sys.argv[1]), Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    for unit in ("knight", "archer", "golem", "imp", "drake"):
        for back in ("", "_back"):
            path = src / f"{unit}{back}.jpeg"
            if not path.exists():
                continue
            im = sprite(path, UNITS / f"{unit}_blue{back}.png")
            save(im, out / f"{unit}_blue{back}.png")
            save(np.dstack([to_red(im[..., :3].astype(np.float32)), im[..., 3]]), out / f"{unit}_red{back}.png")
            print(path.name)


if __name__ == "__main__":
    main()
