using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 대시 잔상 이펙트 묶음: 잔상 셰이더, 발밑 별가루 터짐, 궤적 별 반짝이 그림과 수치.
    /// 기본 묶음은 Resources/DashAfterimageSet 에 있어서 DashAfterimage를 붙이기만 하면 쓴다.
    /// 형태마다 다른 잔상이 필요하면 이 에셋을 복사해 DashAfterimage에 넣는다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Vfx/Dash Afterimage Set", fileName = "DashAfterimageSet")]
    public class DashAfterimageSet : ScriptableObject
    {
        [Header("잔상 (지금 재생 중인 대시 프레임을 복사)")]
        public Shader ghostShader;
        [Tooltip("잔상 사이 간격 (유닛). 대시 3유닛이면 약 4~5개.")]
        public float ghostSpacing = 0.75f;
        [Tooltip("잔상 하나가 사라지기까지 시간 (초).")]
        public float ghostLife = 0.32f;
        [Tooltip("대시 시작부터 이 비율만큼 간 뒤에 잔상을 남긴다 (출발 자세가 겹쳐 뭉치는 것 방지).")]
        [Range(0f, 1f)] public float ghostStartAt = 0.2f;
        [Tooltip("한 번 대시에 남기는 잔상 최대 수.")]
        public int maxGhostsPerDash = 5;

        [Header("발밑 별가루 터짐 (대시 시작)")]
        public Sprite[] burst = new Sprite[0];
        public float burstFps = 60f;

        [Header("궤적 별 반짝이")]
        public Sprite[] sparkleA = new Sprite[0];
        public Sprite[] sparkleB = new Sprite[0];
        public float sparkleFps = 40f;
        [Tooltip("잔상 하나마다 반짝이가 생길 확률.")]
        [Range(0f, 1f)] public float sparkleChance = 0.8f;
        [Tooltip("반짝이 중 B(금색)가 나올 확률.")]
        [Range(0f, 1f)] public float sparkleBChance = 0.25f;
        [Tooltip("반짝이가 몸 중심에서 흩어지는 범위 (유닛).")]
        public Vector2 sparkleScatter = new Vector2(0.45f, 0.6f);
        [Tooltip("반짝이가 떠오르는 속도 (유닛/초).")]
        public float sparkleRise = 0.35f;
    }
}
