using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Смерть юніта: від'єднана копія спрайта швидко сплющується й зникає (~0.18 с),
    /// а з місця смерті розлітаються краплі арканної енергії (5-9 шт.).
    /// Гра зверху, тому "гравітація" така: у краплі є позиція на землі (рухається назовні)
    /// і висота (малюється як зсув +Y по параболі). Крапля обертається за напрямком швидкості,
    /// на землі лишає маленький сплеск і зникає. Усе — звичайні SpriteRenderer, без ParticleSystem.
    /// </summary>
    public class DeathBurst : MonoBehaviour
    {
        private const float TotalLife = 0.8f;
        private const float BodyLife = 0.18f;
        private const float Gravity = 15f;
        private static readonly Color DropColorA = new Color(0.784f, 0.294f, 1f, 1f);   // #C84BFF
        private static readonly Color DropColorB = new Color(1f, 0.467f, 1f, 1f);       // #FF77FF

        private class Drop
        {
            public SpriteRenderer drop;
            public SpriteRenderer splash;
            public Vector2 ground;       // позиція на землі
            public Vector2 groundVel;    // швидкість по землі
            public float height;         // висота над землею (малюється як +Y)
            public float heightVel;
            public float size;           // діаметр краплі у світових одиницях
            public float landTime = -1f;
            public Color color;
        }

        private SpriteRenderer bodyCopy;
        private Vector2 bodyScale;
        private float bodyBottomY;
        private float bodyHalfHeight;
        private float bodyX;
        private Sprite splashSprite;
        private Drop[] drops;
        private float life;

        /// <summary>Створює ефект: копіює вигляд тіла юніта, power01 (0..1) задає кількість крапель.</summary>
        public void Setup(SpriteRenderer source, Sprite dropSprite, Sprite splash, float power01)
        {
            splashSprite = splash;

            // Копія тіла: піднімається/стискається відносно низу спрайта.
            Bounds b = source.bounds;
            bodyBottomY = b.min.y;
            bodyHalfHeight = b.extents.y;
            bodyX = b.center.x;
            bodyScale = new Vector2(source.transform.lossyScale.x, source.transform.lossyScale.y);
            GameObject bodyGo = new GameObject("BodyCopy");
            bodyGo.transform.SetParent(transform, true);
            bodyCopy = bodyGo.AddComponent<SpriteRenderer>();
            bodyCopy.sprite = source.sprite;
            bodyCopy.flipX = source.flipX;
            bodyCopy.color = source.color;
            bodyCopy.sortingOrder = source.sortingOrder;
            ApplyBody(0f);

            if (dropSprite == null) return;
            int count = Mathf.RoundToInt(Mathf.Lerp(5f, 9f, Mathf.Clamp01(power01)));
            drops = new Drop[count];
            Vector2 center = new Vector2(bodyX, bodyBottomY);
            for (int i = 0; i < count; i++)
            {
                Drop d = new Drop();
                // Кути розподіляємо рівномірно з невеликим розкидом, щоб краплі летіли на всі боки.
                float angle = (i + Random.value * 0.6f) * (Mathf.PI * 2f / count);
                float speed = Random.Range(0.8f, 1.7f);
                d.ground = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f) * 0.1f;
                d.groundVel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f) * speed;   // по y "сплющено": вид зверху під кутом
                d.height = bodyHalfHeight * Random.Range(0.5f, 1.2f);
                d.heightVel = Random.Range(2.2f, 3.2f);
                d.size = Random.Range(0.16f, 0.26f) * (0.8f + 0.4f * power01);
                d.color = Color.Lerp(DropColorA, DropColorB, Random.value);

                GameObject dg = new GameObject("Drop");
                dg.transform.SetParent(transform, true);
                d.drop = dg.AddComponent<SpriteRenderer>();
                d.drop.sprite = dropSprite;
                d.drop.color = d.color;
                float w = dropSprite.bounds.size.x;
                dg.transform.localScale = Vector3.one * (w > 0.0001f ? d.size / w : 1f);
                drops[i] = d;
            }
            UpdateDrops();
        }

        private void Update()
        {
            life += Time.deltaTime;
            if (life >= TotalLife)
            {
                Destroy(gameObject);
                return;
            }
            ApplyBody(life);
            UpdateDrops();
        }

        /// <summary>Сплющення й зникнення копії тіла за BodyLife секунд.</summary>
        private void ApplyBody(float t)
        {
            if (bodyCopy == null) return;
            if (t >= BodyLife)
            {
                bodyCopy.enabled = false;
                return;
            }
            float u = t / BodyLife;
            float sx = Mathf.Lerp(1f, 1.35f, u);
            float sy = Mathf.Lerp(1f, 0.2f, u * u);
            bodyCopy.transform.localScale = new Vector3(bodyScale.x * sx, bodyScale.y * sy, 1f);
            bodyCopy.transform.position = new Vector3(bodyX, bodyBottomY + bodyHalfHeight * sy, 0f);
            Color c = bodyCopy.color;
            c.a = 1f - u;
            bodyCopy.color = c;
        }

        /// <summary>Рух крапель: політ по параболі, приземлення, сплеск і згасання.</summary>
        private void UpdateDrops()
        {
            if (drops == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < drops.Length; i++)
            {
                Drop d = drops[i];
                if (d.landTime < 0f)
                {
                    d.ground += d.groundVel * dt;
                    d.height += d.heightVel * dt;
                    d.heightVel -= Gravity * dt;

                    if (d.height <= 0f && d.heightVel < 0f) Land(d);
                    else
                    {
                        // Екранна швидкість = рух по землі + рух по висоті; крапля дивиться носиком уздовж неї.
                        Vector2 v = d.groundVel + new Vector2(0f, d.heightVel);
                        float ang = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg - 90f;
                        d.drop.transform.position = new Vector3(d.ground.x, d.ground.y + d.height, 0f);
                        d.drop.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                        d.drop.sortingOrder = 6000 + Mathf.RoundToInt(-d.ground.y * 100f) + 1;
                    }
                }
                else if (d.splash != null)
                {
                    float u = Mathf.Clamp01((life - d.landTime) / Mathf.Max(0.05f, TotalLife - d.landTime));
                    float s = Mathf.Lerp(0.5f, 1.3f, 1f - (1f - u) * (1f - u));
                    float w = splashSprite.bounds.size.x;
                    float baseScale = (w > 0.0001f ? d.size * 2.2f / w : 1f) * s;
                    d.splash.transform.localScale = new Vector3(baseScale, baseScale, 1f);
                    // Спрайт сплеску — "корона" з центром угорі, тож піднімаємо його, щоб основа лежала на землі.
                    d.splash.transform.position = new Vector3(d.ground.x, d.ground.y + splashSprite.bounds.size.y * baseScale * 0.2f, 0f);
                    Color c = d.color;
                    c.a = 0.9f * (1f - u);
                    d.splash.color = c;
                }
            }
        }

        /// <summary>Крапля торкнулась землі: ховаємо її й показуємо сплеск .</summary>
        private void Land(Drop d)
        {
            d.landTime = life;
            d.drop.enabled = false;
            if (splashSprite == null) return;
            GameObject sg = new GameObject("Splash");
            sg.transform.SetParent(transform, true);
            sg.transform.position = new Vector3(d.ground.x, d.ground.y, 0f);
            d.splash = sg.AddComponent<SpriteRenderer>();
            d.splash.sprite = splashSprite;
            d.splash.color = d.color;
            d.splash.sortingOrder = 6000 + Mathf.RoundToInt(-d.ground.y * 100f) - 1;
        }
    }
}
