using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 캐릭터 한 명: 처음 형태(1단)와, 이 캐릭터가 될 수 있는 모든 형태 목록.
    /// forms의 순서 번호를 네트워크로 주고받으므로, 출시 뒤에는 목록 중간에 끼워 넣지 말고 끝에 더한다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Character Definition", fileName = "Character")]
    public class CharacterDefinition : ScriptableObject
    {
        public string displayName = "";
        [Tooltip("처음 시작하는 1단 형태")]
        public CharacterForm baseForm;
        [Tooltip("이 캐릭터의 모든 형태 (1단 포함). 진화 갈래에 나오는 형태는 모두 여기에 있어야 한다")]
        public List<CharacterForm> forms = new List<CharacterForm>();

        public int IndexOf(CharacterForm form) => form == null ? -1 : forms.IndexOf(form);

        public CharacterForm FormAt(int index) => index >= 0 && index < forms.Count ? forms[index] : null;
    }
}
