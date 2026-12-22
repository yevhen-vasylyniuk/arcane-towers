using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Бойова частина юніта: вибір цілі, перевірка дальності, атака з підготовкою (wind-up).</summary>
    public class UnitCombat : MonoBehaviour
    {
        private const float WindUpFraction = 0.35f;   // частка інтервалу атаки до удару
        private const float SearchInterval = 0.2f;    // як часто шукати нову ціль
        private const float KeepRangeFactor = 1.2f;   // ціль не губимо, поки вона в межах max(detectionRange, buildingDetectionRange) * 1.2
        private const float PendingTimeout = 0.3f;    // скільки можна не викликати TryAttack, не скасовуючи підготовку

        private Unit unit;
        private UnitAnimator anim;
        private UnitData data;
        private Health currentTarget;
        private float nextSearchTime;
        private float nextAttackTime;
        private bool windUpActive;
        private float strikeTime;
        private float lastTryTime;

        public Health CurrentTarget => currentTarget;

        /// <summary>Прив'язує до юніта.</summary>
        public void Init(Unit owner)
        {
            unit = owner;
            anim = GetComponent<UnitAnimator>();
            data = owner.Data;
            currentTarget = null;
            nextSearchTime = Random.value * SearchInterval; // розкид, щоб юніти не шукали ціль в один кадр
        }

        /// <summary>
        /// Повертає поточну ціль: залишає стару, поки вона жива й близько,
        /// інакше шукає нову не частіше ніж раз на 0.2 с.
        /// </summary>
        public Health AcquireTarget()
        {
            Vector2 pos = transform.position;
            float keepRange = Mathf.Max(data.detectionRange, data.buildingDetectionRange) * KeepRangeFactor;
            if (currentTarget != null && !currentTarget.IsDead
                && Targeting.EdgeDistance(pos, currentTarget) <= keepRange)
            {
                return currentTarget;
            }

            currentTarget = null;
            if (Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + SearchInterval;
                currentTarget = Targeting.FindNearest(pos, unit.Team, data.canTarget, data.detectionRange, data.buildingDetectionRange);
            }
            return currentTarget;
        }

        /// <summary>Чи ціль у радіусі атаки (відстань до краю цілі).</summary>
        public bool InAttackRange(Health target)
        {
            if (target == null || target.IsDead) return false;
            return Targeting.EdgeDistance(transform.position, target) <= data.attackRange;
        }

        /// <summary>
        /// Спроба атаки. Викликається щокадру, поки ціль у радіусі: спершу запускається підготовка
        /// (анімація), через 0.35 * interval наноситься удар, потім перезарядка.
        /// </summary>
        public void TryAttack(Health target)
        {
            if (target == null || target.IsDead)
            {
                windUpActive = false;
                return;
            }

            float now = Time.time;
            // Якщо TryAttack давно не викликали (заморозка, втрата цілі) — підготовка скасовується.
            if (windUpActive && now - lastTryTime > PendingTimeout) windUpActive = false;
            lastTryTime = now;

            Vector2 dir = target.Position - (Vector2)transform.position;
            anim.Face(dir);

            if (!windUpActive)
            {
                if (now < nextAttackTime) return; // ще перезаряджаємось
                windUpActive = true;
                strikeTime = now + data.attackInterval * WindUpFraction;
                nextAttackTime = now + data.attackInterval;
                anim.PlayAttack(dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up);
                return;
            }

            if (now >= strikeTime)
            {
                windUpActive = false;
                Strike(target);
            }
        }

        /// <summary>Сам удар: миттєва шкода (ближній бій) або запуск снаряда (дальній бій).</summary>
        private void Strike(Health target)
        {
            Vector2 pos = transform.position;
            if (data.isRanged)
            {
                Vector2 from = pos + Vector2.up * (data.visualHeight * 0.55f + (data.isFlying ? 0.7f : 0f));
                Projectile p = Projectile.Create(null);
                p.Launch(data.projectileSprite, from, target, data.projectileSpeed, data.damage, unit.Health, 0.5f, data.projectileTrailColor);
            }
            else
            {
                target.TakeDamage(data.damage, unit.Health);
                Vector2 toTarget = target.Position - pos;
                Vector2 hitPos = target.Position - toTarget.normalized * Mathf.Min(target.Radius, toTarget.magnitude);
                ContactEffect(hitPos, toTarget.normalized);
            }
            AudioManager.Play(data.attackSfx);
        }

        /// <summary>
        /// Місце влучання в ближньому бою. Саму дугу зброї намальовано в кадрах атаки, тут лише контакт:
        /// метал висікає іскри, камінь — пил та уламки, решта — кілька блідих іскор.
        /// </summary>
        private void ContactEffect(Vector2 hitPos, Vector2 dir)
        {
            Vector2 at = hitPos + Vector2.up * 0.3f;
            switch (data.attackSfx)
            {
                case SfxId.StoneHit:
                    MicroParticles.Flash(at, 1.3f, new Color(1f, 0.95f, 0.85f));
                    MicroParticles.DustRing(hitPos, 0.8f, 9, 0.45f);
                    MicroParticles.Debris(hitPos, 11, 1.3f);
                    CameraShake.Shake(0.05f, 0.16f);
                    break;
                case SfxId.MetalHit:
                    MicroParticles.Flash(at, 0.9f, new Color(1f, 0.9f, 0.6f));
                    MicroParticles.Sparks(at, dir, new Color(1f, 0.75f, 0.3f), 9);
                    break;
                default:
                    MicroParticles.Flash(at, 0.55f, new Color(1f, 0.95f, 0.8f));
                    MicroParticles.Sparks(at, dir, new Color(1f, 0.9f, 0.65f), 5, 2.4f);
                    break;
            }
        }
    }
}
