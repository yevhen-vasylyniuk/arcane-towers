using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Колода, рука та черга карт однієї сторони.
    /// Рука має handSize карт, решта колоди — у черзі. Використана карта йде в кінець черги,
    /// а перша карта черги займає її місце в руці.
    /// </summary>
    public class CardSystem : MonoBehaviour
    {
        private readonly List<CardData> hand = new List<CardData>();
        private readonly List<CardData> queue = new List<CardData>();

        /// <summary>Поточна рука (handSize карт).</summary>
        public IReadOnlyList<CardData> Hand => hand;

        /// <summary>Черга карт, що чекають (перша — наступна в руку).</summary>
        public IReadOnlyList<CardData> Queue => queue;

        /// <summary>Наступна карта, яка прийде в руку (початок черги), або null.</summary>
        public CardData NextCard => queue.Count > 0 ? queue[0] : null;

        /// <summary>Подія: змінилась карта в слоті руки (індекс слота).</summary>
        public event Action<int> HandChanged;

        /// <summary>Формує руку і чергу з колоди; за потреби спочатку перемішує копію колоди.</summary>
        public void Init(IList<CardData> deck, int handSize, bool shuffle)
        {
            hand.Clear();
            queue.Clear();
            if (deck == null) return;

            List<CardData> cards = new List<CardData>(deck);
            if (shuffle) Shuffle(cards);

            for (int i = 0; i < cards.Count; i++)
            {
                if (i < handSize) hand.Add(cards[i]);
                else queue.Add(cards[i]);
            }

            for (int i = 0; i < hand.Count; i++) HandChanged?.Invoke(i);
        }

        /// <summary>
        /// Цикл карт: використана карта йде в кінець черги,
        /// перша карта черги займає її слот у руці.
        /// </summary>
        public void CycleCard(int handIndex)
        {
            if (handIndex < 0 || handIndex >= hand.Count) return;

            queue.Add(hand[handIndex]);
            hand[handIndex] = queue[0];
            queue.RemoveAt(0);
            HandChanged?.Invoke(handIndex);
        }

        /// <summary>Перемішування Фішера-Єйтса.</summary>
        private static void Shuffle(List<CardData> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                CardData tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
