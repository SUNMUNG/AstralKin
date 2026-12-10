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
    /// 12/9 NK: 커서 아래 고리를 마우스 휠로도 돌린다 (휠 한 칸 = 고리 한 칸).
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
    /// 12/9 SH 시안 B '배지 기둥' (위 설명보다 이것이 지금 배치다):
    ///   가운데 = 궤도 (줄기 끝은 아이콘 + 단계 숫자 꼬리표, 옆에 작은 자물쇠, 입구 줄기는 꼬리표 위에 "입구").
    ///   왼쪽 = 켜진 시너지 배지 기둥: 맨 위 켜진 특수 시너지 큰 배지 + 2~9단 칸, 그 아래 켜진 일반 시너지(단계 높은 순),
    ///          맨 아래 "꺼짐" 작은 배지 (꺼진 일반 시너지, 다른 특수 때문에 잠긴 특수 시너지). 효과는 마우스를 올리면 설명 상자.
    ///   오른쪽 = 보관함 6×6, 소모품 4칸, 진화의 돌, 분해·동료에게 주기. 고리 돌리기 버튼은 궤도 왼쪽 아래 구석.
    /// </summary>
    public class OrbitInventoryView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int StashColumns = 6;     // 12/9 시안 B: 오른쪽 기둥 6×6
        const int StashRows = 6;
        const float SlotSize = 18f;      // 궤도 칸
        const float StashCell = 24f;     // 보관함·소모품 칸 (12/1: 18 → 24로 키움)
        const float StashPitch = 26f;
        const float QuickCell = 18f;     // 화면이 닫혀 있을 때 보이는 소모품 칸

        // 12/2: 고리 4겹 (바깥 고리를 새로 더했다). 둘째~안쪽 고리 칸은 기존 고리판 그림(지름 204/152/96) 안에 들어가게 놓았다.
        static readonly Vector2 Center = new Vector2(300f, 174f);   // 12/9 시안 B: 궤도를 가운데로
        static readonly float[] RingSlotRadius = { 112f, 86f, 60f, 32f, 0f };   // 바깥, 둘째, 셋째, 안쪽, 핵
        static readonly float[] RingDiscRadius = { 124f, 98f, 72f, 44f, 18f };
        static readonly string[] RingNames = { "바깥", "둘째", "셋째", "안쪽", "핵" };
        const int CoreIndex = OrbitInventory.Rings; // 핵의 고리 번호
        // 12/2 NK: 줄기 끝 기본 스탯 (예전 별·달·오로라·성운·태양·공허 시너지 이름 자리)
        // 12/8 NK: 줄기는 일반 시너지 이름(혜성·초신성…)으로 부른다. 줄기 스탯 이름(공속·물리 공격력…)은 화면에서 모두 뺐다
        static readonly string[] AxisNames = SpokeSynergies.Names;
        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        static readonly string[] TagNames = { "-", "별", "달", "오로라", "성운", "태양", "공허" };
        static readonly string[] TagShort = { "", "별", "달", "오", "성", "해", "공" }; // 칸 안에 들어가는 한 글자

        static readonly Color Dim = new Color(0.004f, 0.016f, 0.03f, 0.7f);
        static readonly Color PanelColor = Hex(0x151342);
        static readonly Color FrameColor = Hex(0x010407);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color SlotEmpty = Hex(0x0B0A2A);
        static readonly Color Highlight = Hex(0xF0BE55);
        static readonly Color Selected = Hex(0x92E8FA);
        static readonly Color LockColor = Hex(0xC9695B);
        static readonly Color BoostColor = Hex(0x6FBF73);   // 자리 효과를 받는 칸
        static readonly Color ReachColor = Hex(0xB5F29B);   // 고른 자리 효과 아이템이 닿는 칸
        static readonly Color GateColor = Hex(0xF2D768);    // 비어 있는 입구 칸 (12/8 NK A안)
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
            public UI.Image Dark;    // 궤도 칸: 암흑성 (승천, 12/9 NK)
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
        readonly AxisTag[] axisTags = new AxisTag[OrbitInventory.Spokes];
        readonly LockToggle[] lockToggles = new LockToggle[OrbitInventory.Spokes];
        readonly UI.Text[] ringMultipliers = new UI.Text[OrbitInventory.Rings];
        // 12/9 시안 B: 왼쪽 시너지 배지 기둥
        SpecialBadge specialBadge;
        readonly BadgeRow[] generalRows = new BadgeRow[OrbitInventory.Spokes];
        readonly OffBadge[] offBadges = new OffBadge[OrbitInventory.Spokes + OrbitInventory.SynergyCount];
        UI.Text offTitle;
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
        // 12/9 NK 시험: 별자리 잇기 화살표·선 (OrbitMode가 Constellation일 때만 보인다)
        RectTransform constellationLayer;
        readonly UI.Image[][] arrowStubs = new UI.Image[OrbitInventory.Rings][];
        readonly UI.Image[][] arrowHeads = new UI.Image[OrbitInventory.Rings][];
        readonly List<UI.Image> chainLines = new List<UI.Image>();
        static readonly Color ChainLineColor = new Color(0.94f, 0.75f, 0.33f, 0.95f);
        static readonly Color CoreLineColor = new Color(0.57f, 0.91f, 0.98f, 0.95f);
        static readonly Color PairLineColor = new Color(0.95f, 0.63f, 0.78f, 0.95f);
        UI.Text stashHint;
        UI.Text constellationStats; // 별자리 이음 기본 스탯 (궤도 오른쪽 아래)
        /// <summary>TEMP: 별자리 화살표 그림 (픽셀랩 16px, 위를 가리킨다. 태그 색을 곱한다). 없으면 코드 도형으로 그린다.</summary>
        Sprite arrowSprite;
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
            OrbitMode.Changed += MarkDirty;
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
            OrbitMode.Changed -= MarkDirty;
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
                if (KeyBindings.Pressed(KeyBindings.GameAction.Inventory)) SetOpen(!open);
                else if (open && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            }
            if (open && inventory != null) WheelRotate();
            if (open && inventory == null) SetOpen(false);

            if (open) UpdateSpin();
            if (dirty) Refresh();
            if (open) UpdateConstellations();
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
                EndPick();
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
                message = $"{AxisNames[spoke]} 줄기 잠금을 풀었다 (줄이 비었다가 다시 다 차면 다시 잠긴다)";
            }
            else if (orbit.LockSpoke(spoke))
            {
                message = $"{AxisNames[spoke]} 줄기를 잠갔다 (고리를 돌려도 움직이지 않는다)";
            }
            else if (!orbit.IsSpokeFull(spoke))
            {
                message = $"{AxisNames[spoke]} 줄기의 네 칸이 다 차야 잠글 수 있다";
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
                        if (orbit.UsesConstellation) lines.Add("별자리 선이 핵까지 닿으면 그 선의 수치가 더 오른다");
                        break;
                    }
                    if (passive) lines.Add($"수치 {orbit.CellValue(h.Ring, h.Index):0.#} → {AxisNames[h.Index]} 줄기");
                    lines.Add($"{RingNames[(int)h.Ring]} 고리, {AxisNames[h.Index]} 줄기 칸" + (orbit.IsCellLocked(h.Ring, h.Index) ? " (잠긴 줄기)" : ""));
                    float valueBoost = orbit.ValueBoostPercent(h.Ring, h.Index);
                    float statBoost = orbit.StatBoostPercent(h.Ring, h.Index);
                    if (valueBoost > 0f) lines.Add($"자리 효과를 받아 수치 +{valueBoost:0.#}%");
                    if (statBoost > 0f) lines.Add($"자리 효과를 받아 능력치 +{statBoost:0.#}%");
                    if (orbit.UsesConstellation)
                    {
                        var line = orbit.ConstellationAt(h.Ring, h.Index);
                        float lineBoost = orbit.ConstellationPercent(h.Ring, h.Index);
                        if (line != null && lineBoost > 0f)
                            lines.Add(line.Pair ? $"쌍성(서로 가리킴): 수치 +{lineBoost:0.#}%"
                                : $"별자리 선 {line.Length}칸{(line.ReachesCore ? " (핵까지)" : "")}: 수치 +{lineBoost:0.#}%");
                        lines.Add(ArrowHint(orbit, h.Ring, h.Index));
                    }
                    if (item.IsPositionEffect) lines.Add("밝은 초록 테두리가 효과가 닿는 칸이다");
                    break;
                case 1:
                    if (passive) lines.Add($"수치 {item.value:0.#}");
                    if (item.IsOrbitItem)
                        lines.Add(orbit.HasRoomFor(item) ? (orbit.UsesEntryGate ? "끌어다 궤도의 입구 칸(금빛 테두리)에 놓으면 들어간다" : "끌어다 궤도의 칸에 놓으면 들어간다")
                            : orbit.HasRoomAfterRotate(item) ? "입구 칸이 차 있다. 고리를 돌려 빈 칸을 입구로 가져온다"
                            : "지금은 넣을 수 있는 칸이 없다");
                    else if (item.kind == ItemKind.Consumable) lines.Add("끌어다 소모품 칸에 놓으면 들어간다");
                    if (item.IsOrbitItem && orbit.UsesConstellation) lines.Add("화살표: 궤도에 넣을 때 방향이 무작위로 정해진다");
                    break;
                default:
                    lines.Add($"소모품 {h.Index + 1}번 칸, {inventory.ConsumableCount(h.Index)}개. 숫자 키 {h.Index + 1}로 쓴다");
                    break;
            }
            return string.Join("\n", lines);
        }

        /// <summary>툴팁 칩: 시너지(패시브) 또는 종류 이름.</summary>
        static string TipChipLabel(ItemData item) =>
            item.kind != ItemKind.Passive ? item.KindName : SynergyName(item);

        /// <summary>궤도 아이템이 어느 시너지로 세는지. 12/9 NK: 특수 시너지가 없는 일반 아이템(태그 없음)은 "- 시너지" 대신 "특수 시너지 없음"으로 적는다.</summary>
        static string SynergyName(ItemData item) =>
            item.classOnly ? "와일드" : item.tag == ItemTag.None ? "특수 시너지 없음" : TagNames[(int)item.tag] + " 시너지";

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
            // 12/9 시안 B: 마우스를 올린 시너지 줄은 보라 띠
            for (int i = 0; i < generalRows.Length; i++)
                if (generalRows[i] != null) generalRows[i].Back.color = open && tipOwner == generalRows[i].Tip ? RowHover : Color.clear;
            var mouse = Mouse.current;
            ItemData item = null;
            int synergyIndex = -1;
            bool special = false;
            var darkTip = DarkStarKind.None; // 암흑성 칸 설명 (승천, 12/9 NK)
            if (open && dragIndex < 0 && dragRing < 0 && mouse != null && inventory != null && tipOwner != null)
            {
                // 12/9: 왼쪽 배지는 순서가 바뀌므로 Index가 비어(-1) 있을 수 있다
                if (tipOwner.Kind == 3 || tipOwner.Kind == 4) { synergyIndex = tipOwner.Index; special = tipOwner.Kind == 4; }
                else
                {
                    item = TipItem(tipOwner);
                    if (item == null && tipOwner.Kind == 0) darkTip = inventory.Orbit.DarkAt(tipOwner.Ring, tipOwner.Index);
                }
            }
            if (item == null && synergyIndex < 0 && darkTip == DarkStarKind.None)
            {
                if (tipFrame.gameObject.activeSelf) tipFrame.gameObject.SetActive(false);
                tipShown = null;
                tipKey = null;
                return;
            }
            // 12/9: 시너지 설명도 아이템과 같은 시안 모양 (아이콘, 금색 이름, 종류·단계 칩, 점선, 단계 효과, 흐린 아래 줄)
            float h = item != null ? LayoutItemTip(item)
                : darkTip != DarkStarKind.None ? LayoutDarkStarTip(darkTip, tipOwner.Ring, tipOwner.Index)
                : LayoutSynergyTip(special, synergyIndex);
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
        /// <summary>지금 시너지 설명에 보이는 것 (시너지 종류·번호·단계 칩). 바뀔 때만 머리를 다시 만든다.</summary>
        string tipKey;
        const string TipNowHex = "F2D768", TipDimHex = "A094C7";

        /// <summary>
        /// 시너지 설명 (12/9 시안 B 모양). special = 특수 시너지(별·달…), 아니면 줄기 일반 시너지(혜성…).
        /// 머리: 시너지 색 줄, 아이콘, 금색 이름, "특수/일반" + 단계 칩. 본문: 단계별 효과 (지금 단계 노랑, 다음 단계 흐리게). 아래 줄: 세는 법.
        /// </summary>
        float LayoutSynergyTip(bool special, int index)
        {
            SetTipHeader(true);
            tipShown = null;
            var orbit = inventory.Orbit;
            string name, kindChip, tierChip, body, foot;
            Color strip, tierColor;
            Sprite icon;
            var sb = new System.Text.StringBuilder();
            if (special)
            {
                int tier = orbit.SynergyTier(index);
                bool locked = orbit.IsSynergyLocked(index);
                int raw = orbit.RawSynergyTier(index);
                int count = orbit.SynergyItemCount(index, out int line);
                name = SynergyEffects.Names[index] + " 시너지";
                kindChip = "특수";
                strip = MenuKit.TagColors[index + 1];
                icon = gold != null ? gold.SynergyIcon(index) : null;
                tierChip = tier > 0 ? tier + "단" : locked ? "잠김" : "꺼짐";
                tierColor = tier > 0 ? MenuKit.Yellow : MenuKit.DimText;
                int shown = tier > 0 ? tier : raw;
                if (shown > 0) sb.Append($"<color=#{TipNowHex}>{(tier > 0 ? "지금" : "모인 개수")} {shown}단: {SynergyEffects.Describe(index, shown)}</color>");
                int next = Mathf.Max(shown + 1, OrbitInventory.MinSynergyTier);
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(next <= OrbitInventory.MaxSynergyTier
                    ? $"<color=#{TipDimHex}>{next}단: {SynergyEffects.Describe(index, next)}</color>"
                    : $"<color=#{TipDimHex}>한 줄 9칸을 모두 채운 최고 단계</color>");
                body = sb.ToString();
                string where = line >= 0 ? $"{AxisNames[line]}–{AxisNames[line + OrbitInventory.SynergyLines]} 줄에 {count}/{OrbitInventory.MaxSynergyTier}개" : "아직 모이지 않았다";
                foot = $"{where}\n지름 한 줄(9칸)에 모인 개수가 단계. 특수 시너지는 하나만 켜진다";
                if (locked && orbit.ActiveSynergy >= 0) foot += $"\n{SynergyEffects.Names[orbit.ActiveSynergy]} 시너지가 켜져 있어 잠겼다";
            }
            else
            {
                int tier = orbit.SpokeSynergyTier(index);
                int count = orbit.SpokeItemCount(index);
                name = SpokeSynergies.Names[index] + " 시너지";
                kindChip = "일반";
                strip = Highlight;
                icon = gold != null ? gold.SpokeIcon(index) : null;
                tierChip = tier > 0 ? tier + "단" : "꺼짐";
                tierColor = tier > 0 ? MenuKit.Yellow : MenuKit.DimText;
                for (int t = SpokeSynergies.MinTier; t <= SpokeSynergies.MaxTier; t++)
                {
                    if (sb.Length > 0) sb.Append('\n');
                    string lineText = $"{t}단  {SpokeSynergies.EffectText(index, t)}";
                    sb.Append(t == tier ? $"<color=#{TipNowHex}>{lineText}</color>" : t > tier ? $"<color=#{TipDimHex}>{lineText}</color>" : lineText);
                }
                body = sb.ToString();
                foot = $"{SpokeSynergies.Names[index]} 줄기 (핵 포함) {count}/{SpokeSynergies.MaxTier}칸\n아이템 종류 상관없이 2개부터 켜진다";
                float mul = orbit.SpokeMultiplier(index);
                if (mul > 1f) foot += $"\n줄기 빙고 ×{mul:0.##}";
                if (orbit.IsSpokeLocked(index)) foot += "\n잠긴 줄기: 고리를 돌려도 움직이지 않는다";
                if (orbit.SpokeHasDarkStar(index)) foot += "\n암흑성이 있는 줄기: 단계 -1";
                if (orbit.SpokeHasGravityStar(index)) foot += $"\n중력 암흑성: 이 줄기 아이템 효과 -{AstralKin.Meta.Ascension.DarkStarGravityPenalty * 100f:0}%";
            }

            string key = (special ? "S" : "G") + index + tierChip;
            if (tipKey != key)
            {
                tipKey = key;
                tipStrip.color = strip;
                tipName.text = name;
                tipIcon.enabled = icon != null;
                if (icon != null)
                {
                    // 12px 아이콘을 2배(24px)로: 정수배라 도트가 번지지 않는다
                    tipIcon.sprite = icon;
                    tipIcon.rectTransform.sizeDelta = new Vector2(24, 24);
                    tipIcon.rectTransform.anchoredPosition = new Vector2(6, 6);
                }
                for (int i = tipChips.childCount - 1; i >= 0; i--) Destroy(tipChips.GetChild(i).gameObject);
                float x = kit.TagChip(tipChips, Vector2.zero, kindChip, special ? strip : MenuKit.LabelText) + 4f;
                kit.TagChip(tipChips, new Vector2(x, 0), tierChip, tierColor);
            }
            return PlaceTipBody(body, foot);
        }

        /// <summary>암흑성 칸 설명 (승천, 12/9 NK). 시너지 설명과 같은 모양. 판 높이를 돌려준다.</summary>
        float LayoutDarkStarTip(DarkStarKind kind, OrbitRing ring, int spoke)
        {
            SetTipHeader(true);
            tipShown = null;
            string name, body;
            switch (kind)
            {
                case DarkStarKind.Spread:
                    name = "번진 암흑성";
                    body = "암흑성에서 옆 빈 칸으로 번졌다. 이 칸에는 아이템을 넣을 수 없다.";
                    break;
                case DarkStarKind.Gravity:
                    name = "중력 암흑성";
                    body = $"이 칸에는 아이템을 넣을 수 없다.\n같은 줄기 아이템의 수치와 능력치 -{AstralKin.Meta.Ascension.DarkStarGravityPenalty * 100f:0}%. 옮겨 가지 않는다.";
                    break;
                case DarkStarKind.Core:
                    name = "블랙홀 핵";
                    body = "핵 칸을 막고 있다. 핵에는 아이템을 넣을 수 없다.";
                    break;
                default:
                    name = "암흑성";
                    body = "블랙홀이 박아 넣은 별. 이 칸에는 아이템을 넣을 수 없다.";
                    break;
            }
            var lines = new System.Collections.Generic.List<string>();
            if (ring != OrbitRing.Core)
            {
                lines.Add($"{RingNames[(int)ring]} 고리, {AxisNames[spoke]} 줄기 칸");
                lines.Add($"{AxisNames[spoke]} 시너지 -1단");
            }
            int level = inventory.Orbit.DarkStarLevel;
            if (kind != DarkStarKind.Gravity && kind != DarkStarKind.Core)
            {
                if (AstralKin.Meta.Ascension.DarkStarDrift(level)) lines.Add("맵이 바뀌면 시계 방향으로 한 칸 옮겨 간다");
                if (AstralKin.Meta.Ascension.DarkStarSpread(level)) lines.Add("맵을 깨면 옆 빈 칸으로 번진다");
            }
            lines.Add("뺄 수 없다. 판이 끝날 때까지 남는다");

            string key = "D" + (int)kind;
            if (tipKey != key)
            {
                tipKey = key;
                tipStrip.color = DarkStarArt_TEMP.Tint;
                tipName.text = name;
                var icon = DarkStarArt_TEMP.Icon(kind);
                tipIcon.enabled = icon != null;
                if (icon != null)
                {
                    // 16px 그림을 2배(32px)로: 정수배라 도트가 번지지 않는다
                    tipIcon.sprite = icon;
                    tipIcon.rectTransform.sizeDelta = new Vector2(32, 32);
                    tipIcon.rectTransform.anchoredPosition = new Vector2(2, 2);
                }
                for (int i = tipChips.childCount - 1; i >= 0; i--) Destroy(tipChips.GetChild(i).gameObject);
                kit.TagChip(tipChips, Vector2.zero, "승천", DarkStarArt_TEMP.Tint);
            }
            return PlaceTipBody(body, string.Join("\n", lines));
        }

        /// <summary>시안 모양 설명의 머리 아래(본문 + 흐린 아래 줄)를 놓고 판 높이를 돌려준다. 아이템·시너지가 같이 쓴다.</summary>
        float PlaceTipBody(string body, string foot)
        {
            const float inner = TipWidth - TipPad * 2;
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

        /// <summary>아이템 설명 (시안 모양). 판 높이를 돌려준다.</summary>
        float LayoutItemTip(ItemData item)
        {
            SetTipHeader(true);
            if (tipShown != item)
            {
                tipShown = item;
                tipKey = null;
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
            return PlaceTipBody(DescribeBody(item), TipFoot(tipOwner, item));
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

        /// <summary>
        /// 마우스 휠로 커서 아래 고리를 돌린다 (12/9 NK). 휠을 아래로 굴리면 시계 방향, 위로 굴리면 반시계 방향으로 한 칸.
        /// 아이템을 끌거나 고리를 끄는 중에는 돌리지 않는다.
        /// </summary>
        void WheelRotate()
        {
            var mouse = Mouse.current;
            if (mouse == null || dragIndex >= 0 || dragRing >= 0) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) < 0.01f || !OrbitLocal(mouse.position.ReadValue(), out var v)) return;
            int ring = RingAtRadius(v.magnitude);
            if (ring < 0) return;
            ClickRotate((OrbitRing)ring, wheel < 0f ? 1 : -1);
        }

        /// <summary>고리 회전 버튼. direction +1은 시계 방향.</summary>
        public void ClickRotate(OrbitRing ring, int direction)
        {
            if (inventory == null) return;
            var free = inventory.Orbit.FreeSpokes(ring); // 돌기 전에 움직일 칸을 기억해 둔다 (잠긴 줄기와 암흑성 칸은 빠진다)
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
            else message = "돌릴 수 있는 칸이 없다 (줄기가 거의 다 잠겨 있다)"; // 암흑성 칸도 움직이지 않는다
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

        // ---- 상점 '빼기' 고르기 (12/9 NK) ----
        // 상점(ShopView)이 이 화면을 '빼기 고르기'로 연다: 내 궤도를 그대로 보면서 뺄 아이템 칸을 누르고, 궤도 오른쪽 아래 '빼기' 버튼을 누른다.
        // 값·횟수·실제로 빼는 일은 상점이 맡고, 이 화면은 고른 칸을 넘겨주기만 한다. 고리 돌리기 같은 다른 조작은 평소와 같다.

        RectTransform pickPanel;
        UI.Text pickInfoText;
        ButtonWidget pickButton;
        System.Func<string> pickInfo;
        string pickButtonText = "빼기";
        System.Func<OrbitRing, int, string> pickRemove;
        System.Action pickClosed;

        /// <summary>상점 빼기 고르기로 열려 있는지.</summary>
        public bool IsPicking => pickRemove != null;

        /// <summary>
        /// 상점 빼기 고르기로 연다. buttonText = 버튼 글 (예: "빼기 25"), info = 버튼 위 안내 (남은 횟수, 재화), remove = 고른 칸을 빼고 알림 글을 돌려준다.
        /// closed = 화면이 닫힐 때 (ESC, I, Tab, 상점이 닫을 때) 한 번 불린다. 내 인벤토리가 없으면 열지 않고 false.
        /// </summary>
        public bool OpenForRemove(string buttonText, System.Func<string> info, System.Func<OrbitRing, int, string> remove, System.Action closed)
        {
            var local = PlayerInventory.Local;
            if (local != inventory) Bind(local);
            if (inventory == null || remove == null) return false;
            if (open) SetOpen(false); // 앞의 고르기가 있으면 먼저 끝낸다
            pickInfo = info;
            pickButtonText = string.IsNullOrEmpty(buttonText) ? "빼기" : buttonText;
            pickRemove = remove;
            pickClosed = closed;
            SetOpen(true);
            message = "뺄 아이템이 있는 궤도 칸을 누르고 '빼기'를 누른다";
            return true;
        }

        void EndPick()
        {
            if (pickRemove == null) return;
            var closed = pickClosed;
            pickInfo = null;
            pickRemove = null;
            pickClosed = null;
            closed?.Invoke();
        }

        /// <summary>'빼기' 버튼: 고른 궤도 칸을 상점에 넘긴다.</summary>
        void ClickPickRemove()
        {
            if (pickRemove == null || inventory == null || !hasOrbitSelection) return;
            if (inventory.Orbit.Get(selectedRing, selectedSpoke) == null) return;
            message = pickRemove(selectedRing, selectedSpoke) ?? "";
            if (inventory.Orbit.Get(selectedRing, selectedSpoke) == null) hasOrbitSelection = false;
            dirty = true;
        }

        /// <summary>궤도 오른쪽 아래 빈 구석 (왼쪽 아래 '고리 돌리기'와 마주 보는 자리): 제목, 고른 아이템·값·남은 횟수, '빼기' 버튼.</summary>
        void BuildPick(RectTransform parent)
        {
            pickPanel = NewRect("ShopRemovePick", parent);
            pickPanel.anchorMin = pickPanel.anchorMax = Vector2.zero;
            pickPanel.pivot = Vector2.zero;
            pickPanel.anchoredPosition = new Vector2(378, 26);
            pickPanel.sizeDelta = new Vector2(88, 70);
            kit.Label(pickPanel, "PickTitle", new Vector2(0, 58), new Vector2(88, 10), "상점 빼기", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Gold);
            pickInfoText = Label(pickPanel, "PickInfo", new Vector2(0, 18), new Vector2(88, 38), TextAnchor.UpperLeft);
            pickInfoText.horizontalOverflow = HorizontalWrapMode.Wrap;
            pickInfoText.supportRichText = true;
            pickButton = Button(pickPanel, "PickRemove", new Vector2(1, 1), new Vector2(86, 13), "빼기", ClickPickRemove, true);
            pickPanel.gameObject.SetActive(false);
        }

        void RefreshPick()
        {
            if (pickPanel == null) return;
            pickPanel.gameObject.SetActive(IsPicking);
            if (!IsPicking) return;
            var picked = hasOrbitSelection ? inventory.Orbit.Get(selectedRing, selectedSpoke) : null;
            bool cellLocked = picked != null && inventory.Orbit.IsCellLocked(selectedRing, selectedSpoke);
            string head = picked == null ? "뺄 칸을 누른다"
                : cellLocked ? $"{picked.displayName}\n<color=#{ColorUtility.ToHtmlStringRGB(LockColor)}>잠긴 줄기라 못 뺀다</color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(Highlight)}>{picked.displayName}</color>";
            string info = pickInfo != null ? pickInfo() : "";
            pickInfoText.text = string.IsNullOrEmpty(info) ? head : head + "\n" + info;
            SetButton(pickButton, picked != null && !cellLocked, pickButtonText);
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
            else if (inventory.Orbit.IsDark(ring, spoke)) message = "암흑성이 막고 있는 칸이다";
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
            if (constellationStats != null)
            {
                bool on = orbit.UsesConstellation;
                constellationStats.gameObject.SetActive(on);
                if (on)
                {
                    string hl = ColorUtility.ToHtmlStringRGB(Highlight);
                    constellationStats.text = $"<color=#{hl}>별자리 이음 {orbit.ConstellationLinks}</color>\n"
                        + $"체력 +{orbit.ConstellationHealthPercent:0.#}%\n"
                        + $"공격력 +{orbit.ConstellationAttackPercent:0.#}%\n"
                        + $"방어 +{orbit.ConstellationDefense:0.#}";
                }
            }
            if (stashHint != null)
                stashHint.text = orbit.UsesEntryGate ? "보관함 아이템은 효과 없음.\n입구 칸(금빛)에 끌어 넣는다." : "보관함 아이템은 효과 없음.\n궤도의 빈 칸에 끌어 넣는다.";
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
                    var darkKind = orbit.DarkAt(ring, s); // 암흑성이 막은 칸 (승천, 12/9 NK)
                    bool isDark = darkKind != DarkStarKind.None;
                    // 자리 효과 (테스트 기획 Q13): 고른 아이템의 효과가 닿는 칸은 밝은 초록, 효과를 받고 있는 칸은 초록 테두리
                    var picked = hasOrbitSelection ? orbit.Get(selectedRing, selectedSpoke) : null;
                    bool reached = picked != null && picked.IsPositionEffect && OrbitInventory.Reaches(picked.special, selectedRing, selectedSpoke, ring, s);
                    bool boosted = item != null && ring != OrbitRing.Core && (orbit.ValueBoostPercent(ring, s) > 0f || orbit.StatBoostPercent(ring, s) > 0f);
                    // 입구 칸 (12/8 NK A안): 끄는 중이 아닐 때도 비어 있는 입구 칸은 금빛 테두리로 보여 준다
                    bool openGate = dragging == null && item == null && !isDark && ring != OrbitRing.Core && orbit.UsesEntryGate && orbit.IsGate(ring, s);
                    SetFrame(w, canPlace ? Highlight : isSelected ? Selected : reached ? ReachColor : isDark ? DarkStarArt_TEMP.Tint : cellLocked ? LockColor : boosted ? BoostColor : openGate ? GateColor : FrameColor);
                    if (w.Art && GoldSlots && !unlocked) w.Frame.color = RingLockedTint; // 잠긴 고리 칸은 어둡게
                    // 입구가 아닌 빈 칸에는 자물쇠: 새 아이템을 바로 넣을 수 없고, 고리를 돌려 입구로 가져와야 한다
                    if (w.Lock != null) w.Lock.enabled = item == null && !isDark && orbit.UsesEntryGate && !orbit.IsGate(ring, s);
                    if (w.Dark != null)
                    {
                        w.Dark.enabled = isDark;
                        if (isDark) w.Dark.sprite = DarkStarArt_TEMP.Icon(darkKind);
                    }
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
                    ringLabels[r].text = RingNames[r];
                    ringLabels[r].color = ringBingo ? Highlight : TextColor;
                    ringMultipliers[r].text = ringBingo ? $"×{orbit.RingMultiplier(ring):0.##}" : "";
                }
            }
            int gate = orbit.GateSpoke; // 입구 줄기 (-1 = 입구 규칙 끔 또는 모두 잠김)
            for (int a = 0; a < OrbitInventory.Spokes; a++)
            {
                bool bingo = orbit.SpokeMultiplier(a) > 1f;
                // 12/9 시안 B: 줄기 끝 꼬리표 = 일반 시너지 아이콘 + 단계 숫자 (꺼져 있으면 흐린 아이콘과 "-"). 이름·효과는 마우스를 올리면
                int spokeTier = orbit.SpokeSynergyTier(a);
                axisTags[a].Set(spokeTier > 0, spokeTier > 0 ? spokeTier.ToString() : "-", bingo, a == gate);
                spokeLines[a].color = bingo ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.8f) : SpokeLine;
                lockToggles[a].Set(orbit.IsSpokeLocked(a), orbit.IsSpokeFull(a));
            }
            RefreshSynergyColumn(orbit);

            // 보관함
            int stashCount = inventory.Stash.Count;
            stashTitle.text = stashCount > stashSlots.Length ? $"{stashCount}개, 앞의 {stashSlots.Length}개만" : $"{stashCount}/{stashSlots.Length}";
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
            stoneText.text = $"진화의 돌\n×{inventory.EvolutionStones}";

            // 설명은 마우스를 올리면 뜨는 금테 상자가 맡는다 (12/8 회의: 아래 설명 칸 없앰)

            // 보관함 아이템 버튼
            bool stashSelected = selectedStash >= 0;
            int gain = stashSelected && inventory.Config != null ? inventory.Config.DismantleValue(inventory.Stash[selectedStash].grade) : 0;
            SetButton(dismantleButton, stashSelected, stashSelected ? $"분해 (+{gain})" : "분해");
            var nm = NetworkManager.Singleton;
            SetButton(dropButton, stashSelected && nm != null && nm.IsListening, "동료에게 주기");
            RefreshPick();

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
            string text = head + $" · {SynergyName(item)} · 줄기 수치 +{item.value:0.#}]";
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
            BuildSynergyColumn(panelRect);
            BuildPick(panelRect);

            // 12/9 시안 B: 알림 글은 궤도 아래 가운데
            messageText = Label(panelRect, "Message", new Vector2(Center.x - 170, 12), new Vector2(340, 12), TextAnchor.MiddleCenter);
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
            AstralKin.GameUI.HudFade.Add(quickBar); // 옵션 'HUD 진하기' (12/9). 인벤토리 화면 자체는 그대로.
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
            // 별자리 잇기 (12/9 NK 시험): 칸과 칸 사이에 화살표 끝과 이어진 선을 그린다 (칸을 다 만든 뒤 칸 위로 올린다)
            arrowSprite = Resources.Load<Sprite>("UI_Orbit_Arrow_TEMP");
            constellationLayer = NewRect("Constellations", parent);
            constellationLayer.anchorMin = constellationLayer.anchorMax = Vector2.zero;
            constellationLayer.pivot = Vector2.zero;
            constellationLayer.anchoredPosition = Vector2.zero;
            constellationLayer.sizeDelta = Vector2.zero;
            for (int r = 0; r < OrbitInventory.Rings; r++)
            {
                arrowStubs[r] = new UI.Image[OrbitInventory.Spokes];
                arrowHeads[r] = new UI.Image[OrbitInventory.Spokes];
                for (int s = 0; s < OrbitInventory.Spokes; s++)
                {
                    arrowStubs[r][s] = Box(constellationLayer, $"Arrow_{r}_{s}", Center, new Vector2(2, 1), Color.white);
                    if (arrowSprite != null)
                    {
                        // 픽셀랩 화살표: 원래 크기(1픽셀 = 게임 1픽셀) 그대로 가리키는 쪽으로 돌린다
                        arrowHeads[r][s] = Box(constellationLayer, $"ArrowHead_{r}_{s}", Center, arrowSprite.rect.size, Color.white);
                        arrowHeads[r][s].sprite = arrowSprite;
                        arrowHeads[r][s].rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    }
                    else
                    {
                        arrowHeads[r][s] = Box(constellationLayer, $"ArrowHead_{r}_{s}", Center, new Vector2(4, 4), Color.white);
                        arrowHeads[r][s].rectTransform.pivot = new Vector2(0.5f, 0.5f);
                        arrowHeads[r][s].rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                    }
                }
            }
            constellationLayer.gameObject.SetActive(false);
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
                    // 암흑성 (승천, 12/9 NK): 16px 임시 그림을 칸 가운데에 원래 크기로 놓는다
                    w.Dark = Box(w.Frame.rectTransform, "DarkStar", Vector2.one * ((SlotSize - 16f) * 0.5f), Vector2.one * 16f, Color.white);
                    w.Dark.enabled = false;
                    var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                    tip.View = this; tip.Kind = 0; tip.Ring = ring; tip.Index = spoke;
                    orbitSlots[r][s] = w;
                }
            }
            if (constellationLayer != null) constellationLayer.SetAsLastSibling(); // 별자리 선은 칸 위 (칸 사이에만 긋는다)
            // 12/9 시안 B: 줄기 끝 = 일반 시너지 꼬리표 (아이콘 + 단계 숫자, 누르면·올리면 설명) + 작은 자물쇠 (줄기 잠금)
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                int spoke = s;
                Vector2 pos = Round(Polar(TagRadius, s));
                axisTags[s] = BuildAxisTag(parent, s, pos);
                bool left = s != 0 && s != OrbitInventory.Spokes / 2 && Polar(1f, s).x < Center.x;
                Vector2 lockPos = left ? pos + new Vector2(-TagSize.x * 0.5f - 12f, -6f) : pos + new Vector2(TagSize.x * 0.5f + 3f, -6f);
                lockToggles[s] = BuildLock(parent, "LockButton" + s, lockPos, () => ClickLock(spoke));
            }
            // 별자리 잇기 기본 스탯 (12/9 NK 시험): 궤도 오른쪽 아래 빈 구석. 별자리 잇기일 때만 보인다
            constellationStats = Label(parent, "ConstellationStats", new Vector2(398, 16), new Vector2(70, 64), TextAnchor.LowerLeft);
            constellationStats.horizontalOverflow = HorizontalWrapMode.Overflow;
            constellationStats.color = MenuKit.LabelText;
            constellationStats.gameObject.SetActive(false);
            // 특수 시너지·일반 시너지는 왼쪽 배지 기둥(BuildSynergyColumn)으로 옮겼다 (12/9 시안 B)
            // 고리별 회전 버튼 (궤도 왼쪽 아래 빈 구석, 12/9 시안 B)
            kit.Label(parent, "RotateTitle", new Vector2(132, 80), new Vector2(80, 10), "고리 돌리기", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Gold);
            for (int r = 0; r < OrbitInventory.Rings; r++)
            {
                var ring = (OrbitRing)r;
                float y = 64 - r * 14;
                rotateButtons[r] = new[]
                {
                    Button(parent, "RotateCCW" + r, new Vector2(133, y), new Vector2(12, 12), "<", () => ClickRotate(ring, -1), true),
                    Button(parent, "RotateCW" + r, new Vector2(179, y), new Vector2(12, 12), ">", () => ClickRotate(ring, 1), true),
                };
                ringLabels[r] = Label(parent, "RotateLabel" + r, new Vector2(146, y), new Vector2(32, 12), TextAnchor.MiddleCenter);
                ringLabels[r].text = RingNames[r];
                ringMultipliers[r] = Label(parent, "RotateBingo" + r, new Vector2(194, y), new Vector2(28, 12), TextAnchor.MiddleLeft);
                ringMultipliers[r].color = Highlight;
            }
        }

        /// <summary>오른쪽 기둥 (12/9 시안 B): 보관함 6×6, 소모품 4칸, 진화의 돌, 분해·동료에게 주기, 안내.</summary>
        void BuildStash(RectTransform parent)
        {
            const float x0 = 470f;
            kit.Label(parent, "StashTitleName", new Vector2(x0, 322), new Vector2(44, 12), "보관함", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            stashTitle = Label(parent, "StashTitle", new Vector2(x0 + 46, 322), new Vector2(108, 12), TextAnchor.MiddleLeft);
            stashTitle.color = MenuKit.DimText;
            for (int i = 0; i < stashSlots.Length; i++)
            {
                int index = i;
                int col = i % StashColumns, row = i / StashColumns;
                var pos = new Vector2(x0 + col * StashPitch, 294 - row * StashPitch);
                var w = Slot(parent, "Stash" + i, pos, StashCell, () => ClickStashSlot(index), true);
                var source = w.Frame.gameObject.AddComponent<StashDragSource>();
                source.View = this;
                source.Index = index;
                var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 1; tip.Index = index;
                stashSlots[i] = w;
            }

            kit.Label(parent, "ConsumableTitle", new Vector2(x0, 146), new Vector2(154, 10), "소모품 (키 1~4)", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Gold);
            for (int i = 0; i < consumableSlots.Length; i++)
            {
                int slot = i;
                var w = ConsumableWidget(parent, "Consumable" + i, new Vector2(x0 + i * (StashCell + 3), 119), StashCell, i, () => ClickConsumableSlot(slot));
                var target = w.Frame.gameObject.AddComponent<ConsumableDropTarget>();
                target.View = this;
                target.Slot = slot;
                var tip = w.Frame.gameObject.AddComponent<HoverTip>();
                tip.View = this; tip.Kind = 2; tip.Index = slot;
                consumableSlots[i] = w;
            }
            stoneText = Label(parent, "Stones", new Vector2(x0 + 110, 119), new Vector2(44, StashCell), TextAnchor.MiddleLeft);
            stoneText.color = MenuKit.Cyan;

            dismantleButton = Button(parent, "Dismantle", new Vector2(x0 + 1, 96), new Vector2(70, 13), "분해", ClickDismantle, true);
            dropButton = Button(parent, "Drop", new Vector2(x0 + 76, 96), new Vector2(77, 13), "동료에게 주기", ClickDrop, true);

            var hint = Label(parent, "StashHint", new Vector2(x0, 54), new Vector2(154, 30), TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.color = MenuKit.DimText;
            hint.text = "보관함 아이템은 효과 없음.\n입구 칸(금빛)에 끌어 넣는다.";
            stashHint = hint;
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

        // ---- 별자리 잇기 (12/9 NK 시험) ----

        /// <summary>별자리 잇기 화살표와 선을 칸 위치(돌아가는 중 포함)에 맞춰 매 프레임 다시 놓는다.</summary>
        void UpdateConstellations()
        {
            if (constellationLayer == null || inventory == null) return;
            var orbit = inventory.Orbit;
            bool on = orbit.UsesConstellation;
            if (constellationLayer.gameObject.activeSelf != on) constellationLayer.gameObject.SetActive(on);
            if (!on) return;

            // 이어진 선: 일반 = 금빛, 핵까지 = 하늘빛, 쌍성 = 분홍
            int used = 0;
            foreach (var c in orbit.Constellations)
            {
                Color color = c.Pair ? PairLineColor : c.ReachesCore ? CoreLineColor : ChainLineColor;
                for (int i = 0; i + 1 < c.Cells.Count; i++)
                {
                    // 칸 그림을 가리지 않게 칸 가장자리 사이만 긋는다
                    Vector2 a = CellCenter(c.Cells[i]), b = CellCenter(c.Cells[i + 1]);
                    Vector2 d = (b - a).normalized * (SlotSize * 0.5f + 1f);
                    SetLine(ChainLine(used++), a + d, b - d, 3f, color);
                }
            }
            for (int i = used; i < chainLines.Count; i++) chainLines[i].enabled = false;

            // 아이템마다 화살표 끝 (태그 색, 일반 아이템은 흰빛). 방향은 넣을 때 무작위로 정해진 것 (12/10 NK). 칸 가장자리 밖으로 조금 나온다
            for (int r = 0; r < OrbitInventory.Rings; r++)
                for (int s = 0; s < OrbitInventory.Spokes; s++)
                {
                    var stub = arrowStubs[r][s];
                    var head = arrowHeads[r][s];
                    var item = orbit.Get((OrbitRing)r, s);
                    // 이어진 화살표는 선이 대신 보여 준다
                    bool linked = orbit.ArrowTarget(r, s, out var target) && orbit.ConstellationPercent((OrbitRing)r, s) > 0f && IsLinkedInLine(orbit, new Vector2Int(r, s), target);
                    if (item == null || !item.WorksFor(orbit.Character) || linked || !orbit.ArrowDirectionAt(r, s, out int dr, out int ds))
                    {
                        stub.enabled = head.enabled = false;
                        continue;
                    }
                    Vector2 from = CellCenter(new Vector2Int(r, s));
                    int nr = r + dr;
                    Vector2 to = nr < 0 ? Polar(RingSlotRadius[0] + (RingSlotRadius[0] - RingSlotRadius[1]), s + ds + slotSpin[r][s])
                        : nr >= OrbitInventory.Rings ? Center
                        : CellCenter(new Vector2Int(nr, ((s + ds) % OrbitInventory.Spokes + OrbitInventory.Spokes) % OrbitInventory.Spokes));
                    Vector2 dir = (to - from).normalized;
                    Color color = MenuKit.TagColor(item);
                    head.color = color;
                    head.enabled = true;
                    if (arrowSprite != null)
                    {
                        // 칸 가장자리 바로 밖에 화살표 그림 하나 (가리키는 칸 쪽으로 돌린다)
                        stub.enabled = false;
                        var rt = head.rectTransform;
                        rt.anchoredPosition = Round(from + dir * (SlotSize * 0.5f + 5f));
                        rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                    }
                    else
                    {
                        Vector2 tip = from + dir * (SlotSize * 0.5f + 6f);
                        SetLine(stub, from + dir * (SlotSize * 0.5f + 1f), tip, 2f, color);
                        head.rectTransform.anchoredPosition = tip;
                    }
                }
        }

        /// <summary>a → b가 이어진 별자리 선의 한 마디인지.</summary>
        static bool IsLinkedInLine(OrbitInventory orbit, Vector2Int a, Vector2Int b)
        {
            foreach (var c in orbit.Constellations)
                for (int i = 0; i + 1 < c.Cells.Count; i++)
                    if (c.Cells[i] == a && c.Cells[i + 1] == b) return true;
            return false;
        }

        /// <summary>칸 가운데 위치 (돌아가는 중이면 그 위치). (Rings, 0)은 핵.</summary>
        Vector2 CellCenter(Vector2Int cell)
        {
            if (cell.x >= OrbitInventory.Rings || orbitSlots[cell.x] == null) return Center;
            return orbitSlots[cell.x][cell.y].Frame.rectTransform.anchoredPosition + Vector2.one * (SlotSize * 0.5f);
        }

        UI.Image ChainLine(int index)
        {
            while (chainLines.Count <= index)
            {
                var line = Box(constellationLayer, "Line" + chainLines.Count, Center, new Vector2(3, 1), ChainLineColor);
                line.transform.SetSiblingIndex(0); // 화살표보다 밑에
                chainLines.Add(line);
            }
            return chainLines[index];
        }

        /// <summary>a에서 b까지 굵기 thick인 선을 놓는다.</summary>
        static void SetLine(UI.Image img, Vector2 a, Vector2 b, float thick, Color color)
        {
            Vector2 d = b - a;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(thick, d.magnitude);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            img.color = color;
            img.enabled = true;
        }

        /// <summary>툴팁용: 그 칸 아이템의 화살표가 가리키는 곳 (넣을 때 무작위로 정해진 방향).</summary>
        static string ArrowHint(OrbitInventory orbit, OrbitRing ringOfCell, int spoke)
        {
            if (!orbit.ArrowDirectionAt((int)ringOfCell, spoke, out int dr, out int ds)) return "화살표 없음 (다른 아이템의 화살표는 받는다)";
            if (ringOfCell == OrbitRing.Outer && dr < 0) return "화살표: 바깥을 가리켜 이어지지 않는다 (넣을 때 무작위로 정해졌다)";
            string ring = dr < 0 ? "바깥" : "안쪽";
            string turn = ds == 0 ? "같은 줄기" : ds > 0 ? "시계 방향 옆 줄기" : "반시계 방향 옆 줄기";
            return $"화살표: {ring} 고리의 {turn} 칸을 가리킨다";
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

        // ---- 12/9 SH 시안 B '배지 기둥': 왼쪽 시너지 배지, 줄기 끝 꼬리표, 줄기 자물쇠 ----

        /// <summary>줄기 끝 꼬리표가 놓이는 반지름 (궤도판 바깥).</summary>
        const float TagRadius = 140f;
        static readonly Vector2 TagSize = new Vector2(30, 16);
        const float ColumnX = 20f, ColumnW = 98f;
        /// <summary>일반 시너지 줄이 시작하는 높이와 줄 간격.</summary>
        const float RowsTop = 262f, RowStep = 26f;
        static readonly Color RowHover = new Color(0.29f, 0.17f, 0.48f, 0.67f);
        static readonly Color PipOff = Hex(0x2A2760);
        static readonly Color BadgeRimOff = Hex(0x3A3971);
        static readonly Color IconOff = new Color(0.45f, 0.45f, 0.6f, 1f);

        /// <summary>줄기 끝 꼬리표: 일반 시너지 아이콘 + 단계 숫자. 입구 줄기는 위에 "입구".</summary>
        sealed class AxisTag
        {
            public UI.Image Rim;
            public UI.Image Icon;
            public UI.Text Num;
            public UI.Text Gate;

            public void Set(bool on, string num, bool bingo, bool gate)
            {
                Rim.color = bingo ? MenuKit.Yellow : on ? Highlight : BadgeRimOff;
                Icon.color = on ? Color.white : IconOff;
                Num.text = num;
                Num.color = on || bingo ? MenuKit.Yellow : MenuKit.LineMid;
                Gate.enabled = gate;
            }
        }

        /// <summary>줄기 잠금 자물쇠 (코드로 찍은 9×11 그림). 잠기면 금색.</summary>
        sealed class LockToggle
        {
            public UI.Image[] Parts;

            /// <summary>locked: 잠김(금빛). canLock: 다 찬 줄기라 잠글 수 있다 (아니면 흐리게).</summary>
            public void Set(bool locked, bool canLock)
            {
                var c = locked ? Highlight : canLock ? MenuKit.LineMid : new Color(MenuKit.LineMid.r, MenuKit.LineMid.g, MenuKit.LineMid.b, 0.3f);
                for (int i = 0; i < Parts.Length; i++) Parts[i].color = c;
            }
        }

        /// <summary>왼쪽 맨 위 켜진 특수 시너지 큰 배지.</summary>
        sealed class SpecialBadge
        {
            public UI.Image Badge, Icon;
            public UI.Text Name, Tier, Sub, Max;
            public UI.Image[] Pips;
            public HoverTip Tip;
        }

        /// <summary>왼쪽 켜진 일반 시너지 한 줄 (배지 + 이름 + 단계 숫자 + 단계 칸). Back을 옮기면 줄 전체가 옮겨진다.</summary>
        sealed class BadgeRow
        {
            public UI.Image Back, Badge, Icon;
            public UI.Text Name, Tier;
            public UI.Image[] Pips;
            public HoverTip Tip;
        }

        /// <summary>왼쪽 아래 "꺼짐" 작은 배지.</summary>
        sealed class OffBadge
        {
            public UI.Image Badge, Icon;
            public HoverTip Tip;
        }

        static Vector2 Round(Vector2 v) => new Vector2(Mathf.Round(v.x), Mathf.Round(v.y));

        AxisTag BuildAxisTag(RectTransform parent, int spoke, Vector2 center)
        {
            var t = new AxisTag();
            var ink = Box(parent, "AxisTag" + spoke, center - TagSize * 0.5f, TagSize, MenuKit.Ink);
            ink.raycastTarget = true;
            var button = ink.gameObject.AddComponent<UI.Button>();
            button.transition = UI.Selectable.Transition.None;
            button.onClick.AddListener(() => ClickAxis(spoke));
            var tip = ink.gameObject.AddComponent<HoverTip>();
            tip.View = this; tip.Kind = 3; tip.Index = spoke;
            t.Rim = Box(ink.rectTransform, "Rim", Vector2.one, TagSize - Vector2.one * 2, BadgeRimOff);
            Box(t.Rim.rectTransform, "Inner", Vector2.one, TagSize - Vector2.one * 4, MenuKit.Back);
            t.Icon = Box(ink.rectTransform, "Icon", new Vector2(3, 2), new Vector2(12, 12), Color.white);
            t.Icon.sprite = gold != null ? gold.SpokeIcon(spoke) : null;
            t.Icon.enabled = t.Icon.sprite != null;
            t.Num = Label(ink.rectTransform, "Num", new Vector2(16, 2), new Vector2(12, 12), TextAnchor.MiddleCenter);
            t.Gate = Label(parent, "AxisGate" + spoke, center + new Vector2(-15, 9), new Vector2(30, 10), TextAnchor.MiddleCenter);
            t.Gate.text = "입구";
            t.Gate.color = GateColor;
            t.Gate.gameObject.AddComponent<UI.Outline>().effectColor = FrameColor;
            t.Gate.enabled = false;
            return t;
        }

        LockToggle BuildLock(RectTransform parent, string name, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var hit = Box(parent, name, pos, new Vector2(11, 13), Color.clear);
            hit.raycastTarget = true;
            var button = hit.gameObject.AddComponent<UI.Button>();
            button.transition = UI.Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            var rt = hit.rectTransform;
            Box(rt, "BodyBack", new Vector2(1, 1), new Vector2(9, 7), MenuKit.Ink);
            var l = new LockToggle
            {
                Parts = new[]
                {
                    Box(rt, "ShackleL", new Vector2(3, 8), new Vector2(1, 3), Color.white),
                    Box(rt, "ShackleR", new Vector2(7, 8), new Vector2(1, 3), Color.white),
                    Box(rt, "ShackleTop", new Vector2(4, 11), new Vector2(3, 1), Color.white),
                    Box(rt, "Body", new Vector2(2, 2), new Vector2(7, 5), Color.white),
                },
            };
            Box(rt, "Keyhole", new Vector2(5, 3), new Vector2(1, 2), MenuKit.Ink);
            l.Set(false, false);
            return l;
        }

        /// <summary>단계 칸 하나 (잉크 테두리 + 안쪽 색). 안쪽 그림을 돌려준다.</summary>
        UI.Image Pip(RectTransform parent, string name, Vector2 pos, float width)
        {
            var back = Box(parent, name, pos, new Vector2(width, 5), MenuKit.Ink);
            return Box(back.rectTransform, "Fill", Vector2.one, new Vector2(width - 2, 3), PipOff);
        }

        void BuildSynergyColumn(RectTransform parent)
        {
            kit.Label(parent, "SynergyTitle", new Vector2(ColumnX, 322), new Vector2(ColumnW, 12), "시너지", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);

            // 켜진 특수 시너지 (하나만 켜진다): 큰 배지, 이름, 단계, 2~9단 칸
            var sb = new SpecialBadge();
            sb.Badge = Box(parent, "SpecialBadge", new Vector2(22, 285), new Vector2(29, 29), Color.white);
            sb.Badge.sprite = Diamond(13, BadgeRimOff);
            sb.Badge.raycastTarget = true;
            sb.Tip = sb.Badge.gameObject.AddComponent<HoverTip>();
            sb.Tip.View = this; sb.Tip.Kind = 4; sb.Tip.Index = -1;
            sb.Icon = Box(sb.Badge.rectTransform, "Icon", new Vector2(9, 9), new Vector2(12, 12), Color.white);
            sb.Icon.enabled = false;
            sb.Name = kit.Label(parent, "SpecialName", new Vector2(56, 296), new Vector2(40, 12), "", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            sb.Tier = kit.Label(parent, "SpecialTier", new Vector2(78, 296), new Vector2(40, 12), "", TextAnchor.MiddleRight, MenuKit.FontSize, MenuKit.Yellow, true);
            sb.Sub = kit.Label(parent, "SpecialSub", new Vector2(56, 283), new Vector2(40, 10), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            sb.Max = kit.Label(parent, "SpecialMax", new Vector2(78, 283), new Vector2(40, 10), "", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);
            sb.Pips = new UI.Image[OrbitInventory.MaxSynergyTier - 1]; // 2~9단 = 8칸
            for (int i = 0; i < sb.Pips.Length; i++) sb.Pips[i] = Pip(parent, "SpecialPip" + i, new Vector2(22 + i * 11, 274), 10);
            specialBadge = sb;
            kit.DotLine(parent, "SynergyLine", new Vector2(ColumnX, 266), ColumnW);

            // 켜진 일반 시너지 줄 (최대 6줄, 순서는 Refresh가 정한다)
            for (int i = 0; i < generalRows.Length; i++)
            {
                var row = new BadgeRow();
                row.Back = Box(parent, "GeneralRow" + i, Vector2.zero, new Vector2(ColumnW + 4, RowStep - 2), Color.clear);
                row.Back.raycastTarget = true;
                row.Tip = row.Back.gameObject.AddComponent<HoverTip>();
                row.Tip.View = this; row.Tip.Kind = 3; row.Tip.Index = -1;
                var rt = row.Back.rectTransform;
                row.Badge = Box(rt, "Badge", new Vector2(2, 1), new Vector2(23, 23), Color.white);
                row.Badge.sprite = Diamond(10, Highlight);
                row.Icon = Box(row.Badge.rectTransform, "Icon", new Vector2(6, 5), new Vector2(12, 12), Color.white);
                row.Name = kit.Label(rt, "Name", new Vector2(28, 12), new Vector2(44, 10), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.LabelText);
                row.Tier = kit.Label(rt, "Tier", new Vector2(72, 11), new Vector2(28, 12), "", TextAnchor.MiddleRight, MenuKit.FontSize, MenuKit.Yellow, true);
                row.Pips = new UI.Image[SpokeSynergies.MaxTier - 1]; // 2~5단 = 4칸
                for (int k = 0; k < row.Pips.Length; k++) row.Pips[k] = Pip(rt, "Pip" + k, new Vector2(28 + k * 7, 3), 6);
                row.Back.gameObject.SetActive(false);
                generalRows[i] = row;
            }

            // 꺼진 시너지 작은 배지 (꺼진 일반 시너지 + 다른 특수 때문에 잠긴 특수 시너지)
            offTitle = kit.Label(parent, "OffTitle", Vector2.zero, new Vector2(60, 10), "꺼짐", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            for (int i = 0; i < offBadges.Length; i++)
            {
                var b = new OffBadge();
                b.Badge = Box(parent, "OffBadge" + i, Vector2.zero, new Vector2(23, 23), Color.white);
                b.Badge.sprite = Diamond(10, BadgeRimOff);
                b.Badge.raycastTarget = true;
                b.Tip = b.Badge.gameObject.AddComponent<HoverTip>();
                b.Tip.View = this; b.Tip.Kind = 3; b.Tip.Index = -1;
                b.Icon = Box(b.Badge.rectTransform, "Icon", new Vector2(6, 5), new Vector2(12, 12), IconOff);
                b.Badge.gameObject.SetActive(false);
                offBadges[i] = b;
            }
        }

        /// <summary>왼쪽 배지 기둥을 지금 궤도에 맞춘다 (Refresh에서 부른다).</summary>
        void RefreshSynergyColumn(OrbitInventory orbit)
        {
            // 특수 시너지
            int active = orbit.ActiveSynergy;
            var sb = specialBadge;
            if (active >= 0)
            {
                int tier = orbit.SynergyTier(active);
                Color c = MenuKit.TagColors[active + 1];
                sb.Badge.sprite = Diamond(13, c);
                sb.Icon.sprite = gold != null ? gold.SynergyIcon(active) : null;
                sb.Icon.enabled = sb.Icon.sprite != null;
                sb.Name.text = SynergyEffects.Names[active];
                sb.Name.color = c;
                sb.Tier.text = tier.ToString();
                sb.Sub.text = "특수";
                sb.Max.text = "/" + OrbitInventory.MaxSynergyTier;
                for (int i = 0; i < sb.Pips.Length; i++) sb.Pips[i].color = i < tier - 1 ? c : PipOff;
                sb.Tip.Index = active;
            }
            else
            {
                sb.Badge.sprite = Diamond(13, BadgeRimOff);
                sb.Icon.enabled = false;
                sb.Name.text = "특수 없음";
                sb.Name.color = MenuKit.DimText;
                sb.Tier.text = "";
                sb.Sub.text = $"한 줄에 {OrbitInventory.MinSynergyTier}개부터";
                sb.Max.text = "";
                for (int i = 0; i < sb.Pips.Length; i++) sb.Pips[i].color = PipOff;
                sb.Tip.Index = -1;
            }

            // 켜진 일반 시너지: 단계 높은 순 (같으면 줄기 순서)
            var on = new List<int>();
            for (int a = 0; a < OrbitInventory.Spokes; a++)
                if (orbit.SpokeSynergyTier(a) > 0) on.Add(a);
            on.Sort((x, y) =>
            {
                int byTier = orbit.SpokeSynergyTier(y).CompareTo(orbit.SpokeSynergyTier(x));
                return byTier != 0 ? byTier : x.CompareTo(y);
            });
            for (int i = 0; i < generalRows.Length; i++)
            {
                var row = generalRows[i];
                bool show = i < on.Count;
                row.Back.gameObject.SetActive(show);
                if (!show) { row.Tip.Index = -1; continue; }
                int a = on[i];
                int t = orbit.SpokeSynergyTier(a);
                row.Back.rectTransform.anchoredPosition = new Vector2(ColumnX - 2, RowsTop - RowStep * (i + 1) + 2);
                row.Icon.sprite = gold != null ? gold.SpokeIcon(a) : null;
                row.Icon.enabled = row.Icon.sprite != null;
                row.Name.text = SpokeSynergies.Names[a];
                row.Tier.text = t.ToString();
                for (int k = 0; k < row.Pips.Length; k++) row.Pips[k].color = k < t - 1 ? Highlight : PipOff;
                row.Tip.Index = a;
            }

            // 꺼짐: 꺼진 일반 시너지, 잠긴 특수 시너지 (모인 개수로는 2단 이상)
            float titleY = RowsTop - RowStep * on.Count - 14f;
            int n = 0;
            for (int a = 0; a < OrbitInventory.Spokes; a++)
                if (orbit.SpokeSynergyTier(a) == 0) PlaceOffBadge(n++, 3, a, gold != null ? gold.SpokeIcon(a) : null, titleY);
            for (int s = 0; s < OrbitInventory.SynergyCount; s++)
                if (s != active && orbit.IsSynergyLocked(s) && orbit.RawSynergyTier(s) > 0) PlaceOffBadge(n++, 4, s, gold != null ? gold.SynergyIcon(s) : null, titleY);
            for (int i = n; i < offBadges.Length; i++)
            {
                offBadges[i].Badge.gameObject.SetActive(false);
                offBadges[i].Tip.Index = -1;
            }
            offTitle.gameObject.SetActive(n > 0);
            offTitle.rectTransform.anchoredPosition = new Vector2(ColumnX, titleY);
        }

        void PlaceOffBadge(int i, int kind, int index, Sprite icon, float titleY)
        {
            if (i >= offBadges.Length) return;
            var b = offBadges[i];
            b.Badge.gameObject.SetActive(true);
            b.Badge.rectTransform.anchoredPosition = new Vector2(ColumnX + (i % 4) * 24, titleY - 27 - (i / 4) * 25);
            b.Icon.sprite = icon;
            b.Icon.enabled = icon != null;
            b.Tip.Kind = kind;
            b.Tip.Index = index;
        }

        readonly Dictionary<string, Sprite> diamonds = new Dictionary<string, Sprite>();

        /// <summary>
        /// 배지 마름모 그림 (코드로 찍는다, 1픽셀 = 게임 1픽셀): 바깥 잉크 1줄, 테 2줄(rim 색), 안쪽 남색. 크기 2n+3.
        /// 같은 크기·색은 한 번만 만든다.
        /// </summary>
        Sprite Diamond(int n, Color rim)
        {
            string key = n + "_" + ColorUtility.ToHtmlStringRGB(rim);
            if (diamonds.TryGetValue(key, out var cached)) return cached;
            int size = n * 2 + 3, c = n + 1;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int d = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    tex.SetPixel(x, y, d > n + 1 ? Color.clear : d == n + 1 ? MenuKit.Ink : d >= n - 1 ? rim : MenuKit.Back);
                }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "InventoryBadge_" + key;
            diamonds[key] = sp;
            return sp;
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
