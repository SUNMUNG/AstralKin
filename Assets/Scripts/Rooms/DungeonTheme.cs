using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 던전 테마 하나: 이름, 바닥·벽 Wang 타일 (픽셀랩 타일셋), 바닥에 흩뿌리는 소품, 바닥 무늬·그림자 설정.
    /// DungeonSkin이 방(Room)의 벽·장애물 모양대로 이 타일을 칠한다.
    /// 타일은 꼭짓점 네 개(NW NE SW SE)의 땅 종류로 고른다: l = 바닥(걷는 곳), u = 벽 윗면, t = 벽 앞면(절벽).
    /// 그림 (SH 12/6): 별의 아이 기준으로 다시 뽑은 픽셀랩 타일셋 (Art/Tiles/Dungeon, 원본·만드는 법은 Docs/Tiles/DungeonTiles_v2.md).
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

        /// <summary>바닥 무늬 타일 하나: 꼭짓점 네 개(NW NE SW SE)가 l = 기본 바닥, u = 무늬.</summary>
        [Serializable]
        public class PatchTile
        {
            [Tooltip("꼭짓점 NW NE SW SE (l 기본 바닥 / u 무늬)")]
            public string corners = "llll";
            public TileBase tile;
        }

        /// <summary>방 꾸미기 그림 하나와 그 둘레에 까는 은은한 빛.</summary>
        [Serializable]
        public class DressingItem
        {
            public Sprite sprite;
            [Tooltip("빛 색 (알파가 진하기, 0이면 빛 없음)")]
            public Color glow = new Color(0f, 0f, 0f, 0f);
            [Tooltip("빛 반지름 (유닛)")]
            public float glowRadius = 1f;
            [Tooltip("빛 가운데 위치 (그림 발밑 기준, 유닛)")]
            public Vector2 glowOffset = new Vector2(0f, 0.3f);
            [Tooltip("분위기 조명: 이 그림이 둘레를 밝히는 빛 색 (알파가 세기, 0이면 빛 없음). 그림의 빛나는 픽셀 색에서 뽑았다")]
            public Color light = new Color(0f, 0f, 0f, 0f);
            [Tooltip("분위기 조명: 빛이 닿는 반지름 (유닛)")]
            public float lightRadius = 4f;
            [Tooltip("분위기 조명: 빛 가운데 위치 (그림 발밑 기준, 유닛). 그림의 빛나는 부분 한가운데")]
            public Vector2 lightOffset = new Vector2(0f, 0.8f);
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

        [Header("바닥 다듬기")]
        [Tooltip("바닥 무늬(두 번째 바닥) Wang 타일 16장. 비어 있으면 무늬를 깔지 않는다")]
        public PatchTile[] patchTiles = new PatchTile[0];
        [Tooltip("화면 한 장 넓이에 놓는 바닥 무늬 덩어리 수")]
        public float patchesPerScreen = 5f;
        [Tooltip("좌우가 같은 모양인 타일(긴 벽 앞면, 넓은 바닥)을 칸마다 무작위로 뒤집어 같은 무늬 반복을 줄인다")]
        public bool mirrorTiles = true;
        [Tooltip("벽 바로 아래 바닥에 까는 그림자 진하기 (0이면 없음)")]
        [Range(0f, 1f)] public float wallShadow = 0.45f;
        [Tooltip("그림자 띠를 올리는 픽셀 수. 벽 앞면 타일 아래쪽에 그려진 바닥 줄 수와 같게 둔다 (타일셋마다 다름)")]
        [Range(0, 16)] public int wallShadowLiftPx = 4;

        [Header("방 꾸미기 (SH 12/6, 비어 있으면 안 쓴다)")]
        [Tooltip("방마다 아래 목록에서 이 비율만큼만 골라 써서, 같은 맵이라도 방마다 분위기가 다르게 한다")]
        [Range(0.2f, 1f)] public float roomPickFraction = 0.5f;
        [Tooltip("중간 크기 소품 (40~56픽셀, 충돌 없음, 발밑 그림자)")]
        public DressingItem[] midProps = new DressingItem[0];
        public float midPropsPerScreen = 4f;
        [Tooltip("큰 장식물 (70~90픽셀). 장애물 일부를 벽 덩어리 대신 이 그림으로 그린다. 충돌은 장애물 그대로")]
        public DressingItem[] landmarks = new DressingItem[0];
        [Range(0f, 1f)] public float landmarkObstacleChance = 0.5f;
        [Tooltip("위쪽 벽 앞면에 거는 장식 (아래쪽 끝이 벽 앞면 아래에 오게 건다)")]
        public DressingItem[] wallHangings = new DressingItem[0];
        public float wallHangingsPerScreen = 4f;
        [Tooltip("바닥에 납작하게 까는 무늬 (룬, 꽃잎, 돌길). 소품보다 아래에 그린다")]
        public Sprite[] decals = new Sprite[0];
        public float decalsPerScreen = 2f;

        [Header("분위기 조명 (SH 12/8). 맵 바닥·벽·소품에만 걸린다. 캐릭터·적·예고 표시는 그대로")]
        [Tooltip("끄면 이 맵은 조명 없이 예전처럼 그린다")]
        public bool moodLighting = true;
        [Tooltip("빛이 안 닿는 곳의 밝기 (원래 그림에 곱하는 색, 0.6쯤이 '중간 세기'). 맵 분위기 색을 살짝 섞는다")]
        public Color moodAmbient = new Color(0.57f, 0.60f, 0.72f, 1f);
        [Tooltip("이 맵의 모든 소품 빛에 곱하는 색. 바닥 색이 빛에 씻겨 회색이 되는 맵은 따뜻한 쪽으로 준다")]
        public Color moodLightTint = Color.white;
        [Tooltip("스스로 빛나는 픽셀로 보는 밝기 범위 (x부터 조금씩, y 이상은 전혀 어두워지지 않음). 용암·수정·금테가 조명에 죽지 않게")]
        public Vector2 moodEmissive = new Vector2(0.62f, 0.85f);
        [Tooltip("스스로 빛나는 픽셀의 최소 채도. 밝지만 빛나지는 않는 회색 돌·흰 바위는 어두워지게")]
        [Range(0f, 1f)] public float moodEmissiveSaturation = 0.2f;

        [Header("떠다니는 빛 입자 (반딧불, 재, 별가루). 0이면 없음")]
        public float motesPerScreen = 0f;
        public Color moteColor = new Color(0.85f, 1f, 0.6f, 0.9f);
        [Tooltip("입자가 제자리에서 떠도는 정도 (유닛/초)")]
        public float moteDrift = 0.25f;
        [Tooltip("입자가 한 방향으로 흘러가는 속도 (유닛/초). 재 날림·빨려 드는 별가루용")]
        public Vector2 moteWind = Vector2.zero;
    }
}
