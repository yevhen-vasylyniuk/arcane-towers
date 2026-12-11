using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Дані будівлі, яку гравець ставить карткою на сітку (катапульта, сторожова вежа).
    /// Така будівля живе обмежений час: її здоров'я щосекунди зменшується на maxHealth / lifetime.
    /// </summary>
    [CreateAssetMenu(menuName = "Arcane Towers/Placed Building Data")]
    public class PlacedBuildingData : ScriptableObject
    {
        public string id;
        public string displayName;
        public float maxHealth = 700f;
        /// <summary>Скільки секунд будівля живе, якщо її не зруйнують раніше.</summary>
        public float lifetime = 30f;

        [Header("Attack")]
        public float damage = 100f;
        public float attackInterval = 2f;
        public float attackRange = 4f;
        /// <summary>Ближче цієї відстані (до краю цілі) будівля не стріляє.</summary>
        public float minRange;
        public TargetMask canTarget = TargetMask.Ground | TargetMask.Air;
        /// <summary>Скільки пострілів у одному залпі (лучники вежі).</summary>
        public int shotsPerVolley = 1;
        /// <summary>Горизонтальна відстань між стрільцями одного залпу.</summary>
        public float volleySpreadX;
        /// <summary>Радіус вибуху (лише для дугових снарядів).</summary>
        public float splashRadius;
        public Sprite projectileSprite;
        public float projectileSpeed = 8f;
        /// <summary>Висота дуги польоту; 0 = звичайний снаряд, що наводиться.</summary>
        public float arcHeight;
        public SfxId attackSfx = SfxId.ArrowShot;

        [Header("Body")]
        public float bodyRadius = 0.5f;
        /// <summary>Розмір основи в клітинках сітки (2 = 2x2).</summary>
        public int footprintTiles = 2;
        public float visualHeight = 1.6f;
        /// <summary>Висота дула в частках висоти спрайта від його низу.</summary>
        public float muzzleFraction = 0.7f;
        public Sprite spritePlayer;
        public Sprite spriteEnemy;
        public Sprite[] attackFramesPlayer;
        public Sprite[] attackFramesEnemy;
        /// <summary>Номер кадру атаки, на якому відбувається постріл.</summary>
        public int releaseFrame = 2;
        /// <summary>Купа уламків, що лишається після знищення чи закінчення часу.</summary>
        public Sprite rubbleSprite;

        /// <summary>Спрайт для команди.</summary>
        public Sprite GetSprite(Team team) { return team == Team.Player ? spritePlayer : spriteEnemy; }

        /// <summary>Кадри атаки для команди (може бути порожнім масивом).</summary>
        public Sprite[] GetAttackFrames(Team team) { return team == Team.Player ? attackFramesPlayer : attackFramesEnemy; }
    }
}
