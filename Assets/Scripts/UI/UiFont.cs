using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// UI 공용 글꼴: 픽셀 한글 글꼴 Galmuri (SIL OFL 1.1, Assets/Art/UI/Fonts/OFL_Galmuri.md).
    /// 게임 화면(640×360) 픽셀 기준 크기로만 쓴다: 본문 12(Galmuri11), 작은 글 10(Galmuri9).
    /// 캔버스가 정수 배율로 커지므로 글자도 번지지 않고 딱 맞게 그려진다.
    /// 글꼴 파일이 없으면 Unity 기본 글꼴로 대신한다.
    /// </summary>
    public static class UiFont
    {
        public const int Body = 12;
        public const int Small = 10;

        static Font regular, bold, small, fallback;

        /// <summary>본문 글꼴 (12px).</summary>
        public static Font Regular => regular != null ? regular : regular = Load("Galmuri11");
        /// <summary>굵은 본문 글꼴 (12px): 제목, 쿨타임 숫자.</summary>
        public static Font Bold => bold != null ? bold : bold = Load("Galmuri11-Bold");
        /// <summary>작은 글꼴 (10px): 이름, 체력 숫자, 안내.</summary>
        public static Font SmallFont => small != null ? small : small = Load("Galmuri9");

        static Font Load(string name)
        {
            var f = Resources.Load<Font>(name);
            if (f != null) return f;
            Debug.LogWarning($"[UiFont] {name} 글꼴을 못 찾아 기본 글꼴을 씁니다");
            return fallback != null ? fallback : fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>크기에 맞는 글꼴 (10 이하 = 작은 글꼴, 그 밖 = 본문).</summary>
        public static Font For(int size, bool boldFace = false) =>
            size <= Small ? SmallFont : boldFace ? Bold : Regular;
    }
}
