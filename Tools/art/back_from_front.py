"""Робить анімацію зі спини з готової анімації спереду (коли відео зі спини немає).

Руки, ноги й крила беруться з кадрів спереду (для озброєних — віддзеркалених: ззаду зброя в іншій руці),
а зверху кладуться намальовані частини спини: голова, тулуб, плащ, щит. Кожна частина рухається так само,
як відповідна частина спереду: її положення в кожному кадрі знаходить оптичний потік.
Запуск: python3 Tools/art/back_from_front.py [юніт ...]      (кадри лежать у Assets/Art/Units/Anim)
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import math
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from video_to_frames import CANVAS, NATIVE, PAD, UNITS, feather, save, to_red  # noqa: E402

ANIM = UNITS / "Anim"
BIG = CANVAS * 2                      # працюємо у подвійному розмірі
S = BIG / (NATIVE + 2 * PAD)          # пікселів робочого полотна на піксель спрайта

# Частини в координатах спрайта 512×512 зі спини, від нижньої до верхньої.
# show — що взяти зі спини; hide — що перед тим стерти з кадру спереду; sway — гойдання подолу плаща, px.
PARTS = {
    "drake": dict(mirror=False, parts=[
        dict(show=[(226, 176), (232, 140), (258, 128), (282, 140), (290, 176), (294, 214), (298, 262), (296, 312), (300, 350),
                   (286, 372), (256, 380), (226, 372), (212, 350), (218, 312), (216, 262), (220, 214)],
             hide=[(218, 318), (296, 318), (296, 372), (218, 372)])]),
    "golem": dict(mirror=False, parts=[
        dict(show=[(182, 186), (186, 128), (256, 150), (326, 124), (334, 186), (336, 250), (332, 312), (316, 330), (318, 352), (296, 366),
                   (282, 392), (228, 392), (214, 366), (194, 352), (196, 330), (180, 312), (176, 250)])]),
    "imp": dict(mirror=True, parts=[
        # тулуб із пов'язкою, щит із рукою, голова
        dict(show=[(176, 232), (300, 232), (300, 262), (292, 330), (304, 352), (308, 396), (270, 400), (240, 446), (208, 410), (176, 392),
                   (180, 330), (182, 300), (170, 262)],
             hide=[(168, 226), (306, 226), (306, 300), (298, 400), (176, 400), (184, 300)]),
        dict(show=[(120, 262), (160, 262), (170, 236), (200, 236), (196, 268), (182, 300), (186, 340), (172, 392), (128, 408), (84, 392),
                   (60, 340), (72, 288)],
             find=[(120, 262), (160, 262), (184, 300), (186, 340), (172, 392), (128, 408), (84, 392), (60, 340), (72, 288)],
             hide=[(122, 256), (166, 260), (190, 300), (190, 344), (172, 396), (126, 404), (84, 392), (62, 340), (76, 286)]),
        dict(show=[(160, 60), (318, 60), (318, 156), (302, 214), (270, 246), (208, 246), (174, 214), (160, 156)],
             hide=[(156, 150), (322, 150), (312, 214), (280, 262), (200, 262), (168, 214)])]),
    "archer": dict(mirror=True, parts=[
        dict(show=[(232, 160), (244, 138), (262, 126), (282, 138), (296, 170), (306, 166), (320, 148), (350, 158), (350, 178), (334, 206),
                   (344, 226), (330, 250), (336, 330), (352, 390), (376, 440), (352, 462), (332, 418), (300, 412), (268, 442), (230, 410),
                   (196, 408), (184, 466), (156, 440), (176, 380), (196, 330), (204, 262), (188, 234), (206, 200), (232, 196)],
             find=[(232, 130), (300, 130), (340, 230), (320, 330), (210, 330), (196, 230)],
             hide=[(186, 330), (346, 330), (330, 400), (206, 400)], sway=5, hem=(300, 450))]),
}


def load(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255


def premul(im):
    return np.dstack([im[..., :3] * im[..., 3:], im[..., 3]])


def over(top, bottom):
    return top + bottom * (1 - top[..., 3:])


def to_canvas(sprite):
    m = np.float32([[S, 0, PAD * S], [0, S, PAD * S]])
    return cv2.warpAffine(premul(sprite), m, (BIG, BIG), flags=cv2.INTER_CUBIC).clip(0, 1)


def polygon(points, blur):
    m = np.zeros((BIG, BIG), np.float32)
    cv2.fillPoly(m, [np.int32([[(x + PAD) * S, (y + PAD) * S] for x, y in points])], 1)
    return cv2.GaussianBlur(m, (0, 0), blur)


def gray(im):
    """Сірий вигляд на рівному тлі — для пошуку руху."""
    g = im[..., :3].mean(-1) + 0.35 * (1 - im[..., 3])
    return (np.clip(g, 0, 1) * 255).astype(np.uint8)


def track(ref, frame, mask):
    """Зсув, поворот і масштаб частини між спрайтом і кадром."""
    p = cv2.goodFeaturesToTrack(ref, 300, 0.01, 6, mask=(mask > 0.5).astype(np.uint8) * 255)
    opt = dict(winSize=(41, 41), maxLevel=5)
    q, ok, _ = cv2.calcOpticalFlowPyrLK(ref, frame, p, None, **opt)
    r, ok2, _ = cv2.calcOpticalFlowPyrLK(frame, ref, q, None, **opt)
    good = (ok[:, 0] == 1) & (ok2[:, 0] == 1) & (np.abs(r - p).max(-1)[:, 0] < 3)
    if good.sum() < 12:
        return None, int(good.sum())
    m, inl = cv2.estimateAffinePartial2D(p[good], q[good], ransacReprojThreshold=5)
    return m, int(inl.sum())


def swayed(part, amount, top, bottom):
    """Зсуває низ частини вбік (поділ плаща): верх нерухомий, далі дедалі більше."""
    y = np.arange(BIG, dtype=np.float32)
    k = np.clip((y / S - PAD - top) / (bottom - top), 0, 1) ** 1.6
    mx = np.arange(BIG, dtype=np.float32)[None, :] - (amount * S * k)[:, None]
    return cv2.remap(part, mx.astype(np.float32), np.repeat(y[:, None], BIG, 1), cv2.INTER_LINEAR)


def smooth(ms):
    """Згладжує рух частини в циклі ходьби, щоб вона не тремтіла."""
    a = np.stack(ms)
    return list((np.roll(a, 1, 0) + 2 * a + np.roll(a, -1, 0)) / 4)


def build(unit):
    cfg = PARTS[unit]
    flip = (lambda im: im[:, ::-1].copy()) if cfg["mirror"] else (lambda im: im)
    front = to_canvas(flip(load(UNITS / f"{unit}_blue.png")))
    back = to_canvas(load(UNITS / f"{unit}_blue_back.png"))
    edge = feather()
    for anim in ("walk", "attack", "idle"):
        files = sorted(ANIM.glob(f"{unit}_blue_{anim}_*.png"), key=lambda f: int(f.stem.split("_")[-1]))
        frames = [flip(cv2.resize(premul(load(f)), (BIG, BIG), interpolation=cv2.INTER_CUBIC).clip(0, 1)) for f in files]
        for team in ("blue", "red"):
            for old in ANIM.glob(f"{unit}_{team}_back_{anim}_*.png"):
                old.unlink()
        out, layers = list(frames), []
        for part in cfg["parts"]:
            ms, weak, last = [], 0, np.float32([[1, 0, 0], [0, 1, 0]])
            mask = polygon(part.get("find", part["show"]), 1)
            prev = None
            for f in frames:
                m, n = track(gray(front), gray(f), mask * front[..., 3])
                if m is None or n < 25 or not 0.85 < math.hypot(m[0, 0], m[1, 0]) < 1.3 or np.abs(m[:, 2] - last[:, 2]).max() > 90:
                    # Частина надто змінилася (відкрився дзьоб): шукаємо рух від попереднього кадру.
                    weak += 1
                    seen = cv2.warpAffine(mask, last, (BIG, BIG)) * (prev if prev is not None else front)[..., 3]
                    step, _ = track(gray(prev if prev is not None else front), gray(f), seen)
                    m = last if step is None else (np.vstack([step, [0, 0, 1]]) @ np.vstack([last, [0, 0, 1]]))[:2].astype(np.float32)
                last, prev = np.float32(m), f
                ms.append(last)
            if anim == "walk":
                ms = smooth(ms)
            layers.append((part, ms))
            print(unit, anim, "кадрів", len(ms), "без опори", weak)
        # Спершу стерти зайве спереду в усіх частинах, і лише потім класти спину.
        for part, ms in layers:
            if "hide" in part:
                gone = polygon(part["hide"], 3.0)
                out = [im * (1 - cv2.warpAffine(gone, np.float32(m), (BIG, BIG))[..., None]) for im, m in zip(out, ms)]
        for part, ms in layers:
            piece = back * polygon(part["show"], 2.0)[..., None]
            for i, m in enumerate(ms):
                p = piece
                if "sway" in part and anim == "walk":
                    p = swayed(p, part["sway"] * math.sin(2 * math.pi * i / len(ms)), *part["hem"])
                out[i] = over(cv2.warpAffine(p, np.float32(m), (BIG, BIG), flags=cv2.INTER_CUBIC).clip(0, 1), out[i])
        for i, im in enumerate(out):
            im = cv2.resize(im, (CANVAS, CANVAS), interpolation=cv2.INTER_AREA)
            a = im[..., 3]
            rgb = np.clip(im[..., :3] / np.maximum(a[..., None], 0.004), 0, 1) * (a[..., None] > 0.004)
            a = a * edge
            save(np.dstack([rgb, a]), ANIM / f"{unit}_blue_back_{anim}_{i}.png")
            save(np.dstack([to_red(rgb.astype(np.float32)) * (a[..., None] > 0), a]), ANIM / f"{unit}_red_back_{anim}_{i}.png")


if __name__ == "__main__":
    with ProcessPoolExecutor(4) as pool:
        list(pool.map(build, sys.argv[1:] or list(PARTS)))
