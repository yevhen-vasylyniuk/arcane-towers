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

        /// <summary>Точка старту для польоту по дузі (метеор); без неї метеор падає згори.</summary>
        public void SetOrigin(Vector2 from)
        {
            hasOrigin = true;
            origin = new Vector3(from.x, from.y, 0f);
            Apply(0f);
        }

        /// <summary>Налаштовує ефект: size — діаметр спрайта у світових одиницях.</summary>
        public void Setup(VfxId id, SpriteRenderer renderer, float size, Color tint, float duration, Transform follow)
        {
            this.id = id;
            sr = renderer;
            this.tint = tint;
            this.duration = Mathf.Max(0.02f, duration);
            this.follow = follow;
            hadFollow = follow != null;
            basePosition = transform.position;
            if (follow != null) followOffset = basePosition - follow.position;

            float w = sr.sprite.bounds.size.x;
            baseScale = w > 0.0001f ? size / w : 1f;
            startRotation = (id == VfxId.Explosion || id == VfxId.Spark || id == VfxId.Slash) ? Random.Range(0f, 360f) : 0f;
            baseOrder = 6000 + Mathf.RoundToInt(-basePosition.y * 100f);
            // Коло появи лежить на землі під юнітом (під його тінню), а не над ним.
            if (id == VfxId.SpawnCircle) baseOrder = Mathf.RoundToInt(-basePosition.y * 100f) - 5;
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
            }
            else if (hadFollow)
            {
                Destroy(gameObject);
                return;
            }

            float t = elapsed / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Apply(t);
        }

        /// <summary>Виставляє масштаб/прозорість/позицію/обертання для моменту t у [0,1].</summary>
        private void Apply(float t)
        {
            float scale = 1f;
            float alpha = 1f;
            float rot = startRotation;
            Vector3 pos = basePosition;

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
                    scale = 1f + 0.04f * Mathf.Sin(elapsed * 6f);
                    alpha = Mathf.Min(Mathf.Clamp01(t / 0.05f), Mathf.Clamp01((1f - t) / 0.2f)) * 0.85f;
                    rot += elapsed * 25f;
                    break;
                case VfxId.FreezeCircle:
                    scale = Mathf.Lerp(0.3f, 1f, EaseOut(Mathf.Clamp01(t / 0.4f)));
                    alpha = t < 0.5f ? 1f : 1f - (t - 0.5f) / 0.5f;
                    break;
                case VfxId.IceBlock:
                    float popIn = Mathf.Clamp01(elapsed / 0.15f);
                    float fade = Mathf.Clamp01((duration - elapsed) / 0.25f);
                    scale = Mathf.Lerp(0.6f, 1f, EaseOut(popIn));
                    alpha = 0.85f * fade;
                    break;
                case VfxId.Meteor:
                    if (hasOrigin)
                    {
                        // Летить по дузі з кристала вежі в точку удару, розганяючись під кінець.
                        float k = t * t * 0.4f + t * 0.6f;
                        float arc = Mathf.Clamp(Vector3.Distance(origin, basePosition) * 0.35f, 1.2f, 3.5f);
                        Vector3 p0 = Vector3.Lerp(origin, basePosition, k);
                        p0.y += arc * 4f * k * (1f - k);
                        // Напрямок руху: похідна траєкторії.
                        float dk = 0.8f * t + 0.6f;
                        Vector3 vel = (basePosition - origin) * dk;
                        vel.y += arc * 4f * (1f - 2f * k) * dk;
                        pos = p0;
                        scale = Mathf.Lerp(0.7f, 1.1f, k);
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
