"""Генерує графіку «живої» арени з фону Assets/Art/Arena/arena_bg.png.

  arena_river_mask.png   — маска води (лише видима вода, без мостів і каміння) для SpriteMask
  arena_water_flow_a.png — тонкі світлі струмені, безшовні по горизонталі (рухаються швидше)
  arena_water_flow_b.png — м'які широкі відблиски, безшовні по горизонталі (рухаються повільніше)
  fx_cloud_shadow.png    — м'яка тінь хмари

Також друкує центри кристалів-маркерів на краях арени (у світових координатах),
їх переносять у BuilderArenaScene.CrystalGlows.

Запуск: python3 Tools/generate_ambience.py   (потрібні numpy, scipy, Pillow)
"""
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Assets" / "Art"
BAND_Y0, BAND_Y1 = 770, 990          # смуга річки у пікселях фону (1080×1920)
W = 1080
BH = BAND_Y1 - BAND_Y0


def water_mask(bg):
    r, g, b = bg[..., 0], bg[..., 1], bg[..., 2]
    w = (b > r + 40) & (g > r + 30) & (b > 90)
    w[:700] = False
    w[1050:] = False
    w = ndimage.binary_opening(w, iterations=2)
    w = ndimage.binary_closing(w, iterations=4)
    lab, n = ndimage.label(w)
    sizes = ndimage.sum(w, lab, range(1, n + 1))
    w = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s > 3000])
    w = ndimage.binary_fill_holes(w)
    # до самого краю екрана: перші й останні пікселі копіюємо з сусідніх
    w[:, :12] = w[:, 12:13]
    w[:, -12:] = w[:, -13:-12]
    return ndimage.binary_erosion(w, iterations=2)


def wrap_draw(draw_fn, size):
    """Малює фігуру тричі (x-W, x, x+W), щоб текстура була безшовною по горизонталі."""
    img = Image.new("L", size, 0)
    d = ImageDraw.Draw(img)
    for dx in (-size[0], 0, size[0]):
        draw_fn(d, dx)
    return img


def flow_a(rnd):
    alpha = Image.new("L", (W, BH), 0)
    for _ in range(70):
        x0 = rnd.uniform(0, W)
        y0 = rnd.uniform(20, BH - 20)
        length = rnd.uniform(50, 170)
        amp = rnd.uniform(1.5, 5)
        ph = rnd.uniform(0, 6.28)
        width = rnd.choice([2, 2, 3, 3, 4])
        peak = rnd.uniform(110, 230)

        def fn(d, dx, x0=x0, y0=y0, length=length, amp=amp, ph=ph, width=width, peak=peak):
            steps = int(length / 3)
            for i in range(steps):
                t = i / steps
                k = math.sin(t * math.pi) ** 1.5          # тонші кінці
                xa = x0 + t * length + dx
                ya = y0 + amp * math.sin(ph + t * 4)
                xb = x0 + (t + 1 / steps) * length + dx
                yb = y0 + amp * math.sin(ph + (t + 1 / steps) * 4)
                d.line([(xa, ya), (xb, yb)], fill=int(peak * k), width=width)
        alpha = Image.fromarray(np.maximum(np.asarray(alpha), np.asarray(wrap_draw(fn, (W, BH)))))
    alpha = alpha.filter(ImageFilter.GaussianBlur(1.2))
    rgb = Image.new("RGB", (W, BH), (225, 252, 255))
    out = rgb.copy()
    out.putalpha(alpha)
    return out


def flow_b(rnd):
    acc = np.zeros((BH, W), np.float32)
    for _ in range(26):
        x0 = rnd.uniform(0, W)
        y0 = rnd.uniform(25, BH - 25)
        rx = rnd.uniform(60, 150)
        ry = rnd.uniform(8, 20)
        peak = rnd.uniform(60, 120)

        def fn(d, dx, x0=x0, y0=y0, rx=rx, ry=ry, peak=peak):
            d.ellipse([x0 - rx + dx, y0 - ry, x0 + rx + dx, y0 + ry], fill=int(peak))
        acc = np.maximum(acc, np.asarray(wrap_draw(fn, (W, BH))).astype(np.float32))
    a = Image.fromarray(acc.astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))
    out = Image.new("RGB", (W, BH), (200, 245, 255))
    out.putalpha(a)
    return out


def cloud_shadow(rnd):
    s = 512
    acc = np.zeros((s, s), np.float32)
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    for _ in range(9):
        cx = rnd.uniform(150, 362)
        cy = rnd.uniform(170, 342)
        r = rnd.uniform(70, 130)
        acc = np.maximum(acc, np.exp(-(((xx - cx) ** 2 + ((yy - cy) * 1.25) ** 2) / (2 * r * r))))
    acc = np.clip((acc - 0.25) / 0.75, 0, 1) ** 1.3
    a = Image.fromarray((acc * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(18))
    out = Image.new("RGB", (s, s), (12, 22, 18))
    out.putalpha(a)
    return out


def crystals(bg):
    """Кристали-маркери: насичені червоні/сині плями біля лівого й правого краю."""
    o = bg.astype(np.float32)
    h, w = o.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    sat = o.max(2) - o.min(2)
    m = (((o[..., 0] > 150) & (sat > 90)) | ((o[..., 2] > 170) & (o[..., 0] < 150) & (sat > 70)))
    m &= (xx < 130) | (xx > 950)
    m = ndimage.binary_opening(m, iterations=1)
    lab, n = ndimage.label(m)
    res = []
    for i, sl in enumerate(ndimage.find_objects(lab), 1):
        if (lab[sl] == i).sum() < 60:
            continue
        cy = (sl[0].start + sl[0].stop) / 2
        cx = (sl[1].start + sl[1].stop) / 2
        if BAND_Y0 < cy < BAND_Y1 and 30 < cx < W - 30:
            continue                                  # відблиски в річці — не кристали
        red = o[sl][..., 0].mean() > o[sl][..., 2].mean()
        x, y = cx / 100 - 5.4, 9.6 - cy / 100
        near = [c for c in res if abs(c[0] - x) < 0.3 and abs(c[1] - y) < 0.3]
        if near:                                      # грані одного кристала — зливаємо
            c = near[0]
            res[res.index(c)] = ((c[0] + x) / 2, (c[1] + y) / 2, c[2])
        else:
            res.append((x, y, "red" if red else "blue"))
    return [(round(x, 2), round(y, 2), c) for x, y, c in res]


def main():
    bg = np.asarray(Image.open(ART / "Arena" / "arena_bg.png").convert("RGB")).astype(int)
    rnd = random.Random(11)
    m = water_mask(bg)[BAND_Y0:BAND_Y1]
    mask = Image.new("RGB", (W, BH), (255, 255, 255))
    mask.putalpha(Image.fromarray((m * 255).astype(np.uint8)))
    mask.save(ART / "Arena" / "arena_river_mask.png")
    flow_a(rnd).save(ART / "Arena" / "arena_water_flow_a.png")
    flow_b(rnd).save(ART / "Arena" / "arena_water_flow_b.png")
    cloud_shadow(rnd).save(ART / "FX" / "fx_cloud_shadow.png")
    print("river band world y:", 9.6 - BAND_Y1 / 100, "..", 9.6 - BAND_Y0 / 100)
    for c in crystals(bg):
        print("crystal", c)


if __name__ == "__main__":
    main()
