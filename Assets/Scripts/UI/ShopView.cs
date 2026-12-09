using System;
using System.Collections.Generic;
using AstralKin.Inventory;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 상점 화면. 상점 주인(ShopStation)에게 다가가면 열린다. 탭 3개: 사기(아이템·리롤·슬롯머신·회복), 빼기(궤도 아이템), 팔기(보관함 아이템).
    /// 슬롯머신(테스트 기획 Q24의 뽑기): 재화를 내면 칸 3개가 돌다가 나온 등급에서 멈추고 그 등급의 아이템을 받는다. TEMP 연출.
    /// 규칙과 값은 ShopStation·ShopConfig에 있고, 이 화면은 보여 주고 누르기만 한다. 열려 있는 동안은 움직이지 않는다.
    /// HUD와 같은 방식: 코드로 uGUI를 만들고 640×360 기준 픽셀로 놓는다.
    /// 12/8 SH: 메뉴와 같은 '금빛 장식' 창·탭·버튼·칸으로 바꿨다 (MenuKit). 사기 = 카드 4장, 빼기·팔기 = 한 줄에 아이템 하나.
    /// 12/9 NK: 빼기는 목록 대신 내 궤도 인벤토리 화면(OrbitInventoryView)을 상점 위에 열어, 뺄 칸을 궤도에서 직접 고르게 했다.
    /// 인벤토리 화면이 없을 때만 예전 목록을 쓴다.
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int PanelX = 60, PanelY = 18, PanelW = 520, PanelH = 316;
        /// <summary>빼기·팔기 탭에서 한 쪽에 보이는 줄 수.</summary>
        const int RowsPerPage = 5;
        const int RowStep = 36;

        enum Tab { Buy, Remove, Sell }

        /// <summary>자동 시험용: 열리면 살 수 있는 가장 싼 아이템을 하나 사고 닫는다 (테스트 봇).</summary>
        public static bool AutoBot;
        /// <summary>TEMP(밸런스 시험): 있으면 AutoBot이 기본 행동(가장 싼 것 하나 사기) 대신 이것을 부른다. true면 그대로 닫는다.</summary>
        public static System.Func<ShopStation, PlayerInventory, bool> AutoBotOverride;

        [SerializeField] PixelPerfectCamera pixelCamera;

        static readonly string[] GradeNames = MenuKit.GradeNames;
        static readonly string[] RingNames = { "바깥", "둘째", "셋째", "안쪽", "핵" };
        static readonly string[] AxisNames = SpokeSynergies.Names; // 12/8 NK: 줄기는 스탯 이름 대신 일반 시너지 이름으로 부른다

        const int CanvasOrder = 140;

        CanvasScaler scaler;
        Canvas canvas;
        RectTransform canvasRect;
        MenuKit kit;
        GameObject root;
        RectTransform content;
        Text messageText;
        MenuKit.Chip currencyChip;
        readonly Button[] tabButtons = new Button[3];

        ShopStation station;
        PlayerInventory inventory;
        Tab tab = Tab.Buy;
        int page;
        bool dirty;
        string message = "";
        bool messageWarn;
        float openedAt;
        bool autoDone;
        /// <summary>빼기 고르기로 궤도 인벤토리 화면을 열어 둔 동안 true.</summary>
        bool picking;
        /// <summary>고르기 화면이 닫힌 프레임. 그 ESC로 상점까지 닫히지 않게 한다.</summary>
        int pickClosedFrame = -1;

        // ---- 슬롯머신 (뽑기 결과를 보여 주는 칸 3개. TEMP 연출) ----
        const int ReelW = 30;
        const int SlotW = 3 * ReelW + 2 * 2;
        /// <summary>TEMP: 누른 뒤 각 칸이 멈추는 시각 (초). 기획에 값 없음.</summary>
        static readonly float[] ReelStopDelay = { 0.45f, 0.7f, 0.95f };
        /// <summary>TEMP: 도는 칸의 등급이 1초에 바뀌는 횟수.</summary>
        const float ReelFlipsPerSecond = 16f;
        RectTransform slotRoot;
        readonly Image[] reelFills = new Image[3];
        readonly Image[] reelFrames = new Image[3];
        readonly Text[] reelTexts = new Text[3];
        readonly float[] reelStopAt = new float[3];
        /// <summary>마지막으로 나온 아이템 (이미 받았다). 칸이 다 멈추면 이 아이템의 등급이 보인다.</summary>
        ItemData slotItem;
        bool slotSpinning;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            kit = new MenuKit();
            Build();
            root.SetActive(false);
        }

        void OnEnable() => ShopStation.OpenView = Open;

        void OnDisable()
        {
            if (ShopStation.OpenView == (Action<ShopStation>)Open) ShopStation.OpenView = null;
            Close();
        }

        public void Open(ShopStation s)
        {
            if (s == null) return;
            if (station != null) station.Changed -= MarkDirty;
            station = s;
            station.Changed += MarkDirty;
            inventory = PlayerInventory.Local;
            if (inventory != null) { inventory.Changed -= MarkDirty; inventory.Changed += MarkDirty; }
            RunCurrency.Changed -= MarkDirty;
            RunCurrency.Changed += MarkDirty;
            var motor = PlayerMotor.Local;
            if (motor != null) motor.InputEnabled = false;
            tab = Tab.Buy;
            page = 0;
            message = "";
            openedAt = Time.unscaledTime;
            autoDone = false;
            ResetSlot();
            EnsureEventSystem();
            FitToParentCanvas();
            root.SetActive(true);
            Redraw();
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (picking && OrbitInventoryView.Instance != null) OrbitInventoryView.Instance.SetOpen(false);
            root.SetActive(false);
            if (station != null) { station.Changed -= MarkDirty; station.Closed(); }
            if (inventory != null) inventory.Changed -= MarkDirty;
            RunCurrency.Changed -= MarkDirty;
            var motor = PlayerMotor.Local;
            if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
            station = null;
        }

        void MarkDirty() => dirty = true;

        void Update()
        {
            if (!IsOpen) return;
            if (station == null || PlayerMotor.Local == null) { Close(); return; }
            if (AutoBot && !autoDone && Time.unscaledTime - openedAt > 0.8f) { AutoShop(); return; }
            var kb = Keyboard.current;
            if (kb != null)
            {
                // 빼기 고르기 화면이 떠 있으면 ESC는 그 화면만 닫는다
                if (kb.escapeKey.wasPressedThisFrame && !picking && pickClosedFrame != Time.frameCount) { Close(); return; }
                if (tab == Tab.Buy)
                {
                    if (kb.digit1Key.wasPressedThisFrame) TryBuy(0);
                    else if (kb.digit2Key.wasPressedThisFrame) TryBuy(1);
                    else if (kb.digit3Key.wasPressedThisFrame) TryBuy(2);
                    else if (kb.digit4Key.wasPressedThisFrame) TryBuy(3);
                }
            }
            TickSlot();
            if (dirty) Redraw();
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;
            FitToParentCanvas();
        }

        /// <summary>
        /// 이 캔버스가 HUD 캔버스 아래(같은 오브젝트에 Hud가 있을 때)에 들어가 있으면 부모를 꽉 채우게 맞춘다.
        /// 씬에서 이 컴포넌트가 Hud보다 먼저 만들어지면, 처음에는 혼자 화면 전체를 쓰는 캔버스로 생겼다가 Hud가 캔버스를 붙이는 순간
        /// 그때의 크기·위치를 그대로 든 채 HUD 아래로 들어간다. 그러면 위치가 배율만큼 한 번 더 밀려서 화면 오른쪽 위로 치우친다.
        /// </summary>
        void FitToParentCanvas()
        {
            if (canvas == null || canvas.isRootCanvas) return;
            if (!canvas.overrideSorting)
            {
                // HUD 캔버스 아래에 들어가면 HUD의 정렬 값(100)을 따라가므로, 원래 정렬 값을 따로 쓰게 한다
                canvas.overrideSorting = true;
                canvas.sortingOrder = CanvasOrder;
            }
            if (canvasRect.anchorMin == Vector2.zero && canvasRect.anchorMax == Vector2.one && canvasRect.offsetMin == Vector2.zero && canvasRect.offsetMax == Vector2.zero) return;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.pivot = new Vector2(0.5f, 0.5f);
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;
        }

        void AutoShop()
        {
            autoDone = true;
            if (AutoBotOverride != null && AutoBotOverride(station, inventory)) { Close(); return; }
            int best = -1, bestPrice = int.MaxValue;
            for (int i = 0; i < station.Stock.Count; i++)
            {
                var it = station.Stock[i];
                if (it == null) continue;
                int p = station.Config.PriceOf(it);
                if (p <= RunCurrency.Amount && p < bestPrice) { best = i; bestPrice = p; }
            }
            if (best >= 0) TryBuy(best);
            else Debug.Log($"[Shop] (봇) 살 수 있는 아이템 없음, 재화 {RunCurrency.Amount}");
            if (inventory != null)
            {
                // 진화의 돌은 히든 진화에 쓰니 팔지 않는다
                for (int i = 0; i < inventory.Stash.Count; i++)
                {
                    var it = inventory.Stash[i];
                    if (it == null || it.kind == ItemKind.EvolutionStone) continue;
                    TrySell(i);
                    break;
                }
            }
            if (RunCurrency.Amount >= station.GachaCost) TryGacha();
            if (RunCurrency.Amount >= station.RerollCost) TryReroll();
            Redraw(); // 그리기도 한 번 거친다 (화면 코드 확인용)
            SetTab(Tab.Remove); Redraw();
            SetTab(Tab.Sell); Redraw();
            Close();
        }

        // ---- 누르기 ----

        void TryBuy(int i)
        {
            var it = i < station.Stock.Count ? station.Stock[i] : null;
            if (it == null) return;
            if (station.Buy(i)) Say($"{it.displayName}을(를) 샀어요. 넣을 칸은 Tab에서 고르세요.", false);
            else Say("재화가 부족해요.", true);
        }

        void TryGacha()
        {
            if (slotSpinning) return; // 칸이 도는 중에는 다시 돌릴 수 없다
            var it = station.Gacha();
            if (it != null) StartSlot(it);
            else Say("재화가 부족해요.", true);
        }

        // ---- 슬롯머신 (테스트 기획 Q24): 뽑기 결과를 칸 3개가 돌다 멈추는 것으로 보여 준다 ----
        // 아이템은 누른 순간 이미 받았고(ShopStation.Gacha), 여기는 보여 주기만 한다. 도는 중에 화면을 닫아도 아이템은 그대로다.

        void ResetSlot()
        {
            slotSpinning = false;
            slotItem = null;
            ShowReels();
        }

        void StartSlot(ItemData item)
        {
            slotItem = item;
            slotSpinning = true;
            for (int i = 0; i < 3; i++) reelStopAt[i] = Time.unscaledTime + ReelStopDelay[i];
            Say("슬롯머신이 돌아가요…", false);
            AstralKin.Sound.Sfx.Play("slot_spin");
        }

        void TickSlot()
        {
            if (!slotSpinning) return;
            if (Time.unscaledTime >= reelStopAt[2])
            {
                slotSpinning = false;
                AstralKin.Sound.Sfx.Play("slot_stop");
                Say($"{GradeNames[Mathf.Clamp((int)slotItem.grade, 0, 3)]} 등급 {slotItem.displayName}이(가) 나왔어요!", false);
            }
            ShowReels();
        }

        /// <summary>칸 3개를 지금 상태대로 그린다: 도는 칸은 등급이 빠르게 바뀌고, 멈춘 칸은 나온 등급을 보여 준다. 아직 안 돌렸으면 물음표.</summary>
        void ShowReels()
        {
            if (slotRoot == null) return;
            int result = slotItem != null ? Mathf.Clamp((int)slotItem.grade, 0, 3) : -1;
            for (int i = 0; i < 3; i++)
            {
                bool rolling = slotSpinning && Time.unscaledTime < reelStopAt[i];
                int g = rolling ? (Mathf.FloorToInt(Time.unscaledTime * ReelFlipsPerSecond) + i) % 4 : result;
                reelFills[i].color = g < 0 ? MenuKit.Navy : MenuKit.GradeColors[g];
                reelTexts[i].color = g < 0 ? MenuKit.DimText : MenuKit.Ink;
                reelTexts[i].text = g < 0 ? "?" : GradeNames[g];
                kit.SetSlot(reelFrames[i], rolling ? MenuKit.SlotState.On : MenuKit.SlotState.Normal);
            }
        }

        void TryReroll()
        {
            if (station.Reroll()) Say("새 물건이 놓였어요.", false);
            else Say("재화가 부족해요.", true);
        }

        void TryHeal()
        {
            var hp = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerHealth>() : null;
            if (!station.CanHeal) Say("이 상점에서는 더 회복할 수 없어요.", true);
            else if (hp != null && hp.Health >= hp.MaxHealth) Say("체력이 가득 차 있어요.", true);
            else if (station.Heal()) Say("체력을 회복했어요.", false);
            else Say("재화가 부족해요.", true);
        }

        void TryRemove(OrbitRing ring, int spoke)
        {
            if (!station.CanRemove) { Say("이 상점에서는 더 뺄 수 없어요.", true); return; }
            if (station.RemoveFromOrbit(ring, spoke)) Say("궤도에서 빼서 보관함에 넣었어요.", false);
            else Say("재화가 부족해요.", true);
        }

        // ---- 빼기 고르기 (12/9 NK): 내 궤도 인벤토리 화면에서 뺄 칸을 고른다 ----

        void OpenPicker()
        {
            var view = OrbitInventoryView.Instance;
            if (view == null || station == null) return;
            if (view.OpenForRemove("빼기 " + station.Config.removePrice, PickInfo, PickRemove, OnPickClosed)) picking = true;
        }

        /// <summary>인벤토리 화면 '빼기' 버튼 위에 보이는 남은 횟수·가진 재화.</summary>
        string PickInfo()
        {
            if (station == null) return "";
            return $"남은 {Mathf.Max(0, station.Config.removeLimit - station.RemovesUsed)}번 · 재화 {RunCurrency.Amount:#,0}";
        }

        /// <summary>인벤토리 화면에서 고른 칸을 뺀다. 돌려준 글은 인벤토리 화면 아래에 뜨고, 상점에도 남는다.</summary>
        string PickRemove(OrbitRing ring, int spoke)
        {
            if (station == null) return "";
            var inv = PlayerInventory.Local;
            var it = inv != null ? inv.Orbit.Get(ring, spoke) : null;
            if (it == null) return "";
            if (!station.CanRemove) Say("이 상점에서는 더 뺄 수 없어요.", true);
            else if (inv.Orbit.IsCellLocked(ring, spoke)) Say("잠긴 줄기의 아이템은 뺄 수 없어요.", true);
            else if (RunCurrency.Amount < station.Config.removePrice) Say("재화가 부족해요.", true);
            else if (station.RemoveFromOrbit(ring, spoke)) Say($"{it.displayName}을(를) 궤도에서 빼서 보관함에 넣었어요.", false);
            else Say("뺄 수 없어요.", true);
            return message;
        }

        void OnPickClosed()
        {
            picking = false;
            pickClosedFrame = Time.frameCount;
            if (!IsOpen) return;
            // 인벤토리 화면이 닫히며 움직임을 풀어 주므로, 상점이 열려 있는 동안은 다시 막는다
            var motor = PlayerMotor.Local;
            if (motor != null) motor.InputEnabled = false;
            dirty = true;
        }

        void TrySell(int stashIndex)
        {
            if (station.Sell(stashIndex)) Say("팔았어요.", false);
        }

        void Say(string text, bool warn)
        {
            message = text;
            messageWarn = warn;
            dirty = true;
            if (warn) AstralKin.Sound.Sfx.Play("deny");
        }

        void SetTab(Tab t)
        {
            tab = t;
            page = 0;
            message = "";
            dirty = true;
        }

        // ---- 그리기 ----

        void Redraw()
        {
            dirty = false;
            if (station == null) return;
            inventory = PlayerInventory.Local;
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            currencyChip.Set($"{RunCurrency.Amount:#,0}");
            if (slotRoot != null) slotRoot.gameObject.SetActive(tab == Tab.Buy);
            for (int i = 0; i < 3; i++) kit.SetTab(tabButtons[i], (int)tab == i);
            messageText.text = message;
            messageText.color = messageWarn ? MenuKit.Warn : MenuKit.Yellow;
            switch (tab)
            {
                case Tab.Buy: DrawBuy(); break;
                case Tab.Remove: DrawRemove(); break;
                case Tab.Sell: DrawSell(); break;
            }
        }

        void DrawBuy()
        {
            var cfg = station.Config;
            const int cw = 114, ch = 170, gap = 8;
            int n = Mathf.Max(1, station.Stock.Count);
            int x0 = (PanelW - (n * cw + (n - 1) * gap)) / 2;
            for (int i = 0; i < station.Stock.Count; i++)
            {
                var it = station.Stock[i];
                var pos = new Vector2(x0 + i * (cw + gap), 84);
                var card = kit.Window(content, "Card" + i, pos, new Vector2(cw, ch), null);
                if (it == null)
                {
                    kit.Label(card, "Sold", new Vector2(0, ch / 2 - 6), new Vector2(cw, 12), "팔림", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText);
                    continue;
                }
                int price = cfg.PriceOf(it);
                int captured = i;
                kit.Box(card, "GradeLine", new Vector2(8, ch - 6), new Vector2(cw - 16, 2), MenuKit.GradeColor(it));
                kit.GradeChip(card, new Vector2(10, ch - 22), it);
                // 12/8 NK: 등급 옆에 시너지를 같이 보여 준다 (예: "달 시너지"). 카드가 좁아서 시너지 이름만 오른쪽에 쓴다.
                string synergy = it.SynergyLabel;
                if (!string.IsNullOrEmpty(synergy))
                    kit.Label(card, "Synergy", new Vector2(10, ch - 22), new Vector2(cw - 20, 11), synergy.Replace(" 시너지", ""), TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.TagColor(it));
                var slot = kit.Slot(card, "IconSlot", new Vector2((cw - 36) / 2, ch - 64), new Vector2(36, 36), MenuKit.SlotState.Normal);
                kit.SlotIcon(slot, it.icon, 32);
                kit.Label(card, "Name", new Vector2(4, ch - 82), new Vector2(cw - 8, 12), it.displayName, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.TextColor);
                kit.DotLine(card, "Line", new Vector2(10, ch - 87), cw - 20);
                // 12/8 NK: 소모품도 효과로 적는다 (예전에는 "수치 30"만 보였다)
                kit.Para(card, "Desc", new Vector2(9, 32), new Vector2(cw - 18, ch - 122), it.SummaryText, MenuKit.SmallSize, MenuKit.LabelText);
                var buy = kit.Button(card, "Buy", new Vector2(8, 8), new Vector2(cw - 16, 20), $"[{i + 1}] {price}", () => TryBuy(captured));
                if (price > RunCurrency.Amount) buy.GetComponentInChildren<Text>().color = MenuKit.Warn;
            }
            kit.DotLine(content, "Line", new Vector2(20, 72), PanelW - 40);
            const int bgap = 8;
            int bw = (PanelW - 40 - bgap * 2) / 3;
            int healLeft = cfg.healLimit - station.HealsUsed;
            var reroll = kit.Button(content, "Reroll", new Vector2(20, 45), new Vector2(bw, 21), $"리롤 ({station.RerollCost})", TryReroll);
            var gacha = kit.Button(content, "Gacha", new Vector2(20 + bw + bgap, 45), new Vector2(bw, 21), $"슬롯머신 ({station.GachaCost})", TryGacha);
            var heal = kit.Button(content, "Heal", new Vector2(20 + (bw + bgap) * 2, 45), new Vector2(bw, 21),
                $"회복 {Mathf.RoundToInt(cfg.healFraction * 100)}% ({cfg.healPrice})  남은 {healLeft}", TryHeal);
            gacha.interactable = !slotSpinning;
            heal.interactable = station.CanHeal;
        }

        void DrawRemove()
        {
            var cfg = station.Config;
            kit.Label(content, "Info", new Vector2(20, PanelH - 72), new Vector2(PanelW - 40, 12),
                $"궤도에 박힌 아이템을 빼서 보관함으로 옮겨요. 값 {cfg.removePrice}, 이 상점에서 남은 횟수 {cfg.removeLimit - station.RemovesUsed}",
                TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            if (OrbitInventoryView.Instance != null)
            {
                // 12/9 NK: 목록으로는 어떤 아이템이 빠지는지 잘 안 보여서, 내 궤도 화면을 열어 자리째 고르게 한다
                kit.Label(content, "PickHint", new Vector2(0, 178), new Vector2(PanelW, 12), "내 궤도 인벤토리에서 뺄 아이템 칸을 누르고 '빼기'를 눌러요.",
                    TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.LabelText);
                kit.Button(content, "Pick", new Vector2((PanelW - 160) / 2, 146), new Vector2(160, 21), "궤도에서 고르기", OpenPicker);
                return;
            }
            var rows = new List<(OrbitRing ring, int spoke, ItemData item)>();
            if (inventory != null)
            {
                for (int r = 0; r <= (int)OrbitRing.Core; r++)
                {
                    var ring = (OrbitRing)r;
                    for (int s = 0; s < OrbitInventory.SlotCount(ring); s++)
                    {
                        var it = inventory.Orbit.Get(ring, s);
                        if (it != null) rows.Add((ring, s, it));
                    }
                }
            }
            if (rows.Count == 0)
            {
                kit.Label(content, "Empty", new Vector2(0, 160), new Vector2(PanelW, 12), "궤도에 아이템이 없어요", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText);
                return;
            }
            int pages = (rows.Count + RowsPerPage - 1) / RowsPerPage;
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int k = 0; k < RowsPerPage; k++)
            {
                int i = page * RowsPerPage + k;
                if (i >= rows.Count) break;
                var (ring, spoke, it) = rows[i];
                string where = ring == OrbitRing.Core ? "핵" : $"{RingNames[(int)ring]} 고리 · {AxisNames[Mathf.Clamp(spoke, 0, AxisNames.Length - 1)]} 줄기";
                var btn = ItemRow(k, it, where, "빼기 " + cfg.removePrice, () => TryRemove(ring, spoke));
                btn.interactable = station.CanRemove;
            }
            Pager(pages);
        }

        void DrawSell()
        {
            kit.Label(content, "Info", new Vector2(20, PanelH - 72), new Vector2(PanelW - 40, 12),
                "보관함 아이템을 팔아요 (분해보다 조금 더 받아요). 궤도 아이템은 '빼기'로 먼저 빼세요.", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            var stash = inventory != null ? inventory.Stash : null;
            int count = stash != null ? stash.Count : 0;
            if (count == 0)
            {
                kit.Label(content, "Empty", new Vector2(0, 160), new Vector2(PanelW, 12), "보관함이 비어 있어요", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText);
                return;
            }
            int pages = (count + RowsPerPage - 1) / RowsPerPage;
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int k = 0; k < RowsPerPage; k++)
            {
                int i = page * RowsPerPage + k;
                if (i >= count) break;
                int captured = i;
                ItemRow(k, stash[i], null, $"팔기 {station.SellPrice(stash[i])}", () => TrySell(captured));
            }
            Pager(pages);
        }

        /// <summary>빼기·팔기 한 줄: 칸(아이콘) + 이름 + 등급·시너지 + (어디) + 오른쪽 버튼. 마우스를 올리면 보라 띠.</summary>
        Button ItemRow(int k, ItemData it, string where, string buttonText, Action onClick)
        {
            float top = PanelH - 78 - k * RowStep;
            var row = kit.Rect(content, "Row" + k, new Vector2(16, top - 34), new Vector2(PanelW - 32, 34));
            var band = kit.Band(row, "Hover", Vector2.zero, new Vector2(PanelW - 32, 34));
            band.gameObject.SetActive(false);
            kit.Box(row, "Hit", Vector2.zero, new Vector2(PanelW - 32, 34), Color.clear, true);
            // 들어오고 나가는 것은 줄 전체(자식인 버튼 포함) 기준이라 버튼 위로 가도 띠가 남는다
            var trigger = row.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => band.gameObject.SetActive(true));
            AddTrigger(trigger, EventTriggerType.PointerExit, () => band.gameObject.SetActive(false));
            var slot = kit.Slot(row, "Slot", new Vector2(6, 3), new Vector2(28, 28), MenuKit.SlotState.Normal);
            kit.SlotIcon(slot, it.icon, 24, it);
            kit.Label(row, "Name", new Vector2(44, 18), new Vector2(200, 12), it.displayName, TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.TextColor);
            float gw = kit.GradeChip(row, new Vector2(44, 4), it);
            string synergy = it.SynergyLabel;
            if (!string.IsNullOrEmpty(synergy))
                kit.Label(row, "Synergy", new Vector2(50 + gw, 4), new Vector2(160, 11), synergy, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.TagColor(it));
            if (!string.IsNullOrEmpty(where))
                kit.Label(row, "Where", new Vector2(200, 11), new Vector2(PanelW - 32 - 200 - 112, 12), where, TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);
            var b = kit.Button(row, "Act", new Vector2(PanelW - 32 - 104, 7), new Vector2(96, 20), buttonText, onClick);
            if (k < RowsPerPage - 1) kit.Tiled(row, "Div", new Vector2(6, -2), new Vector2(PanelW - 44, 1), kit.Art.dotLine, new Color(0.35f, 0.35f, 0.6f, 1f));
            return b;
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        void Pager(int pages)
        {
            if (pages <= 1) return;
            kit.Arrow(content, "Prev", new Vector2(PanelW - 92, 28), false, () => { page--; dirty = true; });
            kit.Label(content, "Page", new Vector2(PanelW - 76, 28), new Vector2(40, 15), $"{page + 1} / {pages}", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.LabelText);
            kit.Arrow(content, "Next", new Vector2(PanelW - 36, 28), true, () => { page++; dirty = true; });
        }

        // ---- 만들기 ----

        void Build()
        {
            var go = new GameObject("ShopCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvasRect = (RectTransform)go.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = CanvasOrder; // HUD·지도 위, 고르기 화면(150)·인벤토리(200) 아래
            scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            go.AddComponent<GraphicRaycaster>();

            var rootRect = kit.Rect(go.transform, "Root", Vector2.zero, new Vector2(RefWidth, RefHeight));
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            root = rootRect.gameObject;

            kit.Dim(rootRect);
            var panel = kit.Window(rootRect, "Panel", new Vector2(PanelX, PanelY), new Vector2(PanelW, PanelH), "상점");

            // 12/8 SH: HUD와 같은 재화 판 (탭 줄 오른쪽 끝)
            currencyChip = kit.CurrencyChip(panel, "Currency", PanelW - 20, PanelH - 49, true, kit.Art.coinIcon, MenuKit.Gold);
            string[] names = { "사기", "빼기", "팔기" };
            const int tabW = 77;
            for (int i = 0; i < 3; i++)
            {
                var t = (Tab)i;
                tabButtons[i] = kit.Tab(panel, "Tab" + i, new Vector2(20 + i * (tabW + 4), PanelH - 48), new Vector2(tabW, 18), names[i], () => { SetTab(t); if (t == Tab.Remove) OpenPicker(); });
            }
            kit.DotLine(panel, "TabLine", new Vector2(20, PanelH - 53), tabW * 3 + 8);
            content = kit.Rect(panel, "Content", Vector2.zero, new Vector2(PanelW, PanelH));
            messageText = kit.Label(panel, "Message", new Vector2(20, 30), new Vector2(PanelW - 140, 12), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Yellow);
            kit.Button(panel, "Close", new Vector2(PanelW / 2 - 50, 8), new Vector2(100, 20), "닫기 [Esc]", Close);

            // 슬롯머신 칸 3개: 닫기 버튼 오른쪽. 사기 탭에서만 보인다 (Redraw에서 켜고 끈다)
            slotRoot = kit.Rect(panel, "SlotMachine", new Vector2(PanelW - 20 - SlotW, 7), new Vector2(SlotW, 22));
            for (int i = 0; i < 3; i++)
            {
                reelFrames[i] = kit.Slot(slotRoot, "Reel" + i, new Vector2(i * (ReelW + 2), 0), new Vector2(ReelW, 22), MenuKit.SlotState.Normal);
                reelFills[i] = kit.Box(reelFrames[i].transform, "Fill", new Vector2(3, 3), new Vector2(ReelW - 6, 16), MenuKit.Navy);
                reelTexts[i] = kit.Label(reelFills[i].transform, "Text", Vector2.zero, new Vector2(ReelW - 6, 16), "?", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
                Destroy(reelTexts[i].GetComponent<Shadow>());
            }
        }

        static void EnsureEventSystem()
        {
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();
        }
    }
}
