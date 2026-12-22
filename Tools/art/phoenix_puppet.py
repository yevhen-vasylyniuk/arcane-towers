"""Анімація Фенікса «лялькою»: тулуб і крила — окремі шари з мальованих кадрів, рух рахує код.

Крило між сусідніми позами (вгорі / розпростерте / внизу) переходить за опорними точками: точки їдуть дугою
навколо плеча, кінчики пір'я трохи запізнюються, а малюнки обох поз підганяються під ці точки й змішуються.
Хвіст і чубчик хвилюються, у момент пострілу з дзьоба виривається полум'я.
Запуск: python3 Tools/art/phoenix_puppet.py <куди>   (джерело: Tools/art/phoenix_source)
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from video_to_frames import CANVAS, feather, save, to_red  # noqa: E402

SRC = Path(__file__).parent / "phoenix_source"
SIZE, PAD, STEP = 768, 128, 8
WALK_N, ATTACK_N = 20, 16

K = 1.14                                        # кадри атаки спереду намальовано дрібніше
ATTACK_FIT = (K, (213, 458), (204, 486))        # масштаб і точка → точка: кінчик хвоста на місце

# Точки крила: плече спереду, плече ззаду, згин, кінчик «пальця», край покривного пір'я,
# п'ять кінчиків махового пір'я, три точки заднього краю.
# Унизу кадр walk_2 показує інший бік лівого крила, плавно до нього не перейти, тож середню позу довертаємо (swing, градуси).
FRONT_L = dict(center=(240, 214), over=True, knots=[0, 1, 2], swing=-50, poses=[
    ("walk_0", 0, [(240, 203), (212, 262), (195, 150), (158, 110), (130, 104), (84, 34), (40, 32), (17, 71), (18, 115), (36, 151), (78, 198), (110, 232), (160, 268)],
     [(-200, -200), (215, -200), (222, 150), (240, 195), (250, 205), (246, 232), (222, 262), (212, 272), (195, 283), (-200, 287)]),
    ("walk_1", 0, [(240, 205), (212, 262), (190, 153), (122, 153), (95, 178), (27, 238), (22, 281), (33, 306), (60, 287), (88, 262), (108, 262), (140, 258), (175, 268)],
     [(-200, -200), (215, -200), (222, 150), (240, 195), (250, 205), (246, 232), (222, 262), (212, 272), (195, 283), (130, 285), (100, 312), (-200, 330)]),
])
FRONT_R = dict(center=(322, 215), over=False, knots=[0, 1, 2], poses=[
    # із кадру з піднятою головою: там голова не затуляє основу крила
    ("attack_0", ATTACK_FIT, [(322, 180), (296, 270), (328, 160), (352, 130), (372, 128), (407, 66), (435, 64), (452, 98), (452, 136), (435, 170), (418, 190), (380, 218), (345, 252)],
     [(300, -200), (300, 190), (303, 205), (305, 235), (298, 260), (292, 276), (700, 280), (700, -200)]),
    ("walk_1", 0, [(326, 190), (303, 272), (355, 160), (403, 160), (422, 180), (492, 235), (495, 280), (474, 299), (444, 291), (417, 277), (400, 262), (375, 262), (345, 268)],
     [(335, -200), (330, 120), (322, 165), (326, 190), (331, 215), (331, 240), (318, 238), (306, 235), (303, 262), (294, 285), (300, 320), (700, 330), (700, -200)]),
    ("walk_2", 0, [(330, 232), (288, 290), (380, 258), (406, 287), (417, 318), (468, 388), (457, 422), (423, 418), (391, 400), (368, 378), (350, 355), (325, 325), (300, 305)],
     [(330, 210), (331, 240), (306, 235), (303, 262), (290, 280), (275, 292), (280, 320), (340, 600), (700, 600), (700, 200)]),
])
BACK_L = dict(center=(262, 222), over=False, knots=[0, 0.6, 1.45, 2], poses=[
    ("back_walk_0", -6, [(272, 212), (235, 272), (240, 165), (225, 112), (206, 100), (190, 25), (161, 16), (138, 37), (124, 72), (123, 111), (131, 142), (160, 225), (205, 268)],
     [(-200, -200), (258, -200), (258, 170), (274, 207), (262, 222), (250, 240), (240, 262), (232, 285), (190, 292), (-200, 300)]),
    ("back_walk_1", 0, [(267, 213), (232, 275), (222, 165), (184, 118), (160, 112), (116, 43), (74, 39), (52, 75), (52, 117), (68, 152), (87, 180), (130, 225), (190, 273)],
     [(-200, -200), (240, -200), (240, 180), (268, 208), (258, 222), (245, 240), (236, 262), (228, 284), (180, 295), (100, 285), (-200, 280)]),
    ("back_attack_2", 26, [(240, 214), (200, 275), (195, 188), (152, 189), (122, 208), (75, 231), (40, 250), (35, 277), (58, 285), (90, 275), (120, 268), (150, 272), (180, 277)],
     [(-200, 165), (205, 165), (222, 200), (243, 212), (232, 228), (215, 250), (203, 275), (195, 288), (130, 290), (110, 300), (-200, 305)]),
    ("back_walk_2", 26, [(238, 215), (200, 285), (190, 212), (153, 232), (126, 263), (83, 300), (57, 332), (55, 355), (85, 345), (105, 332), (130, 318), (160, 300), (185, 290)],
     [(-200, 190), (230, 200), (240, 212), (225, 230), (213, 250), (205, 275), (195, 290), (165, 302), (150, 310), (122, 322), (112, 345), (95, 360), (50, 370), (-200, 370)]),
])
BACK_R = dict(center=(300, 238), over=True, knots=[0, 1.1, 1.55, 2], poses=[
    ("back_walk_0", -6, [(302, 228), (277, 295), (350, 180), (385, 143), (398, 140), (440, 62), (456, 70), (458, 103), (448, 138), (429, 174), (411, 200), (375, 240), (335, 285)],
     [(700, -200), (395, -200), (365, 120), (345, 165), (338, 190), (325, 212), (300, 225), (280, 250), (274, 275), (274, 298), (300, 305), (330, 310), (700, 310)]),
    ("back_walk_3", 55, [(243, 231), (222, 290), (315, 216), (361, 222), (378, 248), (452, 255), (460, 285), (443, 313), (411, 325), (378, 325), (350, 320), (310, 310), (250, 308)],
     [(246, 232), (275, 226), (300, 205), (700, 190), (700, 360), (260, 360), (250, 312), (222, 298), (222, 275), (232, 250)]),
    ("back_attack_2", 26, [(275, 228), (250, 290), (355, 228), (393, 254), (408, 285), (465, 328), (470, 362), (451, 383), (420, 386), (393, 375), (365, 345), (330, 330), (285, 308)],
     [(272, 226), (300, 222), (345, 215), (700, 215), (700, 420), (300, 420), (290, 330), (262, 308), (249, 298), (249, 275), (258, 250)]),
    ("back_walk_2", 26, [(275, 226), (248, 290), (350, 250), (380, 295), (388, 325), (432, 388), (429, 424), (406, 439), (376, 433), (352, 415), (335, 385), (310, 350), (275, 318)],
     [(272, 222), (300, 226), (345, 240), (700, 235), (700, 470), (330, 470), (285, 345), (262, 312), (247, 298), (247, 275), (258, 248)]),
])
LAG = np.array([0, 0, 0.2, 0.45, 0.5, 1, 1, 1, 0.95, 0.85, 0.6, 0.4, 0.2])   # хто наскільки запізнюється

# Тулуби: файл, масштаб, з якої точки в яку перенести, що вирізати (крила, полум'я), опорні точки для переходів.
FRONT_BODY = {
    "calm": ("walk_0", 1, (0, 0), (0, 0), [FRONT_L["poses"][0][3], [(335, -200), (330, 120), (321, 165), (325, 190), (331, 208), (332, 240), (318, 238), (306, 235), (303, 262), (294, 285), (300, 310), (700, 310), (700, -200)]],
             [(328, 237), (306, 210), (318, 175), (230, 132), (255, 215), (300, 262), (232, 285), (237, 358), (270, 355), (204, 486), (155, 450)]),
    "rear": ("attack_0", K, (213, 458), (204, 486),
             [[(-200, -200), (200, -200), (200, 165), (224, 195), (242, 215), (238, 240), (222, 265), (210, 280), (-200, 288)],
              [(300, -200), (300, 190), (303, 205), (305, 235), (298, 260), (293, 275), (700, 275), (700, -200)]],
             [(289, 150), (259, 150), (270, 140), (206, 128), (235, 195), (302, 225), (243, 285), (258, 342), (328, 300), (213, 458), (170, 427)]),
    "fire": ("attack_1", K, (207, 460), (204, 486),
             [[(-200, -200), (232, -200), (232, 180), (245, 205), (243, 235), (222, 262), (210, 278), (195, 285), (-200, 290)],
              [(300, -200), (308, 195), (318, 205), (328, 226), (334, 245), (345, 262), (700, 262), (700, -200)]],
             [(332, 255), (306, 233), (325, 222), (252, 163), (255, 215), (295, 262), (232, 285), (237, 350), (290, 340), (207, 460), (163, 428)]),
}
BACK_BODY = {
    "calm": ("back_walk_1", 1, (0, 0), (0, 0),
             [BACK_L["poses"][1][3], [(298, 227), (318, 222), (336, 213), (343, 205), (343, -200), (700, -200), (700, 330), (300, 322), (290, 305), (276, 298), (276, 275), (285, 250)]],
             [(337, 205), (325, 193), (322, 175), (246, 147), (300, 215), (293, 360), (82, 490), (158, 485), (250, 250)]),
    "fire": ("back_attack_2", 1, (0, 0), (26, 0),
             [BACK_L["poses"][2][3], BACK_R["poses"][2][3], [(320, 200), (314, 184), (322, 165), (330, -200), (700, -200), (700, 215), (335, 215)]],
             [(317, 175), (305, 178), (300, 168), (217, 156), (290, 210), (268, 360), (66, 492), (142, 483), (222, 252)]),
}
FLAME = ("back_attack_2", [(314, 178), (322, 160), (335, 130), (340, 70), (400, 30), (500, 20), (500, 200), (350, 200), (318, 190)], (314, 184))

VIEWS = {
    "": dict(wings=[FRONT_R, FRONT_L], bodies=FRONT_BODY, tail=((200, 300), (-0.05, 1)), crest=(262, 160), mouth=(326, 262), flame_turn=62),
    "_back": dict(wings=[BACK_L, BACK_R], bodies=BACK_BODY, tail=((225, 315), (-0.6, 0.8)), crest=(280, 170), mouth=(341, 186), flame_turn=0),
}


def load(name):
    im = np.array(Image.open(SRC / f"drake_blue_{name}.png").convert("RGBA")).astype(np.float32) / 255
    im[..., :3] *= im[..., 3:]
    return cv2.copyMakeBorder(im, PAD, PAD, PAD, PAD, cv2.BORDER_CONSTANT, value=(0, 0, 0, 0))


def inside(poly):
    """Відстань зі знаком до межі багатокутника (додатна — всередині)."""
    m = np.zeros((SIZE, SIZE), np.uint8)
    cv2.fillPoly(m, [np.int32(np.array(poly) + PAD)], 1)
    return cv2.distanceTransform(m, cv2.DIST_L2, 5) - cv2.distanceTransform(1 - m, cv2.DIST_L2, 5)


def place(im, k, a, b):
    """Масштабує в k разів так, щоб точка a потрапила в b."""
    m = np.float32([[k, 0, b[0] + PAD - k * (a[0] + PAD)], [0, k, b[1] + PAD - k * (a[1] + PAD)]])
    return cv2.warpAffine(im, m, (SIZE, SIZE), flags=cv2.INTER_CUBIC)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def warp(img, src, dst):
    """Тягне точки src у dst (рухомі найменші квадрати, подібність): плавно й без зламів."""
    g = np.arange(0, SIZE + STEP, STEP, dtype=np.float32)
    v = np.stack(np.meshgrid(g, g), -1).reshape(-1, 1, 2)
    p, q = np.float32(dst)[None] + PAD, np.float32(src)[None] + PAD       # зворотне відображення: вихід → джерело
    w = 1 / (((v - p) ** 2).sum(-1) + 60) ** 1.3
    w /= w.sum(1, keepdims=True)
    pc, qc = (w[..., None] * p).sum(1, keepdims=True), (w[..., None] * q).sum(1, keepdims=True)
    ph, qh = p - pc, q - qc
    mu = (w * (ph ** 2).sum(-1)).sum(1) + 1e-3
    a = (w * (ph * qh).sum(-1)).sum(1) / mu
    b = (w * (ph[..., 0] * qh[..., 1] - ph[..., 1] * qh[..., 0])).sum(1) / mu
    d = (v - pc)[:, 0]
    out = np.stack([a * d[:, 0] - b * d[:, 1], b * d[:, 0] + a * d[:, 1]], -1) + qc[:, 0]
    n = len(g)
    m = cv2.resize(out.reshape(n, n, 2).astype(np.float32), None, fx=STEP, fy=STEP, interpolation=cv2.INTER_LINEAR)
    m = m[STEP // 2:STEP // 2 + SIZE, STEP // 2:STEP // 2 + SIZE]         # resize рахує від центрів клітин
    return cv2.remap(img, m, None, cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)


def over(bottom, top):
    return top + bottom * (1 - top[..., 3:])


class Wing:
    def __init__(self, spec):
        self.over, self.knots = spec["over"], np.array(spec["knots"], float)
        self.c = np.array(spec["center"], float)
        self.imgs, self.pts = [], []
        for name, dx, pts, poly in spec["poses"]:
            im = load(name) * smooth(inside(poly) / 3 + 0.5)[..., None]
            if isinstance(dx, tuple):
                k, a, b = dx
            else:
                k, a, b = 1, (0, 0), (dx, 0)
            self.imgs.append(place(im, k, a, b))
            self.pts.append((np.array(pts, float) - a) * k + b)
        self.src = list(self.pts)                                          # де точки на самому малюнку
        if "swing" in spec:
            turn = np.radians(spec["swing"]) * np.array([0.25, 0.1, 0.7, 0.9, 0.95, 1, 1, 1, 1, 1, 0.9, 0.75, 0.45])
            d = self.pts[-1] - self.c
            self.imgs.append(self.imgs[-1])
            self.src.append(self.pts[-1])
            self.pts.append(np.stack([d[:, 0] * np.cos(turn) - d[:, 1] * np.sin(turn), d[:, 0] * np.sin(turn) + d[:, 1] * np.cos(turn)], -1) + self.c)
        rel = np.stack(self.pts) - self.c
        self.r = np.hypot(rel[..., 0], rel[..., 1])
        self.a = np.unwrap(np.arctan2(rel[..., 1], rel[..., 0]), axis=0)
        self.rel = rel

    def points(self, u):
        """Положення точок; u — своє для кожної точки (через запізнення)."""
        out = np.empty((len(u), 2))
        for i, x in enumerate(np.clip(u, self.knots[0], self.knots[-1])):
            def f(y):
                k = self.knots
                s = np.gradient(y, k)                                      # плавно, без ривка у вузлах
                j = min(np.searchsorted(k, x, "right") - 1, len(k) - 2)
                h = k[j + 1] - k[j]
                t = (x - k[j]) / h
                return ((2 * t**3 - 3 * t**2 + 1) * y[j] + (t**3 - 2 * t**2 + t) * h * s[j]
                        + (3 * t**2 - 2 * t**3) * y[j + 1] + (t**3 - t**2) * h * s[j + 1])
            if self.r[:, i].min() < 45:
                out[i] = f(self.rel[:, i, 0]), f(self.rel[:, i, 1])
            else:
                a, r = f(self.a[:, i]), f(self.r[:, i])
                out[i] = r * np.cos(a), r * np.sin(a)
        return out + self.c

    def draw(self, stroke, t, lag):
        cur = self.points(np.array([stroke(t - lag * k) for k in LAG]))
        x = float(np.clip(stroke(t - lag * 0.5), self.knots[0], self.knots[-1]))
        j = min(np.searchsorted(self.knots, x, "right") - 1, len(self.knots) - 2)
        k = (x - self.knots[j]) / (self.knots[j + 1] - self.knots[j])
        mix = float(smooth((k - 0.4) / 0.2))                               # вузьке змішування: менше «двоїння»
        out = 0
        if mix < 1:
            out = out + warp(self.imgs[j], self.src[j], cur) * (1 - mix)
        if mix > 0:
            out = out + warp(self.imgs[j + 1], self.src[j + 1], cur) * mix
        return out


class Bodies:
    def __init__(self, view):
        self.view, self.img, self.pts = view, {}, {}
        for key, (name, k, a, b, cuts, pts) in view["bodies"].items():
            im = load(name)
            for n, c in enumerate(cuts):
                # під лівим крилом лишаємо «корінець», щоб стик не світився; праве вирізаємо точно
                keep, soft = (3, 9) if n == 0 else (-1, 2)
                im = im * (1 - smooth((inside(c) - keep) / soft))[..., None]
            self.img[key] = place(im, k, a, b)
            self.pts[key] = (np.array(pts, float) - a) * k + b

    def draw(self, a, b, mix, phase):
        if mix <= 0 or a == b:
            im = self.img[a]
        elif mix >= 1:
            im = self.img[b]
        else:
            cur = self.pts[a] * (1 - mix) + self.pts[b] * mix
            m = float(smooth((mix - 0.4) / 0.2))
            im = warp(self.img[a], self.pts[a], cur) * (1 - m) + warp(self.img[b], self.pts[b], cur) * m
        return self.wave(im, phase)

    def wave(self, im, phase):
        """Хвиля вздовж хвоста й тремтіння вогняного чубчика."""
        y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32) - PAD
        (ox, oy), d = self.view["tail"]
        d = np.array(d) / np.hypot(*d)
        s = np.clip(((x - ox) * d[0] + (y - oy) * d[1]) / 190, 0, 1.2)
        side = (x - ox) * d[1] - (y - oy) * d[0]
        s = s * np.clip(1 - (side - 15) / 25 + np.clip(s * 190 - 75, 0, 60) / 40, 0, 1)   # лапи праворуч від хвоста не чіпаємо
        amp = 15 * s ** 1.4 * np.sin(2 * np.pi * (phase - 0.55 * s))
        cx, cy = self.view["crest"]
        w = np.exp(-(((x - cx + 20) / 34) ** 2 + ((y - cy + 14) / 24) ** 2))
        mx = x + PAD - amp * d[1] - 4 * w * np.sin(2 * np.pi * (phase * 2 + y / 60))
        my = y + PAD + amp * d[0] - 5 * w * np.sin(2 * np.pi * (phase * 2 + x / 70))
        return cv2.remap(im, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)


def flame_layer(view, size, alpha):
    name, poly, root = FLAME
    im = load(name) * smooth(inside(poly) / 4 + 0.5)[..., None]
    m = cv2.getRotationMatrix2D((root[0] + PAD, root[1] + PAD), -view["flame_turn"], size)
    m[:, 2] += np.array(view["mouth"]) - root
    return cv2.warpAffine(im, m, (SIZE, SIZE), flags=cv2.INTER_CUBIC) * alpha


def flap(t):
    """Фаза помаху 0..1 → положення крил: 0 вгорі, 2 внизу. Вниз швидше, вгору повільніше."""
    t = t % 1
    return 1 - np.cos(np.pi * (t / 0.42 if t < 0.42 else 1 + (t - 0.42) / 0.58))


# кадр: положення крил, з якого тулуба в який і наскільки, полум'я (розмір, прозорість)
ATTACK_U = [0.6, 0.3, 0.12, 0, 0, 0, 0.12, 0.6, 1.35, 1.85, 2.0, 1.9, 1.6, 1.25, 0.95, 0.8]
ATTACK_BODY = {
    "": [("calm", "rear", m) for m in (0.15, 0.65, 0.9, 1, 1, 1)] + [("rear", "fire", 0.35), ("fire", "fire", 0)]
        + [("fire", "fire", 0)] * 4 + [("fire", "calm", m) for m in (0.25, 0.55, 0.85, 1)],
    "_back": [("calm", "calm", 0)] * 5 + [("calm", "fire", m) for m in (0.3, 0.7, 1)]
        + [("fire", "fire", 0)] * 4 + [("fire", "calm", m) for m in (0.25, 0.55, 0.85, 1)],
}
FLAMES = {7: (0.28, 0.9), 8: (0.62, 1), 9: (0.9, 0.95), 10: (1.02, 0.65), 11: (1.1, 0.28)}


def render(job):
    suffix, anim, out = job
    view = VIEWS[suffix]
    bodies, wings, edge = Bodies(view), [Wing(w) for w in view["wings"]], feather()
    n = WALK_N if anim == "walk" else ATTACK_N
    for i in range(n):
        if anim == "walk":
            t, stroke, lag = i / n, flap, 0.07
            body, bob = bodies.draw("calm", "calm", 0, t), 9 * np.cos(2 * np.pi * (t - 0.12))
        else:
            t, stroke, lag = i, lambda x: float(np.interp(x, range(n), ATTACK_U)), 0.8
            body = bodies.draw(*ATTACK_BODY[suffix][i], i / n)
            bob = 7 * (1 - ATTACK_U[i])
        im = np.zeros((SIZE, SIZE, 4), np.float32)
        for w in wings:
            if not w.over:
                im = over(im, w.draw(stroke, t, lag))
        im = over(im, body)
        for w in wings:
            if w.over:
                im = over(im, w.draw(stroke, t, lag))
        if anim == "attack" and i in FLAMES:
            im = over(im, flame_layer(view, *FLAMES[i]))
        im = np.clip(cv2.warpAffine(im, np.float32([[1, 0, 0], [0, 1, bob]]), (SIZE, SIZE)), 0, 1)
        im = np.clip(cv2.resize(im, (CANVAS, CANVAS), interpolation=cv2.INTER_AREA), 0, 1)
        a = im[..., 3]
        rgb = np.where(a[..., None] > 0.004, im[..., :3] / np.maximum(a[..., None], 0.004), 0).clip(0, 1)
        a = np.clip((a - 0.02) / 0.98, 0, 1) * edge
        rgb = rgb * (a[..., None] > 0)
        save(np.dstack([rgb, a]), out / f"drake_blue{suffix}_{anim}_{i}.png")
        save(np.dstack([to_red(rgb) * (a[..., None] > 0), a]), out / f"drake_red{suffix}_{anim}_{i}.png")
    return suffix or "спереду", anim, n


def main():
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(4) as pool:
        for r in pool.map(render, [(s, a, out) for s in VIEWS for a in ("walk", "attack")]):
            print(*r)


if __name__ == "__main__":
    main()
