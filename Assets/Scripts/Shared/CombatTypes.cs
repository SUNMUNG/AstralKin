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
