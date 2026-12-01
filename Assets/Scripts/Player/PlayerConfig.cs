using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 형태 하나의 수치. 밸런스는 코드를 열지 않고 이 파일에서 고친다.
    /// 거리 단위는 유닛(1유닛 = 32픽셀 = 타일 1칸).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("이동")]
        public float moveSpeed = 5f;

        [Header("대시 (Space)")]
        public float dashDistance = 3f;
        public float dashDuration = 0.15f;
        public float dashCooldown = 1f;
        public int dashCharges = 2;
        public float dashInvulnerable = 0.2f;

        [Header("체력")]
        public float maxHealth = 100f;
        public float maxShield = 30f;
        [Tooltip("맞은 뒤 무적 시간")]
        public float hurtInvulnerable = 0.5f;

        [Header("기본 공격 (좌클릭, 누르고 있으면 연속)")]
        public float attackDamage = 10f;
        public float attackInterval = 0.35f;
        [Tooltip("누른 뒤 판정이 생기기까지")]
        public float attackHitDelay = 0.08f;
        public float attackRange = 1.6f;
        public float attackArc = 110f;
        public float attackKnockback = 0.5f;
        public float attackHitStop = 0.05f;
        [Tooltip("공격하는 동안 이동 속도 배율")]
        public float attackMoveMultiplier = 0.4f;

        [Header("강공격: 모아 베기 (우클릭 누르고 떼기)")]
        public float heavyMinDamage = 15f;
        public float heavyMaxDamage = 35f;
        public float heavyChargeTime = 0.6f;
        public float heavyRange = 2.2f;
        public float heavyArc = 160f;
        public float heavyKnockback = 1.5f;
        public float heavyHitStop = 0.1f;
        public float heavyRecovery = 0.4f;
        public float heavyChargeMoveMultiplier = 0.5f;

        [Header("스킬 Q: 초승달 검기 날리기")]
        public float qCooldown = 4f;
        public float qDamage = 15f;
        public float qSpeed = 10f;
        public float qRange = 7f;
        public float qRadius = 0.6f;
        public float qKnockback = 0.4f;

        [Header("스킬 E: 별빛 돌진 베기")]
        public float eCooldown = 6f;
        public float eDamage = 20f;
        public float eDistance = 4f;
        public float eDuration = 0.18f;
        public float eRadius = 0.9f;
        public float eKnockback = 0.8f;

        [Header("궁극기 R: 유성우 (때려서 게이지 채우기)")]
        public float ultGaugeMax = 100f;
        [Tooltip("적 1명을 맞힐 때마다 차는 양 (궁극기 자신은 제외)")]
        public float ultGainPerHit = 8f;
        public int ultMeteorCount = 8;
        public float ultArea = 4f;
        public float ultDuration = 0.8f;
        public float ultTelegraph = 0.3f;
        public float ultDamage = 25f;
        public float ultMeteorRadius = 1.2f;
        public float ultKnockback = 1f;
        public float ultHitStop = 0.04f;

        [Header("스타더스트 (Q·E가 쓰는 자원, NK 12/1)")]
        [Tooltip("TEMP: 스타더스트 최대치 (미정이라 임시값)")]
        public float stardustMax = 100f;
        [Tooltip("TEMP: 초당 차는 양 (미정이라 임시값)")]
        public float stardustRegen = 5f;
        [Tooltip("TEMP: Q 한 번에 드는 양 (미정이라 임시값). 모자라면 Q가 나가지 않는다")]
        public float qStardustCost = 20f;
        [Tooltip("TEMP: E 한 번에 드는 양 (미정이라 임시값). 모자라면 E가 나가지 않는다")]
        public float eStardustCost = 25f;

        [Header("쓰러짐·일으키기 (동료 옆에서 F 길게 누르기)")]
        [Tooltip("일으키려면 F를 누르고 있어야 하는 시간 (초)")]
        public float reviveHoldTime = 5f;
        [Tooltip("일으켜진 뒤 체력 (최대 체력 대비 비율)")]
        public float reviveHealthRatio = 0.5f;
        [Tooltip("TEMP: 일으킬 수 있는 거리 (유닛). 기획 미정")]
        public float reviveRange = 1.5f;

        [Header("형태별 변화 (진화하면 달라지는 것)")]
        [Tooltip("기본 공격·모아 베기 이펙트 색")]
        public Color slashColor = new Color(1f, 0.95f, 0.7f, 0.9f);
        [Tooltip("스킬 Q 검기·E 돌진 이펙트 색")]
        public Color skillColor = new Color(0.55f, 0.95f, 1f, 0.9f);
        [Tooltip("기본 공격·모아 베기 이펙트 크기 배율. 범위를 넓힌 형태는 같이 키운다")]
        public float slashVfxScale = 1f;
        [Tooltip("스킬 Q 검기 개수. 2개 이상이면 부채꼴로 나간다")]
        public int qWaveCount = 1;
        [Tooltip("검기가 여러 개일 때 옆 검기와의 각도 (도)")]
        public float qSpreadAngle = 18f;
        [Tooltip("스킬 E 돌진이 끝날 때 주변에 터지는 범위 (유닛). 0이면 터지지 않는다")]
        public float eBurstRadius = 0f;
        public float eBurstDamage = 0f;
        public float eBurstKnockback = 1.2f;
        [Tooltip("스킬 E를 연속으로 쓸 수 있는 횟수. 쓴 만큼 eCooldown마다 하나씩 다시 찬다")]
        public int eCharges = 1;
        [Tooltip("기본 공격을 할 때마다 앞으로 나가는 작은 검기의 피해. 0이면 나가지 않는다")]
        public float attackWaveDamage = 0f;
        public float attackWaveRange = 4.5f;
        public float attackWaveRadius = 0.4f;
        [Tooltip("대시(Space)로 지나간 적에게 주는 피해. 0이면 피해 없음")]
        public float dashDamage = 0f;
        public float dashHitRadius = 0.8f;
        public float dashKnockback = 0.6f;
        // 참고: 모아 베기 각도(heavyArc)를 300 이상으로 하면 '한 바퀴 회전 베기'가 된다 (몸 중심에서 둥글게 때리고 이펙트가 고리).
    }
}
