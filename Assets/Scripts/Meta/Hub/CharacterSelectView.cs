using System;
using AstralKin.GameUI;
using AstralKin.Player;
using AstralKin.Player.NebulaChild;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 캐릭터 선택 창 (12/8 SH ⑨, 시안 '캐릭터 선택').
    /// 마을 출발 포털에서 F를 누르면 연다. 금테 창 안에 카드 4장: 첫 장은 지금 내 캐릭터(전신 그림 + 이름 + "근접"),
    /// 둘째 장은 성운의 아이(12/10 외형 확정, 동작·스킬이 없어서 "준비 중", 고를 수 없음), 나머지 2장은 "???" 잠김. "이 캐릭터로"를 누르면 창을 닫고 판을 시작한다 (HubVillage가 넘겨 준 일).
    /// 열려 있는 동안은 내 캐릭터 조작을 멈춘다. ESC·[Esc] 닫기로 닫는다.
    /// TEMP: 기획서에는 캐릭터가 4명으로만 정해져 있고, 별의 아이 말고 3명은 이름·모습이 미정이라 잠김 카드로 둔다.
    /// 캐릭터를 실제로 바꾸는 일(다른 캐릭터 프리팹으로 갈아 끼우기)은 다른 캐릭터가 생기면 붙인다.
    /// "근접"은 별의 아이의 싸움 방식 (기획서 시너지 '별 = 근접'). 다른 캐릭터의 분류 이름은 미정.
    /// </summary>
    public class CharacterSelectView
    {
        const int WinW = 460, WinH = 262;
        const int CardW = 98, CardH = 150, CardGap = 8;

        readonly MenuKit kit;
        readonly RectTransform root;
        readonly Action onConfirm;
        RectTransform window;
        Image figure;
        Text nameText;
        PlayerMotor lockedMotor;
        int closedFrame = -1;

        /// <summary>창이 열려 있는지.</summary>
        public bool IsOpen => window != null;

        public CharacterSelectView(MenuKit kit, RectTransform root, Action onConfirm)
        {
            this.kit = kit;
            this.root = root;
            this.onConfirm = onConfirm;
        }

        public void Open()
        {
            if (window != null) return;
            MenuKit.EnsureEventSystem();
            Build();
            var motor = PlayerMotor.Local;
            if (motor != null && motor.InputEnabled)
            {
                motor.InputEnabled = false;
                lockedMotor = motor;
            }
            Refresh(motor);
        }

        public void Close()
        {
            if (window == null) return;
            UnityEngine.Object.Destroy(window.parent.gameObject);
            window = null;
            figure = null;
            nameText = null;
            // 같은 프레임에 ESC가 일시정지 메뉴를 열지 않도록 조작은 다음 프레임에 돌려준다.
            closedFrame = Time.frameCount;
        }

        /// <summary>마을이 없어질 때: 창을 닫고 멈춘 조작을 바로 돌려준다.</summary>
        public void Dispose()
        {
            Close();
            if (lockedMotor != null) lockedMotor.InputEnabled = true;
            lockedMotor = null;
        }

        /// <summary>HubVillage.Update에서 매 프레임 부른다.</summary>
        public void Tick()
        {
            if (lockedMotor != null && window == null && Time.frameCount > closedFrame)
            {
                lockedMotor.InputEnabled = true;
                lockedMotor = null;
            }
            if (window == null) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Confirm()
        {
            Close();
            onConfirm?.Invoke();
        }

        // ---------- 만들기 ----------

        void Build()
        {
            var holder = kit.Stretch(root, "CharacterSelect");
            kit.Dim(holder, 0.6f);
            window = kit.Window(holder, "Window", Vector2.zero, new Vector2(WinW, WinH), "캐릭터 선택");
            MenuKit.Center(window, 6);

            var close = kit.Label(window, "Close", new Vector2(WinW - 94, WinH - 22), new Vector2(80, 10), "[Esc] 닫기", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.Gold);
            close.raycastTarget = true;
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.transition = Selectable.Transition.None;
            closeButton.onClick.AddListener(Close);

            for (int i = 0; i < 4; i++)
            {
                var pos = new Vector2(22 + i * (CardW + CardGap), WinH - 40 - CardH);
                Card(window, i, pos, i == 0);
            }
            kit.Button(window, "Confirm", new Vector2((WinW - 120) / 2, 13), new Vector2(120, 21), "이 캐릭터로", Confirm);
        }

        void Card(RectTransform parent, int index, Vector2 pos, bool mine)
        {
            var card = kit.Plate(parent, "Card" + index, pos, new Vector2(CardW, CardH), false);
            // 12/8 SH 장식: 칸 안 별 무늬, 고른 카드는 금테 + 모서리 반짝이, 구분선 양 끝 보석
            var slotPos = new Vector2((CardW - 68) / 2, CardH - 84);
            var slot = kit.FigureFrame(card.transform, "Figure", slotPos, new Vector2(68, 72), mine);
            if (mine)
            {
                figure = kit.Box(slot.transform, "Sprite", new Vector2(2, 2), new Vector2(64, 64), Color.white);
                figure.preserveAspect = false;
                nameText = kit.Label(card.transform, "Name", new Vector2(0, CardH - 104), new Vector2(CardW, 12), "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor, true);
                kit.Label(card.transform, "Kind", new Vector2(0, CardH - 118), new Vector2(CardW, 10), "근접", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
                kit.Label(card.transform, "Picked", new Vector2(0, 12), new Vector2(CardW, 10), "고름", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Cyan);
                kit.CornerSparks(card.transform, slotPos, new Vector2(68, 72));
            }
            else if (index == 1 && NebulaChildArt.Front != null)
            {
                // 성운의 아이: 그림과 이름은 확정, 아직 고를 수 없다 (애니메이션·스킬 작업 뒤에 연다)
                var sprite = NebulaChildArt.Front;
                var art = kit.Box(slot.transform, "Sprite", new Vector2(2, 2), new Vector2(64, 64), Color.white);
                art.preserveAspect = false;
                art.sprite = sprite;
                var rt = art.rectTransform;
                rt.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
                // 첫 카드의 별의 아이 그림(76px, 발이 아래에서 11px)과 발 높이를 맞춘다: 이 그림은 80px에 발이 14px라 3px 내린다.
                rt.anchoredPosition = new Vector2(Mathf.Round((68 - sprite.rect.width) / 2f), -1);
                kit.Label(card.transform, "Name", new Vector2(0, CardH - 104), new Vector2(CardW, 12), NebulaChildArt.DisplayName, TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor, true);
                kit.Label(card.transform, "Kind", new Vector2(0, CardH - 118), new Vector2(CardW, 10), NebulaChildArt.Kind, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
                kit.Label(card.transform, "Soon", new Vector2(0, 12), new Vector2(CardW, 10), "준비 중", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
            }
            else
            {
                kit.Label(slot.transform, "Q", Vector2.zero, new Vector2(68, 72), "?", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText, true);
                kit.Label(card.transform, "Name", new Vector2(0, CardH - 104), new Vector2(CardW, 12), "???", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.DimText, true);
                kit.Label(card.transform, "Kind", new Vector2(0, CardH - 118), new Vector2(CardW, 10), "잠김", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
            }
            kit.Divider(card.transform, "Line", new Vector2(10, 26), CardW - 20);
        }

        void Refresh(PlayerMotor motor)
        {
            if (window == null) return;
            var form = motor != null ? motor.GetComponent<PlayerForm>() : null;
            string charName = form != null && form.Character != null ? form.Character.displayName : "";
            nameText.text = string.IsNullOrEmpty(charName) ? "별의 아이" : charName;

            var sprite = motor != null ? IdleSprite(motor, form) : null;
            figure.enabled = sprite != null;
            if (sprite == null) return;
            figure.sprite = sprite;
            // 1픽셀 = 1픽셀. 칸(64)보다 크면 칸 가운데 아래에 맞춰 넘치게 두고, 칸 밖은 잘리지 않아도 된다 (치비 캔버스 80px).
            var rt = figure.rectTransform;
            rt.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
            rt.anchoredPosition = new Vector2(Mathf.Round((68 - sprite.rect.width) / 2f), 2);
            figure.color = form != null && form.Current != null ? form.Current.tint : Color.white;
        }

        /// <summary>대기 모습(오른쪽 아래 방향) 첫 그림 (캐릭터 정보창과 같은 방식).</summary>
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
    }
}
