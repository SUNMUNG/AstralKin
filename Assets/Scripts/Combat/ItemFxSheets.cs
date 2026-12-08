using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 아이템 고리 폭발·장판 2차 그림 (12/9, PixelLab 이펙트 도구, 색마다 다른 모양).
    /// 1차(ItemFxArt.Ring/Area = 한 그림을 6색으로 바꾼 '이중 고리'·'밤하늘 웅덩이')를 대신한다.
    /// 그림: Assets/Art/Effects/Items/Resources/ItemFx/fx_ring_*_g/_a.png, fx_area_*.png (README_FX2_TEMP.md).
    /// 색 이름은 ItemFxArt.ColorName (아이템 색에 가장 가까운 시너지 색)으로 고른다.
    /// SpanPx = 그림 속 범위 경계의 가로 지름(픽셀, 2R). 게임 지름에 맞춰 배율을 정한다 (TEMP: 정수배 아님).
    /// </summary>
    public static class ItemFxSheets
    {
        /// <summary>고리 폭발 한 벌 = 바닥 장(캐릭터 아래) + 위 장(캐릭터 위). 두 장은 같은 배율·같은 시각에 함께 재생한다.</summary>
        public struct RingPair
        {
            public ItemFxArt.Sheet Ground, Air;
            public RingPair(ItemFxArt.Sheet ground, ItemFxArt.Sheet air) { Ground = ground; Air = air; }
        }

        // 고리 폭발 (한 번, 20fps). 불 = 불꽃 고리, 공허 = 붕괴 소용돌이, 별 = 별빛 파편, 태양 = 태양 플레어, 성운 = 성운 개화, 달 = 월광 파편.
        // 12/9 v3: 피해 범위 경계(1px 테두리)를 반지름 R에 정확히 그렸다. SpanPx = 2R 이라 게임 지름과 테두리가 딱 맞는다.
        // _g = 범위 경계·그을음·바닥으로 퍼지는 부분 (캐릭터 아래 -30990), _a = 위로 튀는 불티·파편 (캐릭터 위 5000).
        static readonly Dictionary<string, RingPair> rings = new Dictionary<string, RingPair>
        {
            { "fire",   new RingPair(new ItemFxArt.Sheet("fx_ring_fire_g",    87, 59, 14, 4, 20f, 44f, 38f,  72f),
                                     new ItemFxArt.Sheet("fx_ring_fire_a",    84, 51, 11, 4, 20f, 38f, 31f,  72f)) },
            { "void",   new RingPair(new ItemFxArt.Sheet("fx_ring_void_g",   135, 73, 16, 4, 20f, 68f, 42f, 120f),
                                     new ItemFxArt.Sheet("fx_ring_void_a",   161, 76, 14, 4, 20f, 84f, 49f, 120f)) },
            { "star",   new RingPair(new ItemFxArt.Sheet("fx_ring_star_g",   100, 58, 13, 4, 20f, 50f, 34f,  88f),
                                     new ItemFxArt.Sheet("fx_ring_star_a",    60, 33, 13, 4, 20f, 35f, 24f,  88f)) },
            { "sun",    new RingPair(new ItemFxArt.Sheet("fx_ring_sun_g",     84, 68, 13, 4, 20f, 42f, 40f,  72f),
                                     new ItemFxArt.Sheet("fx_ring_sun_a",     66, 36, 12, 4, 20f, 32f, 23f,  72f)) },
            { "nebula", new RingPair(new ItemFxArt.Sheet("fx_ring_nebula_g",  93, 62, 14, 4, 20f, 47f, 38f,  80f),
                                     new ItemFxArt.Sheet("fx_ring_nebula_a",  76, 34, 16, 4, 20f, 31f, 23f,  80f)) },
            { "moon",   new RingPair(new ItemFxArt.Sheet("fx_ring_moon_g",    93, 80, 14, 4, 20f, 47f, 52f,  80f),
                                     new ItemFxArt.Sheet("fx_ring_moon_a",    77, 43, 16, 4, 20f, 47f, 26f,  80f)) },
        };

        // 장판 (반복). 불 = 타오르는 불씨 밭, 공허 = 블랙홀 강착 원반, 성운 = 소용돌이 가스, 태양 = 도는 햇빛 알갱이, 달 = 은빛 오로라 안개.
        // 별 색 장판은 쓰는 곳이 없어 태양 그림을 같이 쓴다.
        // 12/9 v3: 장판 둘레에 늘 보이는 1px 범위 경계를 넣었다. SpanPx = 2R (경계 지름).
        static readonly Dictionary<string, ItemFxArt.Sheet> areas = new Dictionary<string, ItemFxArt.Sheet>
        {
            { "fire",   new ItemFxArt.Sheet("fx_area_fire",    48,  39, 16, 4, 16f, 24f, 27f,  40f) },
            { "void",   new ItemFxArt.Sheet("fx_area_void",   134, 104, 16, 4, 12f, 68f, 54f, 120f) },
            { "nebula", new ItemFxArt.Sheet("fx_area_nebula",  76,  38, 16, 4, 16f, 38f, 20f,  68f) },
            { "sun",    new ItemFxArt.Sheet("fx_area_sun",     67,  34, 16, 4, 16f, 33f, 18f,  56f) },
            { "moon",   new ItemFxArt.Sheet("fx_area_moon",    52,  29, 16, 4, 16f, 26f, 16f,  44f) },
        };

        public static RingPair Ring(Color c) => rings[ItemFxArt.ColorName(c)];

        public static ItemFxArt.Sheet Area(Color c)
        {
            string name = ItemFxArt.ColorName(c);
            return areas.TryGetValue(name, out var s) ? s : areas["sun"];
        }
    }
}
