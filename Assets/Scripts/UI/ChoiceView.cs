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
    /// TEMP: 모양·색·글꼴은 UI 그림이 나오기 전까지 쓰는 임시 모양.
    /// TEMP (NK 12/2): 카드·제목 띠는 픽셀랩 그림(Art/UI/Choice)을 쓴다. 그림 칸이 비어 있으면 예전 코드 도형으로 그린다.
    /// </summary>
    public class ChoiceView : MonoBehaviour, IEvolutionChoiceView
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int CardWidth = 150;
        const int CardHeight = 176;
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
        }

        /// <summary>자동 시험용: 켜면 화면이 뜨고 0.6초 뒤 무작위 카드를 고른다 (테스트 봇).</summary>
        public static bool AutoPick;

        /// <summary>지금 쓰는 화면 (없으면 null).</summary>
        public static ChoiceView Instance { get; private set; }

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        [Header("TEMP: 픽셀랩 카드 그림 (Art/UI/Choice, NK 12/2). 비어 있으면 예전처럼 코드 도형으로 그린다")]
        [Tooltip("보통 카드 (9-slice)")]
        [SerializeField] Sprite cardSprite;
        [Tooltip("히든 진화 카드 (9-slice). 비어 있으면 보통 카드 그림을 쓴다")]
        [SerializeField] Sprite hiddenCardSprite;
        [Tooltip("제목 띠 (9-slice, 가로만)")]
        [SerializeField] Sprite bannerSprite;

        static readonly Color Dim = new Color(0.004f, 0.016f, 0.03f, 0.72f);
        static readonly Color PanelColor = Hex(0x151342);
        static readonly Color FrameColor = Hex(0x010407);
        static readonly Color DefaultFrame = Hex(0x7073C7);
        static readonly Color TitleColor = Hex(0xF6FDFD);
        static readonly Color TextColor = Hex(0xC0C1DB);
        static readonly Color BadgeColor = Hex(0xF0BE55);

        const int CanvasOrder = 150;

        CanvasScaler scaler;
        Canvas canvas;
        RectTransform canvasRect;
        Font font;
        Sprite white;
        GameObject root;
        Text headerText;
        readonly CardWidget[] cards = new CardWidget[MaxCards];

        Action<int> onChosen;
        readonly string[] titles = new string[MaxCards];
        int count;
        float shownAt;
        float autoPickAt;

        class CardWidget
        {
            public RectTransform Rect;
            public Image Frame;
            public Image Preview;
            public Text Badge, Title, Description, Key;
        }

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "ChoiceWhite";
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
                        Frame = o.IsHidden ? Hex(0xC683ED) : DefaultFrame,
                        Badge = o.IsHidden ? "히든 진화" : "",
                        Hidden = o.IsHidden
                    });
                }
            }
            ShowCards(header == "Hidden Evolution" ? "히든 진화" : header == "Evolution" ? "진화" : header, list, chosen);
        }

        // ---- 진화의 축 강화 (테스트 기획 Q12) ----

        // 12/8 NK: 줄기는 일반 시너지 이름(혜성·초신성…)으로 부른다 (스탯 이름은 화면에서 뺐다)
        static readonly string[] AxisNames = AstralKin.Inventory.SpokeSynergies.Names;
        /// <summary>16-3: 고른 바퀴살의 축 효과 +25%, 히든 진화는 +50%.</summary>
        const float AxisBoostPercent = 25f, HiddenAxisBoostPercent = 50f;

        /// <summary>
        /// 줄기 강화 카드 설명 (12/8 NK): 그 줄기 일반 시너지의 지금 단계 효과와 다음 단계 효과, 그리고 강화량. 카드 설명 칸이 좁아서 두 단계만 보인다.
        /// </summary>
        static string SpokeCardText(AstralKin.Inventory.PlayerInventory inventory, int spoke, float boost, float now)
        {
            // 카드 글자 칸이 좁아서 짧은 글로 세 줄만 쓴다 (12/8 NK PC 확인: 긴 글은 테두리·바닥 장식에 닿았다)
            var orbit = inventory.Orbit;
            int tier = orbit.SpokeSynergyTier(spoke);
            string text = tier > 0
                ? $"지금 {tier}단: {AstralKin.Inventory.SpokeSynergies.ShortEffectText(spoke, tier)}"
                : $"꺼짐 ({orbit.SpokeItemCount(spoke)}/{AstralKin.Inventory.SpokeSynergies.MinTier}개)";
            int next = tier > 0 ? tier + 1 : AstralKin.Inventory.SpokeSynergies.MinTier;
            if (next <= AstralKin.Inventory.SpokeSynergies.MaxTier)
                text += $"\n{next}단: {AstralKin.Inventory.SpokeSynergies.ShortEffectText(spoke, next)}";
            text += $"\n기본 효과 +{boost:0}% (지금 {now:0}%)";
            return text;
        }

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
                    Description = SpokeCardText(inventory, a, boost, now),
                    Tint = Hex(0xF0BE55),
                    Frame = DefaultFrame,
                    Badge = "줄기 강화"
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
            headerText.text = header;
            float total = count * CardWidth + (count - 1) * CardGap;
            float x0 = Mathf.Round((RefWidth - total) / 2f);
            for (int i = 0; i < MaxCards; i++)
            {
                var w = cards[i];
                bool on = i < count;
                w.Rect.gameObject.SetActive(on);
                if (!on) continue;
                var c = list[i];
                w.Rect.anchoredPosition = new Vector2(x0 + i * (CardWidth + CardGap), RefHeight / 2 - CardHeight / 2 - 8);
                var frame = c.Frame.a > 0f ? c.Frame : DefaultFrame;
                if (cardSprite != null)
                {
                    // 그림 카드: 히든이면 히든 그림, 아이템 카드는 등급색을 살짝 곱한다 (진화 카드는 그림 그대로)
                    w.Frame.sprite = c.Hidden && hiddenCardSprite != null ? hiddenCardSprite : cardSprite;
                    w.Frame.color = c.Hidden || frame == DefaultFrame ? Color.white : Color.Lerp(Color.white, frame, CardTintAmount);
                }
                else w.Frame.color = frame;
                w.Preview.sprite = c.Preview != null ? c.Preview : white;
                w.Preview.color = c.Preview != null ? (c.Tint.a > 0f ? c.Tint : Color.white) : (c.Tint.a > 0f ? c.Tint : frame);
                w.Preview.preserveAspect = true;
                w.Badge.text = c.Badge ?? "";
                w.Title.text = c.Title ?? "";
                titles[i] = c.Title ?? "";
                w.Description.text = c.Description ?? "";
                w.Key.text = cardSprite != null ? $"{i + 1}" : $"[{i + 1}]";
            }
            EnsureEventSystem();
            FitToParentCanvas();
            root.SetActive(true);
            shownAt = Time.unscaledTime;
            autoPickAt = shownAt + 0.6f;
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
            Debug.Log($"[ChoiceView] {headerText.text}: {index + 1}번 고름 ({titles[index]})");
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

            var rootRect = NewRect("Root", go.transform);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(RefWidth, RefHeight);
            root = rootRect.gameObject;

            var dim = Box(rootRect, "Dim", new Vector2(-RefWidth, -RefHeight), new Vector2(RefWidth * 3, RefHeight * 3), Dim);
            dim.raycastTarget = true; // 뒤의 화면이 눌리지 않게

            if (bannerSprite != null)
            {
                // 제목 뒤의 띠 (글자보다 먼저 만들어서 뒤에 그린다)
                var banner = Box(rootRect, "HeaderBanner", new Vector2((RefWidth - BannerWidth) / 2, RefHeight / 2 + CardHeight / 2 - 2), new Vector2(BannerWidth, bannerSprite.rect.height), Color.white);
                Skin(banner, bannerSprite);
            }
            headerText = Label(rootRect, "Header", new Vector2(0, RefHeight / 2 + CardHeight / 2 + 2), new Vector2(RefWidth, 16), TextAnchor.MiddleCenter, fontSize + 4, TitleColor);
            var hint = Label(rootRect, "Hint", new Vector2(0, RefHeight / 2 - CardHeight / 2 - 30), new Vector2(RefWidth, 12), TextAnchor.MiddleCenter, fontSize, TextColor);
            hint.text = "카드를 누르거나 숫자 키로 고르세요";

            for (int i = 0; i < MaxCards; i++) cards[i] = BuildCard(rootRect, i);
        }

        CardWidget BuildCard(RectTransform parent, int index)
        {
            var w = new CardWidget();
            w.Rect = NewRect("Card" + index, parent);
            w.Rect.anchorMin = w.Rect.anchorMax = Vector2.zero;
            w.Rect.pivot = Vector2.zero;
            w.Rect.sizeDelta = new Vector2(CardWidth, CardHeight);

            bool art = cardSprite != null;
            w.Frame = Box(w.Rect, "Frame", new Vector2(-2, -2), new Vector2(CardWidth + 4, CardHeight + 4), DefaultFrame);
            Image back;
            if (art)
            {
                // 픽셀랩 카드: 테두리와 바탕이 한 그림이다
                Skin(w.Frame, cardSprite);
                w.Frame.color = Color.white;
                back = w.Frame;
            }
            else
            {
                Box(w.Rect, "Outline", new Vector2(-1, -1), new Vector2(CardWidth + 2, CardHeight + 2), FrameColor);
                back = Box(w.Rect, "Back", Vector2.zero, new Vector2(CardWidth, CardHeight), PanelColor);
            }
            back.raycastTarget = true;
            var button = w.Rect.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.9f, 1f);
            button.colors = colors;
            int captured = index;
            button.onClick.AddListener(() => Choose(captured));

            // 그림 카드는 위쪽 장식과 가장자리 테두리를 피해 내용을 조금 안쪽으로 넣는다
            int top = art ? 6 : 0;      // 위에서 내리는 양
            int side = art ? 22 : 8;    // 설명 글자 좌우 여백 (12/8 NK: 18이면 왼쪽 글자가 카드 안쪽 테두리에 붙어서 22로 늘렸다. TEMP)
            int bottom = art ? 3 : 4;   // 키 번호 높이 (그림 카드는 아래 보석 안에 숫자만 넣는다)
            w.Preview = Box(w.Rect, "Preview", new Vector2((CardWidth - 64) / 2, CardHeight - 74 - top), new Vector2(64, 64), Color.white);
            w.Badge = Label(w.Rect, "Badge", new Vector2(0, CardHeight - 88 - top), new Vector2(CardWidth, 12), TextAnchor.MiddleCenter, fontSize, BadgeColor);
            w.Title = Label(w.Rect, "Title", new Vector2(4, CardHeight - 104 - top), new Vector2(CardWidth - 8, 14), TextAnchor.MiddleCenter, fontSize + 2, TitleColor);
            int descY = art ? 22 : 20;
            w.Description = Label(w.Rect, "Description", new Vector2(side, descY), new Vector2(CardWidth - side * 2, CardHeight - 108 - top - descY), TextAnchor.UpperLeft, fontSize, TextColor);
            w.Description.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 등급·시너지 줄과 이름이 길면 카드 밖으로 넘쳐 잘렸다 (예: "…· 오로라"). 카드 폭 안에서 글자를 조금 줄여 맞춘다.
            FitInWidth(w.Badge);
            FitInWidth(w.Title);
            w.Key = Label(w.Rect, "Key", new Vector2(0, bottom), new Vector2(CardWidth, 12), TextAnchor.MiddleCenter, fontSize, BadgeColor);
            return w;
        }

        // ---- 픽셀랩 그림 (NK 12/2) ----

        /// <summary>TEMP: 제목 띠 폭 (게임 픽셀).</summary>
        const int BannerWidth = 200;
        /// <summary>TEMP: 아이템 카드에 등급색을 얼마나 곱할지 (0이면 그림 그대로).</summary>
        const float CardTintAmount = 0.35f;

        /// <summary>9-slice 그림을 입힌다. 그림 1픽셀이 게임 1픽셀이 되게 맞춘다 (캔버스 1유닛 = 게임 1픽셀).</summary>
        void Skin(Image img, Sprite sprite)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            float reference = scaler != null ? scaler.referencePixelsPerUnit : 100f;
            img.pixelsPerUnitMultiplier = reference / Mathf.Max(1f, sprite.pixelsPerUnit);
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

        static void FitInWidth(Text t)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Max(6, t.fontSize - 3);
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, int size_, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size_;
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
