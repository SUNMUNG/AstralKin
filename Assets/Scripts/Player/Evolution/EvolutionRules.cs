using System;
using System.Collections.Generic;

namespace AstralKin.Player
{
    /// <summary>궤도 인벤토리의 고리. 진화 단계에 따라 안쪽 고리가 열린다 (인벤토리는 5단계에서 연결).</summary>
    public enum OrbitRing
    {
        /// <summary>바깥 (1단부터 열림)</summary>
        Outer = 0,
        /// <summary>중간 (2단)</summary>
        Middle = 1,
        /// <summary>안쪽 (3단)</summary>
        Inner = 2,
        /// <summary>가장 안쪽 (12/2 고리를 4겹으로 늘리며 추가. 바깥·중간·안쪽과 같이 처음부터 쓸 수 있다)</summary>
        Innermost = 3,
        /// <summary>가운데 핵 (히든 4단)</summary>
        Core = 4
    }

    /// <summary>진화의 방에 들어갔을 때 무슨 방이 되는지.</summary>
    public enum EvolutionRoomKind
    {
        /// <summary>보통 진화 (두 갈래 중 하나)</summary>
        Evolve,
        /// <summary>히든 진화</summary>
        HiddenEvolve,
        /// <summary>진화 대신 보상</summary>
        Reward
    }

    /// <summary>
    /// 층별 진화 규칙 (기획서):
    /// 1층 1단→2단, 2층 2단→3단, 3·4층은 진화의 돌이 있고 해금돼 있으면 히든 진화, 아니면 보상 방, 5층은 보상 방.
    /// </summary>
    public static class EvolutionRules
    {
        // TEMP: 진화의 돌과 히든 해금은 9단계에서 만든다. 그때 아래 세 곳에 실제 함수를 넣는다.
        /// <summary>이 플레이어가 진화의 돌을 가지고 있는지.</summary>
        public static Func<PlayerForm, bool> HasEvolutionStone = _ => false;
        /// <summary>이 히든 형태가 거점에서 해금돼 있는지 (해금 화면은 SH).</summary>
        public static Func<CharacterForm, bool> IsHiddenUnlocked = _ => false;
        /// <summary>히든 진화를 했을 때 진화의 돌을 하나 쓴다.</summary>
        public static Action<PlayerForm> ConsumeEvolutionStone = _ => { };

        /// <summary>층 번호(1~5)와 조건으로 방 종류를 정한다.</summary>
        public static EvolutionRoomKind KindFor(int floor, bool hasStone, bool anyHiddenUnlocked)
        {
            if (floor <= 2) return EvolutionRoomKind.Evolve;
            if (floor <= 4) return hasStone && anyHiddenUnlocked ? EvolutionRoomKind.HiddenEvolve : EvolutionRoomKind.Reward;
            return EvolutionRoomKind.Reward;
        }

        /// <summary>
        /// 이 플레이어가 이 층의 진화의 방에서 고를 수 있는 갈래를 options에 담고, 방 종류를 돌려준다.
        /// 고를 갈래가 하나도 없으면 보상 방이 된다.
        /// </summary>
        public static EvolutionRoomKind OptionsFor(PlayerForm player, int floor, List<CharacterForm> options)
        {
            options.Clear();
            var current = player != null ? player.Current : null;
            if (current == null) return EvolutionRoomKind.Reward;

            bool anyHiddenUnlocked = false;
            foreach (var f in current.next)
                if (f != null && f.isHidden && IsHiddenUnlocked(f)) { anyHiddenUnlocked = true; break; }

            var kind = KindFor(floor, HasEvolutionStone(player), anyHiddenUnlocked);
            if (kind == EvolutionRoomKind.Reward) return kind;

            foreach (var f in current.next)
            {
                if (f == null) continue;
                if (kind == EvolutionRoomKind.Evolve && !f.isHidden) options.Add(f);
                else if (kind == EvolutionRoomKind.HiddenEvolve && f.isHidden && IsHiddenUnlocked(f)) options.Add(f);
            }
            return options.Count > 0 ? kind : EvolutionRoomKind.Reward;
        }

        /// <summary>형태에 따라 열려 있는 가장 안쪽 궤도 (기획서: 2단 중간, 3단 안쪽, 히든 4단 핵).</summary>
        public static OrbitRing OrbitFor(CharacterForm form)
        {
            if (form == null) return OrbitRing.Outer;
            if (form.tier >= 4 && form.isHidden) return OrbitRing.Core;
            if (form.tier >= 3) return OrbitRing.Inner;
            if (form.tier >= 2) return OrbitRing.Middle;
            return OrbitRing.Outer;
        }
    }
}
