using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Яйце Фенікса на землі: не рухається й не атакує, отримує шкоду як наземний юніт.
    /// Якщо переживає час вилуплення (4 с; заморозка ставить таймер на паузу), народжує
    /// відродженого Фенікса з повним здоров'ям (який уже не відкладає друге яйце).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PhoenixEgg : MonoBehaviour
    {
        private static readonly List<PhoenixEgg> all = new List<PhoenixEgg>();

        /// <summary>Усі активні яйця Фенікса на арені.</summary>
        public static IReadOnlyList<PhoenixEgg> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
        }

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer shadow;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform healthBar;

        private static readonly Color FrozenTint = new Color(0.65f, 0.85f, 1f, 1f);

        private Health health;
        private HitFlash hitFlash;
        private UnitData phoenixData;
        private Team team;
        private Lane lane;
        private float hatchDuration;
        private float hatchTimer;
        private float baseScale = 1f;
        private float halfHeight = 0.5f;
        private float animTime;
        private bool initialized;
        private bool hatched;

        public Team Team => team;
        public Health Health => health;
        public float HatchProgress => hatchDuration > 0f ? 1f - Mathf.Clamp01(hatchTimer / hatchDuration) : 1f;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        /// <summary>Налаштовує яйце: HP, спрайт команди, масштаб, тінь, смужку HP та таймер вилуплення.</summary>
        public void Init(UnitData data, Team ownerTeam, Lane ownerLane)
        {
            phoenixData = data;
            team = ownerTeam;
            lane = ownerLane;
            gameObject.name = "phoenix_egg_" + ownerTeam;

            float eggHp = data != null ? Mathf.Max(1f, data.rebirthEggHealth) : 180f;
            float radius = data != null ? data.bodyRadius : 0.30f;
            float visualH = data != null ? Mathf.Max(0.4f, data.rebirthEggVisualHeight) : 1.05f;
            hatchDuration = data != null ? Mathf.Max(0.5f, data.rebirthHatchSeconds) : 4.0f;
            hatchTimer = hatchDuration;

            health.Init(ownerTeam, TargetKind.Ground, eggHp, radius);
            health.Damaged += OnDamaged;
            health.Died += OnDied;

            if (body != null)
            {
                if (visualRoot == null) visualRoot = body.transform;
                Sprite spr = data != null ? data.GetRebirthEggSprite(ownerTeam) : null;
                if (spr != null) body.sprite = spr;

                float h = body.sprite != null ? body.sprite.bounds.size.y : 0f;
                baseScale = h > 0.0001f ? visualH / h : 1f;
                halfHeight = visualH * 0.5f;
                visualRoot.localScale = Vector3.one * baseScale;
                visualRoot.localPosition = new Vector3(0f, halfHeight, 0f);
                body.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);

                hitFlash = gameObject.GetComponent<HitFlash>();
                if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();
                hitFlash.Init(body);
            }

            if (shadow != null)
            {
                if (shadow.sprite != null && shadow.sprite.bounds.size.x > 0.0001f)
                {
                    float sx = radius * 2.8f / shadow.sprite.bounds.size.x;
                    shadow.transform.localScale = new Vector3(sx, sx * 0.55f, 1f);
                    shadow.color = new Color(0f, 0f, 0f, 0.42f);
                    shadow.sortingOrder = body != null ? body.sortingOrder - 2 : -1;
                }
                else shadow.enabled = false;
                shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            }

            if (healthBar != null)
                healthBar.localPosition = new Vector3(0f, visualH + 0.18f, 0f);

            HealthBar bar = GetComponentInChildren<HealthBar>();
            if (bar != null) bar.Bind(health);

            if (!all.Contains(this)) all.Add(this);
            initialized = true;
        }

        private void Update()
        {
            if (!initialized || health.IsDead || hatched) return;

            bool frozen = health.IsFrozen;
            if (body != null) body.color = frozen ? FrozenTint : Color.white;

            // Заморозка або пауза матчу зупиняють таймер вилуплення.
            if (!MatchGate.IsPlaying || frozen) return;

            float dt = Time.deltaTime;
            hatchTimer -= dt;
            animTime += dt;

            // Легка пульсація та тремтіння перед вилупленням, щоб гравець бачив наближення відродження.
            if (visualRoot != null)
            {
                float progress = HatchProgress;
                float pulseSpeed = Mathf.Lerp(4f, 16f, progress);
                float pulseAmp = Mathf.Lerp(0.025f, 0.085f, progress);
                float s = 1f + Mathf.Sin(animTime * pulseSpeed) * pulseAmp;
                visualRoot.localScale = new Vector3(baseScale * s, baseScale * (2f - s), 1f);
                float wobble = progress > 0.65f ? Mathf.Sin(animTime * 28f) * (progress - 0.65f) * 24f : 0f;
                visualRoot.localRotation = Quaternion.Euler(0f, 0f, wobble);
                visualRoot.localPosition = new Vector3(0f, halfHeight * (2f - s), 0f);
            }

            if (hatchTimer <= 0f) Hatch();
        }

        /// <summary>Вилуплює відродженого Фенікса з повним здоров'ям і прибирає яйце без смерті.</summary>
        private void Hatch()
        {
            if (hatched || health.IsDead) return;
            hatched = true;
            if (UnitSpawner.Instance != null && phoenixData != null)
                UnitSpawner.Instance.SpawnReborn(phoenixData, transform.position, team, lane);
            all.Remove(this);
            Destroy(gameObject);
        }

        private void OnDamaged(Health h, float amount)
        {
            if (hitFlash != null) hitFlash.Trigger();
        }

        /// <summary>Знищення яйця ворогом: Фенікс не відроджується.</summary>
        private void OnDied(Health h)
        {
            VfxManager.SpawnUnitDeath(body, 0.35f, phoenixData.rebirthEggVisualHeight, team == Team.Player ? new Color(0.35f, 0.85f, 1f) : new Color(1f, 0.36f, 0.3f));
            AudioManager.Play(SfxId.UnitDeath);
            all.Remove(this);
            Destroy(gameObject);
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
