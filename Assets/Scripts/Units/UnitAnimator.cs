using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Лише візуал юніта. Процедурна анімація (поява, ходьба, атака, удар, зависання літунів)
    /// працює на visualRoot і виглядає живою навіть без покадрових спрайтів.
    /// Якщо кадри задано (≥ 2), додатково програється покадрова анімація (будь-якої кількості кадрів).
    /// Тінь (shadow) і смужка HP — сусіди visualRoot, а не діти, тому не тремтять разом із тілом.
    /// </summary>
    public class UnitAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer shadow;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform healthBar;   // світовий канвас зі смужкою HP (ставиться над головою)

        private const float FlyHeight = 0.7f;
        private const float StrideFactor = 0.6f;     // довжина кроку (за один цикл ходьби) у частках висоти спрайта
        private const float DetailedStride = 0.9f;   // те саме для докладної анімації (крок у кадрах ширший)
        private const float ModelStride = 0.27f;     // те саме для кадрів із 3D-моделі (видима довжина кроку)
        private const float ModelHeight = 0.84f;     // яку частину висоти кадру займає 3D-модель (для смужки HP)
        private const float TurnMargin = 8f;         // запас у градусах, щоб юніт не смикався між двома сусідніми боками
        private const int DetailedFrames = 8;        // від стількох кадрів ходьби рух цілком намальовано
        private const float IdleSweep = 1.6f;        // за скільки секунд кадри спокою проходять в один бік
        private const float FlapHz = 1.5f;           // помахів крил за секунду
        private const float MinCycleHz = 0.55f;       // межі швидкості циклу ходьби, циклів/с
        private const float MaxCycleHz = 2.4f;
        private const float StartScale = 0.6f;       // з якого масштабу юніт "виростає" під час появи

        private static readonly Color FrozenTint = new Color(0.65f, 0.85f, 1f, 1f);

        private Unit unit;
        private UnitData data;
        private HitFlash hitFlash;
        private Sprite idleSprite;
        private Sprite[] walkFrames;
        private Sprite[] attackFrames;
        // вигляд зі спини (коли юніт рухається або б'є «вгору» по екрану)
        private Sprite idleBackSprite;
        private Sprite[] walkBackFrames;
        private Sprite[] attackBackFrames;
        private Sprite[] idleFrames;
        private Sprite[] idleBackFrames;
        private UnitView[] views;         // п'ять боків із 3D-моделі (порожньо — лише вид спереду і ззаду)
        private int viewIndex = -1;       // який бік показано: 0 — обличчям до гравця, 4 — спиною
        private float idleTime;           // скільки юніт уже стоїть (0 — перший кадр спокою, продовження атаки)
        private bool detailed;            // кадрів багато: процедурні підстрибування лише ледь допомагають
        private float proc = 1f;          // сила процедурної пози (1 — без кадрів, менше — з докладними кадрами)
        private bool alwaysFlap;          // літун із докладними кадрами махає крилами й тоді, коли висить на місці
        private bool landed;              // пил від приземлення після появи вже показано
        private bool facingAway;          // true — юніт повернутий спиною до гравця

        private float baseScale = 1f;
        private float halfHeight = 0.6f;
        private float shadowBaseX = 1f;
        private float shadowBaseY = 0.5f;
        private float phaseOffset;

        private bool moving;
        private bool frozen;
        private float animTime;
        private float walkBlend;
        private float walkCycle;          // накопичена кількість циклів ходьби (дробова частина — фаза)
        private float cycleHz = 1f;       // скільки циклів ходьби за секунду (залежить від швидкості юніта)
        private float lean;               // згладжений нахил уперед

        private float attackTimer = -1f;
        private float attackWindUp = 0.3f;     // час до удару (збігається з UnitCombat: 0.35 * interval)
        private float attackRecover = 0.2f;    // час після удару
        private Vector2 attackDir = Vector2.up;

        /// <summary>Спрайт тіла (потрібен ефекту смерті, щоб скопіювати вигляд).</summary>
        public SpriteRenderer Body => body;

        /// <summary>Налаштовує спрайт команди, масштаб до visualHeight, тінь, швидкість кроку.</summary>
        public void Init(Unit owner)
        {
            unit = owner;
            data = owner.Data;
            if (body == null) return;
            if (visualRoot == null) visualRoot = body.transform;

            phaseOffset = Random.value * 6.28f;
            idleSprite = data.GetSprite(owner.Team);
            walkFrames = data.GetWalkFrames(owner.Team);
            attackFrames = data.GetAttackFrames(owner.Team);
            if (idleSprite != null) body.sprite = idleSprite;
            else idleSprite = body.sprite;

            // Вигляд зі спини: якщо якогось набору немає, використовується звичайний.
            idleBackSprite = data.GetBackSprite(owner.Team);
            if (idleBackSprite == null) idleBackSprite = idleSprite;
            walkBackFrames = data.GetWalkBackFrames(owner.Team);
            if (walkBackFrames == null || walkBackFrames.Length < 2) walkBackFrames = walkFrames;
            attackBackFrames = data.GetAttackBackFrames(owner.Team);
            if (attackBackFrames == null || attackBackFrames.Length < 2) attackBackFrames = attackFrames;
            idleFrames = data.GetIdleFrames(owner.Team, false);
            idleBackFrames = data.GetIdleFrames(owner.Team, true);
            if (idleBackFrames == null || idleBackFrames.Length < 2) idleBackFrames = idleFrames;
            // Гравець бачить свої юніти знизу: на старті вони йдуть угору, спиною до нього.
            facingAway = owner.Team == Team.Player;
            views = data.GetViews(owner.Team);
            if (HasViews) ShowView(facingAway ? views.Length - 1 : 0);

            hitFlash = gameObject.GetComponent<HitFlash>();
            if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();
            hitFlash.Init(body);

            // Масштаб так, щоб спрайт мав висоту visualHeight (pivot — центр спрайту).
            float h = idleSprite != null ? idleSprite.bounds.size.y : 0f;
            baseScale = h > 0.0001f ? data.visualHeight / h : 1f;
            halfHeight = data.visualHeight * 0.5f;

            if (shadow != null)
            {
                if (shadow.sprite != null && shadow.sprite.bounds.size.x > 0.0001f)
                {
                    shadowBaseX = data.bodyRadius * 2.6f / shadow.sprite.bounds.size.x;
                    shadowBaseY = shadowBaseX * 0.55f;
                    shadow.color = new Color(0f, 0f, 0f, data.isFlying ? 0.25f : 0.38f);
                }
                else shadow.enabled = false;
                shadow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            }

            // Смужка здоров'я — трохи над головою (для літунів ще й над висотою зависання).
            if (healthBar != null)
                healthBar.localPosition = new Vector3(0f, data.visualHeight * (HasViews ? ModelHeight : 1f) + (data.isFlying ? FlyHeight : 0f) + 0.2f, 0f);

            // Час удару такий самий, як у UnitCombat (0.35 інтервалу): саме тоді покажеться кадр удару.
            attackWindUp = Mathf.Max(0.1f, data.attackInterval * 0.35f);
            detailed = walkFrames != null && walkFrames.Length >= DetailedFrames;
            proc = detailed ? 0.22f : 1f;
            attackRecover = detailed ? Mathf.Clamp(data.attackInterval * 0.5f, 0.2f, 0.6f)
                                     : Mathf.Clamp(data.attackInterval * 0.4f, 0.15f, 0.4f);

            // Швидкість ходьби: один цикл кроків = StrideFactor * висота юніта, тоді ноги не "ковзають" по землі.
            float stride = Mathf.Max(0.2f, data.visualHeight * (detailed ? DetailedStride : StrideFactor));
            if (HasViews) stride = data.visualHeight * ModelStride;
            cycleHz = Mathf.Clamp(data.moveSpeed / stride, MinCycleHz, MaxCycleHz);
            alwaysFlap = data.isFlying && detailed;
            if (alwaysFlap) cycleHz = FlapHz;

            ApplyPose();
        }

        /// <summary>Чи рухається юніт (вмикає анімацію ходьби).</summary>
        public void SetMoving(bool isMoving)
        {
            moving = isMoving;
        }

        /// <summary>Запускає атаку: підготовка, удар (випад або віддача) і повернення.</summary>
        public void PlayAttack(Vector2 direction)
        {
            attackDir = direction;
            attackTimer = 0f;
        }

        /// <summary>Білий спалах і невеликий удар масштабом при отриманні шкоди.</summary>
        public void PlayHit()
        {
            if (hitFlash != null) hitFlash.Trigger();
        }

        /// <summary>Заморозка: блакитний відтінок і зупинка анімації.</summary>
        public void SetFrozen(bool isFrozen)
        {
            frozen = isFrozen;
            if (frozen) attackTimer = -1f;
        }

        /// <summary>Повертає спрайт за напрямком руху (спрайти дивляться праворуч).</summary>
        public void FaceX(float dx)
        {
            if (body != null && Mathf.Abs(dx) > 0.02f) body.flipX = dx < 0f;
        }

        /// <summary>
        /// Поворот за напрямком руху чи удару: вліво/вправо — віддзеркалення,
        /// вгору — вигляд зі спини, вниз — спереду. Біля горизонталі зберігається попередній вигляд,
        /// щоб юніт не «мерехтів», ідучи майже вбік.
        /// </summary>
        public void Face(Vector2 dir)
        {
            float len = dir.magnitude;
            if (len < 0.0001f) return;
            if (HasViews)
            {
                TurnTo(dir);
                return;
            }
            FaceX(dir.x);
            float up = dir.y / len;
            if (up > 0.3f) facingAway = true;
            else if (up < -0.3f) facingAway = false;
        }

        private bool HasViews => views != null && views.Length > 1;

        /// <summary>
        /// Вибирає найближчий із боків 3D-моделі: 0° — униз по екрану (до гравця), 90° — убік, 180° — угору.
        /// Ліві боки — це віддзеркалені праві. Бік міняється лише тоді, коли напрямок впевнено перейшов межу.
        /// </summary>
        private void TurnTo(Vector2 dir)
        {
            float step = 180f / (views.Length - 1);
            float angle = Vector2.Angle(Vector2.down, dir);
            if (Mathf.Abs(angle - viewIndex * step) > step * 0.5f + TurnMargin) ShowView(Mathf.RoundToInt(angle / step));
            // Спереду і ззаду модель симетрична: там віддзеркалення не потрібне.
            if (viewIndex == 0 || viewIndex == views.Length - 1) body.flipX = false;
            else FaceX(dir.x);
        }

        /// <summary>Бере кадри потрібного боку; фаза кроку при цьому не збивається.</summary>
        private void ShowView(int index)
        {
            viewIndex = index;
            facingAway = false;            // спина вже є серед боків, окремий набір не потрібен
            walkFrames = views[index].walk;
            attackFrames = views[index].attack;
            idleFrames = views[index].idle;
        }

        /// <summary>Виставляє порядок малювання за "земним" значенням; літуни отримують +3000, тінь лишається на землі.</summary>
        public void SetSortingOrder(int groundOrder)
        {
            if (body == null) return;
            body.sortingOrder = groundOrder + (data != null && data.isFlying ? 3000 : 0);
            if (shadow != null) shadow.sortingOrder = groundOrder - 1;
        }

        private void Update()
        {
            if (body == null || data == null) return;
            float dt = Time.deltaTime;
            animTime += dt;

            bool animate = !frozen;
            walkBlend = Mathf.MoveTowards(walkBlend, (moving && animate) ? 1f : 0f, dt * 8f);
            if (animate)
            {
                float before = walkCycle;
                walkCycle += dt * cycleHz * (alwaysFlap ? Mathf.Lerp(0.8f, 1f, walkBlend) : walkBlend);
                // Двічі за цикл нога стає на землю: здіймаємо трохи пилу.
                if (!data.isFlying && walkBlend > 0.5f && (int)(before * 2f) != (int)(walkCycle * 2f)) StepDust();
            }
            if (!landed && unit != null && unit.DeployProgress >= 1f)
            {
                landed = true;
                if (!data.isFlying) MicroParticles.DustRing(transform.position, data.visualHeight * 0.35f, 8, 0.4f);
            }
            if (attackTimer >= 0f)
            {
                attackTimer += dt;
                if (attackTimer > attackWindUp + attackRecover) attackTimer = -1f;
            }

            ApplyPose();
            ApplySprite();
        }

        /// <summary>Пил з-під ноги; важкий юніт здіймає більше, ще й камінці летять.</summary>
        private void StepDust()
        {
            bool heavy = data.visualHeight > 2f;
            Vector2 feet = transform.position;
            MicroParticles.Dust(feet, data.visualHeight * (heavy ? 0.3f : 0.22f), heavy ? 3 : 1, Vector2.zero, heavy ? 0.34f : 0.24f);
            if (heavy) MicroParticles.Debris(feet, 2, 0.6f);
        }

        /// <summary>Обчислює позу visualRoot: зсув, нахил і розтягнення/стиснення. Усе рахується з нуля щокадру (без накопичення).</summary>
        private void ApplyPose()
        {
            float sx = 1f, sy = 1f, offX = 0f, offY = 0f, tilt = 0f;
            float facing = body.flipX ? -1f : 1f;
            if (HasViews) facing = 0f;     // нахил тіла вже є в самій моделі
            float h = data.visualHeight;
            float dt = Time.deltaTime;

            // Дихання в спокої.
            if (!frozen)
            {
                float breathe = Mathf.Sin(animTime * 2.2f + phaseOffset);
                float idle = 1f - walkBlend;
                sy += 0.025f * breathe * idle;
                sx -= 0.015f * breathe * idle;
            }

            // Нахил уперед під час руху (плавно, щоб не смикався при зміні напрямку).
            float leanTarget = walkBlend * (data.isFlying ? 9f : 5f) * (detailed ? 0.3f : 1f);
            lean = Mathf.Lerp(lean, leanTarget, Mathf.Clamp01(dt * 10f));
            tilt -= facing * lean;

            // Ходьба: підстрибування на кожен крок (двічі за цикл), легке розгойдування й стискання.
            if (walkBlend > 0f && !data.isFlying)
            {
                float s = Mathf.Sin(walkCycle * Mathf.PI * 2f);
                float bob = Mathf.Abs(s);
                float k = walkBlend * proc;
                offY += bob * 0.07f * h * k;
                tilt += s * 3.5f * k;
                sy += (bob - 0.5f) * 0.08f * k;
                sx -= (bob - 0.5f) * 0.08f * k;
            }

            // Літуни: повільне погойдування + швидкі помахи крил (вертикально й легким пульсом висоти).
            float hover = 0f;
            if (data.isFlying)
            {
                float flap = Mathf.Sin(animTime * 9f + phaseOffset);
                float k = alwaysFlap ? 0f : 1f;            // помах уже намальовано в кадрах
                hover = FlyHeight + Mathf.Sin(animTime * 2.5f + phaseOffset) * 0.07f + flap * 0.04f * k;
                sy += flap * 0.03f * k;
                sx -= flap * 0.02f * k;
            }

            // Атака: ближній бій — замах назад і випад до цілі; дальній — відхід назад (віддача) у момент пострілу.
            if (attackTimer >= 0f)
            {
                float f = AttackCurve(attackTimer);
                float punch = Mathf.Max(0f, f);
                Vector2 dir = attackDir;
                if (data.isRanged)
                {
                    offX -= dir.x * f * 0.13f;
                    offY -= dir.y * f * 0.13f;
                    tilt += facing * punch * 4f;       // відхиляється назад
                }
                else
                {
                    float lunge = detailed ? 0.16f : 0.3f;
                    offX += dir.x * f * lunge;
                    offY += dir.y * f * lunge;
                }
                sx += 0.06f * punch * proc;
                sy += 0.06f * punch * proc;
            }

            // Влучання по юніту: короткий стиск (Punch01 спадає до нуля й не накопичується).
            float hit = hitFlash != null ? hitFlash.Punch01 : 0f;
            sx += 0.1f * hit;
            sy -= 0.1f * hit;

            // Поява: з масштабу 0.6 до 1 із невеликим перельотом, піднімається з-під землі та проявляється.
            float deploy = unit != null ? unit.DeployProgress : 1f;
            float pop = 1f;
            float alpha = 1f;
            if (deploy < 1f)
            {
                float e = EaseOutBack(deploy);
                pop = Mathf.LerpUnclamped(StartScale, 1f, e);
                offY -= 0.2f * h * (1f - Mathf.Min(1f, e));
                alpha = Mathf.Clamp01(deploy / 0.6f);
            }

            Color tint = frozen ? FrozenTint : Color.white;
            tint.a = alpha;
            body.color = tint;

            float scaleY = baseScale * sy * pop;
            visualRoot.localScale = new Vector3(baseScale * sx * pop, scaleY, 1f);
            // Центр піднятий так, щоб "ноги" лишалися на позиції юніта при будь-якому стисканні.
            visualRoot.localPosition = new Vector3(offX, halfHeight * sy * pop + offY + hover, 0f);
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);

            if (shadow != null && shadow.enabled)
            {
                float shrink = data.isFlying ? 0.75f : 1f;   // тінь літуна не залежить від помахів крил
                shadow.transform.localScale = new Vector3(shadowBaseX * shrink * pop, shadowBaseY * shrink * pop, 1f);
                Color sc = shadow.color;
                sc.a = (data.isFlying ? 0.25f : 0.38f) * alpha;
                shadow.color = sc;
            }
        }

        /// <summary>Номер кадру удару: 3 із 6 кадрів, інакше середній.</summary>
        private static int ImpactFrame(int count)
        {
            return count == 6 ? 3 : count / 2;
        }

        /// <summary>
        /// Вибір кадру покадрової анімації (якщо кадри є). Кадри до удару ділять час замаху порівну,
        /// кадр удару вмикається рівно в момент шкоди (attackWindUp), решта — під час відновлення.
        /// </summary>
        private void ApplySprite()
        {
            if (frozen) return;
            Sprite[] attackFrames = facingAway ? attackBackFrames : this.attackFrames;
            Sprite[] walkFrames = facingAway ? walkBackFrames : this.walkFrames;
            Sprite[] idleFrames = facingAway ? idleBackFrames : this.idleFrames;
            Sprite idleSprite = facingAway ? idleBackSprite : this.idleSprite;
            bool resting = attackTimer < 0f && walkBlend <= 0.5f;
            idleTime = resting ? idleTime + Time.deltaTime : 0f;
            if (attackTimer >= 0f && attackFrames != null && attackFrames.Length >= 2)
            {
                int n = attackFrames.Length;
                int impact = ImpactFrame(n);
                int i;
                if (attackTimer < attackWindUp)
                    i = Mathf.Min(impact - 1, (int)(attackTimer / attackWindUp * impact));
                else
                    i = Mathf.Min(n - 1, impact + (int)((attackTimer - attackWindUp) / attackRecover * (n - impact)));
                body.sprite = attackFrames[i];
            }
            else if ((walkBlend > 0.5f || alwaysFlap) && walkFrames != null && walkFrames.Length >= 2)
            {
                int n = walkFrames.Length;
                body.sprite = walkFrames[(int)(walkCycle * n) % n];
            }
            else if (idleFrames != null && idleFrames.Length >= 2)
            {
                // Туди й назад, з уповільненням на краях: рух не має стику.
                float p = 0.5f - 0.5f * Mathf.Cos(idleTime / IdleSweep * Mathf.PI);
                body.sprite = idleFrames[Mathf.Min(idleFrames.Length - 1, (int)(p * idleFrames.Length))];
            }
            else if (idleSprite != null)
            {
                body.sprite = idleSprite;
            }
        }

        /// <summary>
        /// Крива атаки: від 0 до -0.25 (замах), різко до 1 у момент удару (кінець wind-up), потім назад до 0.
        /// </summary>
        private float AttackCurve(float t)
        {
            if (t < attackWindUp)
            {
                float u = t / attackWindUp;
                if (u < 0.5f) return -0.25f * (u / 0.5f);
                float v = (u - 0.5f) / 0.5f;
                return Mathf.Lerp(-0.25f, 1f, v * v);
            }
            float r = Mathf.Clamp01((t - attackWindUp) / attackRecover);
            return 1f - r * (2f - r); // ease-out повернення
        }

        private static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
