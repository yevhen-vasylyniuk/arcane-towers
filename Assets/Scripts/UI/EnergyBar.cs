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
        [SerializeField] private LiquidTube liquid;
        [SerializeField] private RectTransform unfinished;  // затемнення неповної одиниці
        [SerializeField] private Image spent;               // слід витраченої енергії
        [SerializeField] private Image flash;               // спалах нової одиниці
        [SerializeField] private RectTransform shine;       // відблиск повної колби
        [SerializeField] private RectTransform gem;
        [SerializeField] private Image gemGlow;
        [SerializeField] private Text label;
        [SerializeField] private float startX = 78f;        // де на колбі 0
        [SerializeField] private float length = 852f;       // довжина від 0 до максимуму

        private const float Tip = 8f;   // остання частка колби загострена: далі рідину показує лише кромка
        private const float SpendTime = 0.5f, FlashTime = 0.45f, ShineEvery = 1.8f;

        private float shown = -1f;      // рівень, який видно (наздоганяє справжній)
        private float last;             // справжній рівень минулого кадру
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
            liquid.Fill(end, dt * rate, 0.03f * over);

            // Темніша та частина, що ще не стала цілою одиницею.
            float done = startX + Mathf.Min(whole, shown) * unit;
            Place(unfinished, done - liquid.Left, Mathf.Max(0f, end - done));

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
