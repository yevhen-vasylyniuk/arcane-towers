using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Смужка енергії — колба з рідиною. Рідина тече й булькає, неповна одиниця темніша за повні,
    /// кожна нова одиниця спалахує, витрачене згасає світлим слідом, повна колба переливається.
    /// </summary>
    public class EnergyBar : MonoBehaviour
    {
        [SerializeField] private RectTransform liquid;      // маска: її ширина = рівень рідини
        [SerializeField] private RectTransform front;       // опукла передня кромка
        [SerializeField] private RectTransform[] flows;     // два шари течії
        [SerializeField] private RectTransform[] bubbles;
        [SerializeField] private RectTransform unfinished;  // затемнення неповної одиниці
        [SerializeField] private Image spent;               // слід витраченої енергії
        [SerializeField] private Image flash;               // спалах нової одиниці
        [SerializeField] private RectTransform shine;       // відблиск повної колби
        [SerializeField] private RectTransform gem;
        [SerializeField] private Image gemGlow;
        [SerializeField] private Text label;
        [SerializeField] private float startX = 78f;        // де на колбі 0
        [SerializeField] private float length = 852f;       // довжина від 0 до максимуму
        [SerializeField] private float flowPeriod = 320f;

        private const float Tip = 8f;   // остання частка колби загострена: далі рідину показує лише кромка
        private const float SpendTime = 0.5f, FlashTime = 0.45f, ShineEvery = 1.8f;

        private float shown = -1f;      // рівень, який видно (наздоганяє справжній)
        private float last;             // справжній рівень минулого кадру
        private float flowTime;
        private float spentT = 1f, spentTop;
        private float flashT = 1f;
        private float gemPunch;
        private float fullT;
        private int whole = -1;

        /// <summary>Показує енергію. rate — множник швидкості (в останню хвилину рідина тече швидше).</summary>
        public void Show(float current, int max, float rate)
        {
            float dt = Time.deltaTime;
            float unit = length / Mathf.Max(1, max);
            if (shown < 0f) { shown = last = current; whole = Mathf.FloorToInt(current); label.text = whole.ToString(); }

            // Витрата: рівень швидко падає, а на його місці згасає слід.
            if (current < last - 0.5f)
            {
                spentTop = spentT < 1f ? Mathf.Max(spentTop, shown) : shown;
                spentT = 0f;
                gemPunch = -1f;
            }
            last = current;
            shown = Mathf.Lerp(shown, current, 1f - Mathf.Exp(-dt * 14f));
            if (Mathf.Abs(shown - current) < 0.01f) shown = current;

            int now = Mathf.FloorToInt(current);
            if (now != whole)
            {
                if (now > whole)
                {
                    flashT = 0f;
                    gemPunch = 1f;
                    Place((RectTransform)flash.transform, startX + (now - 1) * unit, now >= max ? unit - Tip : unit);
                }
                whole = now;
                label.text = now.ToString();
            }

            float brim = startX + length - Tip;
            float over = Mathf.Max(0f, startX + shown * unit - brim);
            float end = startX + shown * unit - over;
            float left = liquid.anchoredPosition.x;
            liquid.sizeDelta = new Vector2(end - left, liquid.sizeDelta.y);
            front.anchoredPosition = new Vector2(end - 0.5f, front.anchoredPosition.y);
            front.localScale = new Vector3(over > 0f ? 1f + 0.03f * over : 1f + 0.18f * Mathf.Sin(flowTime * 5f), 1f, 1f);

            // Темніша та частина, що ще не стала цілою одиницею.
            float done = startX + Mathf.Min(whole, shown) * unit;
            Place(unfinished, done - left, Mathf.Max(0f, end - done));

            flowTime += dt * rate;
            for (int i = 0; i < flows.Length; i++)
                flows[i].anchoredPosition = new Vector2(Mathf.Repeat(flowTime * (46f + 34f * i) + i * 130f, flowPeriod) - flowPeriod, 0f);
            MoveBubbles(end - left);

            spentT = Mathf.Min(1f, spentT + dt / SpendTime);
            Place((RectTransform)spent.transform, end, Mathf.Max(0f, Mathf.Min(startX + spentTop * unit, brim) - end));
            SetAlpha(spent, spentT >= 1f ? 0f : 0.7f * (1f - spentT) * (1f - spentT));
            flashT = Mathf.Min(1f, flashT + dt / FlashTime);
            SetAlpha(flash, 0.6f * (1f - flashT) * (1f - flashT));

            bool full = current >= max;
            fullT = full ? fullT + dt : 0f;
            float pass = Mathf.Repeat(fullT, ShineEvery) / 0.7f;
            shine.gameObject.SetActive(full && pass < 1f);
            shine.anchoredPosition = new Vector2(Mathf.Lerp(-120f, length + 120f, pass), 0f);

            gemPunch = Mathf.MoveTowards(gemPunch, 0f, dt * 4f);
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(fullT * 5f) : 0f;
            float scale = 1f + 0.16f * gemPunch * Mathf.Abs(gemPunch) + 0.05f * pulse;
            gem.localScale = new Vector3(scale, scale, 1f);
            SetAlpha(gemGlow, 0.35f + 0.5f * Mathf.Max(0f, gemPunch) + 0.45f * pulse);
        }

        /// <summary>Бульбашки пливуть за течією й спливають угору; за рівнем рідини їх ховає маска.</summary>
        private void MoveBubbles(float width)
        {
            float height = liquid.sizeDelta.y;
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

        private static void Place(RectTransform rt, float x, float width)
        {
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
        }

        private static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
