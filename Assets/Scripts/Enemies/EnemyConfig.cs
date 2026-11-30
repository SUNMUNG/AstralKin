using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 적 한 종류의 수치. 밸런스는 코드를 열지 않고 이 파일(에셋)에서 고친다.
    /// 거리 단위는 유닛(1유닛 = 32픽셀).
    /// 지금 들어 있는 값은 모두 TEMP: 기획서에 수치가 없어서, 전투 한 판이 약 30초가 되도록 테스트하며 맞춘다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Enemy Config", fileName = "EnemyConfig")]
    public class EnemyConfig : ScriptableObject
    {
        [Header("공통")]
        public float maxHealth = 40f;
        public float moveSpeed = 2.2f;
        [Tooltip("맞은 뒤 잠깐 멈추는 시간")]
        public float hitStun = 0.2f;
        [Tooltip("받는 넉백 배율. 0이면 밀리지 않는다.")]
        public float knockbackTaken = 1f;
        [Tooltip("몸통 충돌 반지름")]
        public float bodyRadius = 0.3f;

        [Header("재화 드랍")]
        public int currencyMin = 1;
        public int currencyMax = 2;

        [Header("근접: 다가와서 예고 동작 뒤에 때린다")]
        public float attackRange = 1.0f;
        [Tooltip("예고 동작 시간 (멈춰서 느낌표를 띄우는 시간)")]
        public float windup = 0.45f;
        public float attackDamage = 10f;
        public float attackCooldown = 1.2f;
        public float attackKnockback = 0.6f;

        [Header("원거리: 거리를 두고 투사체를 쏜다")]
        public float keepDistance = 5f;
        [Tooltip("keepDistance에서 이만큼 벗어나야 움직인다")]
        public float distanceSlack = 1f;
        public float fireInterval = 1.6f;
        public float projectileSpeed = 6f;
        public float projectileDamage = 8f;
        public float projectileKnockback = 0.3f;
    }
}
