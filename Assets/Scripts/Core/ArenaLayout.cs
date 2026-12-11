using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Геометрія арени: річка з двома мостами, шляхи лініями, вежі, обмеження зон розгортання
    /// та кермування наземних юнітів через мости.
    /// </summary>
    public class ArenaLayout : MonoBehaviour
    {
        public static ArenaLayout Instance { get; private set; }

        [SerializeField] private float riverY = 0.9f;
        [SerializeField] private float riverHalfWidth = 0.45f;
        [SerializeField] private float bridgeHalfWidth = 0.6f;
        [SerializeField] private Vector2 arenaMin = new Vector2(-5.2f, -6.5f);
        [SerializeField] private Vector2 arenaMax = new Vector2(5.2f, 8.5f);
        [SerializeField] private Transform[] leftLaneWaypoints;
        [SerializeField] private Transform[] rightLaneWaypoints;
        [SerializeField] private Tower playerFortress;
        [SerializeField] private Tower playerLeftTower;
        [SerializeField] private Tower playerRightTower;
        [SerializeField] private Tower enemyFortress;
        [SerializeField] private Tower enemyLeftTower;
        [SerializeField] private Tower enemyRightTower;

        /// <summary>Розмір клітинки сітки розміщення, світові одиниці.</summary>
        public const float TileSize = 0.5f;

        public float RiverY => riverY;
        public float RiverHalfWidth => riverHalfWidth;
        public Vector2 ArenaMin => arenaMin;
        public Vector2 ArenaMax => arenaMax;

        // Кешовані шляхи: [лінія][0 = від гравця до ворога, 1 = зворотний]
        private Vector2[][] paths;
        private float[] bridgeX = { -3f, 3f };
        private Tower[] playerBuildings;
        private Tower[] enemyBuildings;

        private const float ExitMargin = 0.15f;
        private const float RiverEdgeTolerance = 0.15f;   // наскільки основа будівлі може заходити на берег біля води

        private float RiverBottom => riverY - riverHalfWidth;
        private float RiverTop => riverY + riverHalfWidth;

        private void Awake()
        {
            Instance = this;
            BuildCaches();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Будує кеш шляхів, координат мостів та списків будівель.</summary>
        private void BuildCaches()
        {
            paths = new Vector2[4][];
            paths[0] = ToPath(leftLaneWaypoints, false);
            paths[1] = ToPath(leftLaneWaypoints, true);
            paths[2] = ToPath(rightLaneWaypoints, false);
            paths[3] = ToPath(rightLaneWaypoints, true);
            bridgeX[0] = BridgeXFrom(leftLaneWaypoints, -3f);
            bridgeX[1] = BridgeXFrom(rightLaneWaypoints, 3f);
            playerBuildings = new[] { playerFortress, playerLeftTower, playerRightTower };
            enemyBuildings = new[] { enemyFortress, enemyLeftTower, enemyRightTower };
        }

        /// <summary>Перетворює точки Transform на масив позицій (опційно в зворотному порядку).</summary>
        private static Vector2[] ToPath(Transform[] points, bool reversed)
        {
            if (points == null) return new Vector2[0];
            Vector2[] result = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                int src = reversed ? points.Length - 1 - i : i;
                result[i] = points[src] != null ? (Vector2)points[src].position : Vector2.zero;
            }
            return result;
        }

        /// <summary>X мосту береться з третьої точки лінії (південний край мосту).</summary>
        private static float BridgeXFrom(Transform[] points, float fallback)
        {
            if (points == null || points.Length < 3 || points[2] == null) return fallback;
            return points[2].position.x;
        }

        /// <summary>Фортеця вказаної команди.</summary>
        public Tower GetFortress(Team team)
        {
            return team == Team.Player ? playerFortress : enemyFortress;
        }

        /// <summary>Вежа вказаної команди на лінії.</summary>
        public Tower GetLaneTower(Team team, Lane lane)
        {
            if (team == Team.Player) return lane == Lane.Left ? playerLeftTower : playerRightTower;
            return lane == Lane.Left ? enemyLeftTower : enemyRightTower;
        }

        /// <summary>Усі будівлі команди: фортеця, ліва, права вежі.</summary>
        public Tower[] GetBuildings(Team team)
        {
            if (playerBuildings == null) BuildCaches();
            return team == Team.Player ? playerBuildings : enemyBuildings;
        }

        /// <summary>Шлях лінією у напрямку руху команди (масив не слід змінювати).</summary>
        public Vector2[] GetLanePath(Lane lane, Team mover)
        {
            if (paths == null) BuildCaches();
            int index = (lane == Lane.Left ? 0 : 2) + (mover == Team.Player ? 0 : 1);
            return paths[index];
        }

        /// <summary>Лінія за позицією: x &lt; 0 — ліва.</summary>
        public Lane LaneOf(Vector2 pos)
        {
            return pos.x < 0f ? Lane.Left : Lane.Right;
        }

        /// <summary>Чи точка на половині арени вказаної команди.</summary>
        public bool IsOnOwnHalf(Vector2 p, Team t)
        {
            return t == Team.Player ? p.y < riverY : p.y > riverY;
        }

        /// <summary>Обмежує точку зоною розгортання команди: своя половина, відступ від річки, поле арени.</summary>
        public Vector2 ClampToDeployZone(Vector2 p, Team t)
        {
            float minY, maxY;
            if (t == Team.Player)
            {
                minY = arenaMin.y + 0.3f;
                maxY = RiverBottom - 0.4f;
            }
            else
            {
                minY = RiverTop + 0.4f;
                maxY = arenaMax.y - 0.3f;
            }
            p.x = Mathf.Clamp(p.x, arenaMin.x + 0.3f, arenaMax.x - 0.3f);
            p.y = Mathf.Clamp(p.y, minY, maxY);
            return p;
        }

        /// <summary>
        /// Прив'язує точку до сітки розміщення. Непарний розмір основи (1 клітинка) — до центра клітинки,
        /// парний (2x2) — до кута клітинок. Початок сітки — світова точка (0, 0).
        /// </summary>
        public Vector2 SnapToGrid(Vector2 p, int footprintTiles)
        {
            if (footprintTiles % 2 == 0)
            {
                p.x = Mathf.Round(p.x / TileSize) * TileSize;
                p.y = Mathf.Round(p.y / TileSize) * TileSize;
            }
            else
            {
                p.x = (Mathf.Floor(p.x / TileSize) + 0.5f) * TileSize;
                p.y = (Mathf.Floor(p.y / TileSize) + 0.5f) * TileSize;
            }
            return p;
        }

        /// <summary>
        /// Обмежує зоною розгортання, прив'язує до сітки й ще раз обмежує: якщо прив'язка винесла точку за зону,
        /// вона зсувається на клітинку всередину (тому позиція лишається на сітці).
        /// </summary>
        public Vector2 SnapToDeployGrid(Vector2 p, int footprintTiles, Team team)
        {
            Vector2 snapped = SnapToGrid(ClampToDeployZone(p, team), footprintTiles);
            Vector2 clamped = ClampToDeployZone(snapped, team);
            if (clamped.x > snapped.x + 0.001f) snapped.x += TileSize;
            else if (clamped.x < snapped.x - 0.001f) snapped.x -= TileSize;
            if (clamped.y > snapped.y + 0.001f) snapped.y += TileSize;
            else if (clamped.y < snapped.y - 0.001f) snapped.y -= TileSize;
            return ClampToDeployZone(snapped, team);
        }

        /// <summary>
        /// Чи можна поставити будівлю з основою радіуса radius у точці snappedPos:
        /// вона не перекриває жодну іншу будівлю (за радіусами) і не заходить на річку/міст.
        /// </summary>
        public bool CanPlaceBuilding(Vector2 snappedPos, float radius, Team team)
        {
            // Річка: край основи не далі ніж RiverEdgeTolerance від смуги води (берег).
            if (team == Team.Player)
            {
                if (snappedPos.y + radius > RiverBottom + RiverEdgeTolerance) return false;
            }
            else if (snappedPos.y - radius < RiverTop - RiverEdgeTolerance) return false;

            // Інші будівлі: вежі, фортеці та вже збудовані картки.
            var list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health h = list[i];
                if (h == null || h.IsDead || h.Kind != TargetKind.Building) continue;
                if (Vector2.Distance(snappedPos, h.Position) < radius + h.Radius) return false;
            }
            return true;
        }

        /// <summary>Обмежує точку межами арени.</summary>
        public Vector2 ClampToArena(Vector2 p)
        {
            p.x = Mathf.Clamp(p.x, arenaMin.x, arenaMax.x);
            p.y = Mathf.Clamp(p.y, arenaMin.y, arenaMax.y);
            return p;
        }

        /// <summary>Знак сторони відносно річки: -1 південь, +1 північ, 0 — у смузі річки.</summary>
        private int SideOf(float y)
        {
            if (y < RiverBottom) return -1;
            if (y > RiverTop) return 1;
            return 0;
        }

        /// <summary>Номер найближчого до x мосту (0 — лівий, 1 — правий).</summary>
        private int NearestBridge(float x)
        {
            return Mathf.Abs(x - bridgeX[0]) <= Mathf.Abs(x - bridgeX[1]) ? 0 : 1;
        }

        /// <summary>Чи точка у смузі річки поза мостом (там наземним юнітам бути не можна).</summary>
        public bool IsInRiverOffBridge(Vector2 p)
        {
            if (SideOf(p.y) != 0) return false;
            return Mathf.Abs(p.x - bridgeX[0]) > bridgeHalfWidth && Mathf.Abs(p.x - bridgeX[1]) > bridgeHalfWidth;
        }

        /// <summary>
        /// Повертає точку, що не лежить у воді: якщо вона трохи збоку від мосту — присуває до краю мосту,
        /// інакше виштовхує на найближчий берег.
        /// </summary>
        public Vector2 PushOutOfRiver(Vector2 p)
        {
            if (!IsInRiverOffBridge(p)) return p;
            int b = NearestBridge(p.x);
            float dx = p.x - bridgeX[b];
            if (Mathf.Abs(dx) <= bridgeHalfWidth + 0.35f)
            {
                p.x = bridgeX[b] + Mathf.Sign(dx) * bridgeHalfWidth * 0.95f;
                return p;
            }
            p.y = (p.y - RiverBottom) < (RiverTop - p.y) ? RiverBottom - 0.02f : RiverTop + 0.02f;
            return p;
        }

        /// <summary>
        /// Куди йти наземному/літаючому юніту, щоб дістатися dest.
        /// Літаючі — прямо. Наземні — прямо, якщо обидві точки по один бік річки; інакше через найближчий міст.
        /// </summary>
        public Vector2 Steer(Vector2 pos, Vector2 dest, bool flying)
        {
            if (flying) return dest;

            int posSide = SideOf(pos.y);
            int destSide = SideOf(dest.y);

            // Ціль у смузі річки: зводимо її до берега з боку юніта, щоб не заходити у воду.
            if (destSide == 0 && posSide != 0)
            {
                dest.y = posSide < 0 ? RiverBottom - 0.05f : RiverTop + 0.05f;
                destSide = posSide;
            }

            // 1) Обидва по один бік і юніт не в річці: йдемо прямо.
            if (posSide != 0 && posSide == destSide) return dest;

            // 2) Юніт у смузі річки.
            if (posSide == 0)
            {
                int b = NearestBridge(pos.x);
                bool onBridge = Mathf.Abs(pos.x - bridgeX[b]) <= bridgeHalfWidth;
                if (!onBridge) return PushOutOfRiver(pos); // опинився у воді — на берег
                // На мосту: на вихід з боку цілі (якщо ціль теж у воді — за напрямком руху).
                int exitSide = destSide != 0 ? destSide : (dest.y >= pos.y ? 1 : -1);
                return new Vector2(bridgeX[b], exitSide > 0 ? RiverTop + ExitMargin : RiverBottom - ExitMargin);
            }

            // 3) Береги різні: через найближчий міст.
            int bridge = NearestBridge(pos.x);
            float bx = bridgeX[bridge];
            float farExitY = posSide < 0 ? RiverTop + ExitMargin : RiverBottom - ExitMargin;
            float nearEntryY = posSide < 0 ? RiverBottom - 0.1f : RiverTop + 0.1f;

            if (Mathf.Abs(pos.x - bx) <= bridgeHalfWidth - 0.15f)
                return new Vector2(bx, farExitY);      // вже навпроти мосту: на той берег
            return new Vector2(bx, nearEntryY);        // спершу до входу на міст
        }

#if UNITY_EDITOR
        /// <summary>Малює у редакторі смугу річки та шляхи ліній.</summary>
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.5f, 1f, 0.4f);
            Gizmos.DrawCube(new Vector3(0f, riverY, 0f), new Vector3(arenaMax.x - arenaMin.x, riverHalfWidth * 2f, 0.1f));
            DrawPath(leftLaneWaypoints);
            DrawPath(rightLaneWaypoints);
        }

        private static void DrawPath(Transform[] pts)
        {
            if (pts == null) return;
            Gizmos.color = Color.yellow;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                if (pts[i] != null && pts[i + 1] != null) Gizmos.DrawLine(pts[i].position, pts[i + 1].position);
            }
        }
#endif
    }
}
