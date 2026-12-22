using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Вежа або фортеця: має здоров'я, стріляє по найближчому ворожому юніту в радіусі,
    /// після знищення перетворюється на руїни (об'єкт лишається на сцені).
    /// Позиція об'єкта — основа вежі; спрайт піднімається так, щоб його основа (22 % від низу) стояла на цій позиції.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Tower : MonoBehaviour
    {
        [SerializeField] private BuildingData data;
        [SerializeField] private Team team;
        [SerializeField] private bool isFortress;
        [SerializeField] private Lane lane;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private SpriteRenderer chargeGlow;    // м'яке сяйво на кристалі перед пострілом
        [SerializeField] private SpriteRenderer flashRenderer; // яскравий спалах кристала в момент пострілу

        private const float SearchInterval = 0.2f;
        private const float BaseFraction = 0.22f;   // основа вежі (еліпс) лежить на 22 % висоти спрайта від низу
        private const float ChargeTime = 0.25f;     // скільки секунд перед пострілом кристал "заряджається"
        private const float FlashDuration = 0.2f;    // тривалість спалаху в момент пострілу
        private const float RecoilDuration = 0.16f;  // тривалість віддачі корпуса
        private static readonly Color BlueGlow = new Color(0.35f, 0.75f, 1f, 1f);
        private static readonly Color RedGlow = new Color(1f, 0.4f, 0.3f, 1f);
        private static readonly Color FrozenTint = new Color(0.65f, 0.85f, 1f, 1f);

        private Health health;
        private Health target;
        private float nextSearchTime;
        private float nextShotTime;
        private float recoilTimer = -1f;
        private float flashTimer = -1f;
        private float charge;            // 0..1: наскільки зарядився кристал
        private float bodyScale = 1f;
        private float bodyHeight = 2f;   // висота спрайта у світових одиницях
        private HitFlash hitFlash;
        private Color glowColor;
        private bool frozenTintOn;
        private BuildingDamageFx damageFx;

        /// <summary>Подія: вежу знищено.</summary>
        public event Action<Tower> Destroyed;

        public BuildingData Data => data;
        public Team Team => team;
        public bool IsFortress => isFortress;
        public Lane Lane => lane;
        public Health Health => health;
        public bool IsDestroyed { get; private set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Init(team, TargetKind.Building, data.maxHealth, data.bodyRadius);
            health.Died += OnDied;
            health.Damaged += OnDamaged;
            glowColor = team == Team.Player ? BlueGlow : RedGlow;

            Sprite sprite = team == Team.Player ? data.spritePlayer : data.spriteEnemy;
            if (body != null)
            {
                if (sprite != null) body.sprite = sprite;
                Sprite s = body.sprite;
                float h = s != null ? s.bounds.size.y : 0f;
                bodyScale = h > 0.0001f ? data.visualHeight / h : 1f;
                bodyHeight = s != null ? s.bounds.size.y * bodyScale : data.visualHeight;
                PlaceBody(bodyHeight);
                body.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);

                hitFlash = gameObject.AddComponent<HitFlash>();
                hitFlash.Init(body);
                damageFx = gameObject.AddComponent<BuildingDamageFx>();
                damageFx.Setup(health, body, data.visualHeight, isFortress);
            }

            // Дуло стоїть на кристалі нагорі спрайта: висота береться з даних будівлі.
            if (muzzle != null) muzzle.localPosition = new Vector3(0f, bodyHeight * (data.muzzleFraction - BaseFraction), 0f);
            if (body != null)
            {
                if (chargeGlow != null) { chargeGlow.sortingOrder = body.sortingOrder + 1; chargeGlow.enabled = false; }
                if (flashRenderer != null) { flashRenderer.sortingOrder = body.sortingOrder + 2; flashRenderer.enabled = false; }
            }
        }

        private void Start()
        {
            HealthBar bar = GetComponentInChildren<HealthBar>();
            if (bar != null) bar.Bind(health);
        }

        /// <summary>Масштабує й піднімає спрайт так, щоб основа стояла на позиції вежі.</summary>
        private void PlaceBody(float worldHeight)
        {
            Transform bt = body.transform;
            if (bt == transform) return; // спрайт на корені — не чіпаємо трансформ
            bt.localScale = new Vector3(bodyScale, bodyScale, 1f);
            bt.localPosition = new Vector3(0f, worldHeight * (0.5f - BaseFraction), 0f);
        }

        private void Update()
        {
            if (IsDestroyed)
            {
                HideEffects();
                return;
            }

            // Відтінок заморозки.
            bool frozen = health.IsFrozen;
            if (frozen != frozenTintOn && body != null)
            {
                frozenTintOn = frozen;
                body.color = frozen ? FrozenTint : Color.white;
            }

            // Заморожена вежа (або пауза) не шукає ціль, не заряджається й не стріляє.
            bool active = MatchGate.IsPlaying && !frozen;
            if (active)
            {
                Vector2 pos = transform.position;
                if (target != null && (target.IsDead || Targeting.EdgeDistance(pos, target) > data.attackRange)) target = null;
                if (target == null && Time.time >= nextSearchTime)
                {
                    nextSearchTime = Time.time + SearchInterval;
                    target = Targeting.FindNearest(pos, team, TargetMask.Ground | TargetMask.Air, data.attackRange);
                }
            }

            UpdateCharge(active && target != null);

            if (active && target != null && Time.time >= nextShotTime)
            {
                nextShotTime = Time.time + data.attackInterval;
                Shoot(target);
            }

            UpdateFlash();
            ApplyBodyPose();
        }

        /// <summary>Заряд кристала: росте в останні ChargeTime секунд перед пострілом, інакше швидко гасне.</summary>
        private void UpdateCharge(bool hasTarget)
        {
            float untilShot = nextShotTime - Time.time;
            if (hasTarget && untilShot < ChargeTime) charge = Mathf.Clamp01(1f - untilShot / ChargeTime);
            else charge = Mathf.MoveTowards(charge, 0f, Time.deltaTime * 8f);

            if (chargeGlow == null) return;
            bool show = charge > 0.001f;
            chargeGlow.enabled = show;
            if (!show) return;
            float size = data.visualHeight * 0.55f * Mathf.Lerp(0.3f, 1f, charge);
            SetSpriteSize(chargeGlow, size);
            Color c = glowColor;
            c.a = 0.95f * charge;
            chargeGlow.color = c;
        }

        /// <summary>Спалах у момент пострілу: різко з'являється, росте й гасне за FlashDuration.</summary>
        private void UpdateFlash()
        {
            if (flashRenderer == null) return;
            if (flashTimer < 0f)
            {
                flashRenderer.enabled = false;
                return;
            }
            flashTimer += Time.deltaTime;
            float u = flashTimer / FlashDuration;
            if (u >= 1f)
            {
                flashTimer = -1f;
                flashRenderer.enabled = false;
                return;
            }
            flashRenderer.enabled = true;
            float grow = 1f - (1f - u) * (1f - u);
            SetSpriteSize(flashRenderer, data.visualHeight * 0.8f * Mathf.Lerp(0.5f, 1.3f, grow));
            Color c = Color.Lerp(glowColor, Color.white, 0.7f);
            c.a = 1f - u;
            flashRenderer.color = c;
            flashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, u * 25f);
        }

        /// <summary>Виставляє діаметр спрайта (світові одиниці) через масштаб; muzzle має масштаб 1.</summary>
        private static void SetSpriteSize(SpriteRenderer sr, float size)
        {
            if (sr.sprite == null) return;
            float w = sr.sprite.bounds.size.x;
            float k = w > 0.0001f ? size / w : 1f;
            sr.transform.localScale = new Vector3(k, k, 1f);
        }

        private void HideEffects()
        {
            if (chargeGlow != null) chargeGlow.enabled = false;
            if (flashRenderer != null) flashRenderer.enabled = false;
        }

        /// <summary>Точка на кристалі, звідки вилітають снаряди й метеор.</summary>
        public Vector2 MuzzlePosition => muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position + Vector2.up * (data.visualHeight * 0.8f);

        /// <summary>Постріл: снаряд із дула, звук, спалах кристала й віддача корпуса.</summary>
        private void Shoot(Health victim)
        {
            Vector2 from = MuzzlePosition;
            Sprite sprite = team == Team.Player ? data.projectilePlayer : data.projectileEnemy;
            Projectile p = Projectile.Create(projectilePrefab);
            p.Launch(sprite, from, victim, data.projectileSpeed, data.damage, health, 0.5f, glowColor);
            AudioManager.Play(SfxId.TowerShot);
            recoilTimer = 0f;
            flashTimer = 0f;
            charge = 0f;
        }

        /// <summary>Влучання по будівлі: білий спалах і невеликий удар масштабом.</summary>
        private void OnDamaged(Health h, float amount)
        {
            if (hitFlash != null) hitFlash.Trigger();
        }

        /// <summary>
        /// Поза корпуса щокадру з нуля: віддача (стиск) після пострілу + удар від влучання.
        /// Основа вежі лишається на місці, бо центр спрайта зміщується разом із масштабом по Y.
        /// </summary>
        private void ApplyBodyPose()
        {
            if (body == null || body.transform == transform) return;
            float k = 0f;
            if (recoilTimer >= 0f)
            {
                recoilTimer += Time.deltaTime;
                float u = recoilTimer / RecoilDuration;
                if (u >= 1f) recoilTimer = -1f;
                else k += Mathf.Sin(u * Mathf.PI) * 0.07f;
            }
            if (hitFlash != null) k += hitFlash.Punch01 * 0.04f;

            float sx = 1f + k * 0.6f;
            float sy = 1f - k;
            body.transform.localScale = new Vector3(bodyScale * sx, bodyScale * sy, 1f);
            body.transform.localPosition = new Vector3(0f, bodyHeight * (0.5f - BaseFraction) * sy, 0f);
        }

        /// <summary>Знищення: руїни, вибух, дим, звук, тряска камери, подія.</summary>
        private void OnDied(Health h)
        {
            IsDestroyed = true;
            target = null;
            recoilTimer = -1f;
            flashTimer = -1f;
            charge = 0f;
            HideEffects();

            if (body != null)
            {
                body.color = Color.white;
                VfxManager.SpawnCollapse(body, transform.position.y, true);
                Sprite ruins = team == Team.Player || data.spriteRuinsEnemy == null ? data.spriteRuins : data.spriteRuinsEnemy;
                if (ruins != null)
                {
                    body.sprite = ruins;
                    float ruinsHeight = ruins.bounds.size.y * bodyScale;
                    if (body.transform != transform)
                    {
                        body.transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
                        body.transform.localPosition = new Vector3(0f, ruinsHeight * (0.5f - BaseFraction), 0f);
                    }
                }
            }

            Vector2 center = (Vector2)transform.position + Vector2.up * (data.visualHeight * 0.4f);
            if (damageFx != null) damageFx.Smoulder();
            VfxManager.Spawn(VfxId.Explosion, center, data.visualHeight * 0.75f);
            MicroParticles.DustRing(transform.position, data.visualHeight * 0.6f, 14, 0.6f);
            AudioManager.Play(SfxId.TowerDestroyed);
            CameraShake.Shake(0.3f, 0.5f);

            Destroyed?.Invoke(this);
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Died -= OnDied;
                health.Damaged -= OnDamaged;
            }
        }
    }
}
