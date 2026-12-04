using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 자리(P1~P4)마다 정해진 색이다. 실루엣, 쓰러짐 표시, 발밑 고리(PlayerVisibility)가 같은 색을 쓴다.
    /// 색은 기획(플레이어가 잘 보이게 하는 방법 1번)에 정해진 값이다. 위험 예고 산호색과 겹치지 않게 골랐다.
    /// </summary>
    public static class PlayerColors
    {
        public const int MaxPlayers = 4;

        static readonly Color[] colors =
        {
            Hex(0x7BBDF2), // P1 하늘
            Hex(0xF0BE55), // P2 금
            Hex(0xC683ED), // P3 연보라
            Hex(0x92E8FA), // P4 민트
        };

        /// <summary>자리 번호(0~3)의 색이다.</summary>
        public static Color Get(int slot) => colors[Mathf.Clamp(slot, 0, MaxPlayers - 1)];

        /// <summary>화면에 보이는 이름이다 (0 → "P1").</summary>
        public static string Label(int slot) => "P" + (Mathf.Clamp(slot, 0, MaxPlayers - 1) + 1);

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
