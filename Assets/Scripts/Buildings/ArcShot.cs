using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Дуговий снаряд катапульти (валун): летить по параболі в точку, де стояла ціль у момент пострілу,
    /// обертається вздовж траєкторії, а при падінні завдає шкоди всім ворогам потрібного типу в радіусі вибуху.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class ArcShot : MonoBehaviour
    {
        private const float MinFlightTime = 0.45f;   // навіть зовсім близька ціль має отримати помітний політ

        private static readonly List<Health> buffer = new List<Health>();

        private SpriteRenderer sr;
        private TrailRenderer trailRenderer;
        private Vector2 from;
        private Vector2 landing;
        private float arcHeight;
        private float flightTime;
        private float timer;
        private float damage;
        private float splashRadius;
        private TargetMask mask;
        private Team team;
        private Health source;
        private bool launched;

        /// <summary>Створює порожній об'єкт із SpriteRenderer і компонентом снаряда.</summary>
        public static ArcShot Create()
        {
            GameObject go = new GameObject("ArcShot");
            return go.AddComponent<ArcShot>();
        }

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        /// <summary>Запускає валун з точки from у точку landing; швидкість — горизонтальна, світових одиниць за секунду.</summary>
        public void Launch(Sprite sprite, Vector2 from, Vector2 landing, float speed, float arcHeight, float damage,
            float splashRadius, TargetMask mask, Team team, Health source, float visualSize, Color trailColor)
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            this.from = from;
            this.landing = landing;
            this.arcHeight = arcHeight;
            this.damage = damage;
            this.splashRadius = splashRadius;
            this.mask = mask;
            this.team = team;
            this.source = source;
            flightTime = Mathf.Max(MinFlightTime, Vector2.Distance(from, landing) / Mathf.Max(0.1f, speed));
            timer = 0f;

            sr.sprite = sprite;
            if (sprite != null && sprite.bounds.size.x > 0.0001f)
            {
                float s = visualSize / sprite.bounds.size.x;
                transform.localScale = new Vector3(s, s, 1f);
            }
            transform.position = new Vector3(from.x, from.y, 0f);
            UpdateSorting();
            AddTrail(trailColor, visualSize);
            launched = true;
        }

        /// <summary>Шлейф за валуном (як у Projectile): якщо матеріалу немає — без шлейфу.</summary>
        private void AddTrail(Color color, float size)
        {
            Material mat = VfxManager.TrailMaterial;
            if (mat == null) return;
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.35f;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = size * 0.6f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            Color head = color; head.a = 0.85f;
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

        private void Update()
        {
            if (!launched || !MatchGate.IsPlaying) return;

            timer += Time.deltaTime;
            float u = Mathf.Clamp01(timer / flightTime);

            // Парабола: пряма лінія по землі + підйом arcHeight * 4u(1-u).
            Vector2 flat = Vector2.Lerp(from, landing, u);
            Vector2 pos = flat + Vector2.up * (arcHeight * 4f * u * (1f - u));
            transform.position = new Vector3(pos.x, pos.y, 0f);

            // Обертання вздовж траєкторії: швидкість = похідна положення за часом.
            Vector2 velocity = (landing - from) / flightTime + Vector2.up * (arcHeight * 4f * (1f - 2f * u) / flightTime);
            if (velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            UpdateSorting();

            if (u >= 1f) Land();
        }

        /// <summary>Падіння: вибух, шкода ворогам у радіусі, звук і невелика тряска камери.</summary>
        private void Land()
        {
            launched = false;
            VfxManager.Spawn(VfxId.Explosion, landing, Mathf.Max(1.2f, splashRadius * 2.6f));
            VfxManager.Spawn(VfxId.Smoke, landing, Mathf.Max(1f, splashRadius * 2.2f));
            AudioManager.Play(SfxId.Explosion);
            CameraShake.Shake(0.08f, 0.2f);

            Targeting.GetInRadius(landing, splashRadius, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                Health h = buffer[i];
                if (h == null || h.IsDead || h.Team == team) continue;
                if (!mask.Includes(h.Kind)) continue;
                h.TakeDamage(damage, source != null ? source : null);
            }
            Destroy(gameObject);
        }

        private void UpdateSorting()
        {
            sr.sortingOrder = 5500 + Mathf.RoundToInt(-landing.y * 100f);
            if (trailRenderer != null) trailRenderer.sortingOrder = sr.sortingOrder - 1;
        }
    }
}
