using System.Collections.Generic;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 갈래 지도 화면 (슬레이 더 스파이어처럼 왼쪽에서 오른쪽으로 칸이 이어진다).
    /// - 지도 고르기(RunDirector.Phase.MapSelect)일 때 뜬다. 이어진 다음 노드를 누르면 그 던전을 고른다.
    ///   여럿이면 모두 같은 노드를 골라야 출발한다. 노드 위 작은 네모가 누가 골랐는지다 (P1~P4 색).
    /// - 지도를 고르는 중에 ESC를 누르면 창을 닫고 움직일 수 있다. 닫힌 동안 [M]을 누르면 다시 연다.
    ///   다음 고르기 차례가 오면 다시 저절로 뜬다.
    /// - 던전 안에서 M을 누르고 있으면 보기만 한다.
    /// - 노드: 아이콘 = 방 종류, 아래 글자 = 던전 테마. 지나온 노드는 금색 테두리, 지금 노드는 하늘색 테두리.
    /// RunDirector가 처음 생길 때 스스로 하나 만든다. 화면은 640×360 기준으로 그린다.
    /// </summary>
    public class RouteMapView : MonoBehaviour
    {
        public static RouteMapView Instance { get; private set; }
        /// <summary>시험용 자동 조종: 켜면 지도에서 첫 번째로 고를 수 있는 노드를 스스로 고른다.</summary>
        public static bool AutoPick;

        const float WinW = 600, WinH = 300;
        const float AreaX0 = 44, AreaX1 = WinW - 44, AreaY0 = 72, AreaY1 = WinH - 66;
        const float Icon = 32;

        static readonly Color PathGold = MenuKit.Hex(0xF0BE55);
        static readonly Color NowCyan = MenuKit.Hex(0x92E8FA);
        static readonly Color LineDim = new Color(0.65f, 0.62f, 0.85f, 0.25f);
        static readonly Color LineOpen = new Color(0.9f, 0.9f, 1f, 0.85f);

        MenuKit kit;
        RouteMapArt art;
        CanvasScaler scaler;
        RectTransform root, panel;
        Text title, sub, hint, info;
        readonly List<(RectTransform rt, int index)> pulsing = new List<(RectTransform, int)>();
        string builtKey = "";
        PlayerMotor lockedMotor;
        /// <summary>지도 고르기 중에 ESC로 창을 닫아 둔 상태. 고르기가 끝나면 풀린다.</summary>
        bool hidden;
        Text closedHint;
        float autoPickAt = -1f;

        void Awake()
        {
            Instance = this;
            kit = new MenuKit();
            art = RouteMapArt.Load();
            root = MenuKit.MakeCanvas(gameObject, 120, out scaler);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Unlock();
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            var run = RunDirector.Instance;
            var kb = Keyboard.current;
            bool selecting = run != null && run.CurrentPhase == RunDirector.Phase.MapSelect && run.Route != null;
            bool peek = run != null && run.Route != null && run.CurrentPhase != RunDirector.Phase.Idle && !selecting
                        && kb != null && kb.mKey.isPressed && !PauseMenu.IsOpen;

            // ESC로 고르기 창 닫기 / M으로 다시 열기
            if (!selecting) hidden = false;
            else if (kb != null && !PauseMenu.IsOpen)
            {
                if (!hidden && kb.escapeKey.wasPressedThisFrame) hidden = true;
                else if (hidden && kb.mKey.wasPressedThisFrame) hidden = false;
            }
            ShowClosedHint(selecting && hidden);

            bool show = (selecting && !hidden) || peek;

            if (!show)
            {
                if (panel != null) { Destroy(panel.gameObject); panel = null; builtKey = ""; }
                Unlock();
                autoPickAt = -1f;
                return;
            }

            if (selecting) Lock(); else Unlock();
            string key = Key(run, selecting);
            if (key != builtKey)
            {
                builtKey = key;
                Build(run, selecting);
            }
            Pulse();

            if (selecting && AutoPick)
            {
                if (autoPickAt < 0f) autoPickAt = Time.unscaledTime + 0.6f;
                var nodes = run.SelectableNodes();
                if (Time.unscaledTime >= autoPickAt && nodes.Count > 0 && run.MyVote() < 0) run.Vote(nodes[0]);
            }
        }

        static string Key(RunDirector run, bool selecting)
        {
            var s = new System.Text.StringBuilder();
            s.Append(run.Route.Seed).Append('/').Append(run.Floor).Append('/').Append(run.Step).Append('/').Append(selecting).Append('/')
             .Append(run.PathCount).Append('/').Append(run.AtDoorCount).Append('/').Append(run.NeededAtDoor);
            for (int i = 0; i < run.VoteCount; i++) { var v = run.VoteAt(i); s.Append('|').Append(v.client).Append(':').Append(v.node); }
            return s.ToString();
        }

        void Lock()
        {
            var motor = PlayerMotor.Local;
            if (lockedMotor != null || motor == null || !motor.InputEnabled) return;
            motor.InputEnabled = false;
            lockedMotor = motor;
        }

        void Unlock()
        {
            if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
            lockedMotor = null;
        }

        /// <summary>고르기 창을 닫아 둔 동안 화면 위쪽에 다시 여는 키를 알려 준다.</summary>
        void ShowClosedHint(bool visible)
        {
            if (closedHint == null)
            {
                if (!visible) return;
                closedHint = kit.Label(root, "ClosedHint", new Vector2(0, 60), new Vector2(MenuKit.RefWidth, 12),
                    "[M] 지도 열기 - 다음 던전을 골라야 출발한다", TextAnchor.MiddleCenter, 8, MenuKit.Gold);
                if (closedHint.GetComponent<Outline>() == null)
                {
                    var outline = closedHint.gameObject.AddComponent<Outline>();
                    outline.effectColor = MenuKit.Frame;
                    outline.effectDistance = new Vector2(1, -1);
                }
            }
            if (closedHint.gameObject.activeSelf != visible) closedHint.gameObject.SetActive(visible);
        }

        // ---- 그리기 ----

        void Build(RunDirector run, bool selecting)
        {
            if (panel != null) Destroy(panel.gameObject);
            pulsing.Clear();
            MenuKit.EnsureEventSystem();
            panel = kit.Stretch(root, "RouteMap");
            var shade = kit.Box(panel, "Shade", Vector2.zero, Vector2.zero, MenuKit.Shade, selecting);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;

            var window = kit.Rect(panel, "Window", new Vector2((MenuKit.RefWidth - WinW) / 2f, (MenuKit.RefHeight - WinH) / 2f), new Vector2(WinW, WinH));
            kit.Skin(window, "Frame", Vector2.zero, new Vector2(WinW, WinH), kit.Art.window, MenuKit.Back, true);
            title = kit.Label(window, "Title", new Vector2(0, WinH - 32), new Vector2(WinW, 16), $"{run.Floor}층 지도", TextAnchor.MiddleCenter, 8, MenuKit.Gold);
            sub = kit.Label(window, "Sub", new Vector2(0, WinH - 46), new Vector2(WinW, 12),
                selecting ? "다음 던전을 고르세요   [ESC] 닫기" : "M을 떼면 닫힌다", TextAnchor.MiddleCenter, 8, MenuKit.DimText);
            info = kit.Label(window, "Info", new Vector2(0, 40), new Vector2(WinW, 12), "", TextAnchor.MiddleCenter);
            hint = kit.Label(window, "Hint", new Vector2(0, 24), new Vector2(WinW, 12), HintText(run, selecting), TextAnchor.MiddleCenter, 8, MenuKit.Gold);

            var route = run.Route;
            var selectable = selecting ? run.SelectableNodes() : new List<int>();
            int myVote = run.MyVote();
            int nextLayer = run.Step + 1;
            var lines = kit.Stretch(window, "Lines");
            var nodes = kit.Stretch(window, "Nodes");

            // 선
            for (int l = 0; l + 1 < route.LayerCount; l++)
            {
                foreach (var a in route.Layers[l])
                {
                    foreach (int bi in a.Next)
                    {
                        var b = route.Layers[l + 1][bi];
                        bool taken = run.ChoiceAt(l) == a.Index && run.ChoiceAt(l + 1) == b.Index;
                        bool open = selecting && l == run.Step && run.ChoiceAt(l) == a.Index && selectable.Contains(b.Index);
                        Line(lines, PosOf(route, a), PosOf(route, b), taken ? PathGold : open ? LineOpen : LineDim, taken || open ? 2 : 1);
                    }
                }
            }

            // 노드
            foreach (var layer in route.Layers)
            {
                foreach (var n in layer)
                {
                    var p = PosOf(route, n);
                    bool onPath = run.ChoiceAt(n.Layer) == n.Index && n.Layer <= run.Step;
                    bool isNow = onPath && n.Layer == run.Step;
                    bool canPick = selecting && n.Layer == nextLayer && selectable.Contains(n.Index);
                    bool past = n.Layer <= run.Step && !onPath;

                    if (onPath || canPick && myVote == n.Index)
                    {
                        // 테두리만 보이게 바깥 상자 위에 안쪽을 어둡게 덮는다
                        kit.Box(nodes, "Frame", p - Vector2.one * (Icon / 2 + 2), Vector2.one * (Icon + 4), isNow || myVote == n.Index ? NowCyan : PathGold);
                        kit.Box(nodes, "FrameInside", p - Vector2.one * (Icon / 2), Vector2.one * Icon, MenuKit.Back);
                    }

                    var sprite = art.Icon(n.Type);
                    var img = sprite != null ? kit.Picture(nodes, "Node", p - sprite.rect.size / 2f, sprite)
                                             : kit.Box(nodes, "Node", p - Vector2.one * 12, Vector2.one * 24, ColorOf(n.Type));
                    img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    img.rectTransform.anchoredPosition = p;
                    img.color = canPick || onPath ? Color.white : past ? new Color(1, 1, 1, 0.25f) : new Color(1, 1, 1, 0.55f);
                    if (canPick)
                    {
                        img.raycastTarget = true;
                        var b = img.gameObject.AddComponent<Button>();
                        b.targetGraphic = img;
                        b.transition = Selectable.Transition.None;
                        int index = n.Index;
                        b.onClick.AddListener(() => RunDirector.Instance?.Vote(index));
                        pulsing.Add((img.rectTransform, index));
                    }
                    AddHover(img.gameObject, n);

                    var theme = DungeonThemeSet.Get(n.Theme);
                    string name = theme != null ? (string.IsNullOrEmpty(theme.shortName) ? theme.displayName : theme.shortName) : "";
                    var label = kit.Label(nodes, "Theme", p + new Vector2(-30, -Icon / 2 - 12), new Vector2(60, 10), name, TextAnchor.MiddleCenter, 8,
                        theme != null ? theme.mapColor : MenuKit.TextColor);
                    if (!(canPick || onPath)) label.color = label.color * new Color(1, 1, 1, past ? 0.3f : 0.6f);

                    // 누가 골랐는지 (P1~P4 색 네모)
                    int k = 0;
                    for (int i = 0; i < run.VoteCount; i++)
                    {
                        var v = run.VoteAt(i);
                        if (v.node != n.Index || n.Layer != nextLayer || !selecting) continue;
                        kit.Box(nodes, "Vote", p + new Vector2(-10 + k * 6, Icon / 2 + 3), new Vector2(4, 4), PlayerColors.Get(SlotOf(v.client)));
                        k++;
                    }
                }
            }
        }

        string HintText(RunDirector run, bool selecting)
        {
            if (!selecting) return "";
            if (run.SelectableNodes().Count == 0) return "더 갈 곳이 없다";
            return run.NeededAtDoor > 1 ? $"모두 같은 던전을 고르면 출발한다 ({run.AtDoorCount}/{run.NeededAtDoor})" : "던전을 누르면 출발한다";
        }

        static int SlotOf(ulong clientId)
        {
            foreach (var p in PlayerNetwork.All) if (p != null && p.OwnerClientId == clientId) return p.Slot;
            return 0;
        }

        static Vector2 PosOf(RouteMap route, RouteNode n)
        {
            float t = route.LayerCount > 1 ? n.Layer / (float)(route.LayerCount - 1) : 0.5f;
            // 칸 안의 노드는 위아래로 넓게 벌려 그린다 (노드 1개면 가운데).
            int count = route.Layers[n.Layer].Count;
            float v = count > 1 ? Mathf.Lerp(0.08f, 0.92f, n.Index / (float)(count - 1)) : 0.5f;
            return new Vector2(Mathf.Round(Mathf.Lerp(AreaX0, AreaX1, t)), Mathf.Round(Mathf.Lerp(AreaY0, AreaY1, v)));
        }

        void Line(RectTransform parent, Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 d = b - a;
            var img = kit.Box(parent, "Line", a, new Vector2(d.magnitude, width), color);
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void AddHover(GameObject go, RouteNode n)
        {
            var g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var trigger = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                if (info == null) return;
                var theme = DungeonThemeSet.Get(n.Theme);
                info.text = $"{FloorMap.NameOf(n.Type)} · {(theme != null ? theme.displayName : "")}";
            });
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (info != null) info.text = ""; });
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);
        }

        void Pulse()
        {
            float s = 1f + 0.08f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            foreach (var (rt, _) in pulsing) if (rt != null) rt.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>아이콘이 없을 때 쓰는 노드 색 (MapView와 같은 색).</summary>
        static Color ColorOf(NodeType type) => type switch
        {
            NodeType.Combat => MenuKit.Hex(0x525994),
            NodeType.Elite => MenuKit.Hex(0xB25654),
            NodeType.Shop => MenuKit.Hex(0x4FA5CC),
            NodeType.Treasure => MenuKit.Hex(0xE59936),
            NodeType.Evolution => MenuKit.Hex(0x7D52B7),
            NodeType.Boss => MenuKit.Hex(0x3E0E27),
            _ => Color.gray
        };
    }
}
