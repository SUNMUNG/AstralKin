using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 12/12: 화면이 16:9보다 넓으면(울트라와이드 등) 한 화면 방 옆으로 옆방이 보인다 (ScreenFit).
    /// 지금 방 밖을 밤하늘 색으로 어둡게 덮어서 지금 방이 어디까지인지 알 수 있게 한다. 옆방은 흐릿하게 비친다.
    /// 월드 그림(조명) 영향을 받지 않게 화면 맨 뒤의 오버레이 캔버스(HUD·메뉴보다 아래)에 네 장의 판으로 그린다.
    /// RoomCamera가 매 프레임 덮지 않을 범위(지금 방, 옆방으로 미끄러지는 동안은 두 방을 합친 범위)를 넘겨 준다.
    /// </summary>
    public static class RoomOutsideShade
    {
        /// <summary>덮는 색 (카메라 바탕색과 같은 밤하늘 남색). 진하기는 TEMP: 기획서에 없음.</summary>
        public static Color ShadeColor = new Color32(6, 7, 44, 255);
        /// <summary>0 = 옆방이 그대로 보임, 1 = 완전히 가림. TEMP</summary>
        public static float Opacity = 0.7f;

        static Canvas canvas;
        static readonly RectTransform[] sides = new RectTransform[4];
        static readonly Image[] images = new Image[4];

        /// <summary>world 범위 밖을 덮는다. 범위 밖이 화면에 없으면 판들이 화면 밖으로 나가 안 보인다.</summary>
        public static void Show(Camera cam, Rect world)
        {
            if (cam == null || Opacity <= 0f) { Hide(); return; }
            Ensure();
            if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);

            Vector3 a = cam.WorldToScreenPoint(new Vector3(world.xMin, world.yMin, 0f));
            Vector3 b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.yMax, 0f));
            float x0 = Mathf.Round(Mathf.Min(a.x, b.x)), x1 = Mathf.Round(Mathf.Max(a.x, b.x));
            float y0 = Mathf.Round(Mathf.Min(a.y, b.y)), y1 = Mathf.Round(Mathf.Max(a.y, b.y));
            float w = Screen.width, h = Screen.height;
            // 왼쪽·오른쪽은 위아래 끝까지, 위·아래는 방 폭만큼
            Place(0, 0f, 0f, Mathf.Max(0f, x0), h);
            Place(1, x1, 0f, Mathf.Max(0f, w - x1), h);
            Place(2, x0, 0f, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y0));
            Place(3, x0, y1, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, h - y1));

            var c = ShadeColor;
            c.a = Mathf.Clamp01(Opacity);
            for (int i = 0; i < 4; i++) if (images[i].color != c) images[i].color = c;
        }

        public static void Hide()
        {
            if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
        }

        static void Place(int i, float x, float y, float w, float h)
        {
            var rt = sides[i];
            var pos = new Vector2(x, y);
            var size = new Vector2(w, h);
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
        }

        static void Ensure()
        {
            if (canvas != null) return;
            // 지금 씬에 만든다. 씬이 바뀌면 같이 사라지고 다음에 다시 만든다.
            var go = new GameObject("RoomOutsideShade");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100; // 월드 바로 위, 모든 HUD·메뉴(0 이상) 아래
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f; // 화면 픽셀 그대로
            for (int i = 0; i < 4; i++)
            {
                var rt = new GameObject("Side" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(go.transform, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
                var img = rt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                sides[i] = rt;
                images[i] = img;
            }
        }
    }
}
