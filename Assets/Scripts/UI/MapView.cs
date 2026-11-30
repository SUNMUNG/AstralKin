using System.Collections.Generic;
using AstralKin.Map;
using AstralKin.Net;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 노드 지도 화면과 방 안내 (SH 4단계).
    /// - 화면 위 가운데: 층·칸·방 이름, 판 시간, "문으로 모이세요 (1/2)" 안내.
    /// - 지도: 갈림길에서 저절로 뜨고, Tab을 누르고 있으면 언제든 볼 수 있다. 갈림길에서는 방 종류만 보여 준다 (질답지 3-6).
    ///   방장이 1·2 키로 고른다 (TEMP: 누가 고를지 기획서에 없음).
    /// - 보스를 깨면 "N층 클리어"와 걸린 시간.
    /// HUD와 같이 640×360 기준으로 그리고 Pixel Perfect Camera 배율로 키운다.
    /// TEMP: 칸 모양·색은 UI 그림이 나오기 전까지 쓰는 임시 모양 (코드로 그린 사각형과 글자).
    /// </summary>
    public class MapView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int ColWidth = 54;
        const int BoxW = 48, BoxH = 18;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        static readonly Color Panel = new Color(0.004f, 0.016f, 0.13f, 0.88f);
        static readonly Color Frame = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color Highlight = Hex(0xF2D768);

        CanvasScaler scaler;
        Font font;
        Sprite white;
        RectTransform root, mapPanel;
        Text titleText, hintText, mapHeader, bigText;
        readonly List<GameObject> mapCells = new List<GameObject>();
        int builtSeed, builtPathCount = -1, builtStep = -2;
        RunDirector.Phase builtPhase;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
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

            titleText = Label(root, "Title", new Vector2(RefWidth / 2 - 150, RefHeight - 20), new Vector2(300, 12), TextAnchor.MiddleCenter);
            hintText = Label(root, "Hint", new Vector2(RefWidth / 2 - 150, RefHeight - 32), new Vector2(300, 12), TextAnchor.MiddleCenter);

            mapPanel = NewRect("Map", root);
            mapPanel.anchorMin = mapPanel.anchorMax = Vector2.zero;
            mapPanel.pivot = Vector2.zero;
            mapPanel.anchoredPosition = new Vector2(10, RefHeight / 2 - 60);
            mapPanel.sizeDelta = new Vector2(RefWidth - 20, 120);
            var bg = mapPanel.gameObject.AddComponent<Image>();
            bg.sprite = white;
            bg.color = Panel;
            mapHeader = Label(mapPanel, "Header", new Vector2(0, 100), new Vector2(RefWidth - 20, 14), TextAnchor.MiddleCenter);
            mapPanel.gameObject.SetActive(false);

            bigText = Label(root, "Big", new Vector2(0, RefHeight / 2 + 70), new Vector2(RefWidth, 20), TextAnchor.MiddleCenter);
            bigText.fontSize = fontSize * 2;
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            var run = RunDirector.Instance;
            if (run == null || run.Map == null || run.CurrentPhase == RunDirector.Phase.Idle)
            {
                titleText.text = hintText.text = bigText.text = "";
                mapPanel.gameObject.SetActive(false);
                return;
            }

            bool isHost = NetSession.Instance != null && NetSession.Instance.IsHost;
            var phase = run.CurrentPhase;
            var node = run.CurrentNode;

            // 위 가운데 안내
            var room = Room.Current;
            string nodeName = room != null && !string.IsNullOrEmpty(room.DisplayName) ? room.DisplayName
                : node != null ? FloorMap.NameOf(node.Value) : "";
            string roomPart = node != null && FloorMap.RoomsIn(node.Value) > 1 ? $" ({run.RoomInNode + 1}/{FloorMap.RoomsIn(node.Value)})" : "";
            titleText.text = $"{run.Floor}층 · {run.Step + 1}/{run.Map.Steps.Count}칸 {nodeName}{roomPart} · {RunDirector.FormatTime(run.RunElapsed)}";
            if (phase == RunDirector.Phase.InRoom && room != null && room.CurrentState == Room.State.Cleared && node != NodeType.Boss)
                hintText.text = run.NeededAtDoor > 1 ? $"문으로 모이세요 ({run.AtDoorCount}/{run.NeededAtDoor})" : "문으로 가세요";
            else if (phase == RunDirector.Phase.Choosing)
                hintText.text = isHost ? "다음 길을 고르세요: 1 / 2" : "방장이 길을 고르고 있어요";
            else hintText.text = "";

            bigText.text = phase == RunDirector.Phase.FloorCleared ? $"{run.Floor}층 클리어! {RunDirector.FormatTime(run.RunElapsed)}" : "";

            // 지도
            var kb = Keyboard.current;
            bool show = phase == RunDirector.Phase.Choosing || phase == RunDirector.Phase.FloorCleared || (kb != null && kb.tabKey.isPressed);
            mapPanel.gameObject.SetActive(show);
            if (show) RefreshMap(run, phase);

            if (isHost && phase == RunDirector.Phase.Choosing && kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) run.Choose(0);
                else if (kb.digit2Key.wasPressedThisFrame) run.Choose(1);
            }
        }

        void RefreshMap(RunDirector run, RunDirector.Phase phase)
        {
            if (run.Map.Seed == builtSeed && run.PathCount == builtPathCount && run.Step == builtStep && phase == builtPhase) return;
            builtSeed = run.Map.Seed;
            builtPathCount = run.PathCount;
            builtStep = run.Step;
            builtPhase = phase;
            foreach (var c in mapCells) Destroy(c);
            mapCells.Clear();

            mapHeader.text = phase == RunDirector.Phase.Choosing ? $"{run.Floor}층 지도 — 다음 길을 고르는 중" : $"{run.Floor}층 지도";
            var steps = run.Map.Steps;
            float startX = (RefWidth - 20 - ColWidth * steps.Count) / 2f + (ColWidth - BoxW) / 2f;
            for (int i = 0; i < steps.Count; i++)
            {
                var opts = steps[i].Options;
                int chosen = run.ChoiceAt(i);
                bool passed = i < run.Step || (i == run.Step && phase != RunDirector.Phase.Choosing);
                bool next = phase == RunDirector.Phase.Choosing && i == run.Step + 1;
                for (int k = 0; k < opts.Length; k++)
                {
                    float y = opts.Length == 1 ? 40 : (k == 0 ? 54 : 26);
                    var pos = new Vector2(startX + i * ColWidth, y);
                    bool isCurrent = i == run.Step && k == chosen;
                    bool notTaken = i <= run.Step && k != chosen;
                    Color fill = ColorOf(opts[k]);
                    if (notTaken) fill *= Dim;
                    var cell = Cell(pos, fill, isCurrent || next ? Highlight : Frame);
                    string label = FloorMap.NameOf(opts[k]);
                    if (next && opts.Length > 1) label = $"{k + 1}. {label}";
                    var t = Label((RectTransform)cell.transform, "Text", Vector2.zero, new Vector2(BoxW, BoxH), TextAnchor.MiddleCenter);
                    t.text = label;
                    if (notTaken) t.color = Dim;
                    if (passed && k == chosen && !isCurrent) cell.GetComponent<Image>().color = fill * new Color(0.7f, 0.7f, 0.7f, 1f);
                }
                // 칸 번호
                var num = Label(mapPanel, $"Num{i}", new Vector2(startX + i * ColWidth, 8), new Vector2(BoxW, 10), TextAnchor.MiddleCenter);
                num.text = (i + 1).ToString();
                num.color = Dim;
                mapCells.Add(num.gameObject);
            }
        }

        GameObject Cell(Vector2 pos, Color fill, Color frame)
        {
            var outer = NewRect("Cell", mapPanel);
            outer.anchorMin = outer.anchorMax = Vector2.zero;
            outer.pivot = Vector2.zero;
            outer.anchoredPosition = pos - Vector2.one;
            outer.sizeDelta = new Vector2(BoxW + 2, BoxH + 2);
            var fr = outer.gameObject.AddComponent<Image>();
            fr.sprite = white;
            fr.color = frame;
            var inner = NewRect("Fill", outer);
            inner.anchorMin = inner.anchorMax = Vector2.zero;
            inner.pivot = Vector2.zero;
            inner.anchoredPosition = Vector2.one;
            inner.sizeDelta = new Vector2(BoxW, BoxH);
            var img = inner.gameObject.AddComponent<Image>();
            img.sprite = white;
            img.color = fill;
            mapCells.Add(outer.gameObject);
            return inner.gameObject;
        }

        /// <summary>TEMP: 노드 종류별 칸 색 (Docs/ArtStyle 팔레트).</summary>
        static Color ColorOf(NodeType type) => type switch
        {
            NodeType.Combat => Hex(0x525994),
            NodeType.Elite => Hex(0xB25654),
            NodeType.Shop => Hex(0x4FA5CC),
            NodeType.Treasure => Hex(0xE59936),
            NodeType.Evolution => Hex(0x7D52B7),
            NodeType.Boss => Hex(0x3E0E27),
            _ => Color.gray
        };

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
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
