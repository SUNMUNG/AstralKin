using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 별빛 나무 화면 (영구 성장, NK 12/4). 메뉴와 같은 픽셀 UI(MenuKit, 640×360 기준)로 그린다.
    /// - 아래 뿌리(별의 씨앗)에서 줄기가 자라 공격·생존·탐험·기술 4갈래로 갈라진다. 노드를 누르면 아래 칸에 설명과 사기 버튼이 나온다.
    /// - 노드 모양: 원 = 수치(여러 단계), 네모 = 해금, 마름모 = 고르기(짝 중 하나), 큰 팔각 = 큰 별.
    /// - 사는 것과 고르기 바꾸기는 판 밖(마을)에서만 된다. 판 중에는 보기만 한다.
    /// - 나무가 화면보다 높아서(2차 노드) 나무 칸은 위아래로 굴린다 (마우스 휠·끌기). 열면 뿌리(아래)부터 보인다.
    /// - F2(별빛 제단 MetaView가 받아서 연다), 마을의 별 관측소·상점 장소에서 열린다. ESC나 F2로 닫는다.
    /// TEMP: 색, 노드 크기, 위치는 느낌 보기용 임시값이다. 노드 아이콘은 아이템 아이콘을 빌려 쓴다 (최종 아이콘은 SH).
    /// </summary>
    public class MetaTreeView : MonoBehaviour
    {
        static MetaTreeView instance;

        // 화면 배치 (640×360 기준 px)
        const float TreeX = 10f, TreeY = 72f, TreeW = 620f, TreeH = 250f; // 위 머리줄(제목·버튼)과 겹치지 않게 (2차에서 262 → 250)
        const float CellX = 44.5f, CellY = 34f, OffsetX = 24f, OffsetY = 12f;

        static readonly Color Wood = new Color(0.78f, 0.6f, 0.38f);
        static readonly Color WoodDim = new Color(0.34f, 0.26f, 0.2f);
        static readonly Color LockedRing = new Color(0.32f, 0.32f, 0.4f);
        static readonly Color NotReadyRing = new Color(0.55f, 0.22f, 0.22f);
        static readonly Color FillLocked = new Color(0.05f, 0.05f, 0.1f);
        static readonly Color FillOpen = new Color(0.09f, 0.09f, 0.2f);
        static readonly Color WarnText = new Color(0.95f, 0.6f, 0.5f);

        static Color BranchColor(TreeBranch b) =>
            b == TreeBranch.Attack ? new Color(1f, 0.56f, 0.34f) :
            b == TreeBranch.Survival ? new Color(0.45f, 0.76f, 1f) :
            b == TreeBranch.Explore ? new Color(0.5f, 0.9f, 0.56f) :
            b == TreeBranch.Tech ? new Color(0.8f, 0.56f, 1f) : Wood;

        class NodeWidget
        {
            public TreeNode Node;
            public Image Ring, Fill, Icon, Select;
            public Text Level;
        }

        class LineWidget
        {
            public TreeNode Child;
            public Image Image;
        }

        MenuKit kit;
        CanvasScaler scaler;
        GameObject canvasGo;
        MenuKit.Chip starlightChip;
        Text nameLabel, levelLabel, effectLabel, noteLabel;
        Image detailIcon;
        Button actionButton;
        Text actionText;
        readonly List<NodeWidget> nodes = new List<NodeWidget>();
        readonly List<LineWidget> lines = new List<LineWidget>();
        readonly Dictionary<string, Sprite> shapes = new Dictionary<string, Sprite>();
        Dictionary<string, Sprite> icons;
        TreeNode selected;
        bool open;
        PlayerMotor lockedMotor;
        ScrollRect scroll;
        bool scrolledOnce;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MetaTreeView (별빛 나무)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MetaTreeView>();
        }

        public static bool IsOpen => instance != null && instance.open;

        public static void Open()
        {
            if (instance != null) instance.SetOpen(true);
        }

        public static void Close()
        {
            if (instance != null) instance.SetOpen(false);
        }

        void OnEnable() => MetaSave.Changed += Refresh;
        void OnDisable() => MetaSave.Changed -= Refresh;

        static bool InRun
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            }
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            if (open)
            {
                if (canvasGo == null) Build();
                MenuKit.EnsureEventSystem();
                canvasGo.SetActive(true);
                if (selected == null) selected = MetaTree.Find("atk");
                Refresh();
                if (!scrolledOnce && scroll != null)
                {
                    scrolledOnce = true;
                    Canvas.ForceUpdateCanvases();
                    scroll.verticalNormalizedPosition = 0f; // 처음 열면 뿌리부터
                }
                var motor = PlayerMotor.Local;
                if (motor != null && motor.InputEnabled)
                {
                    motor.InputEnabled = false;
                    lockedMotor = motor;
                }
            }
            else
            {
                if (canvasGo != null) canvasGo.SetActive(false);
                if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
                lockedMotor = null;
            }
        }

        void Update()
        {
            if (!open) return;
            MenuKit.UpdateScale(scaler);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
        }

        // ---------- 만들기 ----------

        void Build()
        {
            kit = new MenuKit();
            canvasGo = new GameObject("TreeCanvas");
            canvasGo.transform.SetParent(transform, false);
            var root = MenuKit.MakeCanvas(canvasGo, 500, out scaler); // HUD·인벤토리(빠른 칸)보다 위

            var shade = kit.Box(root, "Shade", Vector2.zero, Vector2.zero, MenuKit.Shade, true);
            shade.rectTransform.anchorMin = new Vector2(-2f, -2f);
            shade.rectTransform.anchorMax = new Vector2(3f, 3f);
            kit.Skin(root, "Panel", new Vector2(4, 4), new Vector2(632, 352), kit.Art.window, MenuKit.Back);

            // 머리: 제목, 별빛, 다른 화면 버튼
            kit.Label(root, "Title", new Vector2(34, 334), new Vector2(200, 14), "별빛 나무 · 영구 성장", TextAnchor.MiddleLeft, 8, MenuKit.Gold);
            // 12/8 SH: 별빛은 HUD 재화와 같은 판 (금테 판 + 픽셀랩 별빛 아이콘 + 숫자), 버튼 줄과 같은 높이
            starlightChip = kit.CurrencyChip(root, "Starlight", 170, 329, false, kit.Art.starlightIcon, MenuKit.Cyan);
            kit.Button(root, "Maps", new Vector2(398, 329), new Vector2(72, 20), "맵과 승천", () => { SetOpen(false); MetaView.Open(MetaView.Tab.Maps); });
            kit.Button(root, "Codex", new Vector2(474, 329), new Vector2(64, 20), "도감", () => { SetOpen(false); MetaView.Open(MetaView.Tab.Codex); });
            kit.Button(root, "Close", new Vector2(542, 329), new Vector2(82, 20), "닫기 (F2)", () => SetOpen(false));

            // 나무 칸: 보이는 창(viewport) 안에서 나무(content)를 위아래로 굴린다
            var viewport = kit.Rect(root, "TreeView", new Vector2(TreeX, TreeY), new Vector2(TreeW, TreeH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>(); // 빈 곳에서도 휠·끌기를 받는다
            catcher.color = Color.clear;
            float contentH = ContentHeight();
            var tree = kit.Rect(viewport, "Tree", Vector2.zero, new Vector2(TreeW, contentH));
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = tree;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = ScrollStep;
            if (contentH > TreeH)
                kit.Label(root, "ScrollHint", new Vector2(300, 334), new Vector2(94, 14), "휠·끌기: 위아래", TextAnchor.MiddleRight, 8, MenuKit.DimText);
            var lineLayer = kit.Rect(tree, "Lines", Vector2.zero, new Vector2(TreeW, contentH));
            var nodeLayer = kit.Rect(tree, "Nodes", Vector2.zero, new Vector2(TreeW, contentH));

            // 갈래 이름
            BranchLabel(tree, TreeBranch.Tech, new Vector2(1.1f, 2.45f));
            BranchLabel(tree, TreeBranch.Attack, new Vector2(3.7f, 2.05f));
            BranchLabel(tree, TreeBranch.Survival, new Vector2(8.3f, 2.05f));
            BranchLabel(tree, TreeBranch.Explore, new Vector2(11f, 2.45f));

            // 줄기·가지 선 (앞 노드 → 노드). 앞이 고르기 짝이면 짝 두 노드의 가운데에서 나온다
            foreach (var n in MetaTree.Nodes)
            {
                if (string.IsNullOrEmpty(n.Parent)) continue;
                Vector2 from;
                var parent = MetaTree.Find(n.Parent);
                if (parent != null) from = NodePos(parent.Pos);
                else
                {
                    from = Vector2.zero;
                    int count = 0;
                    foreach (var p in MetaTree.PairNodes(n.Parent)) { from += NodePos(p.Pos); count++; }
                    if (count > 0) from /= count;
                }
                float thick = n.Branch == TreeBranch.Trunk || (parent != null && parent.Branch == TreeBranch.Trunk) ? 4f : 2f;
                lines.Add(new LineWidget { Child = n, Image = Line(lineLayer, from, NodePos(n.Pos), thick) });
            }
            // 고르기 짝 사이를 잇는 점선 느낌의 짧은 선
            var seenPairs = new HashSet<string>();
            foreach (var n in MetaTree.Nodes)
            {
                if (n.Kind != TreeNodeKind.Choice || !seenPairs.Add(n.Pair)) continue;
                var list = new List<TreeNode>(MetaTree.PairNodes(n.Pair));
                if (list.Count == 2)
                {
                    var img = Line(lineLayer, NodePos(list[0].Pos), NodePos(list[1].Pos), 1f);
                    img.color = new Color(1f, 1f, 1f, 0.25f);
                }
            }

            foreach (var n in MetaTree.Nodes) nodes.Add(MakeNode(nodeLayer, n));

            // 아래: 설명 칸
            var detail = kit.Skin(root, "Detail", new Vector2(12, 10), new Vector2(616, 58), null, new Color(0.04f, 0.04f, 0.12f));
            var iconBack = kit.Box(detail.transform, "IconBack", new Vector2(8, 11), new Vector2(36, 36), new Color(0.1f, 0.1f, 0.22f));
            detailIcon = kit.Picture(iconBack.transform, "Icon", new Vector2(2, 2), null);
            detailIcon.rectTransform.sizeDelta = new Vector2(32, 32);
            detailIcon.preserveAspect = true;
            nameLabel = kit.Label(detail.transform, "Name", new Vector2(52, 40), new Vector2(330, 12), "", TextAnchor.MiddleLeft, 8, MenuKit.Gold);
            levelLabel = kit.Label(detail.transform, "Level", new Vector2(330, 40), new Vector2(150, 12), "", TextAnchor.MiddleRight, 8, MenuKit.Cyan);
            effectLabel = kit.Label(detail.transform, "Effect", new Vector2(52, 25), new Vector2(430, 12), "", TextAnchor.MiddleLeft, 8);
            noteLabel = kit.Label(detail.transform, "Note", new Vector2(52, 10), new Vector2(430, 12), "", TextAnchor.MiddleLeft, 8, MenuKit.DimText);
            actionButton = kit.Button(detail.transform, "Action", new Vector2(492, 14), new Vector2(116, 30), "", OnAction);
            actionText = actionButton.GetComponentInChildren<Text>();

            canvasGo.SetActive(false);
        }

        void BranchLabel(Transform parent, TreeBranch b, Vector2 cell)
        {
            var p = NodePos(cell);
            kit.Label(parent, "Branch_" + b, p - new Vector2(30, 6), new Vector2(60, 12), MetaTree.BranchName(b), TextAnchor.MiddleCenter, 8, BranchColor(b) * 0.85f);
        }

        static Vector2 NodePos(Vector2 cell) => new Vector2(OffsetX + cell.x * CellX, OffsetY + cell.y * CellY);

        /// <summary>TEMP: 휠 한 칸에 굴리는 양(px), 나무 맨 위 여백.</summary>
        const float ScrollStep = 24f, TopMargin = 26f;

        /// <summary>나무 전체 높이 (가장 높은 노드 + 여백). 보이는 칸보다 작으면 칸 높이.</summary>
        static float ContentHeight()
        {
            float top = 0f;
            foreach (var n in MetaTree.Nodes) top = Mathf.Max(top, NodePos(n.Pos).y);
            return Mathf.Max(TreeH, top + TopMargin);
        }

        Image Line(Transform parent, Vector2 a, Vector2 b, float thick)
        {
            var d = b - a;
            var img = kit.Box(parent, "Line", a, new Vector2(d.magnitude, thick), WoodDim);
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return img;
        }

        NodeWidget MakeNode(Transform parent, TreeNode n)
        {
            int size = n.Kind == TreeNodeKind.Keystone || n.Kind == TreeNodeKind.Root ? 30 : 24;
            string shape = n.Kind == TreeNodeKind.Unlock ? "square" : n.Kind == TreeNodeKind.Choice ? "diamond" : n.Kind == TreeNodeKind.Keystone ? "octagon" : "circle";
            if (n.Kind == TreeNodeKind.Choice) size = 26;
            var center = NodePos(n.Pos);
            var w = new NodeWidget { Node = n };

            // 고른 노드 테두리 (뒤)
            w.Select = Shape(parent, "Select_" + n.Id, center, shape, size + 6, MenuKit.Cyan);
            w.Select.gameObject.SetActive(false);
            w.Ring = Shape(parent, "Node_" + n.Id, center, shape, size, LockedRing);
            w.Ring.raycastTarget = true;
            w.Fill = Shape(w.Ring.transform, "Fill", new Vector2(size / 2f, size / 2f), shape, size - 4, FillLocked);
            var icon = Icon(n.IconItem);
            w.Icon = kit.Picture(w.Ring.transform, "Icon", new Vector2(size / 2f - 8f, size / 2f - 8f), icon);
            w.Icon.rectTransform.sizeDelta = new Vector2(16, 16);
            w.Icon.preserveAspect = true;
            if (n.MaxLevel > 1)
                w.Level = kit.Label(w.Ring.transform, "Level", new Vector2(size - 10f, -5f), new Vector2(18, 9), "", TextAnchor.MiddleCenter, 8, MenuKit.TextColor);
            var button = w.Ring.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { selected = n; Refresh(); });
            return w;
        }

        Image Shape(Transform parent, string name, Vector2 center, string shape, int size, Color color)
        {
            var img = kit.Picture(parent, name, center - new Vector2(size / 2f, size / 2f), ShapeSprite(shape, size));
            img.color = color;
            return img;
        }

        /// <summary>노드 모양 그림 (흰색, 픽셀 그대로). 크기마다 한 번 만든다.</summary>
        Sprite ShapeSprite(string shape, int size)
        {
            string key = shape + size;
            if (shapes.TryGetValue(key, out var s)) return s;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "TreeShape_" + key };
            var px = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - r), dy = Mathf.Abs(y + 0.5f - r);
                    bool inside = shape == "square" ? dx <= r - 0.5f && dy <= r - 0.5f && dx + dy <= r * 1.7f
                        : shape == "diamond" ? dx + dy <= r
                        : shape == "octagon" ? Mathf.Max(dx, dy) <= r && dx + dy <= r * 1.42f
                        : dx * dx + dy * dy <= r * r;
                    px[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            shapes[key] = s;
            return s;
        }

        Sprite Icon(string itemId)
        {
            if (icons == null)
            {
                icons = new Dictionary<string, Sprite>();
                var db = ItemDrops.Database;
                if (db == null) db = Resources.Load<ItemDatabase>("ItemDatabase");
                if (db != null)
                    foreach (var it in db.items)
                        if (it != null && it.icon != null) icons[it.Id] = it.icon;
            }
            return itemId != null && icons.TryGetValue(itemId, out var s) ? s : null;
        }

        // ---------- 다시 그리기 ----------

        void Refresh()
        {
            if (canvasGo == null || !open) return;
            starlightChip.Set($"{MetaSave.Starlight:#,0}");

            foreach (var w in nodes)
            {
                var n = w.Node;
                int level = MetaSave.NodeLevel(n.Id);
                bool active = MetaSave.ActiveLevel(n) > 0 || n.Kind == TreeNodeKind.Root;
                bool owned = level > 0;
                bool canReach = MetaSave.ParentOwned(n);
                bool notReady = !string.IsNullOrEmpty(n.NotReady);
                var color = BranchColor(n.Branch);
                bool max = owned && level >= n.MaxLevel;

                if (active)
                {
                    w.Ring.color = max && n.MaxLevel > 1 ? MenuKit.Gold : color;
                    w.Fill.color = Color.Lerp(FillOpen, color, 0.45f);
                    w.Icon.color = Color.white;
                }
                else if (owned) // 고르기에서 고르지 않은 쪽
                {
                    w.Ring.color = color * 0.55f;
                    w.Fill.color = FillOpen;
                    w.Icon.color = new Color(1f, 1f, 1f, 0.55f);
                }
                else if (canReach && !notReady)
                {
                    w.Ring.color = color * 0.75f;
                    w.Fill.color = FillOpen;
                    w.Icon.color = new Color(1f, 1f, 1f, 0.8f);
                }
                else
                {
                    w.Ring.color = notReady ? NotReadyRing : LockedRing;
                    w.Fill.color = FillLocked;
                    w.Icon.color = new Color(0.55f, 0.55f, 0.6f, 0.45f);
                }
                var c = w.Ring.color;
                w.Ring.color = new Color(c.r, c.g, c.b, 1f);
                if (w.Level != null)
                {
                    w.Level.text = $"{level}/{n.MaxLevel}";
                    w.Level.color = max ? MenuKit.Gold : owned ? MenuKit.TextColor : MenuKit.DimText;
                }
                w.Select.gameObject.SetActive(selected == n);
            }

            foreach (var l in lines)
            {
                bool lit = MetaSave.NodeLevel(l.Child.Id) > 0;
                l.Image.color = lit ? (l.Child.Branch == TreeBranch.Trunk ? Wood : BranchColor(l.Child.Branch)) : WoodDim;
            }

            DrawDetail();
        }

        void DrawDetail()
        {
            var n = selected;
            if (n == null) return;
            int level = MetaSave.NodeLevel(n.Id);
            detailIcon.sprite = Icon(n.IconItem);
            detailIcon.enabled = detailIcon.sprite != null;
            nameLabel.text = $"{n.Name}   [{MetaTree.BranchName(n.Branch)} · {MetaTree.KindName(n.Kind)}]";
            levelLabel.text = n.Kind == TreeNodeKind.Root ? "" : n.MaxLevel > 1 ? $"{level}/{n.MaxLevel}단계" : level > 0 ? "열림" : "닫힘";

            string effect;
            if (n.Kind == TreeNodeKind.Root) effect = n.Desc;
            else if (n.MaxLevel > 1)
                effect = level <= 0 ? "1단계: " + n.DescribeValue(1)
                    : level >= n.MaxLevel ? "지금: " + n.DescribeValue(level)
                    : $"지금: {n.DescribeValue(level)}   →   다음: {n.DescribeValue(level + 1)}";
            else effect = n.DescribeValue(1);
            effectLabel.text = effect;

            // 버튼과 아래 줄
            string note = n.Flavor;
            string button;
            bool interactable;
            bool canBuy = MetaSave.CanBuyNode(n, out string reason);
            bool pairOwned = n.Kind == TreeNodeKind.Choice && MetaSave.PairOwned(n.Pair);
            if (n.Kind == TreeNodeKind.Root) { button = "뿌리"; interactable = false; }
            else if (pairOwned)
            {
                bool chosen = MetaSave.Chosen(n.Pair) == n.Id;
                button = chosen ? "고른 것" : "바꾸기 (무료)";
                interactable = !chosen && !InRun;
                var other = OtherInPair(n);
                note = chosen ? $"고르기: '{other?.Name}'(으)로 언제든 무료로 바꿀 수 있다 (판 밖에서)" : "고르기: 짝 중 하나만 켜진다. 바꾸면 이쪽이 켜진다";
            }
            else if (level >= n.MaxLevel) { button = "최대"; interactable = false; }
            else
            {
                int cost = n.Cost(level);
                button = (n.Kind == TreeNodeKind.Choice ? "고르기" : level > 0 ? "강화" : "열기") + $" ({cost})";
                interactable = canBuy && !InRun;
                if (!canBuy) note = reason;
                else if (n.Kind == TreeNodeKind.Choice) note = $"고르기: '{OtherInPair(n)?.Name}'와(과) 짝이다. 하나를 열면 둘 중 하나를 골라 쓴다";
            }
            if (InRun && n.Kind != TreeNodeKind.Root) note = "판이 진행 중이라 보기만 할 수 있다. 사는 것은 판 밖에서 한다.";
            noteLabel.text = note ?? "";
            noteLabel.color = !canBuy && !pairOwned && level < n.MaxLevel && n.Kind != TreeNodeKind.Root && string.IsNullOrEmpty(n.Flavor) ? WarnText : MenuKit.DimText;
            actionText.text = button;
            actionButton.interactable = interactable;
        }

        static TreeNode OtherInPair(TreeNode n)
        {
            foreach (var p in MetaTree.PairNodes(n.Pair)) if (p != n) return p;
            return null;
        }

        void OnAction()
        {
            var n = selected;
            if (n == null || InRun) return;
            if (n.Kind == TreeNodeKind.Choice && MetaSave.PairOwned(n.Pair)) MetaSave.TrySwitchChoice(n.Id);
            else MetaSave.TryBuyNode(n.Id);
            Refresh();
        }
    }
}
