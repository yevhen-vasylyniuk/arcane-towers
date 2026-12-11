using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Дані карти: загальна частина, частина для військ і частина для заклять.</summary>
    [CreateAssetMenu(menuName = "Arcane Towers/Card Data")]
    public class CardData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
        public int cost = 3;
        public CardType type;
        /// <summary>Скільки перемог потрібно, щоб карта відкрилась (0 = доступна від початку).</summary>
        public int winsToUnlock;

        [Header("Troop")]
        public UnitData unit;
        public int spawnCount = 1;

        [Header("Spell")]
        public SpellType spellType;
        public float radius = 2f;
        public float amount = 100f;
        public float duration = 3f;
        public float tickInterval = 0.5f;
        public float buildingMultiplier = 1f;
        public float castDelay;

        [Header("Building")]
        public PlacedBuildingData building;

        /// <summary>Чи це закляття.</summary>
        public bool IsSpell => type == CardType.Spell;

        /// <summary>Чи це карта будівлі (катапульта, сторожова вежа).</summary>
        public bool IsBuilding => type == CardType.Building;
    }
}
