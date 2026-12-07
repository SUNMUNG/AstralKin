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
        [Tooltip("엘리트인지 (엘리트 방의 대장, 승천 규칙 2·12가 쓴다)")]
        public bool elite = false;
        public float maxHealth = 40f;
        public float moveSpeed = 2.2f;
        [Tooltip("맞은 뒤 잠깐 멈추는 시간")]
        public float hitStun = 0.2f;
        [Tooltip("받는 넉백 배율. 0이면 밀리지 않는다.")]
        public float knockbackTaken = 1f;
        [Tooltip("몸통 충돌 반지름")]
        public float bodyRadius = 0.3f;

        [Header("몸 닿기: 돌진·몸통 박치기 중에 닿으면 아프다")]
        [Tooltip("0이면 몸에 닿아도 아프지 않다")]
        public float contactDamage = 0f;
        [Tooltip("몸통 반지름 밖으로 이만큼까지 닿은 것으로 본다")]
        public float contactRange = 0.3f;
        public float contactKnockback = 0.8f;
        [Tooltip("켜면 늘 몸에 닿으면 아프다 (끄면 돌진 같은 때만)")]
        public bool alwaysHarmful = false;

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

        [Header("방어: 앞에서 맞으면 피해가 줄어든다 (등껍질)")]
        [Tooltip("앞에서 맞았을 때 받는 피해 배율. 0이면 다 막는다.")]
        public float frontDamageTaken = 1f;

        [Header("자폭: 다가와 부풀었다가 터지고 장판을 남긴다")]
        public float explodeRadius = 1.6f;
        public float explodeDamage = 16f;
        public float sporeRadius = 1.4f;
        public float sporeDuration = 2.5f;
        public float sporeTickDamage = 3f;

        [Header("돌진: 예고 뒤 곧게 달린다")]
        public float chargeRange = 6f;
        public float chargeSpeed = 9f;
        public float chargeTime = 0.6f;
        [Tooltip("한 번에 몇 번 연달아 돌진하는지 (엘리트는 2)")]
        public int chargeCount = 1;
        public float chargeRecover = 0.8f;

        [Header("무리: 플레이어 주위를 맴돌다 달려든다")]
        public float orbitRadius = 1.8f;
        public float orbitSpeed = 120f;
        public float dashSpeed = 8f;
        public float dashTime = 0.35f;
    }
}
