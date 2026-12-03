using System;
using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 히든 진화 해금 (테스트 기획 Q27): 형태마다 조건을 달성하면 열린다.
    /// 12/3 최종 기획서: 히든은 별개의 직업 4종으로 바뀌었고 아직 정해지지 않았다. 그래서 지금은 히든 형태가 하나도 없어
    /// 아래 코드는 아무 일도 하지 않는다. 히든 직업과 3·4맵 히든 맵을 만들 때 조건과 함께 다시 만든다.
    /// 틀(16-3 제안): 히든 4단은 "그 3단 형태로 3맵 보스 잡기", 히든 5단은 "그 4단 형태로 4맵 보스 잡기".
    /// 해금은 계정에 남는다 (세이브가 Names를 저장하고 Load로 되돌린다). 형태는 에셋 파일 이름으로 기억한다.
    /// 진화의 방은 진화의 돌이 있고, 다음 히든 형태가 해금돼 있을 때만 히든 진화를 보여 준다 (EvolutionRules).
    /// </summary>
    public static class HiddenUnlocks
    {
        static readonly HashSet<string> unlocked = new HashSet<string>();

        /// <summary>해금이 바뀌었을 때 (세이브가 듣는다).</summary>
        public static event Action Changed;

        public static IReadOnlyCollection<string> Names => unlocked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            unlocked.Clear();
            EvolutionRules.IsHiddenUnlocked = IsUnlocked;
        }

        public static bool IsUnlocked(CharacterForm form) => form != null && unlocked.Contains(form.name);

        /// <summary>저장된 해금 목록으로 바꾼다 (세이브를 읽을 때).</summary>
        public static void Load(IEnumerable<string> names)
        {
            unlocked.Clear();
            if (names != null) foreach (var n in names) if (!string.IsNullOrEmpty(n)) unlocked.Add(n);
        }

        public static bool Unlock(CharacterForm form)
        {
            if (form == null || !form.isHidden || !unlocked.Add(form.name)) return false;
            Notice.Show($"히든 진화 해금: {form.displayName}", 5f);
            Changed?.Invoke();
            return true;
        }

        /// <summary>시험용: 이 캐릭터의 히든 형태를 모두 연다.</summary>
        public static void UnlockAll(CharacterDefinition character)
        {
            if (character == null) return;
            foreach (var f in character.forms) Unlock(f);
        }

        /// <summary>
        /// 그 맵(1~5)의 보스를 잡았을 때 모든 PC에서 부른다: 이 PC의 플레이어가 지금 형태로 조건을 채웠으면 다음 히든 형태가 열린다.
        /// </summary>
        public static void OnBossDefeated(int floor)
        {
            var me = PlayerNetwork.LocalPlayer;
            var form = me != null && me.Form != null ? me.Form.Current : null;
            if (form == null) return;
            bool ok = (form.tier == 3 && floor >= 3) || (form.tier == 4 && form.isHidden && floor >= 4);
            if (!ok) return;
            foreach (var next in form.next)
                if (next != null && next.isHidden) Unlock(next);
        }
    }
}
