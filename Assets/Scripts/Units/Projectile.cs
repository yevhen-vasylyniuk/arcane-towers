using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Снаряд, що летить до цілі (наводиться), завдає шкоди й зникає.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class Projectile : MonoBehaviour
    {
        private const float MaxLifetime = 6f;

        private SpriteRenderer sr;
        private Health target;
        private Health source;
        private Vector2 lastKnownAim;
        private float speed;
        private float damage;
        private float life;
        private bool launched;
        private TrailRenderer trailRenderer;
        private Color glow = Color.white;
        private float moteTimer;

        private const float MoteInterval = 0.05f;   // як часто снаряд губить жаринку

        /// <summary>Створює снаряд: клонує префаб або будує порожній об'єкт із SpriteRenderer.</summary>
        public static Projectile Create(Projectile prefab)
        {
            if (prefab != null) return Instantiate(prefab);
            GameObject go = new GameObject("Projectile");
            return go.AddComponent<Projectile>();
        }

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        /// <summary>Запускає снаряд із точки from у ціль.</summary>
        public void Launch(Sprite sprite, Vector2 from, Health target, float speed, float damage, Health source, float visualSize = 0.5f, Color? trailColor = null)
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            this.target = target;
            this.source = source;
            this.speed = Mathf.Max(0.1f, speed);
            this.damage = damage;
            transform.position = new Vector3(from.x, from.y, 0f);
            sr.sprite = sprite;
            if (sprite != null && sprite.bounds.size.x > 0.0001f)
            {
                float s = visualSize / sprite.bounds.size.x;
                transform.localScale = new Vector3(s, s, 1f);
            }
            lastKnownAim = target != null ? AimPoint(target) : from;
            life = 0f;
            launched = true;
            UpdateSorting();
            glow = trailColor ?? Color.white;
            AddTrail(glow, visualSize);
            MicroParticles.Flash(from, visualSize * 1.3f, glow, 0.12f);
        }

        /// <summary>
        /// Короткий шлейф, що згасає: TrailRenderer із простим матеріалом від VfxManager.
        /// Без VfxManager (тестова сцена, симулятор) або без матеріалу шлейфу просто немає.
        /// </summary>
        private void AddTrail(Color color, float size)
        {
            Material mat = VfxManager.TrailMaterial;
            if (mat == null) return;
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.26f;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = size * 0.3f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));   // 0 = голова (нова точка), 1 = хвіст
            Color head = color; head.a = 0.6f;
            Color tail = color; tail.a = 0f;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                      new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sortingOrder = sr.sortingOrder - 1;
            trail.Clear();
            trailRenderer = trail;
        }

        /// <summary>Точка прицілювання: трохи вище "ніг" цілі, у центр тіла.</summary>
        private static Vector2 AimPoint(Health h)
        {
            float lift = h.Kind == TargetKind.Air ? 0.9f : (h.Kind == TargetKind.Building ? 0.5f : 0.4f);
            return h.Position + Vector2.up * lift;
        }

        private void Update()
        {
            if (!launched || !MatchGate.IsPlaying) return;

            life += Time.deltaTime;
            if (life > MaxLifetime) { Destroy(gameObject); return; }

            bool targetAlive = target != null && !target.IsDead;
            if (targetAlive) lastKnownAim = AimPoint(target);

            Vector2 pos = transform.position;
            Vector2 delta = lastKnownAim - pos;
            float dist = delta.magnitude;
            float step = speed * Time.deltaTime;

            if (dist <= step + 0.02f)
            {
                Arrive(targetAlive);
                return;
            }

            Vector2 dir = delta / dist;
            pos += dir * step;
            transform.position = new Vector3(pos.x, pos.y, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            UpdateSorting();

            moteTimer += Time.deltaTime;
            if (moteTimer >= MoteInterval)
            {
                moteTimer = 0f;
                MicroParticles.Embers(pos, 0.06f, glow, 1);
            }
        }

        /// <summary>Влучання: шкода (якщо ціль жива) та іскри, потім знищення.</summary>
        private void Arrive(bool targetAlive)
        {
            if (targetAlive)
            {
                // Знищене джерело (юніт уже помер) не передаємо як Health.
                target.TakeDamage(damage, source != null ? source : null);
                VfxManager.Spawn(VfxId.Spark, lastKnownAim, 0.6f);
                MicroParticles.Flash(lastKnownAim, 0.9f, glow);
                MicroParticles.Sparks(lastKnownAim, Vector2.zero, glow, 7, 2.6f);
            }
            Destroy(gameObject);
        }

        private void UpdateSorting()
        {
            sr.sortingOrder = 5000 + Mathf.RoundToInt(-transform.position.y * 100f);
            if (trailRenderer != null) trailRenderer.sortingOrder = sr.sortingOrder - 1;
        }
    }
}
