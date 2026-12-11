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
        [SerializeField] private Button button;

        private bool selected;
        private Action<DeckCardToggle> onClick;

        /// <summary>Карта, яку представляє цей елемент.</summary>
        public CardData Card { get; private set; }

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

            if (button != null)
            {
                button.onClick.RemoveListener(OnButton);
                button.onClick.AddListener(OnButton);
            }
        }

        private void OnButton()
        {
            AudioManager.Play(SfxId.Click);
            if (onClick != null) onClick(this);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnButton);
        }
    }
}
