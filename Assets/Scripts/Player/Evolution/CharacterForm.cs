using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 형태의 키워드 (테스트 기획 Q6~Q8): 규칙 하나가 그 형태의 모든 공격(기본·강공격·Q·R)에 적용된다.
    /// E 회복은 공격이 아니라서 예외다: 어느 형태든 같다 (NK 12/3).
    /// 2단에서 줄기 키워드를 고르고 끝까지 간다. 3단은 그 키워드를 키우는 두 가지 중 하나다.
    /// 히든 진화는 이 트리에 없다: 별개의 직업 4종으로 따로 만든다 (12/3 최종 기획서, 나중에 정한다).
    /// </summary>
    public enum FormKeyword
    {
        None = 0,
        /// <summary>연성: 모든 공격이 한 번 더 이어진다 (연타형)</summary>
        Chain = 1,
        /// <summary>거성: 느리지만 크고 넓은 한 방</summary>
        Giant = 2
    }

    /// <summary>
    /// 캐릭터 형태 하나 (예: 1단 기본형, 2단 A). 캐릭터 한 명은 형태 7개로 이루어진다 (1단 1, 2단 2, 3단 4. 12/3 최종 기획서).
    /// 스탯과 기본 공격·강공격·Q·E·R 수치는 config에, 그림은 animSet에 담는다.
    /// next에는 이 형태에서 진화할 수 있는 다음 갈래를 넣는다 (1단·2단은 2개, 3단은 없음).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Character Form", fileName = "Form")]
    public class CharacterForm : ScriptableObject
    {
        [Tooltip("화면에 보이는 형태 이름")]
        public string displayName = "";
        [Tooltip("선택 화면에 보일 설명: 무엇이 달라지는지")]
        [TextArea(2, 5)] public string description = "";
        [Tooltip("몇 단인지 (1~5)")]
        [Range(1, 5)] public int tier = 1;
        [Tooltip("히든 진화 형태인지 (4·5단)")]
        public bool isHidden;

        [Header("이 형태의 수치와 그림")]
        [Tooltip("스탯, 기본 공격, 강공격, Q·E·R 수치")]
        public PlayerConfig config;
        [Tooltip("동작 그림 묶음")]
        public CharacterAnimSet animSet;
        [Tooltip("TEMP: 최종 그림이 오기 전에 형태를 구분하려고 그림에 입히는 색. 흰색이면 그대로")]
        public Color tint = Color.white;
        [Tooltip("이펙트 색 (어두운 색 → 밝은 색). 1단 이펙트의 푸른 계열 점을 밝기 순서대로 이 색들로 바꾼다 (FxRecolor). 비우면 1단 색 그대로. " +
                 "기획서 진화 표 '모션·이펙트 메모': 샛별 검사 남색, 행성 기사 보라, 은하 기사 자두색·연보라")]
        public Color[] effectRamp = new Color[0];

        [Header("키워드 규칙 (테스트 기획 Q6~Q8. 수치는 모두 제안값 TEMP)")]
        public FormKeyword keyword = FormKeyword.None;
        [Tooltip("연성: 모든 공격이 몇 번 더 이어지는지")]
        public int chainEchoes = 1;
        [Tooltip("연성: 이어지는 공격의 피해 비율 (0~1)")]
        [Range(0f, 1f)] public float chainDamage = 0.5f;
        [Tooltip("연성(은하 기사 가지, TEMP 규칙): 이어지는 공격을 맞은편의 분신이 친다")]
        public bool chainMirror;
        [Tooltip("거성: 피해 배율")]
        public float giantDamage = 1.5f;
        [Tooltip("거성: 범위 배율")]
        public float giantArea = 1.3f;
        [Tooltip("거성: 느려지는 배율 (공격 간격, 강공격 뒤 틈, Q 검기 속도, R 검기 속도)")]
        public float giantSlow = 1.35f;

        [Header("다음 진화 갈래")]
        [Tooltip("1단·2단은 2개. 3단은 비워 둔다")]
        public List<CharacterForm> next = new List<CharacterForm>();
    }
}
