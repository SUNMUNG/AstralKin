using UnityEngine;

namespace AstralKin.Shared
{
    // 두 사람(SH·NK)이 같이 쓰는 전투 약속. 바꿀 때는 두 사람이 모두 확인한 뒤 머지한다.

    /// <summary>누구 편인지. 같은 편끼리는 서로 때리지 않는다.</summary>
    public enum Team
    {
        Player,
        Enemy
    }

    /// <summary>한 번의 타격 정보.</summary>
    public struct DamageInfo
    {
        /// <summary>피해량.</summary>
        public float Amount;

        /// <summary>밀려나는 방향과 거리(유닛). 0이면 넉백 없음.</summary>
        public Vector2 Knockback;

        /// <summary>때린 쪽의 편.</summary>
        public Team SourceTeam;

        /// <summary>때린 오브젝트 (없을 수 있음).</summary>
        public GameObject Source;
    }

    /// <summary>
    /// 판 진행에 따라 바뀌는 전투 배율 (테스트 기획 16-3 "맵별 적 피해"). RunDirector가 모든 PC에서 정한다.
    /// 플레이어가 적에게 맞을 때 PlayerHealth가 곱한다.
    /// </summary>
    public static class RunScaling
    {
        /// <summary>적이 주는 피해 배율 (1 = 그대로).</summary>
        public static float EnemyDamage = 1f;
    }

    /// <summary>맞을 수 있는 모든 것 (플레이어, 적, 부서지는 물건).</summary>
    public interface IDamageable
    {
        Team Team { get; }

        /// <summary>지금 맞을 수 있는지 (무적·사망이면 false).</summary>
        bool CanBeHit { get; }

        /// <summary>맞았을 때 위치 계산에 쓰는 기준점.</summary>
        Vector2 HitPoint { get; }

        void TakeDamage(in DamageInfo info);
    }
}
