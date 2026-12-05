using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 전투 HUD: 체력, 별가루(스타더스트), 대시 충전 수, Q·E 쿨타임, R 궁극기 게이지, 판 안 재화, 보스 체력.
    /// (12/5 NK: 체력바 아래 방어막 칸을 별가루 칸으로 바꿨다. Q·E가 별가루를 쓰고, 모자라서 안 나가면 칸이 깜빡인다.)
    /// 값은 NK의 플레이어 컴포넌트(PlayerHealth, PlayerCombat, PlayerMotor)에서 매 프레임 그대로 읽는다.
    ///
    /// 화면은 게임 내부 해상도(640×360) 기준 픽셀로 배치하고, Pixel Perfect Camera와 같은 정수 배율로 키운다.
    /// 그래서 1366×768에서도 게임 화면(1280×720) 안에 딱 맞게 놓인다.
    /// TEMP: 배치·색·글꼴은 UI 그림이 나오기 전까지 쓰는 임시 모양. 그림 파일 없이 코드로 만든다.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;

        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] int fontSize = 8;

        static readonly Color Back = Hex(0x151342);
        static readonly Color Frame = Hex(0x010407);
        static readonly Color HealthColor = Hex(0xC9695B);
        // TEMP: 별가루 칸 색 (연보라), 모자랄 때 깜빡이는 색 (최종 색은 SH)
        static readonly Color StardustColor = Hex(0xB49CF6);
        static readonly Color StardustShortColor = Hex(0xE0605A);
        static readonly Color DashColor = Hex(0x92E8FA);
        static readonly Color CooldownShade = new Color(0.004f, 0.016f, 0.03f, 0.75f);
        static readonly Color UltColor = Hex(0xF0BE55);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color BossColor = Hex(0xB25654);
        static readonly Color BossShieldColor = Hex(0x92E8FA);

        CanvasScaler scaler;
        Font font;
        Sprite white;

        Image healthFill, stardustFill;
        Text healthText, stardustText, dashText, currencyText, noticeText;
        Image[] dashPips = new Image[0];
        Image dashRecharge;
        Slot qSlot, eSlot, rSlot;
        GameObject bossGroup;
        Image bossFill;
        Text bossName;

        PlayerMotor motor;
        PlayerHealth health;
        PlayerCombat combat;
        PlayerCombat hookedCombat;
        float shortFlashUntil = -1f;
        PlayerCombat.SkillSlot shortSlot;

        /// <summary>TEMP: 별가루가 모자랄 때 깜빡이는 시간 (초).</summary>
        const float ShortFlashSeconds = 0.45f;

        class Slot
        {
            public Image Fill;
            public Image Frame;
            public Text Value;
        }

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "HudWhite";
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

            // 게임 화면(640×360)과 같은 크기의 판을 화면 가운데에 둔다.
            var root = NewRect("Root", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);

            // 왼쪽 위: 체력, 별가루, 대시
            healthFill = Bar(root, "Health", new Vector2(10, RefHeight - 18), new Vector2(100, 8), HealthColor);
            healthText = Label(root, "HealthText", new Vector2(114, RefHeight - 20), new Vector2(80, 12), TextAnchor.MiddleLeft);
            stardustFill = Bar(root, "Stardust", new Vector2(10, RefHeight - 26), new Vector2(100, 5), StardustColor);
            stardustText = Label(root, "StardustText", new Vector2(114, RefHeight - 30), new Vector2(120, 12), TextAnchor.MiddleLeft);
            dashText = Label(root, "DashText", new Vector2(32, RefHeight - 42), new Vector2(40, 12), TextAnchor.MiddleLeft);

            // 오른쪽 위: 재화
            currencyText = Label(root, "CurrencyText", new Vector2(RefWidth - 110, RefHeight - 20), new Vector2(100, 12), TextAnchor.MiddleRight);

            // 위 가운데, 지도 안내 글 아래: 잠깐 뜨는 알림 (Notice)
            noticeText = Label(root, "NoticeText", new Vector2(RefWidth / 2 - 200, RefHeight - 46), new Vector2(400, 12), TextAnchor.MiddleCenter);
            noticeText.color = UltColor;

            // 아래 가운데: Q, E, R
            // 테스트 기획(이어진 방): 화면 아래 가운데에는 아래쪽 문이 와서, 스킬 칸은 왼쪽 아래로 옮겼다 (TEMP 자리)
            qSlot = SkillSlot(root, "Q", new Vector2(12, 10), CooldownShade, true);
            eSlot = SkillSlot(root, "E", new Vector2(44, 10), CooldownShade, true);
            rSlot = SkillSlot(root, "R", new Vector2(76, 10), UltColor, false);

            // 아래 가운데, 스킬 칸 위: 보스 체력 (보스가 있을 때만)
            var boss = NewRect("Boss", root);
            boss.anchorMin = boss.anchorMax = Vector2.zero;
            boss.pivot = Vector2.zero;
            boss.sizeDelta = new Vector2(RefWidth, RefHeight);
            bossFill = Bar(boss, "BossHealth", new Vector2(RefWidth / 2 - 120, 46), new Vector2(240, 6), BossColor);
            bossName = Label(boss, "BossName", new Vector2(RefWidth / 2 - 120, 54), new Vector2(240, 12), TextAnchor.MiddleCenter);
            bossGroup = boss.gameObject;
            bossGroup.SetActive(false);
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
            bossName.text = boss.IsInvulnerable ? boss.DisplayName + " (보호막)" : boss.DisplayName;
        }

        void LateUpdate()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            int scale = pixelCamera != null ? Mathf.Max(1, pixelCamera.pixelRatio) : 1;
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;

            UpdateBoss();
            noticeText.text = AstralKin.Shared.Notice.Active ? AstralKin.Shared.Notice.Text : "";
            if (!Bind()) return;
            var cfg = motor.Config;

            healthFill.fillAmount = Ratio(health.Health, health.MaxHealth);
            healthText.text = $"{Mathf.CeilToInt(health.Health)}/{Mathf.CeilToInt(health.MaxHealth)}";
            UpdateStardust(cfg);

            UpdateDash(motor.DashCharges, cfg.dashCharges, motor.DashRechargeProgress);

            UpdateCooldown(qSlot, combat.QCooldownLeft, cfg.qCooldown);
            UpdateCooldown(eSlot, combat.ECooldownLeft, cfg.eCooldown);
            ShowCostIfShort(qSlot, combat.QCooldownLeft, cfg.qStardustCost, PlayerCombat.SkillSlot.Q);
            ShowCostIfShort(eSlot, combat.ECooldownLeft, cfg.eStardustCost, PlayerCombat.SkillSlot.E);

            rSlot.Fill.fillAmount = Ratio(combat.UltGauge, combat.UltGaugeMax);
            rSlot.Value.text = combat.UltReady ? "R!" : $"{Mathf.FloorToInt(combat.UltGauge)}";
            rSlot.Frame.color = combat.UltReady ? UltColor : Frame;

            currencyText.text = $"재화 {RunCurrency.Amount}";
        }

        bool Bind()
        {
            if (motor == PlayerMotor.Local && motor != null) return health != null && combat != null;
            motor = PlayerMotor.Local;
            if (motor == null) return false;
            health = motor.GetComponent<PlayerHealth>();
            combat = motor.GetComponent<PlayerCombat>();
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
            if (hookedCombat != null) hookedCombat.StardustShort -= OnStardustShort;
        }

        void OnStardustShort(PlayerCombat.SkillSlot slot)
        {
            shortFlashUntil = Time.unscaledTime + ShortFlashSeconds;
            shortSlot = slot;
        }

        /// <summary>별가루 칸: 지금/최대. 모자라서 스킬이 안 나갔으면 잠깐 붉게 깜빡인다.</summary>
        void UpdateStardust(PlayerConfig cfg)
        {
            stardustFill.fillAmount = Ratio(combat.Stardust, combat.StardustMax);
            bool flashing = Time.unscaledTime < shortFlashUntil;
            bool blinkOn = flashing && Mathf.FloorToInt((shortFlashUntil - Time.unscaledTime) * 12f) % 2 == 0;
            stardustFill.color = blinkOn ? StardustShortColor : StardustColor;
            string text = $"별가루 {Mathf.FloorToInt(combat.Stardust)}/{Mathf.CeilToInt(combat.StardustMax)}";
            if (flashing)
            {
                float cost = shortSlot == PlayerCombat.SkillSlot.Q ? cfg.qStardustCost : cfg.eStardustCost;
                text += $" (부족: {cost:0} 필요)";
            }
            stardustText.text = text;
            stardustText.color = flashing ? StardustShortColor : TextColor;
        }

        /// <summary>쿨타임이 아닌데 별가루가 모자라면 스킬 칸에 드는 양을 붉게 보여 준다.</summary>
        void ShowCostIfShort(Slot slot, float cooldownLeft, float cost, PlayerCombat.SkillSlot which)
        {
            bool shortNow = cooldownLeft <= 0f && cost > 0f && combat.Stardust < cost;
            if (shortNow) slot.Value.text = $"{cost:0}";
            slot.Value.color = shortNow ? StardustShortColor : TextColor;
            slot.Frame.color = shortNow && Time.unscaledTime < shortFlashUntil && shortSlot == which ? StardustShortColor : Frame;
        }

        void UpdateDash(int charges, int max, float rechargeProgress)
        {
            if (dashPips.Length != max) BuildDashPips(max);
            for (int i = 0; i < dashPips.Length; i++)
                dashPips[i].color = i < charges ? DashColor : Back;
            bool recharging = charges < max;
            dashRecharge.gameObject.SetActive(recharging);
            if (recharging)
            {
                var rt = dashRecharge.rectTransform;
                rt.anchoredPosition = new Vector2(10 + charges * 10, RefHeight - 38);
                dashRecharge.fillAmount = Mathf.Clamp01(rechargeProgress);
            }
            dashText.text = $"{charges}/{max}";
        }

        void BuildDashPips(int max)
        {
            foreach (var p in dashPips) if (p != null) Destroy(p.gameObject);
            if (dashRecharge != null) Destroy(dashRecharge.gameObject);
            var root = (RectTransform)transform.GetChild(0);
            dashPips = new Image[max];
            for (int i = 0; i < max; i++)
                dashPips[i] = Box(root, "DashPip" + i, new Vector2(10 + i * 10, RefHeight - 38), new Vector2(8, 4), Back);
            dashRecharge = Box(root, "DashRecharge", new Vector2(10, RefHeight - 38), new Vector2(8, 4), DashColor * 0.6f);
            dashRecharge.type = Image.Type.Filled;
            dashRecharge.fillMethod = Image.FillMethod.Horizontal;
            // 숫자는 칸 오른쪽에 둔다 (칸과 겹치지 않게).
            dashText.rectTransform.anchoredPosition = new Vector2(10 + max * 10 + 2, RefHeight - 42);
        }

        static void UpdateCooldown(Slot slot, float left, float total)
        {
            slot.Fill.fillAmount = total > 0f ? Mathf.Clamp01(left / total) : 0f;
            slot.Value.text = left > 0f ? left.ToString("0.0") : "";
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

        Image Bar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            Box(parent, name + "Frame", pos - Vector2.one, size + Vector2.one * 2, Frame);
            Box(parent, name + "Back", pos, size, Back);
            var fill = Box(parent, name + "Fill", pos, size, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            return fill;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = TextColor;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Frame;
            shadow.effectDistance = new Vector2(1, -1);
            return t;
        }

        Slot SkillSlot(RectTransform parent, string key, Vector2 pos, Color fillColor, bool shadeFromTop)
        {
            var size = new Vector2(24, 24);
            var slot = new Slot();
            slot.Frame = Box(parent, key + "Frame", pos - Vector2.one, size + Vector2.one * 2, Frame);
            Box(parent, key + "Back", pos, size, Back);
            slot.Fill = Box(parent, key + "Fill", pos, size, fillColor);
            slot.Fill.type = Image.Type.Filled;
            slot.Fill.fillMethod = Image.FillMethod.Vertical;
            // 쿨타임은 위에서부터 줄어드는 그림자, R은 아래에서부터 차오르는 게이지.
            slot.Fill.fillOrigin = shadeFromTop ? (int)Image.OriginVertical.Top : (int)Image.OriginVertical.Bottom;
            var keyLabel = Label(parent, key + "Key", pos + new Vector2(2, 14), new Vector2(10, 10), TextAnchor.MiddleLeft);
            keyLabel.text = key;
            slot.Value = Label(parent, key + "Value", pos + new Vector2(0, 2), new Vector2(24, 10), TextAnchor.MiddleCenter);
            return slot;
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
