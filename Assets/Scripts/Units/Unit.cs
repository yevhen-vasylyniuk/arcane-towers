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

        public UnitData Data { get; private set; }
        public Team Team { get; private set; }
        public Lane Lane { get; private set; }
        public Health Health => health;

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
        /// Смерть: юніт одразу зникає з логіки, а від'єднаний візуал (сплющення + краплі енергії)
        /// доживає свої ~0.8 с сам. Кількість крапель залежить від розміру юніта.
        /// </summary>
        private void OnDied(Health h)
        {
            float power = Mathf.InverseLerp(0.7f, 1.7f, Data.visualHeight);
            VfxManager.SpawnUnitDeath(unitAnimator.Body, power);
            AudioManager.Play(SfxId.UnitDeath);
            all.Remove(this);
            Destroy(gameObject);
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
