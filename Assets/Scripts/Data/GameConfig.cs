using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Глобальні налаштування матчу та список карт.</summary>
    [CreateAssetMenu(menuName = "Arcane Towers/Game Config")]
    public class GameConfig : ScriptableObject
    {
        public float matchDuration = 240f;
        public float lastMinuteDuration = 60f;
        public int maxEnergy = 10;
        public float startEnergy = 5f;
        public float energyPerSecond = 0.5f;
        public float lastMinuteEnergyMultiplier = 2f;
        public int deckSize = 6;
        public int handSize = 4;
        public float countdownSeconds = 3f;
        public float unitDeployTime = 1f;   // скільки секунд війська "з'являється" (стоїть, але вразливе)
        public int minTroopCardsInDeck = 4;
        public int minSpellCardsInDeck = 1;
        public CardData[] allCards;
        public CardData[] defaultDeck;

        /// <summary>Перевіряє колоду; у разі помилки повертає причину українською.</summary>
        public bool IsDeckValid(IList<CardData> deck, out string reasonUkr)
        {
            if (deck == null || deck.Count != deckSize)
            {
                reasonUkr = "Колода має містити рівно " + deckSize + " карт";
                return false;
            }
            int troops = 0, spells = 0;
            for (int i = 0; i < deck.Count; i++)
            {
                CardData c = deck[i];
                if (c == null) { reasonUkr = "У колоді є порожня карта"; return false; }
                for (int j = 0; j < i; j++)
                {
                    if (deck[j] == c) { reasonUkr = "Карти в колоді не повинні повторюватися"; return false; }
                }
                if (c.IsSpell) spells++; else troops++;   // будівлі рахуються разом з військами
            }
            if (troops < minTroopCardsInDeck)
            {
                reasonUkr = "Потрібно щонайменше " + minTroopCardsInDeck + " карт військ";
                return false;
            }
            if (spells < minSpellCardsInDeck)
            {
                reasonUkr = "Потрібно щонайменше " + minSpellCardsInDeck + " закляття";
                return false;
            }
            reasonUkr = "";
            return true;
        }
    }
}
