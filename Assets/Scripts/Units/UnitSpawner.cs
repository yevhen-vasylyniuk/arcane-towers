using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Створює юнітів із карти: одного або групу по колу, з ефектом появи.</summary>
    public class UnitSpawner : MonoBehaviour
    {
        public static UnitSpawner Instance { get; private set; }

        [SerializeField] private Unit unitPrefab;

        private static readonly Color PlayerTint = new Color(0.45f, 0.75f, 1f, 1f);
        private static readonly Color EnemyTint = new Color(1f, 0.45f, 0.4f, 1f);

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Створює spawnCount юнітів навколо позиції (радіус 0.35 при count &gt; 1).</summary>
        public List<Unit> Spawn(CardData card, Vector2 position, Team team)
        {
            List<Unit> result = new List<Unit>();
            if (card == null || card.unit == null || unitPrefab == null) return result;

            int count = Mathf.Max(1, card.spawnCount);
            ArenaLayout arena = ArenaLayout.Instance;

            for (int i = 0; i < count; i++)
            {
                Vector2 p = position;
                if (count > 1)
                {
                    float angle = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / count);
                    p += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.35f;
                }
                if (arena != null && !card.unit.isFlying) p = arena.ClampToArena(p);

                Lane lane = arena != null ? arena.LaneOf(p) : (p.x < 0f ? Lane.Left : Lane.Right);
                Unit u = Instantiate(unitPrefab, new Vector3(p.x, p.y, 0f), Quaternion.identity);
                u.Init(card.unit, team, lane);
                result.Add(u);

                // Коло появи під кожним юнітом триває стільки ж, скільки поява.
                float deploy = GameManager.Instance != null && GameManager.Instance.Config != null ? GameManager.Instance.Config.unitDeployTime : 0f;
                if (deploy > 0f)
                {
                    float ring = Mathf.Max(1.0f, card.unit.bodyRadius * 4f);
                    VfxManager.Spawn(VfxId.SpawnCircle, p, ring, team == Team.Player ? PlayerTint : EnemyTint, deploy);
                }
            }

            AudioManager.Play(SfxId.Spawn);
            return result;
        }
    }
}
