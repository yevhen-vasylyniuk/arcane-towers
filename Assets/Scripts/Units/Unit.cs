using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Корінь префаба юніта. Містить "мозок" юніта (Update) і зв'язує компоненти:
    /// Health, UnitMovement, UnitCombat, UnitAnimator.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(UnitMovement), typeof(UnitCombat))]
    [RequireComponent(typeof(UnitAnimator))]
    public class Unit : MonoBehaviour
    {
        private static readonly List<Unit> all = new List<Unit>();

        /// <summary>Усі живі юніти на арені.</summary>
        public static IReadOnlyList<Unit> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
        }

        private Health health;
        private UnitMovement movement;
        private UnitCombat combat;
        private UnitAnimator unitAnimator;
        private bool initialized;
        private bool wasFrozen;
        private float deployTime;      // скільки всього триває поява
        private float deployTimer;     // скільки ще лишилось

        /// <summary>Чи юніт ще "з'являється": стоїть і не діє, але вже може отримувати шкоду.</summary>
        public bool IsDeploying => deployTimer > 0f;

        /// <summary>Прогрес появи від 0 до 1 (1 — юніт повністю з'явився).</summary>
        public float DeployProgress => deployTime > 0f ? 1f - Mathf.Clamp01(deployTimer / deployTime) : 1f;

        /// <summary>Чи це вже відроджений Фенікс (друге яйце після смерті не відкладає).</summary>
        public bool IsReborn { get; private set; }

        public UnitData Data { get; private set; }
        public Team Team { get; private set; }
        public Lane Lane { get; private set; }
        public Health Health => health;

        /// <summary>Позначає юніта як відродженого з яйця та скорочує час появи.</summary>
        public void MarkReborn(float hatchDeployTime = 0.35f)
        {
            IsReborn = true;
            deployTime = Mathf.Max(0f, hatchDeployTime);
            deployTimer = deployTime;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            movement = GetComponent<UnitMovement>();
            combat = GetComponent<UnitCombat>();
            unitAnimator = GetComponent<UnitAnimator>();
        }

        /// <summary>Налаштовує юніта даними, командою та лінією й ініціалізує всі компоненти.</summary>
        public void Init(UnitData data, Team team, Lane lane)
        {
            Data = data;
            Team = team;
            Lane = lane;
            gameObject.name = data.id + "_" + team;

            health.Init(team, data.isFlying ? TargetKind.Air : TargetKind.Ground, data.maxHealth, data.bodyRadius);
            movement.Init(this);
            combat.Init(this);
            unitAnimator.Init(this);

            // Час появи береться з GameConfig; у тестовій сцені без GameManager юніт діє одразу.
            GameManager gm = GameManager.Instance;
            deployTime = (gm != null && gm.Config != null) ? Mathf.Max(0f, gm.Config.unitDeployTime) : 0f;
            deployTimer = deployTime;

            HealthBar bar = GetComponentInChildren<HealthBar>();
            if (bar != null) bar.Bind(health);

            health.Died += OnDied;
            health.Damaged += OnDamaged;

            if (!all.Contains(this)) all.Add(this);
            initialized = true;
        }

        /// <summary>
        /// Мозок юніта (алгоритм із завдання):
        /// 1) юніт ще з'являється, заморожений або матч не триває — стоїмо; 2) шукаємо ціль;
        /// 3) ціль у радіусі атаки — зупиняємось і б'ємо; 4) ціль є, але далеко — йдемо до неї;
        /// 5) цілі немає — йдемо лінією до ворожої бази.
        /// </summary>
        private void Update()
        {
            if (!initialized || health.IsDead) return;

            // Крок 1: поява, заморозка або пауза.
            bool frozen = health.IsFrozen;
            if (frozen != wasFrozen)
            {
                wasFrozen = frozen;
                unitAnimator.SetFrozen(frozen);
            }

            // Поява: час іде лише поки матч триває (і під заморозкою теж), юніт стоїть, але вже вразливий.
            if (deployTimer > 0f && MatchGate.IsPlaying) deployTimer = Mathf.Max(0f, deployTimer - Time.deltaTime);

            if (deployTimer > 0f || frozen || !MatchGate.IsPlaying)
            {
                movement.Stop();
                return;
            }

            // Крок 2: шукаємо ціль.
            Health target = combat.AcquireTarget();

            if (target != null && combat.InAttackRange(target))
            {
                // Крок 3: ціль у радіусі атаки.
                movement.Stop();
                combat.TryAttack(target);
            }
            else if (target != null)
            {
                // Крок 4: рухаємось до цілі.
                movement.MoveTowards(target.Position);
            }
            else
            {
                // Крок 5: цілі немає, ідемо лінією.
                movement.FollowLane();
            }
        }

        /// <summary>Реакція на отриману шкоду: короткий спалах.</summary>
        private void OnDamaged(Health h, float amount)
        {
            unitAnimator.PlayHit();
        }

        /// <summary>
        /// Смерть: для Фенікса (якщо ще не відроджувався) — вогняний вибух по ворогах і поява яйця;
        /// для решти юнітів — сплющення копії тіла та краплі енергії.
        /// </summary>
        private void OnDied(Health h)
        {
            if (Data != null && Data.hasRebirth && !IsReborn)
            {
                TriggerRebirthBurst();
                all.Remove(this);
                Destroy(gameObject);
                return;
            }

            float power = Mathf.InverseLerp(0.7f, 2.2f, Data.visualHeight);
            Color energy = Team == Team.Player ? new Color(0.35f, 0.85f, 1f) : new Color(1f, 0.36f, 0.3f);
            VfxManager.SpawnUnitDeath(unitAnimator.Body, power, Data.visualHeight, energy);
            AudioManager.Play(SfxId.UnitDeath);
            all.Remove(this);
            Destroy(gameObject);
        }

        /// <summary>Вибух при першій смерті Фенікса: шкода ворогам у радіусі та створення яйця на землі.</summary>
        private void TriggerRebirthBurst()
        {
            Vector2 pos = transform.position;
            VfxManager.Spawn(VfxId.Explosion, pos, Data.rebirthDeathRadius * 2f);
            AudioManager.Play(SfxId.Explosion);

            List<Health> hits = new List<Health>();
            Targeting.GetInRadius(pos, Data.rebirthDeathRadius, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                Health target = hits[i];
                if (target == null || target.IsDead || target.Team == Team) continue;
                float dmg = target.Kind == TargetKind.Building
                    ? Data.rebirthDeathDamage * Data.rebirthBuildingMultiplier
                    : Data.rebirthDeathDamage;
                target.TakeDamage(dmg, health);
            }

            if (UnitSpawner.Instance != null)
                UnitSpawner.Instance.SpawnPhoenixEgg(Data, pos, Team, Lane);
        }

        private void OnDestroy()
        {
            all.Remove(this);
            if (health != null)
            {
                health.Died -= OnDied;
                health.Damaged -= OnDamaged;
            }
        }
    }
}
