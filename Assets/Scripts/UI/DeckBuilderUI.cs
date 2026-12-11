using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Конструктор колоди: сітка карток з config.allCards, вибір рівно deckSize карт,
    /// перевірка через config.IsDeckValid, показ причини помилки та автозбереження в MatchSettings.PlayerDeck.
    /// </summary>
    public class DeckBuilderUI : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private Transform gridRoot;
        [SerializeField] private DeckCardToggle cardTogglePrefab;
        [SerializeField] private Text statusText;
        [SerializeField] private Button confirmButton;

        /// <summary>Подія: колоду підтверджено (для сумісності, якщо є кнопка підтвердження).</summary>
        public event Action Confirmed;

        /// <summary>Подія: змінилась коректність поточної колоди (валідність та підказка).</summary>
        public event Action<bool, string> ValidityChanged;

        /// <summary>Чи є поточний вибір карт коректною колодою.</summary>
        public bool IsCurrentDeckValid { get; private set; } = true;

        /// <summary>Коротка причина, чому колода ще не готова (порожньо, якщо готова).</summary>
        public string InvalidReason { get; private set; } = "";

        private readonly List<DeckCardToggle> toggles = new List<DeckCardToggle>();
        private bool built;

        private void Awake()
        {
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
        }

        private void OnEnable()
        {
            // При першому відкритті заповнюємо сітку зі збереженої колоди; при повторному перемиканні
            // вкладок зберігаємо незавершений вибір гравця, щоб він не скидався.
            if (!built) Refresh();
            else UpdateStatus();
        }

        private void OnDestroy()
        {
            if (confirmButton != null) confirmButton.onClick.RemoveListener(OnConfirm);
        }

        /// <summary>Будує сітку (один раз) і виставляє вибір із поточної колоди гравця.</summary>
        public void Refresh()
        {
            if (config == null || gridRoot == null || cardTogglePrefab == null) return;
            if (!built) Build();

            IList<CardData> source = MatchSettings.PlayerDeck != null ? (IList<CardData>)MatchSettings.PlayerDeck : config.defaultDeck;
            for (int i = 0; i < toggles.Count; i++)
                toggles[i].Selected = source != null && Contains(source, toggles[i].Card);
            UpdateStatus();
        }

        /// <summary>Створює по одному елементу на кожну карту з config.allCards.</summary>
        private void Build()
        {
            built = true;
            if (config.allCards == null) return;
            for (int i = 0; i < config.allCards.Length; i++)
            {
                CardData card = config.allCards[i];
                if (card == null) continue;
                DeckCardToggle t = Instantiate(cardTogglePrefab, gridRoot);
                t.Setup(card, false, OnToggleClicked);
                toggles.Add(t);
            }
        }

        /// <summary>Клік по картці: додати/прибрати з колоди (не більше deckSize).</summary>
        private void OnToggleClicked(DeckCardToggle t)
        {
            if (!t.Selected && CountSelected() >= config.deckSize)
            {
                SetStatus("Колода повна (" + config.deckSize + "/" + config.deckSize + "). Спершу приберіть карту.", true);
                return;
            }
            t.Selected = !t.Selected;
            UpdateStatus();
        }

        /// <summary>Оновлює підказку, автоматично зберігає коректну колоду й сповіщає меню.</summary>
        private void UpdateStatus()
        {
            if (config == null) return;
            List<CardData> deck = GetSelectedDeck();
            int n = deck.Count;
            int troops = 0, spells = 0;
            for (int i = 0; i < n; i++)
            {
                if (deck[i].IsSpell) spells++; else troops++;
            }
            string counts = "Карт: " + n + "/" + config.deckSize
                + "   Війська: " + troops + " (мін " + config.minTroopCardsInDeck + ")"
                + "   Закляття: " + spells + " (мін " + config.minSpellCardsInDeck + ")";

            bool ok = false;
            string hint = "";
            if (n < config.deckSize)
            {
                hint = "Оберіть ще " + (config.deckSize - n) + " карт(и) на вкладці «Карти».";
                SetStatus(counts + "\nОберіть ще " + (config.deckSize - n) + " карт(и).", true);
            }
            else
            {
                string reason;
                ok = config.IsDeckValid(deck, out reason);
                if (ok)
                {
                    MatchSettings.PlayerDeck = deck; // автозбереження щоразу, коли колода коректна
                    SetStatus(counts + "\nКолода готова та збережена!", false);
                }
                else
                {
                    hint = reason;
                    SetStatus(counts + "\n" + reason, true);
                }
            }

            IsCurrentDeckValid = ok;
            InvalidReason = hint;
            if (confirmButton != null) confirmButton.interactable = ok;
            if (ValidityChanged != null) ValidityChanged(ok, hint);
        }

        /// <summary>Підтвердження (якщо використовується окрема кнопка).</summary>
        private void OnConfirm()
        {
            List<CardData> deck = GetSelectedDeck();
            string reason;
            if (deck.Count != config.deckSize || !config.IsDeckValid(deck, out reason)) return;
            AudioManager.Play(SfxId.Click);
            MatchSettings.PlayerDeck = deck;
            if (Confirmed != null) Confirmed();
        }

        private List<CardData> GetSelectedDeck()
        {
            List<CardData> deck = new List<CardData>();
            for (int i = 0; i < toggles.Count; i++)
                if (toggles[i].Selected) deck.Add(toggles[i].Card);
            return deck;
        }

        private int CountSelected()
        {
            int n = 0;
            for (int i = 0; i < toggles.Count; i++)
                if (toggles[i].Selected) n++;
            return n;
        }

        private static bool Contains(IList<CardData> list, CardData card)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == card) return true;
            return false;
        }

        private void SetStatus(string text, bool warning)
        {
            if (statusText == null) return;
            statusText.text = text;
            statusText.color = warning ? new Color(1f, 0.55f, 0.45f) : new Color(0.6f, 1f, 0.6f);
        }
    }
}
