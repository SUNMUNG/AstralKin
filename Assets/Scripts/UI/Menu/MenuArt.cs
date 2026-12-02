using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 메뉴 그림 묶음 (타이틀, 일시정지, 옵션 창이 같이 쓴다).
    /// 메뉴는 씬에 놓지 않고 코드로 만들어서, 그림은 Resources/MenuArt 에셋에서 읽는다.
    /// 그림이 비어 있으면 색 상자로 대신 그린다.
    /// TEMP (NK 12/2): 픽셀랩으로 뽑은 그림이다 (Art/UI/Menu). 최종 UI 그림은 SH가 정한다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Menu Art", fileName = "MenuArt")]
    public class MenuArt : ScriptableObject
    {
        [Tooltip("메뉴·옵션 창 (9-slice)")] public Sprite window;
        [Tooltip("버튼 (9-slice)")] public Sprite button;
        [Tooltip("슬라이더 홈 (9-slice)")] public Sprite sliderTrack;
        [Tooltip("슬라이더 손잡이")] public Sprite sliderKnob;
        [Tooltip("체크 상자 (꺼짐)")] public Sprite checkOff;
        [Tooltip("체크 상자 (켜짐)")] public Sprite checkOn;
        [Tooltip("타이틀 이름판")] public Sprite titleBanner;
        [Tooltip("타이틀 배경 (640×360)")] public Sprite titleBackground;

        static MenuArt cached;

        public static MenuArt Load()
        {
            if (cached == null) cached = Resources.Load<MenuArt>("MenuArt");
            if (cached == null) cached = CreateInstance<MenuArt>();
            return cached;
        }
    }
}
