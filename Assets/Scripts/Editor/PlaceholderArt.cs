using System;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Мінімальний програмний растеризатор: полотно з відстанями до фігур (SDF), згладжені краї,
    /// накладання шарів "over". Початок координат — лівий нижній кут, Y вгору (як у Texture2D).
    /// </summary>
    public class Pix
    {
        public readonly int w, h;
        public readonly Color[] c;

        public Pix(int width, int height)
        {
            w = width; h = height;
            c = new Color[w * h];
        }

        public static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0.00001f) return new Color(0, 0, 0, 0);
            Color r = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            r.a = a;
            return r;
        }

        public void Blend(int x, int y, Color src)
        {
            if (x < 0 || y < 0 || x >= w || y >= h || src.a <= 0f) return;
            int i = y * w + x;
            c[i] = Over(c[i], src);
        }

        /// <summary>Заливає фігуру, задану відстанню (d &lt; 0 — всередині), кольором-функцією.</summary>
        public void Shade(Func<float, float, float> sdf, Func<float, float, Color> color)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = sdf(x + 0.5f, y + 0.5f);
                    if (d > 0.7f) continue;
                    float a = Mathf.Clamp01(0.5f - d);
                    Color col = color(x + 0.5f, y + 0.5f);
                    col.a *= a;
                    Blend(x, y, col);
                }
        }

        public void Fill(Func<float, float, float> sdf, Color col)
        {
            Shade(sdf, (x, y) => col);
        }

        /// <summary>Фігура з темним контуром товщини o.</summary>
        public void Outlined(Func<float, float, float> sdf, Color fill, Color outline, float o)
        {
            Fill((x, y) => sdf(x, y) - o, outline);
            Fill(sdf, fill);
        }

        /// <summary>Фігура з вертикальним градієнтом і контуром.</summary>
        public void OutlinedGrad(Func<float, float, float> sdf, Color top, Color bottom, float y0, float y1, Color outline, float o)
        {
            Fill((x, y) => sdf(x, y) - o, outline);
            Shade(sdf, (x, y) => Color.Lerp(bottom, top, Mathf.Clamp01((y - y0) / (y1 - y0))));
        }

        /// <summary>Лише лінія (обводка) фігури.</summary>
        public void Stroke(Func<float, float, float> sdf, Color col, float width)
        {
            Shade((x, y) => Mathf.Abs(sdf(x, y)) - width * 0.5f, (x, y) => col);
        }

        /// <summary>М'яке сяйво: радіальне згасання.</summary>
        public void Glow(float cx, float cy, float r, Color col, float power = 2f)
        {
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(w - 1, (int)(cx + r));
            int y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(h - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)) / r;
                    if (d >= 1f) continue;
                    float a = Mathf.Pow(1f - d, power);
                    Color s = col; s.a *= a;
                    Blend(x, y, s);
                }
        }

        /// <summary>Накладає інше полотно (білінійно) з центром у (cx, cy) і масштабом.</summary>
        public void DrawImage(Pix src, float cx, float cy, float scale)
        {
            float hw = src.w * scale * 0.5f, hh = src.h * scale * 0.5f;
            for (int y = Mathf.Max(0, (int)(cy - hh)); y < Mathf.Min(h, (int)(cy + hh) + 1); y++)
                for (int x = Mathf.Max(0, (int)(cx - hw)); x < Mathf.Min(w, (int)(cx + hw) + 1); x++)
                {
                    float u = (x + 0.5f - (cx - hw)) / scale;
                    float v = (y + 0.5f - (cy - hh)) / scale;
                    Blend(x, y, src.Sample(u, v));
                }
        }

        public Color Sample(float u, float v)
        {
            u -= 0.5f; v -= 0.5f;
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            Color a = Get(x0, y0), b = Get(x0 + 1, y0), cc = Get(x0, y0 + 1), d = Get(x0 + 1, y0 + 1);
            // Множимо на альфу для коректного змішування з прозорими пікселями.
            Color p0 = Color.Lerp(Pre(a), Pre(b), fx), p1 = Color.Lerp(Pre(cc), Pre(d), fx);
            Color p = Color.Lerp(p0, p1, fy);
            if (p.a <= 0.0001f) return new Color(0, 0, 0, 0);
            return new Color(p.r / p.a, p.g / p.a, p.b / p.a, p.a);
        }

        private Color Get(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return new Color(0, 0, 0, 0);
            return c[y * w + x];
        }

        private static Color Pre(Color a) { return new Color(a.r * a.a, a.g * a.a, a.b * a.a, a.a); }

        public Texture2D ToTexture()
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(c);
            t.Apply();
            return t;
        }
    }

    /// <summary>Конструктори функцій відстані (SDF) для простих фігур.</summary>
    public static class Sdf
    {
        public static Func<float, float, float> Circle(float cx, float cy, float r)
        {
            return (x, y) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        }

        public static Func<float, float, float> Ellipse(float cx, float cy, float rx, float ry)
        {
            float m = Mathf.Min(rx, ry);
            return (x, y) => (Mathf.Sqrt((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry)) - 1f) * m;
        }

        public static Func<float, float, float> Box(float cx, float cy, float hw, float hh, float rad = 0f)
        {
            return (x, y) =>
            {
                float qx = Mathf.Abs(x - cx) - (hw - rad), qy = Mathf.Abs(y - cy) - (hh - rad);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - rad;
            };
        }

        public static Func<float, float, float> Seg(float ax, float ay, float bx, float by, float r)
        {
            return (x, y) =>
            {
                float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
                float hh = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
                float dx = pax - bax * hh, dy = pay - bay * hh;
                return Mathf.Sqrt(dx * dx + dy * dy) - r;
            };
        }

        /// <summary>Довільний багатокутник (пари x, y).</summary>
        public static Func<float, float, float> Poly(params float[] pts)
        {
            int n = pts.Length / 2;
            return (x, y) =>
            {
                float d = float.MaxValue;
                bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    float ax = pts[i * 2], ay = pts[i * 2 + 1], bx = pts[j * 2], by = pts[j * 2 + 1];
                    float ex = bx - ax, ey = by - ay, wx = x - ax, wy = y - ay;
                    float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                    float dx = wx - ex * t, dy = wy - ey * t;
                    d = Mathf.Min(d, dx * dx + dy * dy);
                    if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
                }
                d = Mathf.Sqrt(d);
                return inside ? -d : d;
            };
        }

        public static Func<float, float, float> Union(params Func<float, float, float>[] f)
        {
            return (x, y) =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < f.Length; i++) d = Mathf.Min(d, f[i](x, y));
                return d;
            };
        }

        public static Func<float, float, float> Intersect(Func<float, float, float> a, Func<float, float, float> b)
        {
            return (x, y) => Mathf.Max(a(x, y), b(x, y));
        }
    }

    /// <summary>Генератори заглушок графіки (використовуються, поки немає справжніх файлів художника).</summary>
    public static class PlaceholderArt
    {
        // Палітра зі STYLE.md.
        public static readonly Color Outline = new Color(0.08f, 0.06f, 0.13f, 1f);
        public static readonly Color Blue = new Color(0.12f, 0.53f, 1f, 1f);
        public static readonly Color BlueCore = new Color(0.30f, 0.95f, 1f, 1f);
        public static readonly Color BlueDark = new Color(0.06f, 0.18f, 0.42f, 1f);
        public static readonly Color Red = new Color(0.9f, 0.17f, 0.23f, 1f);
        public static readonly Color RedCore = new Color(1f, 0.42f, 0.29f, 1f);
        public static readonly Color RedDark = new Color(0.41f, 0.07f, 0.13f, 1f);
        public static readonly Color Stone = new Color(0.35f, 0.38f, 0.47f, 1f);
        public static readonly Color StoneLight = new Color(0.55f, 0.58f, 0.67f, 1f);
        public static readonly Color StoneDark = new Color(0.2f, 0.22f, 0.29f, 1f);
        public static readonly Color Steel = new Color(0.62f, 0.66f, 0.74f, 1f);
        public static readonly Color Gold = new Color(0.88f, 0.66f, 0.27f, 1f);
        public static readonly Color Purple = new Color(0.78f, 0.29f, 1f, 1f);

        private static Color Main(bool blue) { return blue ? Blue : Red; }
        private static Color Core(bool blue) { return blue ? BlueCore : RedCore; }
        private static Color Dark(bool blue) { return blue ? BlueDark : RedDark; }

        // ------------------------------------------------------------------ допоміжні спрайти

        public static Texture2D WhiteSquare()
        {
            Pix p = new Pix(16, 16);
            for (int i = 0; i < p.c.Length; i++) p.c[i] = Color.white;
            return p.ToTexture();
        }

        public static Texture2D WhiteCircle()
        {
            Pix p = new Pix(128, 128);
            p.Fill(Sdf.Circle(64, 64, 62), Color.white);
            return p.ToTexture();
        }

        /// <summary>Шестерня для кнопки налаштувань: диск, 8 заокруглених зубців і отвір посередині.</summary>
        public static Texture2D Gear()
        {
            const float c = 64f;
            Func<float, float, float>[] parts = new Func<float, float, float>[9];
            parts[0] = Sdf.Circle(c, c, 38f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                parts[i + 1] = Sdf.Seg(c + dx * 30f, c + dy * 30f, c + dx * 50f, c + dy * 50f, 9f);
            }
            Func<float, float, float> body = Sdf.Union(parts);
            Func<float, float, float> hole = Sdf.Circle(c, c, 15f);
            Pix p = new Pix(128, 128);
            p.Fill((x, y) => Mathf.Max(body(x, y), -hole(x, y)), Color.white);
            return p.ToTexture();
        }

        /// <summary>Кільце з легкою заливкою — превʼю радіуса закляття.</summary>
        public static Texture2D Ring()
        {
            Pix p = new Pix(256, 256);
            p.Fill(Sdf.Circle(128, 128, 126), new Color(1, 1, 1, 0.22f));
            p.Stroke(Sdf.Circle(128, 128, 122), Color.white, 6f);
            return p.ToTexture();
        }

        public static Texture2D SoftGlow()
        {
            Pix p = new Pix(128, 128);
            p.Glow(64, 64, 64, Color.white, 2f);
            return p.ToTexture();
        }

        /// <summary>М'яка кругла тінь.</summary>
        public static Texture2D SoftShadow()
        {
            Pix p = new Pix(128, 128);
            p.Glow(64, 64, 64, Color.white, 0.8f);
            return p.ToTexture();
        }

        /// <summary>Порожня рамка (для 9-slice): біла товста обводка.</summary>
        public static Texture2D Border()
        {
            Pix p = new Pix(64, 64);
            p.Stroke(Sdf.Box(32, 32, 30, 30, 10), Color.white, 6f);
            return p.ToTexture();
        }

        // ------------------------------------------------------------------ юніти (256x256)

        public static Texture2D Unit(string id, bool blue)
        {
            return UnitPix(id, blue).ToTexture();
        }

        public static Pix UnitPix(string id, bool blue)
        {
            Pix p = new Pix(256, 256);
            bool front = !blue; // синіх малюємо "ззаду" (без обличчя)
            switch (id)
            {
                case "knight": DrawKnight(p, blue, front); break;
                case "archer": DrawArcher(p, blue, front); break;
                case "golem": DrawGolem(p, blue, front); break;
                case "drake": DrawDrake(p, blue, front); break;
                default: DrawImp(p, blue, front); break;
            }
            return p;
        }

        private static void DrawKnight(Pix p, bool blue, bool front)
        {
            Color m = Main(blue), d = Dark(blue), core = Core(blue);
            // ноги
            p.Outlined(Sdf.Box(104, 38, 17, 28, 5), Steel * 0.8f, Outline, 4);
            p.Outlined(Sdf.Box(152, 38, 17, 28, 5), Steel * 0.8f, Outline, 4);
            // тулуб
            p.OutlinedGrad(Sdf.Box(128, 108, 46, 44, 12), StoneLight + new Color(.1f, .1f, .1f, 0), Steel * 0.75f, 64, 152, Outline, 5);
            // табард
            p.Outlined(Sdf.Poly(104, 150, 152, 150, 146, 70, 128, 56, 110, 70), m, Outline, 3);
            // меч
            p.Outlined(Sdf.Seg(205, 80, 207, 200, 6), Color.white * 0.9f, Outline, 4);
            p.Outlined(Sdf.Box(206, 88, 18, 6, 3), Gold, Outline, 3);
            p.Glow(206, 150, 30, core, 2f);
            // щит
            p.Outlined(Sdf.Union(Sdf.Box(58, 120, 30, 36, 10), Sdf.Poly(28, 100, 88, 100, 58, 52)), m, Outline, 5);
            p.Stroke(Sdf.Box(58, 122, 22, 28, 8), Gold, 5);
            p.Fill(Sdf.Poly(58, 150, 48, 120, 58, 92, 68, 120), core);
            // голова
            p.Outlined(Sdf.Circle(128, 180, 30), Steel, Outline, 5);
            p.Outlined(Sdf.Ellipse(128, 218, 12, 22), m, Outline, 3);
            if (front)
            {
                p.Fill(Sdf.Box(128, 178, 20, 6, 3), Outline);
                p.Fill(Sdf.Box(120, 178, 4, 3, 1), core);
                p.Fill(Sdf.Box(136, 178, 4, 3, 1), core);
            }
        }

        private static void DrawArcher(Pix p, bool blue, bool front)
        {
            Color m = Main(blue), d = Dark(blue), core = Core(blue);
            // плащ
            p.OutlinedGrad(Sdf.Poly(128, 176, 80, 22, 176, 22), m, d, 20, 176, Outline, 5);
            p.Stroke(Sdf.Poly(128, 150, 100, 36, 156, 36), core, 3);
            // лук
            p.Shade((x, y) => x < 178 ? 99f : Mathf.Abs(Sdf.Circle(176, 118, 78)(x, y)) - 6f, (x, y) => new Color(0.48f, 0.34f, 0.24f, 1f));
            p.Shade((x, y) => x < 178 ? 99f : Mathf.Abs(Sdf.Circle(176, 118, 78)(x, y)) - 2.5f, (x, y) => core);
            p.Fill(Sdf.Seg(176, 42, 176, 194, 1.6f), new Color(1, 1, 1, 0.9f));
            // капюшон
            p.Outlined(Sdf.Circle(128, 176, 28), m, Outline, 5);
            p.Outlined(Sdf.Poly(128, 218, 102, 170, 154, 170), m, Outline, 4);
            if (front)
            {
                p.Fill(Sdf.Circle(128, 170, 15), Outline);
                p.Fill(Sdf.Circle(122, 171, 3), core);
                p.Fill(Sdf.Circle(134, 171, 3), core);
            }
        }

        private static void DrawGolem(Pix p, bool blue, bool front)
        {
            Color m = Main(blue), core = Core(blue);
            Color s1 = StoneLight, s2 = Stone;
            // ноги
            p.Outlined(Sdf.Box(94, 38, 28, 30, 8), s2, Outline, 5);
            p.Outlined(Sdf.Box(162, 38, 28, 30, 8), s2, Outline, 5);
            // руки
            p.Outlined(Sdf.Box(36, 112, 24, 54, 10), s2, Outline, 5);
            p.Outlined(Sdf.Box(220, 112, 24, 54, 10), s2, Outline, 5);
            p.Outlined(Sdf.Box(36, 56, 28, 22, 8), s1, Outline, 5);
            p.Outlined(Sdf.Box(220, 56, 28, 22, 8), s1, Outline, 5);
            // тулуб
            p.OutlinedGrad(Sdf.Box(128, 118, 70, 64, 18), s1, s2, 54, 182, Outline, 6);
            // кристали
            p.Outlined(Sdf.Poly(128, 168, 106, 128, 128, 84, 150, 128), core, Outline, 4);
            p.Glow(128, 128, 60, core * new Color(1, 1, 1, 0.7f), 1.6f);
            p.Outlined(Sdf.Poly(56, 190, 70, 224, 84, 190), m, Outline, 4);
            p.Outlined(Sdf.Poly(172, 190, 186, 226, 200, 190), m, Outline, 4);
            // голова
            p.Outlined(Sdf.Box(128, 204, 32, 26, 10), s1, Outline, 5);
            if (front)
            {
                p.Fill(Sdf.Box(116, 206, 7, 4, 1), core);
                p.Fill(Sdf.Box(140, 206, 7, 4, 1), core);
            }
            else p.Fill(Sdf.Poly(110, 218, 128, 232, 146, 218), m);
        }

        private static void DrawDrake(Pix p, bool blue, bool front)
        {
            Color m = Main(blue), d = Dark(blue), core = Core(blue);
            // хвіст
            p.Outlined(Sdf.Poly(116, 90, 140, 90, 128, 22), d, Outline, 4);
            // крила
            Func<float, float, float> wl = Sdf.Poly(110, 150, 12, 206, 30, 140, 14, 92, 64, 108, 112, 100);
            Func<float, float, float> wr = Sdf.Poly(146, 150, 244, 206, 226, 140, 242, 92, 192, 108, 144, 100);
            p.OutlinedGrad(wl, m, d, 90, 206, Outline, 5);
            p.OutlinedGrad(wr, m, d, 90, 206, Outline, 5);
            p.Stroke(Sdf.Seg(108, 148, 30, 190, 2f), core, 3);
            p.Stroke(Sdf.Seg(148, 148, 226, 190, 2f), core, 3);
            // тіло
            p.OutlinedGrad(Sdf.Ellipse(128, 124, 30, 50), Main(blue) * 1.15f, d, 74, 174, Outline, 5);
            // голова
            p.Outlined(Sdf.Circle(128, 176, 22), m, Outline, 5);
            p.Outlined(Sdf.Poly(112, 190, 106, 218, 122, 196), Gold, Outline, 3);
            p.Outlined(Sdf.Poly(144, 190, 150, 218, 134, 196), Gold, Outline, 3);
            if (front)
            {
                p.Fill(Sdf.Circle(120, 178, 4), core);
                p.Fill(Sdf.Circle(136, 178, 4), core);
                p.Glow(128, 160, 18, new Color(1f, 0.6f, 0.1f, 0.9f), 1.5f);
            }
        }

        private static void DrawImp(Pix p, bool blue, bool front)
        {
            Color m = Main(blue), d = Dark(blue), core = Core(blue);
            p.Outlined(Sdf.Poly(96, 150, 84, 202, 116, 166), Gold, Outline, 4);
            p.Outlined(Sdf.Poly(160, 150, 172, 202, 140, 166), Gold, Outline, 4);
            p.Outlined(Sdf.Box(104, 40, 14, 14, 5), d, Outline, 4);
            p.Outlined(Sdf.Box(152, 40, 14, 14, 5), d, Outline, 4);
            p.OutlinedGrad(Sdf.Circle(128, 106, 66), m * 1.2f, d, 40, 172, Outline, 6);
            p.Outlined(Sdf.Circle(66, 100, 14), m, Outline, 4);
            p.Outlined(Sdf.Circle(190, 100, 14), m, Outline, 4);
            p.Outlined(Sdf.Seg(200, 96, 226, 150, 4), Steel, Outline, 3);
            if (front)
            {
                p.Outlined(Sdf.Circle(106, 124, 16), Color.white, Outline, 3);
                p.Outlined(Sdf.Circle(150, 124, 16), Color.white, Outline, 3);
                p.Fill(Sdf.Circle(108, 122, 7), Outline);
                p.Fill(Sdf.Circle(148, 122, 7), Outline);
                p.Fill(Sdf.Ellipse(128, 84, 22, 8), Outline);
            }
            else p.Glow(128, 120, 30, core, 2f);
        }

        // ------------------------------------------------------------------ споруди

        /// <summary>Вежа 256x340: основа (еліпс) лежить на 22 % висоти знизу, як у арту.</summary>
        public static Texture2D Tower(bool blue)
        {
            Pix p = new Pix(256, 340);
            Color m = Main(blue), core = Core(blue), d = Dark(blue);
            float by = 340 * 0.22f;
            p.Outlined(Sdf.Ellipse(128, by, 108, 40), StoneDark, Outline, 4);
            p.Fill(Sdf.Ellipse(128, by + 2, 90, 30), Stone);
            // стовбур
            p.OutlinedGrad(Sdf.Poly(66, by + 6, 190, by + 6, 168, 252, 88, 252), StoneLight, Stone, by, 252, Outline, 5);
            for (int i = 1; i < 6; i++)
                p.Fill(Sdf.Seg(72 + i * 2, by + i * 28, 184 - i * 2, by + i * 28, 1.5f), StoneDark * new Color(1, 1, 1, 0.8f));
            // прапор команди
            p.Outlined(Sdf.Poly(82, 190, 174, 190, 170, 160, 128, 140, 86, 160), m, Outline, 3);
            p.Fill(Sdf.Poly(128, 182, 114, 166, 128, 150, 142, 166), core);
            // зубці
            p.Outlined(Sdf.Box(128, 262, 58, 12, 3), StoneLight, Outline, 4);
            for (int i = 0; i < 3; i++) p.Outlined(Sdf.Box(84 + i * 44, 282, 14, 12, 2), StoneLight, Outline, 4);
            // арка
            p.Fill(Sdf.Union(Sdf.Box(128, by + 36, 16, 22, 2), Sdf.Circle(128, by + 58, 16)), Outline);
            // кристал
            p.Glow(128, 304, 50, core * new Color(1, 1, 1, 0.6f), 1.8f);
            p.Outlined(Sdf.Poly(128, 338, 104, 304, 128, 270, 152, 304), core, Outline, 4);
            p.Fill(Sdf.Poly(128, 330, 114, 304, 128, 288), Color.white * 0.8f);
            return p.ToTexture();
        }

        /// <summary>Фортеця 340x340.</summary>
        public static Texture2D Fortress(bool blue)
        {
            Pix p = new Pix(340, 340);
            Color m = Main(blue), core = Core(blue), d = Dark(blue);
            float by = 340 * 0.22f;
            p.Outlined(Sdf.Ellipse(170, by, 160, 56), StoneDark, Outline, 4);
            p.Fill(Sdf.Ellipse(170, by + 2, 138, 44), Stone);
            // бічні башти
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = 170 + s * 100;
                p.OutlinedGrad(Sdf.Box(cx, 160, 36, 84, 6), StoneLight, Stone, by, 250, Outline, 5);
                p.Outlined(Sdf.Poly(cx - 46, 240, cx + 46, 240, cx, 300), m, Outline, 4);
            }
            // головна будівля
            p.OutlinedGrad(Sdf.Box(170, 150, 76, 74, 6), StoneLight, Stone, by, 224, Outline, 5);
            for (int i = 0; i < 4; i++) p.Outlined(Sdf.Box(116 + i * 36, 232, 13, 12, 2), StoneLight, Outline, 4);
            p.Outlined(Sdf.Box(170, 258, 38, 30, 4), Stone, Outline, 5);
            p.Outlined(Sdf.Poly(124, 284, 216, 284, 170, 322), m, Outline, 4);
            p.Fill(Sdf.Union(Sdf.Box(170, by + 30, 24, 28, 2), Sdf.Circle(170, by + 58, 24)), Outline);
            p.Fill(Sdf.Seg(150, by + 20, 190, by + 20, 3), Gold);
            p.Glow(170, 312, 54, core * new Color(1, 1, 1, 0.6f), 1.8f);
            p.Outlined(Sdf.Poly(170, 338, 150, 312, 170, 286, 190, 312), core, Outline, 4);
            // смуга команди
            p.Outlined(Sdf.Box(170, 190, 76, 10, 3), m, Outline, 3);
            return p.ToTexture();
        }

        /// <summary>Руїни: купа каміння і зламаний кристал (сірі).</summary>
        public static Texture2D Ruins(bool fortress)
        {
            int w = fortress ? 340 : 256, h = 340;
            Pix p = new Pix(w, h);
            float cx = w * 0.5f, by = h * 0.22f;
            float rx = fortress ? 160 : 108;
            p.Outlined(Sdf.Ellipse(cx, by, rx, rx * 0.37f), StoneDark, Outline, 4);
            System.Random rnd = new System.Random(fortress ? 7 : 3);
            for (int i = 0; i < (fortress ? 14 : 9); i++)
            {
                float x = cx + ((float)rnd.NextDouble() - 0.5f) * rx * 1.4f;
                float y = by + ((float)rnd.NextDouble() - 0.3f) * 50f;
                float s = 14 + (float)rnd.NextDouble() * 20;
                p.Outlined(Sdf.Poly(x - s, y - s * 0.5f, x + s * 0.8f, y - s * 0.6f, x + s * 0.4f, y + s * 0.7f, x - s * 0.6f, y + s * 0.5f),
                    Color.Lerp(Stone, StoneLight, (float)rnd.NextDouble()), Outline, 3);
            }
            p.Outlined(Sdf.Poly(cx - 30, by + 10, cx + 30, by + 10, cx + 18, by + 90, cx - 8, by + 70), Stone, Outline, 4);
            p.Outlined(Sdf.Poly(cx + 40, by + 20, cx + 56, by + 20, cx + 70, by + 60), StoneLight, Outline, 3);
            p.Outlined(Sdf.Poly(cx - 10, by + 22, cx + 10, by + 22, cx + 22, by + 56, cx, by + 42), new Color(0.55f, 0.58f, 0.62f), Outline, 3);
            return p.ToTexture();
        }

        // ------------------------------------------------------------------ карти (256x256)

        public static Texture2D Card(string id)
        {
            Pix p = new Pix(256, 256);
            Color top, bot;
            switch (id)
            {
                case "meteor": top = new Color(0.35f, 0.12f, 0.1f); bot = new Color(0.12f, 0.05f, 0.1f); break;
                case "heal": top = new Color(0.15f, 0.4f, 0.28f); bot = new Color(0.05f, 0.15f, 0.12f); break;
                case "freeze": top = new Color(0.15f, 0.3f, 0.5f); bot = new Color(0.05f, 0.1f, 0.2f); break;
                default: top = new Color(0.28f, 0.3f, 0.5f); bot = new Color(0.1f, 0.1f, 0.22f); break;
            }
            p.Shade(Sdf.Box(128, 128, 128, 128), (x, y) => Color.Lerp(bot, top, y / 256f));
            p.Glow(128, 120, 130, new Color(1, 1, 1, 0.12f), 1.5f);
            switch (id)
            {
                case "siege": case "watchtower":
                    p.DrawImage(BuildingPix(id, true), 128, 128, 0.95f);
                    break;
                case "imps":
                    p.DrawImage(UnitPix("imp", true), 70, 96, 0.8f);
                    p.DrawImage(UnitPix("imp", true), 186, 96, 0.8f);
                    p.DrawImage(UnitPix("imp", true), 128, 132, 1.0f);
                    break;
                case "knight": case "archer": case "golem": case "drake":
                    p.DrawImage(UnitPix(id, true), 128, 128, 1.0f);
                    break;
                case "meteor":
                    p.Glow(150, 110, 100, new Color(1f, 0.5f, 0.1f, 0.8f), 1.6f);
                    p.Fill(Sdf.Poly(60, 230, 150, 90, 130, 80), new Color(1f, 0.55f, 0.1f, 0.7f));
                    p.Outlined(Sdf.Circle(150, 100, 42), new Color(0.35f, 0.2f, 0.15f), Outline, 4);
                    p.Glow(150, 100, 40, new Color(1f, 0.8f, 0.3f, 0.9f), 1.4f);
                    break;
                case "heal":
                    p.Stroke(Sdf.Circle(128, 128, 80), new Color(0.5f, 1f, 0.55f), 8);
                    p.Stroke(Sdf.Circle(128, 128, 56), new Color(1f, 0.9f, 0.45f), 4);
                    p.Outlined(Sdf.Union(Sdf.Box(128, 128, 14, 40, 3), Sdf.Box(128, 128, 40, 14, 3)), new Color(0.45f, 1f, 0.5f), Outline, 3);
                    p.Glow(128, 128, 100, new Color(0.4f, 1f, 0.5f, 0.5f), 2f);
                    break;
                default:
                    p.Glow(128, 128, 110, new Color(0.4f, 0.85f, 1f, 0.6f), 1.8f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        p.Outlined(Sdf.Seg(128 - Mathf.Cos(a) * 70, 128 - Mathf.Sin(a) * 70, 128 + Mathf.Cos(a) * 70, 128 + Mathf.Sin(a) * 70, 6), new Color(0.8f, 0.97f, 1f), Outline, 3);
                    }
                    break;
            }
            return p.ToTexture();
        }

        // ------------------------------------------------------------------ UI

        public static Texture2D Panel()
        {
            Pix p = new Pix(256, 256);
            p.Fill(Sdf.Box(128, 128, 128, 128, 22), Outline);
            p.Shade(Sdf.Box(128, 128, 124, 124, 20), (x, y) => Color.Lerp(new Color(0.09f, 0.1f, 0.2f), new Color(0.16f, 0.17f, 0.3f), y / 256f));
            p.Stroke(Sdf.Box(128, 128, 112, 112, 14), Gold, 5);
            p.Stroke(Sdf.Box(128, 128, 104, 104, 10), new Color(0.4f, 0.4f, 0.7f, 0.45f), 2);
            return p.ToTexture();
        }

        public static Texture2D Button()
        {
            Pix p = new Pix(256, 96);
            p.Fill(Sdf.Box(128, 48, 128, 48, 22), Outline);
            p.Shade(Sdf.Box(128, 48, 124, 44, 19), (x, y) => Color.Lerp(new Color(0.38f, 0.16f, 0.62f), new Color(0.62f, 0.32f, 0.92f), y / 96f));
            p.Stroke(Sdf.Box(128, 48, 120, 40, 17), Gold, 4);
            p.Fill(Sdf.Box(128, 74, 100, 8, 8), new Color(1, 1, 1, 0.16f));
            return p.ToTexture();
        }

        /// <summary>Рамка картки 400x520 з прозорим вікном (як у справжньому арті).</summary>
        public static Texture2D CardFrame()
        {
            Pix p = new Pix(400, 520);
            p.Fill(Sdf.Box(200, 260, 190, 250, 22), Outline);
            p.Fill(Sdf.Box(200, 260, 184, 244, 20), Gold);
            p.Fill(Sdf.Box(200, 260, 168, 228, 16), new Color(0.12f, 0.12f, 0.22f));
            // назва
            p.Fill(Sdf.Box(200, 74, 158, 30, 10), new Color(0.18f, 0.2f, 0.34f));
            p.Stroke(Sdf.Box(200, 74, 158, 30, 10), Gold, 3);
            // вікно: прозоре
            Func<float, float, float> win = Sdf.Box(200, 322, 158, 177, 16);
            for (int y = 0; y < p.h; y++)
                for (int x = 0; x < p.w; x++)
                {
                    float dw = win(x + 0.5f, y + 0.5f);
                    if (dw < 0.7f) p.c[y * p.w + x] *= new Color(1, 1, 1, Mathf.Clamp01(dw + 0.5f));
                }
            p.Stroke(Sdf.Box(200, 322, 160, 179, 17), Gold, 5);
            p.Outlined(Sdf.Poly(200, 515, 170, 490, 230, 490), Gold, Outline, 3);
            return p.ToTexture();
        }

        public static Texture2D EnergyIcon()
        {
            Pix p = new Pix(128, 128);
            p.Glow(64, 64, 64, new Color(0.9f, 0.4f, 1f, 0.6f), 1.8f);
            p.Outlined(Sdf.Poly(64, 118, 24, 70, 64, 10, 104, 70), Purple, Outline, 5);
            p.Fill(Sdf.Poly(64, 108, 38, 70, 64, 40), new Color(1f, 0.6f, 1f, 0.7f));
            p.Fill(Sdf.Poly(64, 108, 52, 80, 64, 70), Color.white * 0.8f);
            return p.ToTexture();
        }

        /// <summary>Заглушка фону екрана завантаження 1080x1920.</summary>
        public static Texture2D LoadingBackground()
        {
            return MenuBackground();
        }

        /// <summary>Заглушка рамки смуги прогресу 512x64 (9-slice).</summary>
        public static Texture2D ProgressFrame()
        {
            Pix p = new Pix(512, 64);
            p.Fill(Sdf.Box(256, 32, 252, 28, 20), Outline);
            p.Fill(Sdf.Box(256, 32, 248, 24, 17), Gold);
            p.Fill(Sdf.Box(256, 32, 242, 18, 12), new Color(0.08f, 0.07f, 0.16f));
            return p.ToTexture();
        }

        /// <summary>Заглушка заповнення смуги прогресу 512x64.</summary>
        public static Texture2D ProgressFill()
        {
            Pix p = new Pix(512, 64);
            p.Shade(Sdf.Box(256, 32, 246, 22, 14), (x, y) => Color.Lerp(BlueCore, Purple, x / 512f));
            return p.ToTexture();
        }

        /// <summary>Заглушка нижньої панелі вкладок 256x170 (9-slice).</summary>
        public static Texture2D TabBar()
        {
            Pix p = new Pix(256, 170);
            p.Fill(Sdf.Box(128, 82, 128, 82, 0), new Color(0.11f, 0.12f, 0.21f));
            p.Fill(Sdf.Box(128, 160, 128, 6, 0), Gold);
            p.Fill(Sdf.Box(128, 167, 128, 3, 0), Outline);
            return p.ToTexture();
        }

        /// <summary>Заглушка підсвітки обраної вкладки 256x160 (9-slice).</summary>
        public static Texture2D TabSelected()
        {
            Pix p = new Pix(256, 160);
            p.Fill(Sdf.Box(128, 80, 124, 76, 18), Outline);
            p.Fill(Sdf.Box(128, 80, 119, 71, 15), Gold);
            p.Shade(Sdf.Box(128, 80, 113, 65, 12), (x, y) => Color.Lerp(BlueDark, Blue, y / 160f));
            return p.ToTexture();
        }

        /// <summary>Заглушка іконки вкладки «Карти» 192x192.</summary>
        public static Texture2D IconCards()
        {
            Pix p = new Pix(192, 192);
            p.Outlined(Sdf.Box(68, 92, 34, 48, 8), BlueDark, Outline, 5);
            p.Outlined(Sdf.Box(124, 92, 34, 48, 8), RedDark, Outline, 5);
            p.Outlined(Sdf.Box(96, 102, 38, 54, 9), Gold, Outline, 5);
            p.Fill(Sdf.Box(96, 102, 31, 47, 6), new Color(0.18f, 0.13f, 0.32f));
            p.Fill(Sdf.Poly(96, 124, 78, 102, 96, 80, 114, 102), Purple);
            return p.ToTexture();
        }

        /// <summary>Заглушка іконки вкладки «Бій» (схрещені мечі) 192x192.</summary>
        public static Texture2D IconBattle()
        {
            Pix p = new Pix(192, 192);
            p.Outlined(Sdf.Seg(38, 38, 154, 154, 10), Steel, Outline, 5);
            p.Outlined(Sdf.Seg(154, 38, 38, 154, 10), Steel, Outline, 5);
            p.Outlined(Sdf.Poly(96, 134, 126, 118, 122, 82, 96, 56, 70, 82, 66, 118), Gold, Outline, 5);
            p.Fill(Sdf.Poly(96, 118, 82, 96, 96, 74, 110, 96), BlueCore);
            return p.ToTexture();
        }

        /// <summary>Заглушка рамки аватара 192x192 з прозорим вікном.</summary>
        public static Texture2D AvatarFrame()
        {
            Pix p = new Pix(192, 192);
            p.Fill(Sdf.Box(96, 96, 88, 88, 22), Outline);
            p.Fill(Sdf.Box(96, 96, 82, 82, 18), Gold);
            Func<float, float, float> win = Sdf.Box(96, 96, 68, 68, 12);
            for (int y = 0; y < p.h; y++)
                for (int x = 0; x < p.w; x++)
                    if (win(x + 0.5f, y + 0.5f) < 0.7f)
                        p.c[y * p.w + x] *= new Color(1, 1, 1, Mathf.Clamp01(win(x + 0.5f, y + 0.5f) + 0.5f));
            p.Stroke(win, Outline, 4);
            return p.ToTexture();
        }

        /// <summary>Заглушка нейтрального портрета мага 192x192.</summary>
        public static Texture2D AvatarDefault()
        {
            Pix p = new Pix(192, 192);
            p.Shade(Sdf.Box(96, 96, 88, 88, 18), (x, y) => Color.Lerp(new Color(0.08f, 0.07f, 0.16f), new Color(0.2f, 0.16f, 0.38f), y / 192f));
            p.Outlined(Sdf.Ellipse(96, 26, 62, 46), StoneDark, Outline, 5);
            p.Outlined(Sdf.Circle(96, 108, 46), Stone, Outline, 5);
            p.Fill(Sdf.Circle(96, 102, 26), Outline);
            p.Fill(Sdf.Circle(85, 104, 5), BlueCore);
            p.Fill(Sdf.Circle(107, 104, 5), BlueCore);
            return p.ToTexture();
        }

        /// <summary>Заглушка поля введення тексту 256x96 (9-slice).</summary>
        public static Texture2D InputField()
        {
            Pix p = new Pix(256, 96);
            p.Fill(Sdf.Box(128, 48, 124, 42, 16), Outline);
            p.Fill(Sdf.Box(128, 48, 119, 37, 13), Gold);
            p.Fill(Sdf.Box(128, 48, 114, 32, 10), new Color(0.08f, 0.08f, 0.16f));
            return p.ToTexture();
        }

        /// <summary>Тимчасова заглушка олівця для редагування нікнейму (128x128).</summary>
        public static Texture2D IconPencil()
        {
            Pix p = new Pix(128, 128);
            p.Outlined(Sdf.Seg(32, 32, 92, 92, 14), Gold, Outline, 4);
            p.Outlined(Sdf.Seg(84, 84, 98, 98, 14), new Color(0.95f, 0.45f, 0.52f), Outline, 4);
            p.Outlined(Sdf.Poly(18, 18, 28, 46, 46, 28), new Color(0.95f, 0.85f, 0.65f), Outline, 3);
            p.Fill(Sdf.Poly(18, 18, 22, 30, 30, 22), Outline);
            return p.ToTexture();
        }

        /// <summary>Тимчасова заглушка зірки (192x192): lit = золота сяюча, false = темна неактивна.</summary>
        public static Texture2D StarIcon(bool lit)
        {
            Pix p = new Pix(192, 192);
            float[] pts = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? 78f : 34f;
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                pts[i * 2] = 96f + Mathf.Cos(a) * r;
                pts[i * 2 + 1] = 96f + Mathf.Sin(a) * r;
            }
            if (lit) p.Glow(96, 96, 92, new Color(1f, 0.82f, 0.22f, 0.55f), 1.8f);
            Color fillTop = lit ? new Color(1f, 0.94f, 0.45f) : new Color(0.32f, 0.34f, 0.44f);
            Color fillBot = lit ? new Color(0.92f, 0.62f, 0.12f) : new Color(0.18f, 0.19f, 0.27f);
            p.OutlinedGrad(Sdf.Poly(pts), fillTop, fillBot, 24, 172, Outline, 6);
            if (lit) p.Glow(96, 114, 42, new Color(1f, 1f, 0.85f, 0.45f), 2.2f);
            return p.ToTexture();
        }

        /// <summary>Тимчасова заглушка замка для заблокованої карти (192x192).</summary>
        public static Texture2D IconLock()
        {
            Pix p = new Pix(192, 192);
            // Дужка замка
            Func<float, float, float> outerArc = (x, y) => Mathf.Max(Sdf.Circle(96, 118, 44)(x, y), 104f - y);
            Func<float, float, float> innerArc = Sdf.Circle(96, 118, 25);
            Func<float, float, float> shackle = (x, y) => Mathf.Max(outerArc(x, y), -innerArc(x, y));
            p.Outlined(shackle, Steel, Outline, 5);
            p.Outlined(Sdf.Seg(61, 102, 61, 118, 10), Steel, Outline, 4);
            p.Outlined(Sdf.Seg(131, 102, 131, 118, 10), Steel, Outline, 4);
            // Корпус замка
            p.OutlinedGrad(Sdf.Box(96, 68, 56, 44, 12), Gold, new Color(0.68f, 0.45f, 0.12f), 24, 112, Outline, 6);
            // Свердловина
            p.Fill(Sdf.Circle(96, 76, 11), Outline);
            p.Fill(Sdf.Poly(96, 74, 88, 48, 104, 48), Outline);
            return p.ToTexture();
        }

        /// <summary>Тимчасова заглушка іконки статистики: відкриті карти (192x192).</summary>
        public static Texture2D StatCards()
        {
            return IconCards();
        }

        /// <summary>Тимчасова заглушка іконки статистики: перемоги (192x192, золотий кубок/мечі).</summary>
        public static Texture2D StatWins()
        {
            return IconBattle();
        }

        /// <summary>Тимчасова заглушка іконки статистики: 3-зіркові перемоги (192x192).</summary>
        public static Texture2D StatStars()
        {
            return StarIcon(true);
        }

        /// <summary>Тимчасова заглушка іконки статистики: найкраща серія перемог (192x192, полум'я).</summary>
        public static Texture2D StatStreak()
        {
            Pix p = new Pix(192, 192);
            p.Glow(96, 86, 86, new Color(1f, 0.45f, 0.1f, 0.45f), 1.9f);
            Func<float, float, float> outer = (x, y) => Mathf.Min(
                Sdf.Circle(96, 74, 50)(x, y),
                Sdf.Poly(96, 174, 44, 86, 148, 86)(x, y));
            p.OutlinedGrad(outer, new Color(1f, 0.85f, 0.25f), new Color(0.95f, 0.25f, 0.08f), 24, 174, Outline, 6);
            Func<float, float, float> inner = (x, y) => Mathf.Min(
                Sdf.Circle(96, 66, 26)(x, y),
                Sdf.Poly(96, 126, 68, 70, 124, 70)(x, y));
            p.Fill(inner, new Color(1f, 0.97f, 0.72f));
            return p.ToTexture();
        }

        /// <summary>Допоміжна стрілка-вказівник для навчання (128x128, вістрям угору).</summary>
        public static Texture2D PointerArrow()
        {
            Pix p = new Pix(128, 128);
            p.Glow(64, 68, 60, new Color(1f, 0.85f, 0.25f, 0.4f), 1.9f);
            Func<float, float, float> shape = (x, y) => Mathf.Min(
                Sdf.Poly(64, 118, 16, 60, 112, 60)(x, y),
                Sdf.Box(64, 38, 20, 28, 4)(x, y));
            p.OutlinedGrad(shape, new Color(1f, 0.96f, 0.55f), Gold, 12, 118, Outline, 5);
            return p.ToTexture();
        }

        // ------------------------------------------------------------------ FX (лише якщо файл відсутній)

        public static Texture2D Fx(string name)
        {
            Pix p;
            switch (name)
            {
                case "fx_arrow":
                    p = new Pix(256, 64);
                    p.Glow(200, 32, 30, new Color(0.4f, 1f, 1f, 0.7f), 1.5f);
                    p.Outlined(Sdf.Seg(20, 32, 210, 32, 4), Color.white, new Color(0.2f, 0.8f, 1f), 2);
                    p.Outlined(Sdf.Poly(250, 32, 205, 50, 205, 14), Color.white, new Color(0.2f, 0.8f, 1f), 2);
                    return p.ToTexture();
                case "fx_fireball":
                    p = new Pix(192, 96);
                    p.Fill(Sdf.Poly(10, 48, 120, 22, 120, 74), new Color(1f, 0.4f, 0.1f, 0.7f));
                    p.Glow(130, 48, 46, new Color(1f, 0.6f, 0.1f, 1f), 1.2f);
                    p.Fill(Sdf.Circle(130, 48, 24), new Color(1f, 0.9f, 0.4f));
                    return p.ToTexture();
                case "fx_boulder":
                    // Палаючий рунний валун: кругла брила з жаром (128x128, без хвоста).
                    p = new Pix(128, 128);
                    p.Glow(64, 64, 62, new Color(1f, 0.5f, 0.12f, 0.8f), 1.6f);
                    p.OutlinedGrad(Sdf.Circle(64, 64, 34), new Color(0.58f, 0.52f, 0.5f), new Color(0.25f, 0.2f, 0.2f), 30, 98, Outline, 4);
                    p.Stroke(Sdf.Seg(48, 58, 70, 74, 1), new Color(1f, 0.6f, 0.15f), 5);
                    p.Stroke(Sdf.Seg(70, 74, 82, 52, 1), new Color(1f, 0.6f, 0.15f), 5);
                    p.Glow(64, 64, 30, new Color(1f, 0.8f, 0.3f, 0.5f), 2f);
                    return p.ToTexture();
                case "fx_orb_blue": return Orb(BlueCore, Blue);
                case "fx_orb_red": return Orb(RedCore, Red);
                case "fx_meteor":
                    p = new Pix(256, 384);
                    p.Fill(Sdf.Poly(60, 380, 196, 380, 170, 120, 86, 120), new Color(1f, 0.4f, 0.1f, 0.6f));
                    p.Glow(128, 100, 100, new Color(1f, 0.55f, 0.1f, 1f), 1.4f);
                    p.Fill(Sdf.Circle(128, 100, 52), new Color(1f, 0.85f, 0.35f));
                    return p.ToTexture();
                case "fx_explosion":
                    p = new Pix(512, 512);
                    p.Glow(256, 256, 256, new Color(1f, 0.45f, 0.1f, 1f), 1.2f);
                    p.Glow(256, 256, 150, new Color(1f, 0.9f, 0.4f, 1f), 1.2f);
                    return p.ToTexture();
                case "fx_smoke":
                    p = new Pix(256, 256);
                    p.Glow(128, 128, 128, new Color(0.7f, 0.7f, 0.75f, 0.9f), 1.2f);
                    return p.ToTexture();
                case "fx_spark":
                    p = new Pix(64, 64);
                    p.Glow(32, 32, 32, Color.white, 2.5f);
                    p.Fill(Sdf.Poly(32, 62, 38, 38, 62, 32, 38, 26, 32, 2, 26, 26, 2, 32, 26, 38), Color.white);
                    return p.ToTexture();
                case "fx_slash":
                    p = new Pix(256, 256);
                    p.Fill((x, y) => Mathf.Max(Sdf.Circle(128, 128, 100)(x, y), -Sdf.Circle(128, 100, 100)(x, y)), new Color(0.8f, 1f, 1f, 0.95f));
                    return p.ToTexture();
                case "fx_energy_drop":
                {
                    // Крапля арканної енергії, носик угору (64x96).
                    p = new Pix(64, 96);
                    System.Func<float, float, float> circle = Sdf.Circle(32, 30, 20);
                    System.Func<float, float, float> tip = Sdf.Poly(32, 92, 13, 42, 51, 42);
                    System.Func<float, float, float> drop = (x, y) => Mathf.Min(circle(x, y), tip(x, y));
                    p.Glow(32, 34, 32, new Color(1f, 0.47f, 1f, 0.45f), 1.8f);
                    p.Fill((x, y) => drop(x, y) - 4f, new Color(0.35f, 0.08f, 0.55f));
                    p.Fill(drop, new Color(0.784f, 0.294f, 1f));
                    p.Fill(Sdf.Circle(25, 36, 6), new Color(1f, 0.75f, 1f, 0.9f));
                    return p.ToTexture();
                }
                case "fx_energy_splash":
                    // Сплеск: кільце та кілька дрібних крапельок навколо (центр вище землі, Tower-style pivot по центру).
                    p = new Pix(128, 128);
                    p.Stroke(Sdf.Circle(64, 64, 34), new Color(1f, 0.6f, 1f, 0.9f), 7f);
                    p.Fill(Sdf.Circle(64, 64, 22), new Color(0.784f, 0.294f, 1f, 0.55f));
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * Mathf.PI / 3f + 0.3f;
                        p.Fill(Sdf.Circle(64 + Mathf.Cos(a) * 52f, 64 + Mathf.Sin(a) * 52f, 6f), new Color(1f, 0.47f, 1f, 0.95f));
                    }
                    return p.ToTexture();
                case "fx_crystal_flash":
                    // Біла зірка-спалах (фарбується кольором команди в коді).
                    p = new Pix(256, 256);
                    p.Glow(128, 128, 128, new Color(1f, 1f, 1f, 0.7f), 2.2f);
                    p.Fill(Sdf.Poly(128, 250, 140, 140, 250, 128, 140, 116, 128, 6, 116, 116, 6, 128, 116, 140), Color.white);
                    p.Fill(Sdf.Circle(128, 128, 22), Color.white);
                    return p.ToTexture();
                case "fx_heal_circle": return RuneCircle(new Color(0.4f, 1f, 0.5f), new Color(1f, 0.9f, 0.4f));
                case "fx_freeze_circle": return RuneCircle(new Color(0.4f, 0.85f, 1f), new Color(0.9f, 1f, 1f));
                case "fx_spawn_circle":
                    p = new Pix(256, 256);
                    p.Stroke(Sdf.Circle(128, 128, 110), Color.white, 8);
                    p.Stroke(Sdf.Circle(128, 128, 84), Color.white, 3);
                    return p.ToTexture();
                default: // fx_ice_block
                    p = new Pix(256, 256);
                    p.Outlined(Sdf.Poly(128, 240, 60, 180, 70, 60, 128, 20, 190, 60, 200, 180), new Color(0.7f, 0.93f, 1f, 0.6f), new Color(0.3f, 0.7f, 1f), 3);
                    return p.ToTexture();
            }
        }

        private static Texture2D Orb(Color core, Color main)
        {
            Pix p = new Pix(128, 128);
            p.Glow(64, 64, 64, main, 1.6f);
            p.Fill(Sdf.Circle(64, 64, 22), core);
            p.Fill(Sdf.Circle(64, 64, 11), Color.white);
            return p.ToTexture();
        }

        private static Texture2D RuneCircle(Color a, Color b)
        {
            Pix p = new Pix(512, 512);
            p.Fill(Sdf.Circle(256, 256, 240), new Color(a.r, a.g, a.b, 0.25f));
            p.Stroke(Sdf.Circle(256, 256, 236), a, 10);
            p.Stroke(Sdf.Circle(256, 256, 180), b, 5);
            for (int i = 0; i < 6; i++)
            {
                float t = i * Mathf.PI / 3f;
                p.Fill(Sdf.Circle(256 + Mathf.Cos(t) * 208, 256 + Mathf.Sin(t) * 208, 12), b);
            }
            return p.ToTexture();
        }

        // ------------------------------------------------------------------ фони

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx), Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx), fy);
        }

        private static float DistToCurve(float x, float y, Vector2[] pts)
        {
            float best = 1e9f;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                float ax = pts[i].x, ay = pts[i].y, bx = pts[i + 1].x, by = pts[i + 1].y;
                float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
                float t = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
                float dx = pax - bax * t, dy = pay - bay * t;
                best = Mathf.Min(best, dx * dx + dy * dy);
            }
            return Mathf.Sqrt(best);
        }

        private static Vector2[] Bezier(Vector2 a, Vector2 b, Vector2 c, int n)
        {
            Vector2[] r = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                r[i] = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
            }
            return r;
        }

        /// <summary>
        /// Арена 1080x1920 за координатами з ART_BRIEF (піксельні Y зверху): річка y=870, мости x=240/840,
        /// дороги, майданчики веж (210) і фортець (320). Верх — червоні акценти, низ — сині.
        /// </summary>
        public static Texture2D ArenaBackground()
        {
            const int W = 1080, H = 1920;
            Color[] px = new Color[W * H];
            Vector2[][] curves =
            {
                Bezier(new Vector2(240, 460), new Vector2(240, 270), new Vector2(540, 270), 14),
                Bezier(new Vector2(840, 460), new Vector2(840, 270), new Vector2(540, 270), 14),
                Bezier(new Vector2(240, 1280), new Vector2(240, 1470), new Vector2(540, 1470), 14),
                Bezier(new Vector2(840, 1280), new Vector2(840, 1470), new Vector2(540, 1470), 14),
            };
            Vector2[] platforms = { new Vector2(240, 460), new Vector2(840, 460), new Vector2(240, 1280), new Vector2(840, 1280), new Vector2(540, 270), new Vector2(540, 1470) };
            float[] platR = { 105, 105, 105, 105, 160, 160 };

            Color road = new Color(0.59f, 0.57f, 0.52f), roadEdge = new Color(0.32f, 0.31f, 0.28f);
            for (int row = 0; row < H; row++)
            {
                float yt = H - 1 - row + 0.5f; // піксельний Y зверху
                for (int x = 0; x < W; x++)
                {
                    float xf = x + 0.5f;
                    bool field = xf > 20 && xf < 1060 && yt > 110 && yt < 1620;
                    Color col;
                    float n1 = Noise(xf / 40f, yt / 40f), n2 = Noise(xf / 9f, yt / 9f);
                    if (!field)
                    {
                        // ліс і каміння
                        float tree = Noise(xf / 55f, yt / 55f);
                        col = Color.Lerp(new Color(0.05f, 0.11f, 0.09f), new Color(0.1f, 0.2f, 0.15f), tree * 0.8f + n2 * 0.2f);
                        if (tree > 0.62f) col = Color.Lerp(col, new Color(0.14f, 0.3f, 0.2f), (tree - 0.62f) * 3f);
                    }
                    else
                    {
                        col = Color.Lerp(new Color(0.21f, 0.4f, 0.26f), new Color(0.27f, 0.47f, 0.3f), n1 * 0.7f + n2 * 0.3f);
                        // півтони команд
                        if (yt < 870) col = Color.Lerp(col, new Color(0.5f, 0.2f, 0.2f), 0.07f * (1f - yt / 870f));
                        else col = Color.Lerp(col, new Color(0.15f, 0.3f, 0.55f), 0.07f * ((yt - 870f) / 750f));
                        // внутрішня тінь біля краю поля
                        float edge = Mathf.Min(Mathf.Min(xf - 20, 1060 - xf), Mathf.Min(yt - 110, 1620 - yt));
                        if (edge < 24) col = Color.Lerp(new Color(0.04f, 0.1f, 0.08f), col, Mathf.Clamp01(edge / 24f));
                    }

                    if (field)
                    {
                        // дороги
                        float dRoad = 1e9f;
                        for (int k = 0; k < 2; k++)
                        {
                            float rx = k == 0 ? 240f : 840f;
                            if (yt > 460 && yt < 1280) dRoad = Mathf.Min(dRoad, Mathf.Abs(xf - rx));
                        }
                        // криві до фортець (перевіряємо лише у вікні)
                        if (yt < 470 || yt > 1270)
                        {
                            for (int k = 0; k < 4; k++) dRoad = Mathf.Min(dRoad, DistToCurve(xf, yt, curves[k]));
                        }
                        if (dRoad < 70)
                        {
                            float cob = Hash((int)(xf / 22f), (int)(yt / 22f));
                            Color r = Color.Lerp(road * 0.92f, road * 1.06f, cob);
                            if (dRoad > 58) r = Color.Lerp(r, roadEdge, (dRoad - 58f) / 12f);
                            col = Color.Lerp(col, r, Mathf.Clamp01(72f - dRoad));
                        }

                        // майданчики
                        for (int k = 0; k < platforms.Length; k++)
                        {
                            float dx = xf - platforms[k].x, dy = yt - platforms[k].y;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float R = platR[k];
                            if (d < R + 8)
                            {
                                bool enemy = platforms[k].y < 870;
                                Color rune = enemy ? new Color(1f, 0.35f, 0.3f) : new Color(0.3f, 0.75f, 1f);
                                Color s = Color.Lerp(new Color(0.42f, 0.43f, 0.5f), new Color(0.55f, 0.56f, 0.64f), Noise(xf / 14f, yt / 14f));
                                if (d > R - 10) s = Color.Lerp(s, new Color(0.15f, 0.15f, 0.2f), (d - (R - 10)) / 18f);
                                float ring = Mathf.Abs(d - R * 0.78f);
                                if (ring < 4) s = Color.Lerp(s, rune, 0.85f * (1f - ring / 4f));
                                float ring2 = Mathf.Abs(d - R * 0.45f);
                                if (ring2 < 2.5f) s = Color.Lerp(s, rune, 0.6f * (1f - ring2 / 2.5f));
                                col = Color.Lerp(col, s, Mathf.Clamp01(R + 8 - d));
                            }
                        }

                        // річка і мости
                        float dr = Mathf.Abs(yt - 870f);
                        if (dr < 52)
                        {
                            float wave = Mathf.Sin(xf * 0.03f + yt * 0.08f) * 0.5f + 0.5f;
                            Color water = Color.Lerp(new Color(0.1f, 0.55f, 0.85f), new Color(0.35f, 0.9f, 1f), wave * 0.5f + Noise(xf / 30f, yt / 12f) * 0.3f);
                            if (dr > 42) water = Color.Lerp(water, new Color(0.28f, 0.25f, 0.22f), (dr - 42f) / 10f);
                            col = water;
                            for (int k = 0; k < 2; k++)
                            {
                                float bx = k == 0 ? 240f : 840f;
                                float adx = Mathf.Abs(xf - bx);
                                if (adx < 78 && dr < 52)
                                {
                                    Color br = Color.Lerp(new Color(0.6f, 0.55f, 0.48f), new Color(0.68f, 0.63f, 0.55f), Hash((int)(xf / 14f), (int)(yt / 10f)));
                                    if (adx > 66) br = Color.Lerp(br, new Color(0.22f, 0.2f, 0.18f), (adx - 66f) / 12f);
                                    if (dr > 46) br = Color.Lerp(br, roadEdge, (dr - 46f) / 6f);
                                    col = br;
                                }
                            }
                        }
                    }
                    col.a = 1f;
                    px[row * W + x] = col;
                }
            }
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Меню 1080x1920: нічне небо, дві вежі, темні пагорби внизу.</summary>
        public static Texture2D MenuBackground()
        {
            const int W = 1080, H = 1920;
            Pix p = new Pix(W, H);
            for (int y = 0; y < H; y++)
            {
                float t = y / (float)H; // 0 — низ
                Color c = Color.Lerp(new Color(0.03f, 0.03f, 0.08f), new Color(0.17f, 0.1f, 0.36f), Mathf.Pow(t, 1.3f));
                for (int x = 0; x < W; x++)
                {
                    Color cc = c;
                    if (Hash(x / 3, y / 3) > 0.9985f && t > 0.4f) cc = Color.Lerp(cc, Color.white, 0.8f);
                    p.c[y * W + x] = cc;
                }
            }
            p.Glow(540, 1300, 520, new Color(0.6f, 0.3f, 0.9f, 0.35f), 1.8f);
            p.Glow(300, 960, 260, new Color(0.2f, 0.5f, 1f, 0.35f), 1.8f);
            p.Glow(780, 960, 260, new Color(1f, 0.25f, 0.25f, 0.35f), 1.8f);
            // вежі
            DrawMenuTower(p, 300, 640, true);
            DrawMenuTower(p, 780, 640, false);
            // пагорби
            p.Shade((x, y) => y - (600f + Mathf.Sin(x * 0.006f) * 70f + Mathf.Sin(x * 0.017f) * 25f), (x, y) => new Color(0.04f, 0.06f, 0.09f));
            p.Shade((x, y) => y - (430f + Mathf.Sin(x * 0.009f + 2f) * 50f), (x, y) => new Color(0.02f, 0.03f, 0.05f));
            return p.ToTexture();
        }

        private static void DrawMenuTower(Pix p, float cx, float by, bool blue)
        {
            Color m = Main(blue), core = Core(blue);
            Color sil = new Color(0.07f, 0.07f, 0.14f);
            p.Outlined(Sdf.Poly(cx - 90, by, cx + 90, by, cx + 60, by + 560, cx - 60, by + 560), sil, Outline, 3);
            p.Outlined(Sdf.Box(cx, by + 590, 90, 26, 4), sil, Outline, 3);
            for (int i = 0; i < 3; i++) p.Outlined(Sdf.Box(cx - 66 + i * 66, by + 630, 20, 24, 3), sil, Outline, 3);
            p.Stroke(Sdf.Seg(cx - 70, by + 330, cx + 70, by + 330, 2), m, 6);
            p.Glow(cx, by + 730, 190, core * new Color(1, 1, 1, 0.7f), 1.8f);
            p.Outlined(Sdf.Poly(cx, by + 820, cx - 52, by + 730, cx, by + 640, cx + 52, by + 730), core, Outline, 4);
        }

        // ------------------------------------------------------------------ будівлі-картки (заглушки, 256x256, основа внизу)

        private static readonly Color Wood = new Color(0.45f, 0.29f, 0.16f, 1f);
        private static readonly Color WoodLight = new Color(0.62f, 0.42f, 0.24f, 1f);
        private static readonly Color WoodDark = new Color(0.25f, 0.16f, 0.1f, 1f);

        /// <summary>Заглушка катапульти чи сторожової вежі.</summary>
        public static Texture2D BuildingSprite(string id, bool blue)
        {
            return BuildingPix(id, blue).ToTexture();
        }

        private static Pix BuildingPix(string id, bool blue)
        {
            Pix p = new Pix(256, 256);
            Color m = Main(blue), core = Core(blue);
            p.Glow(128, 36, 110, new Color(0f, 0f, 0f, 0.35f), 1.2f);
            if (id == "siege")
            {
                // колеса й рама
                p.Outlined(Sdf.Box(128, 62, 96, 14, 4), Wood, Outline, 4);
                for (int s = -1; s <= 1; s += 2)
                {
                    float cx = 128 + s * 74;
                    p.Outlined(Sdf.Circle(cx, 52, 30), WoodLight, Outline, 4);
                    p.Fill(Sdf.Circle(cx, 52, 24), Wood);
                    p.Outlined(Sdf.Circle(cx, 52, 8), Steel, Outline, 3);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        p.Fill(Sdf.Seg(cx - Mathf.Cos(a) * 24, 52 - Mathf.Sin(a) * 24, cx + Mathf.Cos(a) * 24, 52 + Mathf.Sin(a) * 24, 2), WoodDark);
                    }
                }
                // А-подібна опора
                p.Outlined(Sdf.Poly(84, 72, 172, 72, 148, 140, 108, 140), Wood, Outline, 4);
                p.Fill(Sdf.Seg(100, 80, 140, 132, 3), WoodDark);
                // важіль із валуном
                p.Outlined(Sdf.Seg(92, 76, 188, 196, 7), WoodLight, Outline, 3);
                p.Outlined(Sdf.Box(88, 74, 20, 14, 3), Steel, Outline, 3);
                p.Glow(196, 206, 34, core * new Color(1, 1, 1, 0.7f), 1.6f);
                p.Outlined(Sdf.Circle(196, 206, 20), StoneLight, Outline, 4);
                p.Fill(Sdf.Seg(188, 200, 204, 212, 2), Color.Lerp(core, Color.white, 0.3f));
                // прапор команди
                p.Outlined(Sdf.Seg(128, 140, 128, 196, 2), WoodDark, Outline, 2);
                p.Outlined(Sdf.Poly(130, 192, 166, 182, 130, 168), m, Outline, 3);
            }
            else
            {
                // сторожова вежа: кам'яна основа, дерев'яна площадка, двоє лучників
                p.Outlined(Sdf.Ellipse(128, 40, 78, 24), StoneDark, Outline, 4);
                p.OutlinedGrad(Sdf.Poly(70, 44, 186, 44, 166, 150, 90, 150), StoneLight, Stone, 44, 150, Outline, 5);
                for (int i = 1; i < 5; i++)
                    p.Fill(Sdf.Seg(76 + i * 3, 44 + i * 20, 180 - i * 3, 44 + i * 20, 1.5f), StoneDark * new Color(1, 1, 1, 0.8f));
                p.Fill(Sdf.Union(Sdf.Box(128, 66, 15, 20, 2), Sdf.Circle(128, 86, 15)), Outline);
                p.Outlined(Sdf.Box(128, 156, 82, 9, 3), Wood, Outline, 4);
                for (int i = 0; i < 5; i++) p.Outlined(Sdf.Box(66 + i * 31, 176, 5, 18, 2), WoodLight, Outline, 3);
                p.Outlined(Sdf.Box(128, 192, 80, 6, 2), Wood, Outline, 3);
                // лучники
                for (int s = -1; s <= 1; s += 2)
                {
                    float cx = 128 + s * 34;
                    p.Outlined(Sdf.Poly(cx - 14, 164, cx + 14, 164, cx + 9, 200, cx - 9, 200), m, Outline, 3);
                    p.Outlined(Sdf.Circle(cx, 212, 11), new Color(0.9f, 0.75f, 0.6f), Outline, 3);
                    p.Stroke(Sdf.Seg(cx + s * 14, 196, cx + s * 14, 226, 1), Steel, 3);
                }
                // прапор
                p.Outlined(Sdf.Seg(128, 164, 128, 244, 2), WoodDark, Outline, 2);
                p.Outlined(Sdf.Poly(130, 242, 170, 232, 130, 218), m, Outline, 3);
            }
            return p;
        }

        /// <summary>Купа уламків дерева й каменю (256x256) на місці зруйнованої будівлі.</summary>
        public static Texture2D BuildingRubble()
        {
            Pix p = new Pix(256, 256);
            p.Outlined(Sdf.Ellipse(128, 60, 92, 30), StoneDark, Outline, 4);
            System.Random rnd = new System.Random(11);
            for (int i = 0; i < 8; i++)
            {
                float x = 128 + ((float)rnd.NextDouble() - 0.5f) * 140f;
                float y = 60 + ((float)rnd.NextDouble() - 0.3f) * 36f;
                float s = 12 + (float)rnd.NextDouble() * 14;
                p.Outlined(Sdf.Poly(x - s, y - s * 0.5f, x + s * 0.8f, y - s * 0.6f, x + s * 0.4f, y + s * 0.7f, x - s * 0.6f, y + s * 0.5f),
                    Color.Lerp(Stone, StoneLight, (float)rnd.NextDouble()), Outline, 3);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = 70 + i * 40;
                float a = ((float)rnd.NextDouble() - 0.5f) * 1.2f;
                p.Outlined(Sdf.Seg(x, 62, x + Mathf.Sin(a) * 40, 62 + Mathf.Cos(a) * 34, 5), i % 2 == 0 ? Wood : WoodLight, Outline, 2);
            }
            return p.ToTexture();
        }

        /// <summary>Клітинка сітки розміщення (64x64): біла лінія 2 px знизу й зліва; при тайлінгу утворює сітку.</summary>
        public static Texture2D GridCell()
        {
            Pix p = new Pix(64, 64);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    if (x < 2 || y < 2) p.c[y * 64 + x] = Color.white;
            return p.ToTexture();
        }

        /// <summary>Тимчасовий спрайт яйця Фенікса (512x512): сяюче яйце з тріщинами кольору команди у гнізді жару.</summary>
        public static Texture2D PhoenixEgg(bool blue)
        {
            Pix p = new Pix(512, 512);
            Color m = Main(blue), core = Core(blue);
            Color darkStone = new Color(0.18f, 0.16f, 0.22f);
            Color ember = blue ? new Color(0.25f, 0.72f, 1f, 0.7f) : new Color(1f, 0.45f, 0.16f, 0.7f);
            p.Glow(256, 235, 210, ember, 2.0f);
            // Гніздо з каменю та жару біля основи
            p.OutlinedGrad(Sdf.Ellipse(256, 112, 168, 62), new Color(0.36f, 0.34f, 0.40f), darkStone, 50, 170, Outline, 8);
            p.Glow(256, 128, 130, core * new Color(1, 1, 1, 0.55f), 2.2f);
            // Овал яйця (основа біля низу)
            Func<float, float, float> eggSdf = (x, y) =>
            {
                float nx = (x - 256f) / (128f * (1f - Mathf.Clamp01((y - 110f) / 340f) * 0.22f));
                float ny = (y - 255f) / 172f;
                return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * 140f;
            };
            p.OutlinedGrad(eggSdf, Color.Lerp(darkStone, m, 0.45f), darkStone, 90, 420, Outline, 10);
            // Сяючі руни / тріщини на шкаралупі
            p.Stroke(Sdf.Seg(256, 155, 224, 240, 2), core, 10);
            p.Stroke(Sdf.Seg(224, 240, 282, 315, 2), core, 10);
            p.Stroke(Sdf.Seg(282, 315, 250, 385, 2), core, 8);
            p.Stroke(Sdf.Seg(224, 240, 178, 275, 2), m, 7);
            p.Stroke(Sdf.Seg(282, 315, 326, 282, 2), m, 7);
            p.Glow(256, 265, 95, Color.white * new Color(1, 1, 1, 0.55f), 2.5f);
            return p.ToTexture();
        }
    }
}
