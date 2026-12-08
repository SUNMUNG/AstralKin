using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 메뉴 그림 묶음 (타이틀, 참가, 일시정지, 옵션 창이 같이 쓴다).
    /// 메뉴는 씬에 놓지 않고 코드로 만들어서, 그림은 Resources/MenuArt 에셋에서 읽는다.
    /// 그림이 비어 있으면 색 상자로 대신 그린다.
    /// 12/8 SH: 모든 창·버튼은 'C 금빛 장식' 시안, 타이틀 메인메뉴는 같은 그림에 배치만 'A'(왼쪽 목록)로 바꿨다 (Art/UI/Menu/Gold, 코드로 찍은 그림).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Menu Art", fileName = "MenuArt")]
    public class MenuArt : ScriptableObject
    {
        [Header("창")]
        [Tooltip("메뉴·옵션 창 (9-slice, 보석 모서리)")] public Sprite window;
        [Tooltip("창 안쪽에 깔리는 별 무늬 (Tiled)")] public Sprite windowStars;
        [Tooltip("창 제목 리본 (가로 9-slice)")] public Sprite ribbon;
        [Tooltip("구분 점선 (Tiled, 1px 높이)")] public Sprite dotLine;

        [Header("버튼")]
        [Tooltip("버튼 보통 (9-slice)")] public Sprite button;
        [Tooltip("버튼 고른 상태 (마우스를 올림)")] public Sprite buttonHover;
        [Tooltip("버튼 누름")] public Sprite buttonPressed;
        [Tooltip("버튼 못 누름")] public Sprite buttonDisabled;
        [Tooltip("탭 보통 (9-slice)")] public Sprite tab;
        [Tooltip("탭 고름")] public Sprite tabOn;
        [Tooltip("고르기 화살표 왼쪽")] public Sprite arrowLeft;
        [Tooltip("고르기 화살표 오른쪽")] public Sprite arrowRight;

        [Header("조작")]
        [Tooltip("슬라이더 홈 (9-slice)")] public Sprite sliderTrack;
        [Tooltip("슬라이더 손잡이")] public Sprite sliderKnob;
        [Tooltip("켜고 끄기 (꺼짐)")] public Sprite checkOff;
        [Tooltip("켜고 끄기 (켜짐)")] public Sprite checkOn;
        [Tooltip("글 입력 칸 (9-slice)")] public Sprite field;

        [Header("게임 안 화면 (12/8 금빛 장식 2차)")]
        [Tooltip("아이템 칸 보통 (9-slice, 주황 테)")] public Sprite slot;
        [Tooltip("아이템 칸 고름 (금테 + 보라)")] public Sprite slotOn;
        [Tooltip("빈 칸 (어두운 테)")] public Sprite slotEmpty;
        [Tooltip("궤도 입구 칸 (금테 + 노란 점선)")] public Sprite slotGate;
        [Tooltip("HUD·작은 판 (9-slice, 보석 점 모서리)")] public Sprite plate;
        [Tooltip("작은 판, 보석 없음 (이름판·게이지)")] public Sprite platePlain;
        [Tooltip("알림판·툴팁·문 표시 (깎은 모서리, 9-slice)")] public Sprite toast;
        [Tooltip("키 모양 (F, 1~4, Q·E·R 글자는 코드가 쓴다)")] public Sprite key;

        [Header("아이콘 12×12 (12/8 SH, 코드로 그린 TEMP. 최종 그림이 나오면 바꿔 끼운다)")]
        [Tooltip("특수 시너지 순서: 별, 달, 오로라, 성운, 태양, 공허")] public Sprite[] synergyIcons = new Sprite[6];
        [Tooltip("일반 시너지(줄기) 순서: 혜성, 초신성, 별자리, 중력, 쌍성, 북극성 (줄기 0~5)")] public Sprite[] spokeIcons = new Sprite[6];
        [Tooltip("판 재화 16×16 (12/8 PixelLab)")] public Sprite coinIcon;
        [Tooltip("별빛 (영구 화폐) 16×16 (12/8 PixelLab)")] public Sprite starlightIcon;
        [Tooltip("지도에서 지금 있는 곳")] public Sprite hereIcon;

        public Sprite SynergyIcon(int i) => synergyIcons != null && i >= 0 && i < synergyIcons.Length ? synergyIcons[i] : null;
        public Sprite SpokeIcon(int i) => spokeIcons != null && i >= 0 && i < spokeIcons.Length ? spokeIcons[i] : null;

        [Header("작은 장식 (흰색, 코드에서 색을 입힌다)")]
        [Tooltip("별 반짝이 7×7")] public Sprite spark;
        [Tooltip("별 반짝이 3×3")] public Sprite sparkSmall;
        [Tooltip("보석 마름모 5×5")] public Sprite gem;

        [Header("타이틀 (C 금빛 장식, A 배치)")]
        [Tooltip("타이틀 배경 (640×360)")] public Sprite titleBackground;
        [Tooltip("게임 이름 그림. 비어 있으면 글자로 쓴다. TEMP: 가제")] public Sprite titleLogo;
        [Tooltip("왼쪽 어둡게 (가로 그라데이션, 늘려 쓴다)")] public Sprite titleShadeLeft;
        [Tooltip("아래 어둡게 (세로 그라데이션, 늘려 쓴다)")] public Sprite titleShadeBottom;

        static MenuArt cached;

        public static MenuArt Load()
        {
            if (cached == null) cached = Resources.Load<MenuArt>("MenuArt");
            if (cached == null) cached = CreateInstance<MenuArt>();
            return cached;
        }
    }
}
