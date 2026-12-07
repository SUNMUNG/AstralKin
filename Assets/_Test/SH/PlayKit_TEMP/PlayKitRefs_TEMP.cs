using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 실제 플레이 흐름(타이틀 → 마을 → 던전)에서 별의 아이 맨손 그림과 이펙트를 쓰려고, 시험 씬(RunTest_TEMP)이 들고 있던 그림 묶음을 모아 둔 에셋.
    /// Resources/PlayKitRefs_TEMP.asset 하나만 있다. PlayKit_TEMP가 읽는다. 최종 그림·코드가 플레이어 프리팹에 들어가면 이 폴더째 지운다.
    /// </summary>
    public class PlayKitRefs_TEMP : ScriptableObject
    {
        [Tooltip("별의 아이 기본 공격 2타·3타 그림 묶음 (StarChildCombo_TEMP가 쓴다).")]
        public CharacterAnimSet comboHit2;
        public CharacterAnimSet comboHit3;
        [Tooltip("별의 아이 Q 초승달 검기 그림 묶음 (StarChildSkillQ_TEMP가 쓴다).")]
        public CharacterAnimSet[] skillQSets = new CharacterAnimSet[0];
        [Tooltip("이 그림 묶음(별의 아이 1단 기본)을 쓰는 플레이어는 아래 맨손 묶음을 대신 쓴다.")]
        public CharacterAnimSet emptyHandFrom;
        public CharacterAnimSet emptyHandSet;

        [Header("시험 씬(RunTest_TEMP)에서 사용자가 확인한 값 그대로 (미정이라 임시값)")]
        public float attackInterval = 0.5f;
        public float dashDuration = 0.4f;
        public bool moveAttackFix = true;
        public bool controlFeel = true;
        public float feelDashDuration = 0.3f;
        public float feelDashInvulnerable = 0.25f;
        public bool localHitStop = true;
        public float hitShakeMin = 0.14f;
        public bool moveResponse = true;
        public float responseFixedStep = 0.01f;
        public float responseSkillMoveMul = 0.6f;
        public float responseSpeedMul = 1.1f;

        [Header("HUD 스킬 칸 아이콘 (별의 아이 Q 초승달 검기, E 별빛 치유, R 별자리 검 강화)")]
        public Sprite iconQ;
        public Sprite iconE;
        public Sprite iconR;
    }
}
