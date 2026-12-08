using System;
using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 카드 2~3장 중 하나를 고르는 화면. 진화 갈래 고르기(NK의 진화의 방)와 아이템 보상 고르기(엘리트·보스)에 같이 쓴다.
    /// - 진화: Shared의 IEvolutionChoiceView를 구현해서 켜질 때 EvolutionChoiceUI.View에 자신을 넣는다.
    /// - 아이템 보상: RewardChest가 ShowCards로 띄운다.
    /// 카드를 누르거나 숫자 키 1·2·3으로 고른다. 화면은 이 PC에만 뜬다 (각자 고른다).
    /// HUD와 같은 방식: 그림 파일 없이 코드로 uGUI를 만들고, 640×360 기준 픽셀로 놓고 Pixel Perfect Camera와 같은 정수 배율로 키운다.
    /// 12/8 SH: 메뉴와 같은 '금빛 장식'으로 바꿨다 (MenuKit). 카드 = 금테 창, 위에 등급 띠·등급/시너지 칩(아이템) 또는 진화 표(진화),
    /// 가운데 그림 칸, 이름, 점선, 설명, 아래 '고르기' 버튼. 제목은 리본. 예전 픽셀랩 카드 그림(Art/UI/Choice)은 더 쓰지 않는다.
    /// </summary>
    public class ChoiceView : MonoBehaviour, IEvolutionChoiceView
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int CardWidth = 150;
        const int CardHeight = 206;
        const int CardGap = 14;
        const int MaxCards = 3;

        /// <summary>카드 한 장.</summary>
        public struct Card
        {
            public string Title;
            public string Description;
            public Sprite Preview;
            /// <summary>그림에 입힐 색 (그림이 없으면 이 색 상자).</summary>
            public Color Tint;
            /// <summary>카드 테두리 색 (아이템 등급 색 등).</summary>
            public Color Frame;
            /// <summary>제목 위의 작은 글 (예: 등급, "히든").</summary>
            public string Badge;
            /// <summary>히든 카드 그림을 쓸지 (히든 진화).</summary>
            public bool Hidden;
            /// <summary>아이템 카드면 그 아이템 (등급·시너지 칩과 설명을 여기서 읽는다). 진화·줄기 카드는 null.</summary>
            public AstralKin.Inventory.ItemData Item;
            /// <summary>줄기 강화 카드면 1~6 (그 바퀴살을 금색으로 그린다). 0 = 아님.</summary>
            public int Spoke;
        }

        /// <summary>자동 시험용: 켜면 화면이 뜨고 0.6초 뒤 무작위 카드를 고른다 (테스트 봇).</summary>
        public static bool AutoPick;

        /// <summary>지금 쓰는 화면 (없으면 null).</summary>
        public static ChoiceView Instance { get; private set; }

        [SerializeField] PixelPerfectCamera pixelCamera;

        const int CanvasOrder = 150;

        CanvasScaler scaler;
        Canvas canvas;
        RectTransform canvasRect;
        MenuKit kit;
        GameObject root;
        RectTransform rootRect;
        Image ribbon;
        Text subText;
        string headerLabel = "";
        readonly CardWidget[] cards = new CardWidget[MaxCards];

        Action<int> onChosen;
        readonly string[] titles = new string[MaxCards];
        int count;
        float shownAt;
        float autoPickAt;

        class CardWidget
        {
            public RectTransform Rect;
            /// <summary>카드마다 내용이 달라서(칩 너비, 그림 크기) 보여 줄 때마다 안을 다시 만든다.</summary>
            public RectTransform Content;
            public GameObject Glow;
            public Button PickButton;
        }

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            kit = new MenuKit();
            Build();
            root.SetActive(false);
        }

        void OnEnable()
        {
            Instance = this;
            EvolutionChoiceUI.View = this;
            AstralKin.Player.EvolutionRoom.Evolved += OnEvolved;
        }

        void OnDisable()
        {
            AstralKin.Player.EvolutionRoom.Evolved -= OnEvolved;
            if (Instance == this) Instance = null;
            if (ReferenceEquals(EvolutionChoiceUI.View, this)) EvolutionChoiceUI.View = null;
        }

        // ---- 진화 (IEvolutionChoiceView) ----

        public void Show(string header, IReadOnlyList<EvolutionOption> options, Action<int> chosen)
        {
            var list = new List<Card>();
            if (options != null)
            {
                foreach (var o in options)
                {
                    list.Add(new Card
                    {
                        Title = o.Title,
                        Description = o.Description,
                        Preview = o.Preview,
                        Tint = o.Tint.a > 0f ? o.Tint : Color.white,
                        Frame = o.IsHidden ? Hex(0xC683ED) : Color.clear,
                        Badge = o.IsHidden ? "히든 진화" : "",
                        Hidden = o.IsHidden
                    });
                }
            }
            ShowCards(header == "Hidden Evolution" ? "히든 진화" : header == "Evolution" ? "진화" : header, list, chosen);
        }

        // ---- 진화의 축 강화 (테스트 기획 Q12) ----

        static readonly string[] AxisNames = { "공격 속도", "물리 공격력", "마법 공격력", "방어력", "치명타 확률", "행운" };
        /// <summary>16-3: 고른 바퀴살의 축 효과 +25%, 히든 진화는 +50%.</summary>
        const float AxisBoostPercent = 25f, HiddenAxisBoostPercent = 50f;

        void OnEvolved(AstralKin.Player.EvolutionRoom room, AstralKin.Player.PlayerForm who, AstralKin.Player.CharacterForm form)
        {
            var me = AstralKin.Player.PlayerMotor.Local;
            if (me == null || who == null || who.gameObject != me.gameObject || form == null) return;
            StartCoroutine(AxisChoiceAfter(who, form));
        }

        /// <summary>
        /// 진화 연출이 끝나면 바퀴살 하나를 골라 그 축 효과를 키운다.
        /// TEMP: 카드가 3장까지라 여섯 축 중 무작위 3개를 보여 준다. 궤도 화면에서 바퀴살을 직접 고르는 방식은 UI를 만들 때 바꾼다.
        /// </summary>
        System.Collections.IEnumerator AxisChoiceAfter(AstralKin.Player.PlayerForm who, AstralKin.Player.CharacterForm form)
        {
            yield return new WaitForSeconds(who.EvolveEffectTime + 0.15f);
            while (IsOpen) yield return null;
            var inventory = who != null ? who.GetComponent<AstralKin.Inventory.PlayerInventory>() : null;
            var motor = who != null ? who.GetComponent<AstralKin.Player.PlayerMotor>() : null;
            if (inventory == null || motor == null) yield break;

            float boost = form.isHidden ? HiddenAxisBoostPercent : AxisBoostPercent;
            var axes = new List<int> { 0, 1, 2, 3, 4, 5 };
            for (int i = axes.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (axes[i], axes[j]) = (axes[j], axes[i]);
            }
            axes.RemoveRange(MaxCards, axes.Count - MaxCards);
            var list = new List<Card>();
            foreach (int a in axes)
            {
                float now = inventory.AxisBoost((AstralKin.Inventory.OrbitAxis)a);
                list.Add(new Card
                {
                    Title = $"{AxisNames[a]} 줄기",
                    Description = $"이 바퀴살의 축 효과 +{boost:0}%\n지금 +{now:0}%",
                    Tint = Hex(0xF0BE55),
                    Frame = Color.clear,
                    Badge = "줄기 강화",
                    Preview = null,
                    Hidden = false,
                    Item = null,
                    Spoke = a + 1
                });
            }
            motor.InputEnabled = false;
            ShowCards($"{form.displayName}: 키울 줄기를 고르세요", list, index =>
            {
                if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
                if (index < 0 || index >= axes.Count || inventory == null) return;
                inventory.AddAxisBoost((AstralKin.Inventory.OrbitAxis)axes[index], boost);
                Notice.Show($"{AxisNames[axes[index]]} 줄기 +{boost:0}%");
            });
        }

        // ---- 공통 ----

        /// <summary>카드를 보여 주고, 고르면 chosen(번호, 0부터)을 한 번 부른다. 카드는 최대 3장.</summary>
        public void ShowCards(string header, IReadOnlyList<Card> list, Action<int> chosen)
        {
            count = Mathf.Min(MaxCards, list != null ? list.Count : 0);
            if (count == 0) { chosen?.Invoke(-1); return; }
            onChosen = chosen;
            headerLabel = header ?? "";
            // "보물 상자: 아이템 하나를 고르세요" → 리본 "보물 상자", 그 아래 작은 글 "아이템 하나를 고르세요"
            int colon = headerLabel.IndexOf(": ", StringComparison.Ordinal);
            string title = colon > 0 ? headerLabel.Substring(0, colon) : headerLabel;
            string sub = colon > 0 ? headerLabel.Substring(colon + 2) : "";
            if (ribbon != null) Destroy(ribbon.gameObject);
            ribbon = kit.Ribbon(rootRect, "HeaderRibbon", RefWidth / 2f, CardY + CardHeight + 22, title);
            subText.text = sub;

            float total = count * CardWidth + (count - 1) * CardGap;
            float x0 = Mathf.Round((RefWidth - total) / 2f);
            for (int i = 0; i < MaxCards; i++)
            {
                var w = cards[i];
                bool on = i < count;
                w.Rect.gameObject.SetActive(on);
                if (!on) continue;
                var c = list[i];
                titles[i] = c.Title ?? "";
                w.Rect.anchoredPosition = new Vector2(x0 + i * (CardWidth + CardGap), CardY);
                w.Glow.SetActive(false);
                FillCard(w, c, i);
            }
            EnsureEventSystem();
            FitToParentCanvas();
            root.SetActive(true);
            shownAt = Time.unscaledTime;
            autoPickAt = shownAt + 0.6f;
        }

        /// <summary>카드 한 장의 안을 그린다 (위에서부터: 등급 띠, 칩, 그림 칸, 이름, 점선, 설명, 고르기 버튼).</summary>
        void FillCard(CardWidget w, Card c, int index)
        {
            for (int k = w.Content.childCount - 1; k >= 0; k--) Destroy(w.Content.GetChild(k).gameObject);
            var parent = w.Content;
            const int W = CardWidth, H = CardHeight;
            var item = c.Item;
            float top = H - 10;

            if (c.Hidden)
            {
                // 히든 진화: 금테 안쪽에 보라 테를 한 겹 더
                var hidden = MenuKit.Hex(0x9787C0);
                kit.Box(parent, "HiddenT", new Vector2(4, H - 5), new Vector2(W - 8, 1), hidden);
                kit.Box(parent, "HiddenB", new Vector2(4, 4), new Vector2(W - 8, 1), hidden);
                kit.Box(parent, "HiddenL", new Vector2(4, 4), new Vector2(1, H - 8), hidden);
                kit.Box(parent, "HiddenR", new Vector2(W - 5, 4), new Vector2(1, H - 8), hidden);
            }

            if (item != null)
            {
                kit.Box(parent, "GradeLine", new Vector2(14, H - 9), new Vector2(W - 28, 2), MenuKit.GradeColor(item));
                top = H - 26;
                kit.GradeChip(parent, new Vector2(12, top), item);
                string synergy = item.SynergyLabel;
                if (!string.IsNullOrEmpty(synergy))
                {
                    var probe = kit.Label(parent, "Probe", Vector2.zero, Vector2.zero, synergy, TextAnchor.MiddleLeft, MenuKit.SmallSize);
                    float tw = MenuKit.TextWidth(probe) + 6;
                    Destroy(probe.gameObject);
                    kit.TagChip(parent, new Vector2(W - 12 - tw, top), synergy, MenuKit.TagColor(item));
                }
            }
            else if (!string.IsNullOrEmpty(c.Badge))
            {
                top = H - 26;
                var badge = kit.Label(parent, "BadgeText", new Vector2(0, top), new Vector2(W, 11), c.Badge, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Ink);
                Destroy(badge.GetComponent<Shadow>());
                float bw = MenuKit.TextWidth(badge) + 8;
                var bg = kit.Box(parent, "Badge", new Vector2(Mathf.Round((W - bw) / 2f), top), new Vector2(bw, 11), c.Hidden ? MenuKit.Hex(0x9787C0) : MenuKit.Gold);
                bg.transform.SetSiblingIndex(badge.transform.GetSiblingIndex());
            }

            // 그림 칸: 아이템 아이콘(32px)은 44칸, 진화 그림은 원래 크기 + 6 (최대 92칸). 그림은 늘리거나 줄이지 않는다 (픽셀 그대로).
            float box;
            if (c.Spoke > 0) box = 60;
            else if (c.Preview != null) box = Mathf.Clamp(Mathf.Max(c.Preview.rect.width, c.Preview.rect.height) + (c.Item != null ? 12 : 6), 44, 92);
            else box = 44;
            float boxY = top - 6 - box;
            var slot = kit.Slot(parent, "PreviewSlot", new Vector2(Mathf.Round((W - box) / 2f), boxY), new Vector2(box, box), MenuKit.SlotState.Normal);
            if (c.Spoke > 0) DrawSpokes(slot.rectTransform, box, c.Spoke - 1);
            else if (c.Preview != null)
            {
                var pic = kit.Picture(slot.transform, "Preview", Vector2.zero, c.Preview);
                var size = c.Preview.rect.size;
                if (size.x > box - 4 || size.y > box - 4) { float k = (box - 4) / Mathf.Max(size.x, size.y); size *= k; }
                pic.rectTransform.sizeDelta = size;
                pic.rectTransform.anchoredPosition = new Vector2(Mathf.Floor((box - size.x) / 2f), Mathf.Floor((box - size.y) / 2f));
                pic.color = c.Tint.a > 0f ? c.Tint : Color.white;
                pic.preserveAspect = true;
            }
            else if (c.Tint.a > 0f) kit.Box(slot.transform, "Tint", new Vector2(8, 8), new Vector2(box - 16, box - 16), c.Tint);

            float nameY = boxY - 18;
            var name = kit.Label(parent, "Title", new Vector2(6, nameY), new Vector2(W - 12, 14), c.Title ?? "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor, true);
            FitInWidth(name);
            kit.DotLine(parent, "Line", new Vector2(14, nameY - 5), W - 28);
            string desc = item != null ? item.SummaryText : (c.Description ?? "");
            kit.Para(parent, "Description", new Vector2(14, 36), new Vector2(W - 28, Mathf.Max(12, nameY - 5 - 4 - 36)), desc, MenuKit.SmallSize, MenuKit.LabelText);

            int captured = index;
            w.PickButton = kit.Button(parent, "Pick", new Vector2(22, 10), new Vector2(W - 44, 20), $"{index + 1}  고르기", () => Choose(captured));
        }

        /// <summary>줄기 강화 카드: 바퀴살 여섯 개를 점선으로, 고를 줄기만 금색으로.</summary>
        void DrawSpokes(RectTransform slot, float box, int spoke)
        {
            float cx = Mathf.Floor(box / 2f), cy = Mathf.Floor(box / 2f);
            for (int a = 0; a < 6; a++)
            {
                // 궤도 화면과 같은 순서: 0 = 위, 시계 방향으로 60도씩
                float t = (90f - 60f * a) * Mathf.Deg2Rad;
                var color = a == spoke ? MenuKit.Gold : MenuKit.LineMid;
                for (int k = 6; k < box / 2f - 4; k += 2)
                    kit.Box(slot, "Dot", new Vector2(Mathf.Round(cx + Mathf.Cos(t) * k), Mathf.Round(cy + Mathf.Sin(t) * k)), Vector2.one, color);
            }
            kit.Box(slot, "Center", new Vector2(cx - 2, cy - 2), new Vector2(5, 5), MenuKit.Yellow);
        }

        public void Hide()
        {
            onChosen = null;
            if (root != null) root.SetActive(false);
        }

        /// <summary>카드를 고른다 (누르기, 숫자 키, 자동 시험).</summary>
        public void Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= count) return;
            // 화면이 뜬 바로 그 순간의 클릭(공격 등)으로 골라지지 않게 잠깐 막는다.
            if (Time.unscaledTime - shownAt < 0.2f) return;
            var callback = onChosen;
            Debug.Log($"[ChoiceView] {headerLabel}: {index + 1}번 고름 ({titles[index]})");
            Hide();
            callback?.Invoke(index);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (AutoPick && Time.unscaledTime >= autoPickAt)
            {
                Choose(UnityEngine.Random.Range(0, count));
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Choose(0);
            else if (kb.digit2Key.wasPressedThisFrame) Choose(1);
            else if (kb.digit3Key.wasPressedThisFrame) Choose(2);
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

        // ---- 만들기 ----

        /// <summary>카드 아래 끝 높이 (게임 픽셀).</summary>
        const int CardY = (RefHeight - CardHeight) / 2 - 8;

        void Build()
        {
            var go = new GameObject("ChoiceCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvasRect = (RectTransform)go.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = CanvasOrder; // HUD(100)·지도(110) 위, 인벤토리(200) 아래
            scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            go.AddComponent<GraphicRaycaster>();

            rootRect = kit.Rect(go.transform, "Root", Vector2.zero, new Vector2(RefWidth, RefHeight));
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            root = rootRect.gameObject;

            kit.Dim(rootRect); // 뒤의 화면이 눌리지 않게
            subText = kit.Label(rootRect, "Sub", new Vector2(0, CardY + CardHeight + 6), new Vector2(RefWidth, 12), "", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.LabelText);
            kit.OutlinedLabel(rootRect, "Hint", new Vector2(0, CardY - 22), new Vector2(RefWidth, 12), "카드를 누르거나 숫자 키로 고르세요", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Gold);

            for (int i = 0; i < MaxCards; i++) cards[i] = BuildCard(rootRect, i);
        }

        CardWidget BuildCard(RectTransform parent, int index)
        {
            var w = new CardWidget();
            w.Rect = kit.Rect(parent, "Card" + index, Vector2.zero, new Vector2(CardWidth, CardHeight));
            // 마우스를 올린 카드: 바깥 노란 테
            var glow = kit.Rect(w.Rect, "Glow", new Vector2(-2, -2), new Vector2(CardWidth + 4, CardHeight + 4));
            kit.Box(glow, "T", new Vector2(0, CardHeight + 3), new Vector2(CardWidth + 4, 1), MenuKit.Yellow);
            kit.Box(glow, "B", Vector2.zero, new Vector2(CardWidth + 4, 1), MenuKit.Yellow);
            kit.Box(glow, "L", Vector2.zero, new Vector2(1, CardHeight + 4), MenuKit.Yellow);
            kit.Box(glow, "R", new Vector2(CardWidth + 3, 0), new Vector2(1, CardHeight + 4), MenuKit.Yellow);
            w.Glow = glow.gameObject;
            var win = kit.Window(w.Rect, "Window", Vector2.zero, new Vector2(CardWidth, CardHeight), null);
            // 카드 어디를 눌러도 고른다
            var frame = win.GetComponentInChildren<Image>();
            var button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            int captured = index;
            button.onClick.AddListener(() => Choose(captured));
            w.Content = kit.Rect(w.Rect, "Content", Vector2.zero, new Vector2(CardWidth, CardHeight));
            var trigger = w.Rect.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => w.Glow.SetActive(true));
            AddTrigger(trigger, EventTriggerType.PointerExit, () => w.Glow.SetActive(false));
            w.Glow.SetActive(false);
            return w;
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        static void FitInWidth(Text t)
        {
            if (t == null) return;
            // 이름이 카드보다 길면 12px → 10px로 (그보다 작게는 줄이지 않는다)
            if (t.preferredWidth > t.rectTransform.sizeDelta.x)
            {
                t.font = UiFont.For(UiFont.Small);
                t.fontSize = UiFont.Small;
            }
        }

        static void EnsureEventSystem()
        {
            // 카드를 누르려면 씬에 EventSystem이 하나 있어야 한다. 없으면 만든다 (NK의 인벤토리 화면과 같은 방식).
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();
        }

        public static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
