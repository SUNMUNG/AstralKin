using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 자리(P1~P4)마다 정해진 색이다. 실루엣, 쓰러짐 표시, 발밑 고리(PlayerVisibility)가 같은 색을 쓴다.
    /// 색은 기획(플레이어가 잘 보이게 하는 방법 1번)에 정해진 값이다. 위험 예고 산호색과 겹치지 않게 골랐다.
    /// 12/4 SH 결정: P1을 하늘 #7BBDF2에서 은백 #E6ECF7로 바꿨다. 하늘색은 1맵 푸른 바닥(#264969)과 색상이 거의 같아
    /// (색상 차이 약 2°) 발밑 고리·실루엣이 바닥에 묻혔다. 산호 계열은 위험 예고(적 위험 장판, 지도 위험 표시)와 겹쳐 피했다.
    /// </summary>
    public static class PlayerColors
    {
        public const int MaxPlayers = 4;

        static readonly Color[] colors =
        {
            Hex(0xE6ECF7), // P1 은백 (기획 1번 값 하늘 #7BBDF2에서 변경, 위 설명)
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
