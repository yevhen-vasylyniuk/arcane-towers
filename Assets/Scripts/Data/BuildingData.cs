using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Дані будівлі (вежа або фортеця).</summary>
    [CreateAssetMenu(menuName = "Arcane Towers/Building Data")]
    public class BuildingData : ScriptableObject
    {
        public string displayName;
        public float maxHealth = 1000f;
        public float damage = 30f;
        public float attackInterval = 1f;
        public float attackRange = 4f;
        public float bodyRadius = 0.8f;
        public float visualHeight = 2f;
        public float muzzleFraction = 0.79f;   // висота кристала (дула) у частках висоти спрайта від низу
        public Sprite spritePlayer;
        public Sprite spriteEnemy;
        public Sprite spriteRuins;          // руїни гравця
        public Sprite spriteRuinsEnemy;     // руїни ворога
        public Sprite projectilePlayer;
        public Sprite projectileEnemy;
        public float projectileSpeed = 9f;
    }
}
