using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Світова смужка здоров'я над юнітом або вежею. Стежить за Health.Normalized,
    /// показує число HP, ховається при повному здоров'ї (опційно) і зникає, коли юніт помер.
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Text label;
        [SerializeField] private bool hideWhenFull = true;
        [SerializeField] private Color playerColor = new Color(0.3f, 0.7f, 1f, 1f);
        [SerializeField] private Color enemyColor = new Color(1f, 0.3f, 0.3f, 1f);

        private Health health;
        private CanvasGroup group;

        private void Awake()
        {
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

            if (fill != null) fill.color = health.Team == Team.Player ? playerColor : enemyColor;
            health.Damaged += OnChanged;
            health.Healed += OnChanged;
            health.Died += OnDied;
            Refresh();
        }

        private void OnChanged(Health h, float amount)
        {
            Refresh();
        }

        private void OnDied(Health h)
        {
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
            if (group != null) group.alpha = visible ? 1f : 0f;
        }

        private void Unsubscribe()
        {
            if (health == null) return;
            health.Damaged -= OnChanged;
            health.Healed -= OnChanged;
            health.Died -= OnDied;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }
    }
}
