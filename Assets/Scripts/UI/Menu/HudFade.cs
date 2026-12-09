using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 '접근성 > HUD 진하기'를 따로 된 HUD 조각(미니맵, 소모품 칸)에도 건다 (12/9).
    /// 붙인 오브젝트에 CanvasGroup을 달고 매 프레임 진하기를 맞춘다. 클릭은 그대로 받는다.
    /// </summary>
    public class HudFade : MonoBehaviour
    {
        CanvasGroup group;

        public static void Add(GameObject go)
        {
            if (go != null && go.GetComponent<HudFade>() == null) go.AddComponent<HudFade>();
        }

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }

        void LateUpdate()
        {
            float a = GameSettings.HudOpacity;
            if (!Mathf.Approximately(group.alpha, a)) group.alpha = a;
        }
    }
}
