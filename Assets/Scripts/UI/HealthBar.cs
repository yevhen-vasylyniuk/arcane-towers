using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Світова смужка здоров'я над юнітом або вежею. Стежить за Health.Normalized,
    /// показує число HP, ховається при повному здоров'ї (опційно) і зникає, коли юніт помер.
    /// Після влучання втрачена частина ще мить світиться (trail), а коли HP мало — смужка пульсує.
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image trail;     // світлий слід щойно втраченого HP
        [SerializeField] private Image gem;       // кристал кольору команди
        [SerializeField] private Text label;
        [SerializeField] private bool hideWhenFull = true;
        [SerializeField] private Color playerColor = new Color(0.28f, 0.72f, 1f, 1f);
        [SerializeField] private Color enemyColor = new Color(1f, 0.31f, 0.25f, 1f);

        private Health health;
        private CanvasGroup group;
        private Color barColor = Color.white;
        private float shown = 1f;          // скільки показує trail
        private float trailDelay;
        private float punch;               // 1 → 0: поштовх смужки від влучання
        private float deadTime = -1f;
        private Vector3 baseScale;

        private const float TrailDelay = 0.3f;
        private const float LowHp = 0.25f;
        private const float DeadHold = 1f;       // скільки секунд після знищення ще видно «0»
        private static readonly Color TrailColor = new Color(1f, 0.93f, 0.7f, 1f);

        private void Awake()
        {
            baseScale = transform.localScale;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();

            // Смужка завжди поверх спрайтів світу.
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = 8000;
            }
        }

        /// <summary>Прив'язує смужку до здоров'я власника.</summary>
        public void Bind(Health h)
        {
            Unsubscribe();
            health = h;
            if (health == null) return;

            barColor = health.Team == Team.Player ? playerColor : enemyColor;
            if (fill != null) fill.color = barColor;
            if (gem != null) gem.color = barColor;
            if (trail != null) trail.color = TrailColor;
            shown = health.Normalized;
            deadTime = -1f;
            health.Damaged += OnDamaged;
            health.Healed += OnChanged;
            health.Died += OnDied;
            Refresh();
        }

        private void OnChanged(Health h, float amount)
        {
            Refresh();
        }

        private void OnDamaged(Health h, float amount)
        {
            if (shown - health.Normalized > 0.001f && trailDelay <= 0f) trailDelay = TrailDelay;
            if (label != null) punch = 1f;       // здригаються лише великі смужки веж
            Refresh();
        }

        private void Update()
        {
            if (health == null) return;
            float dt = Time.deltaTime;
            float n = health.Normalized;

            if (n >= shown) shown = n;
            else if (trailDelay > 0f) trailDelay -= dt;
            else shown = Mathf.MoveTowards(shown, n, dt * Mathf.Max(0.25f, (shown - n) * 4f));
            if (trail != null && !Mathf.Approximately(trail.fillAmount, shown)) trail.fillAmount = shown;

            if (fill != null)
            {
                float pulse = n > 0f && n < LowHp ? 0.5f + 0.5f * Mathf.Sin(Time.time * 8f) : 0f;
                Color c = Color.Lerp(barColor, Color.white, pulse * 0.45f);
                if (fill.color != c) fill.color = c;
            }

            if (punch > 0f)
            {
                punch = Mathf.Max(0f, punch - dt * 7f);
                transform.localScale = baseScale * (1f + 0.06f * punch);
            }

            // Знищена вежа: «0» видно ще мить, далі смужка тане й не висить над руїнами.
            if (deadTime >= 0f && group != null)
            {
                deadTime += dt;
                group.alpha = Mathf.Clamp01(1f - (deadTime - DeadHold) / 0.5f);
            }
        }

        private void OnDied(Health h)
        {
            if (health.Kind == TargetKind.Building) deadTime = 0f;
            Refresh();
        }

        /// <summary>Оновлює заповнення, текст і видимість (публічний: будівлі з таймером життя змінюють HP без подій).</summary>
        public void Refresh()
        {
            if (health == null) return;
            float n = health.Normalized;

            if (fill != null)
            {
                if (fill.type == Image.Type.Filled && fill.sprite != null)
                {
                    fill.fillAmount = n;
                }
                else
                {
                    // Без filled-спрайта: звужуємо прямокутник по ширині батьківського.
                    RectTransform rt = fill.rectTransform;
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(n, 1f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
            if (label != null) label.text = Mathf.CeilToInt(health.Current).ToString();

            bool visible = true;
            if (health.IsDead) visible = health.Kind == TargetKind.Building; // вежі показують 0
            else if (hideWhenFull && n >= 0.999f) visible = false;
            if (group != null && deadTime < 0f) group.alpha = visible ? 1f : 0f;
        }

        private void Unsubscribe()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Healed -= OnChanged;
            health.Died -= OnDied;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }
    }
}
