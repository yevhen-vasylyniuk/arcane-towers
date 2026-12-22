using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Один слот руки: іконка, вартість, назва, затемнення та прогрес енергії, виділення.
    /// Клік вибирає/знімає вибір, перетягування кидає карту на арену. Має прості анімації (поява, струс).
    /// Об'єкт має бути raycast-ціллю (напр. frame або фон з Image).
    /// </summary>
    public class CardView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image icon;
        [SerializeField] private Image frame;
        [SerializeField] private Text costText;
        [SerializeField] private Text nameText;
        [SerializeField] private Image dimOverlay;
        [SerializeField] private Image energyProgress;      // та сама картинка, що наповнюється знизу
        [SerializeField] private Image energyLine;          // сяйна лінія рівня
        [SerializeField] private Image readyFlash;          // спалах, коли енергії вистачило
        [SerializeField] private GameObject selectedHighlight;

        private const float PopDuration = 0.3f;
        private const float ShakeDuration = 0.35f;

        private UIManager owner;
        private int slot;
        private CardData current;
        private bool selected;
        private bool dragging;
        private float popT = 1f;
        private float shakeT = 1f;
        private float selectScale = 1f;
        private bool affordable = true;
        private bool fresh = true;          // нову карту показуємо одразу, без спалаху
        private float progress, progressShown;
        private float readyT = 1f;

        /// <summary>Прив'язує слот до UIManager.</summary>
        public void Bind(UIManager ui, int slotIndex)
        {
            owner = ui;
            slot = slotIndex;
        }

        /// <summary>Показує карту; якщо карта змінилась — запускає анімацію "поп".</summary>
        public void Show(CardData card)
        {
            bool changed = card != current;
            current = card;
            bool has = card != null;

            if (icon != null) { icon.enabled = has; if (has) icon.sprite = card.icon; }
            if (energyProgress != null && has) energyProgress.sprite = card.icon;
            if (costText != null) costText.text = has ? card.cost.ToString() : "";
            if (nameText != null) nameText.text = has ? SplitLongName(card.displayName) : "";
            if (changed && has) popT = 0f;
            if (changed) fresh = true;
        }

        /// <summary>Довгу назву (14+ символів) ділить на два рядки по першому пробілу, щоб шрифт лишався великим.</summary>
        private static string SplitLongName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName) || displayName.Length < 14) return displayName;
            int space = displayName.IndexOf(' ');
            if (space <= 0) return displayName;
            return displayName.Substring(0, space) + "\n" + displayName.Substring(space + 1);
        }

        /// <summary>Доступність карти: затемнення та заповнення прогресу енергії (0..1).</summary>
        public void SetAffordable(bool value, float progress01)
        {
            progress = Mathf.Clamp01(progress01);
            if (fresh) progressShown = progress;
            else if (value && !affordable) readyT = 0f;
            affordable = value;
            fresh = false;
            if (dimOverlay != null) dimOverlay.enabled = !value;
            if (energyProgress != null) energyProgress.enabled = !value;
            if (energyLine != null) energyLine.enabled = !value && progress > 0.01f;
        }

        private void AnimateEnergy(float dt)
        {
            progressShown = Mathf.Lerp(progressShown, progress, 1f - Mathf.Exp(-dt * 12f));
            if (energyProgress != null) energyProgress.fillAmount = progressShown;
            if (energyLine != null)
            {
                RectTransform line = energyLine.rectTransform;
                line.anchorMin = new Vector2(0f, progressShown);
                line.anchorMax = new Vector2(1f, progressShown);
            }
            if (readyFlash == null) return;
            readyT = Mathf.Min(1f, readyT + dt / 0.4f);
            Color c = readyFlash.color;
            c.a = 0.38f * (1f - readyT) * (1f - readyT);
            readyFlash.color = c;
        }

        /// <summary>Вибрано/не вибрано (підсвітка + рамка).</summary>
        public void SetSelected(bool value)
        {
            selected = value;
            if (selectedHighlight != null) selectedHighlight.SetActive(value);
            if (frame != null) frame.color = value ? new Color(1f, 0.9f, 0.4f, 1f) : Color.white;
        }

        /// <summary>Струс карти при відмові.</summary>
        public void Shake()
        {
            shakeT = 0f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            AnimateEnergy(dt);

            // Плавне збільшення вибраної карти.
            float targetSel = selected ? 1.08f : 1f;
            selectScale = Mathf.MoveTowards(selectScale, targetSel, dt * 1.2f);

            // Анімація появи: 0.6 -> перельот 1.15 -> 1.
            float popScale = 1f;
            if (popT < 1f)
            {
                popT = Mathf.Min(1f, popT + dt / PopDuration);
                popScale = popT < 0.6f ? Mathf.Lerp(0.6f, 1.15f, popT / 0.6f) : Mathf.Lerp(1.15f, 1f, (popT - 0.6f) / 0.4f);
            }
            float s = selectScale * popScale * (1f + 0.06f * Mathf.Sin(readyT * Mathf.PI));
            transform.localScale = new Vector3(s, s, 1f);

            // Струс — хитання навколо осі Z (безпечно для Layout Group).
            float rot = 0f;
            if (shakeT < 1f)
            {
                shakeT = Mathf.Min(1f, shakeT + dt / ShakeDuration);
                rot = Mathf.Sin(shakeT * 40f) * 9f * (1f - shakeT);
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, rot);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner != null) owner.OnCardClicked(slot);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner == null || owner.InputBlocked) return;
            dragging = true;
            owner.OnCardDragBegin(slot, eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging && owner != null) owner.OnCardDrag(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            if (owner == null) return;

            // Відпустили над самою карткою — це скасування, карта лишається вибраною.
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null ? canvas.rootCanvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, eventData.position, cam))
                return;

            owner.OnCardDragEnd(slot, eventData.position);
        }
    }
}
