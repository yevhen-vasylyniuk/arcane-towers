using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Рух юніта: слідування лінією, рух до цілі (через мости), м'яке розштовхування
    /// юнітів між собою та обхід будівель. Без фізики.
    /// </summary>
    public class UnitMovement : MonoBehaviour
    {
        private const float WaypointReachDistance = 0.25f;
        private const float SeparationSpeed = 8f;

        private Unit unit;
        private UnitData data;
        private UnitAnimator anim;
        private int waypointIndex = -1;   // -1 = ще не вибрано
        private bool movedThisFrame;

        public bool IsMoving { get; private set; }
        public Vector2 LastDirection { get; private set; }

        /// <summary>Прив'язує до юніта.</summary>
        public void Init(Unit owner)
        {
            unit = owner;
            data = owner.Data;
            anim = GetComponent<UnitAnimator>();
            waypointIndex = -1;
            LastDirection = new Vector2(0f, owner.Team.Forward());
            UpdateSorting();
        }

        /// <summary>Рухається до точки (через ArenaLayout.Steer, щоб обійти річку).</summary>
        public void MoveTowards(Vector2 dest)
        {
            Vector2 pos = transform.position;
            ArenaLayout arena = ArenaLayout.Instance;
            Vector2 goal = arena != null ? arena.Steer(pos, dest, data.isFlying) : dest;
            StepTowards(pos, goal);
        }

        /// <summary>
        /// Іде лінією до ворожої бази: бере першу точку шляху попереду,
        /// переходить до наступної, коли ближче 0.25, і ніколи не повертається назад.
        /// </summary>
        public void FollowLane()
        {
            Vector2 pos = transform.position;
            ArenaLayout arena = ArenaLayout.Instance;
            Vector2[] path = arena != null ? arena.GetLanePath(unit.Lane, unit.Team) : null;
            if (path == null || path.Length == 0)
            {
                // Тестова сцена без арени: просто вперед.
                StepTowards(pos, pos + new Vector2(0f, unit.Team.Forward()));
                return;
            }

            float fwd = unit.Team.Forward();
            if (waypointIndex < 0)
            {
                // Перша точка, що лежить попереду юніта.
                waypointIndex = path.Length - 1;
                for (int i = 0; i < path.Length; i++)
                {
                    if ((path[i].y - pos.y) * fwd > WaypointReachDistance) { waypointIndex = i; break; }
                }
            }

            // Просуваємось, поки поточну точку досягнуто або вже пройдено.
            while (waypointIndex < path.Length - 1)
            {
                Vector2 wp = path[waypointIndex];
                bool reached = Vector2.Distance(pos, wp) < WaypointReachDistance || IsBlockedByBuildingAt(wp, pos);
                bool passed = (wp.y - pos.y) * fwd <= 0f;
                if (!reached && !passed) break;
                waypointIndex++;
            }

            MoveTowards(path[waypointIndex]);
        }

        /// <summary>
        /// Точка шляху може лежати всередині вежі, куди юніт фізично не потрапить (його виштовхує назовні);
        /// тоді вважаємо її досягнутою, щойно юніт підійшов до краю вежі.
        /// </summary>
        private static bool IsBlockedByBuildingAt(Vector2 waypoint, Vector2 pos)
        {
            var list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health b = list[i];
                if (b == null || b.Kind != TargetKind.Building) continue;
                if (Vector2.Distance(b.Position, waypoint) < b.Radius + 0.1f
                    && Vector2.Distance(pos, waypoint) < b.Radius + 0.4f) return true;
            }
            return false;
        }

        /// <summary>Зупинка: у цьому кадрі юніт не рухається.</summary>
        public void Stop()
        {
            movedThisFrame = false;
        }

        /// <summary>Робить один крок до точки із швидкістю юніта, не перестрибуючи її.</summary>
        private void StepTowards(Vector2 pos, Vector2 goal)
        {
            Vector2 delta = goal - pos;
            float dist = delta.magnitude;
            if (dist < 0.001f) return;

            float step = Mathf.Min(data.moveSpeed * Time.deltaTime, dist);
            Vector2 dir = delta / dist;
            pos += dir * step;
            transform.position = new Vector3(pos.x, pos.y, 0f);
            LastDirection = dir;
            movedThisFrame = true;
            anim.FaceX(dir.x);
        }

        /// <summary>Після всіх рухів кадру: розштовхування, обмеження арени, сортування, стан анімації.</summary>
        private void LateUpdate()
        {
            if (unit == null || data == null) return;

            IsMoving = movedThisFrame;
            anim.SetMoving(movedThisFrame);
            movedThisFrame = false;

            if (MatchGate.IsPlaying && !unit.Health.IsDead)
            {
                Vector2 pos = transform.position;
                pos += SeparationFromUnits(pos);
                if (!data.isFlying) pos = PushOutOfBuildings(pos);

                ArenaLayout arena = ArenaLayout.Instance;
                if (arena != null)
                {
                    pos = arena.ClampToArena(pos);
                    if (!data.isFlying) pos = arena.PushOutOfRiver(pos);
                }
                transform.position = new Vector3(pos.x, pos.y, 0f);
            }
            UpdateSorting();
        }

        /// <summary>Сумарне м'яке відштовхування від юнітів того ж шару (земля/повітря).</summary>
        private Vector2 SeparationFromUnits(Vector2 pos)
        {
            Vector2 push = Vector2.zero;
            var list = Unit.All;
            for (int i = 0; i < list.Count; i++)
            {
                Unit other = list[i];
                if (other == unit || other == null || other.Data == null || other.Health.IsDead) continue;
                if (other.Data.isFlying != data.isFlying) continue;

                Vector2 diff = pos - (Vector2)other.transform.position;
                float minDist = data.bodyRadius + other.Data.bodyRadius;
                float sqr = diff.sqrMagnitude;
                if (sqr >= minDist * minDist) continue;

                float dist = Mathf.Sqrt(sqr);
                Vector2 dir;
                if (dist < 0.001f)
                {
                    // Юніти точно в одній точці: напрямок з ідентифікатора, щоб не було NaN.
                    float angle = (GetHashCode() & 1023) * 0.0061359f; // ~ 0..2π
                    dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                else
                {
                    dir = diff / dist;
                }
                // Кожен із двох юнітів відсувається на половину перекриття.
                push += dir * ((minDist - dist) * 0.5f);
            }
            return push * Mathf.Min(1f, SeparationSpeed * Time.deltaTime);
        }

        /// <summary>Виштовхує наземного юніта за межі будівель, щоб він обтікав вежі.</summary>
        private Vector2 PushOutOfBuildings(Vector2 pos)
        {
            var list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health b = list[i];
                if (b == null || b.Kind != TargetKind.Building || b.IsDead) continue;

                Vector2 diff = pos - b.Position;
                float minDist = b.Radius + 0.05f;
                float sqr = diff.sqrMagnitude;
                if (sqr >= minDist * minDist) continue;

                float dist = Mathf.Sqrt(sqr);
                Vector2 dir = dist < 0.001f ? new Vector2(0f, -unit.Team.Forward()) : diff / dist;
                pos = b.Position + dir * minDist;
            }
            return pos;
        }

        /// <summary>Порядок малювання залежить від y (ближче до глядача — вище).</summary>
        private void UpdateSorting()
        {
            if (anim != null) anim.SetSortingOrder(Mathf.RoundToInt(-transform.position.y * 100f));
        }
    }
}
