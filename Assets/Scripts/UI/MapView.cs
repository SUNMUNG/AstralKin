using System.Collections.Generic;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 던전 안내와 미니맵 (테스트 기획 Q18~Q21, 세피리아 방식).
    /// - 화면 위 가운데: 맵 번호·방 종류·던전 테마, 판 시간, 안내 글(곧 동료에게 옮겨짐, 보스 문에 모이기, 포털).
    /// - 오른쪽 위 미니맵: 가 본 방과 그 옆방만 보인다. 가 보지 않은 옆방은 있다는 것만 보이고, 방 종류는 들어가 봐야 안다 (Q19, 4장).
    ///   지금 있는 방은 금색 테두리, 가 본 특수 방과 보스 방은 색으로 구분한다. M을 누르고 있으면 맵 전체를 크게 본다 (아이콘 포함).
    /// - 가 본 특수 방으로 가는 문 앞에 방 종류를 띄운다. 보스 방은 가 보지 않아도 띄운다 (4장: 보스 방만 입구에 힌트). 보스 문은 붉은 글씨.
    /// - 맵을 깨면 큰 글자로 "1맵 클리어!".
    /// HUD와 같이 640×360 기준으로 그리고 Pixel Perfect Camera 배율로 키운다.
    /// 12/8 SH: 메뉴와 같은 '금빛 장식'으로 바꿨다. 미니맵 = 금테 작은 판, 큰 지도 = 금테 창 + 리본(맵 이름) + 아래 범례,
    /// 방 = 금빛 칸(지금 방 금테+보라, 가 본 방 주황 테, 모르는 방 어둡게 + ?), 문 앞 방 종류 = 알림판 + 아이콘, 맵 클리어 = 어두운 띠 + 점선 + 금빛 큰 글자.
    /// </summary>
    public class MapView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 10;

        static readonly Color Frame = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Highlight = Hex(0xF2D768);
        static readonly Color Danger = Hex(0xED967D);
        static readonly Color PanelBack = new Color(0.004f, 0.016f, 0.08f, 0.6f);
        static readonly Color MiniBack = new Color32(0x06, 0x07, 0x2C, 220);
        static readonly Color MiniBorder = Hex(0x484A80);
        /// <summary>가 보지 않은 옆방의 색 (종류를 알 수 없다). TEMP</summary>
        static readonly Color Unknown = Hex(0x3F3E63);

        // 미니맵은 오른쪽 위 벽 띠 안에 들어가게 작게 둔다 (예전 96×60은 방 바닥을 가렸다).
        // 12/7 HUD 시안 D: 화면 위 끝 8px 안쪽, 왼쪽 위 내 카드와 높이를 맞춘다. 판 정보 글은 미니맵 왼쪽에 쌓는다.
        static readonly Vector2 MiniPos = new Vector2(RefWidth - 88, RefHeight - 40);
        static readonly Vector2 MiniSize = new Vector2(80, 32);
        static readonly Vector2 MiniCell = new Vector2(14, 8);
        static readonly Vector2 BigCell = new Vector2(40, 23);

        CanvasScaler scaler;
        Font font;
        Sprite white;
        MenuKit kit;
        RectTransform bigWindow, clearBand;
        readonly List<DoorLabel> doorPlates = new List<DoorLabel>();

        class DoorLabel
        {
            public RectTransform Root;
            public Image Plate, Icon;
            public Text Text;
            public NodeType? Type; // 아직 아무 방 종류도 안 그렸으면 null
        }
        RectTransform root, doorLabels, miniPanel, miniContent, bigPanel, bigContent;
        GameObject miniFrame;
        Text titleText, hintText, bigText;
        int drawnSignature;
        bool drawnBig;

        void Awake()
        {
            font = UiFont.For(fontSize);
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            kit = new MenuKit();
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

            // 미니맵 (오른쪽 위, 층 이름 아래)
            // 12/7: 바탕이 옅어 숲 그림에 묻혀서, 어두운 바탕 + 바깥 남색 1px + 안쪽 보라 회색 1px 테두리를 깐다.
            // 12/8: 금테 작은 판 (HUD 내 카드와 같은 판)
            miniFrame = kit.Plate(root, "MinimapFrame", MiniPos - Vector2.one * 4, MiniSize + Vector2.one * 8).gameObject;
            miniPanel = Box(root, "Minimap", MiniPos, MiniSize, MiniBack).rectTransform;
            miniPanel.gameObject.AddComponent<RectMask2D>();
            miniContent = NewRect("Content", miniPanel);
            // 옵션 'HUD 진하기'는 미니맵에도 건다 (12/9). 큰 지도는 그대로.
            HudFade.Add(miniFrame);
            HudFade.Add(miniPanel.gameObject);
            miniContent.anchorMin = miniContent.anchorMax = miniContent.pivot = Vector2.zero;
            miniContent.sizeDelta = MiniSize;

            // 큰 지도 (M을 누르고 있을 때)
            bigPanel = Box(root, "BigMap", Vector2.zero, new Vector2(RefWidth, RefHeight), PanelBack).rectTransform;
            bigWindow = kit.Rect(bigPanel, "WindowHolder", Vector2.zero, new Vector2(RefWidth, RefHeight));
            bigContent = NewRect("Content", bigPanel);
            bigContent.anchorMin = bigContent.anchorMax = bigContent.pivot = Vector2.zero;
            bigContent.sizeDelta = new Vector2(RefWidth, RefHeight);
            bigPanel.gameObject.SetActive(false);

            // 층 이름(첫째 줄)과 안내 글(둘째 줄)은 미니맵 왼쪽에 오른쪽 정렬로 쌓는다. 셋째 줄은 Hud의 재화.
            // 예전에는 위 가운데라 위쪽 문과 정확히 겹쳤다.
            titleText = Label(root, "Title", new Vector2(MiniPos.x - 8 - 300, RefHeight - 18), new Vector2(300, 12), TextAnchor.MiddleRight);
            titleText.font = UiFont.Regular;
            titleText.fontSize = UiFont.Body;
            hintText = Label(root, "Hint", new Vector2(MiniPos.x - 8 - 300, RefHeight - 32), new Vector2(300, 12), TextAnchor.MiddleRight);
            // 맵 클리어 띠: 어두운 띠 + 위아래 주황 점선 + 양옆 반짝이 (글자가 있을 때만 켠다)
            clearBand = kit.Rect(root, "ClearBand", new Vector2(0, RefHeight / 2 + 50), new Vector2(RefWidth, 66));
            kit.Box(clearBand, "Back", Vector2.zero, new Vector2(RefWidth, 66), new Color(0.004f, 0.016f, 0.13f, 0.66f));
            kit.DotLine(clearBand, "Top", new Vector2(40, 61), RefWidth - 80);
            kit.DotLine(clearBand, "Bottom", new Vector2(40, 4), RefWidth - 80);
            clearBand.gameObject.SetActive(false);
            bigText = Label(root, "Big", new Vector2(0, RefHeight / 2 + 70), new Vector2(RefWidth, 26), TextAnchor.MiddleCenter);
            bigText.color = Highlight;
            bigText.font = UiFont.Bold;
            bigText.fontSize = UiFont.Body * 2; // 픽셀 글꼴은 12의 정수배일 때만 번지지 않는다
            // 무늬가 많은 바닥 위에서도 읽히게 테두리를 두른다
            foreach (var t in new[] { titleText, hintText, bigText }) AddOutline(t);
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            var run = RunDirector.Instance;
            var room = Room.Current;
            if (run == null || run.Layout == null || run.CurrentPhase == RunDirector.Phase.Idle || room == null || !room.IsFloorRoom)
            {
                titleText.text = hintText.text = bigText.text = "";
                clearBand.gameObject.SetActive(false);
                foreach (var d in doorPlates) d.Root.gameObject.SetActive(false);
                miniPanel.gameObject.SetActive(false);
                miniFrame.SetActive(false);
                bigPanel.gameObject.SetActive(false);
                drawnSignature = 0;
                return;
            }

            var phase = run.CurrentPhase;
            var node = run.CurrentNode;
            var theme = DungeonThemeSet.Get(run.CurrentTheme);

            string floorName = run.IsBlackHole ? "블랙홀" : $"{run.Floor}맵";
            string nodeName = node != null ? FloorMap.NameOf(node.Value) : room.DisplayName;
            string themePart = theme != null && !run.IsBlackHole ? $" · {theme.displayName}" : "";
            titleText.text = run.InStartRest
                ? $"대기방 · 다음 {NextFloorName(run)} · {RunDirector.FormatTime(run.RunElapsed)}"
                : run.InRestStop
                ? $"대기방 · {floorName} 클리어 · 다음 {NextFloorName(run)} · {RunDirector.FormatTime(run.RunElapsed)}"
                : $"{floorName} · {nodeName}{themePart} · {RunDirector.FormatTime(run.RunElapsed)}";
            hintText.text = Hint(run);
            hintText.color = run.GatherKind == RunDirector.Gather.BossDoor ? Danger : TextColor;
            bigText.text = phase == RunDirector.Phase.RunCleared ? $"판 클리어! {RunDirector.FormatTime(run.RunElapsed)}"
                : phase == RunDirector.Phase.FloorCleared && !run.InRestStop ? $"{floorName} 클리어!" : "";
            bool cleared = !string.IsNullOrEmpty(bigText.text);
            if (clearBand.gameObject.activeSelf != cleared) clearBand.gameObject.SetActive(cleared);

            UpdateDoorLabels(room);
            UpdateMaps(run);
        }

        static string Hint(RunDirector run)
        {
            int here = run.LocalRoomIndex;
            if (run.FollowRoom >= 0 && run.FollowRoom != here)
                return $"{Mathf.CeilToInt(run.FollowSecondsLeft)}초 뒤 동료가 들어간 방으로 옮겨진다";
            switch (run.GatherKind)
            {
                case RunDirector.Gather.BossDoor:
                    return run.NeededAtDoor > 1 ? $"보스 방: 모두 문 앞에 모이면 들어간다 ({run.AtDoorCount}/{run.NeededAtDoor})" : "보스 방에 들어간다…";
                case RunDirector.Gather.Portal:
                    // 보스 방 포털은 대기방으로, 대기방 포털은 다음 맵으로 간다 (12/9 NK)
                    string to = run.InRestStop ? NextFloorName(run) : "대기방";
                    return run.NeededAtDoor > 1 ? $"포털: 모두 모이면 {to}{Ro(to)} ({run.AtDoorCount}/{run.NeededAtDoor})" : $"{to}{Ro(to)} 간다…";
            }
            if (run.CurrentPhase == RunDirector.Phase.FloorCleared)
                return run.InStartRest ? $"포털로 가면 {NextFloorName(run)}"
                    : run.InRestStop ? $"상점에 들렀다가 포털로 가면 {NextFloorName(run)}" : "포털로 가면 대기방 · M 지도";
            return run.CurrentPhase == RunDirector.Phase.InRoom ? "M 지도" : "";
        }

        /// <summary>'~으로/~로' (블랙홀은 받침이 ㄹ이라 '로').</summary>
        static string Ro(string place) => place.EndsWith("홀") ? "로" : "으로";

        static string NextFloorName(RunDirector run) => FloorLayout.IsBlackHole(run.NextFloorNumber) ? "블랙홀" : $"{run.NextFloorNumber}맵";

        /// <summary>그 방의 i번째 문 너머 방을 누가 가 봤는지 (문 순서는 층 배치의 문 순서와 같다).</summary>
        static bool DoorTargetVisited(Room room, int door)
        {
            var run = RunDirector.Instance;
            var layout = run != null ? run.Layout : null;
            int index = room.FloorIndex;
            if (layout == null || index < 0 || index >= layout.Rooms.Count) return false;
            var doors = layout.Rooms[index].Doors;
            return door < doors.Count && run.IsVisited(doors[door].Target);
        }

        /// <summary>가 본 특수 방과 보스 방으로 가는 문 앞에 방 종류를 띄운다 (금테 알림판 + 방 아이콘 + 이름).</summary>
        void UpdateDoorLabels(Room room)
        {
            var cam = Camera.main;
            int used = 0;
            for (int i = 0; cam != null && i < room.FloorDoorCount; i++)
            {
                var spec = room.FloorDoorSpec(i);
                var type = (NodeType)spec.tag;
                if (type == NodeType.Combat || type == NodeType.Start) continue;
                // 가 보지 않은 방의 종류는 문 앞에서도 알려 주지 않는다 (Q19, 4장). 보스 방만 예외다
                if (type != NodeType.Boss && !DoorTargetVisited(room, i)) continue;
                if (used >= doorPlates.Count) doorPlates.Add(MakeDoorLabel(used));
                var d = doorPlates[used++];
                d.Root.gameObject.SetActive(true);
                if (d.Type != type) SetDoorLabel(d, type);
                Vector2 inward = -(Vector2)Room.StepOf(spec.side);
                bool vertical = spec.side == Room.Side.North || spec.side == Room.Side.South;
                Vector2 world = room.FloorDoorPosition(i) + inward * (vertical ? 1.3f : 2.4f);
                Vector2 screen = cam.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(doorLabels, screen, null, out var local);
                d.Root.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
            }
            for (int i = used; i < doorPlates.Count; i++) doorPlates[i].Root.gameObject.SetActive(false);
        }

        DoorLabel MakeDoorLabel(int index)
        {
            var d = new DoorLabel();
            d.Root = NewRect($"Door{index}", doorLabels);
            d.Root.anchorMin = d.Root.anchorMax = new Vector2(0.5f, 0.5f);
            d.Root.pivot = new Vector2(0.5f, 0.5f);
            d.Root.sizeDelta = Vector2.zero;
            d.Plate = kit.Toast(d.Root, "Plate", Vector2.zero, new Vector2(60, 18));
            d.Icon = kit.Box(d.Plate.transform, "Icon", new Vector2(5, 3), new Vector2(12, 12), Color.white);
            d.Icon.preserveAspect = true;
            d.Text = kit.Label(d.Plate.transform, "Text", new Vector2(20, 3), new Vector2(60, 12), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, Highlight);
            return d;
        }

        void SetDoorLabel(DoorLabel d, NodeType type)
        {
            d.Type = type;
            var art = RouteMapArt.Load();
            var icon = art != null ? art.Icon(type) : null;
            d.Icon.sprite = icon;
            d.Icon.enabled = icon != null;
            d.Text.text = type == NodeType.Boss ? "보스 방" : FloorMap.NameOf(type);
            var color = type == NodeType.Boss ? Danger : Highlight;
            d.Text.color = color;
            d.Text.rectTransform.anchoredPosition = new Vector2(icon != null ? 20 : 7, 3);
            float w = Mathf.Ceil(d.Text.preferredWidth) + (icon != null ? 27 : 14);
            d.Plate.rectTransform.anchoredPosition = new Vector2(-Mathf.Round(w / 2f), -9);
            d.Plate.rectTransform.sizeDelta = new Vector2(w, 18);
            d.Plate.color = type == NodeType.Boss ? Hex(0xFFC8B8) : Color.white; // 보스 방 판은 금테가 살짝 붉다
        }

        // ---- 미니맵 ----

        void UpdateMaps(RunDirector run)
        {
            bool big = KeyBindings.Held(KeyBindings.GameAction.Map);
            miniPanel.gameObject.SetActive(!big);
            miniFrame.SetActive(!big);
            bigPanel.gameObject.SetActive(big);

            int sig = Signature(run);
            if (sig == drawnSignature && big == drawnBig) return;
            drawnSignature = sig;
            drawnBig = big;

            var layout = run.Layout;
            if (big)
            {
                layout.Bounds(out int minX, out int minY, out int maxX, out int maxY);
                var focus = new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f);
                var mapSize = new Vector2((maxX - minX + 1) * BigCell.x, (maxY - minY + 1) * BigCell.y);
                float mapBottom = BuildBigWindow(run, mapSize);
                Draw(run, bigContent, new Vector2(RefWidth / 2f, mapBottom + mapSize.y / 2f), BigCell, focus, true);
            }
            else
            {
                int here = run.LocalRoomIndex;
                var r = layout.Rooms[Mathf.Clamp(here, 0, layout.Rooms.Count - 1)];
                var focus = new Vector2(r.X + (r.W - 1) / 2f, r.Y + (r.H - 1) / 2f);
                Draw(run, miniContent, MiniSize / 2f, MiniCell, focus, false);
            }
        }

        static readonly NodeType[] LegendTypes = { NodeType.Shop, NodeType.Treasure, NodeType.Evolution, NodeType.Elite, NodeType.Boss };

        /// <summary>
        /// 큰 지도 뒤 금테 창 (리본 = 맵 이름) + 아래 범례(방 아이콘과 이름)를 다시 만든다. 방 그림이 들어갈 칸의 아래 y를 돌려준다.
        /// </summary>
        float BuildBigWindow(RunDirector run, Vector2 mapSize)
        {
            for (int i = bigWindow.childCount - 1; i >= 0; i--) Destroy(bigWindow.GetChild(i).gameObject);
            string floorName = run.IsBlackHole ? "블랙홀" : $"{run.Floor}맵";
            var art = RouteMapArt.Load();

            // 범례 먼저 만들어 폭을 잰다
            var legend = kit.Rect(bigWindow, "Legend", Vector2.zero, Vector2.zero);
            float lx = 0;
            foreach (var type in LegendTypes)
            {
                var icon = art != null ? art.Icon(type) : null;
                if (icon != null)
                {
                    var img = kit.Box(legend, $"{type}Icon", new Vector2(lx, 0), new Vector2(12, 12), Color.white);
                    img.sprite = icon;
                    img.preserveAspect = true;
                }
                else kit.Box(legend, $"{type}Color", new Vector2(lx + 2, 2), new Vector2(8, 8), TypeColor(type));
                var t = kit.Label(legend, $"{type}Name", new Vector2(lx + 15, 0), new Vector2(0, 12),
                    type == NodeType.Boss ? "보스 방" : FloorMap.NameOf(type), TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
                lx += 15 + MenuKit.TextWidth(t) + 12;
            }
            float legendW = Mathf.Max(0, lx - 12);

            const float pad = 16, top = 22, bottom = 30;
            var size = new Vector2(Mathf.Max(mapSize.x + pad * 2, legendW + pad * 2, 200), mapSize.y + top + bottom);
            size = new Vector2(Mathf.Min(size.x, RefWidth - 8), Mathf.Min(size.y, RefHeight - 12));
            size = new Vector2(Mathf.Round(size.x), Mathf.Round(size.y));
            var pos = new Vector2(Mathf.Round((RefWidth - size.x) / 2f), Mathf.Round((RefHeight - size.y) / 2f) - 4);
            var win = kit.Window(bigWindow, "Window", pos, size, floorName);
            win.SetAsFirstSibling();
            kit.DotLine(win, "LegendLine", new Vector2(10, bottom - 8), size.x - 20);
            legend.SetParent(win, false);
            legend.anchoredPosition = new Vector2(Mathf.Round((size.x - legendW) / 2f), 8);
            return pos.y + bottom;
        }

        /// <summary>지도를 다시 그려야 하는지 알아보는 값 (가 본 방, 내 방, 방 상태가 바뀌면 달라진다).</summary>
        static int Signature(RunDirector run)
        {
            unchecked
            {
                int h = run.Layout.Seed * 31 + run.Floor;
                h = h * 31 + run.VisitedCount;
                h = h * 31 + run.LocalRoomIndex;
                h = h * 31 + (run.HiddenOpen ? 1 : 0);
                foreach (var room in Room.FloorRooms)
                    if (room != null) h = h * 31 + (room.FloorIndex + 1) * ((int)room.CurrentState + 1);
                return h == 0 ? 1 : h;
            }
        }

        void Draw(RunDirector run, RectTransform content, Vector2 center, Vector2 cell, Vector2 focus, bool icons)
        {
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            var layout = run.Layout;
            int here = run.LocalRoomIndex;
            var art = icons ? RouteMapArt.Load() : null;
            int doorPx = icons ? 4 : 2;

            foreach (var r in layout.Rooms)
            {
                if (!run.IsKnown(r.Index)) continue;
                bool visited = run.IsVisited(r.Index);
                var obj = run.RoomObject(r.Index);
                Vector2 pos = center + new Vector2((r.X - focus.x) * cell.x, (r.Y - focus.y) * cell.y) - cell / 2f;
                var size = new Vector2(r.W * cell.x - 1, r.H * cell.y - 1);

                // 문 (가 본 방에서 나가는 문만)
                if (visited)
                {
                    foreach (var d in r.Doors)
                    {
                        // 히든 맵으로 가는 문은 숨겨진 벽이 열리기 전에는 그리지 않는다
                        if (layout.Rooms[d.Target].Type == NodeType.Hidden && !run.HiddenOpen) continue;
                        Vector2 at = d.Side switch
                        {
                            0 => new Vector2(pos.x + (d.Offset + 0.5f) * cell.x, pos.y + r.H * cell.y - 0.5f),
                            2 => new Vector2(pos.x + (d.Offset + 0.5f) * cell.x, pos.y - 0.5f),
                            1 => new Vector2(pos.x + r.W * cell.x - 0.5f, pos.y + (d.Offset + 0.5f) * cell.y),
                            _ => new Vector2(pos.x - 0.5f, pos.y + (d.Offset + 0.5f) * cell.y),
                        };
                        Box(content, "Door", Round(at - Vector2.one * doorPx / 2f), new Vector2(doorPx, doorPx), TextColor);
                    }
                }

                if (icons)
                {
                    // 큰 지도: 금빛 칸 (지금 방 = 금테 보라, 가 본 방 = 주황 테, 모르는 방 = 어두운 빈 칸, 보스·싸우는 방 = 붉게)
                    var state = r.Index == here ? MenuKit.SlotState.On : visited ? MenuKit.SlotState.Normal : MenuKit.SlotState.Empty;
                    var slot = kit.Slot(content, $"Room{r.Index}", Round(pos), size, state);
                    if (visited && r.Index != here && (r.Type == NodeType.Boss || (obj != null && obj.CurrentState == Room.State.Fighting)))
                        slot.color = Hex(0xFFB8A8);
                    if (!visited)
                        kit.Label(slot.transform, "Unknown", Vector2.zero, size, "?", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText);
                    else if (r.Type != NodeType.Combat && r.Type != NodeType.Start) DrawRoomIcon(content, art, r.Type, pos, size);
                    continue;
                }
                if (r.Index == here) Box(content, "Here", Round(pos) - Vector2.one, size + Vector2.one * 2f, Highlight);
                // 가 보지 않은 옆방은 있다는 것만 보인다 (Q19, 4장): 종류를 알 수 없는 색, 큰 지도에서는 물음표
                Color c = Unknown;
                if (visited)
                {
                    c = TypeColor(r.Type);
                    if (obj != null && obj.CurrentState == Room.State.Fighting) c = Danger;
                    else if (obj != null && obj.CurrentState == Room.State.Cleared && (r.Type == NodeType.Combat || r.Type == NodeType.Start)) c = Hex(0xD2E0EC);
                }
                Box(content, $"Room{r.Index}", Round(pos), size, c);
            }
            HereIcon(content, run, center, cell, focus, icons);
        }

        /// <summary>지금 있는 방 가운데(큰 지도는 왼쪽 위 모서리)에 '지금 있는 곳' 아이콘 (12/8 SH, TEMP 그림).</summary>
        void HereIcon(RectTransform content, RunDirector run, Vector2 center, Vector2 cell, Vector2 focus, bool big)
        {
            var sprite = kit.Art != null ? kit.Art.hereIcon : null;
            var layout = run.Layout;
            int here = run.LocalRoomIndex;
            if (sprite == null || here < 0 || here >= layout.Rooms.Count) return;
            var r = layout.Rooms[here];
            Vector2 pos = center + new Vector2((r.X - focus.x) * cell.x, (r.Y - focus.y) * cell.y) - cell / 2f;
            var size = new Vector2(r.W * cell.x - 1, r.H * cell.y - 1);
            Vector2 at = big ? pos + new Vector2(-4, size.y - 8) : pos + size / 2f - new Vector2(6, 6);
            var img = Box(content, "HereIcon", Round(at), new Vector2(12, 12), Color.white);
            img.sprite = sprite;
        }

        void DrawRoomIcon(RectTransform content, RouteMapArt art, NodeType type, Vector2 pos, Vector2 size)
        {
            var icon = art != null ? art.Icon(type) : null;
            if (icon != null)
            {
                float side = Mathf.Min(18f, size.y - 6f);
                var img = Box(content, "Icon", Round(pos + size / 2f - Vector2.one * side / 2f), new Vector2(side, side), Color.white);
                img.sprite = icon;
                img.preserveAspect = true;
            }
            else
            {
                var label = Label(content, "Name", Round(pos), size, TextAnchor.MiddleCenter);
                label.text = FloorMap.NameOf(type);
                label.fontSize = MenuKit.SmallSize;
                label.color = TypeColor(type);
                AddOutline(label);
            }
        }

        static Vector2 Round(Vector2 v) => new Vector2(Mathf.Round(v.x), Mathf.Round(v.y));

        static Color TypeColor(NodeType type) => type switch
        {
            NodeType.Shop => Hex(0xF0BE55),
            NodeType.Treasure => Hex(0x92E8FA),
            NodeType.Evolution => Hex(0xC683ED),
            NodeType.Elite => Hex(0xB86FD6),
            NodeType.Boss => Hex(0xED967D),
            NodeType.Hidden => Hex(0xF6FDFD),
            _ => Hex(0x8F8BC0),
        };

        // ---- 만들기 도우미 ----

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>색 상자 (부모의 왼쪽 아래 기준).</summary>
        Image Box(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = white;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void AddOutline(Text t)
        {
            t.gameObject.AddComponent<PixelOutline>().color = Frame;
        }

        Text Label(Transform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor) =>
            Label(parent, name, pos, size, anchor, Vector2.zero);

        Text Label(Transform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, Vector2 pivot)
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
