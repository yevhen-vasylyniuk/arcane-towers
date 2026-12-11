using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Створює юнітів із карти: одного або групу по колу, з ефектом появи.</summary>
    public class UnitSpawner : MonoBehaviour
    {
        public static UnitSpawner Instance { get; private set; }

        [SerializeField] private Unit unitPrefab;
        [SerializeField] private PhoenixEgg phoenixEggPrefab;
        [SerializeField] private PlacedBuilding placedBuildingPrefab;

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
            if (card == null || card.unit == null) return new List<Unit>();
            return SpawnUnits(card.unit, Mathf.Max(1, card.spawnCount), position, team);
        }

        /// <summary>Створює вказану кількість юнітів UnitData навколо позиції (використовується також у навчанні).</summary>
        public List<Unit> SpawnUnits(UnitData unitData, int count, Vector2 position, Team team)
        {
            List<Unit> result = new List<Unit>();
            if (unitData == null || unitPrefab == null || count <= 0) return result;

            ArenaLayout arena = ArenaLayout.Instance;

            for (int i = 0; i < count; i++)
            {
                Vector2 p = position;
                if (count > 1)
                {
                    float angle = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / count);
                    p += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.35f;
                }
                if (arena != null && !unitData.isFlying) p = arena.ClampToArena(p);

                Lane lane = arena != null ? arena.LaneOf(p) : (p.x < 0f ? Lane.Left : Lane.Right);
                Unit u = Instantiate(unitPrefab, new Vector3(p.x, p.y, 0f), Quaternion.identity);
                u.Init(unitData, team, lane);
                result.Add(u);

                // Коло появи під кожним юнітом триває стільки ж, скільки поява.
                float deploy = GameManager.Instance != null && GameManager.Instance.Config != null ? GameManager.Instance.Config.unitDeployTime : 0f;
                if (deploy > 0f)
                {
                    float ring = Mathf.Max(1.0f, unitData.bodyRadius * 4f);
                    VfxManager.Spawn(VfxId.SpawnCircle, p, ring, team == Team.Player ? PlayerTint : EnemyTint, deploy);
                }
            }

            AudioManager.Play(SfxId.Spawn);
            return result;
        }

        /// <summary>
        /// Ставить будівлю з карти (катапульта, сторожова вежа) у вже обчисленій позиції сітки.
        /// Поява триває стільки ж, скільки в юнітів (коло появи + наростання прозорості).
        /// </summary>
        public PlacedBuilding SpawnBuilding(CardData card, Vector2 position, Team team)
        {
            if (card == null || card.building == null || placedBuildingPrefab == null) return null;
            PlacedBuilding b = Instantiate(placedBuildingPrefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
            b.Init(card.building, team);

            float deploy = GameManager.Instance != null && GameManager.Instance.Config != null ? GameManager.Instance.Config.unitDeployTime : 0f;
            if (deploy > 0f)
            {
                float ring = card.building.footprintTiles * ArenaLayout.TileSize * 1.8f;
                VfxManager.Spawn(VfxId.SpawnCircle, position, ring, team == Team.Player ? PlayerTint : EnemyTint, deploy);
            }
            AudioManager.Play(SfxId.Spawn);
            return b;
        }

        /// <summary>Створює яйце Фенікса на землі в місці смерті (виштовхує з річки на найближчий берег).</summary>
        public PhoenixEgg SpawnPhoenixEgg(UnitData phoenixData, Vector2 position, Team team, Lane lane)
        {
            if (phoenixEggPrefab == null || phoenixData == null) return null;
            Vector2 p = ClampEggToLand(position);
            PhoenixEgg egg = Instantiate(phoenixEggPrefab, new Vector3(p.x, p.y, 0f), Quaternion.identity);
            egg.Init(phoenixData, team, lane);
            return egg;
        }

        /// <summary>Вилуплює відродженого Фенікса з повним здоров'ям і коротким ефектом спалаху.</summary>
        public Unit SpawnReborn(UnitData phoenixData, Vector2 position, Team team, Lane lane)
        {
            if (unitPrefab == null || phoenixData == null) return null;
            Unit u = Instantiate(unitPrefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
            u.Init(phoenixData, team, lane);
            u.MarkReborn(0.35f);

            Color tint = team == Team.Player ? PlayerTint : EnemyTint;
            VfxManager.Spawn(VfxId.SpawnCircle, position, Mathf.Max(1.2f, phoenixData.bodyRadius * 4.5f), tint, 0.45f);
            VfxManager.SpawnCrystalFlash(position + new Vector2(0f, 0.7f), 1.9f, tint, 0.35f);
            AudioManager.Play(SfxId.Spawn);
            return u;
        }

        /// <summary>Тримає яйце в межах арени й поза смугою річки (якщо Фенікс загинув над водою), щоб його дістали бійці.</summary>
        private static Vector2 ClampEggToLand(Vector2 pos)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            if (arena == null) return pos;
            Vector2 p = arena.ClampToArena(pos);
            float riverY = arena.RiverY;
            float band = arena.RiverHalfWidth + 0.35f;
            bool onBridge = Mathf.Abs(Mathf.Abs(p.x) - 3f) <= 0.6f;
            if (!onBridge && Mathf.Abs(p.y - riverY) < band)
                p.y = p.y >= riverY ? riverY + band : riverY - band;
            return arena.ClampToArena(p);
        }
    }
}
