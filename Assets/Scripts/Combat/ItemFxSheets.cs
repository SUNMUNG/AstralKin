using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 아이템 고리 폭발·장판 2차 그림 (12/9, PixelLab 이펙트 도구, 색마다 다른 모양).
    /// 1차(ItemFxArt.Ring/Area = 한 그림을 6색으로 바꾼 '이중 고리'·'밤하늘 웅덩이')를 대신한다.
    /// 그림: Assets/Art/Effects/Items/Resources/ItemFx/fx_ring_*.png, fx_area_*.png (README_FX2_TEMP.md).
    /// 색 이름은 ItemFxArt.ColorName (아이템 색에 가장 가까운 시너지 색)으로 고른다.
    /// SpanPx = 그림 속 효과 범위의 가로 폭(픽셀). 게임 지름에 맞춰 배율을 정한다 (TEMP: 정수배 아님).
    /// </summary>
    public static class ItemFxSheets
    {
        // 고리 폭발 (한 번, 20fps). 불 = 불꽃 고리, 공허 = 붕괴 소용돌이, 별 = 별빛 파편, 태양 = 태양 플레어, 성운 = 성운 개화, 달 = 월광 파편.
        static readonly Dictionary<string, ItemFxArt.Sheet> rings = new Dictionary<string, ItemFxArt.Sheet>
        {
            { "fire",   new ItemFxArt.Sheet("fx_ring_fire",    90,  58, 14, 4, 20f, 44f, 38f,  72f) },
            { "void",   new ItemFxArt.Sheet("fx_ring_void",   161,  79, 16, 4, 20f, 84f, 49f, 124f) },
            { "star",   new ItemFxArt.Sheet("fx_ring_star",   118,  72, 13, 4, 20f, 59f, 48f, 100f) },
            { "sun",    new ItemFxArt.Sheet("fx_ring_sun",     81,  68, 12, 4, 20f, 38f, 40f,  70f) },
            { "nebula", new ItemFxArt.Sheet("fx_ring_nebula", 103,  66, 16, 4, 20f, 47f, 46f,  90f) },
            { "moon",   new ItemFxArt.Sheet("fx_ring_moon",   104,  80, 16, 4, 20f, 64f, 52f,  90f) },
        };

        // 장판 (반복). 불 = 타오르는 불씨 밭, 공허 = 블랙홀 강착 원반, 성운 = 소용돌이 가스, 태양 = 도는 햇빛 알갱이, 달 = 은빛 오로라 안개.
        // 별 색 장판은 쓰는 곳이 없어 태양 그림을 같이 쓴다.
        static readonly Dictionary<string, ItemFxArt.Sheet> areas = new Dictionary<string, ItemFxArt.Sheet>
        {
            { "fire",   new ItemFxArt.Sheet("fx_area_fire",    43,  38, 16, 4, 16f, 21f, 27f,  40f) },
            { "void",   new ItemFxArt.Sheet("fx_area_void",   134, 104, 16, 4, 12f, 68f, 54f, 120f) },
            { "nebula", new ItemFxArt.Sheet("fx_area_nebula",  72,  37, 16, 4, 16f, 36f, 20f,  70f) },
            { "sun",    new ItemFxArt.Sheet("fx_area_sun",     67,  32, 16, 4, 16f, 33f, 18f,  56f) },
            { "moon",   new ItemFxArt.Sheet("fx_area_moon",    48,  28, 16, 4, 16f, 24f, 16f,  46f) },
        };

        public static ItemFxArt.Sheet Ring(Color c) => rings[ItemFxArt.ColorName(c)];

        public static ItemFxArt.Sheet Area(Color c)
        {
            string name = ItemFxArt.ColorName(c);
            return areas.TryGetValue(name, out var s) ? s : areas["sun"];
        }
    }
}
