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
    /// TEMP: 모양·색·글꼴은 UI 그림이 나오기 전까지 쓰는 임시 모양.
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int PanelX = 70, PanelY = 36, PanelW = 500, PanelH = 288;
        const int RowsPerColumn = 10;

        enum Tab { Buy, Remove, Sell }

        /// <summary>자동 시험용: 열리면 살 수 있는 가장 싼 아이템을 하나 사고 닫는다 (테스트 봇).</summary>
        public static bool AutoBot;
        /// <summary>TEMP(밸런스 시험): 있으면 AutoBot이 기본 행동(가장 싼 것 하나 사기) 대신 이것을 부른다. true면 그대로 닫는다.</summary>
        public static System.Func<ShopStation, PlayerInventory, bool> AutoBotOverride;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        static readonly int[] GradeColors = { 0xC0C1DB, 0x6FA0E3, 0xF0BE55, 0xC683ED };
        static readonly string[] RingNames = { "바깥", "둘째", "셋째", "안쪽", "핵" };
        static readonly Color Dim = new Color(0.004f, 0.016f, 0.03f, 0.72f);
        static readonly Color PanelColor = ChoiceView.Hex(0x151342);
        static readonly Color CardColor = ChoiceView.Hex(0x2A2760);
        static readonly Color FrameColor = ChoiceView.Hex(0x010407);
        static readonly Color ButtonColor = ChoiceView.Hex(0x484A80);
        static readonly Color ButtonOff = ChoiceView.Hex(0x3A3971);
        static readonly Color TabOn = ChoiceView.Hex(0x7073C7);
        static readonly Color TitleColor = ChoiceView.Hex(0xF6FDFD);
        static readonly Color TextColor = ChoiceView.Hex(0xC0C1DB);
        static readonly Color GoldColor = ChoiceView.Hex(0xF0BE55);
        static readonly Color WarnColor = ChoiceView.Hex(0xE07E6C);

        const int CanvasOrder = 140;

        CanvasScaler scaler;
        Canvas canvas;
        RectTransform canvasRect;
        Font font;
        Sprite white;
        GameObject root;
        RectTransform content;
        Text headerText, messageText;
        readonly Image[] tabImages = new Image[3];

        ShopStation station;
        PlayerInventory inventory;
        Tab tab = Tab.Buy;
        int page;
        bool dirty;
        string message = "";
        bool messageWarn;
        float openedAt;
        bool autoDone;

        // ---- 슬롯머신 (뽑기 결과를 보여 주는 칸 3개. TEMP 모양) ----
        const int ReelW = 26;
        const int SlotW = 2 + 3 * (ReelW + 2);
        /// <summary>TEMP: 누른 뒤 각 칸이 멈추는 시각 (초). 기획에 값 없음.</summary>
        static readonly float[] ReelStopDelay = { 0.45f, 0.7f, 0.95f };
        /// <summary>TEMP: 도는 칸의 등급이 1초에 바뀌는 횟수.</summary>
        const float ReelFlipsPerSecond = 16f;
        RectTransform slotRoot;
        readonly Image[] reelFills = new Image[3];
        readonly Text[] reelTexts = new Text[3];
        readonly float[] reelStopAt = new float[3];
        /// <summary>마지막으로 나온 아이템 (이미 받았다). 칸이 다 멈추면 이 아이템의 등급이 보인다.</summary>
        ItemData slotItem;
        bool slotSpinning;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "ShopWhite";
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
                if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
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
        }

        void TickSlot()
        {
            if (!slotSpinning) return;
            if (Time.unscaledTime >= reelStopAt[2])
            {
                slotSpinning = false;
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
                reelFills[i].color = g < 0 ? CardColor : ChoiceView.Hex(GradeColors[g]);
                reelTexts[i].color = g < 0 ? TextColor : FrameColor;
                reelTexts[i].text = g < 0 ? "?" : GradeNames[g];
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

        void TrySell(int stashIndex)
        {
            if (station.Sell(stashIndex)) Say("팔았어요.", false);
        }

        void Say(string text, bool warn)
        {
            message = text;
            messageWarn = warn;
            dirty = true;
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
            headerText.text = $"상점      재화 {RunCurrency.Amount}";
            if (slotRoot != null) slotRoot.gameObject.SetActive(tab == Tab.Buy);
            for (int i = 0; i < 3; i++) tabImages[i].color = (int)tab == i ? TabOn : ButtonOff;
            messageText.text = message;
            messageText.color = messageWarn ? WarnColor : GoldColor;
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
            const int cw = 112, ch = 136, gap = 10;
            int n = Mathf.Max(1, station.Stock.Count);
            int x0 = (PanelW - (n * cw + (n - 1) * gap)) / 2;
            for (int i = 0; i < station.Stock.Count; i++)
            {
                var it = station.Stock[i];
                var pos = new Vector2(x0 + i * (cw + gap), 92);
                if (it == null)
                {
                    Box(content, "Sold", pos, new Vector2(cw, ch), CardColor);
                    Label(content, "SoldText", pos + new Vector2(0, ch / 2 - 6), new Vector2(cw, 12), TextAnchor.MiddleCenter, TextColor).text = "팔림";
                    continue;
                }
                var color = ChoiceView.Hex(GradeColors[Mathf.Clamp((int)it.grade, 0, 3)]);
                int price = cfg.PriceOf(it);
                int captured = i;
                Box(content, "Frame", pos - Vector2.one * 2, new Vector2(cw + 4, ch + 4), color);
                var card = Button(content, "Card" + i, pos, new Vector2(cw, ch), CardColor, "", () => TryBuy(captured));
                var icon = Box(card, "Icon", new Vector2((cw - 32) / 2, ch - 40), new Vector2(32, 32), it.icon != null ? Color.white : color);
                if (it.icon != null) { icon.sprite = it.icon; icon.preserveAspect = true; }
                // 12/8 NK: 등급 옆에 시너지를 같이 보여 준다 (예: "희귀 · 달 시너지")
                string synergy = it.SynergyLabel;
                Label(card, "Grade", new Vector2(0, ch - 52), new Vector2(cw, 10), TextAnchor.MiddleCenter, color).text =
                    GradeNames[Mathf.Clamp((int)it.grade, 0, 3)] + (string.IsNullOrEmpty(synergy) ? "" : " · " + synergy);
                Label(card, "Name", new Vector2(2, ch - 66), new Vector2(cw - 4, 12), TextAnchor.MiddleCenter, TitleColor).text = it.displayName;
                var desc = Label(card, "Desc", new Vector2(6, 26), new Vector2(cw - 12, ch - 96), TextAnchor.UpperLeft, TextColor);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.text = it.SummaryText; // 12/8 NK: 소모품도 효과로 적는다 (예전에는 "수치 30"만 보였다)
                Label(card, "Price", new Vector2(0, 6), new Vector2(cw, 12), TextAnchor.MiddleCenter, price <= RunCurrency.Amount ? GoldColor : WarnColor).text = $"[{i + 1}] {price}";
            }
            const int bw = 150, bgap = 8;
            int bx = (PanelW - (bw * 3 + bgap * 2)) / 2;
            Button(content, "Reroll", new Vector2(bx, 52), new Vector2(bw, 18), ButtonColor, $"리롤 ({station.RerollCost})", TryReroll);
            Button(content, "Gacha", new Vector2(bx + bw + bgap, 52), new Vector2(bw, 18), station.GachaCost <= RunCurrency.Amount && !slotSpinning ? ButtonColor : ButtonOff,
                $"슬롯머신 ({station.GachaCost})", TryGacha);
            int healLeft = cfg.healLimit - station.HealsUsed;
            Button(content, "Heal", new Vector2(bx + (bw + bgap) * 2, 52), new Vector2(bw, 18), station.CanHeal ? ButtonColor : ButtonOff,
                $"회복 {Mathf.RoundToInt(cfg.healFraction * 100)}% ({cfg.healPrice})  남은 {healLeft}", TryHeal);
        }

        void DrawRemove()
        {
            var cfg = station.Config;
            Label(content, "Info", new Vector2(12, 228), new Vector2(PanelW - 24, 12), TextAnchor.MiddleLeft, TextColor).text =
                $"궤도에 박힌 아이템을 빼서 보관함으로 옮겨요. 값 {cfg.removePrice}, 이 상점에서 남은 횟수 {cfg.removeLimit - station.RemovesUsed}";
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
                Label(content, "Empty", new Vector2(0, 140), new Vector2(PanelW, 12), TextAnchor.MiddleCenter, TextColor).text = "궤도에 아이템이 없어요";
                return;
            }
            for (int i = 0; i < rows.Count && i < RowsPerColumn * 2; i++)
            {
                var (ring, spoke, it) = rows[i];
                var pos = RowPos(i);
                string where = ring == OrbitRing.Core ? "핵" : $"{RingNames[(int)ring]} {spoke + 1}";
                var color = ChoiceView.Hex(GradeColors[Mathf.Clamp((int)it.grade, 0, 3)]);
                Label(content, "Row" + i, pos, new Vector2(150, 14), TextAnchor.MiddleLeft, color).text = $"{where}: {it.displayName}";
                Button(content, "Remove" + i, pos + new Vector2(160, 0), new Vector2(60, 14), station.CanRemove ? ButtonColor : ButtonOff, "빼기", () => TryRemove(ring, spoke));
            }
        }

        void DrawSell()
        {
            Label(content, "Info", new Vector2(12, 228), new Vector2(PanelW - 24, 12), TextAnchor.MiddleLeft, TextColor).text =
                "보관함 아이템을 팔아요 (분해보다 조금 더 받아요). 궤도 아이템은 '빼기'로 먼저 빼세요.";
            var stash = inventory != null ? inventory.Stash : null;
            int count = stash != null ? stash.Count : 0;
            if (count == 0)
            {
                Label(content, "Empty", new Vector2(0, 140), new Vector2(PanelW, 12), TextAnchor.MiddleCenter, TextColor).text = "보관함이 비어 있어요";
                return;
            }
            int perPage = RowsPerColumn * 2;
            int pages = (count + perPage - 1) / perPage;
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int k = 0; k < perPage; k++)
            {
                int i = page * perPage + k;
                if (i >= count) break;
                var it = stash[i];
                var pos = RowPos(k);
                var color = ChoiceView.Hex(GradeColors[Mathf.Clamp((int)it.grade, 0, 3)]);
                Label(content, "Row" + k, pos, new Vector2(150, 14), TextAnchor.MiddleLeft, color).text = it.displayName;
                int captured = i;
                Button(content, "Sell" + k, pos + new Vector2(160, 0), new Vector2(60, 14), ButtonColor, $"팔기 {station.SellPrice(it)}", () => TrySell(captured));
            }
            if (pages > 1)
            {
                Button(content, "Prev", new Vector2(PanelW / 2 - 70, 30), new Vector2(40, 14), ButtonColor, "<", () => { page--; dirty = true; });
                Label(content, "Page", new Vector2(PanelW / 2 - 25, 30), new Vector2(50, 14), TextAnchor.MiddleCenter, TextColor).text = $"{page + 1}/{pages}";
                Button(content, "Next", new Vector2(PanelW / 2 + 30, 30), new Vector2(40, 14), ButtonColor, ">", () => { page++; dirty = true; });
            }
        }

        static Vector2 RowPos(int i)
        {
            int col = i / RowsPerColumn, row = i % RowsPerColumn;
            return new Vector2(16 + col * 240, 208 - row * 17);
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

            var rootRect = NewRect("Root", go.transform);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(RefWidth, RefHeight);
            root = rootRect.gameObject;

            Box(rootRect, "Dim", new Vector2(-RefWidth, -RefHeight), new Vector2(RefWidth * 3, RefHeight * 3), Dim).raycastTarget = true;
            Box(rootRect, "Outline", new Vector2(PanelX - 1, PanelY - 1), new Vector2(PanelW + 2, PanelH + 2), FrameColor);
            var panel = Box(rootRect, "Panel", new Vector2(PanelX, PanelY), new Vector2(PanelW, PanelH), PanelColor).rectTransform;

            headerText = Label(panel, "Header", new Vector2(12, PanelH - 20), new Vector2(300, 14), TextAnchor.MiddleLeft, TitleColor);
            headerText.fontSize = fontSize + 2;
            Button(panel, "Close", new Vector2(PanelW - 80, PanelH - 22), new Vector2(70, 16), ButtonColor, "닫기 [Esc]", Close);
            string[] names = { "사기", "빼기", "팔기" };
            for (int i = 0; i < 3; i++)
            {
                var t = (Tab)i;
                var b = Button(panel, "Tab" + i, new Vector2(12 + i * 64, PanelH - 44), new Vector2(60, 16), ButtonOff, names[i], () => SetTab(t));
                tabImages[i] = b.GetComponent<Image>();
            }
            content = NewRect("Content", panel);
            content.anchorMin = content.anchorMax = Vector2.zero;
            content.pivot = Vector2.zero;
            content.sizeDelta = new Vector2(PanelW, PanelH);
            messageText = Label(panel, "Message", new Vector2(12, 8), new Vector2(PanelW - 24, 12), TextAnchor.MiddleCenter, GoldColor);

            // 슬롯머신 칸 3개: 슬롯머신 버튼 아래. 사기 탭에서만 보인다 (Redraw에서 켜고 끈다)
            slotRoot = NewRect("SlotMachine", panel);
            slotRoot.anchorMin = slotRoot.anchorMax = Vector2.zero;
            slotRoot.pivot = Vector2.zero;
            slotRoot.anchoredPosition = new Vector2((PanelW - SlotW) / 2, 24);
            slotRoot.sizeDelta = new Vector2(SlotW, 24);
            Box(slotRoot, "Back", Vector2.zero, new Vector2(SlotW, 24), FrameColor);
            for (int i = 0; i < 3; i++)
            {
                reelFills[i] = Box(slotRoot, "Reel" + i, new Vector2(2 + i * (ReelW + 2), 2), new Vector2(ReelW, 20), CardColor);
                reelTexts[i] = Label(reelFills[i].rectTransform, "Text", Vector2.zero, new Vector2(ReelW, 20), TextAnchor.MiddleCenter, TextColor);
            }
        }

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        Image Box(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = white;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        RectTransform Button(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, string text, UnityEngine.Events.UnityAction onClick)
        {
            var img = Box(parent, name, pos, size, color);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            if (!string.IsNullOrEmpty(text))
                Label(img.rectTransform, "Text", Vector2.zero, size, TextAnchor.MiddleCenter, TitleColor).text = text;
            return img.rectTransform;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = FrameColor;
            shadow.effectDistance = new Vector2(1, -1);
            return t;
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
