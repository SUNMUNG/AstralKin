using UnityEngine;

namespace AstralKin.Story
{
    /// <summary>
    /// 이야기 컷신에 쓰는 그림 묶음 (Assets/Art/Story/Resources/StoryArt.asset).
    /// 배경 9장은 12/12 NK 요청으로 PixelLab(create_image_pro, 456×256, 타이틀 배경을 스타일 그림으로)에서 만들었다.
    /// 인물은 새로 그리지 않고 게임에 있는 그림(별의 아이 1단계 그림 묶음, 마을 현자)을 배경 위에 얹는다.
    /// 그림이 비어 있어도 컷신은 글만으로 재생된다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Story Art", fileName = "StoryArt")]
    public class StoryArt : ScriptableObject
    {
        [Header("배경 (456×256)")]
        public Sprite villageNight;
        public Sprite blackHoleSky;
        public Sprite starfall;
        public Sprite observatory;
        public Sprite blackHoleHeart;
        public Sprite villageDawn;
        [Tooltip("빛의 사슬에 묶인 달과 대관측기 (기억 조각 3, 진짜 엔딩)")]
        public Sprite boundMoon;
        [Tooltip("관측소 옥상과 큰 달 (기억 조각 2)")]
        public Sprite rooftop;
        [Tooltip("사슬이 풀린 달 (진짜 엔딩. boundMoon에서 사슬만 지운 그림)")]
        public Sprite freeMoon;

        [Header("인물 (게임에 있는 그림)")]
        [Tooltip("별의 아이 1단계 그림 묶음 (대기 숨쉬기·달리기를 컷신에서 쓴다)")]
        public AstralKin.Player.CharacterAnimSet starChild;
        [Tooltip("마을 현자 (Hub_NPC_Sage)")]
        public Sprite sage;

        static StoryArt cached;

        public static StoryArt Load()
        {
            if (cached == null) cached = Resources.Load<StoryArt>("StoryArt");
            if (cached == null) cached = CreateInstance<StoryArt>(); // 에셋이 없으면 빈 묶음 (글만 나온다)
            return cached;
        }

        public Sprite Background(StoryBg bg)
        {
            switch (bg)
            {
                case StoryBg.VillageNight: return villageNight;
                case StoryBg.BlackHoleSky: return blackHoleSky;
                case StoryBg.Starfall: return starfall;
                case StoryBg.Observatory: return observatory;
                case StoryBg.BlackHoleHeart: return blackHoleHeart;
                case StoryBg.VillageDawn: return villageDawn;
                case StoryBg.BoundMoon: return boundMoon;
                case StoryBg.Rooftop: return rooftop;
                case StoryBg.FreeMoon: return freeMoon;
                default: return null;
            }
        }
    }
}
