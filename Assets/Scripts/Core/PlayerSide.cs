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
        /// Остаточна позиція карти після правил розміщення: закляття — у межах арени (без сітки),
        /// війська — у зоні розгортання з прив'язкою до сітки (1 клітинка), будівлі — з прив'язкою за їхньою основою.
        /// Те саме використовують привид у DeployInput і ШІ.
        /// </summary>
        public Vector2 ResolvePosition(CardData card, Vector2 worldPos)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            if (arena == null) return worldPos;
            if (card.IsSpell) return arena.ClampToArena(worldPos);
            int footprint = card.IsBuilding && card.building != null ? card.building.footprintTiles : 1;
            return arena.SnapToDeployGrid(worldPos, footprint, team);
        }

        /// <summary>Чи можна карту взагалі зіграти в уже обчисленій позиції (для будівель — чи вільне місце).</summary>
        public bool IsPositionValid(CardData card, Vector2 resolvedPos)
        {
            if (!card.IsBuilding || card.building == null) return true;
            ArenaLayout arena = ArenaLayout.Instance;
            return arena == null || arena.CanPlaceBuilding(resolvedPos, card.building.bodyRadius, team);
        }

        /// <summary>Грає карту; коротка версія без причини відмови.</summary>
        public bool TryPlayCard(int handIndex, Vector2 worldPos)
        {
            string reason;
            return TryPlayCard(handIndex, worldPos, out reason);
        }

        /// <summary>
        /// Грає карту зі слота руки в позиції worldPos: перевіряє правила, обмежує позицію (і прив'язує її до сітки),
        /// списує енергію, створює юніта, будівлю чи заклинання, крутить колоду, веде статистику.
        /// При відмові повертає false і причину українською (для будівель — «Тут не можна будувати»).
        /// </summary>
        public bool TryPlayCard(int handIndex, Vector2 worldPos, out string reasonUkr)
        {
            if (!CanPlay(handIndex, out reasonUkr)) return false;

            CardData card = cards.Hand[handIndex];
            Vector2 pos = ResolvePosition(card, worldPos);

            if (!IsPositionValid(card, pos))
            {
                reasonUkr = "Тут не можна будувати";
                return false;
            }

            if (!energy.TrySpend(card.cost)) return false;

            TeamStats stats = GameManager.Instance.Stats.Get(team);
            stats.energySpent += card.cost;

            if (card.IsSpell)
            {
                if (SpellCaster.Instance != null) SpellCaster.Instance.Cast(card, pos, team);
                stats.spellsCast++;
            }
            else if (card.IsBuilding)
            {
                if (UnitSpawner.Instance != null) UnitSpawner.Instance.SpawnBuilding(card, pos, team);
                stats.unitsDeployed++;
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
