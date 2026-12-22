using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Металевий вигляд тексту, як у відліку перед боєм: темна обводка, об'ємний край унизу
    /// і перехід кольору на кожній літері зі зламом посередині. Відтінки рахує від кольору самого Text,
    /// тому працює і для золотих, і для білих, і для червоних написів.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class LetterStyle : BaseMeshEffect
    {
        [SerializeField] private float outline = 2f;   // товщина обводки, пікселі інтерфейсу
        [SerializeField] private float depth = 2f;     // висота об'ємного краю

        private static readonly Color OutlineColor = new Color(0.055f, 0.055f, 0.11f, 1f);
        private static readonly List<UIVertex> Source = new List<UIVertex>();
        private static readonly List<UIVertex> Result = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Source.Clear();
            Result.Clear();
            vh.GetUIVertexStream(Source);

            // Обводка: копії по колу, унизу — навколо об'ємного краю.
            const int Around = 8;
            for (int i = 0; i < Around; i++)
            {
                float a = i * Mathf.PI * 2f / Around;
                float y = Mathf.Sin(a) * outline;
                AddFlat(Mathf.Cos(a) * outline, y < 0.01f ? y - depth : y, OutlineColor, 0f);
            }
            int steps = depth > 0f ? Mathf.Clamp(Mathf.CeilToInt(depth / 2f), 1, 4) : 0;
            for (int i = steps; i > 0; i--) AddFlat(0f, -depth * i / steps, Color.black, 0.42f);
            AddFaces();

            vh.Clear();
            vh.AddUIVertexTriangleStream(Result);
        }

        /// <summary>Копія всіх літер зі зсувом одним кольором; own — частка власного кольору тексту.</summary>
        private static void AddFlat(float dx, float dy, Color color, float own)
        {
            for (int i = 0; i < Source.Count; i++)
            {
                UIVertex v = Source[i];
                Color c = v.color;
                v.position += new Vector3(dx, dy, 0f);
                v.color = new Color(color.r + c.r * own, color.g + c.g * own * 0.85f, color.b + c.b * own * 0.85f, c.a);
                Result.Add(v);
            }
        }

        /// <summary>Лице літер: світлий верх, темніша смуга трохи нижче середини, знову світліший низ.</summary>
        private static void AddFaces()
        {
            // Кожна літера — 6 вершин: ЛВ, ПВ, ПН, ПН, ЛН, ЛВ.
            for (int i = 0; i + 5 < Source.Count; i += 6)
            {
                UIVertex tl = Source[i], tr = Source[i + 1], br = Source[i + 2], bl = Source[i + 4];
                Color c = tl.color;
                Color top = Color.Lerp(c, Color.white, 0.62f);
                Color upper = Color.Lerp(c, Color.white, 0.10f);
                // Кольорові літери темнішають у тепліший бік, білі — у холодний сталевий.
                float gray = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) / Mathf.Max(0.01f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                Color shade = Color.Lerp(new Color(0.93f, 0.80f, 0.80f), new Color(0.76f, 0.81f, 0.90f), Mathf.Clamp01((gray - 0.5f) * 2.5f));
                Color lower = new Color(c.r * shade.r, c.g * shade.g, c.b * shade.b, c.a);
                Color bottom = Color.Lerp(c, Color.white, 0.12f);
                top.a = upper.a = bottom.a = c.a;
                Band(tl, tr, br, bl, 0f, 0.47f, top, upper);
                Band(tl, tr, br, bl, 0.47f, 0.55f, upper, lower);
                Band(tl, tr, br, bl, 0.55f, 1f, lower, bottom);
            }
        }

        private static void Band(UIVertex tl, UIVertex tr, UIVertex br, UIVertex bl, float from, float to, Color a, Color b)
        {
            UIVertex v0 = Mix(tl, bl, from, a), v1 = Mix(tr, br, from, a);
            UIVertex v2 = Mix(tr, br, to, b), v3 = Mix(tl, bl, to, b);
            Result.Add(v0); Result.Add(v1); Result.Add(v2);
            Result.Add(v2); Result.Add(v3); Result.Add(v0);
        }

        private static UIVertex Mix(UIVertex a, UIVertex b, float t, Color color)
        {
            a.position = Vector3.Lerp(a.position, b.position, t);
            a.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            a.color = color;
            return a;
        }
    }
}
