using System.Collections.Generic;

namespace ArcaneTowers
{
    /// <summary>
    /// Правила відкриття карт за кількістю перемог (поріг зберігається в CardData.winsToUnlock).
    /// Перевіряє доступність карт, рахує відкриті, визначає нові після матчу і підміняє колоду
    /// стандартною, якщо в збереженій колоді виявилась заблокована карта.
    /// </summary>
    public static class CardUnlocks
    {
        /// <summary>Чи відкрита карта при поточній кількості перемог гравця.</summary>
        public static bool IsUnlocked(CardData card)
        {
            if (card == null) return false;
            return PlayerStats.Wins >= card.winsToUnlock;
        }

        /// <summary>Скільки карт із GameConfig.allCards зараз відкрито.</summary>
        public static int CountUnlocked(GameConfig config)
        {
            if (config == null || config.allCards == null) return 0;
            int count = 0;
            for (int i = 0; i < config.allCards.Length; i++)
                if (IsUnlocked(config.allCards[i])) count++;
            return count;
        }

        /// <summary>Загальна кількість карт у грі.</summary>
        public static int TotalCards(GameConfig config)
        {
            return config != null && config.allCards != null ? config.allCards.Length : 0;
        }

        /// <summary>Чи всі карти в колоді відкриті.</summary>
        public static bool IsDeckUnlocked(IList<CardData> deck)
        {
            if (deck == null || deck.Count == 0) return false;
            for (int i = 0; i < deck.Count; i++)
                if (!IsUnlocked(deck[i])) return false;
            return true;
        }

        /// <summary>
        /// Повертає валідну колоду з відкритих карт: якщо передана колода неповна, некоректна або
        /// містить заблоковану карту — повертає стандартну колоду config.defaultDeck.
        /// </summary>
        public static List<CardData> GetValidUnlockedDeck(GameConfig config, IList<CardData> candidate)
        {
            string reason;
            if (config != null && candidate != null && config.IsDeckValid(candidate, out reason) && IsDeckUnlocked(candidate))
                return new List<CardData>(candidate);
            if (config != null && config.defaultDeck != null)
                return new List<CardData>(config.defaultDeck);
            return new List<CardData>();
        }

        /// <summary>Повертає карти, що щойно відкрились при переході з winsBefore до winsAfter перемог.</summary>
        public static List<CardData> GetNewlyUnlocked(GameConfig config, int winsBefore, int winsAfter)
        {
            List<CardData> result = new List<CardData>();
            if (config == null || config.allCards == null || winsAfter <= winsBefore) return result;
            for (int i = 0; i < config.allCards.Length; i++)
            {
                CardData card = config.allCards[i];
                if (card != null && card.winsToUnlock > winsBefore && card.winsToUnlock <= winsAfter)
                    result.Add(card);
            }
            return result;
        }

        /// <summary>Підпис вимоги відкриття українською (напр. «Відкриється після 1 перемоги» / «3 перемог»).</summary>
        public static string FormatRequirement(int winsRequired)
        {
            if (winsRequired <= 1) return "Відкриється після 1 перемоги";
            return "Відкриється після " + winsRequired + " перемог";
        }
    }
}
