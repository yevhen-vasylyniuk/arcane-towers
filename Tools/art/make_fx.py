"""Малює ефекти заклять, вогонь, уламки та руїни веж.

Руїни збираються зі спрайтів самих веж: нижня частина стін, зламаний край, кіптява й купа уламків,
тому вони виглядають так само, як ціла вежа, і мають колір своєї команди.
Запуск: python3 Tools/art/make_fx.py <куди>   (створить FX/ і Buildings/)
Потрібні: opencv-python-headless, numpy, Pillow.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ART = Path(__file__).resolve().parents[2] / "Assets" / "Art"
SS = 4                      # малюємо вчетверо більшим, потім зменшуємо


def save(img, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def rgba(rgb, a):
    h, w = a.shape
    return np.dstack([np.broadcast_to(np.float32(rgb), (h, w, 3)), a]).astype(np.float32)


def over(b, t):
    """t поверх b (звичайна, не множена прозорість)."""
    ta, ba = t[..., 3:], b[..., 3:]
    a = ta + ba * (1 - ta)
    return np.dstack([(t[..., :3] * ta + b[..., :3] * ba * (1 - ta)) / np.maximum(a, 1e-5), a])


def smooth(x, lo=0.0, hi=1.0):
    x = np.clip((x - lo) / (hi - lo), 0, 1)
    return x * x * (3 - 2 * x)


def polar(n):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1
    return x, y, np.hypot(x, y), np.arctan2(y, x)


def noise(n, cells, rng, octaves=4):
    out, amp = np.zeros((n, n), np.float32), 1.0
    for _ in range(octaves):
        g = rng.random((cells + 3, cells + 3)).astype(np.float32)
        out += cv2.resize(g, (n, n), interpolation=cv2.INTER_CUBIC) * amp
        cells, amp = cells * 2, amp * 0.5
    return (out - out.min()) / (out.max() - out.min())


def strokes(n, draw):
    """Маска ліній: draw(img, k) малює в масштабі k."""
    m = np.zeros((n * SS, n * SS), np.uint8)
    draw(m, n * SS)
    return cv2.resize(m, (n, n), interpolation=cv2.INTER_AREA).astype(np.float32) / 255


def glow(m, sigma, gain):
    return np.clip(cv2.GaussianBlur(m, (0, 0), sigma) * gain, 0, 1)


def pt(k, r, a):
    return int(k * (0.5 + 0.5 * r * np.cos(a))), int(k * (0.5 + 0.5 * r * np.sin(a)))


# ---------------------------------------------------------------- закляття

def heal_circle(n=512):
    """Коло лікування: лежить на землі, середина майже прозора, щоб не закривати поле."""
    x, y, r, _ = polar(n)

    def draw(m, k):
        c = (k // 2, k // 2)
        cv2.circle(m, c, int(k * 0.455), 255, k // 95, cv2.LINE_AA)
        cv2.circle(m, c, int(k * 0.405), 255, k // 240, cv2.LINE_AA)
        cv2.circle(m, c, int(k * 0.235), 255, k // 260, cv2.LINE_AA)
        for i in range(8):                                   # листочки по колу
            a = i * np.pi / 4
            leaf = []
            for t in np.linspace(0, 2 * np.pi, 40):
                rr, w = 0.64 + 0.14 * np.cos(t), 0.075 * np.sin(t) * (1 - 0.45 * np.cos(t))
                leaf.append(pt(k, np.hypot(rr, w), a + np.arctan2(w, rr)))
            cv2.polylines(m, [np.int32(leaf)], True, 255, k // 230, cv2.LINE_AA)
            cv2.line(m, pt(k, 0.5, a), pt(k, 0.72, a), 255, k // 300, cv2.LINE_AA)
        for i in range(48):
            a = i * np.pi / 24
            cv2.line(m, pt(k, 0.835, a), pt(k, 0.885, a), 255, k // (170 if i % 6 == 0 else 330), cv2.LINE_AA)
        w, l = int(k * 0.028), int(k * 0.085)                # хрест посередині
        cv2.rectangle(m, (c[0] - w, c[1] - l), (c[0] + w, c[1] + l), 255, -1)
        cv2.rectangle(m, (c[0] - l, c[1] - w), (c[0] + l, c[1] + w), 255, -1)

    m = strokes(n, draw)
    fill = (0.08 + 0.19 * smooth(r, 0.35, 0.92)) * (1 - smooth(r, 0.9, 0.94))
    img = rgba((0.16, 0.80, 0.40), fill)
    img = over(img, rgba((0.25, 1.0, 0.5), glow(m, 9, 1.5) * (1 - smooth(r, 0.92, 0.995))))
    return over(img, rgba((0.80, 1.0, 0.82), m * 0.92))


def freeze_circle(n=512):
    """Пляма інею: рваний край із крижаних шпичок і тріщини від середини."""
    rng = np.random.default_rng(4)
    x, y, r, a = polar(n)
    edge = np.zeros_like(r) + 0.70
    for k in range(46):
        c, w, h = rng.uniform(-np.pi, np.pi), rng.uniform(0.05, 0.13), rng.uniform(0.08, 0.28)
        d = np.abs((a - c + np.pi) % (2 * np.pi) - np.pi)
        edge = np.maximum(edge, 0.70 + h * np.clip(1 - d / w, 0, 1))
    inside = smooth(edge - r, -0.006, 0.012)
    frost = noise(n, 9, rng, 5)
    shade = 0.62 + 0.38 * frost + 0.25 * smooth(r / edge, 0.72, 1.0)

    def cracks(m, k):
        for i in range(9):
            ang, rr = i * 2 * np.pi / 9 + rng.uniform(-0.2, 0.2), 0.03
            p = pt(k, rr, ang)
            while rr < 0.86:
                rr += rng.uniform(0.07, 0.14)
                ang += rng.uniform(-0.16, 0.16)
                q = pt(k, rr, ang)
                cv2.line(m, p, q, 255, max(1, int(k / 150 * (1.05 - rr))), cv2.LINE_AA)
                if rng.random() < 0.75:
                    s = rng.choice([-1, 1])
                    cv2.line(m, q, pt(k, rr + 0.11, ang + s * rng.uniform(0.12, 0.3)), 255, max(1, k // 420), cv2.LINE_AA)
                p = q

    m = strokes(n, cracks) * inside
    col = np.dstack([0.50 + 0.42 * shade * 0.9, 0.78 + 0.2 * shade, np.ones_like(shade)])
    alpha = inside * np.clip(0.34 + 0.42 * smooth(r / edge, 0.45, 1.0) + 0.22 * (frost - 0.5), 0, 0.9)
    rim = inside * smooth(r / edge, 0.93, 0.99)
    halo = rgba((0.45, 0.85, 1.0), glow(inside, 10, 0.55) * (1 - smooth(r, 0.9, 1.0)))
    img = over(halo, np.dstack([np.clip(col, 0, 1), alpha]).astype(np.float32))
    img = over(img, rgba((0.55, 0.9, 1.0), glow(m, 4, 1.2) * 0.6))
    return over(img, rgba((0.96, 1.0, 1.0), np.clip(m * 0.9 + rim * 0.75, 0, 1)))


def crystal(img, base, tip, width, k, rng, light=1.0):
    """Гранований кристал: дві бічні грані та зріз угорі."""
    b, t = np.float32(base), np.float32(tip)
    d = t - b
    side = np.float32([-d[1], d[0]]) / np.hypot(*d) * width
    n = np.hypot(*d)
    sh = b + d * (1 - min(0.32, width * 1.5 / n))           # де починається загострення
    mid = b + side * rng.uniform(-0.25, 0.15)
    midt = sh + side * rng.uniform(-0.2, 0.2)
    faces = [
        ([b - side, mid, midt, sh - side], (0.86, 0.97, 1.0)),
        ([mid, b + side, sh + side, midt], (0.42, 0.74, 0.96)),
        ([sh - side, midt, t], (0.97, 1.0, 1.0)),
        ([midt, sh + side, t], (0.60, 0.86, 1.0)),
    ]
    h, w = img.shape[:2]
    y = np.mgrid[0:h, 0:w][0].astype(np.float32) / h
    for poly, col in faces:
        m = np.zeros((h, w), np.uint8)
        cv2.fillPoly(m, [np.int32(np.array(poly) * k)], 255, cv2.LINE_AA)
        a = m.astype(np.float32) / 255
        shade = np.clip(1.06 - 0.35 * y, 0, 1.1) * light     # до землі темніше
        img = over(img, np.dstack([np.clip(np.float32(col) * shade[..., None], 0, 1), a * 0.86]))
    m = np.zeros((h, w), np.uint8)
    cv2.polylines(m, [np.int32(np.array([b - side, sh - side, t, sh + side, b + side]) * k)], False, 255, max(1, int(k * 0.008)), cv2.LINE_AA)
    cv2.line(m, tuple(np.int32(midt * k).tolist()), tuple(np.int32(t * k).tolist()), 255, max(1, int(k * 0.005)), cv2.LINE_AA)
    cv2.line(m, tuple(np.int32(midt * k).tolist()), tuple(np.int32(mid * k).tolist()), 200, max(1, int(k * 0.004)), cv2.LINE_AA)
    return over(img, rgba((0.93, 1.0, 1.0), m.astype(np.float32) / 255 * 0.85))


def ice_block(n=256):
    """Брила з кристалів навколо замороженого: по краях високі, посередині нижчі, тож юніта видно."""
    rng = np.random.default_rng(11)
    k = n * 3
    img = np.zeros((k, k, 4), np.float32)
    spikes = [((0.35, 0.86), (0.30, 0.20), 0.075), ((0.64, 0.86), (0.69, 0.12), 0.080),
              ((0.24, 0.88), (0.10, 0.38), 0.070), ((0.77, 0.88), (0.91, 0.34), 0.070),
              ((0.17, 0.90), (0.04, 0.64), 0.050), ((0.84, 0.90), (0.965, 0.62), 0.050),
              ((0.42, 0.91), (0.38, 0.56), 0.070), ((0.60, 0.91), (0.63, 0.52), 0.072),
              ((0.30, 0.93), (0.22, 0.68), 0.060), ((0.72, 0.93), (0.80, 0.70), 0.060),
              ((0.51, 0.94), (0.51, 0.70), 0.065)]
    for i, (b, t, w) in enumerate(spikes):
        img = crystal(img, b, t, w, k, rng, 0.92 + 0.01 * i)
    img = cv2.resize(img, (n, n), interpolation=cv2.INTER_AREA)
    halo = glow(img[..., 3], 7, 0.6)
    y = np.mgrid[0:n, 0:n][0] / n
    img[..., 3] *= 1 - smooth(y, 0.88, 0.97)                 # знизу тане в землю
    return over(rgba((0.5, 0.88, 1.0), halo * 0.55 * (1 - smooth(y, 0.9, 1.0))), img)


def ice_shard(n=64):
    k = n * SS
    img = crystal(np.zeros((k, k, 4), np.float32), (0.5, 0.86), (0.52, 0.06), 0.17, k, np.random.default_rng(2))
    return cv2.resize(img, (n, n), interpolation=cv2.INTER_AREA)


def scorch(n=256):
    """Випалений слід: (темна пляма, розжарені тріщини білим — колір задає гра)."""
    rng = np.random.default_rng(8)
    x, y, r, a = polar(n)
    rag = noise(n, 6, rng, 5)
    d = r + (rag - 0.5) * 0.55
    burn = 1 - smooth(d, 0.34, 0.80)
    ash = noise(n, 16, rng, 4)
    base = np.dstack([0.075 + 0.10 * ash, 0.055 + 0.075 * ash, 0.05 + 0.06 * ash]).astype(np.float32)
    dark = np.dstack([base, burn * 0.82 * (1 - smooth(r, 0.86, 0.99))]).astype(np.float32)

    def lines(m, k):
        for i in range(11):
            ang, rr = i * 2 * np.pi / 11 + rng.uniform(-0.22, 0.22), rng.uniform(0.02, 0.12)
            p = pt(k, rr, ang)
            end = rng.uniform(0.38, 0.66)
            while rr < end:
                rr += rng.uniform(0.05, 0.1)
                ang += rng.uniform(-0.3, 0.3)
                q = pt(k, rr, ang)
                cv2.line(m, p, q, 255, max(2, int(k / 75 * (0.85 - rr))), cv2.LINE_AA)
                p = q

    m = strokes(n, lines)
    g = np.clip(m * 0.95 + glow(m, 5, 1.3) * 0.55 + (1 - smooth(r, 0, 0.35)) * 0.25, 0, 1)
    white = np.clip(0.72 + 0.28 * m, 0, 1)
    return dark, np.dstack([white, white, white, g]).astype(np.float32)


# ---------------------------------------------------------------- дрібниці

def flame(n=128):
    """Язик полум'я: жовтий унизу всередині, помаранчевий, червоний край."""
    x, y, _, _ = polar(n)
    t = (0.92 - y) / 1.8                                     # 0 внизу, 1 на кінчику
    cx = 0.16 * np.sin(t * 4.2) * t
    w = 0.72 * np.sqrt(np.clip(t * 5.5, 0, 1)) * np.clip(1 - t, 0, 1) ** 0.85
    d = np.where((t > 0) & (t < 1), 1 - np.abs(x - cx) / np.maximum(w, 1e-3), 0)
    d = cv2.GaussianBlur(np.clip(d, 0, 1).astype(np.float32), (0, 0), n / 45)
    heat = np.clip(d * 1.25 - t * 0.35, 0, 1)[..., None]
    col = np.float32((0.92, 0.22, 0.05)) * (1 - heat) + np.float32((1.0, 0.62, 0.12)) * heat
    core = smooth(heat, 0.45, 0.95)
    col = col * (1 - core) + np.float32((1.0, 0.95, 0.62)) * core
    return np.dstack([col, smooth(d, 0.04, 0.42) * 0.95]).astype(np.float32)


