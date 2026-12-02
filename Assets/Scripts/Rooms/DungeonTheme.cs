using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 던전 테마 하나: 이름, 바닥·벽 Wang 타일 (픽셀랩 타일셋), 바닥에 흩뿌리는 소품.
    /// DungeonSkin이 방(Room)의 벽·장애물 모양대로 이 타일을 칠한다.
    /// 타일은 꼭짓점 네 개(NW NE SW SE)의 땅 종류로 고른다: l = 바닥(걷는 곳), u = 벽 윗면, t = 벽 앞면(절벽).
    /// TEMP (NK 12/2): 그림은 픽셀랩으로 뽑은 임시 그림이다 (Art/Tiles/Dungeon). 최종 타일은 SH가 정한다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Dungeon Theme", fileName = "DungeonTheme")]
    public class DungeonTheme : ScriptableObject
    {
        [Serializable]
        public class WangTile
        {
            [Tooltip("꼭짓점 땅 종류 NW NE SW SE (l 바닥 / u 벽 / t 벽 앞면)")]
            public string corners = "llll";
            [Tooltip("주변 4×4 꼭짓점 (위 줄부터, 0 바닥 1 벽 2 앞면 255 상관없음). 비어 있으면 꼭짓점만 본다")]
            public int[] pattern = new int[0];
            public TileBase tile;
        }

        public string displayName = "";
        [Tooltip("지도 화면에 쓰는 짧은 이름")]
        public string shortName = "";
        [Tooltip("지도 화면 이름 색")]
        public Color mapColor = Color.white;
        [Tooltip("땅 전체에 곱하는 색 (밝기 맞추기용)")]
        public Color groundTint = Color.white;
        public WangTile[] tiles = new WangTile[0];
        [Tooltip("바닥에 흩뿌리는 소품 (충돌 없음)")]
        public Sprite[] decor = new Sprite[0];
        [Tooltip("화면 한 장 넓이에 놓는 소품 수")]
        public float decorPerScreen = 5f;
    }
}
