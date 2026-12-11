using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Одна сторона матчу (гравець або комп'ютер): енергія + карти.
    /// Єдиний спосіб зіграти карту — TryPlayCard; і UI гравця, і ШІ викликають саме його,
    /// тому обидві сторони підкоряються однаковим правилам.
    /// </summary>
    public class PlayerSide : MonoBehaviour
    {
        [SerializeField] private Team team;
        [SerializeField] private EnergySystem energy;
        [SerializeField] private CardSystem cards;

        /// <summary>Команда цієї сторони.</summary>
        public Team Team => team;
        /// <summary>Енергія сторони.</summary>
        public EnergySystem Energy => energy;
        /// <summary>Карти сторони.</summary>
        public CardSystem Cards => cards;

        /// <summary>Подія: карту зіграно (карта, позиція після обмеження).</summary>
        public event Action<CardData, Vector2> CardPlayed;

        /// <summary>
        /// Необов'язковий фільтр дозволених слотів руки (null у звичайному матчі;
        /// у навчанні дозволяє грати лише ту карту, якої вимагає поточний крок).
        /// </summary>
        public Func<int, bool> PlaySlotFilter { get; set; }

        /// <summary>Ініціалізація сторони (викликає GameManager): енергія та колода.</summary>
        public void Init(GameConfig config, System.Collections.Generic.IList<CardData> deck, bool shuffle)
        {
            if (energy != null) energy.Init(config);
            if (cards != null) cards.Init(deck, config.handSize, shuffle);
        }

        /// <summary>Перевіряє, чи можна зараз зіграти карту зі слота; якщо ні — пояснює причину.</summary>
        public bool CanPlay(int handIndex, out string reasonUkr)
        {
            reasonUkr = null;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != MatchState.Playing)
            {
                reasonUkr = "Бій ще не триває";
                return false;
            }
            if (cards == null || handIndex < 0 || handIndex >= cards.Hand.Count || cards.Hand[handIndex] == null)
            {
                reasonUkr = "Немає такої карти";
                return false;
            }
            if (PlaySlotFilter != null && !PlaySlotFilter(handIndex))
            {
                reasonUkr = "Виконай поточну підказку";
                return false;
            }
            if (!energy.CanAfford(cards.Hand[handIndex].cost))
            {
                reasonUkr = "Недостатньо енергії";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Грає карту зі слота руки в позиції worldPos: перевіряє правила, обмежує позицію,
        /// списує енергію, створює юніта чи заклинання, крутить колоду, веде статистику.
        /// </summary>
        public bool TryPlayCard(int handIndex, Vector2 worldPos)
        {
            string reason;
            if (!CanPlay(handIndex, out reason)) return false;

            CardData card = cards.Hand[handIndex];
            ArenaLayout arena = ArenaLayout.Instance;

            Vector2 pos = worldPos;
            if (arena != null)
                pos = card.IsSpell ? arena.ClampToArena(worldPos) : arena.ClampToDeployZone(worldPos, team);

            if (!energy.TrySpend(card.cost)) return false;

            TeamStats stats = GameManager.Instance.Stats.Get(team);
            stats.energySpent += card.cost;

            if (card.IsSpell)
            {
                if (SpellCaster.Instance != null) SpellCaster.Instance.Cast(card, pos, team);
                stats.spellsCast++;
            }
            else
            {
                int spawned = card.spawnCount;
                if (UnitSpawner.Instance != null)
                {
                    var list = UnitSpawner.Instance.Spawn(card, pos, team);
                    if (list != null) spawned = list.Count;
                }
                stats.unitsDeployed += spawned;
            }

            cards.CycleCard(handIndex);
            AudioManager.Play(SfxId.CardPlay);
            CardPlayed?.Invoke(card, pos);
            return true;
        }
    }
}
