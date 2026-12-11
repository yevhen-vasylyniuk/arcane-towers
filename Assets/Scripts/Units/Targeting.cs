using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Статичні допоміжні методи пошуку цілей (без фізики, лише перебір списку Health.All).</summary>
    public static class Targeting
    {
        /// <summary>Відстань до краю цілі (враховує її радіус).</summary>
        public static float EdgeDistance(Vector2 from, Health target)
        {
            return Vector2.Distance(from, target.Position) - target.Radius;
        }

        /// <summary>Найближча жива ворожа ціль дозволеного типу в межах відстані до краю.</summary>
        public static Health FindNearest(Vector2 from, Team attackerTeam, TargetMask mask, float maxEdgeDistance)
        {
            Health best = null;
            float bestDist = maxEdgeDistance;
            IReadOnlyList<Health> list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health h = list[i];
                if (h == null || h.IsDead || h.Team == attackerTeam) continue;
                if (!mask.Includes(h.Kind)) continue;
                float d = EdgeDistance(from, h);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>
        /// Те саме, але ворожі БУДІВЛІ помічаються з окремої (зазвичай більшої) відстані buildingMaxEdgeDistance —
        /// «радіус агро на будівлі». Решта цілей — за maxEdgeDistance.
        /// </summary>
        public static Health FindNearest(Vector2 from, Team attackerTeam, TargetMask mask, float maxEdgeDistance, float buildingMaxEdgeDistance)
        {
            Health best = null;
            float bestDist = float.MaxValue;
            IReadOnlyList<Health> list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health h = list[i];
                if (h == null || h.IsDead || h.Team == attackerTeam) continue;
                if (!mask.Includes(h.Kind)) continue;
                float limit = h.Kind == TargetKind.Building ? buildingMaxEdgeDistance : maxEdgeDistance;
                float d = EdgeDistance(from, h);
                if (d <= limit && d < bestDist)
                {
                    bestDist = d;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>Найближча ворожа ціль, чия відстань до краю лежить у проміжку [minEdgeDistance, maxEdgeDistance] (для катапульти).</summary>
        public static Health FindNearestInBand(Vector2 from, Team attackerTeam, TargetMask mask, float minEdgeDistance, float maxEdgeDistance)
        {
            Health best = null;
            float bestDist = float.MaxValue;
            IReadOnlyList<Health> list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health h = list[i];
                if (h == null || h.IsDead || h.Team == attackerTeam) continue;
                if (!mask.Includes(h.Kind)) continue;
                float d = EdgeDistance(from, h);
                if (d < minEdgeDistance || d > maxEdgeDistance) continue;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>Заповнює список усіма живими об'єктами, чий край потрапляє в радіус від центру.</summary>
        public static void GetInRadius(Vector2 center, float radius, List<Health> results)
        {
            results.Clear();
            IReadOnlyList<Health> list = Health.All;
            for (int i = 0; i < list.Count; i++)
            {
                Health h = list[i];
                if (h == null || h.IsDead) continue;
                if (EdgeDistance(center, h) <= radius) results.Add(h);
            }
        }
    }
}
