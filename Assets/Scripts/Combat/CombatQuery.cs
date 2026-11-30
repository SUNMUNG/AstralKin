using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>범위 안의 맞을 수 있는 대상을 찾는 도우미.</summary>
    public static class CombatQuery
    {
        static readonly List<Collider2D> buffer = new List<Collider2D>(64);
        static readonly HashSet<IDamageable> seen = new HashSet<IDamageable>();

        /// <summary>
        /// center에서 radius 안, facing 기준 arcDegrees 부채꼴 안에 있는 상대 편 대상을 results에 담는다.
        /// arcDegrees가 360 이상이면 원 전체.
        /// </summary>
        public static void FindTargets(Vector2 center, float radius, Vector2 facing, float arcDegrees, Team attacker, List<IDamageable> results)
        {
            results.Clear();
            seen.Clear();
            buffer.Clear();
            var filter = ContactFilter2D.noFilter;
            filter.useTriggers = true;
            Physics2D.OverlapCircle(center, radius, filter, buffer);
            float half = arcDegrees * 0.5f;
            foreach (var col in buffer)
            {
                var d = col.GetComponentInParent<IDamageable>();
                if (d == null || d.Team == attacker || !d.CanBeHit || !seen.Add(d)) continue;
                if (arcDegrees < 360f)
                {
                    Vector2 to = d.HitPoint - center;
                    if (to.sqrMagnitude > 0.0001f && Vector2.Angle(facing, to) > half) continue;
                }
                results.Add(d);
            }
        }
    }
}
