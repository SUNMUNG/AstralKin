using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 12/12 NK: 전체 화면인데도 바깥이 검게 남고 게임 화면이 작게 보이던 것을 고친다. 게임 화면이 늘 창(화면)을 꽉 채운다.
    /// 예전: Pixel Perfect Camera가 Windowbox라 640×360의 정수배만 그리고 나머지는 검은 테두리였다
    ///       (3440×1440 모니터면 2560×1440만 그려서 양옆이 440px씩 검었고, 에디터 Game 창은 사방이 검었다).
    /// 지금: 640×360이 화면에 들어가는 가장 큰 배율(UiScale)을 고르고, 화면 비율에 맞춰 보이는 범위(기준 해상도)를 늘린다.
    ///  - 640×360은 늘 다 보인다. 화면이 16:9보다 넓으면 옆을, 높으면 위아래를 조금 더 보여 준다 (예: 3440×1440 → 860×360).
    ///  - 배율이 정수에 가까우면(15% 이내) 정수로 내려 픽셀 크기가 고르게 한다. 남는 곳은 게임 화면을 더 보여 준다.
    ///  - 아니면 소수 배율로 늘려 채운다 (Pixel Perfect Stretch Fill + RetroAA라 거의 또렷하다).
    /// UI 판(640×360)은 같은 배율로 화면 가운데에 둔다 (월드 위 이름표·문 표시가 어긋나지 않는다).
    /// 방 카메라(RoomCamera)는 방보다 넓게 보이면 방 밖(옆방)을 어둡게 덮는다 (RoomOutsideShade).
    /// </summary>
    public static class ScreenFit
    {
        public const int BaseWidth = 640, BaseHeight = 360;

        /// <summary>배율이 정수의 이 배 이내면 정수로 내린다 (픽셀이 고르게). TEMP: 기획서에 없음.</summary>
        const float SnapRatio = 1.15f;

        static int lastW, lastH;
        static int viewW = BaseWidth, viewH = BaseHeight;
        static float uiScale = 1f;

        /// <summary>지금 보이는 게임 화면의 가로 픽셀 수 (게임 픽셀, 640 이상, 짝수).</summary>
        public static int ViewWidth { get { Refresh(); return viewW; } }
        /// <summary>지금 보이는 게임 화면의 세로 픽셀 수 (게임 픽셀, 360 이상, 짝수).</summary>
        public static int ViewHeight { get { Refresh(); return viewH; } }
        /// <summary>게임 픽셀 1칸이 화면 픽셀 몇 칸인지. UI 캔버스 배율로도 쓴다 (정수가 아닐 수 있다).</summary>
        public static float UiScale { get { Refresh(); return uiScale; } }

        static void Refresh()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            if (w == lastW && h == lastH) return;
            lastW = w;
            lastH = h;

            float s = Mathf.Min((float)w / BaseWidth, (float)h / BaseHeight);
            int k = Mathf.FloorToInt(s + 0.0001f);
            if (k >= 1 && s <= k * SnapRatio) s = k;
            if (s <= 0f) s = 1f;

            // 짝수로 내린다 (Pixel Perfect Camera는 홀수 해상도를 싫어한다). 640×360보다 작아지지는 않는다.
            viewW = Mathf.Max(BaseWidth, Mathf.FloorToInt(w / s + 0.001f) & ~1);
            viewH = Mathf.Max(BaseHeight, Mathf.FloorToInt(h / s + 0.001f) & ~1);

            // Pixel Perfect Camera가 실제로 늘리는 배율과 똑같이 맞춘다 (Stretch Fill은 기준 비율을 지키며 화면에 맞춘다).
            float fit = Mathf.Min((float)w / viewW, (float)h / viewH);
            uiScale = Mathf.Abs(fit - Mathf.Round(fit)) < 0.01f ? Mathf.Round(fit) : fit;
            if (k >= 1 && Mathf.Approximately(s, k)) uiScale = k;
        }

        /// <summary>Pixel Perfect Camera를 화면에 맞춘다. 값이 바뀔 때만 쓴다.</summary>
        public static void Apply(PixelPerfectCamera pixel)
        {
            if (pixel == null) return;
            Refresh();
            if (pixel.cropFrame != PixelPerfectCamera.CropFrame.StretchFill) pixel.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;
            if (pixel.refResolutionX != viewW) pixel.refResolutionX = viewW;
            if (pixel.refResolutionY != viewH) pixel.refResolutionY = viewH;
        }

        // ---- 씬마다 따로 붙이지 않아도 되게, 게임이 시작되면 보이지 않는 관리자를 하나 만든다 ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            lastW = lastH = 0;
            if (Object.FindAnyObjectByType<Runner>() != null) return;
            var go = new GameObject("ScreenFit") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        /// <summary>카메라·UI가 움직이기 전에(Update 맨 앞) Pixel Perfect Camera 값을 맞춘다.</summary>
        [DefaultExecutionOrder(-1000)]
        sealed class Runner : MonoBehaviour
        {
            PixelPerfectCamera pixel;
            float nextFind;

            void Update()
            {
                if (pixel == null && Time.unscaledTime >= nextFind)
                {
                    pixel = FindAnyObjectByType<PixelPerfectCamera>();
                    nextFind = Time.unscaledTime + 0.5f;
                }
                Apply(pixel);
            }
        }
    }
}
