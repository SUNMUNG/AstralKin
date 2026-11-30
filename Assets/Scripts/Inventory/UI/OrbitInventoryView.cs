using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UI = UnityEngine.UI;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 인벤토리 화면 (Tab으로 열고 닫는다).
    /// 왼쪽: 과녁 모양 궤도 (고리 3겹 × 바퀴살 6칸 + 가운데 핵), 고리별 회전 버튼, 6축 효과.
    /// 오른쪽: 보관함, 고른 아이템 설명, 궤도에 넣기 / 분해 / 동료에게 주기.
    /// 새 아이템을 얻으면 넣을 수 있는 칸이 금색으로 표시되고, 칸을 누르면 들어간다.
    ///
    /// HUD(SH)와 같은 방식으로 만든다: 그림 파일 없이 코드로 uGUI를 만들고, 게임 내부 해상도(640×360) 기준 픽셀로 놓고,
    /// Pixel Perfect Camera와 같은 정수 배율로 키운다.
    /// TEMP: 모양·색·글꼴은 UI 그림이 나오기 전까지 쓰는 임시 모양이다. 규칙은 PlayerInventory / OrbitInventory에 있다.
    /// </summary>
    public class OrbitInventoryView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int StashColumns = 10;
        const int StashRows = 4;

        static readonly Vector2 Center = new Vector2(190f, 190f);
        static readonly float[] RingSlotRadius = { 88f, 60f, 32f, 0f };   // 바깥, 중간, 안쪽, 핵
        static readonly float[] RingDiscRadius = { 102f, 74f, 46f, 18f };
        static readonly string[] RingNames = { "바깥", "중간", "안쪽", "핵" };
        static readonly string[] AxisNames = { "공격", "치명", "속도", "방어", "흡혈", "행운" };
        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        static readonly string[] TagNames = { "-", "별", "달", "유성", "성운" };
        static readonly string[] TagShort = { "", "별", "달", "유", "성" }; // 칸 안에 들어가는 한 글자

        static readonly Color Dim = new Color(0.004f, 0.016f, 0.03f, 0.7f);
        static readonly Color PanelColor = Hex(0x151342);
        static readonly Color FrameColor = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color SlotEmpty = Hex(0x0B0A2A);
        static readonly Color Highlight = Hex(0xF0BE55);
        static readonly Color Selected = Hex(0x92E8FA);
        static readonly Color LockedColor = Hex(0x0A0A1C);
        static readonly Color ButtonColor = Hex(0x652B96);
        static readonly Color ButtonOff = Hex(0x2A2848);
        static readonly Color[] RingColors = { Hex(0x24226A), Hex(0x302E84), Hex(0x3C3A9E), Hex(0x4A48B8) };
        static readonly Color[] GradeColors = { Hex(0xE6ECF7), Hex(0x7BBDF2), Hex(0xF0BE55), Hex(0xE58AD8) };

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        class SlotWidget
        {
            public UI.Image Frame;
            public UI.Image Fill;
            public UI.Text Label;
        }

        class ButtonWidget
        {
            public GameObject Root;
            public UI.Button Button;
            public UI.Image Image;
            public UI.Text Label;
        }

        UI.CanvasScaler scaler;
        Font font;
        Sprite white;
        Sprite disc;
        RectTransform root;
        GameObject panel;
        UI.Text toast;

        readonly SlotWidget[][] orbitSlots = new SlotWidget[4][];
        readonly UI.Image[] ringDiscs = new UI.Image[4];
        readonly UI.Text[] axisLabels = new UI.Text[OrbitInventory.Spokes];
        readonly ButtonWidget[][] rotateButtons = new ButtonWidget[3][];
        readonly SlotWidget[] stashSlots = new SlotWidget[StashColumns * StashRows];
        readonly ButtonWidget[] giveButtons = new ButtonWidget[3];
        readonly List<PlayerNetwork> giveTargets = new List<PlayerNetwork>();
        UI.Text stashTitle, detailText, pendingText, messageText;
        ButtonWidget placeButton, dismantleButton, pendingStashButton;

        PlayerInventory inventory;
        bool open;
        bool dirty = true;
        int selectedStash = -1;
        bool placingFromStash;
        bool hasOrbitSelection;
        OrbitRing selectedRing;
        int selectedSpoke;
        string message = "";
        string toastText = "";
        float toastUntil;

        /// <summary>화면이 열려 있는지.</summary>
        public bool IsOpen => open;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "InventoryWhite";
            disc = MakeDisc(128);
            Build();
            SetOpen(false);
        }

        void OnDestroy()
        {
            Bind(null);
        }

        // ---- 열고 닫기, 매 프레임 ----

        void Update()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            var local = PlayerInventory.Local;
            if (local != inventory) Bind(local);

            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame && inventory != null) SetOpen(!open);
            if (open && inventory == null) SetOpen(false);

            if (open && dirty) Refresh();
            UpdateToast();
        }

        void Bind(PlayerInventory next)
        {
            if (inventory != null)
            {
                inventory.Changed -= MarkDirty;
                inventory.Acquired -= OnAcquired;
            }
            inventory = next;
            if (inventory != null)
            {
                inventory.Changed += MarkDirty;
                inventory.Acquired += OnAcquired;
            }
            ClearSelection();
            dirty = true;
        }

        void MarkDirty() => dirty = true;

        void OnAcquired(ItemData item, bool wentToStash)
        {
            toastText = wentToStash ? $"획득: {item.displayName} (넣을 칸이 없어 보관함으로)" : $"획득: {item.displayName}";
            toastUntil = Time.unscaledTime + 4f;
        }

        /// <summary>화면을 열거나 닫는다. 열려 있는 동안은 플레이어가 움직이지 않는다.</summary>
        public void SetOpen(bool value)
        {
            open = value;
            panel.SetActive(open);
            var motor = PlayerMotor.Local;
            if (motor != null && !motor.IsDowned) motor.InputEnabled = !open;
            if (open)
            {
                EnsureEventSystem();
                message = "";
                dirty = true;
            }
            else ClearSelection();
        }

        void UpdateToast()
        {
            string text = "";
            if (!open && inventory != null)
            {
                if (Time.unscaledTime < toastUntil) text = toastText;
                if (inventory.PendingCount > 0) text += (text.Length > 0 ? "\n" : "") + $"넣을 아이템 {inventory.PendingCount}개 - [Tab]";
            }
            if (toast.text != text) toast.text = text;
        }

        static void EnsureEventSystem()
        {
            // 버튼을 누르려면 씬에 EventSystem이 하나 있어야 한다. 없으면 만든다.
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();
        }

        // ---- 누르기 ----

        void ClearSelection()
        {
            selectedStash = -1;
            placingFromStash = false;
            hasOrbitSelection = false;
        }

        /// <summary>지금 "칸을 골라 넣는 중"인 아이템 (새로 얻은 아이템이 먼저, 그다음 보관함에서 고른 아이템).</summary>
        ItemData PlacingItem()
        {
            if (inventory == null) return null;
            if (inventory.Pending != null) return inventory.Pending;
            if (placingFromStash && selectedStash >= 0 && selectedStash < inventory.Stash.Count) return inventory.Stash[selectedStash];
            return null;
        }

        /// <summary>궤도 칸을 눌렀을 때 (버튼이 부른다. 자동 시험에서도 부를 수 있다).</summary>
        public void ClickOrbitSlot(OrbitRing ring, int spoke)
        {
            if (inventory == null) return;
            var placing = PlacingItem();
            if (placing != null && inventory.Orbit.CanPlace(placing, ring, spoke))
            {
                bool ok = inventory.Pending != null ? inventory.PlacePending(ring, spoke) : inventory.PlaceFromStash(selectedStash, ring, spoke);
                if (ok)
                {
                    message = $"{placing.displayName} → {RingNames[(int)ring]}" + (ring == OrbitRing.Core ? "" : $" {AxisNames[spoke]} 칸");
                    ClearSelection();
                }
            }
            else
            {
                selectedStash = -1;
                placingFromStash = false;
                hasOrbitSelection = inventory.Orbit.Get(ring, spoke) != null;
                selectedRing = ring;
                selectedSpoke = spoke;
                if (placing != null) message = "그 칸에는 넣을 수 없어요 (닫힌 고리, 찬 칸, 또는 등급이 높음)";
            }
            dirty = true;
        }

        /// <summary>보관함 칸을 눌렀을 때.</summary>
        public void ClickStashSlot(int index)
        {
            if (inventory == null || index < 0 || index >= inventory.Stash.Count) return;
            hasOrbitSelection = false;
            placingFromStash = false;
            selectedStash = index;
            message = "";
            dirty = true;
        }

        /// <summary>고리 회전 버튼. direction +1은 시계 방향.</summary>
        public void ClickRotate(OrbitRing ring, int direction)
        {
            if (inventory == null) return;
            if (inventory.Orbit.Rotate(ring, direction)) message = $"{RingNames[(int)ring]} 고리를 돌렸어요";
            hasOrbitSelection = false;
            dirty = true;
        }

        /// <summary>"궤도에 넣기" 버튼: 고른 보관함 아이템을 넣을 칸을 고르는 상태로 바꾼다.</summary>
        public void ClickPlaceFromStash()
        {
            if (inventory == null || selectedStash < 0 || selectedStash >= inventory.Stash.Count) return;
            if (inventory.Pending != null) { message = "새로 얻은 아이템부터 넣어 주세요"; dirty = true; return; }
            var item = inventory.Stash[selectedStash];
            if (!inventory.Orbit.HasRoomFor(item)) { message = "넣을 수 있는 칸이 없어요"; dirty = true; return; }
            placingFromStash = true;
            message = "넣을 칸을 고르세요 (금색 칸)";
            dirty = true;
        }

        /// <summary>"분해" 버튼.</summary>
        public void ClickDismantle()
        {
            if (inventory == null || selectedStash < 0 || selectedStash >= inventory.Stash.Count) return;
            string name = inventory.Stash[selectedStash].displayName;
            int gain = inventory.Dismantle(selectedStash);
            message = $"{name} 분해: 재화 +{gain}";
            ClearSelection();
            dirty = true;
        }

        /// <summary>"주기" 버튼 (몇 번째 동료인지).</summary>
        public void ClickGive(int targetSlot)
        {
            if (inventory == null || selectedStash < 0 || selectedStash >= inventory.Stash.Count) return;
            if (targetSlot < 0 || targetSlot >= giveTargets.Count) return;
            string name = inventory.Stash[selectedStash].displayName;
            var target = giveTargets[targetSlot];
            if (inventory.GiveTo(selectedStash, target)) message = $"{name} → P{target.OwnerClientId}에게 줬어요";
            ClearSelection();
            dirty = true;
        }

        /// <summary>"보관함으로" 버튼: 새로 얻은 아이템을 궤도에 넣지 않고 보관함으로 보낸다.</summary>
        public void ClickPendingToStash()
        {
            if (inventory == null || inventory.Pending == null) return;
            message = $"{inventory.Pending.displayName} → 보관함";
            inventory.SendPendingToStash();
            dirty = true;
        }

        // ---- 그리기 ----

        void Refresh()
        {
            dirty = false;
            if (inventory == null) return;
            var orbit = inventory.Orbit;
            var placing = PlacingItem();
            if (selectedStash >= inventory.Stash.Count) ClearSelection();

            // 궤도
            for (int r = 0; r < 4; r++)
            {
                var ring = (OrbitRing)r;
                bool unlocked = orbit.IsUnlocked(ring);
                ringDiscs[r].color = unlocked ? RingColors[r] : LockedColor;
                for (int s = 0; s < orbitSlots[r].Length; s++)
                {
                    var w = orbitSlots[r][s];
                    var item = orbit.Get(ring, s);
                    bool canPlace = placing != null && orbit.CanPlace(placing, ring, s);
                    bool isSelected = hasOrbitSelection && selectedRing == ring && selectedSpoke == s;
                    w.Frame.color = canPlace ? Highlight : isSelected ? Selected : FrameColor;
                    w.Fill.color = item != null ? GradeColors[(int)item.grade] : unlocked ? SlotEmpty : LockedColor;
                    w.Label.text = item != null ? TagShort[(int)item.tag] : "";
                    w.Label.color = FrameColor;
                }
                if (r < 3)
                    foreach (var b in rotateButtons[r])
                    {
                        b.Button.interactable = unlocked;
                        b.Image.color = unlocked ? ButtonColor : ButtonOff;
                    }
            }
            for (int a = 0; a < OrbitInventory.Spokes; a++)
                axisLabels[a].text = $"{AxisNames[a]}\n+{inventory.AxisPercent((OrbitAxis)a):0.#}%";

            // 보관함
            stashTitle.text = $"보관함 ({inventory.Stash.Count})" + (inventory.Stash.Count > stashSlots.Length ? $"  앞의 {stashSlots.Length}개만 보임" : "");
            for (int i = 0; i < stashSlots.Length; i++)
            {
                var w = stashSlots[i];
                var item = i < inventory.Stash.Count ? inventory.Stash[i] : null;
                w.Frame.color = i == selectedStash ? Selected : FrameColor;
                w.Fill.color = item != null ? GradeColors[(int)item.grade] : SlotEmpty;
                w.Label.text = item != null ? TagShort[(int)item.tag] : "";
                w.Label.color = FrameColor;
            }

            // 새로 얻은 아이템
            bool hasPending = inventory.Pending != null;
            pendingText.text = hasPending
                ? $"새 아이템: {Describe(inventory.Pending)}\n금색 칸을 눌러 넣으세요" + (inventory.PendingCount > 1 ? $" (뒤에 {inventory.PendingCount - 1}개 더)" : "")
                : "";
            pendingStashButton.Root.SetActive(hasPending);

            // 설명
            ItemData shown = null;
            string extra = "";
            if (selectedStash >= 0)
            {
                shown = inventory.Stash[selectedStash];
                if (!orbit.HasRoomFor(shown)) extra = "\n지금은 넣을 수 있는 칸이 없어요";
            }
            else if (hasOrbitSelection)
            {
                shown = orbit.Get(selectedRing, selectedSpoke);
                if (shown != null)
                    extra = selectedRing == OrbitRing.Core
                        ? "\n핵 칸 (효과는 아직 정해지지 않음)"
                        : $"\n{RingNames[(int)selectedRing]} 고리, {AxisNames[selectedSpoke]} 칸\n궤도에서는 상점에서만 뺄 수 있어요";
            }
            detailText.text = shown != null ? Describe(shown) + (string.IsNullOrEmpty(shown.description) ? "" : "\n" + shown.description) + extra : "아이템을 누르면 설명이 나와요";

            // 보관함 아이템 버튼
            bool stashSelected = selectedStash >= 0;
            SetButton(placeButton, stashSelected && !hasPending, placingFromStash ? "칸 고르는 중" : "궤도에 넣기");
            int gain = stashSelected && inventory.Config != null ? inventory.Config.DismantleValue(inventory.Stash[selectedStash].grade) : 0;
            SetButton(dismantleButton, stashSelected, stashSelected ? $"분해 (+{gain})" : "분해");

            giveTargets.Clear();
            foreach (var p in PlayerNetwork.All)
                if (p != PlayerNetwork.LocalPlayer && giveTargets.Count < giveButtons.Length) giveTargets.Add(p);
            for (int i = 0; i < giveButtons.Length; i++)
            {
                bool has = i < giveTargets.Count;
                giveButtons[i].Root.SetActive(has);
                if (has) SetButton(giveButtons[i], stashSelected, $"P{giveTargets[i].OwnerClientId}에게 주기");
            }

            messageText.text = message;
        }

        static string Describe(ItemData item)
        {
            return $"{item.displayName}  [{GradeNames[(int)item.grade]} · {TagNames[(int)item.tag]} · 수치 {item.value:0.#}]";
        }

        void SetButton(ButtonWidget b, bool enabled, string label)
        {
            b.Button.interactable = enabled;
            b.Image.color = enabled ? ButtonColor : ButtonOff;
            b.Label.text = label;
        }

        // ---- 만들기 ----

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 200; // HUD(100)보다 위
            scaler = gameObject.AddComponent<UI.CanvasScaler>();
            scaler.uiScaleMode = UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            gameObject.AddComponent<UI.GraphicRaycaster>();

            root = NewRect("Root", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);

            // 닫혀 있을 때도 보이는 알림 (오른쪽 아래)
            toast = Label(root, "Toast", new Vector2(RefWidth - 260, 44), new Vector2(250, 24), TextAnchor.LowerRight);

            var panelRect = NewRect("Panel", root);
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = panelRect.offsetMax = Vector2.zero;
            panel = panelRect.gameObject;

            var dim = Box(panelRect, "Dim", Vector2.zero, new Vector2(RefWidth, RefHeight), Dim);
            dim.raycastTarget = true; // 뒤쪽이 눌리지 않게
            Box(panelRect, "Frame", new Vector2(15, 9), new Vector2(610, 342), FrameColor);
            Box(panelRect, "Back", new Vector2(16, 10), new Vector2(608, 340), PanelColor);
            Label(panelRect, "Title", new Vector2(24, 334), new Vector2(300, 12), TextAnchor.MiddleLeft).text = "궤도 인벤토리   [Tab] 닫기";

            BuildOrbit(panelRect);
            BuildStash(panelRect);

            messageText = Label(panelRect, "Message", new Vector2(24, 14), new Vector2(590, 12), TextAnchor.MiddleLeft);
            messageText.color = Highlight;
        }

        void BuildOrbit(RectTransform parent)
        {
            // 고리: 큰 원부터 겹쳐 그린다
            for (int r = 0; r < 4; r++)
            {
                float rad = RingDiscRadius[r];
                Box(parent, RingNames[r] + "Edge", Center - Vector2.one * (rad + 1), Vector2.one * (rad + 1) * 2, FrameColor).sprite = disc;
                ringDiscs[r] = Box(parent, RingNames[r] + "Disc", Center - Vector2.one * rad, Vector2.one * rad * 2, RingColors[r]);
                ringDiscs[r].sprite = disc;
            }
            // 바퀴살 선
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                var line = Box(parent, "Spoke" + s, Center, new Vector2(1, RingDiscRadius[0]), new Color(0f, 0f, 0f, 0.35f));
                line.rectTransform.pivot = new Vector2(0.5f, 0f);
                line.rectTransform.anchoredPosition = Center;
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, -60f * s);
            }
            // 칸
            for (int r = 0; r < 4; r++)
            {
                var ring = (OrbitRing)r;
                int count = OrbitInventory.SlotCount(ring);
                orbitSlots[r] = new SlotWidget[count];
                for (int s = 0; s < count; s++)
                {
                    int spoke = s;
                    Vector2 pos = r == 3 ? Center : Polar(RingSlotRadius[r], s);
                    orbitSlots[r][s] = Slot(parent, $"Slot_{RingNames[r]}_{s}", pos - new Vector2(9, 9), 18, () => ClickOrbitSlot(ring, spoke));
                }
            }
            // 축 이름과 효과
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                Vector2 pos = Polar(RingDiscRadius[0] + 18f, s);
                axisLabels[s] = Label(parent, "Axis" + s, pos - new Vector2(22, 10), new Vector2(44, 20), TextAnchor.MiddleCenter);
            }
            // 고리별 회전 버튼 (궤도 왼쪽 아래)
            for (int r = 0; r < 3; r++)
            {
                var ring = (OrbitRing)r;
                float y = 58 - r * 14;
                Label(parent, "RotateLabel" + r, new Vector2(24, y), new Vector2(40, 12), TextAnchor.MiddleLeft).text = RingNames[r] + " 고리";
                rotateButtons[r] = new[]
                {
                    Button(parent, "RotateCCW" + r, new Vector2(66, y), new Vector2(26, 12), "<", () => ClickRotate(ring, -1)),
                    Button(parent, "RotateCW" + r, new Vector2(94, y), new Vector2(26, 12), ">", () => ClickRotate(ring, 1)),
                };
            }
            Label(parent, "RotateHint", new Vector2(126, 30), new Vector2(200, 40), TextAnchor.MiddleLeft).text = "아이템은 넣은 뒤에는\n고리를 돌려서만 옮겨요";
        }

        void BuildStash(RectTransform parent)
        {
            const float x0 = 352f;
            pendingText = Label(parent, "Pending", new Vector2(x0, 310), new Vector2(190, 24), TextAnchor.UpperLeft);
            pendingText.color = Highlight;
            pendingStashButton = Button(parent, "PendingToStash", new Vector2(548, 318), new Vector2(64, 14), "보관함으로", ClickPendingToStash);

            stashTitle = Label(parent, "StashTitle", new Vector2(x0, 290), new Vector2(250, 12), TextAnchor.MiddleLeft);
            for (int i = 0; i < stashSlots.Length; i++)
            {
                int index = i;
                int col = i % StashColumns, row = i / StashColumns;
                var pos = new Vector2(x0 + col * 22, 268 - row * 22);
                stashSlots[i] = Slot(parent, "Stash" + i, pos, 18, () => ClickStashSlot(index));
            }

            Box(parent, "DetailFrame", new Vector2(x0 - 1, 109), new Vector2(262, 72), FrameColor);
            Box(parent, "DetailBack", new Vector2(x0, 110), new Vector2(260, 70), SlotEmpty);
            detailText = Label(parent, "Detail", new Vector2(x0 + 4, 112), new Vector2(252, 64), TextAnchor.UpperLeft);
            detailText.horizontalOverflow = HorizontalWrapMode.Wrap;

            placeButton = Button(parent, "Place", new Vector2(x0, 90), new Vector2(84, 14), "궤도에 넣기", ClickPlaceFromStash);
            dismantleButton = Button(parent, "Dismantle", new Vector2(x0 + 88, 90), new Vector2(84, 14), "분해", ClickDismantle);
            for (int i = 0; i < giveButtons.Length; i++)
            {
                int slot = i;
                giveButtons[i] = Button(parent, "Give" + i, new Vector2(x0 + i * 88, 72), new Vector2(84, 14), "주기", () => ClickGive(slot));
            }
            Label(parent, "StashHint", new Vector2(x0, 36), new Vector2(260, 30), TextAnchor.UpperLeft).text =
                "보관함 아이템은 효과가 없어요.\n등급 색: 흰색 일반, 파랑 희귀, 금색 전설, 분홍 신화\n칸 글자: 별, 달, 유(유성), 성(성운)";
        }

        /// <summary>바퀴살 번호(0이 위쪽, 시계 방향)와 반지름으로 위치를 구한다.</summary>
        static Vector2 Polar(float radius, int spoke)
        {
            float rad = (90f - 60f * spoke) * Mathf.Deg2Rad;
            return Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
        }

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>왼쪽 아래 기준 위치(게임 픽셀)에 상자를 놓는다.</summary>
        UI.Image Box(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<UI.Image>();
            img.sprite = white;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        UI.Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<UI.Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = TextColor;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>누를 수 있는 칸: 테두리 + 안쪽 색 + 글자.</summary>
        SlotWidget Slot(RectTransform parent, string name, Vector2 pos, float size, UnityEngine.Events.UnityAction onClick)
        {
            var w = new SlotWidget();
            w.Frame = Box(parent, name, pos, new Vector2(size, size), FrameColor);
            w.Frame.raycastTarget = true;
            var button = w.Frame.gameObject.AddComponent<UI.Button>();
            button.transition = UI.Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            w.Fill = Box(w.Frame.rectTransform, "Fill", new Vector2(1, 1), new Vector2(size - 2, size - 2), SlotEmpty);
            w.Label = Label(w.Frame.rectTransform, "Label", Vector2.zero, new Vector2(size, size), TextAnchor.MiddleCenter);
            return w;
        }

        ButtonWidget Button(RectTransform parent, string name, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick)
        {
            var b = new ButtonWidget();
            var frame = Box(parent, name, pos - Vector2.one, size + Vector2.one * 2, FrameColor);
            b.Root = frame.gameObject;
            b.Image = Box(frame.rectTransform, "Face", Vector2.one, size, ButtonColor);
            b.Image.raycastTarget = true;
            b.Button = b.Image.gameObject.AddComponent<UI.Button>();
            b.Button.transition = UI.Selectable.Transition.None;
            b.Button.onClick.AddListener(onClick);
            b.Label = Label(b.Image.rectTransform, "Label", Vector2.zero, size, TextAnchor.MiddleCenter);
            b.Label.text = text;
            return b;
        }

        /// <summary>TEMP: 고리를 그릴 단색 원 그림을 코드로 만든다.</summary>
        static Sprite MakeDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    tex.SetPixel(x, y, d <= r ? Color.white : Color.clear);
                }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "InventoryDisc";
            return sp;
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
