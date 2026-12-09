using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>스킬 E의 종류. 에셋에 번호로 저장되므로 순서를 바꾸지 않는다.</summary>
    public enum SkillEKind
    {
        /// <summary>회복: 최대 체력의 eHealPercent%를 회복한다 (기획서 12/3 Q9)</summary>
        Heal = 0,
        /// <summary>별빛 돌진 베기 (예전 구성)</summary>
        DashSlash = 1
    }

    /// <summary>궁극기 R의 종류. 에셋에 번호로 저장되므로 순서를 바꾸지 않는다.</summary>
    public enum UltKind
    {
        /// <summary>검기 강화: ultBuffDuration초 동안 기본 공격마다 검기가 나간다 (기획서 12/3 Q9)</summary>
        BladeWaves = 0,
        /// <summary>유성우 (예전 구성)</summary>
        Meteors = 1
    }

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

        [Header("강공격: 넓은 범위 베기 (우클릭 누르고 떼기. 모을수록 넓고 세다)")]
        public float heavyMinDamage = 15f;
        [Tooltip("TEMP (12/9 밸런스): 35 → 42. 가득 모은 강공격(모으기 0.6초 + 뒤 0.4초)이 그 시간의 기본 공격 3번(30)보다 뚜렷하게 세도록 올렸다")]
        public float heavyMaxDamage = 42f;
        public float heavyChargeTime = 0.6f;
        public float heavyRange = 2.2f;
        public float heavyArc = 160f;
        public float heavyKnockback = 1.5f;
        public float heavyHitStop = 0.1f;
        public float heavyRecovery = 0.4f;
        public float heavyChargeMoveMultiplier = 0.5f;

        [Header("스킬 Q: 초승달 검기 날리기")]
        public float qCooldown = 4f;
        [Tooltip("TEMP (12/9 밸런스): 15 → 30. 별가루 재생이 초당 1이라 Q는 약 20초에 한 번인데 기본 공격 1.5번 값이었다. 기본 공격 3번 값으로 올렸다 (1맵 원거리 몹은 한 방)")]
        public float qDamage = 30f;
        public float qSpeed = 10f;
        public float qRange = 7f;
        public float qRadius = 0.6f;
        public float qKnockback = 0.4f;

        [Header("스킬 E: 회복 (기획서 12/3 Q9는 20%였다. 12/9 NK 요청으로 낮춤, TEMP)")]
        [Tooltip("스킬 E의 종류. 회복이 기획서(12/3) 구성이다. 돌진 베기는 예전 구성이고 지금은 어느 형태도 쓰지 않는다")]
        public SkillEKind eKind = SkillEKind.Heal;
        [Tooltip("TEMP: 재사용 대기시간 (초). 12/9 NK 요청으로 6초에서 늘린 임시값이다")]
        public float eCooldown = 12f;
        [Tooltip("TEMP: 회복량, 최대 체력의 %. 12/9 NK 요청으로 기획서 값 20%에서 줄인 임시값이다")]
        public float eHealPercent = 10f;
        [Tooltip("TEMP: 회복 동작 시간 (초). 이 동안 이동이 느려진다 (미정이라 임시값)")]
        public float eHealCastTime = 0.3f;

        [Header("스킬 E: 별빛 돌진 베기 (예전 구성. eKind가 DashSlash일 때만 쓴다)")]
        public float eDamage = 20f;
        public float eDistance = 4f;
        public float eDuration = 0.18f;
        public float eRadius = 0.9f;
        public float eKnockback = 0.8f;

        [Header("궁극기 R: 검기 강화 (때려서 게이지 채우기. 기획서 12/3 Q9)")]
        [Tooltip("궁극기 R의 종류. 검기 강화가 기획서(12/3) 구성이다. 유성우는 예전 구성이고 지금은 어느 형태도 쓰지 않는다")]
        public UltKind ultKind = UltKind.BladeWaves;
        public float ultGaugeMax = 100f;
        [Tooltip("적 1명을 맞힐 때마다 차는 양 (궁극기 자신은 제외). TEMP (12/9 밸런스): 8 → 5. 사람 기록에서 R이 15~20초마다 나가 10초 강화가 절반 넘게 켜져 있었다. 약 30초에 한 번으로 늦춘다")]
        public float ultGainPerHit = 5f;
        [Tooltip("검기 강화가 이어지는 시간 (초, 기획서 값)")]
        public float ultBuffDuration = 10f;
        [Tooltip("TEMP: 강화 중 기본 공격마다 나가는 검기의 피해 = 추가 피해 (미정이라 임시값). 12/9 밸런스: 12 → 15 (덜 자주 나가는 대신 더 세게)")]
        public float ultWaveDamage = 15f;
        [Tooltip("TEMP: 그 검기가 날아가는 거리 (유닛, 미정이라 임시값)")]
        public float ultWaveRange = 6f;
        [Tooltip("TEMP: 그 검기의 판정 반지름 (유닛, 미정이라 임시값)")]
        public float ultWaveRadius = 0.5f;

        [Header("궁극기 R: 유성우 (예전 구성. ultKind가 Meteors일 때만 쓴다)")]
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
        [Tooltip("TEMP: 초당 차는 양 (미정이라 임시값). 12/8 NK 요청으로 5 → 1로 크게 낮췄다 (Q는 약 20초, E는 약 25초에 한 번)")]
        public float stardustRegen = 1f;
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
        [Tooltip("기본 공격·강공격 이펙트 색")]
        public Color slashColor = new Color(1f, 0.95f, 0.7f, 0.9f);
        [Tooltip("스킬 Q 검기·R 검기 강화 이펙트 색 (예전 구성의 E 돌진도 이 색)")]
        public Color skillColor = new Color(0.55f, 0.95f, 1f, 0.9f);
        [Tooltip("기본 공격·강공격 이펙트 크기 배율. 범위를 넓힌 형태는 같이 키운다")]
        public float slashVfxScale = 1f;
        [Tooltip("스킬 Q 검기 개수. 2개 이상이면 부채꼴로 나간다")]
        public int qWaveCount = 1;
        [Tooltip("검기가 여러 개일 때 옆 검기와의 각도 (도)")]
        public float qSpreadAngle = 18f;
        [Tooltip("스킬 E 돌진이 끝날 때 주변에 터지는 범위 (유닛). 0이면 터지지 않는다. eKind가 DashSlash일 때만 쓴다")]
        public float eBurstRadius = 0f;
        public float eBurstDamage = 0f;
        public float eBurstKnockback = 1.2f;
        [Tooltip("스킬 E를 연속으로 쓸 수 있는 횟수. 쓴 만큼 eCooldown마다 하나씩 다시 찬다. eKind가 DashSlash일 때만 쓴다")]
        public int eCharges = 1;
        [Tooltip("기본 공격을 할 때마다 앞으로 나가는 작은 검기의 피해. 0이면 나가지 않는다")]
        public float attackWaveDamage = 0f;
        public float attackWaveRange = 4.5f;
        public float attackWaveRadius = 0.4f;
        [Tooltip("대시(Space)로 지나간 적에게 주는 피해. 0이면 피해 없음")]
        public float dashDamage = 0f;
        public float dashHitRadius = 0.8f;
        public float dashKnockback = 0.6f;
        // 참고: 강공격 각도(heavyArc)를 300 이상으로 하면 '한 바퀴 회전 베기'가 된다 (몸 중심에서 둥글게 때리고 이펙트가 고리).
    }
}
