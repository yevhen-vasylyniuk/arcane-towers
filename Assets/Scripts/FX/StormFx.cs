using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Оживляє малюнок menu_bg: блискавки між кристалами веж, пульс сяйва в центрі та іскри, що злітають угору.
    /// Точки задано в пікселях малюнка 1080×1920 від лівого верхнього кута.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class StormFx : MaskableGraphic
    {
        private static readonly Vector2 Center = new Vector2(540f, 783f);
        private static readonly Vector2[] From =
        {
            new Vector2(186f, 640f), new Vector2(900f, 645f), new Vector2(217f, 907f), new Vector2(865f, 907f)
        };
        private static readonly Color Blue = new Color(0.35f, 0.85f, 1f), Red = new Color(1f, 0.42f, 0.28f), Violet = new Color(0.85f, 0.7f, 1f);

        private const int Joints = 15, EmberCount = 34;
        private const float Redraw = 0.065f;        // як часто блискавка міняє форму

        private readonly float[,] offsets = new float[4, Joints + 1];
        private readonly float[] power = new float[4];
        private float nextShape;

        private static float Now => Time.unscaledTime;

        private void Update()
        {
            if (Now >= nextShape)
            {
                nextShape = Now + Redraw;
                for (int b = 0; b < From.Length; b++)
                {
                    power[b] = Random.value < 0.22f ? 0.15f : Random.Range(0.55f, 1f);
                    float drift = 0f;
                    for (int i = 1; i < Joints; i++)
                    {
                        drift = drift * 0.55f + Random.Range(-1f, 1f);
                        offsets[b, i] = drift * 17f * Mathf.Sin(Mathf.PI * i / Joints);
                    }
                }
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int b = 0; b < From.Length; b++)
            {
                Color c = b % 2 == 0 ? Blue : Red;
                Glow(vh, From[b], (b < 2 ? 120f : 80f) + 12f * Mathf.Sin(Now * 3f + b), c, 0.22f + 0.16f * power[b]);
                Bolt(vh, b, 15f, c, 0.45f);
                Bolt(vh, b, 4.2f, Color.Lerp(c, Color.white, 0.8f), 1f);
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Now * 4.2f);
            Glow(vh, Center, 230f + 30f * pulse, Violet, 0.28f + 0.14f * pulse);
            Glow(vh, Center, 90f + 18f * pulse, Color.white, 0.45f + 0.25f * pulse);
            Embers(vh);
        }

        private void Bolt(VertexHelper vh, int b, float width, Color c, float alpha)
        {
            Vector2 dir = Center - From[b];
            Vector2 side = new Vector2(-dir.y, dir.x).normalized;
            c.a = alpha * power[b];
            Color clear = c;
            clear.a = 0f;
            int first = vh.currentVertCount;
            for (int i = 0; i <= Joints; i++)
            {
                Vector2 p = Vector2.Lerp(From[b], Center, (float)i / Joints) + side * offsets[b, i];
                Vert(vh, p - side * width, clear);
                Vert(vh, p, c);
                Vert(vh, p + side * width, clear);
                if (i == 0) continue;
                int v = first + i * 3;
                Quad(vh, v - 3, v - 2, v + 1, v);
                Quad(vh, v - 2, v - 1, v + 2, v + 1);
            }
        }

        /// <summary>М'яке кругле сяйво: яскравий центр, середнє кільце, прозорий край.</summary>
        private void Glow(VertexHelper vh, Vector2 p, float radius, Color c, float alpha, int sides = 20)
        {
            int first = vh.currentVertCount;
            c.a = alpha;
            Vert(vh, p, c);
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                c.a = alpha * 0.32f;
                Vert(vh, p + d * 0.42f, c);
                c.a = 0f;
                Vert(vh, p + d, c);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + 1 + i * 2, b = first + 1 + (i + 1) % sides * 2;
                vh.AddTriangle(first, a, b);
                Quad(vh, a, a + 1, b + 1, b);
            }
        }

        /// <summary>Іскри з прірви: кожна летить угору своїм шляхом, спалахує й гасне.</summary>
        private void Embers(VertexHelper vh)
        {
            for (int i = 0; i < EmberCount; i++)
            {
                float seed = i * 0.6180340f;
                float life = Now * (0.07f + 0.05f * Mathf.Repeat(seed * 7f, 1f)) + seed * 5f;
                float t = Mathf.Repeat(life, 1f);
                float lane = Mathf.Repeat(seed * 3.3f + Mathf.Floor(life) * 0.377f, 1f);
                float x = lane * 1080f + Mathf.Sin(t * 9f + i) * 34f;
                float y = Mathf.Lerp(1720f, 620f, t);
                float alpha = Mathf.Sin(Mathf.PI * t) * (0.65f + 0.35f * Mathf.Sin(Now * 7f + i * 2f));
                Color c = lane < 0.42f ? Blue : new Color(1f, 0.66f, 0.32f);
                Glow(vh, new Vector2(x, y), 9f + 5f * Mathf.Repeat(seed * 5f, 1f), Color.Lerp(c, Color.white, 0.35f), alpha, 6);
            }
        }

        private void Vert(VertexHelper vh, Vector2 p, Color c)
        {
            Rect r = rectTransform.rect;
            vh.AddVert(new Vector3(r.xMin + p.x / 1080f * r.width, r.yMax - p.y / 1920f * r.height), c * color, Vector2.zero);
        }

        private static void Quad(VertexHelper vh, int a, int b, int c, int d)
        {
            vh.AddTriangle(a, b, c);
            vh.AddTriangle(a, c, d);
        }
    }
}
