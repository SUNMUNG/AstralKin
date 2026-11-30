using System.Collections.Generic;
using AstralKin.Map;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 지도 화면과 방 안내 (SH 4단계). 방이 격자로 붙어 있는 방식(아이작형)에 맞춘 지도다.
    /// - 화면 위 가운데: 층·칸·방 이름, 판 시간, "같은 문으로 모이세요 (1/2)" 안내.
    /// - 오른쪽 위 작은 지도: 지나온 방들과 지금 방, 지금 방의 나가는 문 너머 칸.
    /// - Tab을 누르고 있거나 층을 깨면 큰 지도 (방 종류 이름까지).
    /// - 나가는 문 앞에 그 너머 방 종류를 띄운다 (갈림길에서는 방 종류만, 질답지 3-6).
    /// HUD와 같이 640×360 기준으로 그리고 Pixel Perfect Camera 배율로 키운다.
    /// TEMP: 칸 모양·색은 UI 그림이 나오기 전까지 쓰는 임시 모양 (코드로 그린 사각형과 글자).
    /// </summary>
    public class MapView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        static readonly Color Panel = new Color(0.004f, 0.016f, 0.13f, 0.8f);
        static readonly Color Frame = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.4f);
        static readonly Color Highlight = Hex(0xF2D768);

        CanvasScaler scaler;
        Font font;
        Sprite white;
        RectTransform root, miniPanel, bigPanel, doorLabels;
        Text titleText, hintText, bigTitle, bigText;
        readonly List<GameObject> miniCells = new List<GameObject>();
        readonly List<GameObject> bigCells = new List<GameObject>();
        readonly Text[] doorTexts = new Text[4];
        string builtKey = "";
        bool builtBig;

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

            miniPanel = Panel_(root, "MiniMap", new Vector2(RefWidth - 112, RefHeight - 72), new Vector2(104, 64));
            bigPanel = Panel_(root, "BigMap", new Vector2(100, 50), new Vector2(RefWidth - 200, RefHeight - 100));
            bigTitle = Label(bigPanel, "Header", new Vector2(0, RefHeight - 100 - 16), new Vector2(RefWidth - 200, 14), TextAnchor.MiddleCenter);
            bigPanel.gameObject.SetActive(false);

            bigText = Label(root, "Big", new Vector2(0, RefHeight / 2 + 70), new Vector2(RefWidth, 20), TextAnchor.MiddleCenter);
            bigText.fontSize = fontSize * 2;
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            var run = RunDirector.Instance;
            if (run == null || run.Map == null || run.CurrentPhase == RunDirector.Phase.Idle || run.VisitedCount == 0)
            {
                titleText.text = hintText.text = bigText.text = "";
                miniPanel.gameObject.SetActive(false);
                bigPanel.gameObject.SetActive(false);
                foreach (var t in doorTexts) t.text = "";
                return;
            }

            var phase = run.CurrentPhase;
            var node = run.CurrentNode;
            var room = Room.Current;

            // 위 가운데 안내
            string nodeName = room != null && !string.IsNullOrEmpty(room.DisplayName) ? room.DisplayName
                : node != null ? FloorMap.NameOf(node.Value) : "";
            string roomPart = node != null && FloorMap.RoomsIn(node.Value) > 1 ? $" ({run.RoomInNode + 1}/{FloorMap.RoomsIn(node.Value)})" : "";
            titleText.text = $"{run.Floor}층 · {run.Step + 1}/{run.Map.Steps.Count}칸 {nodeName}{roomPart} · {RunDirector.FormatTime(run.RunElapsed)}";
            bool cleared = room != null && room.CurrentState == Room.State.Cleared;
            if (phase == RunDirector.Phase.InRoom && cleared && node != NodeType.Boss)
                hintText.text = run.NeededAtDoor > 1 ? $"같은 문으로 모이세요 ({run.AtDoorCount}/{run.NeededAtDoor})" : "문으로 가세요";
            else hintText.text = "";
            bigText.text = phase == RunDirector.Phase.FloorCleared ? $"{run.Floor}층 클리어! {RunDirector.FormatTime(run.RunElapsed)}" : "";

            UpdateDoorLabels(room);

            // 지도
            var kb = Keyboard.current;
            bool big = phase == RunDirector.Phase.FloorCleared || (kb != null && kb.tabKey.isPressed);
            miniPanel.gameObject.SetActive(!big);
            bigPanel.gameObject.SetActive(big);
            var last = run.VisitedAt(run.VisitedCount - 1);
            string key = $"{run.Map.Seed}/{run.VisitedCount}/{last.x},{last.y}/{(room != null ? room.NetworkObjectId : 0)}/{cleared}";
            if (key != builtKey || big != builtBig)
            {
                builtKey = key;
                builtBig = big;
                if (big)
                {
                    bigTitle.text = $"{run.Floor}층 지도";
                    DrawMap(run, room, bigPanel, bigCells, new Vector2(40, 22), 4, true, new Vector2(0, 16));
                }
                else DrawMap(run, room, miniPanel, miniCells, new Vector2(14, 8), 2, false, Vector2.zero);
            }
        }

        /// <summary>나가는 문 앞에 그 너머 방 종류를 띄운다 (같은 노드의 다음 방이면 띄우지 않는다).</summary>
        void UpdateDoorLabels(Room room)
        {
            var cam = Camera.main;
            for (int i = 0; i < 4; i++)
            {
                var t = doorTexts[i];
                var side = (Room.Side)i;
                byte tag = room != null ? room.ExitTag(side) : Room.NoTag;
                var door = room != null ? room.DoorAt(side) : null;
                if (cam == null || room == null || !room.HasExit(side) || tag == Room.NoTag || door == null)
                {
                    t.text = "";
                    continue;
                }
                Vector2 inward = -(Vector2)Room.StepOf(side);
                Vector2 world = (Vector2)door.transform.position + inward * (side == Room.Side.North || side == Room.Side.South ? 1.1f : 2.2f);
                Vector2 screen = cam.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(doorLabels, screen, null, out var local);
                ((RectTransform)t.transform).anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
                t.text = FloorMap.NameOf((NodeType)tag);
                t.color = door.IsOpen ? Highlight : TextColor;
            }
        }

        /// <summary>지나온 방과 지금 방의 나가는 칸을 격자로 그린다. 지금 방이 가운데 오게 하고 패널 밖은 그리지 않는다.</summary>
        void DrawMap(RunDirector run, Room room, RectTransform panel, List<GameObject> cells, Vector2 cellPx, int gap, bool names, Vector2 bottomPad)
        {
            foreach (var c in cells) Destroy(c);
            cells.Clear();

            var current = run.VisitedAt(run.VisitedCount - 1).Cell;
            Vector2 size = panel.sizeDelta - bottomPad;
            Vector2 center = size / 2f;
            Vector2 stepPx = cellPx + Vector2.one * gap;

            Vector2 PosOf(Vector2Int cell) => center + new Vector2((cell.x - current.x) * stepPx.x, (cell.y - current.y) * stepPx.y) - cellPx / 2f;
            bool Inside(Vector2 p) => p.x >= 1 && p.y >= 1 && p.x + cellPx.x <= size.x - 1 && p.y + cellPx.y <= size.y - 1;

            for (int i = 0; i < run.VisitedCount; i++)
            {
                var v = run.VisitedAt(i);
                var pos = PosOf(v.Cell);
                if (!Inside(pos)) continue;
                bool isCurrent = i == run.VisitedCount - 1;
                var fill = ColorOf(v.Type);
                if (!isCurrent) fill *= new Color(0.75f, 0.75f, 0.75f, 1f);
                var cell = Cell(panel, cells, pos, cellPx, fill, isCurrent ? Highlight : Frame);
                if (names) CellText(cell, cellPx, FloorMap.NameOf(v.Type), TextColor);
            }

            // 지금 방의 나가는 문 너머 칸 (아직 안 간 곳은 흐리게)
            if (room != null)
            {
                for (int s = 0; s < 4; s++)
                {
                    var side = (Room.Side)s;
                    if (!room.HasExit(side)) continue;
                    var pos = PosOf(current + Room.StepOf(side));
                    if (!Inside(pos)) continue;
                    byte tag = room.ExitTag(side);
                    var type = tag == Room.NoTag ? run.CurrentNode ?? NodeType.Combat : (NodeType)tag;
                    var fill = ColorOf(type) * Dim;
                    var cell = Cell(panel, cells, pos, cellPx, fill, new Color(1f, 1f, 1f, 0.3f));
                    if (names) CellText(cell, cellPx, tag == Room.NoTag ? "" : FloorMap.NameOf(type), Dim);
                }
            }
        }

        GameObject Cell(RectTransform panel, List<GameObject> cells, Vector2 pos, Vector2 cellPx, Color fill, Color frame)
        {
            var outer = NewRect("Cell", panel);
            outer.anchorMin = outer.anchorMax = Vector2.zero;
            outer.pivot = Vector2.zero;
            outer.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y)) - Vector2.one;
            outer.sizeDelta = cellPx + Vector2.one * 2;
            var fr = outer.gameObject.AddComponent<Image>();
            fr.sprite = white;
            fr.color = frame;
            var inner = NewRect("Fill", outer);
            inner.anchorMin = inner.anchorMax = Vector2.zero;
            inner.pivot = Vector2.zero;
            inner.anchoredPosition = Vector2.one;
            inner.sizeDelta = cellPx;
            var img = inner.gameObject.AddComponent<Image>();
            img.sprite = white;
            img.color = fill;
            cells.Add(outer.gameObject);
            return inner.gameObject;
        }

        void CellText(GameObject cell, Vector2 cellPx, string text, Color color)
        {
            var t = Label((RectTransform)cell.transform, "Text", Vector2.zero, cellPx, TextAnchor.MiddleCenter);
            t.text = text;
            t.color = color;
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

        RectTransform Panel_(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = white;
            bg.color = Panel;
            return rt;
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