def plus(n=64):
    def draw(m, k):
        for w, l in ((0.12, 0.36), (0.36, 0.12)):
            cv2.rectangle(m, (int(k * (0.5 - w)), int(k * (0.5 - l))), (int(k * (0.5 + w)), int(k * (0.5 + l))), 255, -1)
    m = cv2.GaussianBlur(strokes(n, draw), (0, 0), 1.2)
    img = rgba((0.12, 0.62, 0.28), glow(m, 3, 1.6) * 0.75)
    return over(img, rgba((0.72, 1.0, 0.66), smooth(m, 0.3, 0.7)))


def rock(n=64):
    """Камінець із трьома гранями (сірий, колір задає гра)."""
    k = n * SS
    m = np.zeros((k, k, 4), np.float32)
    p = np.float32([(0.16, 0.42), (0.38, 0.12), (0.72, 0.16), (0.90, 0.50), (0.70, 0.86), (0.28, 0.82)])
    c = np.float32((0.50, 0.44))
    for i in range(6):
        f = np.zeros((k, k), np.uint8)
        cv2.fillPoly(f, [np.int32(np.float32([p[i], p[(i + 1) % 6], c]) * k)], 255, cv2.LINE_AA)
        v = (0.86, 1.0, 0.80, 0.50, 0.42, 0.64)[i]
        m = over(m, rgba((v, v, v), f.astype(np.float32) / 255))
    f = np.zeros((k, k), np.uint8)
    cv2.polylines(f, [np.int32(p * k)], True, 255, k // 22, cv2.LINE_AA)
    m = over(m, rgba((0.16, 0.16, 0.18), f.astype(np.float32) / 255))
    return cv2.resize(m, (n, n), interpolation=cv2.INTER_AREA)


# ---------------------------------------------------------------- руїни

def jagged(w, pts, rng, amp):
    """Ламана лінія зламу стіни з вибоїнами завбільшки з камінь."""
    xs, ys = zip(*pts)
    line = np.interp(np.arange(w), xs, ys)
    x = 0
    while x < w:
        step = int(rng.integers(12, 26))
        line[x:x + step] += rng.uniform(-amp, amp)
        x += step
    return cv2.GaussianBlur(line.astype(np.float32).reshape(1, -1), (0, 0), 1.1).ravel()


def ruins(src, wall, back, chunk_box, pile, count, seed):
    rng = np.random.default_rng(seed)
    im = np.array(Image.open(src).convert("RGBA")).astype(np.float32) / 255
    h, w = im.shape[:2]
    y = np.mgrid[0:h, 0:w][0].astype(np.float32)
    hard = smooth(im[..., 3], 0.75, 0.95)                    # без сяйва кристала навколо
    out = np.zeros_like(im)

    # тінь і кіптява на землі
    (cx, cy), (rx, ry) = pile
    yy, xx = np.mgrid[0:h, 0:w]
    e = np.hypot((xx - cx) / (rx * 1.12), (yy - cy) / (ry * 1.25)) + (noise(max(h, w), 9, rng)[:h, :w] - 0.5) * 0.35
    out = over(out, rgba((0.07, 0.065, 0.075), (1 - smooth(e, 0.72, 1.04)) * 0.62))

    def layer(line, dark, lift):
        lay = np.roll(im, -lift, axis=0) if lift else im.copy()
        a = np.roll(hard, -lift, axis=0) if lift else hard
        depth = y - line[None, :]
        keep = smooth(depth, -0.5, 1.5)
        soot = 0.62 + 0.38 * smooth(depth, 0, h * 0.24)
        rgb = lay[..., :3] * (soot * dark)[..., None]
        face = (1 - smooth(depth, 4, 9)) * keep               # світлий свіжий злам
        rgb = rgb * (1 - face[..., None] * 0.75) + np.float32((0.52, 0.50, 0.52)) * dark * face[..., None] * 0.75
        edge = (1 - smooth(depth, 0, 2.5)) * keep
        rgb *= 1 - 0.7 * edge[..., None]
        return np.dstack([rgb, a * keep]).astype(np.float32)

    out = over(out, layer(jagged(w, back, rng, 13), 0.68, 0))
    out = over(out, layer(jagged(w, wall, rng, 11), 1.12, 0))

    # уламки: шматки самої вежі, повернуті й складені купою; дальні малюємо першими
    x0, y0, x1, y1 = chunk_box
    places = []
    for _ in range(count):
        t, q = rng.uniform(0, 2 * np.pi), np.sqrt(rng.uniform(0.12, 1))
        places.append((cx + np.cos(t) * q * rx, cy + np.sin(t) * q * ry, q))
    for px, py, q in sorted(places, key=lambda p: p[1]):
        s = rng.uniform(0.042, 0.085) * w * (1.15 - 0.4 * q)
        ang = np.sort(rng.uniform(0, 2 * np.pi, 7))
        poly = np.stack([np.cos(ang) * rng.uniform(0.75, 1.1, 7), np.sin(ang) * rng.uniform(0.6, 0.95, 7)], -1) * s
        sx, sy = rng.uniform(x0 + s, x1 - s), rng.uniform(y0 + s, y1 - s)
        m = cv2.getRotationMatrix2D((sx, sy), rng.uniform(0, 360), 1)
        m[:, 2] += (px - sx, py - sy)
        tex = cv2.warpAffine(im, m, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
        big = np.zeros((h * 2, w * 2), np.uint8)
        cv2.fillPoly(big, [np.int32((poly + (px, py)) * 2)], 255, cv2.LINE_AA)
        a = cv2.resize(big, (w, h), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        inner = cv2.distanceTransform((a > 0.5).astype(np.uint8), cv2.DIST_L2, 3)
        gy = np.clip((yy - py) / s, -1, 1)
        shade = (1.12 - 0.38 * gy) * (0.32 + 0.68 * smooth(inner, 0, 2.6))
        stone = tex[..., :3] * 0.8 + 0.2 * tex[..., :3].mean(-1, keepdims=True)
        shadow = np.roll(cv2.GaussianBlur(a, (0, 0), 3), 4, axis=0)
        out = over(out, rgba((0.03, 0.03, 0.04), shadow * 0.55 * (out[..., 3] > 0.02)))
        out = over(out, np.dstack([stone * shade[..., None], a]).astype(np.float32))
    return out


def main():
    out = Path(sys.argv[1])
    dark, hot = scorch()
    for name, img in {"heal_circle": heal_circle(), "freeze_circle": freeze_circle(), "ice_block": ice_block(),
                      "ice_shard": ice_shard(), "scorch": dark, "scorch_hot": hot, "flame": flame(),
                      "plus": plus(), "rock": rock()}.items():
        save(img, out / "FX" / f"fx_{name}.png")
    b = ART / "Buildings"
    for team in ("blue", "red"):
        save(ruins(b / f"tower_{team}.png",
                   [(0, 470), (62, 455), (100, 372), (150, 420), (205, 438), (262, 400), (318, 318), (358, 440), (420, 470)],
                   [(0, 420), (95, 330), (140, 292), (200, 345), (280, 300), (330, 262), (420, 420)],
                   (110, 200, 310, 480), ((210, 484), (150, 40)), 34, 5), out / "Buildings" / f"tower_ruins_{team}.png")
        save(ruins(b / f"fortress_{team}.png",
                   [(0, 430), (28, 372), (95, 330), (130, 420), (205, 452), (270, 408), (330, 470), (420, 430), (505, 452), (548, 340), (612, 392), (640, 430)],
                   [(0, 420), (60, 300), (120, 350), (180, 262), (250, 225), (330, 300), (400, 240), (470, 330), (560, 290), (640, 420)],
                   (170, 230, 470, 560), ((320, 520), (235, 68)), 46, 9), out / "Buildings" / f"fortress_ruins_{team}.png")


if __name__ == "__main__":
    main()
