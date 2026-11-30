using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 캐릭터 형태 하나 (예: 1단 기본형, 2단 A). 캐릭터 한 명은 형태 15개로 이루어진다.
    /// 스탯과 기본 공격·강공격·Q·E·R 수치는 config에, 그림은 animSet에 담는다.
    /// next에는 이 형태에서 진화할 수 있는 다음 갈래를 넣는다 (보통 2개, 히든은 1개).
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

        [Header("다음 진화 갈래")]
        [Tooltip("보통 2개. 히든으로 이어지는 형태는 1개")]
        public List<CharacterForm> next = new List<CharacterForm>();
    }
}
