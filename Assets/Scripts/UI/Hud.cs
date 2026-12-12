using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 전투 HUD, 시안 D "파티 카드" (12/7 사용자 선택, 시안 페이지 artifact 8jSm9QLtXZxykA6LmZFAnU).
    ///  - 왼쪽 위: 내 카드 (얼굴, 형태 이름, 단계, 체력·별가루, 대시) + 그 아래 동료 카드 (얼굴, 이름, 체력)
    ///    (12/5 NK: 체력 아래 방어막 줄을 별가루(스타더스트) 줄로 바꿨다. Q·E가 별가루를 쓰고, 모자라서 안 나가면 줄이 깜빡인다.)
    ///  - 동료 머리 위: 이름과 작은 체력 줄
    ///  - 오른쪽 아래: Q·E·R 큰 칸 (키 배지, 쿨타임 숫자, 쓸 수 있으면 금색 테두리). 소모품 칸은 그 위 (OrbitInventoryView)
    ///  - 오른쪽 위: 지도 (MapView), 그 왼쪽에 판 정보 글과 재화
    ///  - 아래 가운데: 보스 체력 (보스가 있을 때만)
    /// 값은 NK의 플레이어 컴포넌트(PlayerHealth, PlayerCombat, PlayerMotor, PlayerForm)에서 매 프레임 그대로 읽는다.
    ///
    /// 화면은 게임 내부 해상도(640×360) 기준 픽셀로 배치하고, Pixel Perfect Camera와 같은 정수 배율로 키운다.
    /// 글꼴은 Galmuri (UiFont). 판·칸은 그림 파일 없이 코드로 만든다.
    /// TEMP: 얼굴은 캐릭터 대기 그림에서 머리 부분을 잘라 쓴다 (얼굴 그림이 나오면 교체).
    /// 12/8 SH: 배치는 D 그대로, 판·칸만 메뉴와 같은 '금빛 장식'(금테 작은 판, 주황·금 칸 테, 금 키 표, 보스 이름 리본)으로 바꿨다.
    /// 글씨는 12px·10px만 쓴다 (체력 숫자가 막대 안에 들어가게 막대를 11px로 키움).
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int MaxAllies = 3;
        const int FaceBig = 34;   // 내 얼굴 칸: 그림 1px = HUD 1px (늘리지 않는다)
        const int FaceSmall = 20; // 동료 얼굴 칸

        [SerializeField] PixelPerfectCamera pixelCamera;

        static readonly Color Ink = Hex(0x010421);
        static readonly Color Back = Hex(0x151342);
        static readonly Color PanelFill = new Color32(0x15, 0x13, 0x42, 214);
        static readonly Color AllyFill = new Color32(0x15, 0x13, 0x42, 176);
        static readonly Color Line = Hex(0xE59936);       // 12/8: 칸 테두리 = 금빛 장식의 주황
        static readonly Color SlotBack = Hex(0x06072C);
        static readonly Color Slot2 = Hex(0x2A2760);
        static readonly Color HealthColor = Hex(0xC9695B);
        static readonly Color HealthBack = Hex(0x3E0E27);
        // TEMP: 별가루 줄 색 (연보라), 모자랄 때 깜빡이는 색 (최종 색은 SH)
        static readonly Color StardustColor = Hex(0xB49CF6);
        static readonly Color StardustShortColor = Hex(0xE0605A);
        static readonly Color DashColor = Hex(0x92E8FA);
        static readonly Color CooldownShade = new Color(0.004f, 0.016f, 0.13f, 0.72f);
        static readonly Color UltShade = new Color(0.004f, 0.016f, 0.13f, 0.66f);
        static readonly Color Gold = Hex(0xF0BE55);
        static readonly Color ReadyEdge = Hex(0xF2D768);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Dim = Hex(0xA094C7);
        static readonly Color AllyColor = Hex(0xC683ED);
        static readonly Color DownColor = Hex(0xE07E6C);
        static readonly Color DownBar = Hex(0x525994);
        static readonly Color BossColor = Hex(0xB25654);
        static readonly Color BossShieldColor = Hex(0x92E8FA);

        CanvasScaler scaler;
        RectTransform root, plates, mine;
        CanvasGroup hudGroup;
        Sprite white;
        MenuKit kit;
        Image noticePlate, bossRibbon;
        MenuKit.Chip currencyChip;
        HudFeel feel; // 체력바 흰 덩어리·재화 판 톡 (GameFeel 9·11번)
        string bossRibbonText;
        RectTransform bossRect;

        // 내 카드
        Image portrait, healthFill, stardustFill;
        Text nameText, tierText, healthText, stardustText, noticeText;
        Image[] dashPips = new Image[0];
        Image dashRecharge;
        Slot qSlot, eSlot, rSlot;
        GameObject bossGroup;
        Image bossFill;
        Text bossName;

        PlayerMotor motor;
        PlayerHealth health;
        PlayerCombat combat;
        PlayerForm form;
        DirectionalSpriteAnimator animator;
        PlayerCombat hookedCombat;
        float shortFlashUntil = -1f;
        PlayerCombat.SkillSlot shortSlot;

        /// <summary>TEMP: 별가루가 모자랄 때 깜빡이는 시간 (초).</summary>
        const float ShortFlashSeconds = 0.45f;

        // 동료
        readonly AllyCard[] allyCards = new AllyCard[MaxAllies];
        readonly List<Ally> allies = new List<Ally>();
        float nextAllyScan;
        ulong nextLocalOrder = 1000; // 네트워크 없는 동료(시험용)의 정렬 순서

        static readonly Dictionary<(Sprite, int), Sprite> portraitCache = new Dictionary<(Sprite, int), Sprite>();

        class Slot
        {
            public Image Shade;
            public Image[] Edge;
            public Image Icon;
            public Image UltBar;
            public Text Value;
            // 키 배지 (12/9: 옵션에서 키를 바꾸면 글자와 폭을 다시 맞춘다)
            public Image BadgeFrame, Badge;
            public Text Key;
            public KeyBindings.GameAction Action;
        }

        class AllyCard
        {
            public GameObject Root;
            public Image Portrait, Fill;
            public Text Name;
        }

        class Ally
        {
            public PlayerMotor Motor;
            public PlayerNetwork Net;
            public PlayerHealth Health;
            public PlayerForm Form;
            public DirectionalSpriteAnimator Animator;
            public SpriteRenderer Body;
            public ulong Order;
            public RectTransform Plate;
            public Image PlateFill;
            public Text PlateName;
        }

        /// <summary>Q·E·R 칸에 스킬 아이콘을 그린다. null이면 그 칸은 아이콘 없이 둔다.</summary>
        public void SetSkillIcons(Sprite q, Sprite e, Sprite r)
        {
            SetIcon(qSlot, q);
            SetIcon(eSlot, e);
            SetIcon(rSlot, r);
        }

        static void SetIcon(Slot slot, Sprite sprite)
        {
            if (slot == null || slot.Icon == null || slot.Icon.sprite == sprite) return;
            slot.Icon.sprite = sprite;
            slot.Icon.enabled = sprite != null;
        }

        void Awake()
        {
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "HudWhite";
            kit = new MenuKit();
            Build();
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            // 옵션 '접근성 > HUD 진하기' (12/9): HUD 전체를 옅게 할 수 있다. 클릭은 그대로 받는다.
            hudGroup = gameObject.AddComponent<CanvasGroup>();

            // 게임 화면(640×360)과 같은 크기의 판을 화면 가운데에 둔다.
            root = NewRect("Root", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);

            // 동료 머리 위 이름표 (판 가운데 기준 좌표). 다른 HUD보다 뒤에 그린다.
            plates = NewRect("Nameplates", root);
            plates.anchorMin = plates.anchorMax = new Vector2(0.5f, 0.5f);
            plates.sizeDelta = Vector2.zero;

            // 내 카드·스킬·재화: 내 캐릭터가 생기기 전(접속 화면 등)에는 숨긴다
            mine = NewRect("Mine", root);
            mine.anchorMin = mine.anchorMax = Vector2.zero;
            mine.pivot = Vector2.zero;
            mine.sizeDelta = new Vector2(RefWidth, RefHeight);

            BuildMyCard();
            for (int i = 0; i < MaxAllies; i++) allyCards[i] = BuildAllyCard(i);

            // 오른쪽 위, 지도 왼쪽 셋째 줄: 재화 (첫째·둘째 줄은 MapView의 판 정보와 안내)
            // 12/8 SH: 재화 판 (금테 판 + 픽셀랩 동전 아이콘 + 숫자). 오른쪽 끝을 지도 판 왼쪽에 맞춘다
            currencyChip = kit.CurrencyChip(mine, "Currency", RefWidth - 96, RefHeight - 54, true, kit.Art != null ? kit.Art.coinIcon : null, Gold);
            feel = new HudFeel(healthFill, currencyChip != null && currencyChip.Back != null ? currencyChip.Back.rectTransform : null);

            // 위 가운데: 잠깐 뜨는 알림 (Notice). 글 길이에 맞춘 금테 알림판 위에 쓴다.
            noticePlate = kit.Toast(root, "NoticePlate", new Vector2(RefWidth / 2 - 60, RefHeight - 50), new Vector2(120, 20));
            noticePlate.gameObject.SetActive(false);
            noticeText = Label(root, "NoticeText", new Vector2(RefWidth / 2 - 150, RefHeight - 46), new Vector2(300, 12), TextAnchor.MiddleCenter, UiFont.Body);
            noticeText.color = Hex(0xF2D768);

            // 오른쪽 아래: Q, E, R (34×34, 32px 아이콘을 늘리지 않고 1px 안쪽에 그린다)
            qSlot = SkillSlot(mine, "Q", new Vector2(RefWidth - 118, 10), false);
            eSlot = SkillSlot(mine, "E", new Vector2(RefWidth - 80, 10), false);
            rSlot = SkillSlot(mine, "R", new Vector2(RefWidth - 42, 10), true);
            qSlot.Action = KeyBindings.GameAction.SkillQ;
            eSlot.Action = KeyBindings.GameAction.SkillE;
            rSlot.Action = KeyBindings.GameAction.Ult;
            RefreshKeyBadges();
            KeyBindings.Changed += RefreshKeyBadges;

            // 아래 가운데: 보스 체력 (보스가 있을 때만)
            var boss = NewRect("Boss", root);
            boss.anchorMin = boss.anchorMax = Vector2.zero;
            boss.pivot = Vector2.zero;
            boss.sizeDelta = new Vector2(RefWidth, RefHeight);
            // 금테 막대 (잉크 1 + 금 1 + 아래 주황 1) + 위에 이름 리본
            const int bossW = 300;
            Box(boss, "BossGold", new Vector2(RefWidth / 2 - bossW / 2 - 2, 16), new Vector2(bossW + 4, 11), Gold);
            Box(boss, "BossGoldBottom", new Vector2(RefWidth / 2 - bossW / 2 - 1, 16), new Vector2(bossW + 2, 1), Hex(0xE59936));
            bossFill = Bar(boss, "BossHealth", new Vector2(RefWidth / 2 - bossW / 2, 19), new Vector2(bossW, 5), BossColor, HealthBack);
            bossName = Label(boss, "BossName", new Vector2(RefWidth / 2 - 150, 34), new Vector2(300, 12), TextAnchor.MiddleCenter, UiFont.Small);
            bossName.color = Hex(0xF2D768);
            bossRect = boss;
            bossGroup = boss.gameObject;
            bossGroup.SetActive(false);
        }

        void BuildMyCard()
        {
            // 판 150×46, 화면 왼쪽 위 6px 안쪽
            var p = new Vector2(6, RefHeight - 52);
            Panel(mine, "MyCard", p, new Vector2(150, 46), PanelFill);
            // 얼굴: 금테 칸 36×36 + 안쪽 별 무늬 + 모서리 반짝이 (12/8 SH 장식)
            bool gold = kit.Art != null && kit.Art.slotOn != null;
            if (gold) kit.FigureFrame(mine, "PortraitFrame", p + new Vector2(4, 4), new Vector2(36, 36), true);
            else
            {
                Box(mine, "PortraitEdge", p + new Vector2(4, 4), new Vector2(36, 36), Gold);
                Box(mine, "PortraitBack", p + new Vector2(5, 5), new Vector2(34, 34), Slot2);
            }
            portrait = Box(mine, "Portrait", p + new Vector2(5, 5), new Vector2(FaceBig, FaceBig), Color.white);
            portrait.enabled = false;
            if (gold) kit.CornerSparks(mine, p + new Vector2(4, 4), new Vector2(36, 36));

            // 이름 앞 금빛 보석
            if (gold) kit.Deco(mine, "NameGem", p + new Vector2(48, 38), kit.Art.gem, Gold);
            nameText = Label(mine, "Name", p + new Vector2(gold ? 53 : 45, 32), new Vector2(72, 12), TextAnchor.MiddleLeft, UiFont.Small);
            nameText.color = Gold;
            tierText = Label(mine, "Tier", p + new Vector2(110, 32), new Vector2(36, 12), TextAnchor.MiddleRight, UiFont.Small);
            tierText.color = Gold;

            // 체력 막대: 위 1px 밝은 줄이 있는 금빛 장식 막대 (정보창·결과와 같은 막대)
            healthFill = gold
                ? kit.Bar(mine, "Health", p + new Vector2(44, 17), new Vector2(102, 13), MenuKit.HealthFill, MenuKit.HealthTop, HealthBack)
                : Bar(mine, "Health", p + new Vector2(45, 18), new Vector2(100, 11), HealthColor, HealthBack);
            healthText = Label(mine, "HealthText", p + new Vector2(45, 18), new Vector2(100, 11), TextAnchor.MiddleCenter, UiFont.Small);
            stardustFill = Bar(mine, "Stardust", p + new Vector2(45, 12), new Vector2(100, 3), StardustColor, Slot2);
            // 별가루 숫자: 대시 칸 줄의 오른쪽 (대시 칸은 왼쪽부터 13px씩)
            stardustText = Label(mine, "StardustText", p + new Vector2(85, 1), new Vector2(60, 10), TextAnchor.MiddleRight, UiFont.Small);
            stardustText.color = Dim;
        }

        AllyCard BuildAllyCard(int index)
        {
            var card = new AllyCard();
            var holder = NewRect("Ally" + index, root);
            holder.anchorMin = holder.anchorMax = Vector2.zero;
            holder.pivot = Vector2.zero;
            holder.sizeDelta = new Vector2(RefWidth, RefHeight);
            card.Root = holder.gameObject;
            var p = new Vector2(6, RefHeight - 82 - index * 28);
            Panel(holder, "Card", p, new Vector2(112, 24), AllyFill, false);
            Box(holder, "PortraitEdge", p + new Vector2(2, 1), new Vector2(FaceSmall + 2, FaceSmall + 2), AllyColor);
            Box(holder, "PortraitBack", p + new Vector2(3, 2), new Vector2(FaceSmall, FaceSmall), Slot2);
            card.Portrait = Box(holder, "Portrait", p + new Vector2(3, 2), new Vector2(FaceSmall, FaceSmall), Color.white);
            card.Portrait.enabled = false;
            card.Name = Label(holder, "Name", p + new Vector2(26, 11), new Vector2(84, 12), TextAnchor.MiddleLeft, UiFont.Small);
            card.Name.color = AllyColor;
            card.Fill = Bar(holder, "Health", p + new Vector2(26, 5), new Vector2(80, 4), HealthColor, HealthBack);
            card.Root.SetActive(false);
            return card;
        }

        /// <summary>살아 있는 보스가 있으면 이름과 체력 막대를 보여 준다. 보호막 중에는 막대 색이 바뀐다.</summary>
        void UpdateBoss()
        {
            Enemy boss = null;
            foreach (var e in Enemy.Alive)
                if (e != null && e.IsBoss && !e.IsDead) { boss = e; break; }
            bossGroup.SetActive(boss != null);
            if (boss == null) return;
            bossFill.fillAmount = Ratio(boss.Health, boss.MaxHealth);
            bossFill.color = boss.IsInvulnerable ? BossShieldColor : BossColor;
            string label = boss.IsInvulnerable ? boss.DisplayName + " (보호막)" : boss.DisplayName;
            if (label != bossRibbonText)
            {
                // 이름이 바뀔 때만 리본을 다시 만든다 (글 길이에 맞춘 폭)
                bossRibbonText = label;
                if (bossRibbon != null) Destroy(bossRibbon.gameObject);
                bossRibbon = kit.Ribbon(bossRect, "BossRibbon", RefWidth / 2f, 29, label, true, Hex(0xF2D768));
                bossName.text = "";
            }
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            float scale = AstralKin.Rooms.ScreenFit.UiScale; // 12/12: ê²ì íë©´ê³¼ ê°ì ë°°ì¨ (ì ì²´ íë©´ì ê½ ì±ì°ë©´ ì ìê° ìë ì ìë¤)
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;
            if (hudGroup != null && !Mathf.Approximately(hudGroup.alpha, GameSettings.HudOpacity)) hudGroup.alpha = GameSettings.HudOpacity;

            UpdateBoss();
            string notice = AstralKin.Shared.Notice.Active ? AstralKin.Shared.Notice.Text : "";
            if (noticeText.text != notice)
            {
                noticeText.text = notice;
                bool on = !string.IsNullOrEmpty(notice);
                noticePlate.gameObject.SetActive(on);
                if (on)
                {
                    float w = Mathf.Ceil(noticeText.preferredWidth) + 24;
                    noticePlate.rectTransform.anchoredPosition = new Vector2(Mathf.Round(RefWidth / 2f - w / 2f), RefHeight - 50);
                    noticePlate.rectTransform.sizeDelta = new Vector2(w, 20);
                }
            }
            currencyChip.Set($"{RunCurrency.Amount:#,0}");
            // 12/10 마을 미니맵이 커져서(112×64) 마을에서는 재화 판을 그 지도 판 왼쪽에 붙인다. 던전에서는 원래 자리 (던전 미니맵 왼쪽)
            float hubMapLeft = AstralKin.Meta.HubMinimap.MiniLeft;
            currencyChip.MoveAnchorX(hubMapLeft > 0f ? hubMapLeft - 4f : RefWidth - 96);
            UpdateAllies();
            bool bound = Bind();
            if (mine.gameObject.activeSelf != bound) mine.gameObject.SetActive(bound);
            if (!bound)
            {
                feel?.Tick(-1f, false, RunCurrency.Amount);
                return;
            }
            var cfg = motor.Config;

            MenuKit.SetBar(healthFill, Ratio(health.Health, health.MaxHealth));
            feel?.Tick(Ratio(health.Health, health.MaxHealth), health.IsDown, RunCurrency.Amount);
            healthText.text = $"{Mathf.CeilToInt(health.Health)} / {Mathf.CeilToInt(health.MaxHealth)}";
            UpdateStardust(cfg);

            nameText.text = FormName(form);
            tierText.text = form != null ? $"{form.Tier}단" : "";
            SetPortrait(portrait, animator, form, FaceBig);

            UpdateDash(motor.DashCharges, cfg.dashCharges, motor.DashRechargeProgress);

            UpdateCooldown(qSlot, combat.QCooldownLeft, cfg.qCooldown);
            UpdateCooldown(eSlot, combat.ECooldownLeft, cfg.eCooldown);
            ShowCostIfShort(qSlot, combat.QCooldownLeft, cfg.qStardustCost, PlayerCombat.SkillSlot.Q);
            ShowCostIfShort(eSlot, combat.ECooldownLeft, cfg.eStardustCost, PlayerCombat.SkillSlot.E);

            // R: 아이콘을 덮은 그림자가 아래에서부터 걷히고, 칸 아래 금색 줄이 찬다. 다 차면 금색 테두리 + '!'.
            float ult = Ratio(combat.UltGauge, combat.UltGaugeMax);
            rSlot.Shade.fillAmount = combat.UltReady ? 0f : 1f - ult;
            rSlot.UltBar.fillAmount = ult;
            rSlot.Value.text = combat.UltReady ? "!" : "";
            SetEdge(rSlot.Edge, combat.UltReady ? Gold : Line);
        }

        bool Bind()
        {
            if (motor == PlayerMotor.Local && motor != null) return health != null && combat != null;
            motor = PlayerMotor.Local;
            if (motor == null) return false;
            health = motor.GetComponent<PlayerHealth>();
            combat = motor.GetComponent<PlayerCombat>();
            form = motor.GetComponent<PlayerForm>();
            animator = motor.GetComponentInChildren<DirectionalSpriteAnimator>();
            if (hookedCombat != combat)
            {
                if (hookedCombat != null) hookedCombat.StardustShort -= OnStardustShort;
                hookedCombat = combat;
                if (hookedCombat != null) hookedCombat.StardustShort += OnStardustShort;
            }
            return health != null && combat != null;
        }

        void OnDestroy()
        {
            KeyBindings.Changed -= RefreshKeyBadges;
            if (hookedCombat != null) hookedCombat.StardustShort -= OnStardustShort;
        }

        void OnStardustShort(PlayerCombat.SkillSlot slot)
        {
            shortFlashUntil = Time.unscaledTime + ShortFlashSeconds;
            shortSlot = slot;
        }

        /// <summary>별가루 줄과 숫자. 모자라서 Q·E가 안 나갔으면 잠깐 붉게 깜빡이고 드는 양을 보여 준다.</summary>
        void UpdateStardust(PlayerConfig cfg)
        {
            stardustFill.fillAmount = Ratio(combat.Stardust, combat.StardustMax);
            bool flashing = Time.unscaledTime < shortFlashUntil;
            bool blinkOn = flashing && Mathf.FloorToInt((shortFlashUntil - Time.unscaledTime) * 12f) % 2 == 0;
            stardustFill.color = blinkOn ? StardustShortColor : StardustColor;
            if (flashing)
            {
                float cost = shortSlot == PlayerCombat.SkillSlot.Q ? cfg.qStardustCost : cfg.eStardustCost;
                stardustText.text = $"별가루 부족 {cost:0}";
                stardustText.color = StardustShortColor;
            }
            else
            {
                stardustText.text = $"별가루 {Mathf.FloorToInt(combat.Stardust)}";
                stardustText.color = Dim;
            }
        }

        /// <summary>쿨타임이 아닌데 별가루가 모자라면 스킬 칸에 드는 양을 붉게 보여 준다.</summary>
        void ShowCostIfShort(Slot slot, float cooldownLeft, float cost, PlayerCombat.SkillSlot which)
        {
            bool shortNow = cooldownLeft <= 0f && cost > 0f && combat.Stardust < cost;
            slot.Value.color = shortNow ? StardustShortColor : TextColor;
            if (!shortNow) return;
            slot.Value.text = $"{cost:0}";
            SetEdge(slot.Edge, Time.unscaledTime < shortFlashUntil && shortSlot == which ? StardustShortColor : Line);
        }

        static string FormName(PlayerForm f)
        {
            if (f == null) return "";
            if (f.Current != null && !string.IsNullOrEmpty(f.Current.displayName)) return f.Current.displayName;
            return f.Character != null ? f.Character.displayName : "";
        }

        // ---- 동료 ----

        void UpdateAllies()
        {
            if (Time.unscaledTime >= nextAllyScan)
            {
                nextAllyScan = Time.unscaledTime + 0.5f;
                ScanAllies();
            }
            for (int i = 0; i < MaxAllies; i++)
            {
                var card = allyCards[i];
                var a = i < allies.Count ? allies[i] : null;
                card.Root.SetActive(a != null);
                if (a == null) continue;
                bool down = a.Health != null && a.Health.IsDown;
                float hp = a.Health != null ? Ratio(a.Health.Health, a.Health.MaxHealth) : 0f;
                // 12/10 NK: 핑과 맞춰 볼 수 있게 이름(스팀 이름, 없으면 실제 자리 P1~P4)과 자리 색을 쓴다.
                // 예전에는 들어온 순서로 P2부터 붙여서 참가자 화면에서는 방장도 P2로 보였다.
                string tag = a.Net != null ? a.Net.NameTag : $"P{i + 2}";
                Color tint = a.Net != null ? a.Net.SlotColor : AllyColor;
                card.Name.text = down ? tag + " 쓰러짐" : AllyLabel(a, tag);
                card.Name.color = down ? DownColor : tint;
                card.Fill.fillAmount = hp;
                card.Fill.color = down ? DownBar : HealthColor;
                SetPortrait(card.Portrait, a.Animator, a.Form, FaceSmall);
                UpdatePlate(a, tag, hp, down, tint);
            }
        }

        static string AllyLabel(Ally a, string tag)
        {
            string name = FormName(a.Form);
            return string.IsNullOrEmpty(name) ? tag : $"{tag} {name}";
        }

        void ScanAllies()
        {
            var found = FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None);
            // 사라진 동료 정리
            for (int i = allies.Count - 1; i >= 0; i--)
            {
                var a = allies[i];
                if (a.Motor != null && a.Motor != PlayerMotor.Local && a.Motor.isActiveAndEnabled) continue;
                if (a.Plate != null) Destroy(a.Plate.gameObject);
                allies.RemoveAt(i);
            }
            foreach (var m in found)
            {
                if (m == null || m == PlayerMotor.Local || !m.isActiveAndEnabled) continue;
                if (allies.Exists(a => a.Motor == m)) continue;
                var net = m.GetComponent<Unity.Netcode.NetworkObject>();
                var a2 = new Ally
                {
                    Motor = m,
                    Net = m.GetComponent<PlayerNetwork>(),
                    Health = m.GetComponent<PlayerHealth>(),
                    Form = m.GetComponent<PlayerForm>(),
                    Animator = m.GetComponentInChildren<DirectionalSpriteAnimator>(),
                    Body = m.GetComponentInChildren<SpriteRenderer>(),
                    Order = net != null ? net.OwnerClientId : nextLocalOrder++,
                };
                BuildPlate(a2);
                allies.Add(a2);
            }
            allies.Sort((x, y) => x.Order.CompareTo(y.Order));
            // 4인 기준 동료 3명까지만 카드와 이름표를 보여 준다
            for (int i = 0; i < allies.Count; i++)
                if (allies[i].Plate != null) allies[i].Plate.gameObject.SetActive(i < MaxAllies);
        }

        void BuildPlate(Ally a)
        {
            var rt = NewRect("Plate", plates);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(80, 16);
            a.Plate = rt;
            a.PlateName = Label(rt, "Name", new Vector2(0, 4), new Vector2(80, 12), TextAnchor.MiddleCenter, UiFont.Small);
            a.PlateName.color = AllyColor;
            a.PlateFill = Bar(rt, "Health", new Vector2(28, 1), new Vector2(24, 2), HealthColor, HealthBack);
        }

        void UpdatePlate(Ally a, string label, float hp, bool down, Color tint)
        {
            if (a.Plate == null) return;
            var cam = Camera.main;
            if (cam == null || a.Motor == null) { a.Plate.gameObject.SetActive(false); return; }
            float top = a.Body != null ? a.Body.bounds.max.y : a.Motor.transform.position.y + 1.5f;
            var world = new Vector3(a.Motor.transform.position.x, top, 0f);
            var screen = cam.WorldToScreenPoint(world);
            bool visible = screen.z >= 0f;
            a.Plate.gameObject.SetActive(visible);
            if (!visible) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(plates, screen, null, out var local);
            a.Plate.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y) + 1f);
            a.PlateName.text = label;
            a.PlateName.color = down ? DownColor : tint;
            a.PlateFill.fillAmount = hp;
            a.PlateFill.color = down ? DownBar : HealthColor;
        }

        // ---- 얼굴 ----

        /// <summary>TEMP: 대기(오른쪽 아래 방향) 그림에서 머리 부분을 정사각형으로 잘라 얼굴로 쓴다.</summary>
        static void SetPortrait(Image target, DirectionalSpriteAnimator anim, PlayerForm f, int side)
        {
            var src = PortraitSource(anim, f);
            var face = src != null ? Crop(src, side) : null;
            if (target.sprite != face) target.sprite = face;
            target.enabled = face != null;
            target.color = f != null && f.Current != null ? f.Current.tint : Color.white;
        }

        static Sprite PortraitSource(DirectionalSpriteAnimator anim, PlayerForm f)
        {
            var set = anim != null && anim.AnimSet != null ? anim.AnimSet : f != null && f.Current != null ? f.Current.animSet : null;
            if (set == null) return null;
            var idle = set.Find(PlayerAction.Idle);
            if (idle != null)
            {
                var frames = idle.Get(Dir5.SE);
                if (frames != null && frames.Length > 0 && frames[0] != null) return frames[0];
            }
            return set.Rotation(Dir5.SE) ?? set.Rotation(Dir5.S);
        }

        /// <summary>
        /// 칸 크기(side)와 같은 픽셀 수로 잘라 1:1로 그린다 (늘리면 HUD의 다른 부분보다 뭉툭해진다).
        /// 76~80px 캔버스의 키 54px 치비 기준: 큰 칸(34)은 머리와 어깨, 작은 칸(20)은 얼굴만.
        /// </summary>
        static Sprite Crop(Sprite src, int side)
        {
            if (portraitCache.TryGetValue((src, side), out var cached) && cached != null) return cached;
            Rect r;
            try { r = src.textureRect; }
            catch (System.Exception) { r = src.rect; } // 촘촘하게 묶인 아틀라스 그림은 textureRect가 없다
            float s = Mathf.Min(side, r.width, r.height);
            float topFrac = side >= 30 ? 0.13f : 0.2f;
            float x = Mathf.Round(r.x + r.width / 2f - s / 2f + (side >= 30 ? 0f : 1f));
            float y = Mathf.Round(r.y + r.height - r.height * topFrac - s);
            var rect = new Rect(x, Mathf.Max(r.y, y), s, s);
            var face = Sprite.Create(src.texture, rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            face.name = src.name + "_Face_TEMP";
            portraitCache[(src, side)] = face;
            return face;
        }

        // ---- 대시·스킬 ----

        void UpdateDash(int charges, int max, float rechargeProgress)
        {
            if (dashPips.Length != max) BuildDashPips(max);
            for (int i = 0; i < dashPips.Length; i++)
                dashPips[i].color = i < charges ? DashColor : Hex(0x3A3971);
            bool recharging = charges < max;
            dashRecharge.gameObject.SetActive(recharging);
            if (recharging)
            {
                dashRecharge.rectTransform.anchoredPosition = DashPipPos(charges);
                dashRecharge.fillAmount = Mathf.Clamp01(rechargeProgress);
            }
        }

        static Vector2 DashPipPos(int i) => new Vector2(6 + 45 + i * 13, RefHeight - 52 + 5);

        void BuildDashPips(int max)
        {
            foreach (var p in dashPips) if (p != null) Destroy(p.transform.parent.gameObject);
            if (dashRecharge != null) Destroy(dashRecharge.gameObject);
            // 판 중에 만드는 칸도 Root(게임 화면 판) 아래에 둔다.
            dashPips = new Image[max];
            for (int i = 0; i < max; i++)
            {
                var holder = NewRect("DashPip" + i, mine);
                holder.anchorMin = holder.anchorMax = Vector2.zero;
                holder.pivot = Vector2.zero;
                holder.sizeDelta = new Vector2(RefWidth, RefHeight);
                Box(holder, "Frame", DashPipPos(i) - Vector2.one, new Vector2(12, 5), Ink);
                dashPips[i] = Box(holder, "Fill", DashPipPos(i), new Vector2(10, 3), Hex(0x3A3971));
            }
            dashRecharge = Box(mine, "DashRecharge", DashPipPos(0), new Vector2(10, 3), DashColor * 0.6f);
            dashRecharge.type = Image.Type.Filled;
            dashRecharge.fillMethod = Image.FillMethod.Horizontal;
        }

        static void UpdateCooldown(Slot slot, float left, float total)
        {
            slot.Shade.fillAmount = total > 0f ? Mathf.Clamp01(left / total) : 0f;
            // 1초 이상은 올림한 정수, 1초 미만만 소수 한 자리
            slot.Value.text = left <= 0f ? "" : left >= 1f ? Mathf.CeilToInt(left).ToString() : left.ToString("0.0");
            SetEdge(slot.Edge, left <= 0f ? ReadyEdge : Line);
        }

        static float Ratio(float v, float max) => max > 0f ? Mathf.Clamp01(v / max) : 0f;

        // ---- 만들기 도우미 ----

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>왼쪽 아래 기준 위치(게임 픽셀)에 상자를 놓는다.</summary>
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

        /// <summary>1px 테두리만 그린다 (네 변).</summary>
        Image[] Edge(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color) => new[]
        {
            Box(parent, name + "B", pos, new Vector2(size.x, 1), color),
            Box(parent, name + "T", pos + new Vector2(0, size.y - 1), new Vector2(size.x, 1), color),
            Box(parent, name + "L", pos + new Vector2(0, 1), new Vector2(1, size.y - 2), color),
            Box(parent, name + "R", pos + new Vector2(size.x - 1, 1), new Vector2(1, size.y - 2), color),
        };

        static void SetEdge(Image[] sides, Color color)
        {
            foreach (var s in sides) if (s.color != color) s.color = color;
        }

        /// <summary>금테 작은 판 (12/8 금빛 장식). pos·size는 안쪽 판 기준이고 바깥 잉크 1px는 그 밖에 그린다.</summary>
        void Panel(RectTransform parent, string name, Vector2 pos, Vector2 size, Color fill, bool gems = true)
        {
            kit.Plate(parent, name, pos - Vector2.one, size + Vector2.one * 2, gems);
        }

        Image Bar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Color back)
        {
            Box(parent, name + "Frame", pos - Vector2.one, size + Vector2.one * 2, Ink);
            Box(parent, name + "Back", pos, size, back);
            var fill = Box(parent, name + "Fill", pos, size, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            return fill;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, int fontSize, bool bold = false, bool outline = true)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UiFont.For(fontSize, bold);
            t.fontSize = fontSize;
            t.color = TextColor;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (outline) rt.gameObject.AddComponent<PixelOutline>().color = Ink;
            return t;
        }

        /// <summary>Q·E·R 칸의 키 배지를 지금 키로 다시 쓴다. "Spc"처럼 긴 글자면 배지를 오른쪽으로 넓힌다.</summary>
        void RefreshKeyBadges()
        {
            foreach (var slot in new[] { qSlot, eSlot, rSlot })
            {
                if (slot == null || slot.Key == null) continue;
                slot.Key.text = KeyBindings.ShortName(slot.Action);
                float w = Mathf.Max(9f, Mathf.Ceil(slot.Key.preferredWidth) + 2f);
                slot.Badge.rectTransform.sizeDelta = new Vector2(w, 10);
                slot.BadgeFrame.rectTransform.sizeDelta = new Vector2(w + 2, 12);
                slot.Key.rectTransform.sizeDelta = new Vector2(w, 12);
            }
        }

        Slot SkillSlot(RectTransform parent, string key, Vector2 pos, bool ult)
        {
            var size = new Vector2(34, 34);
            var slot = new Slot();
            Box(parent, key + "Frame", pos - Vector2.one, size + Vector2.one * 2, Ink);
            Box(parent, key + "Back", pos, size, SlotBack);
            slot.Icon = Box(parent, key + "Icon", pos + Vector2.one, new Vector2(32, 32), Color.white);
            slot.Icon.sprite = null;
            slot.Icon.enabled = false;
            // 쿨타임은 위에서부터 줄어드는 그림자. R은 안 찬 만큼 위쪽을 덮는 그림자.
            slot.Shade = Box(parent, key + "Shade", pos, size, ult ? UltShade : CooldownShade);
            slot.Shade.type = Image.Type.Filled;
            slot.Shade.fillMethod = Image.FillMethod.Vertical;
            slot.Shade.fillOrigin = (int)Image.OriginVertical.Top;
            slot.Shade.fillAmount = 0f;
            if (ult)
            {
                slot.UltBar = Box(parent, key + "Gauge", pos, new Vector2(size.x, 2), Gold);
                slot.UltBar.type = Image.Type.Filled;
                slot.UltBar.fillMethod = Image.FillMethod.Horizontal;
            }
            slot.Edge = Edge(parent, key + "Edge", pos, size, Line);
            // 키 배지: 칸 왼쪽 위 모서리의 흰 상자
            slot.BadgeFrame = Box(parent, key + "BadgeFrame", pos + new Vector2(-2, size.y - 9), new Vector2(11, 12), Ink);
            slot.Badge = Box(parent, key + "Badge", pos + new Vector2(-1, size.y - 8), new Vector2(9, 10), Gold);
            var keyLabel = Label(parent, key + "Key", pos + new Vector2(-1, size.y - 9), new Vector2(9, 12), TextAnchor.MiddleCenter, UiFont.Small, false, false);
            keyLabel.color = Ink;
            keyLabel.text = key;
            slot.Key = keyLabel;
            slot.Value = Label(parent, key + "Value", pos, size, TextAnchor.MiddleCenter, UiFont.Body, true);
            return slot;
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
