using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Будівля, яку гравець чи ШІ ставить карткою (катапульта, сторожова вежа). Має здоров'я, яке щосекунди
    /// зменшується (таймер життя видно на смужці HP), нерухомо стоїть на сітці й періодично стріляє залпом.
    /// Після знищення чи закінчення часу лишає уламки, що зникають за 2 с. До перемоги й зірок не причетна.
    /// Позиція об'єкта — центр основи 2x2; низ спрайта лежить на BaseOffset нижче цієї позиції.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlacedBuilding : MonoBehaviour
    {
        private static readonly List<PlacedBuilding> all = new List<PlacedBuilding>();

        /// <summary>Усі живі збудовані картками будівлі.</summary>
        public static IReadOnlyList<PlacedBuilding> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
        }

        /// <summary>На скільки нижче позиції будівлі лежить низ її спрайта (для привида в DeployInput теж).</summary>
        public const float BaseOffset = 0.35f;

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer shadow;
        [SerializeField] private SpriteRenderer rubble;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform healthBar;
        [SerializeField] private Transform muzzle;
        [SerializeField] private SpriteRenderer chargeGlow;     // сяйво перед пострілом
        [SerializeField] private SpriteRenderer flashRenderer;  // спалах у момент пострілу

        private const float SearchInterval = 0.2f;
        private const float FrameSeconds = 0.14f;      // скільки секунд показується один кадр атаки
        private const float ChargeTime = 0.25f;        // скільки перед пострілом світиться дуло
        private const float FlashDuration = 0.2f;
        private const float RecoilDuration = 0.18f;
        private const float RubbleFade = 2f;           // за скільки секунд зникають уламки
        private const float RubbleHeight = 0.9f;
        private static readonly Color BlueGlow = new Color(0.35f, 0.75f, 1f, 1f);
        private static readonly Color RedGlow = new Color(1f, 0.4f, 0.3f, 1f);
        private static readonly Color FrozenTint = new Color(0.65f, 0.85f, 1f, 1f);

        private Health health;
        private HealthBar bar;
        private HitFlash hitFlash;
        private PlacedBuildingData data;
        private Team team;
        private Color glowColor;

        private Sprite idleSprite;
        private Sprite[] attackFrames;
        private float bodyScale = 1f;
        private float deployTime;
        private float deployTimer;
        private bool initialized;
        private bool dead;
        private bool expired;          // true, якщо будівля загинула від закінчення часу, а не від ворога
        private float rubbleTimer;

        private Health target;
        private Vector2 lastAim;
        private float nextSearchTime;
        private float nextAttackTime;
        private bool volleyActive;
        private bool volleyFired;
        private float volleyTime;
        private float recoilTimer = -1f;
        private float flashTimer = -1f;
        private float charge;

        public PlacedBuildingData Data => data;
        public Team Team => team;
        public Health Health => health;

        /// <summary>Чи будівля ще "з'являється": стоїть, не стріляє й не втрачає життя, але вже вразлива.</summary>
        public bool IsDeploying => deployTimer > 0f;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        /// <summary>Налаштовує будівлю: HP, спрайт команди, масштаб, тінь, смужку HP, дуло й таймер появи.</summary>
        public void Init(PlacedBuildingData buildingData, Team ownerTeam)
        {
            data = buildingData;
            team = ownerTeam;
            glowColor = team == Team.Player ? BlueGlow : RedGlow;
            gameObject.name = data.id + "_" + team;

            health.Init(team, TargetKind.Building, data.maxHealth, data.bodyRadius);
            health.Damaged += OnDamaged;
            health.Died += OnDied;

            idleSprite = data.GetSprite(team);
            attackFrames = data.GetAttackFrames(team);
            if (attackFrames != null && attackFrames.Length < 2) attackFrames = null;

            int order = Mathf.RoundToInt(-transform.position.y * 100f);
            if (body != null)
            {
                if (idleSprite != null) body.sprite = idleSprite;
                else idleSprite = body.sprite;
                float h = idleSprite != null ? idleSprite.bounds.size.y : 0f;
                bodyScale = h > 0.0001f ? data.visualHeight / h : 1f;
                body.sortingOrder = order;
                hitFlash = gameObject.GetComponent<HitFlash>();
                if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();
                hitFlash.Init(body);
                gameObject.AddComponent<BuildingDamageFx>().Setup(health, body, data.visualHeight, false);
            }
            if (visualRoot == null && body != null) visualRoot = body.transform;

            if (shadow != null)
            {
                if (shadow.sprite != null && shadow.sprite.bounds.size.x > 0.0001f)
                {
                    float width = data.footprintTiles * ArenaLayout.TileSize * 1.5f;
                    float sx = width / shadow.sprite.bounds.size.x;
                    shadow.transform.localScale = new Vector3(sx, sx * 0.5f, 1f);
                    shadow.color = new Color(0f, 0f, 0f, 0.42f);
                    shadow.sortingOrder = order - 2;
                    shadow.transform.localPosition = new Vector3(0f, -BaseOffset * 0.4f, 0f);
                }
                else shadow.enabled = false;
            }

            if (rubble != null) rubble.enabled = false;

            // Дуло: на заданій частці висоти спрайта від його низу.
            if (muzzle != null) muzzle.localPosition = new Vector3(0f, data.visualHeight * data.muzzleFraction - BaseOffset, 0f);
            if (chargeGlow != null) { chargeGlow.sortingOrder = order + 1; chargeGlow.enabled = false; }
            if (flashRenderer != null) { flashRenderer.sortingOrder = order + 2; flashRenderer.enabled = false; }

            if (healthBar != null)
                healthBar.localPosition = new Vector3(0f, data.visualHeight - BaseOffset + 0.2f, 0f);
            bar = GetComponentInChildren<HealthBar>();
            if (bar != null) bar.Bind(health);

            GameManager gm = GameManager.Instance;
            deployTime = (gm != null && gm.Config != null) ? Mathf.Max(0f, gm.Config.unitDeployTime) : 0f;
            deployTimer = deployTime;
            nextAttackTime = Time.time;

            if (!all.Contains(this)) all.Add(this);
            initialized = true;
            ApplyBodyPose();
        }

        /// <summary>Точка дула, звідки вилітають снаряди.</summary>
        public Vector2 MuzzlePosition
        {
            get
            {
                if (muzzle != null) return muzzle.position;
                return (Vector2)transform.position + Vector2.up * (data.visualHeight * data.muzzleFraction - BaseOffset);
            }
        }

        private void Update()
        {
            if (!initialized) return;
            if (dead) { UpdateRubble(); return; }

            bool frozen = health.IsFrozen;   // заморожена будівля не стріляє, але час життя іде

            if (!MatchGate.IsPlaying) { ApplyBodyPose(); return; }

            // Поява: стоїмо, не стріляємо, час життя ще не йде.
            if (deployTimer > 0f)
            {
                deployTimer = Mathf.Max(0f, deployTimer - Time.deltaTime);
                ApplyBodyPose();
                return;
            }

            // Час життя тече завжди (і під заморозкою): HP зменшується без обліку шкоди.
            if (!DecayLife(Time.deltaTime)) return;

            if (!frozen) UpdateAttack(Time.deltaTime);

            UpdateCharge(!frozen && volleyActive && !volleyFired);
            UpdateFlash();
            ApplyBodyPose();
        }

        /// <summary>
        /// Зменшує HP на maxHealth / lifetime за секунду (SetCurrent — не рахується як шкода в статистиці).
        /// Коли HP майже закінчилось — будівля вичерпала час і знищується. Повертає false, якщо загинула.
        /// </summary>
        private bool DecayLife(float dt)
        {
            float decay = data.maxHealth / Mathf.Max(1f, data.lifetime) * dt;
            if (health.Current - decay <= 1f)
            {
                expired = true;
                health.TakeDamage(health.Current + 1f);   // джерела немає, тому шкода нікому не зараховується
                return false;
            }
            health.SetCurrent(health.Current - decay);
            if (bar != null) bar.Refresh();
            return true;
        }

        // ------------------------------------------------------------------ атака

        /// <summary>Пошук цілі, запуск залпу за інтервалом і хід анімації залпу.</summary>
        private void UpdateAttack(float dt)
        {
            if (volleyActive)
            {
                AdvanceVolley(dt);
                return;
            }

            Vector2 pos = transform.position;
            if (target != null && !IsValidTarget(pos, target)) target = null;
            if (target == null && Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + SearchInterval;
                target = Targeting.FindNearestInBand(pos, team, data.canTarget, data.minRange, data.attackRange);
            }

            if (target != null && Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + data.attackInterval;
                volleyActive = true;
                volleyFired = false;
                volleyTime = 0f;
            }
        }

        /// <summary>Ціль жива й лежить між мінімальною та максимальною дальністю (відстань до її краю).</summary>
        private bool IsValidTarget(Vector2 pos, Health t)
        {
            if (t.IsDead) return false;
            float d = Targeting.EdgeDistance(pos, t);
            return d >= data.minRange && d <= data.attackRange;
        }

        /// <summary>Крутить кадри атаки; на кадрі releaseFrame вистрілює; після останнього кадру повертається до спокою.</summary>
        private void AdvanceVolley(float dt)
        {
            volleyTime += dt;
            int frameCount = attackFrames != null ? attackFrames.Length : 0;
            float releaseDelay = Mathf.Max(1, data.releaseFrame) * FrameSeconds;
            float total = (frameCount > 0 ? frameCount : data.releaseFrame + 2) * FrameSeconds;

            if (frameCount > 0 && body != null)
            {
                int index = Mathf.Min(frameCount - 1, Mathf.FloorToInt(volleyTime / FrameSeconds));
                body.sprite = attackFrames[index];
            }

            if (!volleyFired && volleyTime >= releaseDelay)
            {
                volleyFired = true;
                Fire();
            }

            if (volleyTime >= total)
            {
                volleyActive = false;
                if (body != null && idleSprite != null) body.sprite = idleSprite;
            }
        }

        /// <summary>Постріл: дугові снаряди (катапульта) або кілька наведених стріл (вежа) із дула.</summary>
        private void Fire()
        {
            Vector2 pos = transform.position;
            // Ціль могла загинути чи вийти з радіуса поки йшла анімація: шукаємо нову.
            if (target == null || !IsValidTarget(pos, target))
                target = Targeting.FindNearestInBand(pos, team, data.canTarget, data.minRange, data.attackRange);
            if (target == null) return;

            Vector2 from = MuzzlePosition;
            lastAim = target.Position;

            if (data.arcHeight > 0f)
            {
                ArcShot shot = ArcShot.Create();
                shot.Launch(data.projectileSprite, from, target.Position, data.projectileSpeed, data.arcHeight, data.damage,
                    data.splashRadius, data.canTarget, team, health, 0.55f, new Color(1f, 0.55f, 0.15f, 1f));
            }
            else
            {
                int count = Mathf.Max(1, data.shotsPerVolley);
                for (int i = 0; i < count; i++)
                {
                    float offsetX = (i - (count - 1) * 0.5f) * data.volleySpreadX;
                    Projectile p = Projectile.Create(null);
                    p.Launch(data.projectileSprite, from + new Vector2(offsetX, 0f), target, data.projectileSpeed, data.damage,
                        health, 0.5f, glowColor);
                }
            }

            AudioManager.Play(data.attackSfx);
            recoilTimer = 0f;
            flashTimer = 0f;
            charge = 0f;
        }

        // ------------------------------------------------------------------ візуал

        /// <summary>Заряд дула в останні ChargeTime секунд перед пострілом (як у Tower).</summary>
        private void UpdateCharge(bool winding)
        {
            if (winding)
            {
                float releaseDelay = Mathf.Max(1, data.releaseFrame) * FrameSeconds;
                float untilShot = releaseDelay - volleyTime;
                charge = untilShot < ChargeTime ? Mathf.Clamp01(1f - untilShot / ChargeTime) : 0f;
            }
            else charge = Mathf.MoveTowards(charge, 0f, Time.deltaTime * 8f);

            if (chargeGlow == null) return;
            bool show = charge > 0.001f;
            chargeGlow.enabled = show;
            if (!show) return;
            SetSpriteSize(chargeGlow, data.visualHeight * 0.4f * Mathf.Lerp(0.3f, 1f, charge));
            Color c = glowColor;
            c.a = 0.9f * charge;
            chargeGlow.color = c;
        }

        /// <summary>Спалах у момент пострілу: росте й гасне за FlashDuration.</summary>
        private void UpdateFlash()
        {
            if (flashRenderer == null) return;
            if (flashTimer < 0f) { flashRenderer.enabled = false; return; }
            flashTimer += Time.deltaTime;
            float u = flashTimer / FlashDuration;
            if (u >= 1f) { flashTimer = -1f; flashRenderer.enabled = false; return; }
            flashRenderer.enabled = true;
            float grow = 1f - (1f - u) * (1f - u);
            SetSpriteSize(flashRenderer, data.visualHeight * 0.6f * Mathf.Lerp(0.5f, 1.3f, grow));
            Color c = Color.Lerp(glowColor, Color.white, 0.7f);
            c.a = 1f - u;
            flashRenderer.color = c;
            flashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, u * 25f);
        }

        private static void SetSpriteSize(SpriteRenderer sr, float size)
        {
            if (sr.sprite == null) return;
            float w = sr.sprite.bounds.size.x;
            float k = w > 0.0001f ? size / w : 1f;
            sr.transform.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>
        /// Поза корпуса щокадру з нуля: поява (масштаб 0.6 → 1 і прозорість), віддача після пострілу, удар від влучання,
        /// заморозка. Низ спрайта лишається на місці.
        /// </summary>
        private void ApplyBodyPose()
        {
            if (visualRoot == null || body == null) return;

            float deploy = deployTime > 0f ? 1f - Mathf.Clamp01(deployTimer / deployTime) : 1f;
            float deployScale = Mathf.Lerp(0.6f, 1f, deploy) + 0.08f * Mathf.Sin(deploy * Mathf.PI);
            float alpha = Mathf.Lerp(0.3f, 1f, deploy);

            float k = 0f;
            if (recoilTimer >= 0f)
            {
                recoilTimer += Time.deltaTime;
                float u = recoilTimer / RecoilDuration;
                if (u >= 1f) recoilTimer = -1f;
                else k += Mathf.Sin(u * Mathf.PI) * 0.06f;
            }
            if (hitFlash != null) k += hitFlash.Punch01 * 0.04f;

            float sx = (1f + k * 0.6f) * deployScale;
            float sy = (1f - k) * deployScale;
            visualRoot.localScale = new Vector3(bodyScale * sx, bodyScale * sy, 1f);
            visualRoot.localPosition = new Vector3(0f, -BaseOffset + data.visualHeight * sy * 0.5f, 0f);

            Color c = health != null && health.IsFrozen ? FrozenTint : Color.white;
            c.a = alpha;
            body.color = c;
        }

        private void OnDamaged(Health h, float amount)
        {
            if (hitFlash != null && !expired) hitFlash.Trigger();
        }

        // ------------------------------------------------------------------ смерть

        /// <summary>Знищення чи закінчення часу: ховає будівлю, показує уламки, дим і звук.</summary>
        private void OnDied(Health h)
        {
            dead = true;
            volleyActive = false;
            target = null;
            if (chargeGlow != null) chargeGlow.enabled = false;
            if (flashRenderer != null) flashRenderer.enabled = false;
            VfxManager.SpawnCollapse(body, transform.position.y, false);
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            if (shadow != null) shadow.enabled = false;
            if (healthBar != null) healthBar.gameObject.SetActive(false);

            if (rubble != null && data.rubbleSprite != null)
            {
                rubble.sprite = data.rubbleSprite;
                rubble.enabled = true;
                float sh = data.rubbleSprite.bounds.size.y;
                float k = sh > 0.0001f ? RubbleHeight / sh : 1f;
                rubble.transform.localScale = new Vector3(k, k, 1f);
                rubble.transform.localPosition = new Vector3(0f, -BaseOffset + RubbleHeight * 0.5f, 0f);
                rubble.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f) - 1;
                rubble.color = Color.white;
            }

            Vector2 center = (Vector2)transform.position + Vector2.up * (data.visualHeight * 0.3f);
            if (!expired) VfxManager.Spawn(VfxId.Explosion, center, data.visualHeight * 1.2f);
            VfxManager.Spawn(VfxId.Smoke, center, data.visualHeight * 1.2f);
            AudioManager.Play(SfxId.TowerDestroyed);
            if (!expired) CameraShake.Shake(0.12f, 0.25f);

            all.Remove(this);
        }

        /// <summary>Уламки лежать і плавно зникають за RubbleFade секунд, потім об'єкт видаляється.</summary>
        private void UpdateRubble()
        {
            rubbleTimer += Time.deltaTime;
            float u = rubbleTimer / RubbleFade;
            if (rubble != null)
            {
                Color c = rubble.color;
                c.a = 1f - Mathf.Clamp01(u);
                rubble.color = c;
            }
            if (u >= 1f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            all.Remove(this);
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }
    }
}
