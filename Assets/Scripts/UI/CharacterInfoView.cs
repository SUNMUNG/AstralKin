using AstralKin.Inventory;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 캐릭터 정보창 (12/8 NK 요청 "내 캐릭터 정보창 UI를 픽셀랩으로", 질문 답 "새 캐릭터 정보창 만들기").
    /// C로 열고 닫는다 (열려 있을 때 ESC로도 닫는다). 판 안·마을 어디서나 열린다. 열려 있어도 게임은 멈추지 않는다.
    /// - 위: 전신 그림(대기 모습), 형태 이름, 캐릭터·단계, 체력·별가루 막대
    /// - 가운데: 능력치 두 줄 (물리·마법 공격력, 공격 속도, 치명타 확률·피해, 피해 증폭, 스킬 대기 / 받는 피해 감소, 이동 속도, 흡혈, 체력 재생, 행운, 대시, 별가루 재생)
    /// - 아래: 켜진 시너지와 단계, 진화의 돌, 판 재화
    /// 창 틀은 픽셀랩으로 만든 그림(Art/UI/CharacterInfo/Resources/UI_CharInfo_Window_TEMP, 9-slice)을 쓰고, 그림이 없으면 코드 도형으로 그린다.
    /// HUD와 같은 방식(게임 화면 640×360 픽셀 기준, Pixel Perfect Camera와 같은 정수 배율)으로 코드에서 uGUI를 만든다.
    /// 값은 이 PC의 플레이어 컴포넌트에서 열려 있는 동안 매 프레임 읽는다.
    /// TEMP: 배치·색·보이는 능력치 목록은 느낌 보기용. 최종 UI 그림은 SH.
    /// 12/8 SH: 창·그림 칸·구분선을 메뉴와 같은 금빛 장식(금테 창 + 리본 제목, 주황 테 칸, 점선)으로 바꿨다. 금빛 그림이 없으면 예전 모양.
    /// </summary>
    public class CharacterInfoView : MonoBehaviour
    {
        const int RefWidth = 640;
        const int RefHeight = 360;
        const int WinW = 232, WinH = 300;
        const int WinX = (RefWidth - WinW) / 2, WinY = (RefHeight - WinH) / 2;

        static readonly Color Ink = Hex(0x010421);
        static readonly Color Back = Hex(0x151342);
        static readonly Color Slot2 = Hex(0x2A2760);
        static readonly Color Gold = Hex(0xF0BE55);
        static readonly Color TextColor = Hex(0xF6FDFD);
        static readonly Color Dim = Hex(0xA094C7);
        static readonly Color Cyan = Hex(0x92E8FA);
        static readonly Color HealthColor = Hex(0xC9695B);
        static readonly Color HealthBack = Hex(0x3E0E27);
        static readonly Color StardustColor = Hex(0xB49CF6);

        static CharacterInfoView instance;

        CanvasScaler scaler;
        PixelPerfectCamera pixelCamera;
        Sprite white;
        MenuKit kit;
        GameObject window;
        Image figure, healthFill, stardustFill;
        Image synergyIcon;
        float footerX;
        Text formText, subText, healthText, stardustText, statsLeft, statsRight, footerText;
        bool open;

        /// <summary>정보창이 열려 있는지.</summary>
        public static bool IsOpen => instance != null && instance.open;

        /// <summary>정보창을 열거나 닫는다 (시험·다른 화면에서 쓰기).</summary>
        public static void SetOpen(bool value)
        {
            if (instance != null) instance.open = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("CharacterInfoView (캐릭터 정보창)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CharacterInfoView>();
        }

        Text hint;

        void Awake()
        {
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "CharInfoWhite";
            kit = new MenuKit();
            Build();
            window.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            var motor = PlayerMotor.Local;
            if (kb != null)
            {
                if (KeyBindings.Pressed(KeyBindings.GameAction.CharacterInfo) && motor != null) open = !open;
                else if (open && kb.escapeKey.wasPressedThisFrame) open = false;
            }
            if (motor == null) open = false;
            if (window.activeSelf != open)
            {
                window.SetActive(open);
                // 12/9: 열 때마다 지금 키로 안내 글을 쓴다 (옵션에서 바꿀 수 있다)
                if (open && hint != null) hint.text = $"[{KeyBindings.ShortName(KeyBindings.GameAction.CharacterInfo)}] 닫기";
            }
            if (!open) return;

            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
            float scale = AstralKin.Rooms.ScreenFit.UiScale; // 12/12: ê²ì íë©´ê³¼ ê°ì ë°°ì¨ (ì ì²´ íë©´ì ê½ ì±ì°ë©´ ì ìê° ìë ì ìë¤)
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;
            Refresh(motor);
        }

        // ---------- 값 채우기 ----------

        void Refresh(PlayerMotor motor)
        {
            var health = motor.GetComponent<PlayerHealth>();
            var combat = motor.GetComponent<PlayerCombat>();
            var form = motor.GetComponent<PlayerForm>();
            var inventory = motor.GetComponent<PlayerInventory>();
            var b = motor.Bonuses;
            var cfg = motor.Config;

            // 그림·이름
            var sprite = IdleSprite(motor, form);
            if (sprite == null)
            {
                var sr = motor.GetComponentInChildren<SpriteRenderer>();
                sprite = sr != null ? sr.sprite : null;
            }
            figure.sprite = sprite;
            figure.enabled = sprite != null;
            if (sprite != null) figure.rectTransform.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
            figure.color = form != null && form.Current != null ? form.Current.tint : Color.white;
            string formName = form != null && form.Current != null && !string.IsNullOrEmpty(form.Current.displayName) ? form.Current.displayName : "";
            string charName = form != null && form.Character != null ? form.Character.displayName : "";
            formText.text = string.IsNullOrEmpty(formName) ? charName : formName;
            subText.text = (string.IsNullOrEmpty(charName) ? "" : charName + " · ") + (form != null ? $"{form.Tier}단" : "");

            // 막대
            if (health != null)
            {
                MenuKit.SetBar(healthFill, Ratio(health.Health, health.MaxHealth));
                healthText.text = $"체력 {Mathf.CeilToInt(health.Health)} / {Mathf.CeilToInt(health.MaxHealth)}";
            }
            if (combat != null)
            {
                MenuKit.SetBar(stardustFill, Ratio(combat.Stardust, combat.StardustMax));
                stardustText.text = $"별가루 {Mathf.FloorToInt(combat.Stardust)} / {Mathf.CeilToInt(combat.StardustMax)}";
            }

            // 능력치 (왼쪽: 공격, 오른쪽: 생존·움직임)
            float atkSpeed = b.AttackSpeedPercent + b.TempAttackSpeedPercent + b.MetaTempAttackSpeedPercent;
            float amp = b.DamageAmpPercent + b.TempDamageAmpPercent + b.SynergyDamageAmpPercent;
            float guard = Mathf.Min(80f, b.DamageReductionPercent + b.TempDamageTakenReductionPercent + b.SynergyDamageTakenReductionPercent);
            float move = b.MoveSpeedPercent + b.TempMoveSpeedPercent + b.SynergyMoveSpeedPercent;
            float lifesteal = b.LifestealPercent + b.TempLifestealPercent;
            float dustRegen = cfg != null ? cfg.stardustRegen * (1f + b.StardustRegenPercent / 100f) : 0f;
            statsLeft.text =
                $"물리 공격력  {b.PhysicalAttack * b.PhysicalMultiplier:0.#}\n" +
                $"마법 공격력  {b.MagicAttack * b.MagicMultiplier:0.#}\n" +
                $"공격 속도  {Signed(atkSpeed)}%\n" +
                $"치명타 확률  {b.CritChancePercent:0.#}%\n" +
                $"치명타 피해  ×{b.TotalCritMultiplier:0.##}\n" +
                $"피해 증폭  {Signed(amp)}%\n" +
                $"스킬 대기  -{b.SkillCooldownReductionPercent:0.#}%";
            statsRight.text =
                $"받는 피해  -{guard:0.#}%\n" +
                $"이동 속도  {Signed(move)}%\n" +
                $"흡혈  {lifesteal:0.#}%\n" +
                $"체력 재생  5초에 {b.HealthRegenPer5s:0.#}\n" +
                $"행운  {b.Luck:0.#}\n" +
                $"대시  {motor.MaxDashCharges}회\n" +
                $"별가루 재생  초당 {dustRegen:0.#}";

            // 아래: 시너지, 진화의 돌, 재화
            string synergy = "켜진 시너지 없음";
            Sprite icon = null;
            if (inventory != null)
            {
                int active = inventory.Orbit.ActiveSynergy;
                if (active >= 0 && active < SynergyEffects.Names.Length)
                {
                    int tier = inventory.Orbit.SynergyTier(active);
                    if (tier > 0)
                    {
                        synergy = $"{SynergyEffects.Names[active]} 시너지 {tier}단";
                        icon = kit.Art != null ? kit.Art.SynergyIcon(active) : null;
                    }
                }
            }
            int stones = inventory != null ? inventory.EvolutionStones : 0;
            footerText.text = $"{synergy}\n진화의 돌 {stones}개 · 재화 {RunCurrency.Amount:#,0}";
            // 아이콘이 있으면 두 줄 모두 15px 민다 (첫 줄 앞에 아이콘, 둘째 줄도 줄을 맞춘다)
            synergyIcon.sprite = icon;
            synergyIcon.enabled = icon != null;
            var fp = footerText.rectTransform.anchoredPosition;
            footerText.rectTransform.anchoredPosition = new Vector2(footerX + (icon != null ? 15 : 0), fp.y);
        }

        static string Signed(float v) => v >= 0f ? $"+{v:0.#}" : $"{v:0.#}";

        /// <summary>대기 모습(오른쪽 아래 방향) 첫 그림. HUD 얼굴과 같은 그림을 자르지 않고 통째로 쓴다 (1픽셀 = 1픽셀).</summary>
        static Sprite IdleSprite(PlayerMotor motor, PlayerForm f)
        {
            var anim = motor.GetComponentInChildren<DirectionalSpriteAnimator>();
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

        static float Ratio(float v, float max) => max > 0f ? Mathf.Clamp01(v / max) : 0f;

        // ---------- 만들기 ----------

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 210; // HUD(100)·인벤토리(200) 위
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            var root = NewRect("Root", transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);
            window = root.gameObject;

            // 창 틀: 금빛 창 (12/8 SH). 없으면 픽셀랩 그림 (9-slice), 그것도 없으면 코드 도형
            bool goldWindow = kit.Art != null && kit.Art.window != null;
            var art = goldWindow ? null : Resources.Load<Sprite>("UI_CharInfo_Window_TEMP");
            if (goldWindow) kit.Window(root, "Window", new Vector2(WinX, WinY), new Vector2(WinW, WinH), "캐릭터 정보");
            else if (art != null)
            {
                var frame = Box(root, "Window", new Vector2(WinX, WinY), new Vector2(WinW, WinH), Color.white);
                frame.sprite = art;
                frame.type = art.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                // 그림 1픽셀 = 게임 1픽셀로 테두리를 그린다 (안 그러면 PPU 32 그림의 테두리가 약 3배로 두꺼워진다)
                frame.pixelsPerUnitMultiplier = scaler.referencePixelsPerUnit / Mathf.Max(1f, art.pixelsPerUnit);
            }
            else
            {
                Box(root, "WindowEdge", new Vector2(WinX - 1, WinY - 1), new Vector2(WinW + 2, WinH + 2), Gold);
                Box(root, "WindowBack", new Vector2(WinX, WinY), new Vector2(WinW, WinH), Back);
            }

            float x = WinX + 18, top = WinY + WinH - 18;
            var title = Label(root, "Title", new Vector2(x, top - 12), new Vector2(WinW - 36, 12), TextAnchor.MiddleLeft, UiFont.Body, true);
            title.text = goldWindow ? "" : "캐릭터 정보"; // 금빛 창은 리본이 제목
            title.color = Gold;
            hint = Label(root, "Hint", new Vector2(x, top - 12), new Vector2(WinW - 36, 12), TextAnchor.MiddleRight, UiFont.Small);
            hint.text = "[C] 닫기";
            hint.color = goldWindow ? Gold : Dim;

            // 그림 칸 (84×84, 그림은 원래 크기로 가운데에 두고 칸 밖은 자른다) + 이름·막대
            float figY = top - 104;
            // 12/8 SH 장식: 금테 칸 + 안쪽 별 무늬 + 모서리 반짝이
            if (goldWindow) kit.FigureFrame(root, "FigureSlot", new Vector2(x - 1, figY - 1), new Vector2(86, 86), true);
            else
            {
                Box(root, "FigureEdge", new Vector2(x - 1, figY - 1), new Vector2(86, 86), Ink);
                Box(root, "FigureBack", new Vector2(x, figY), new Vector2(84, 84), Slot2);
            }
            var holder = Box(root, "FigureHolder", new Vector2(x, figY), new Vector2(84, 84), new Color(0, 0, 0, 0));
            holder.gameObject.AddComponent<RectMask2D>();
            figure = Box(holder.rectTransform, "Figure", Vector2.zero, new Vector2(84, 84), Color.white);
            figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            figure.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            figure.rectTransform.anchoredPosition = Vector2.zero;
            figure.enabled = false;
            if (goldWindow) kit.CornerSparks(root, new Vector2(x - 1, figY - 1), new Vector2(86, 86));

            float nx = x + 92, nw = WinW - 36 - 92;
            formText = Label(root, "Form", new Vector2(nx, figY + 68), new Vector2(nw, 14), TextAnchor.MiddleLeft, UiFont.Body, true);
            formText.color = Gold;
            subText = Label(root, "Sub", new Vector2(nx, figY + 55), new Vector2(nw, 12), TextAnchor.MiddleLeft, UiFont.Small);
            subText.color = Dim;
            healthText = Label(root, "HealthText", new Vector2(nx, figY + 38), new Vector2(nw, 11), TextAnchor.MiddleLeft, UiFont.Small);
            healthFill = goldWindow
                ? kit.Bar(root, "Health", new Vector2(nx - 1, figY + 28), new Vector2(nw + 2, 9), MenuKit.HealthFill, MenuKit.HealthTop, MenuKit.HealthBack)
                : Bar(root, "Health", new Vector2(nx, figY + 29), new Vector2(nw, 7), HealthColor, HealthBack);
            stardustText = Label(root, "StardustText", new Vector2(nx, figY + 14), new Vector2(nw, 11), TextAnchor.MiddleLeft, UiFont.Small);
            stardustFill = goldWindow
                ? kit.Bar(root, "Stardust", new Vector2(nx - 1, figY + 5), new Vector2(nw + 2, 7), MenuKit.DustFill, MenuKit.DustTop, MenuKit.Navy)
                : Bar(root, "Stardust", new Vector2(nx, figY + 6), new Vector2(nw, 5), StardustColor, Slot2);

            // 능력치
            float statTop = figY - 8;
            var head = Label(root, "StatsTitle", new Vector2(x, statTop - 11), new Vector2(WinW - 36, 11), TextAnchor.MiddleLeft, UiFont.Small);
            head.text = "능력치";
            head.color = goldWindow ? Gold : Cyan;
            if (goldWindow) kit.Divider(root, "StatsLine", new Vector2(x, statTop - 14), WinW - 36);
            else Box(root, "StatsLine", new Vector2(x, statTop - 14), new Vector2(WinW - 36, 1), Dim * 0.6f);
            float colW = (WinW - 36) / 2f;
            statsLeft = Label(root, "StatsLeft", new Vector2(x, statTop - 108), new Vector2(colW - 2, 90), TextAnchor.UpperLeft, UiFont.Small);
            statsRight = Label(root, "StatsRight", new Vector2(x + colW + 2, statTop - 108), new Vector2(colW - 2, 90), TextAnchor.UpperLeft, UiFont.Small);
            statsLeft.lineSpacing = statsRight.lineSpacing = 1.1f;

            // 아래
            if (goldWindow) kit.Divider(root, "FooterLine", new Vector2(x, WinY + 46), WinW - 36);
            else Box(root, "FooterLine", new Vector2(x, WinY + 46), new Vector2(WinW - 36, 1), Dim * 0.6f);
            footerText = Label(root, "Footer", new Vector2(x, WinY + 18), new Vector2(WinW - 36, 26), TextAnchor.UpperLeft, UiFont.Small);
            // 12/8 SH 장식: 켜진 시너지 아이콘 (첫 줄 앞, 켜지면 글을 오른쪽으로 민다)
            synergyIcon = Box(root, "SynergyIcon", new Vector2(x, WinY + 32), new Vector2(12, 12), Color.white);
            synergyIcon.enabled = false;
            footerX = x;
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

        Image Bar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Color back)
        {
            Box(parent, name + "Frame", pos - Vector2.one, size + Vector2.one * 2, Ink);
            Box(parent, name + "Back", pos, size, back);
            var fill = Box(parent, name + "Fill", pos, size, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            return fill;
        }

        Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, TextAnchor anchor, int fontSize, bool bold = false)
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
            rt.gameObject.AddComponent<PixelOutline>().color = Ink;
            return t;
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
