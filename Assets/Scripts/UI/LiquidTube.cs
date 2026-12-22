using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Рідина в колбі: рівень, опукла передня кромка, два шари течії й бульбашки.
    /// Спільна для смужки енергії та екрана завантаження.
    /// </summary>
    public class LiquidTube : MonoBehaviour
    {
        [SerializeField] private RectTransform front;       // опукла передня кромка
        [SerializeField] private RectTransform[] flows;     // шари течії
        [SerializeField] private RectTransform[] bubbles;
        [SerializeField] private float flowPeriod = 320f;

        private RectTransform rt;
        private float flowTime;

        /// <summary>Лівий край рідини в координатах колби.</summary>
        public float Left => Rt.anchoredPosition.x;

        private RectTransform Rt => rt != null ? rt : rt = (RectTransform)transform;   // сам об'єкт — маска, її ширина = рівень

        /// <summary>Наливає рідину до точки end. dt — крок течії, bulge — наскільки кромка ширша за звичайну.</summary>
        public void Fill(float end, float dt, float bulge = 0f)
        {
            flowTime += dt;
            float width = Mathf.Max(0f, end - Left);
            Rt.sizeDelta = new Vector2(width, Rt.sizeDelta.y);
            front.anchoredPosition = new Vector2(end - 0.5f, front.anchoredPosition.y);
            front.localScale = new Vector3(bulge > 0f ? 1f + bulge : 1f + 0.18f * Mathf.Sin(flowTime * 5f), 1f, 1f);
            for (int i = 0; i < flows.Length; i++)
                flows[i].anchoredPosition = new Vector2(Mathf.Repeat(flowTime * (46f + 34f * i) + i * 130f, flowPeriod) - flowPeriod, 0f);
            MoveBubbles(width);
        }

        /// <summary>Бульбашки пливуть за течією й спливають угору; за рівнем рідини їх ховає маска.</summary>
        private void MoveBubbles(float width)
        {
            float height = Rt.sizeDelta.y;
            for (int i = 0; i < bubbles.Length; i++)
            {
                float seed = i * 0.618f;
                float life = flowTime * (0.22f + 0.05f * (i % 4)) + seed;
                float t = Mathf.Repeat(life, 1f);
                float x = Mathf.Repeat(seed * 3.7f + Mathf.Floor(life) * 0.37f, 1f) * width + t * 60f;
                float y = Mathf.Lerp(-0.42f, 0.36f, t) * height;
                bubbles[i].anchoredPosition = new Vector2(x + Mathf.Sin(t * 12f + i) * 3f, y);
                float s = (0.55f + 0.2f * (i % 3)) * Mathf.Clamp01(Mathf.Min(t * 6f, (1f - t) * 10f));
                bubbles[i].localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
