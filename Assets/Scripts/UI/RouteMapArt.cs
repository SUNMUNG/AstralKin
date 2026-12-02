using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 갈래 지도 화면의 그림: 노드 종류별 아이콘 (NodeType 순서: 전투, 상점, 보물, 진화, 엘리트, 보스).
    /// Resources/RouteMapArt에서 읽는다. 비어 있으면 색 상자로 대신 그린다.
    /// TEMP (NK 12/2): 픽셀랩으로 뽑은 임시 아이콘이다 (Art/UI/Route).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Route Map Art", fileName = "RouteMapArt")]
    public class RouteMapArt : ScriptableObject
    {
        public Sprite[] nodeIcons = new Sprite[6];

        static RouteMapArt cached;

        public static RouteMapArt Load()
        {
            if (cached == null) cached = Resources.Load<RouteMapArt>("RouteMapArt");
            if (cached == null) cached = CreateInstance<RouteMapArt>();
            return cached;
        }

        public Sprite Icon(Map.NodeType type)
        {
            int i = (int)type;
            return nodeIcons != null && i >= 0 && i < nodeIcons.Length ? nodeIcons[i] : null;
        }
    }
}
