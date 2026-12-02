using AstralKin.Map;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 던전 안내 (SH 4단계, NK 12/2에 갈래 지도 방식으로 바꿈).
    /// - 화면 위 가운데: 층·칸·방 종류·던전 테마, 판 시간, "출구로 모이세요 (1/2)" 안내.
    /// - 출구 문 앞에 "출구"를 띄운다 (방을 깨면 금색).
    /// - 층을 깨면 큰 글자로 "1층 클리어!".
    /// 지도는 RouteMapView가 그린다 (지도 고르기 때, 그리고 M을 누르고 있을 때).
    /// HUD와 같이 640×360 기준으로 그리고 Pixel Perfect Camera 배율로 키운다.
    /// TEMP: 글자 위치·색은 UI 그림이 나오기 전까지 쓰는 임시 모양.
    /// </summary>
    public class MapView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        static readonly Color Frame = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Highlight = Hex(0xF2D768);

        CanvasScaler scaler;
        Font font;
        RectTransform root, doorLabels;
        Text titleText, hintText, bigText;
        readonly Text[] doorTexts = new Text[4];

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 110;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            root = NewRect("Root", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);

            doorLabels = NewRect("DoorLabels", root);
            doorLabels.anchorMin = doorLabels.anchorMax = new Vector2(0.5f, 0.5f);
            doorLabels.sizeDelta = Vector2.zero;
            for (int i = 0; i < 4; i++)
            {
                doorTexts[i] = Label(doorLabels, $"Door{i}", Vector2.zero, new Vector2(80, 12), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
                var outline = doorTexts[i].gameObject.AddComponent<Outline>();
                outline.effectColor = Frame;
                outline.effectDistance = new Vector2(1, -1);
            }

            titleText = Label(root, "Title", new Vector2(RefWidth / 2 - 150, RefHeight - 20), new Vector2(300, 12), TextAnchor.MiddleCenter);
            hintText = Label(root, "Hint", new Vector2(RefWidth / 2 - 150, RefHeight - 32), new Vector2(300, 12), TextAnchor.MiddleCenter);
            bigText = Label(root, "Big", new Vector2(0, RefHeight / 2 + 70), new Vector2(RefWidth, 20), TextAnchor.MiddleCenter);
            bigText.fontSize = fontSize * 2;
            // 무늬가 많은 바닥 위에서도 읽히게 테두리를 두른다
            foreach (var t in new[] { titleText, hintText, bigText })
            {
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = Frame;
                o.effectDistance = new Vector2(1, -1);
            }
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            var run = RunDirector.Instance;
            var room = Room.Current;
            if (run == null || run.Map == null || run.CurrentPhase == RunDirector.Phase.Idle || run.Step < 0 || room == null)
            {
                titleText.text = hintText.text = bigText.text = "";
                foreach (var t in doorTexts) t.text = "";
                return;
            }

            var phase = run.CurrentPhase;
            var node = run.CurrentNode;
            var theme = DungeonThemeSet.Get(run.CurrentTheme);

            string nodeName = !string.IsNullOrEmpty(room.DisplayName) ? room.DisplayName : node != null ? FloorMap.NameOf(node.Value) : "";
            string themePart = theme != null ? $" · {theme.displayName}" : "";
            titleText.text = $"{run.Floor}층 · {run.Step + 1}/{run.Map.Steps.Count}칸 {nodeName}{themePart} · {RunDirector.FormatTime(run.RunElapsed)}";
            bool cleared = room.CurrentState == Room.State.Cleared;
            if (phase == RunDirector.Phase.InRoom && cleared && node != NodeType.Boss)
                hintText.text = run.NeededAtDoor > 1 ? $"출구로 모이세요 ({run.AtDoorCount}/{run.NeededAtDoor})" : "출구로 가세요 · M 지도";
            else hintText.text = phase == RunDirector.Phase.InRoom ? "M 지도" : "";
            bigText.text = phase == RunDirector.Phase.FloorCleared ? $"{run.Floor}층 클리어! {RunDirector.FormatTime(run.RunElapsed)}" : "";

            UpdateDoorLabels(room);
        }

        /// <summary>출구 문 앞에 "출구"를 띄운다.</summary>
        void UpdateDoorLabels(Room room)
        {
            var cam = Camera.main;
            for (int i = 0; i < 4; i++)
            {
                var t = doorTexts[i];
                var side = (Room.Side)i;
                var door = room.DoorAt(side);
                if (cam == null || !room.HasExit(side) || door == null || !door.isActiveAndEnabled)
                {
                    t.text = "";
                    continue;
                }
                Vector2 inward = -(Vector2)Room.StepOf(side);
                Vector2 world = (Vector2)door.transform.position + inward * (side == Room.Side.North || side == Room.Side.South ? 1.1f : 2.2f);
                Vector2 screen = cam.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(doorLabels, screen, null, out var local);
                ((RectTransform)t.transform).anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
                t.text = "출구";
                t.color = door.IsOpen ? Highlight : TextColor;
            }
        }

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor) =>
            Label(parent, name, pos, size, anchor, Vector2.zero);

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, Vector2 pivot)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = pivot;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = TextColor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
