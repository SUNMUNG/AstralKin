using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 투사체가 적을 따라가게 방향을 꺾는 도우미 (아이템 공허의 눈).
    /// 앞쪽으로 SearchRadius 안에서 가장 가까운 상대 편 대상 쪽으로, 초당 degreesPerSecond도까지 꺾는다.
    /// </summary>
    public static class HomingSteer
    {
        /// <summary>TEMP: 따라갈 대상을 찾는 거리 (유닛). 기획에 값 없음.</summary>
        public const float SearchRadius = 6f;

        static readonly List<IDamageable> buffer = new List<IDamageable>();

        /// <summary>새 속도를 돌려준다 (빠르기는 그대로). skip에 든 대상(이미 맞힌 적)은 따라가지 않는다.</summary>
        public static Vector2 Steer(Vector2 position, Vector2 velocity, float degreesPerSecond, Team team, HashSet<IDamageable> skip)
        {
            float speed = velocity.magnitude;
            if (speed < 0.001f) return velocity;
            CombatQuery.FindTargets(position, SearchRadius, velocity, 220f, team, buffer);
            IDamageable best = null;
            float bestD = float.MaxValue;
            foreach (var t in buffer)
            {
                if (skip != null && skip.Contains(t)) continue;
                float d = (t.HitPoint - position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) return velocity;
            Vector2 want = (best.HitPoint - position).normalized;
            float angle = Vector2.SignedAngle(velocity, want);
            float step = Mathf.Clamp(angle, -degreesPerSecond * Time.deltaTime, degreesPerSecond * Time.deltaTime);
            return (Vector2)(Quaternion.Euler(0f, 0f, step) * velocity);
        }
    }
}
