using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Дані типу юніта (ScriptableObject): характеристики та спрайти.</summary>
    [CreateAssetMenu(menuName = "Arcane Towers/Unit Data")]
    public class UnitData : ScriptableObject
    {
        public string id;
        public string displayName;
        public float maxHealth = 100f;
        public float damage = 10f;
        public float attackInterval = 1f;
        public float attackRange = 0.6f;
        public float detectionRange = 3f;
        /// <summary>Відстань, з якої юніт помічає ворожу БУДІВЛЮ (вежу, фортецю, збудовану карту); решта цілей — detectionRange.</summary>
        public float buildingDetectionRange = 4.5f;
        public float moveSpeed = 1.5f;
        public float bodyRadius = 0.3f;
        public bool isFlying;
        public TargetMask canTarget = TargetMask.Ground | TargetMask.Building;
        public bool isRanged;
        public Sprite projectileSprite;
        public Color projectileTrailColor = new Color(0.4f, 1f, 1f, 1f);
        public float projectileSpeed = 8f;
        public SfxId attackSfx = SfxId.MeleeHit;
        public Sprite spritePlayer;
        public Sprite spriteEnemy;
        public Sprite[] walkFramesPlayer;
        public Sprite[] walkFramesEnemy;
        public Sprite[] attackFramesPlayer;
        public Sprite[] attackFramesEnemy;
        // Вигляд зі спини: коли юніт іде або б'є «вгору» по екрану. Порожньо — береться звичайний вигляд.
        public Sprite spriteBackPlayer;
        public Sprite spriteBackEnemy;
        public Sprite[] walkBackFramesPlayer;
        public Sprite[] walkBackFramesEnemy;
        public Sprite[] attackBackFramesPlayer;
        public Sprite[] attackBackFramesEnemy;
        // Спокій (юніт стоїть): кадри програються туди й назад. Порожньо — нерухомий спрайт.
        public Sprite[] idleFramesPlayer;
        public Sprite[] idleFramesEnemy;
        public Sprite[] idleBackFramesPlayer;
        public Sprite[] idleBackFramesEnemy;
        // Кадри з 3D-моделі: вигляди через 45° (0 — обличчям до гравця … 4 — спиною). Порожньо — лише вид спереду і ззаду.
        public UnitView[] viewsPlayer;
        public UnitView[] viewsEnemy;
        /// <summary>Довжина кроку 3D-моделі у частках висоти юніта: від неї залежить, як часто юніт переставляє ноги.</summary>
        public float modelStride = 0.4f;
        public float visualHeight = 1.2f;

        // Механіка відродження (Фенікс: вибух при смерті + яйце, з якого вилуплюється новий Фенікс)
        public bool hasRebirth;
        public float rebirthDeathDamage = 50f;
        public float rebirthDeathRadius = 1.0f;
        public float rebirthBuildingMultiplier = 0.5f;
        public float rebirthEggHealth = 180f;
        public float rebirthHatchSeconds = 4.0f;
        public float rebirthEggVisualHeight = 1.05f;
        public Sprite rebirthEggSpritePlayer;
        public Sprite rebirthEggSpriteEnemy;

        /// <summary>Шкода за секунду.</summary>
        public float Dps => attackInterval > 0f ? damage / attackInterval : 0f;

        /// <summary>Спрайт для команди.</summary>
        public Sprite GetSprite(Team team) { return team == Team.Player ? spritePlayer : spriteEnemy; }

        /// <summary>Спрайт яйця відродження для команди.</summary>
        public Sprite GetRebirthEggSprite(Team team) { return team == Team.Player ? rebirthEggSpritePlayer : rebirthEggSpriteEnemy; }

        /// <summary>Вигляди з п'яти боків для команди (порожні, якщо юніт намальований без 3D-моделі).</summary>
        public UnitView[] GetViews(Team team) { return team == Team.Player ? viewsPlayer : viewsEnemy; }

        /// <summary>Кадри ходьби для команди.</summary>
        public Sprite[] GetWalkFrames(Team team) { return team == Team.Player ? walkFramesPlayer : walkFramesEnemy; }

        /// <summary>Кадри атаки для команди.</summary>
        public Sprite[] GetAttackFrames(Team team) { return team == Team.Player ? attackFramesPlayer : attackFramesEnemy; }

        /// <summary>Кадри спокою для команди (можуть бути порожні); back — вигляд зі спини.</summary>
        public Sprite[] GetIdleFrames(Team team, bool back)
        {
            if (back) return team == Team.Player ? idleBackFramesPlayer : idleBackFramesEnemy;
            return team == Team.Player ? idleFramesPlayer : idleFramesEnemy;
        }

        /// <summary>Спрайт зі спини для команди (може бути null).</summary>
        public Sprite GetBackSprite(Team team) { return team == Team.Player ? spriteBackPlayer : spriteBackEnemy; }

        /// <summary>Кадри ходьби зі спини для команди (можуть бути порожні).</summary>
        public Sprite[] GetWalkBackFrames(Team team) { return team == Team.Player ? walkBackFramesPlayer : walkBackFramesEnemy; }

        /// <summary>Кадри атаки зі спини для команди (можуть бути порожні).</summary>
        public Sprite[] GetAttackBackFrames(Team team) { return team == Team.Player ? attackBackFramesPlayer : attackBackFramesEnemy; }
    }

    /// <summary>Кадри юніта з одного боку: хода, удар і спокій.</summary>
    [System.Serializable]
    public class UnitView
    {
        public Sprite[] walk;
        public Sprite[] attack;
        public Sprite[] idle;
    }
}
