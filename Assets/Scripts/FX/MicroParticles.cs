using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Дрібні частинки бою: пил з-під ніг, іскри, уламки каменю, жар, короткі спалахи.
    /// Звичайні SpriteRenderer у пулі (без ParticleSystem): частинка має точку на землі та висоту,
    /// яку малюємо зсувом +Y, тож уламки падають і підскакують саме на землі.
    /// Усі виклики статичні й безпечні: без VfxManager на сцені (симулятор) нічого не відбувається.
    /// </summary>
    public class MicroParticles : MonoBehaviour
    {
        private const int MaxAlive = 320;      // межа, щоб великий бій не гальмував гру

        private class P
        {
            public SpriteRenderer sr;
            public Vector2 ground, vel;        // точка на землі та швидкість по ній
            public float height, heightVel, gravity, drag;
            public float sizeFrom, sizeTo;     // діаметр у світових одиницях
            public float stretch;              // витягування вздовж руху (іскри)
            public float rotation, spin;
            public float age, life;
            public float alpha, fadeIn;
            public Color color;
            public int orderBias;
        }

        private static MicroParticles instance;

        private Sprite soft, dot, shard, smoke;
        private readonly List<P> alive = new List<P>();
        private readonly Stack<P> pool = new Stack<P>();

        private static readonly Color DustColor = new Color(1f, 0.97f, 0.92f);
        private static readonly Color RockColor = new Color(0.36f, 0.33f, 0.31f);

        /// <summary>Викликає VfxManager: задає спрайти частинок.</summary>
        public void Setup(Sprite softGlow, Sprite dotSprite, Sprite shardSprite, Sprite smokeSprite)
        {
            instance = this;
            soft = softGlow;
            dot = dotSprite != null ? dotSprite : softGlow;
            shard = shardSprite != null ? shardSprite : dot;
            smoke = smokeSprite != null ? smokeSprite : softGlow;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ готові ефекти

        /// <summary>Хмарка пилу біля ніг; push — куди її трохи відносить.</summary>
        public static void Dust(Vector2 ground, float size, int count, Vector2 push, float alpha = 0.32f)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
            {
                P p = instance.Take(instance.smoke);
                if (p == null) return;
                p.ground = ground + Random.insideUnitCircle * (size * 0.25f);
                p.vel = push * Random.Range(0.6f, 1.2f) + Flat(Random.insideUnitCircle) * 0.25f;
                p.heightVel = Random.Range(0.15f, 0.45f);
                p.drag = 2.5f;
                p.sizeFrom = size * Random.Range(0.45f, 0.65f);
                p.sizeTo = size * Random.Range(1.1f, 1.5f);
                p.life = Random.Range(0.4f, 0.65f);
                p.alpha = alpha;
                p.fadeIn = 0.15f;
                p.rotation = Random.Range(0f, 360f);
                p.spin = Random.Range(-40f, 40f);
                p.color = DustColor;
                p.orderBias = -2;
            }
        }

        /// <summary>Кільце пилу, що розходиться від важкого удару чи падіння.</summary>
        public static void DustRing(Vector2 ground, float radius, int count, float alpha = 0.4f)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.5f) * Mathf.PI * 2f / count;
                Vector2 dir = Flat(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
                Dust(ground + dir * (radius * 0.3f), radius * 0.6f, 1, dir * radius * 2.2f, alpha);
            }
        }

        /// <summary>Снопик іскор, що летить переважно в бік dir (нульовий — на всі боки).</summary>
        public static void Sparks(Vector2 pos, Vector2 dir, Color color, int count, float speed = 3.4f)
        {
            if (instance == null) return;
            bool aimed = dir.sqrMagnitude > 0.0001f;
            float baseAngle = Mathf.Atan2(dir.y, dir.x);
            for (int i = 0; i < count; i++)
            {
                P p = instance.Take(instance.soft);
                if (p == null) return;
                float a = aimed ? baseAngle + Random.Range(-1.1f, 1.1f) : Random.Range(0f, Mathf.PI * 2f);
                p.ground = pos;
                p.vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (speed * Random.Range(0.45f, 1.15f));
                p.drag = 4.5f;
                p.sizeFrom = Random.Range(0.10f, 0.17f);
                p.sizeTo = 0.02f;
                p.stretch = 3.2f;
                p.life = Random.Range(0.18f, 0.36f);
                p.alpha = 1f;
                p.color = Color.Lerp(color, Color.white, Random.Range(0.15f, 0.6f));
                p.orderBias = 6000;
            }
        }

        /// <summary>Уламки каменю: підлітають, падають і раз підскакують.</summary>
        public static void Debris(Vector2 ground, int count, float power = 1f)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
            {
                P p = instance.Take(instance.shard);
                if (p == null) return;
                float a = Random.Range(0f, Mathf.PI * 2f);
                p.ground = ground;
                p.vel = Flat(new Vector2(Mathf.Cos(a), Mathf.Sin(a))) * (Random.Range(0.6f, 1.9f) * power);
                p.height = Random.Range(0.05f, 0.25f);
                p.heightVel = Random.Range(1.6f, 3.4f) * Mathf.Sqrt(power);
                p.gravity = 11f;
                p.sizeFrom = Random.Range(0.05f, 0.11f) * Mathf.Sqrt(power);
                p.sizeTo = p.sizeFrom * 0.8f;
                p.life = Random.Range(0.55f, 0.85f);
                p.alpha = 1f;
                p.rotation = Random.Range(0f, 360f);
                p.spin = Random.Range(-720f, 720f);
                p.color = RockColor * Random.Range(0.75f, 1.35f);
                p.orderBias = 5;
            }
        }

        /// <summary>Жаринки, що повільно здіймаються вгору й тануть.</summary>
        public static void Embers(Vector2 pos, float radius, Color color, int count)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
            {
                P p = instance.Take(instance.soft);
                if (p == null) return;
                p.ground = pos + Random.insideUnitCircle * radius;
                p.vel = Random.insideUnitCircle * 0.35f;
                p.heightVel = Random.Range(0.5f, 1.5f);
                p.drag = 0.8f;
                p.sizeFrom = Random.Range(0.08f, 0.17f);
                p.sizeTo = 0.02f;
                p.life = Random.Range(0.45f, 0.95f);
                p.alpha = 0.95f;
                p.fadeIn = 0.1f;
                p.color = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
                p.orderBias = 6000;
            }
        }

        /// <summary>М'який спалах світла в точці.</summary>
        public static void Flash(Vector2 pos, float size, Color color, float life = 0.14f)
        {
            if (instance == null) return;
            P p = instance.Take(instance.soft);
            if (p == null) return;
            p.ground = pos;
            p.sizeFrom = size * 0.6f;
            p.sizeTo = size;
            p.life = life;
            p.alpha = 0.9f;
            p.color = color;
            p.orderBias = 6000;
        }

        // ------------------------------------------------------------------ рух

        /// <summary>Камера дивиться згори під кутом, тому рух по землі вздовж y вкорочений.</summary>
        private static Vector2 Flat(Vector2 v)
        {
            return new Vector2(v.x, v.y * 0.6f);
        }

        private P Take(Sprite sprite)
        {
            if (sprite == null || alive.Count >= MaxAlive) return null;
            P p;
            if (pool.Count > 0) p = pool.Pop();
            else
            {
                p = new P();
                GameObject go = new GameObject("Particle");
                go.transform.SetParent(transform, false);
                p.sr = go.AddComponent<SpriteRenderer>();
            }
            p.sr.sprite = sprite;
            p.vel = Vector2.zero;
            p.height = p.heightVel = p.gravity = p.drag = 0f;
            p.stretch = p.rotation = p.spin = p.age = p.fadeIn = 0f;
            p.orderBias = 0;
            p.sr.enabled = false;              // увімкнеться в LateUpdate, коли всі поля вже задано
            alive.Add(p);
            return p;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                P p = alive[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    p.sr.enabled = false;
                    pool.Push(p);
                    alive[i] = alive[alive.Count - 1];
                    alive.RemoveAt(alive.Count - 1);
                    continue;
                }
                Step(p, dt);
                Draw(p);
            }
        }

        private static void Step(P p, float dt)
        {
            float keep = Mathf.Exp(-p.drag * dt);
            p.vel *= keep;
            p.ground += p.vel * dt;
            p.heightVel = p.heightVel * keep - p.gravity * dt;
            p.height += p.heightVel * dt;
            if (p.gravity > 0f && p.height < 0f)
            {
                p.height = 0f;
                p.heightVel = Mathf.Abs(p.heightVel) > 0.8f ? -p.heightVel * 0.35f : 0f;
                p.vel *= 0.5f;
                p.spin *= 0.4f;
            }
            p.rotation += p.spin * dt;
        }

        private static void Draw(P p)
        {
            float t = p.age / p.life;
            float size = Mathf.Lerp(p.sizeFrom, p.sizeTo, 1f - (1f - t) * (1f - t));
            float w = p.sr.sprite.bounds.size.x;
            float s = w > 0.0001f ? size / w : 1f;
            Transform tr = p.sr.transform;
            tr.position = new Vector3(p.ground.x, p.ground.y + p.height, 0f);
            if (p.stretch > 0f)
            {
                float k = 1f + p.stretch * Mathf.Clamp01(p.vel.magnitude / 3f);
                tr.localScale = new Vector3(s * k, s * 0.8f, 1f);
                tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.vel.y, p.vel.x) * Mathf.Rad2Deg);
            }
            else
            {
                tr.localScale = new Vector3(s, s, 1f);
                tr.rotation = Quaternion.Euler(0f, 0f, p.rotation);
            }
            float a = p.alpha * (1f - t * t);
            if (p.fadeIn > 0f) a *= Mathf.Clamp01(t / p.fadeIn);
            p.sr.color = new Color(p.color.r, p.color.g, p.color.b, a);
            p.sr.sortingOrder = Mathf.RoundToInt(-p.ground.y * 100f) + p.orderBias;
            p.sr.enabled = true;
        }
    }
}
