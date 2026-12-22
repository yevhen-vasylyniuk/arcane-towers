"""Перетворює відео юнітів (зелений фон) на кадри анімації гри, сині й червоні.

Запуск: python3 Tools/art/video_to_frames.py <тека з відео> <куди> [юніт ...]
Відео звуться <юніт>[_back].mp4 і зроблені з картинок make_refs.py, тож положення персонажа відоме:
кадр переноситься точно в координати спрайта 512×512. Полотно ширше за спрайт (768 у тих самих
координатах), щоб зброя та спалахи не обрізалися, і зменшене до 480 px (62.5 px на одиницю).
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

UNITS = Path(__file__).resolve().parents[2] / "Assets" / "Art" / "Units"
VW, VH = 1280, 720
NATIVE, PAD, CANVAS = 512, 128, 480
IDLE_FRAMES = 12

# ходьба: (перший кадр циклу, довжина циклу, скільки кадрів узяти);
# атака: кадри відео, удар — рівно посередині списку (див. UnitAnimator.ImpactFrame);
# спокій: відрізок після атаки, де юніт стоїть; у грі програється туди й назад.
CLIPS = {
    "knight": ((41, 29, 16), [120, 124, 127, 130, 134, 156, 160, 163, 166, 168, 171, 174, 178, 182, 186, 190], (193, 228)),
    "knight_back": ((58, 36, 16), [121, 124, 127, 129, 131, 133, 154, 155, 157, 159, 161, 164, 168, 173, 178, 183], (190, 236)),
    "archer": ((54, 35, 16), [122, 127, 130, 134, 139, 144, 150, 160, 167, 169, 171, 174, 177, 181, 185, 190], (193, 226)),
    "archer_back": ((45, 32, 16), [124, 128, 132, 142, 146, 150, 155, 166, 173, 175, 177, 179, 182, 186, 190, 195], (200, 239)),
    "golem": ((56, 29, 20), [122, 126, 129, 132, 136, 140, 148, 160, 163, 165, 168, 171, 175, 180, 185, 190], (196, 235)),
    "golem_back": ((44, 48, 20), [126, 131, 134, 137, 140, 145, 157, 166, 169, 171, 173, 176, 179, 183, 188, 193], (204, 239)),
    "imp": ((83, 23, 14), [137, 140, 143, 145, 147, 149, 151, 152, 154, 156, 158, 160, 162, 164, 167, 171], (190, 223)),
    "imp_back": ((18, 23, 14), [129, 132, 134, 136, 140, 148, 154, 155, 157, 159, 161, 163, 166, 169, 173, 178], (195, 235)),
}


def transform(name):
    """Матриця «відео → полотно подвійного розміру» за геометрією make_refs.py."""
    unit = name.replace("_back", "")
    suffix = "_back" if name.endswith("_back") else ""
    x0, y0, x1, y1 = Image.open(UNITS / f"{unit}_blue{suffix}.png").convert("RGBA").getbbox()
    target = 330 if unit == "drake" else 400
    k = target / (y1 - y0)
    left = (VW - round((x1 - x0) * k)) // 2
    top = (VH - target) // 2 if unit == "drake" else VH - target - 90
    s = CANVAS * 2 / (NATIVE + 2 * PAD)
    return np.float32([[s / k, 0, s * (x0 + PAD - left / k)], [0, s / k, s * (y0 + PAD - top / k)]])


def key(frame):
    """Прибирає зелений фон. Повертає RGBA float 0..1 із множеною прозорістю."""
    f = frame[..., ::-1].astype(np.float32) / 255
    border = np.concatenate([f[:12].reshape(-1, 3), f[-12:].reshape(-1, 3)])
    bg = np.median(border, 0)
    r, g, b = f[..., 0], f[..., 1], f[..., 2]
    spill = (g - np.maximum(r, b)) / (bg[1] - max(bg[0], bg[2]))
    a = 1 - np.clip((spill - 0.08) / (0.88 - 0.08), 0, 1)
    col = (f - (1 - a[..., None]) * bg) / np.maximum(a[..., None], 0.05)
    col = np.clip(col, 0, 1)
    col[..., 1] = np.minimum(col[..., 1], np.maximum(col[..., 0], col[..., 2]))
    return np.dstack([col * a[..., None], a])


def feather():
    """М'який край полотна: спалах, ширший за полотно, згасає, а не обривається."""
    ramp = np.clip(np.minimum(np.arange(CANVAS), np.arange(CANVAS)[::-1]) / 28, 0, 1)
    ramp = ramp * ramp * (3 - 2 * ramp)
    return np.minimum.outer(ramp, ramp).astype(np.float32)


def to_red(rgb):
    """Синє → червоне з тими самими насиченістю та яскравістю (як у наявних червоних спрайтах)."""
    hsv = cv2.cvtColor(rgb.astype(np.float32), cv2.COLOR_RGB2HSV)   # H 0..360
    h, s = hsv[..., 0], hsv[..., 1]
    w = np.clip((h - 150) / 14, 0, 1) * np.clip((285 - h) / 20, 0, 1) * np.clip((s - 0.05) / 0.1, 0, 1)
    hsv[..., 0] = (7 + (h - 198) * 0.3) % 360
    red = cv2.cvtColor(hsv, cv2.COLOR_HSV2RGB)
    return rgb + (red - rgb) * w[..., None]


def save(rgba, path):
    Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def convert(job):
    name, videos, out = job
    cap = cv2.VideoCapture(str(videos / f"{name}.mp4"))
    frames = []
    while True:
        ok, f = cap.read()
        if not ok:
            break
        frames.append(f)
    (start, period, count), attack, (rest, rest_end) = CLIPS[name]
    picks = {"walk": [start + int(round(i * period / count)) for i in range(count)], "attack": attack,
             "idle": [int(round(x)) for x in np.linspace(rest, rest_end, IDLE_FRAMES)]}
    m, edge = transform(name), feather()
    unit, back = name.replace("_back", ""), "_back" if name.endswith("_back") else ""
    for anim, idx in picks.items():
        for team in ("blue", "red"):
            for old in out.glob(f"{unit}_{team}{back}_{anim}_*.png"):
                old.unlink()
        for i, n in enumerate(idx):
            big = cv2.warpAffine(key(frames[n]), m, (CANVAS * 2, CANVAS * 2), flags=cv2.INTER_LINEAR)
            im = cv2.resize(big, (CANVAS, CANVAS), interpolation=cv2.INTER_AREA)
            a = im[..., 3]
            rgb = np.where(a[..., None] > 0.004, im[..., :3] / np.maximum(a[..., None], 0.004), 0)
            a = np.clip((a - 0.05) / 0.95, 0, 1) * edge
            rgb = np.clip(rgb, 0, 1) * (a[..., None] > 0)
            save(np.dstack([rgb, a]), out / f"{unit}_blue{back}_{anim}_{i}.png")
            save(np.dstack([to_red(rgb) * (a[..., None] > 0), a]), out / f"{unit}_red{back}_{anim}_{i}.png")
    return name, len(picks["walk"]), len(attack)


def main():
    videos, out = Path(sys.argv[1]), Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    names = [n for n in CLIPS if not sys.argv[3:] or n.replace("_back", "") in sys.argv[3:]]
    with ProcessPoolExecutor(4) as pool:
        for res in pool.map(convert, [(n, videos, out) for n in names]):
            print(*res)


if __name__ == "__main__":
    main()
