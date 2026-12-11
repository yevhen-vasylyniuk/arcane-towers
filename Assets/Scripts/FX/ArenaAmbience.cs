using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// «Жива» арена: течія річки, метелики, тіні хмар і пульсація кристалів-маркерів.
    /// Усі об'єкти створює BuilderArenaScene; тут лише їхній рух. Чисто декоративне,
    /// на гру не впливає. Годинник — Time.deltaTime, тож на паузі все завмирає разом із боєм.
    /// </summary>
    public class ArenaAmbience : MonoBehaviour
    {
        [Header("Річка: шари, що пливуть (кожен — пара копій поруч)")]
        [SerializeField] private Transform[] flowLayers;
        [SerializeField] private float[] flowSpeeds;          // одиниць за секунду, + праворуч
        [SerializeField] private SpriteRenderer[] flowRenderers;
        [SerializeField] private float[] flowAlpha;           // базова прозорість кожного шару
        [SerializeField] private float layerWidth = 10.8f;    // ширина однієї копії текстури

        [Header("Метелики")]
        [SerializeField] private Transform[] butterflies;
        [SerializeField] private Transform[] butterflyShadows;
        [SerializeField] private Vector2 areaMin = new Vector2(-5.1f, -6.3f);
        [SerializeField] private Vector2 areaMax = new Vector2(5.1f, 8.3f);
        [SerializeField] private float butterflySpeed = 0.55f;
        [SerializeField] private float flapRate = 9f;         // помахів за секунду (приблизно)

        [Header("Тіні хмар")]
        [SerializeField] private Transform[] cloudShadows;
        [SerializeField] private float cloudSpeed = 0.18f;

        [Header("Кристали")]
        [SerializeField] private SpriteRenderer[] crystalGlows;

        private Vector2[] heading;
        private float[] noiseSeed;
        private float[] baseScale;
        private float[] flapPhase;
        private float[] restTimer;
        private float[] glowPhase;
        private float[] glowAlpha;

        private void Awake()
        {
            int n = butterflies != null ? butterflies.Length : 0;
            heading = new Vector2[n];
            noiseSeed = new float[n];
            baseScale = new float[n];
            flapPhase = new float[n];
            restTimer = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                heading[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                noiseSeed[i] = Random.value * 100f;
                baseScale[i] = butterflies[i].localScale.x;
                flapPhase[i] = Random.value * 10f;
                butterflies[i].position = new Vector3(Random.Range(areaMin.x, areaMax.x), Random.Range(areaMin.y, areaMax.y), 0f);
            }

            int g = crystalGlows != null ? crystalGlows.Length : 0;
            glowPhase = new float[g];
            glowAlpha = new float[g];
            for (int i = 0; i < g; i++)
            {
                glowPhase[i] = Random.value * 10f;
                glowAlpha[i] = crystalGlows[i].color.a;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            UpdateRiver(dt);
            UpdateButterflies(dt);
            UpdateClouds(dt);
            UpdateGlows();
        }

        private void UpdateRiver(float dt)
        {
            if (flowLayers == null) return;
            for (int i = 0; i < flowLayers.Length; i++)
            {
                Transform t = flowLayers[i];
                Vector3 p = t.localPosition;
                p.x += flowSpeeds[i] * dt;
                // Дві копії поруч: коли зсунулися на ширину — повертаємо назад, шву не видно.
                if (p.x > layerWidth) p.x -= layerWidth;
                if (p.x < -layerWidth) p.x += layerWidth;
                t.localPosition = p;
            }
            // Легке «дихання» яскравості, щоб відблиски жили, а не лише їхали.
            if (flowRenderers == null) return;
            for (int i = 0; i < flowRenderers.Length; i++)
            {
                SpriteRenderer sr = flowRenderers[i];
                int layer = Mathf.Min(i / 2, flowAlpha.Length - 1);
                Color c = sr.color;
                c.a = flowAlpha[layer] * (0.8f + 0.2f * Mathf.Sin(Time.time * (0.7f + layer * 0.4f) + layer * 2f));
                sr.color = c;
            }
        }

        private void UpdateButterflies(float dt)
        {
            if (butterflies == null) return;
            float t = Time.time;
            for (int i = 0; i < butterflies.Length; i++)
            {
                Transform b = butterflies[i];
                Vector3 pos = b.position;

                // Інколи метелик зависає на місці (наче сів на траву) і махає повільніше.
                if (restTimer[i] > 0f) restTimer[i] -= dt;
                else if (Random.value < dt * 0.06f) restTimer[i] = Random.Range(0.8f, 2.2f);
                bool resting = restTimer[i] > 0f;

                // Курс плавно повертає за шумом Перліна — політ «зигзагами», як у справжніх.
                float turn = (Mathf.PerlinNoise(noiseSeed[i], t * 0.6f) - 0.5f) * 6f;
                heading[i] = Rotate(heading[i], turn * dt);

                // Біля меж арени розвертаємо до центру.
                Vector2 p2 = pos;
                if (p2.x < areaMin.x || p2.x > areaMax.x || p2.y < areaMin.y || p2.y > areaMax.y)
                {
                    Vector2 toCenter = (Vector2.zero - p2).normalized;
                    heading[i] = Vector2.Lerp(heading[i], toCenter, dt * 3f).normalized;
                }

                float speed = resting ? 0f : butterflySpeed * (0.7f + 0.6f * Mathf.PerlinNoise(t * 0.8f, noiseSeed[i]));
                Vector2 bob = new Vector2(0f, Mathf.Sin(t * 5f + noiseSeed[i]) * 0.08f);
                pos += (Vector3)(heading[i] * speed * dt + bob * dt);
                b.position = pos;

                // Тіло дивиться за курсом (спрайт намальовано головою вгору).
                float ang = Mathf.Atan2(heading[i].y, heading[i].x) * Mathf.Rad2Deg - 90f;
                b.rotation = Quaternion.Euler(0f, 0f, ang);

                // Помах крил: згляду зверху крила стискаються по ширині й розкриваються знову.
                flapPhase[i] += dt * (resting ? flapRate * 0.25f : flapRate) * Mathf.PI;
                float open = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(flapPhase[i]));
                b.localScale = new Vector3(baseScale[i] * open, baseScale[i], 1f);

                if (butterflyShadows != null && i < butterflyShadows.Length && butterflyShadows[i] != null)
                {
                    // Тінь трохи нижче й правіше — світло падає згори зліва, як на фоні.
                    Transform s = butterflyShadows[i];
                    s.position = pos + new Vector3(0.12f, -0.22f, 0f);
                    s.rotation = b.rotation;
                    s.localScale = b.localScale;
                }
            }
        }

        private void UpdateClouds(float dt)
        {
            if (cloudShadows == null) return;
            for (int i = 0; i < cloudShadows.Length; i++)
            {
                Transform c = cloudShadows[i];
                Vector3 p = c.position;
                p.x += cloudSpeed * dt;
                p.y -= cloudSpeed * 0.35f * dt;
                float half = c.localScale.x * 2.6f;        // спрайт 512 px = 5.12 одиниці
                if (p.x - half > 5.6f || p.y + half < -9.8f)
                {
                    // Виходить за правий/нижній край — повертаємо ліворуч або вгору з новою висотою.
                    if (Random.value < 0.5f) p = new Vector3(-5.6f - half, Random.Range(-6f, 9f), 0f);
                    else p = new Vector3(Random.Range(-6f, 4f), 9.8f + half, 0f);
                }
                c.position = p;
            }
        }

        private void UpdateGlows()
        {
            if (crystalGlows == null) return;
            float t = Time.time;
            for (int i = 0; i < crystalGlows.Length; i++)
            {
                SpriteRenderer sr = crystalGlows[i];
                float k = 0.5f + 0.5f * Mathf.Sin(t * 1.6f + glowPhase[i]);
                Color c = sr.color;
                c.a = glowAlpha[i] * (0.35f + 0.65f * k);
                sr.color = c;
                float s = 0.9f + 0.2f * k;
                sr.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private static Vector2 Rotate(Vector2 v, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c).normalized;
        }
    }
}
