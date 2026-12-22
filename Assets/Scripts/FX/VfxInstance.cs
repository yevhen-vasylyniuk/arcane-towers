using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Один тимчасовий ефект: анімує масштаб, прозорість, обертання й позицію за кривими,
    /// що залежать від VfxId, і знищує об'єкт після завершення.
    /// </summary>
    public class VfxInstance : MonoBehaviour
    {
        private VfxId id;
        private SpriteRenderer sr;
        private Color tint;
        private float duration;
        private float elapsed;
        private float baseScale;
        private float startRotation;
        private Transform follow;
        private bool hadFollow;
        private Vector3 followOffset;
        private Vector3 basePosition;
        private int baseOrder;
        private bool hasOrigin;
        private Vector3 origin;
        private float size;
        private float emitTimer;
        private int orderLift;               // крига літуна малюється разом із літунами
        private SpriteRenderer groundShadow;         // тінь метеора, що летить
        private const int GroundShadowOrder = -1400; // на землі, під юнітами й вежами
        private const float MeteorRockOffset = 0.41f; // від середини картинки метеора до каменя, у частках її ширини
        private const float ShakeTime = 0.35f;       // крига тремтить перед тим, як розколотися

        /// <summary>Точка старту для польоту в ціль (метеор); без неї метеор падає згори.</summary>
        public void SetOrigin(Vector2 from, Sprite shadowSprite)
        {
            hasOrigin = true;
            origin = new Vector3(from.x, from.y, 0f);
            if (shadowSprite != null)
            {
                groundShadow = new GameObject("GroundShadow").AddComponent<SpriteRenderer>();
                groundShadow.transform.SetParent(transform, false);
                groundShadow.sprite = shadowSprite;
                groundShadow.sortingOrder = GroundShadowOrder;
            }
            Apply(0f);
        }

        /// <summary>
        /// Тінь метеора на землі: що вище він летить, то далі від нього вбік і вниз вона лежить і то вона блідіша.
        /// У точці удару тінь і метеор сходяться. Масштаб і поворот метеора тінь не успадковує.
        /// </summary>
        private void MoveGroundShadow(Vector3 ground, float height)
        {
            float width = size * Mathf.Lerp(1.2f, 1.05f, height) / groundShadow.sprite.bounds.size.x;
            Transform tr = groundShadow.transform;
            tr.position = ground + new Vector3(1.05f, -0.7f, 0f) * height;
            tr.rotation = Quaternion.identity;
            tr.localScale = new Vector3(width, width * 0.6f, 1f) / Mathf.Max(0.0001f, transform.localScale.x);
            groundShadow.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.85f, 0.7f, height));
        }

        /// <summary>Налаштовує ефект: size — діаметр спрайта у світових одиницях.</summary>
        public void Setup(VfxId id, SpriteRenderer renderer, float size, Color tint, float duration, Transform follow)
        {
            this.id = id;
            sr = renderer;
            this.tint = tint;
            this.duration = Mathf.Max(0.02f, duration);
            this.follow = follow;
            this.size = size;
            hadFollow = follow != null;
            basePosition = transform.position;
            if (follow != null) followOffset = basePosition - follow.position;

            float w = sr.sprite.bounds.size.x;
            baseScale = w > 0.0001f ? size / w : 1f;
            startRotation = (id == VfxId.Explosion || id == VfxId.Spark || id == VfxId.Slash || id == VfxId.Scorch) ? Random.Range(0f, 360f) : 0f;
            baseOrder = 6000 + Mathf.RoundToInt(-basePosition.y * 100f);
            // Коло появи лежить на землі під юнітом (під його тінню), а не над ним.
            if (id == VfxId.SpawnCircle) baseOrder = Mathf.RoundToInt(-basePosition.y * 100f) - 5;
            // Кола заклять і випалений слід лежать на землі, під усіма юнітами й вежами.
            if (id == VfxId.Scorch) baseOrder = -1450;
            else if (id == VfxId.ScorchHot) baseOrder = -1449;
            else if (id == VfxId.FreezeCircle) baseOrder = -1440;
            else if (id == VfxId.HealCircle) baseOrder = -1430;
            if (id == VfxId.IceBlock && follow != null)
            {
                Health frozen = follow.GetComponent<Health>();
                if (frozen != null && frozen.Kind == TargetKind.Air) orderLift = 3000;
                baseOrder = IceOrder();
            }
            sr.sortingOrder = baseOrder;
            Apply(0f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;

            // Ефект, прив'язаний до об'єкта, зникає разом із ним.
            if (follow != null)
            {
                basePosition = follow.position + followOffset;
                if (id == VfxId.IceBlock) sr.sortingOrder = IceOrder();
            }
            else if (hadFollow)
            {
                if (id == VfxId.IceBlock) Shatter();
                Destroy(gameObject);
                return;
            }

            float t = elapsed / duration;
            if (t >= 1f)
            {
                if (id == VfxId.IceBlock) Shatter();
                Destroy(gameObject);
                return;
            }
            Apply(t);
            Emit(t);
        }

        /// <summary>Крига — одразу перед своїм юнітом, але за тими, хто стоїть ближче до гравця.</summary>
        private int IceOrder()
        {
            return Mathf.RoundToInt(-follow.position.y * 100f) + orderLift + 2;
        }

        /// <summary>Крига розлітається на уламки.</summary>
        private void Shatter()
        {
            Vector2 foot = (Vector2)basePosition + Vector2.down * (size * 0.35f);
            MicroParticles.IceShards(foot, size * 0.35f, Mathf.Clamp(Mathf.RoundToInt(size * 7f), 8, 18), 0.8f + size * 0.15f);
            MicroParticles.Dust(foot, size * 0.6f, 4, Vector2.zero, 0.4f, 0, FrostColor);
            MicroParticles.Flash(basePosition, size * 1.3f, new Color(0.7f, 0.93f, 1f), 0.14f);
        }

        private static readonly Color FrostColor = new Color(0.78f, 0.94f, 1f);

        /// <summary>Частинки, які ефект випускає, поки триває.</summary>
        private void Emit(float t)
        {
            if (id != VfxId.HealCircle && id != VfxId.Meteor && id != VfxId.FreezeCircle && id != VfxId.ScorchHot) return;
            emitTimer -= Time.deltaTime;
            if (emitTimer > 0f) return;
            switch (id)
            {
                case VfxId.HealCircle:
                    emitTimer = 0.07f;
                    if (t < 0.9f) MicroParticles.Embers(basePosition, size * 0.42f, new Color(0.4f, 1f, 0.5f), 1);
                    break;
                case VfxId.Meteor:
                    emitTimer = 0.025f;
                    MicroParticles.Embers(transform.position, size * 0.16f, new Color(1f, 0.55f, 0.15f), 2);
                    MicroParticles.Plume(transform.position, size * 0.42f, 0.3f, 0.5f, 8990);
                    break;
                case VfxId.FreezeCircle:
                    emitTimer = 0.12f;
                    if (t < 0.7f) MicroParticles.Dust((Vector2)basePosition + Random.insideUnitCircle * size * 0.4f, size * 0.24f, 1, Vector2.zero, 0.3f, 0, FrostColor);
                    break;
                case VfxId.ScorchHot:
                    emitTimer = 0.16f;
                    if (t < 0.75f)
                    {
                        Vector2 at = (Vector2)basePosition + Random.insideUnitCircle * size * 0.26f;
                        MicroParticles.Plume(at, size * 0.16f, 0.4f, 0.32f * (1f - t), 0);
                        MicroParticles.Embers(at, 0.1f, new Color(1f, 0.55f, 0.15f), 1);
                    }
                    break;
            }
        }

        /// <summary>Виставляє масштаб/прозорість/позицію/обертання для моменту t у [0,1].</summary>
        private void Apply(float t)
        {
            float scale = 1f;
            float alpha = 1f;
            float rot = startRotation;
            Vector3 pos = basePosition;
            Vector3 ground = basePosition;   // точка на землі під метеором
            float height = 0f;               // його висота: 0 — біля землі, 1 — найвище

            switch (id)
            {
                case VfxId.Explosion:
                    scale = Mathf.Lerp(0.3f, 1f, EaseOut(Mathf.Clamp01(t / 0.35f))) * (1f + 0.15f * t);
                    alpha = t < 0.5f ? 1f : 1f - (t - 0.5f) / 0.5f;
                    rot += t * 30f;
                    break;
                case VfxId.Smoke:
                    scale = Mathf.Lerp(0.5f, 1.2f, EaseOut(t));
                    alpha = 0.7f * (1f - t);
                    pos.y += t * 0.6f;
                    rot += t * 20f;
                    break;
                case VfxId.Spark:
                    scale = Mathf.Lerp(0.4f, 1f, EaseOut(t));
                    alpha = 1f - t;
                    break;
                case VfxId.Slash:
                    scale = Mathf.Lerp(0.6f, 1.1f, EaseOut(t));
                    alpha = 1f - t * t;
                    break;
                case VfxId.SpawnCircle:
                    // Коло появи стискається й тане за час появи юніта.
                    scale = Mathf.Lerp(1.15f, 0.55f, t);
                    alpha = 0.9f * (1f - t * t);
                    break;
                case VfxId.HealCircle:
                    scale = Mathf.Lerp(0.55f, 1f, EaseOut(Mathf.Clamp01(elapsed / 0.3f)));
                    alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.25f), Mathf.Clamp01((1f - t) / 0.15f)) * (0.62f + 0.1f * Mathf.Sin(elapsed * 5f));
                    rot += elapsed * 9f;
                    break;
                case VfxId.FreezeCircle:
                    scale = Mathf.Lerp(0.25f, 1f, EaseOut(Mathf.Clamp01(elapsed / 0.22f)));
                    alpha = Mathf.Clamp01((1f - t) / 0.3f);        // іній тримається, поки діє холод
                    break;
                case VfxId.Scorch:
                    alpha = Mathf.Clamp01(elapsed / 0.08f) * Mathf.Clamp01((1f - t) / 0.45f);
                    break;
                case VfxId.ScorchHot:
                    alpha = (1f - t) * (1f - t) * (0.88f + 0.12f * Mathf.Sin(elapsed * 13f));
                    break;
                case VfxId.IceBlock:
                    float popIn = Mathf.Clamp01(elapsed / 0.15f);
                    float left = duration - elapsed;
                    scale = Mathf.Lerp(0.4f, 1f, EaseOut(popIn));
                    pos.y -= size * 0.4f * (1f - scale);             // кристали ростуть від землі
                    if (left < ShakeTime) pos.x += Mathf.Sin(elapsed * 85f) * 0.035f * (1f - left / ShakeTime);
                    alpha = 0.94f;
                    break;
                case VfxId.Meteor:
                    if (hasOrigin)
                    {
                        // Летить із кристала вежі просто в точку удару, розганяючись під кінець.
                        // Висоту показують розмір (угорі метеор ближчий до нас) і тінь на землі. Дуга по екрану є
                        // лише в кидках убік: якби вона була й у кидках уперед, метеор перелітав би ціль і розвертався.
                        float k = t * t * 0.4f + t * 0.6f;
                        height = 4f * k * (1f - k);
                        Vector3 way = basePosition - origin;
                        float length = Mathf.Max(0.01f, way.magnitude);
                        float arc = Mathf.Min(length * 0.25f, 2.5f) * Mathf.Abs(way.x) / length;
                        ground = Vector3.Lerp(origin, basePosition, k);
                        // Напрямок руху: похідна траєкторії.
                        Vector3 vel = way + Vector3.up * (arc * 4f * (1f - 2f * k));
                        scale = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(k * 2.5f)) + 0.4f * height;
                        // На траєкторії лежить сам камінь, а не середина картинки: полум'я тягнеться позаду.
                        pos = ground + Vector3.up * (arc * height) - vel.normalized * (MeteorRockOffset * size * scale);
                        alpha = Mathf.Clamp01(t / 0.08f);
                        rot = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg + 90f;
                        sr.sortingOrder = 9000;
                    }
                    else
                    {
                        // Падає з висоти +6 по y на точку удару (прискорення вниз).
                        pos.y += 6f * (1f - t * t);
                        pos.x += 1.5f * (1f - t * t);
                        scale = 1f;
                        alpha = Mathf.Clamp01(t / 0.1f);
                        rot += Mathf.Atan2(-6f, -1.5f) * Mathf.Rad2Deg + 90f;
                    }
                    break;
                case VfxId.HitFlash:
                    scale = Mathf.Lerp(0.5f, 1.2f, EaseOut(t));
                    alpha = 1f - t;
                    break;
            }

            transform.position = pos;
            transform.localScale = Vector3.one * (baseScale * scale);
            transform.rotation = Quaternion.Euler(0f, 0f, rot);
            if (groundShadow != null) MoveGroundShadow(ground, height);   // після метеора, інакше він потягне тінь за собою
            Color c = tint;
            c.a = tint.a * alpha;
            sr.color = c;
        }

        private static float EaseOut(float x)
        {
            return 1f - (1f - x) * (1f - x);
        }
    }
}
