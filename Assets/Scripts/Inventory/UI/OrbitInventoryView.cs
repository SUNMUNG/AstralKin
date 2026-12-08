using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UI = UnityEngine.UI;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 인벤토리 화면 (I 또는 Tab으로 열고 닫는다. 열려 있을 때 ESC로도 닫는다).
    /// 왼쪽: 과녁 모양 궤도 (고리 4겹 × 바퀴살 6칸 + 가운데 핵 = 25칸), 고리별 회전 버튼, 줄기 끝 기본 스탯과 줄기별 잠금 버튼, 특수 시너지 단계 목록.
    /// 오른쪽: 보관함, 소모품 칸 4개(숫자 키 1~4), 진화의 돌 개수, 고른 아이템 설명, 분해 / 내려놓기(동료에게 주기).
    /// 보관함 아이템을 끌어다 궤도의 칸(패시브)이나 소모품 칸(소모품)에 놓으면 들어간다 (끄는 동안 넣을 수 있는 칸이 금색).
    /// 고리를 돌리면 그 고리의 칸들이 돌아가는 움직임이 나온다. 잠긴 줄기의 칸은 움직이지 않는다.
    /// 12/8 NK: 고리를 마우스로 잡고 끌어서 돌릴 수도 있다 (한 칸 = 60도 끌기). 칸 위에서 끌어도 그 고리가 돈다.
    /// 12/8 NK: 궤도 칸·보관함·소모품 칸에 마우스를 올리면 그 아이템 설명이 커서 옆에 뜬다.
    /// 스탯 이름을 누르면 그 줄기 스탯 설명이, 시너지 목록을 누르면 그 시너지의 단계별 효과가 나온다. 잠금 버튼은 그 줄기를 잠그거나 푼다.
    /// 화면이 닫혀 있을 때는 오른쪽 아래에 소모품 칸과 알림만 보인다.
    ///
    /// HUD(SH)와 같은 방식으로 만든다: 그림 파일 없이 코드로 uGUI를 만들고, 게임 내부 해상도(640×360) 기준 픽셀로 놓고,
    /// Pixel Perfect Camera와 같은 정수 배율로 키운다.
    /// TEMP: 모양·색·글꼴은 UI 그림이 나오기 전까지 쓰는 임시 모양이다. 규칙은 PlayerInventory / OrbitInventory에 있다.
    /// 12/8 SH 금빛 장식: 창·칸·버튼·설명 상자를 메뉴와 같은 금빛 그림(MenuArt)으로 바꾸고 글꼴을 Galmuri 10px로 맞췄다.
    /// 회의(12/8)대로 아래 설명 칸을 없애고, 아이템·줄기 스탯·시너지 버튼에 마우스를 올리면 금테 설명 상자가 뜬다.
    /// 오른쪽에 특수 시너지·일반 시너지(줄기) 버튼 두 묶음을 둔다. 고른 칸 = 금테 보라 칸, 넣을 수 있는 칸·입구 칸 = 노란 입구 칸.
    /// </summary>
    public class OrbitInventoryView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int StashColumns = 9;
        const int StashRows = 4;
        const float SlotSize = 18f;      // 궤도 칸
        const float StashCell = 24f;     // 보관함·소모품 칸 (12/1: 18 → 24로 키움)
        const float StashPitch = 28f;
        const float QuickCell = 18f;     // 화면이 닫혀 있을 때 보이는 소모품 칸

        // 12/2: 고리 4겹 (바깥 고리를 새로 더했다). 둘째~안쪽 고리 칸은 기존 고리판 그림(지름 204/152/96) 안에 들어가게 놓았다.
        static readonly Vector2 Center = new Vector2(194f, 184f);
        static readonly float[] RingSlotRadius = { 112f, 86f, 60f, 32f, 0f };   // 바깥, 둘째, 셋째, 안쪽, 핵
        static readonly float[] RingDiscRadius = { 124f, 98f, 72f, 44f, 18f };
        static readonly string[] RingNames = { "바깥", "둘째", "셋째", "안쪽", "핵" };
        const int CoreIndex = OrbitInventory.Rings; // 핵의 고리 번호
        // 12/2 NK: 줄기 끝 기본 스탯 (예전 별·달·오로라·성운·태양·공허 시너지 이름 자리)
        // 12/8 NK: 줄기는 일반 시너지 이름(혜성·초신성…)으로 부른다. 줄기 스탯 이름(공속·물리 공격력…)은 화면에서 모두 뺐다
        static readonly string[] AxisNames = SpokeSynergies.Names;
        static readonly string[] SynergyNames = { "별 시너지", "달 시너지", "오로라 시너지", "성운 시너지", "태양 시너지", "공허 시너지" };
        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        static readonly string[] TagNames = { "-", "별", "달", "오로라", "성운", "태양", "공허" };
        static readonly string[] TagShort = { "", "별", "달", "오", "성", "해", "공" }; // 칸 안에 들어가는 한 글자

        static readonly Color Dim = new Color(0.004f, 0.016f, 0.03f, 0.7f);
        static readonly Color PanelColor = Hex(0x151342);
        static readonly Color FrameColor = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color SlotEmpty = Hex(0x0B0A2A);
        static readonly Color Highlight = Hex(0xF0BE55);
        /// <summary>TEMP: 다른 시너지가 켜져 있어서 잠긴 시너지 이름 색.</summary>
        static readonly Color LockedSynergyText = Hex(0xA094C7); // 12/8: 글자 대비 기준 (연보라보다 어둡게 쓰지 않는다)
        static readonly string HighlightHex = ColorUtility.ToHtmlStringRGB(Highlight);
        static readonly string LockedSynergyHex = ColorUtility.ToHtmlStringRGB(LockedSynergyText);
        static readonly Color Selected = Hex(0x92E8FA);
        static readonly Color LockColor = Hex(0xC9695B);
        static readonly Color BoostColor = Hex(0x6FBF73);   // 자리 효과를 받는 칸
        static readonly Color ReachColor = Hex(0xB5F29B);   // 고른 자리 효과 아이템이 닿는 칸
        static readonly Color GateColor = Hex(0xF2D768);    // 비어 있는 입구 칸 (12/8 NK A안)
        static readonly string GateHex = ColorUtility.ToHtmlStringRGB(GateColor);
        static readonly Color LockedColor = Hex(0x0A0A1C);
        static readonly Color ButtonColor = Hex(0x652B96);
        static readonly Color ButtonOff = Hex(0x2A2848);
        static readonly Color SpokeLine = new Color(0f, 0f, 0f, 0.35f);
        static readonly Color[] RingColors = { Hex(0x1B1A55), Hex(0x24226A), Hex(0x302E84), Hex(0x3C3A9E), Hex(0x4A48B8) };
        static readonly Color[] GradeColors = { Hex(0xE6ECF7), Hex(0x7BBDF2), Hex(0xF0BE55), Hex(0xE58AD8) };

        [SerializeField] PixelPerfectCamera pixelCamera;
        [Tooltip("TEMP: 고리가 한 칸 돌아가는 데 걸리는 시간 (초)")]
        [SerializeField] float rotateSeconds = 0.2f;

        [Header("TEMP: 픽셀랩 UI 그림 (Art/UI/Inventory). 비어 있으면 예전처럼 코드 도형으로 그린다")]
        [Tooltip("바깥 창 (9-slice)")]
        [SerializeField] Sprite windowSprite;
        [Tooltip("보관함·소모품·퀵바 칸 (9-slice)")]
        [SerializeField] Sprite slotSprite;
        [Tooltip("분해·내려놓기 버튼 (9-slice)")]
        [SerializeField] Sprite buttonSprite;
        [Tooltip("궤도 고리판 (둘째, 셋째, 안쪽, 핵 고리). 원래 크기 그대로 가운데에 겹쳐 그린다. 12/2 전의 바깥·중간·안쪽 그림이 그대로 한 칸씩 안으로 들어갔다")]
        [SerializeField] Sprite[] ringSprites = new Sprite[4];
        [Tooltip("TEMP: 가장 바깥 고리판 (12/2 새로 생긴 고리). 비어 있으면 코드로 그린 원판을 쓴다")]
        [SerializeField] Sprite outerRingSprite;
        [Tooltip("TEMP: 입구가 아닌 빈 궤도 칸에 띄우는 자물쇠 (픽셀랩 16px, _Test/NK/Art). 비어 있으면 표시하지 않는다")]
        [SerializeField] Sprite gateLockSprite;

        static readonly Color RingLockedTint = new Color(0.35f, 0.35f, 0.45f, 1f);
        static readonly Color RingBingoTint = new Color(1f, 0.88f, 0.6f, 1f);
        static readonly Color OrbitLockedFill = new Color(0f, 0f, 0f, 0.55f);

        static readonly Color ButtonArtOff = new Color(0.45f, 0.45f, 0.55f, 1f);

        class SlotWidget
        {
            public bool Art;         // 픽셀랩 칸 그림을 쓰는 칸 (색을 그림 위에 곱한다)
            public UI.Image Frame;
            public UI.Image Fill;
            public UI.Text Label;
            public UI.Text Corner;   // 소모품 칸: 키 번호
            public UI.Text Count;    // 소모품 칸: 쌓인 수
            public UI.Image Icon;    // 아이템 그림 (ItemData.icon). 없으면 글자로 대신한다
            public UI.Text Tag;      // 그림이 있을 때 패시브 태그 한 글자 (오른쪽 아래)
            public UI.Image Lock;    // 궤도 칸: 입구가 아닌 빈 칸에 띄우는 자물쇠 (12/8 NK)
        }

        class ButtonWidget
        {
            public bool Art;         // 픽셀랩 버튼 그림을 쓰는 버튼
            public GameObject Root;
            public UI.Button Button;
            public UI.Image Image;
            public UI.Text Label;
        }

        /// <summary>보관함 칸: 끌기 시작·끄는 중·끝을 화면에 알려 준다.</summary>
        sealed class StashDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public OrbitInventoryView View;
            public int Index;

            public void OnBeginDrag(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) View.BeginDrag(Index, e.position);
            }

            public void OnDrag(PointerEventData e) => View.MoveDrag(e.position);
            public void OnEndDrag(PointerEventData e) => View.EndDrag();
        }

        /// <summary>궤도 고리 끌기 (12/8 NK): 고리판이나 궤도 칸을 잡고 끌면 그 고리가 돈다.</summary>
        sealed class RingDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public OrbitInventoryView View;

            public void OnBeginDrag(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) View.BeginRingDrag(e.position);
            }

            public void OnDrag(PointerEventData e) => View.MoveRingDrag(e.position);
            public void OnEndDrag(PointerEventData e) => View.EndRingDrag();
        }

        /// <summary>마우스를 올리면 설명을 띄우는 칸 (12/8 NK). Kind: 0 궤도, 1 보관함, 2 소모품.</summary>
        sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public OrbitInventoryView View;
            public int Kind; // 0 궤도 칸, 1 보관함, 2 소모품, 3 줄기 일반 시너지
            public OrbitRing Ring;
            public int Index;

            public void OnPointerEnter(PointerEventData e) => View.ShowTip(this);
            public void OnPointerExit(PointerEventData e) => View.HideTip(this);
        }

        /// <summary>궤도 칸: 끌어온 아이템을 여기에 놓았을 때 화면에 알려 준다.</summary>
        sealed class OrbitDropTarget : MonoBehaviour, IDropHandler
        {
            public OrbitInventoryView View;
            public OrbitRing Ring;
            public int Spoke;

            public void OnDrop(PointerEventData e) => View.DropOnOrbit(Ring, Spoke);
        }

        /// <summary>소모품 칸: 끌어온 소모품을 여기에 놓았을 때 화면에 알려 준다.</summary>
        sealed class ConsumableDropTarget : MonoBehaviour, IDropHandler
        {
            public OrbitInventoryView View;
            public int Slot;

            public void OnDrop(PointerEventData e) => View.DropOnConsumable(Slot);
        }

        UI.CanvasScaler scaler;
        Font font;
        Sprite white;
        Sprite disc;
        RectTransform root;
        GameObject panel;
        GameObject quickBar;
        UI.Text toast;

        readonly SlotWidget[][] orbitSlots = new SlotWidget[OrbitInventory.Rings + 1][];
        readonly UI.Image[] ringDiscs = new UI.Image[OrbitInventory.Rings + 1];
        readonly UI.Image[] ringEdges = new UI.Image[OrbitInventory.Rings + 1];
        readonly UI.Image[] spokeLines = new UI.Image[OrbitInventory.Spokes];
        readonly UI.Text[] axisLabels = new UI.Text[OrbitInventory.Spokes];
        readonly ButtonWidget[] lockButtons = new ButtonWidget[OrbitInventory.Spokes];
        readonly ButtonWidget[] synergyButtons = new ButtonWidget[OrbitInventory.SynergyCount];
        readonly ButtonWidget[] generalButtons = new ButtonWidget[OrbitInventory.Spokes];
        MenuKit kit;
        MenuArt gold;
        readonly UI.Text[] ringLabels = new UI.Text[OrbitInventory.Rings];
        readonly ButtonWidget[][] rotateButtons = new ButtonWidget[OrbitInventory.Rings][];
        readonly SlotWidget[] stashSlots = new SlotWidget[StashColumns * StashRows];
        readonly SlotWidget[] consumableSlots = new SlotWidget[PlayerInventory.ConsumableSlots];
        readonly SlotWidget[] quickSlots = new SlotWidget[PlayerInventory.ConsumableSlots];
        /// <summary>칸마다 아직 덜 돌아간 양 (바퀴살 단위). 0이면 제자리.</summary>
        readonly float[][] slotSpin = MakeSpin();

        static float[][] MakeSpin()
        {
            var spin = new float[OrbitInventory.Rings][];
            for (int r = 0; r < spin.Length; r++) spin[r] = new float[OrbitInventory.Spokes];
            return spin;
        }
        UI.Text stashTitle, messageText, stoneText, quickStoneText;
        ButtonWidget dismantleButton, dropButton;
        SlotWidget ghost;

        PlayerInventory inventory;
        bool open;
        bool dirty = true;
        int selectedStash = -1;
        int selectedConsumable = -1;
        int selectedSynergy = -1;
        int selectedAxis = -1;
        int dragIndex = -1;
        bool hasOrbitSelection;
        OrbitRing selectedRing;
        int selectedSpoke;
        string message = "";
        string toastText = "";
        float toastUntil;

        /// <summary>지금 씬에 있는 인벤토리 화면. 없으면 PlayerInventory가 내 플레이어가 생길 때 만든다.</summary>
        public static OrbitInventoryView Instance { get; private set; }

        /// <summary>화면이 열려 있는지.</summary>
        public bool IsOpen => open;
        /// <summary>보관함 아이템을 끌고 있는지.</summary>
        public bool IsDragging => dragIndex >= 0;

        void Awake()
        {
            if (Instance == null) Instance = this;
            font = UiFont.SmallFont;
            // 12/8 SH: 금빛 장식 그림을 쓴다 (없으면 예전 그림·코드 도형 그대로)
            kit = new MenuKit();
            gold = MenuArt.Load();
            if (gold != null)
            {
                if (gold.window != null) windowSprite = null; // 창은 kit.Window로 그린다
                if (gold.slot != null) slotSprite = gold.slot;
                if (gold.button != null) buttonSprite = gold.button;
            }
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "InventoryWhite";
            disc = MakeDisc(128);
            Build();
            SetOpen(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            if (kb != null && inventory != null)
            {
                if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) SetOpen(!open);
                else if (open && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            }
            if (open && inventory == null) SetOpen(false);

            if (open) UpdateSpin();
            if (dirty) Refresh();
            UpdateTip();
            UpdateToast();
        }

        void Bind(PlayerInventory next)
        {
            if (inventory != null)
            {
                inventory.Changed -= MarkDirty;
                inventory.Acquired -= OnAcquired;
                inventory.ConsumableUsed -= OnConsumableUsed;
                inventory.ConsumableRefused -= OnConsumableRefused;
                inventory.Orbit.SpokeLocked -= OnSpokeLocked;
            }
            inventory = next;
            if (inventory != null)
            {
                inventory.Changed += MarkDirty;
                inventory.Acquired += OnAcquired;
                inventory.ConsumableUsed += OnConsumableUsed;
                inventory.ConsumableRefused += OnConsumableRefused;
                inventory.Orbit.SpokeLocked += OnSpokeLocked;
            }
            ClearSelection();
            EndDrag();
            dirty = true;
        }

        void MarkDirty() => dirty = true;

        void Toast(string text)
        {
            toastText = text;
            toastUntil = Time.unscaledTime + 4f;
            if (open) { message = text; dirty = true; }
        }

        void OnAcquired(ItemData item)
        {
            string where = item.kind == ItemKind.Consumable && IsInConsumableSlots(item) ? "소모품 칸" : "보관함";
            Toast($"획득: {item.displayName} ({where}) - [I]");
        }

        bool IsInConsumableSlots(ItemData item)
        {
            for (int i = 0; i < PlayerInventory.ConsumableSlots; i++) if (inventory.ConsumableAt(i) == item) return true;
            return false;
        }

        void OnConsumableUsed(ItemData item, int slot) => Toast($"{item.displayName} 사용 ({slot + 1}번 칸): {EffectText(item)}");
        void OnConsumableRefused(ItemData item, string reason) => Toast($"{item.displayName}: {reason}");
        void OnSpokeLocked(int spoke) => Toast($"빙고! {AxisNames[spoke]} 줄기가 잠겼다");

        /// <summary>화면을 열거나 닫는다. 열려 있는 동안은 플레이어가 움직이지 않는다.</summary>
        public void SetOpen(bool value)
        {
            open = value;
            panel.SetActive(open);
            quickBar.SetActive(!open);
            var motor = PlayerMotor.Local;
            if (motor != null && !motor.IsDowned) motor.InputEnabled = !open;
            if (open)
            {
                EnsureEventSystem();
                message = "";
            }
            else
            {
                ClearSelection();
                EndDrag();
                for (int r = 0; r < OrbitInventory.Rings; r++)
                {
                    System.Array.Clear(slotSpin[r], 0, OrbitInventory.Spokes);
                    LayoutRing(r);
                }
            }
            dirty = true;
        }

        void UpdateToast()
        {
            string text = !open && inventory != null && Time.unscaledTime < toastUntil ? toastText : "";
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

        // ---- 고리 돌아가는 움직임 ----

        /// <summary>덜 돌아간 양을 0으로 줄여 가면서 그 고리의 칸들을 호를 따라 옮긴다.</summary>
        void UpdateSpin()
        {
            float rate = 4f / Mathf.Max(0.01f, rotateSeconds);
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * rate);
            for (int r = 0; r < OrbitInventory.Rings; r++)
            {
                bool any = false;
                for (int s = 0; s < OrbitInventory.Spokes; s++)
                {
                    if (slotSpin[r][s] == 0f) continue;
                    slotSpin[r][s] = Mathf.Lerp(slotSpin[r][s], 0f, k);
                    if (Mathf.Abs(slotSpin[r][s]) < 0.004f) slotSpin[r][s] = 0f;
                    any = true;
                }
                if (any) LayoutRing(r);
            }
        }

        void LayoutRing(int r)
        {
            if (orbitSlots[r] == null) return;
            for (int s = 0; s < orbitSlots[r].Length; s++)
                orbitSlots[r][s].Frame.rectTransform.anchoredPosition = Polar(RingSlotRadius[r], s + slotSpin[r][s]) - Vector2.one * (SlotSize * 0.5f);
        }

        // ---- 누르기 ----

        void ClearSelection()
        {
            selectedSynergy = -1;
            selectedAxis = -1;
            selectedStash = -1;
            selectedConsumable = -1;
            hasOrbitSelection = false;
        }

        /// <summary>궤도 칸을 눌렀을 때: 그 칸의 아이템 설명을 보여 준다.</summary>
        public void ClickOrbitSlot(OrbitRing ring, int spoke)
        {
            if (inventory == null) return;
            ClearSelection();
            hasOrbitSelection = inventory.Orbit.Get(ring, spoke) != null;
            selectedRing = ring;
            selectedSpoke = spoke;
            message = "";
            dirty = true;
        }

        /// <summary>보관함 칸을 눌렀을 때: 그 아이템을 고른다 (설명, 분해, 내려놓기).</summary>
        public void ClickStashSlot(int index)
        {
            if (inventory == null || index < 0 || index >= inventory.Stash.Count) return;
            ClearSelection();
            selectedStash = index;
            message = "";
            dirty = true;
        }

        /// <summary>소모품 칸을 눌렀을 때: 그 소모품의 설명을 보여 준다.</summary>
        public void ClickConsumableSlot(int slot)
        {
            if (inventory == null || inventory.ConsumableAt(slot) == null) return;
            ClearSelection();
            selectedConsumable = slot;
            message = "";
            dirty = true;
        }

        /// <summary>줄기 끝 스탯 이름을 눌렀을 때: 그 줄기 스탯 설명을 보여 준다.</summary>
        public void ClickAxis(int spoke)
        {
            if (inventory == null) return;
            ClearSelection();
            selectedAxis = spoke;
            message = "";
            dirty = true;
        }

        /// <summary>줄기 잠금 버튼: 그 줄기를 잠그거나 푼다 (잠긴 줄기는 고리를 돌려도 움직이지 않는다).</summary>
        public void ClickLock(int spoke)
        {
            if (inventory == null) return;
            var orbit = inventory.Orbit;
            if (orbit.IsSpokeLocked(spoke))
            {
                orbit.UnlockSpoke(spoke);
                message = $"{AxisNames[spoke]} 줄기 잠금을 풀었다" + (orbit.IsSpokeBingo(spoke) ? " (빙고 줄이 깨졌다가 다시 맞으면 다시 잠긴다)" : "");
            }
            else if (orbit.LockSpoke(spoke))
            {
                message = $"{AxisNames[spoke]} 줄기를 잠갔다 (고리를 돌려도 움직이지 않는다)";
            }
            dirty = true;
        }

        /// <summary>시너지 목록을 눌렀을 때: 그 시너지의 단계별 효과를 보여 준다.</summary>
        public void ClickSynergy(int synergy)
        {
            if (inventory == null) return;
            ClearSelection();
            selectedSynergy = synergy;
            message = "";
            dirty = true;
        }

        // ---- 마우스를 올리면 뜨는 설명 (12/8 NK) ----

        /// <summary>TEMP: 설명 상자 너비 (게임 픽셀).</summary>
        const float TipWidth = 196f;
        RectTransform tipPanel;
        UI.Image tipFrame;
        UI.Text tipText;
        HoverTip tipOwner;
        // 12/8 SH 시안 툴팁 조각
        UI.Image tipStrip, tipSlot, tipIcon;
        UI.Text tipName, tipFoot;
        RectTransform tipChips;
        UI.Image tipLine;
        ItemData tipShown;

        const float TipPad = 8f;

        /// <summary>
        /// 아이템 툴팁의 아래 흐린 줄 (12/8 시안 + NK #97 칸 정보): 줄기 수치와 가는 줄기, 칸 위치, 자리 효과, 넣는 법, 소모품 개수.
        /// </summary>
        string TipFoot(HoverTip h, ItemData item)
        {
            var orbit = inventory.Orbit;
            var lines = new System.Collections.Generic.List<string>();
            bool passive = item.kind == ItemKind.Passive;
            switch (h.Kind)
            {
                case 0:
                    if (h.Ring == OrbitRing.Core)
                    {
                        if (passive) lines.Add($"수치 {item.value:0.#}");
                        lines.Add("핵 칸: 모든 줄기의 시너지 개수에 함께 센다");
                        if (orbit.CoreAwakened) lines.Add("핵에서 깨어나 있다");
                        break;
                    }
                    if (passive) lines.Add($"수치 {orbit.CellValue(h.Ring, h.Index):0.#} → {AxisNames[h.Index]} 줄기");
                    lines.Add($"{RingNames[(int)h.Ring]} 고리, {AxisNames[h.Index]} 줄기 칸" + (orbit.IsCellLocked(h.Ring, h.Index) ? " (잠긴 줄기)" : ""));
                    float valueBoost = orbit.ValueBoostPercent(h.Ring, h.Index);
                    float statBoost = orbit.StatBoostPercent(h.Ring, h.Index);
                    if (valueBoost > 0f) lines.Add($"자리 효과를 받아 수치 +{valueBoost:0.#}%");
                    if (statBoost > 0f) lines.Add($"자리 효과를 받아 능력치 +{statBoost:0.#}%");
                    if (item.IsPositionEffect) lines.Add("밝은 초록 테두리가 효과가 닿는 칸이다");
                    break;
                case 1:
                    if (passive) lines.Add($"수치 {item.value:0.#}");
                    if (item.IsOrbitItem)
                        lines.Add(orbit.HasRoomFor(item) ? (orbit.UsesEntryGate ? "끌어다 궤도의 입구 칸(금빛 테두리)에 놓으면 들어간다" : "끌어다 궤도의 칸에 놓으면 들어간다")
                            : orbit.HasRoomAfterRotate(item) ? "입구 칸이 차 있다. 고리를 돌려 빈 칸을 입구로 가져온다"
                            : "지금은 넣을 수 있는 칸이 없다");
                    else if (item.kind == ItemKind.Consumable) lines.Add("끌어다 소모품 칸에 놓으면 들어간다");
                    break;
                default:
                    lines.Add($"소모품 {h.Index + 1}번 칸, {inventory.ConsumableCount(h.Index)}개. 숫자 키 {h.Index + 1}로 쓴다");
                    break;
            }
            return string.Join("\n", lines);
        }

        /// <summary>툴팁 칩: 시너지(패시브) 또는 종류 이름.</summary>
        static string TipChipLabel(ItemData item) =>
            item.kind != ItemKind.Passive ? item.KindName : item.classOnly ? "와일드" : TagNames[(int)item.tag] + " 시너지";

        static Color TipChipColor(ItemData item) =>
            item.kind != ItemKind.Passive ? MenuKit.LabelText : item.classOnly ? MenuKit.Gold : MenuKit.TagColor(item);

        ItemData TipItem(HoverTip h)
        {
            if (inventory == null || h == null) return null;
            switch (h.Kind)
            {
                case 0: return inventory.Orbit.Get(h.Ring, h.Index);
                case 1: return h.Index < inventory.Stash.Count ? inventory.Stash[h.Index] : null;
                case 2: return inventory.ConsumableAt(h.Index);
                default: return null; // 3 = 줄기 일반 시너지 (아이템 아님)
            }
        }

        void ShowTip(HoverTip h) => tipOwner = h;

        /// <summary>줄기 일반 시너지 툴팁 (12/8 NK): 켜는 법과 2~5단 효과 전부. 지금 단계는 금색.</summary>
        static string SpokeTipText(OrbitInventory orbit, int spoke)
        {
            if (spoke < 0 || spoke >= SpokeSynergies.Count) return null;
            int tier = orbit.SpokeSynergyTier(spoke);
            int count = orbit.SpokeItemCount(spoke);
            string text = $"{SpokeSynergies.Names[spoke]} 줄기 시너지  [{(tier > 0 ? tier + "단" : "꺼짐")} · {count}/{SpokeSynergies.MaxTier}칸]";
            text += "\n이 줄기 네 칸 + 핵에 든 아이템 수가 단계 (종류 상관없음)";
            for (int t = SpokeSynergies.MinTier; t <= SpokeSynergies.MaxTier; t++)
            {
                string line = $"{t}단: {SpokeSynergies.EffectText(spoke, t)}";
                text += "\n" + (t == tier ? $"<color=#{HighlightHex}>{line}</color>" : line);
            }
            return text;
        }

        void HideTip(HoverTip h)
        {
            if (tipOwner == h) tipOwner = null;
        }

        /// <summary>
        /// 올린 칸에 아이템이 있으면 커서 오른쪽 아래에 설명을 띄운다. 끄는 중이거나 창이 닫히면 숨긴다.
        /// 12/8 SH 시안: 아이템은 위에 등급 색 줄, 아이콘 칸, 금색 굵은 이름, 등급·시너지 칩, 점선, 설명, 흐린 아래 줄.
        /// 줄기·시너지 설명은 글만 (첫 줄 노란 글자).
        /// </summary>
        void UpdateTip()
        {
            if (tipFrame == null) return;
            var mouse = Mouse.current;
            ItemData item = null;
            string plain = null;
            if (open && dragIndex < 0 && dragRing < 0 && mouse != null && inventory != null && tipOwner != null)
            {
                if (tipOwner.Kind == 3) plain = AxisText(inventory, tipOwner.Index);
                else if (tipOwner.Kind == 4) plain = SynergyText(inventory.Orbit, tipOwner.Index);
                else item = TipItem(tipOwner);
            }
            if (item == null && plain == null)
            {
                if (tipFrame.gameObject.activeSelf) tipFrame.gameObject.SetActive(false);
                tipShown = null;
                return;
            }
            float h = item != null ? LayoutItemTip(item) : LayoutPlainTip(plain);
            tipFrame.rectTransform.sizeDelta = new Vector2(TipWidth, h);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(tipPanel, mouse.position.ReadValue(), null, out var local)) return;
            Vector2 p = local - tipPanel.rect.min + new Vector2(10f, -12f - h); // 커서 오른쪽 아래
            p.x = Mathf.Clamp(p.x, 2f, RefWidth - TipWidth - 4f);
            p.y = Mathf.Clamp(p.y, 2f, RefHeight - h - 4f);
            tipFrame.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
            if (!tipFrame.gameObject.activeSelf) tipFrame.gameObject.SetActive(true);
            tipFrame.transform.SetAsLastSibling();
        }

        void SetTipHeader(bool on)
        {
            if (tipStrip.gameObject.activeSelf == on) return;
            tipStrip.gameObject.SetActive(on);
            tipSlot.gameObject.SetActive(on);
            tipName.gameObject.SetActive(on);
            tipChips.gameObject.SetActive(on);
            tipLine.gameObject.SetActive(on);
            tipFoot.gameObject.SetActive(on);
        }

        /// <summary>글만 있는 설명 (줄기·시너지). 판 높이를 돌려준다.</summary>
        float LayoutPlainTip(string raw)
        {
            SetTipHeader(false);
            tipShown = null;
            int cut = raw.IndexOf('\n');
            string text = cut < 0 ? $"<color=#F2D768>{raw}</color>" : $"<color=#F2D768>{raw.Substring(0, cut)}</color>{raw.Substring(cut)}";
            if (tipText.text != text) tipText.text = text;
            tipText.color = TextColor;
            tipText.rectTransform.sizeDelta = new Vector2(TipWidth - TipPad * 2, 12);
            float h = Mathf.Ceil(tipText.preferredHeight) + 10f;
            tipText.rectTransform.sizeDelta = new Vector2(TipWidth - TipPad * 2, h - 10f);
            tipText.rectTransform.anchoredPosition = new Vector2(TipPad, 5);
            return h;
        }

        /// <summary>아이템 설명 (시안 모양). 판 높이를 돌려준다.</summary>
        float LayoutItemTip(ItemData item)
        {
            SetTipHeader(true);
            const float inner = TipWidth - TipPad * 2;
            if (tipShown != item)
            {
                tipShown = item;
                tipStrip.color = MenuKit.GradeColor(item);
                tipName.text = item.displayName;
                var sprite = item.icon;
                tipIcon.enabled = sprite != null;
                if (sprite != null)
                {
                    tipIcon.sprite = sprite;
                    // 그림은 늘리지 않는다 (32px까지 그대로, 더 크면 32칸에 맞춘다)
                    float size = Mathf.Min(32f, Mathf.Max(sprite.rect.width, sprite.rect.height));
                    tipIcon.rectTransform.sizeDelta = new Vector2(size, size);
                    tipIcon.rectTransform.anchoredPosition = new Vector2(Mathf.Round((36 - size) / 2f), Mathf.Round((36 - size) / 2f));
                }
                for (int i = tipChips.childCount - 1; i >= 0; i--) Destroy(tipChips.GetChild(i).gameObject);
                float x = kit.GradeChip(tipChips, Vector2.zero, item) + 4f;
                kit.TagChip(tipChips, new Vector2(x, 0), TipChipLabel(item), TipChipColor(item));
            }
            string body = DescribeBody(item);
            string foot = TipFoot(tipOwner, item);
            if (tipText.text != body) tipText.text = body;
            tipText.color = MenuKit.LabelText;
            tipText.rectTransform.sizeDelta = new Vector2(inner, 12);
            float bodyH = string.IsNullOrEmpty(body) ? 0f : Mathf.Ceil(tipText.preferredHeight);
            if (tipFoot.text != foot) tipFoot.text = foot;
            tipFoot.rectTransform.sizeDelta = new Vector2(inner, 12);
            float footH = string.IsNullOrEmpty(foot) ? 0f : Mathf.Ceil(tipFoot.preferredHeight);

            float h = 50f + bodyH + (footH > 0f ? footH + 4f : 0f) + 6f;
            tipStrip.rectTransform.anchoredPosition = new Vector2(3, h - 5);
            tipSlot.rectTransform.anchoredPosition = new Vector2(TipPad - 2, h - 43);
            tipName.rectTransform.anchoredPosition = new Vector2(TipPad + 40, h - 21);
            tipChips.anchoredPosition = new Vector2(TipPad + 40, h - 37);
            tipLine.rectTransform.anchoredPosition = new Vector2(TipPad, h - 48);
            float y = h - 52f - bodyH;
            tipText.rectTransform.sizeDelta = new Vector2(inner, bodyH);
            tipText.rectTransform.anchoredPosition = new Vector2(TipPad, y);
            tipFoot.rectTransform.sizeDelta = new Vector2(inner, footH);
            tipFoot.rectTransform.anchoredPosition = new Vector2(TipPad, y - 4f - footH);
            return h;
        }

        // ---- 고리 끌어서 돌리기 (12/8 NK) ----

        RectTransform ringDragArea;
        int dragRing = -1;
        float dragAngle;
        float dragAccum;

        /// <summary>TEMP: 고리가 한 칸 도는 데 끌어야 하는 각도 (바퀴살 사이 60도).</summary>
        const float DegreesPerStep = 60f;

        /// <summary>화면 좌표를 궤도 가운데 기준 좌표로 바꾼다 (게임 픽셀). 실패하면 false.</summary>
        bool OrbitLocal(Vector2 screen, out Vector2 fromCenter)
        {
            fromCenter = default;
            if (ringDragArea == null) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(ringDragArea, screen, null, out var local)) return false;
            fromCenter = local - ringDragArea.rect.center;
            return true;
        }

        /// <summary>가운데에서의 거리로 고리를 고른다 (핵이나 고리판 밖이면 -1).</summary>
        static int RingAtRadius(float d)
        {
            if (d > RingDiscRadius[0] + 6f || d < RingDiscRadius[CoreIndex]) return -1;
            int best = -1;
            float bestGap = float.MaxValue;
            for (int r = 0; r < OrbitInventory.Rings; r++)
            {
                float gap = Mathf.Abs(d - RingSlotRadius[r]);
                if (gap < bestGap) { bestGap = gap; best = r; }
            }
            return best;
        }

        public void BeginRingDrag(Vector2 screen)
        {
            dragRing = -1;
            if (inventory == null || dragIndex >= 0 || !OrbitLocal(screen, out var v)) return;
            dragRing = RingAtRadius(v.magnitude);
            if (dragRing < 0) return;
            dragAngle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            dragAccum = 0f;
            message = $"{RingNames[dragRing]} 고리를 돌리는 중 (60도 끌면 한 칸)";
            dirty = true;
        }

        public void MoveRingDrag(Vector2 screen)
        {
            if (dragRing < 0 || !OrbitLocal(screen, out var v) || v.sqrMagnitude < 16f) return;
            float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            dragAccum += Mathf.DeltaAngle(dragAngle, angle);
            dragAngle = angle;
            // 화면에서 각도가 줄어드는 쪽(시계 방향)이 회전 버튼 '>' (+1)
            while (Mathf.Abs(dragAccum) >= DegreesPerStep)
            {
                int direction = dragAccum < 0f ? 1 : -1;
                dragAccum += direction * DegreesPerStep;
                ClickRotate((OrbitRing)dragRing, direction);
            }
        }

        public void EndRingDrag()
        {
            if (dragRing < 0) return;
            dragRing = -1;
            if (message.EndsWith("(60도 끌면 한 칸)")) message = "";
            dirty = true;
        }

        /// <summary>고리 회전 버튼. direction +1은 시계 방향.</summary>
        public void ClickRotate(OrbitRing ring, int direction)
        {
            if (inventory == null) return;
            var free = inventory.Orbit.FreeSpokes(); // 돌기 전에 움직일 칸을 기억해 둔다
            if (inventory.Orbit.Rotate(ring, direction))
            {
                // 아이템은 바로 옮겨지고, 화면의 칸은 원래 자리에서 출발해 새 자리로 돌아온다 (잠긴 칸은 건너뛴다).
                int r = (int)ring, n = free.Count;
                for (int k = 0; k < n; k++)
                {
                    int cur = free[k];
                    if (direction > 0)
                    {
                        int prev = free[(k - 1 + n) % n];
                        int dist = (cur - prev + OrbitInventory.Spokes) % OrbitInventory.Spokes;
                        slotSpin[r][cur] -= dist == 0 ? OrbitInventory.Spokes : dist;
                    }
                    else
                    {
                        int prev = free[(k + 1) % n];
                        int dist = (prev - cur + OrbitInventory.Spokes) % OrbitInventory.Spokes;
                        slotSpin[r][cur] += dist == 0 ? OrbitInventory.Spokes : dist;
                    }
                }
                message = $"{RingNames[r]} 고리를 돌렸다";
            }
            else message = "돌릴 수 있는 칸이 없다 (줄기가 거의 다 잠겨 있다)";
            hasOrbitSelection = false;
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

        /// <summary>"내려놓기" 버튼: 고른 보관함 아이템을 발밑에 내려놓는다. 동료가 주우면 그 동료가 받는다.</summary>
        public void ClickDrop()
        {
            if (inventory == null || selectedStash < 0 || selectedStash >= inventory.Stash.Count) return;
            string name = inventory.Stash[selectedStash].displayName;
            if (inventory.DropForTeammate(selectedStash))
            {
                message = $"{name}: 발밑에 내려놓았다. 동료가 주우면 받는다";
                ClearSelection();
            }
            else message = "지금은 내려놓을 수 없다 (방에 접속해 있어야 한다)";
            dirty = true;
        }

        // ---- 끌어다 놓기 (보관함 → 궤도, 보관함 → 소모품 칸) ----

        /// <summary>보관함 아이템을 끌기 시작한다 (screenPosition은 화면 픽셀).</summary>
        public void BeginDrag(int stashIndex, Vector2 screenPosition)
        {
            if (inventory == null || stashIndex < 0 || stashIndex >= inventory.Stash.Count) return;
            ClearSelection();
            dragIndex = stashIndex;
            selectedStash = stashIndex;
            var item = inventory.Stash[stashIndex];
            ghost.Fill.color = FillTint(ghost, GradeColors[(int)item.grade], false);
            ShowItem(ghost, item);
            ghost.Frame.gameObject.SetActive(true);
            MoveDrag(screenPosition);
            message = HasAnyPlace(item) ? (item.IsOrbitItem && inventory.Orbit.UsesEntryGate ? "금색 입구 칸에 놓으면 들어간다" : "금색 칸에 놓으면 들어간다")
                : item.IsOrbitItem && inventory.Orbit.HasRoomAfterRotate(item) ? "입구 칸이 차 있다. 고리를 돌려 빈 칸을 입구로 가져온다"
                : "지금은 넣을 수 있는 칸이 없다";
            dirty = true;
        }

        /// <summary>입구가 아닌 빈 칸에 놓으려 했을 때 안내 글.</summary>
        static string GateHint(OrbitInventory orbit)
        {
            int gate = orbit.GateSpoke;
            return gate >= 0
                ? $"새 아이템은 입구({AxisNames[gate]} 줄기) 칸으로만 넣는다. 고리를 돌려 빈 칸을 입구로 가져온다"
                : "모든 줄기가 잠겨서 고리 칸에는 넣을 수 없다. 잠금을 하나 풀어야 한다";
        }

        bool HasAnyPlace(ItemData item)
        {
            if (item.IsOrbitItem) return inventory.Orbit.HasRoomFor(item);
            for (int i = 0; i < PlayerInventory.ConsumableSlots; i++) if (inventory.CanPutConsumable(item, i)) return true;
            return false;
        }

        /// <summary>끄는 동안 아이템 그림이 마우스를 따라간다.</summary>
        public void MoveDrag(Vector2 screenPosition)
        {
            if (dragIndex < 0) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPosition, null, out var local))
            {
                // 게임 픽셀에 맞춰 놓는다 (도트가 어긋나 보이지 않게)
                Vector2 pos = local + new Vector2(RefWidth, RefHeight) * 0.5f - Vector2.one * (StashCell * 0.5f);
                ghost.Frame.rectTransform.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
            }
        }

        /// <summary>끌던 아이템을 궤도 칸에 놓았을 때. 넣을 수 있으면 넣는다.</summary>
        public void DropOnOrbit(OrbitRing ring, int spoke)
        {
            if (inventory == null || dragIndex < 0 || dragIndex >= inventory.Stash.Count) return;
            var item = inventory.Stash[dragIndex];
            if (inventory.PlaceFromStash(dragIndex, ring, spoke))
            {
                message = $"{item.displayName} → {RingNames[(int)ring]}" + (ring == OrbitRing.Core ? "" : $" {AxisNames[spoke]} 칸");
                ClearSelection();
            }
            else if (!item.IsOrbitItem) message = $"{item.KindName}은 궤도에 넣을 수 없다";
            else if (inventory.Orbit.Get(ring, spoke) != null) message = "그 칸은 이미 차 있다";
            else if (!inventory.Orbit.IsGate(ring, spoke)) message = GateHint(inventory.Orbit);
            else message = "그 칸에는 넣을 수 없다";
            FinishDrop();
        }

        /// <summary>끌던 아이템을 소모품 칸에 놓았을 때. 소모품이면 넣는다.</summary>
        public void DropOnConsumable(int slot)
        {
            if (inventory == null || dragIndex < 0 || dragIndex >= inventory.Stash.Count) return;
            var item = inventory.Stash[dragIndex];
            if (inventory.MoveStashToConsumable(dragIndex, slot))
            {
                message = $"{item.displayName} → 소모품 {slot + 1}번 칸";
                ClearSelection();
            }
            else message = item.kind != ItemKind.Consumable ? "소모품만 소모품 칸에 넣을 수 있다" : "그 칸에는 다른 소모품이 있거나 가득 찼다";
            FinishDrop();
        }

        void FinishDrop()
        {
            dragIndex = -1; // 이어서 오는 EndDrag가 안내 글을 지우지 않게
            ghost.Frame.gameObject.SetActive(false);
            dirty = true;
        }

        /// <summary>끌기를 끝낸다 (칸이 아닌 곳에 놓았거나 화면이 닫혔을 때도).</summary>
        public void EndDrag()
        {
            if (ghost != null) ghost.Frame.gameObject.SetActive(false);
            if (dragIndex < 0) return;
            dragIndex = -1;
            message = "";
            dirty = true;
        }

        // ---- 그리기 ----

        void Refresh()
        {
            dirty = false;
            if (inventory == null) return;
            RefreshQuickBar();
            if (!open) return;

            var orbit = inventory.Orbit;
            if (selectedStash >= inventory.Stash.Count) selectedStash = -1;
            if (selectedConsumable >= 0 && inventory.ConsumableAt(selectedConsumable) == null) selectedConsumable = -1;
            if (dragIndex >= inventory.Stash.Count) EndDrag();
            var dragging = dragIndex >= 0 ? inventory.Stash[dragIndex] : null;

            // 궤도
            for (int r = 0; r <= CoreIndex; r++)
            {
                var ring = (OrbitRing)r;
                bool unlocked = orbit.IsUnlocked(ring);
                bool ringBingo = r < CoreIndex && orbit.IsRingBingo(ring);
                if (RingArt(r))
                {
                    // 그림 고리판: 잠긴 고리는 어둡게, 빙고 고리는 금빛을 곱한다 (테두리 원은 쓰지 않는다)
                    ringDiscs[r].color = !unlocked ? RingLockedTint : ringBingo ? RingBingoTint : Color.white;
                }
                else
                {
                    ringDiscs[r].color = unlocked ? RingColors[r] : LockedColor;
                    ringEdges[r].color = ringBingo ? Highlight : FrameColor;
                }
                for (int s = 0; s < orbitSlots[r].Length; s++)
                {
                    var w = orbitSlots[r][s];
                    var item = orbit.Get(ring, s);
                    bool canPlace = dragging != null && orbit.CanPlace(dragging, ring, s);
                    bool isSelected = hasOrbitSelection && selectedRing == ring && selectedSpoke == s;
                    bool cellLocked = orbit.IsCellLocked(ring, s);
                    // 자리 효과 (테스트 기획 Q13): 고른 아이템의 효과가 닿는 칸은 밝은 초록, 효과를 받고 있는 칸은 초록 테두리
                    var picked = hasOrbitSelection ? orbit.Get(selectedRing, selectedSpoke) : null;
                    bool reached = picked != null && picked.IsPositionEffect && OrbitInventory.Reaches(picked.special, selectedRing, selectedSpoke, ring, s);
                    bool boosted = item != null && ring != OrbitRing.Core && (orbit.ValueBoostPercent(ring, s) > 0f || orbit.StatBoostPercent(ring, s) > 0f);
                    // 입구 칸 (12/8 NK A안): 끄는 중이 아닐 때도 비어 있는 입구 칸은 금빛 테두리로 보여 준다
                    bool openGate = dragging == null && item == null && ring != OrbitRing.Core && orbit.UsesEntryGate && orbit.IsGate(ring, s);
                    SetFrame(w, canPlace ? Highlight : isSelected ? Selected : reached ? ReachColor : cellLocked ? LockColor : boosted ? BoostColor : openGate ? GateColor : FrameColor);
                    if (w.Art && GoldSlots && !unlocked) w.Frame.color = RingLockedTint; // 잠긴 고리 칸은 어둡게
                    // 입구가 아닌 빈 칸에는 자물쇠: 새 아이템을 바로 넣을 수 없고, 고리를 돌려 입구로 가져와야 한다
                    if (w.Lock != null) w.Lock.enabled = item == null && orbit.UsesEntryGate && !orbit.IsGate(ring, s);
                    if (w.Art)
                        w.Fill.color = item != null ? FillTint(w, GradeColors[(int)item.grade], false) : unlocked || GoldSlots ? Color.clear : OrbitLockedFill;
                    else
                        w.Fill.color = item != null ? GradeColors[(int)item.grade] : unlocked ? SlotEmpty : LockedColor;
                    ShowItem(w, item);
                    w.Label.color = LabelTint(w);
                }
                if (r < CoreIndex)
                {
                    foreach (var b in rotateButtons[r])
                    {
                        b.Button.interactable = unlocked;
                        b.Image.color = b.Art ? (unlocked ? Color.white : ButtonArtOff) : (unlocked ? ButtonColor : ButtonOff);
                    }
                    ringLabels[r].text = RingNames[r] + (ringBingo ? $" ×{orbit.RingMultiplier(ring):0.##}" : " 고리");
                    ringLabels[r].color = ringBingo ? Highlight : TextColor;
                }
            }
            int gate = orbit.GateSpoke; // 입구 줄기 (-1 = 입구 규칙 끔 또는 모두 잠김)
            for (int a = 0; a < OrbitInventory.Spokes; a++)
            {
                float mul = orbit.SpokeMultiplier(a);
                bool bingo = mul > 1f;
                bool isLocked = orbit.IsSpokeLocked(a);
                // 줄기 일반 시너지 이름 (12/8 NK). 아이템 2개 이상이면 금색 + 단계, 아니면 회색 + 개수
                int spokeTier = orbit.SpokeSynergyTier(a);
                string synergyLine = spokeTier > 0
                    ? $"<color=#{HighlightHex}>{SpokeSynergies.Names[a]} {spokeTier}단</color>"
                    : $"<color=#{LockedSynergyHex}>{SpokeSynergies.Names[a]} {orbit.SpokeItemCount(a)}/{SpokeSynergies.MinTier}</color>";
                // 12/8 NK: 줄기 끝에는 일반 시너지 이름만 (스탯 이름·수치 글자는 뺐다). 입구 줄기는 위에 "입구"를 붙인다
                axisLabels[a].text = a == gate ? $"<color=#{GateHex}>입구</color>\n{synergyLine}" : synergyLine;
                axisLabels[a].color = bingo ? Highlight : TextColor;
                spokeLines[a].color = bingo ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.8f) : SpokeLine;
                var lb = lockButtons[a];
                lb.Label.text = isLocked ? "잠김" : "잠금";
                lb.Button.interactable = true;
                lb.Image.color = lb.Art ? (isLocked ? LockColor : Color.white) : (isLocked ? LockColor : ButtonColor);
            }
            for (int i = 0; i < OrbitInventory.SynergyCount; i++)
            {
                int tier = orbit.SynergyTier(i);
                bool synergyLocked = orbit.IsSynergyLocked(i);
                var sb = synergyButtons[i];
                sb.Label.text = TagNames[i + 1] + (tier > 0 ? $" {tier}단" : synergyLocked ? " 잠김" : " -");
                sb.Label.color = tier > 0 ? Highlight : synergyLocked ? LockedSynergyText : TextColor;
                sb.Image.color = sb.Art ? (tier > 0 ? Color.white : ButtonArtOff) : (tier > 0 ? ButtonColor : ButtonOff);
            }
            // 일반 시너지 (줄기마다 고정, 12/8 NK): 켜지면 노란 글자 + 단계, 아니면 개수
            for (int a = 0; a < OrbitInventory.Spokes; a++)
            {
                var gb = generalButtons[a];
                if (gb == null) continue;
                int spokeTier = orbit.SpokeSynergyTier(a);
                gb.Label.text = SpokeSynergies.Names[a] + (spokeTier > 0 ? $" {spokeTier}단" : $" {orbit.SpokeItemCount(a)}/{SpokeSynergies.MinTier}");
                gb.Label.color = spokeTier > 0 ? Highlight : TextColor;
                gb.Image.color = gb.Art ? (spokeTier > 0 ? Color.white : ButtonArtOff) : (spokeTier > 0 ? ButtonColor : ButtonOff);
            }

            // 보관함
            stashTitle.text = $"보관함 ({inventory.Stash.Count})" + (inventory.Stash.Count > stashSlots.Length ? $"  앞의 {stashSlots.Length}개만 보인다" : "");
            for (int i = 0; i < stashSlots.Length; i++)
            {
                var w = stashSlots[i];
                var item = i < inventory.Stash.Count ? inventory.Stash[i] : null;
                SetFrame(w, i == selectedStash ? Selected : FrameColor);
                var fill = item != null ? GradeColors[(int)item.grade] : SlotEmpty;
                if (i == dragIndex) fill = Color.Lerp(SlotEmpty, fill, 0.35f); // 끌려 나간 칸은 흐리게
                w.Fill.color = FillTint(w, fill, item == null);
                ShowItem(w, item, i == dragIndex);
                w.Label.color = LabelTint(w);
            }

            // 소모품 칸, 진화의 돌
            for (int i = 0; i < PlayerInventory.ConsumableSlots; i++)
            {
                var w = consumableSlots[i];
                var item = inventory.ConsumableAt(i);
                bool canPut = dragging != null && inventory.CanPutConsumable(dragging, i);
                SetFrame(w, canPut ? Highlight : i == selectedConsumable ? Selected : FrameColor);
                w.Fill.color = FillTint(w, item != null ? GradeColors[(int)item.grade] : SlotEmpty, item == null);
                ShowItem(w, item);
                w.Label.color = LabelTint(w);
                w.Count.text = item != null && inventory.ConsumableCount(i) > 1 ? inventory.ConsumableCount(i).ToString() : "";
                w.Count.color = TextColor;
                w.Corner.color = TextColor;
            }
            stoneText.text = $"진화의 돌 ×{inventory.EvolutionStones}";

            // 설명은 마우스를 올리면 뜨는 금테 상자가 맡는다 (12/8 회의: 아래 설명 칸 없앰)

            // 보관함 아이템 버튼
            bool stashSelected = selectedStash >= 0;
            int gain = stashSelected && inventory.Config != null ? inventory.Config.DismantleValue(inventory.Stash[selectedStash].grade) : 0;
            SetButton(dismantleButton, stashSelected, stashSelected ? $"분해 (+{gain})" : "분해");
            var nm = NetworkManager.Singleton;
            SetButton(dropButton, stashSelected && nm != null && nm.IsListening, "내려놓기 (동료에게 주기)");

            messageText.text = message;
        }

        void RefreshQuickBar()
        {
            for (int i = 0; i < PlayerInventory.ConsumableSlots; i++)
            {
                var w = quickSlots[i];
                var item = inventory.ConsumableAt(i);
                w.Fill.color = FillTint(w, item != null ? GradeColors[(int)item.grade] : SlotEmpty, item == null);
                ShowItem(w, item);
                w.Label.color = LabelTint(w);
                w.Count.text = item != null && inventory.ConsumableCount(i) > 1 ? inventory.ConsumableCount(i).ToString() : "";
                w.Count.color = TextColor;
                w.Corner.color = TextColor;
            }
            quickStoneText.text = inventory.EvolutionStones > 0 ? $"진화의 돌 ×{inventory.EvolutionStones}" : "";
        }

        /// <summary>칸 안에 들어가는 한 글자: 패시브는 태그, 인장은 '인', 소모품은 이름 마지막 낱말의 첫 글자 (예: 별빛 물약 → 물).</summary>
        static string ShortName(ItemData item)
        {
            if (item.kind == ItemKind.Passive) return item.classOnly ? "인" : TagShort[(int)item.tag];
            if (string.IsNullOrEmpty(item.displayName)) return "?";
            var name = item.displayName.Trim();
            int space = name.LastIndexOf(' ');
            return name.Substring(space + 1, 1);
        }

        static string EffectText(ItemData item)
        {
            switch (item.consumableEffect)
            {
                case ConsumableEffect.HealPercent: return $"체력 {item.value:0.#}% 회복";
                case ConsumableEffect.UltGaugePercent: return $"R 게이지 {item.value:0.#}% 회복";
                case ConsumableEffect.DamageGuard: return $"{item.consumableSeconds:0.#}초 동안 받는 피해 -{item.value:0.#}%";
                case ConsumableEffect.ScreenBlast: return $"화면 안의 모든 적에게 물리공격력 {item.value:0.#}% 피해";
                case ConsumableEffect.Stealth: return $"{item.consumableSeconds:0.#}초 동안 투명, 이동속도 +{item.value:0.#}%";
                default: return "";
            }
        }

        /// <summary>시너지 설명: 지금 단계와 다음 단계 효과. 가장 많이 모인 지름 줄 하나로 센다.</summary>
        static string SynergyText(OrbitInventory orbit, int synergy)
        {
            int tier = orbit.SynergyTier(synergy);
            int count = orbit.SynergyItemCount(synergy, out int line);
            // 12/8 NK: 지름 한 줄 (line번 줄기 + 맞은편 줄기 + 핵 = 9칸)로 센다
            string where = line >= 0 ? $"{AxisNames[line]}-{AxisNames[line + OrbitInventory.SynergyLines]} 줄에 {count}/{OrbitInventory.MaxSynergyTier}개" : "아직 없음";
            bool synergyLocked = orbit.IsSynergyLocked(synergy);
            string state = tier > 0 ? tier + "단" : synergyLocked ? "잠김" : "꺼짐";
            string text = $"{SynergyNames[synergy]}  [{state} · {where}]";
            if (synergyLocked)
            {
                int active = orbit.ActiveSynergy;
                int raw = orbit.RawSynergyTier(synergy);
                text += $"\n시너지는 하나만 켜진다. 지금 {SynergyEffects.Names[active]} 시너지가 켜져 있어서 잠겼다" + (raw > 0 ? $" (모인 개수로는 {raw}단)" : "") + ".";
                text += $"\n{SynergyEffects.Names[active]} 시너지가 2단 아래로 내려가면 풀린다.";
            }
            if (tier > 0) text += $"\n지금 {tier}단: {SynergyEffects.Describe(synergy, tier)}";
            int next = tier > 0 ? tier + 1 : OrbitInventory.MinSynergyTier;
            if (next <= OrbitInventory.MaxSynergyTier) text += $"\n{next}단 (한 줄에 {next}개): {SynergyEffects.Describe(synergy, next)}";
            else text += "\n한 줄 9칸을 모두 채운 최고 단계다";
            return text;
        }

        /// <summary>줄기 설명: 줄기 일반 시너지 (12/8 NK) + 줄기 끝 스탯. 설명창이 여섯 줄 남짓이라 짧게 쓴다.</summary>
        static string AxisText(PlayerInventory inventory, int spoke)
        {
            var orbit = inventory.Orbit;
            float mul = orbit.SpokeMultiplier(spoke);
            int count = orbit.SpokeItemCount(spoke);
            int tier = orbit.SpokeSynergyTier(spoke);
            string text = $"{SpokeSynergies.Names[spoke]} 줄기 시너지  [{(tier > 0 ? tier + "단" : "꺼짐")} · 핵 포함 {count}/{SpokeSynergies.MaxTier}칸]";
            text += tier > 0 ? $"\n지금 {tier}단: {SpokeSynergies.EffectText(spoke, tier)}"
                : "\n아이템 종류 상관없이 이 줄기(핵 포함)에 2개 이상이면 켜진다";
            int next = tier > 0 ? tier + 1 : SpokeSynergies.MinTier;
            if (next <= SpokeSynergies.MaxTier) text += $"\n{next}개: {SpokeSynergies.EffectText(spoke, next)}";
            // 12/8 NK: 줄기 스탯 이름(공격 속도 등)은 화면에서 뺐다. 빙고 배율만 알려 준다
            if (mul > 1f) text += $"\n줄기 빙고 ×{mul:0.##}";
            if (orbit.IsSpokeLocked(spoke)) text += "\n잠긴 줄기: 고리를 돌려도 움직이지 않는다";
            return text;
        }

        /// <summary>툴팁 본문 (이름·등급·시너지·수치는 머리와 아래 줄에 따로 쓴다).</summary>
        string DescribeBody(ItemData item)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (item.kind == ItemKind.Consumable || item.kind == ItemKind.EvolutionStone)
            {
                if (!string.IsNullOrEmpty(item.SummaryText)) lines.Add(item.SummaryText);
                return string.Join("\n", lines);
            }
            if (item.classOnly)
            {
                var character = item.requiredCharacter;
                string who = character != null && !string.IsNullOrEmpty(character.displayName) ? character.displayName : "정해진 캐릭터";
                lines.Add($"{who} 전용. 어느 줄기에서도 그 시너지로 센다 (와일드)");
                var current = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerForm>() : null;
                if (current != null && !item.WorksFor(current.Character)) lines.Add("지금 캐릭터에게는 효과가 없다");
            }
            if (!string.IsNullOrEmpty(item.StatText)) lines.Add(item.StatText);
            if (!string.IsNullOrEmpty(item.SpecialText)) lines.Add(item.SpecialText);
            if (item.CanAwaken) lines.Add("핵에 넣으면 깨어난다: " + item.AwakenText);
            if (!string.IsNullOrEmpty(item.description)) lines.Add(item.description);
            return string.Join("\n", lines);
        }

        string Describe(ItemData item)
        {
            string head = $"{item.displayName}  [{GradeNames[(int)item.grade]} · {item.KindName}";
            switch (item.kind)
            {
                case ItemKind.Consumable:
                    return head + "]\n" + item.SummaryText;
                case ItemKind.EvolutionStone:
                    return head + "]\n" + item.SummaryText;
            }
            string text = head + $" · {(item.classOnly ? "와일드" : TagNames[(int)item.tag] + " 시너지")} · 줄기 수치 +{item.value:0.#}]";
            if (item.classOnly)
            {
                var character = item.requiredCharacter;
                string who = character != null && !string.IsNullOrEmpty(character.displayName) ? character.displayName : "정해진 캐릭터";
                text += $"\n{who} 전용. 어느 줄기에서도 그 시너지로 센다 (와일드)";
                var current = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerForm>() : null;
                if (current != null && !item.WorksFor(current.Character)) text += "\n지금 캐릭터에게는 효과가 없다";
            }
            if (!string.IsNullOrEmpty(item.StatText)) text += "\n" + item.StatText;
            if (!string.IsNullOrEmpty(item.SpecialText)) text += "\n" + item.SpecialText;
            if (item.CanAwaken) text += "\n핵에 넣으면 깨어난다: " + item.AwakenText;
            if (!string.IsNullOrEmpty(item.description)) text += "\n" + item.description;
            return text;
        }

        void SetButton(ButtonWidget b, bool enabled, string label)
        {
            b.Button.interactable = enabled;
            b.Image.color = b.Art ? (enabled ? Color.white : ButtonArtOff) : (enabled ? ButtonColor : ButtonOff);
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

            BuildQuickBar(root);

            // 닫혀 있을 때도 보이는 알림 (오른쪽 아래, 소모품 칸 위)
            toast = Label(root, "Toast", new Vector2(RefWidth - 258, 78), new Vector2(250, 24), TextAnchor.LowerRight);

            var panelRect = NewRect("Panel", root);
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = panelRect.offsetMax = Vector2.zero;
            panel = panelRect.gameObject;

            var dim = Box(panelRect, "Dim", Vector2.zero, new Vector2(RefWidth, RefHeight), Dim);
            dim.raycastTarget = true; // 뒤쪽이 눌리지 않게
            bool goldWindow = gold != null && gold.window != null;
            bool windowArt = windowSprite != null || goldWindow;
            if (goldWindow)
            {
                kit.Window(panelRect, "Window", new Vector2(8, 8), new Vector2(624, 344), "궤도 인벤토리");
                kit.Label(panelRect, "CloseHint", new Vector2(520, 332), new Vector2(100, 12), "[I] 닫기", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.Gold);
            }
            else if (windowSprite != null)
            {
                // 픽셀랩 창: 테두리 띠가 창 밖으로 조금 나가게 키워서, 안쪽 배치(궤도·보관함)는 그대로 둔다
                Skinned(panelRect, "Window", new Vector2(8, 2), new Vector2(624, 356), windowSprite, Color.white);
            }
            else
            {
                Box(panelRect, "Frame", new Vector2(15, 9), new Vector2(610, 342), FrameColor);
                Box(panelRect, "Back", new Vector2(16, 10), new Vector2(608, 340), PanelColor);
            }
            if (!goldWindow)
                Label(panelRect, "Title", windowArt ? new Vector2(36, 332) : new Vector2(24, 334), new Vector2(300, 12), TextAnchor.MiddleLeft).text = "궤도 인벤토리   [I] 닫기";

            BuildOrbit(panelRect);
            BuildStash(panelRect);

            messageText = Label(panelRect, "Message", windowArt ? new Vector2(24, 16) : new Vector2(24, 14), new Vector2(590, 12), TextAnchor.MiddleLeft);
            messageText.color = Highlight;

            // 끄는 동안 마우스를 따라다니는 아이템 그림 (맨 위에 그려지게 마지막에 만든다. 눌리지 않는다)
            ghost = new SlotWidget { Art = slotSprite != null };
            if (ghost.Art)
            {
                ghost.Frame = Skinned(panelRect, "DragGhost", Vector2.zero, new Vector2(StashCell, StashCell), GoldSlots && gold.slotOn != null ? gold.slotOn : slotSprite, GoldSlots ? Color.white : Highlight);
                ghost.Fill = GoldSlots
                    ? Box(ghost.Frame.rectTransform, "Fill", new Vector2(2, 2), new Vector2(StashCell - 4, 1), Color.clear)
                    : Box(ghost.Frame.rectTransform, "Fill", new Vector2(ArtInset, ArtInset), Vector2.one * (StashCell - ArtInset * 2), Color.clear);
            }
            else
            {
                ghost.Frame = Box(panelRect, "DragGhost", Vector2.zero, new Vector2(StashCell, StashCell), Highlight);
                ghost.Fill = Box(ghost.Frame.rectTransform, "Fill", new Vector2(1, 1), new Vector2(StashCell - 2, StashCell - 2), SlotEmpty);
            }
            AddIcon(ghost, StashCell);
            ghost.Label = Label(ghost.Frame.rectTransform, "Label", Vector2.zero, new Vector2(StashCell, StashCell), TextAnchor.MiddleCenter);
            ghost.Label.color = FrameColor;
            ghost.Frame.gameObject.SetActive(false);

            // 마우스를 올리면 뜨는 설명 (12/8 NK). 맨 위에 그려지게 마지막에 만들고, 눌리지 않는다
            tipPanel = panelRect;
            // 12/8 SH: 금테 알림판(깎은 모서리)과 같은 판. 첫 줄(이름)은 노란 글자
            tipFrame = kit.Toast(panelRect, "TipFrame", Vector2.zero, new Vector2(TipWidth, 20));
            tipText = Label(tipFrame.rectTransform, "TipText", new Vector2(TipPad, 5), new Vector2(TipWidth - TipPad * 2, 12), TextAnchor.UpperLeft);
            tipText.supportRichText = true;
            tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 12/8 SH 시안: 아이템 머리 (등급 색 줄, 아이콘 칸, 이름, 칩, 점선) + 흐린 아래 줄
            var tipRect = tipFrame.rectTransform;
            tipStrip = Box(tipRect, "GradeStrip", Vector2.zero, new Vector2(TipWidth - 6, 2), Color.white);
            tipSlot = kit.Slot(tipRect, "IconSlot", Vector2.zero, new Vector2(36, 36), MenuKit.SlotState.Normal);
            tipIcon = Box(tipSlot.rectTransform, "Icon", new Vector2(2, 2), new Vector2(32, 32), Color.white);
            tipIcon.preserveAspect = true;
            tipName = kit.Label(tipRect, "Name", Vector2.zero, new Vector2(TipWidth - TipPad * 2 - 40, 12), "", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            tipChips = kit.Rect(tipRect, "Chips", Vector2.zero, new Vector2(TipWidth - TipPad * 2 - 40, 11));
            tipLine = kit.DotLine(tipRect, "Line", Vector2.zero, TipWidth - TipPad * 2);
            tipFoot = Label(tipRect, "Foot", Vector2.zero, new Vector2(TipWidth - TipPad * 2, 12), TextAnchor.UpperLeft);
            tipFoot.horizontalOverflow = HorizontalWrapMode.Wrap;
            tipFoot.color = MenuKit.DimText;
            tipFrame.gameObject.SetActive(false);
        }

        /// <summary>화면이 닫혀 있을 때 오른쪽 아래에 보이는 소모품 칸 4개 (숫자 키 1~4).</summary>
        void BuildQuickBar(RectTransform parent)
        {
            var bar = NewRect("QuickBar", parent);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            quickBar = bar.gameObject;
            // 12/7 HUD 시안 D: 오른쪽 아래 Q·E·R 큰 칸(높이 10~44) 바로 위에, 오른쪽 끝을 R 칸과 맞춰 둔다.
            const float quickY = 54f;
            float x0 = RefWidth - 8 - PlayerInventory.ConsumableSlots * (QuickCell + 4) + 4;
            for (int i = 0; i < quickSlots.Length; i++)
                quickSlots[i] = ConsumableWidget(bar, "Quick" + i, new Vector2(x0 + i * (QuickCell + 4), quickY), QuickCell, i, null);
            quickStoneText = Label(bar, "QuickStones", new Vector2(x0 - 104, quickY), new Vector2(100, QuickCell), TextAnchor.MiddleRight);
        }

        void BuildOrbit(RectTransform parent)
        {
            // 고리: 큰 원부터 겹쳐 그린다
            for (int r = 0; r <= CoreIndex; r++)
            {
                float rad = RingDiscRadius[r];
                ringEdges[r] = Box(parent, RingNames[r] + "Edge", Center - Vector2.one * (rad + 1), Vector2.one * (rad + 1) * 2, FrameColor);
                ringEdges[r].sprite = disc;
                if (RingArt(r))
                {
                    // 픽셀랩 고리판: 그림 원래 크기(1픽셀 = 게임 1픽셀)로 궤도 가운데에 둔다
                    ringEdges[r].enabled = false;
                    var sprite = RingSprite(r);
                    Vector2 size = sprite.rect.size;
                    ringDiscs[r] = Box(parent, RingNames[r] + "Disc", Center - size * 0.5f, size, Color.white);
                    ringDiscs[r].sprite = sprite;
                }
                else
                {
                    ringDiscs[r] = Box(parent, RingNames[r] + "Disc", Center - Vector2.one * rad, Vector2.one * rad * 2, RingColors[r]);
                    ringDiscs[r].sprite = disc;
                }
            }
            // 바퀴살 선 (빙고면 금색)
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                var line = Box(parent, "Spoke" + s, Center, new Vector2(1, RingDiscRadius[0]), SpokeLine);
                line.rectTransform.pivot = new Vector2(0.5f, 0f);
                line.rectTransform.anchoredPosition = Center;
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, -60f * s);
                spokeLines[s] = line;
            }
            // 고리 끌기 영역 (12/8 NK): 고리판 전체를 덮는 투명한 판. 칸보다 먼저 만들어 칸 밑에 둔다
            var dragArea = Box(parent, "RingDragArea", Center - Vector2.one * RingDiscRadius[0], Vector2.one * RingDiscRadius[0] * 2, new Color(0f, 0f, 0f, 0f));
            dragArea.sprite = disc;
            dragArea.raycastTarget = true;
            ringDragArea = dragArea.rectTransform;
            dragArea.gameObject.AddComponent<RingDragSource>().View = this;
            // 칸
            for (int r = 0; r <= CoreIndex; r++)
            {
                var ring = (OrbitRing)r;
                int count = OrbitInventory.SlotCount(ring);
                orbitSlots[r] = new SlotWidget[count];
                for (int s = 0; s < count; s++)
                {
                    int spoke = s;
                    Vector2 pos = r == CoreIndex ? Center : Polar(RingSlotRadius[r], s);
                    var w = Slot(parent, $"Slot_{RingNames[r]}_{s}", pos - Vector2.one * (SlotSize * 0.5f), SlotSize, () => ClickOrbitSlot(ring, spoke), true);
                    var target = w.Frame.gameObject.AddComponent<OrbitDropTarget>();
                    target.View = this;
                    target.Ring = ring;
                    target.Spoke = spoke;
                    if (r != CoreIndex) w.Frame.gameObject.AddComponent<RingDragSource>().View = this; // 칸 위에서 끌어도 고리가 돈다
                    if (r != CoreIndex && gateLockSprite != null)
                    {
                        // 입구가 아닌 빈 칸 표시: 16px 그림을 칸 가운데에 원래 크기로 놓는다 (도트가 번지지 않게)
                        w.Lock = Box(w.Frame.rectTransform, "GateLock", Vector2.one * ((SlotSize - 16f) * 0.5f), Vector2.one * 16f, Color.white);
                        w.Lock.sprite = gateLockSprite;
                        w.Lock.enabled = false;
                    }
                    var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                    tip.View = this; tip.Kind = 0; tip.Ring = ring; tip.Index = spoke;
                    orbitSlots[r][s] = w;
                }
            }
            // 줄기 끝 기본 스탯 (누르면 설명) + 줄기 잠금 버튼
            // (맨 위 줄기는 스탯 오른쪽, 맨 아래 줄기는 스탯 왼쪽(오른쪽에 시너지 목록), 비스듬한 위쪽 줄기는 스탯 위, 아래쪽 줄기는 스탯 아래)
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                int spoke = s;
                Vector2 pos = Polar(RingDiscRadius[0] + 18f, s);
                var hit = Box(parent, "AxisButton" + s, pos - new Vector2(30, 16), new Vector2(60, 32), new Color(0, 0, 0, 0));
                hit.raycastTarget = true;
                var button = hit.gameObject.AddComponent<UI.Button>();
                button.transition = UI.Selectable.Transition.None;
                button.onClick.AddListener(() => ClickAxis(spoke));
                var axisTip = hit.gameObject.AddComponent<HoverTip>();
                axisTip.View = this; axisTip.Kind = 3; axisTip.Index = spoke;
                // 줄기 끝 글자: 일반 시너지 이름과 단계 (입구 줄기는 위에 "입구", 12/8 NK)
                axisLabels[s] = Label(hit.rectTransform, "Axis" + s, Vector2.zero, new Vector2(60, 32), TextAnchor.MiddleCenter);
                bool upper = s == 1 || s == OrbitInventory.Spokes - 1;
                var lockPos = s == 0 ? pos + new Vector2(32, -6)
                    : s == OrbitInventory.Spokes / 2 ? pos + new Vector2(-62, -6)
                    : pos + new Vector2(-15, upper ? 17 : -29);
                lockButtons[s] = Button(parent, "LockButton" + s, lockPos, new Vector2(30, 11), "잠금", () => ClickLock(spoke), true);
            }
            // 특수 시너지·일반 시너지 버튼은 오른쪽(BuildStash)으로 옮겼다 (12/8 SH)
            // 고리별 회전 버튼 (궤도 왼쪽 아래)
            for (int r = 0; r < OrbitInventory.Rings; r++)
            {
                var ring = (OrbitRing)r;
                float y = 64 - r * 14;
                ringLabels[r] = Label(parent, "RotateLabel" + r, new Vector2(22, y), new Vector2(48, 12), TextAnchor.MiddleLeft);
                ringLabels[r].text = RingNames[r] + " 고리";
                rotateButtons[r] = new[]
                {
                    Button(parent, "RotateCCW" + r, new Vector2(70, y), new Vector2(22, 12), "<", () => ClickRotate(ring, -1), true),
                    Button(parent, "RotateCW" + r, new Vector2(94, y), new Vector2(22, 12), ">", () => ClickRotate(ring, 1), true),
                };
            }
        }

        void BuildStash(RectTransform parent)
        {
            const float x0 = 352f;
            stashTitle = Label(parent, "StashTitle", new Vector2(x0, 324), new Vector2(250, 12), TextAnchor.MiddleLeft);
            for (int i = 0; i < stashSlots.Length; i++)
            {
                int index = i;
                int col = i % StashColumns, row = i / StashColumns;
                var pos = new Vector2(x0 + col * StashPitch, 296 - row * StashPitch);
                var w = Slot(parent, "Stash" + i, pos, StashCell, () => ClickStashSlot(index), true);
                var source = w.Frame.gameObject.AddComponent<StashDragSource>();
                source.View = this;
                source.Index = index;
                var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 1; tip.Index = index;
                stashSlots[i] = w;
            }

            Label(parent, "ConsumableTitle", new Vector2(x0, 198), new Vector2(200, 10), TextAnchor.MiddleLeft).text = "소모품 (숫자 키 1·2·3·4)";
            for (int i = 0; i < consumableSlots.Length; i++)
            {
                int slot = i;
                var w = ConsumableWidget(parent, "Consumable" + i, new Vector2(x0 + i * (StashCell + 6), 168), StashCell, i, () => ClickConsumableSlot(slot));
                var target = w.Frame.gameObject.AddComponent<ConsumableDropTarget>();
                target.View = this;
                target.Slot = slot;
                var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 2; tip.Index = slot;
                consumableSlots[i] = w;
            }
            stoneText = Label(parent, "Stones", new Vector2(x0 + 130, 168), new Vector2(120, StashCell), TextAnchor.MiddleLeft);

            // 12/8 SH: 아래 설명 칸 대신 시너지 버튼 두 묶음 (마우스를 올리면 설명, 누르면 고른 표시)
            kit.DotLine(parent, "SynergyLine", new Vector2(x0, 163), 258);
            Label(parent, "SynergyTitle", new Vector2(x0, 151), new Vector2(258, 10), TextAnchor.MiddleLeft).text = "특수 시너지 (한 줄 9칸에 2~9개, 하나만 켜진다)";
            for (int i = 0; i < OrbitInventory.SynergyCount; i++)
            {
                int synergy = i;
                var p = new Vector2(x0 + 1 + (i % 3) * 87, 137 - (i / 3) * 15);
                synergyButtons[i] = Button(parent, "Synergy" + i, p, new Vector2(82, 11), TagNames[i + 1], () => ClickSynergy(synergy), true);
                ButtonIcon(synergyButtons[i], gold != null ? gold.SynergyIcon(i) : null);
                var tip = synergyButtons[i].Image.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 4; tip.Index = synergy;
            }
            Label(parent, "GeneralTitle", new Vector2(x0, 109), new Vector2(258, 10), TextAnchor.MiddleLeft).text = $"일반 시너지 (줄기마다, {SpokeSynergies.MinTier}개부터)";
            for (int i = 0; i < OrbitInventory.Spokes; i++)
            {
                int spoke = i;
                var p = new Vector2(x0 + 1 + (i % 3) * 87, 95 - (i / 3) * 15);
                generalButtons[i] = Button(parent, "General" + i, p, new Vector2(82, 11), SpokeSynergies.Names[i], () => ClickAxis(spoke), true);
                ButtonIcon(generalButtons[i], gold != null ? gold.SpokeIcon(i) : null);
                var tip = generalButtons[i].Image.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 3; tip.Index = spoke;
            }

            dismantleButton = Button(parent, "Dismantle", new Vector2(x0 + 1, 59), new Vector2(84, 12), "분해", ClickDismantle, true);
            dropButton = Button(parent, "Drop", new Vector2(x0 + 89, 59), new Vector2(170, 12), "내려놓기 (동료에게 주기)", ClickDrop, true);

            Label(parent, "StashHint", new Vector2(x0, 30), new Vector2(260, 24), TextAnchor.UpperLeft).text =
                "끌어다 금빛 입구 칸에 놓고, 고리를 돌려 옮긴다.\n마우스를 올리면 아이템·줄기·시너지 설명이 나온다.";
        }

        /// <summary>버튼 왼쪽에 12px 아이콘을 넣고 글자를 오른쪽으로 민다 (12/8 SH, TEMP 아이콘).</summary>
        void ButtonIcon(ButtonWidget b, Sprite icon)
        {
            if (b == null || icon == null) return;
            var img = Box(b.Image.rectTransform, "Icon", new Vector2(4, 1), new Vector2(12, 12), Color.white);
            img.sprite = icon;
            b.Label.rectTransform.anchoredPosition += new Vector2(7, 0);
        }

        /// <summary>소모품 칸 하나: 칸 + 키 번호(왼쪽 위) + 쌓인 수(오른쪽 아래).</summary>
        SlotWidget ConsumableWidget(RectTransform parent, string name, Vector2 pos, float size, int slot, UnityEngine.Events.UnityAction onClick)
        {
            var w = Slot(parent, name, pos, size, onClick, true);
            w.Corner = Label(w.Frame.rectTransform, "Key", new Vector2(2, size - 10), new Vector2(8, 9), TextAnchor.MiddleLeft);
            w.Corner.text = (slot + 1).ToString();
            w.Count = Label(w.Frame.rectTransform, "Count", new Vector2(size - 10, 1), new Vector2(9, 9), TextAnchor.MiddleRight);
            // 그림 위에서도 읽히게 글자에 테두리를 두른다
            w.Corner.gameObject.AddComponent<UI.Outline>().effectColor = FrameColor;
            w.Count.gameObject.AddComponent<UI.Outline>().effectColor = FrameColor;
            return w;
        }

        /// <summary>바퀴살 번호(0이 위쪽, 시계 방향. 돌아가는 중에는 소수)와 반지름으로 위치를 구한다.</summary>
        static Vector2 Polar(float radius, float spoke)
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
            t.fontSize = UiFont.Small; // 12/8 SH: Galmuri 10px (예전 fontSize 8 칸은 쓰지 않는다)
            t.color = TextColor;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>
        /// 누를 수 있는 칸: 테두리 + 안쪽 색 + 글자. onClick이 없으면 눌리지 않는다.
        /// art면 픽셀랩 칸 그림을 쓴다. 등급색은 칸 안쪽에 반투명으로 깐다.
        /// </summary>
        SlotWidget Slot(RectTransform parent, string name, Vector2 pos, float size, UnityEngine.Events.UnityAction onClick, bool art = false)
        {
            var w = new SlotWidget { Art = art && slotSprite != null };
            w.Frame = w.Art
                ? Skinned(parent, name, pos, new Vector2(size, size), slotSprite, Color.white)
                : Box(parent, name, pos, new Vector2(size, size), FrameColor);
            if (onClick != null)
            {
                w.Frame.raycastTarget = true;
                var button = w.Frame.gameObject.AddComponent<UI.Button>();
                button.transition = UI.Selectable.Transition.None;
                button.onClick.AddListener(onClick);
            }
            // 금빛 칸: 등급은 칸 아래 1px 줄로 (메뉴 칸과 같다). 예전 그림 칸은 안쪽에 반투명으로 깐다
            w.Fill = w.Art
                ? (GoldSlots ? Box(w.Frame.rectTransform, "Fill", new Vector2(2, 2), new Vector2(size - 4, 1), Color.clear)
                    : Box(w.Frame.rectTransform, "Fill", new Vector2(ArtInset, ArtInset), Vector2.one * (size - ArtInset * 2), Color.clear))
                : Box(w.Frame.rectTransform, "Fill", new Vector2(1, 1), new Vector2(size - 2, size - 2), SlotEmpty);
            AddIcon(w, size);
            w.Label = Label(w.Frame.rectTransform, "Label", Vector2.zero, new Vector2(size, size), TextAnchor.MiddleCenter);
            w.Tag = Label(w.Frame.rectTransform, "Tag", new Vector2(size - 9, 0), new Vector2(9, 9), TextAnchor.LowerRight);
            w.Tag.gameObject.AddComponent<UI.Outline>().effectColor = FrameColor;
            return w;
        }

        /// <summary>칸 안쪽(테두리 안)에 아이템 그림 자리를 만든다. 처음에는 꺼 둔다.</summary>
        void AddIcon(SlotWidget w, float size)
        {
            float inset = w.Art ? 2f : 1f;
            w.Icon = Box(w.Frame.rectTransform, "Icon", new Vector2(inset, inset), Vector2.one * (size - inset * 2), Color.white);
            w.Icon.preserveAspect = true;
            w.Icon.enabled = false;
        }

        /// <summary>칸에 아이템을 보여 준다. 그림이 있으면 그림 + 태그 글자, 없으면 지금처럼 글자 하나.</summary>
        static void ShowItem(SlotWidget w, ItemData item, bool faded = false)
        {
            bool hasIcon = item != null && item.icon != null;
            if (w.Icon != null)
            {
                w.Icon.sprite = hasIcon ? item.icon : null;
                w.Icon.enabled = hasIcon;
                w.Icon.color = faded ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }
            w.Label.text = item != null && !hasIcon && !faded ? ShortName(item) : "";
            if (w.Tag != null)
            {
                w.Tag.text = hasIcon && !faded && item.kind == ItemKind.Passive ? (item.classOnly ? "인" : TagShort[(int)item.tag]) : "";
                w.Tag.color = TextColor;
            }
        }

        /// <summary>버튼. art면 픽셀랩 버튼 그림을 쓴다.</summary>
        ButtonWidget Button(RectTransform parent, string name, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick, bool art = false)
        {
            var b = new ButtonWidget { Art = art && buttonSprite != null };
            if (b.Art)
            {
                b.Image = Skinned(parent, name, pos - Vector2.one, size + Vector2.one * 2, buttonSprite, Color.white);
                b.Root = b.Image.gameObject;
            }
            else
            {
                var frame = Box(parent, name, pos - Vector2.one, size + Vector2.one * 2, FrameColor);
                b.Root = frame.gameObject;
                b.Image = Box(frame.rectTransform, "Face", Vector2.one, size, ButtonColor);
            }
            b.Image.raycastTarget = true;
            b.Button = b.Image.gameObject.AddComponent<UI.Button>();
            b.Button.transition = UI.Selectable.Transition.None;
            b.Button.onClick.AddListener(onClick);
            b.Label = Label(b.Image.rectTransform, "Label", b.Art ? Vector2.one : Vector2.zero, size, TextAnchor.MiddleCenter);
            b.Label.text = text;
            if (b.Art) b.Label.gameObject.AddComponent<UI.Outline>().effectColor = FrameColor;
            return b;
        }

        // ---- 픽셀랩 UI 그림 ----

        /// <summary>이 고리를 픽셀랩 고리판 그림으로 그리는지.</summary>
        bool RingArt(int r) => RingSprite(r) != null;

        /// <summary>고리 번호에 맞는 고리판 그림. 0(바깥)은 새 고리라 outerRingSprite, 나머지는 ringSprites를 한 칸씩 안쪽으로 쓴다.</summary>
        Sprite RingSprite(int r)
        {
            if (r == 0) return outerRingSprite;
            int i = r - 1;
            return ringSprites != null && i < ringSprites.Length ? ringSprites[i] : null;
        }

        /// <summary>픽셀랩 칸 그림 안쪽 여백 (등급색을 까는 곳).</summary>
        const float ArtInset = 3f;

        /// <summary>
        /// 9-slice 그림 상자. 그림의 테두리 픽셀이 게임 화면 1픽셀과 같게 맞춘다 (캔버스 1유닛 = 게임 1픽셀).
        /// tiled면 가운데를 늘리지 않고 반복한다 (무늬가 있는 안쪽).
        /// </summary>
        UI.Image Skinned(RectTransform parent, string name, Vector2 pos, Vector2 size, Sprite sprite, Color color, bool tiled = false)
        {
            var img = Box(parent, name, pos, size, color);
            img.sprite = sprite;
            img.type = tiled ? UI.Image.Type.Tiled : UI.Image.Type.Sliced;
            float reference = scaler != null ? scaler.referencePixelsPerUnit : 100f;
            img.pixelsPerUnitMultiplier = reference / Mathf.Max(1f, sprite.pixelsPerUnit);
            return img;
        }

        /// <summary>칸 테두리 색: 그림 칸은 평소 흰색(그림 그대로), 선택·놓을 곳은 그 색을 곱한다.</summary>
        static Color FrameTint(SlotWidget w, Color c)
        {
            if (!w.Art) return c;
            if (c == FrameColor) return Color.white;
            if (c == Selected) return SelectedArtTint; // 은빛 그림 위에서도 눈에 띄게 진한 하늘색
            return c;
        }

        static readonly Color SelectedArtTint = new Color(0.25f, 1f, 1f, 1f);

        /// <summary>칸 안쪽 색: 그림 칸은 빈 칸이면 투명(그림의 안쪽이 보인다), 아이템이 있으면 등급색을 반투명으로.</summary>
        Color FillTint(SlotWidget w, Color c, bool empty) => !w.Art ? c : empty ? Color.clear : GoldSlots ? c : new Color(c.r, c.g, c.b, 0.55f);

        /// <summary>금빛 칸 그림을 쓰는지 (12/8 SH).</summary>
        bool GoldSlots => gold != null && gold.slot != null && slotSprite == gold.slot;

        /// <summary>
        /// 칸 테두리: 금빛 칸이면 상태에 맞는 그림으로 바꾼다 (고름 = 금테 보라, 넣을 수 있음·입구 = 노란 입구 칸, 그 밖 = 보통 칸 + 색 곱하기).
        /// 금빛 그림이 없으면 예전처럼 색만 바꾼다.
        /// </summary>
        void SetFrame(SlotWidget w, Color c)
        {
            if (w.Art && GoldSlots)
            {
                var sprite = c == Selected ? (gold.slotOn != null ? gold.slotOn : gold.slot)
                    : c == Highlight || c == GateColor ? (gold.slotGate != null ? gold.slotGate : gold.slot)
                    : gold.slot;
                if (w.Frame.sprite != sprite) w.Frame.sprite = sprite;
                w.Frame.color = c == Selected || c == Highlight || c == GateColor || c == FrameColor ? Color.white : c;
                return;
            }
            w.Frame.color = FrameTint(w, c);
        }

        /// <summary>칸 글자 색: 그림 칸은 바탕이 어두워서 밝은 글자.</summary>
        static Color LabelTint(SlotWidget w) => w.Art ? TextColor : FrameColor;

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
