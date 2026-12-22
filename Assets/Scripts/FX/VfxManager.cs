using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Створює тимчасові візуальні ефекти (спрайти, що анімуються кодом у VfxInstance).
    /// Спрайти ефектів задаються в інспекторі; якщо спрайта немає — ефект тихо пропускається.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        [SerializeField] private Sprite explosion;
        [SerializeField] private Sprite smoke;
        [SerializeField] private Sprite spark;
        [SerializeField] private Sprite slash;
        [SerializeField] private Sprite spawnCircle;
        [SerializeField] private Sprite healCircle;
        [SerializeField] private Sprite freezeCircle;
        [SerializeField] private Sprite iceBlock;
        [SerializeField] private Sprite meteor;
        [SerializeField] private Sprite softGlow;
        [SerializeField] private Sprite softShadow;        // тінь метеора на землі (така сама, як у юнітів)
        [SerializeField] private Sprite energyDrop;
        [SerializeField] private Sprite energySplash;
        [SerializeField] private Sprite crystalFlash;
        [SerializeField] private Material trailMaterial;   // простий матеріал для шлейфу снарядів

        [SerializeField] private Sprite particleDot;       // дрібні частинки (див. MicroParticles)
        [SerializeField] private Sprite particleShard;
        [SerializeField] private Sprite particleFlame;
        [SerializeField] private Sprite particlePlus;
        [SerializeField] private Sprite particleIce;
        [SerializeField] private Sprite scorch;            // випалений слід метеора
        [SerializeField] private Sprite scorchHot;         // розжарені тріщини на ньому

        private void Awake()
        {
            Instance = this;
            MicroParticles particles = gameObject.AddComponent<MicroParticles>();
            particles.Setup(softGlow, particleDot, particleShard, smoke);
            particles.SetupExtra(particleFlame, particlePlus, particleIce);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Безпечний виклик: нічого не робить, якщо VfxManager відсутній на сцені.</summary>
        public static void Spawn(VfxId id, Vector2 position, float size = 1f, Color? tint = null, float duration = -1f, Transform follow = null)
        {
            if (Instance != null) Instance.Play(id, position, size, tint, duration, follow);
        }

        /// <summary>Ефект, що летить із точки from у position (метеор із вежі того, хто кинув).</summary>
        public static void SpawnFrom(VfxId id, Vector2 from, Vector2 position, float size, float duration)
        {
            if (Instance == null) return;
            VfxInstance inst = Instance.Play(id, position, size, null, duration, null);
            if (inst != null) inst.SetOrigin(from, Instance.softShadow);
        }

        /// <summary>Випалений слід на землі; на воді його немає, біля берега він менший.</summary>
        public static void SpawnScorch(Vector2 position, float size)
        {
            if (Instance == null) return;
            ArenaLayout arena = ArenaLayout.Instance;
            if (arena != null)
            {
                if (arena.IsInRiverOffBridge(position))
                {
                    // Метеор упав у воду: замість сліду пара й бризки.
                    Color steam = new Color(0.85f, 0.97f, 1f);
                    MicroParticles.DustRing(position, size * 0.5f, 12, 0.6f, steam);
                    MicroParticles.Sparks(position, Vector2.up, steam, 14, 4f);
                    return;
                }
                float shore = Mathf.Abs(position.y - arena.RiverY) - arena.RiverHalfWidth;
                if (shore > 0f) size = Mathf.Min(size, shore * 2f + 0.7f);
            }
            Spawn(VfxId.Scorch, position, size);
            Spawn(VfxId.ScorchHot, position, size, new Color(1f, 0.5f, 0.14f));
        }

        /// <summary>Обвал будівлі на шматки (викликати до заміни її спрайта на руїни).</summary>
        public static void SpawnCollapse(SpriteRenderer body, float footY, bool blasts)
        {
            if (Instance != null) BuildingCollapse.Spawn(body, footY, Instance.transform, blasts);
        }

        /// <summary>Короткий спалах кристала (наприклад, при вилупленні Фенікса).</summary>
        public static void SpawnCrystalFlash(Vector2 position, float size = 1.6f, Color? tint = null, float duration = 0.35f)
        {
            if (Instance == null) return;
            Sprite spr = Instance.crystalFlash != null ? Instance.crystalFlash : Instance.softGlow;
            if (spr == null) return;
            GameObject go = new GameObject("Vfx_CrystalFlash");
            go.transform.SetParent(Instance.transform, true);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            VfxInstance inst = go.AddComponent<VfxInstance>();
            inst.Setup(VfxId.HitFlash, sr, size, tint ?? Color.white, duration, null);
        }

        /// <summary>Матеріал шлейфу снарядів; null, якщо VfxManager відсутній (тоді снаряди без шлейфу).</summary>
        public static Material TrailMaterial => Instance != null ? Instance.trailMaterial : null;

        /// <summary>Смерть юніта: сплющення копії тіла та краплі арканної енергії. Нічого не робить без VfxManager.</summary>
        public static void SpawnUnitDeath(SpriteRenderer body, float power01, float bodyHeight, Color energy)
        {
            if (Instance == null || body == null || body.sprite == null) return;
            GameObject go = new GameObject("Vfx_UnitDeath");
            go.transform.SetParent(Instance.transform, true);
            DeathBurst burst = go.AddComponent<DeathBurst>();
            burst.Setup(body, Instance.energyDrop, Instance.energySplash, power01, bodyHeight, energy);
        }

        /// <summary>Відтворює ефект: size — діаметр у світових одиницях, duration &lt; 0 — тривалість за замовчуванням.</summary>
        public VfxInstance Play(VfxId id, Vector2 position, float size = 1f, Color? tint = null, float duration = -1f, Transform follow = null)
        {
            Sprite sprite = GetSprite(id);
            if (sprite == null) return null;
            if (duration <= 0f) duration = DefaultDuration(id);

            GameObject go = new GameObject("Vfx_" + id);
            go.transform.SetParent(transform, true);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            VfxInstance inst = go.AddComponent<VfxInstance>();
            inst.Setup(id, sr, size, tint ?? Color.white, duration, follow);
            if (id == VfxId.Explosion) ExplosionParticles(position, size);
            return inst;
        }

        /// <summary>Вибух живіший за один спрайт: спалах світла, кільце пилу, уламки та жаринки.</summary>
        private static void ExplosionParticles(Vector2 position, float size)
        {
            Color fire = new Color(1f, 0.62f, 0.2f);
            int n = Mathf.Clamp(Mathf.RoundToInt(size * 5f), 6, 18);
            MicroParticles.Flash(position, size * 1.9f, new Color(1f, 0.85f, 0.55f), 0.18f);
            MicroParticles.DustRing(position, size * 0.45f, n, 0.35f);
            MicroParticles.Debris(position, n, Mathf.Clamp(size * 0.7f, 0.8f, 2.2f));
            MicroParticles.Sparks(position, Vector2.zero, fire, n, 2.6f + size);
            MicroParticles.Embers(position, size * 0.35f, fire, n);
        }

        private Sprite GetSprite(VfxId id)
        {
            switch (id)
            {
                case VfxId.Explosion: return explosion;
                case VfxId.Smoke: return smoke;
                case VfxId.Spark: return spark;
                case VfxId.Slash: return slash;
                case VfxId.SpawnCircle: return spawnCircle;
                case VfxId.HealCircle: return healCircle;
                case VfxId.FreezeCircle: return freezeCircle;
                case VfxId.IceBlock: return iceBlock;
                case VfxId.Meteor: return meteor;
                case VfxId.HitFlash: return softGlow;
                case VfxId.Scorch: return scorch;
                case VfxId.ScorchHot: return scorchHot;
                default: return null;
            }
        }

        /// <summary>Тривалість ефекту за замовчуванням, секунди.</summary>
        private static float DefaultDuration(VfxId id)
        {
            switch (id)
            {
                case VfxId.Explosion: return 0.55f;
                case VfxId.Smoke: return 0.9f;
                case VfxId.Spark: return 0.25f;
                case VfxId.Slash: return 0.22f;
                case VfxId.SpawnCircle: return 0.6f;
                case VfxId.HealCircle: return 3f;
                case VfxId.FreezeCircle: return 0.9f;
                case VfxId.IceBlock: return 3f;
                case VfxId.Meteor: return 0.6f;
                case VfxId.HitFlash: return 0.2f;
                case VfxId.Scorch: return 8f;
                case VfxId.ScorchHot: return 3.2f;
                default: return 0.5f;
            }
        }
    }
}
