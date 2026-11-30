using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Shared
{
    // 두 사람(SH·NK)이 같이 쓰는 약속: 진화의 방에서 갈래를 고르는 화면.
    // 고르는 로직(어떤 갈래가 나오는지, 고르면 무엇이 바뀌는지)은 NK 쪽 EvolutionRoom이 맡고,
    // 화면(UI)은 이 인터페이스만 구현하면 무엇으로 만들어도 된다.

    /// <summary>선택 화면에 보여 줄 갈래 하나.</summary>
    public struct EvolutionOption
    {
        /// <summary>형태 이름.</summary>
        public string Title;
        /// <summary>무엇이 달라지는지 설명 (여러 줄 가능).</summary>
        public string Description;
        /// <summary>미리 보기 그림 (없을 수 있음).</summary>
        public Sprite Preview;
        /// <summary>미리 보기 그림에 입힐 색 (그림이 임시일 때 구분용).</summary>
        public Color Tint;
        /// <summary>히든 진화인지.</summary>
        public bool IsHidden;
    }

    /// <summary>진화 갈래를 고르는 화면.</summary>
    public interface IEvolutionChoiceView
    {
        /// <summary>화면이 떠 있는지.</summary>
        bool IsOpen { get; }

        /// <summary>갈래를 보여 주고, 플레이어가 고르면 onChosen(고른 번호, 0부터)을 한 번 부른다.</summary>
        void Show(string header, IReadOnlyList<EvolutionOption> options, Action<int> onChosen);

        /// <summary>화면을 닫는다 (고르지 않고 닫힐 때도 부른다).</summary>
        void Hide();
    }

    /// <summary>지금 쓰는 선택 화면. 화면 쪽(UI)이 켜질 때 여기에 자신을 넣는다.</summary>
    public static class EvolutionChoiceUI
    {
        public static IEvolutionChoiceView View;
    }
}
