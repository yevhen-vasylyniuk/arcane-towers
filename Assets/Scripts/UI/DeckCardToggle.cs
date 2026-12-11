using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Одна картка в конструкторі колоди: показує дані карти і мітку "в колоді".
    /// Клік повідомляє DeckBuilderUI через колбек.
    /// </summary>
    public class DeckCardToggle : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text nameText;
        [SerializeField] private Text costText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private GameObject selectedMark;
        [SerializeField] private GameObject lockedOverlay;
        [SerializeField] private Text lockedText;
        [SerializeField] private Button button;

        private bool selected;
        private bool locked;
        private Action<DeckCardToggle> onClick;

        /// <summary>Карта, яку представляє цей елемент.</summary>
        public CardData Card { get; private set; }

        /// <summary>Чи заблокована карта (ще не досягнуто потрібної кількості перемог).</summary>
        public bool Locked => locked;

        /// <summary>Чи карта обрана в колоду (оновлює мітку).</summary>
        public bool Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                if (selectedMark != null) selectedMark.SetActive(value);
            }
        }

        /// <summary>Заповнює елемент даними карти та задає обробник кліку.</summary>
        public void Setup(CardData card, bool isSelected, Action<DeckCardToggle> clickCallback)
        {
            Card = card;
            onClick = clickCallback;
            if (icon != null) { icon.sprite = card.icon; icon.enabled = card.icon != null; }
            if (nameText != null) nameText.text = card.displayName;
            if (costText != null) costText.text = card.cost.ToString();
            if (descriptionText != null) descriptionText.text = card.description;
            Selected = isSelected;
            SetLocked(false, "");

            if (button != null)
            {
                button.onClick.RemoveListener(OnButton);
                button.onClick.AddListener(OnButton);
            }
        }

        /// <summary>Вмикає або вимикає заблокований стан картки (сірий вигляд, замок, підпис вимоги).</summary>
        public void SetLocked(bool isLocked, string requirementText)
        {
            locked = isLocked;
            if (locked) Selected = false;
            if (lockedOverlay != null) lockedOverlay.SetActive(locked);
            if (lockedText != null && !string.IsNullOrEmpty(requirementText)) lockedText.text = requirementText;
            if (button != null) button.interactable = !locked;
            if (icon != null) icon.color = locked ? new Color(0.38f, 0.40f, 0.46f, 1f) : Color.white;
            if (nameText != null) nameText.color = locked ? new Color(0.68f, 0.68f, 0.74f, 1f) : new Color(1f, 0.85f, 0.3f, 1f);
            if (descriptionText != null) descriptionText.gameObject.SetActive(!locked);
        }

        private void OnButton()
        {
            if (locked) return;
            AudioManager.Play(SfxId.Click);
            if (onClick != null) onClick(this);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnButton);
        }
    }
}
