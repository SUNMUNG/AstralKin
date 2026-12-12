using System;
using AstralKin.GameUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AstralKin.Player
{
    /// <summary>
    /// 조작 키 바꾸기 (12/9 NK). 게임 조작마다 키 하나(키보드 키 또는 마우스 버튼)를 정하고 PlayerPrefs에 저장한다.
    /// 플레이어 입력(PlayerInputReader)과 창 여는 키(인벤토리·캐릭터 정보·지도·별빛 나무), 상호작용(F)이 여기를 읽는다.
    /// 옵션 창의 '조작 키' 칸에서 바꾼다. 이미 다른 조작이 쓰는 키를 고르면 두 조작의 키를 맞바꾼다.
    /// 고정(바꿀 수 없음): 조준(마우스 위치), 메뉴(Esc), 시험용 키(F1 치트, F5 아이템), 창 안의 고르기 키(상점·선택지 1~4, 타이틀 W/S/Enter).
    /// </summary>
    public static class KeyBindings
    {
        /// <summary>바꿀 수 있는 조작. 저장할 때 이름(문자열)을 쓰므로 순서를 바꿔도 저장값은 그대로다. 이름은 바꾸지 않는다.</summary>
        public enum GameAction
        {
            MoveUp, MoveDown, MoveLeft, MoveRight,
            Attack, Heavy, Dash,
            SkillQ, SkillE, Ult,
            Interact,
            Consumable1, Consumable2, Consumable3, Consumable4,
            Inventory, CharacterInfo, Map, MetaTree,
            Ping,
        }

        /// <summary>키 하나: 키보드 키 또는 마우스 버튼(0 왼쪽, 1 오른쪽, 2 휠, 3 뒤로, 4 앞으로).</summary>
        public readonly struct Binding : IEquatable<Binding>
        {
            public readonly Key Key;
            public readonly int MouseButton; // -1 = 키보드

            Binding(Key key, int mouseButton) { Key = key; MouseButton = mouseButton; }

            public static Binding Keyboard(Key key) => new Binding(key, -1);
            public static Binding Mouse(int button) => new Binding(Key.None, button);

            public bool IsMouse => MouseButton >= 0;
            public bool IsNone => !IsMouse && Key == Key.None;

            public bool Equals(Binding o) => Key == o.Key && MouseButton == o.MouseButton;
            public override bool Equals(object obj) => obj is Binding b && Equals(b);
            public override int GetHashCode() => ((int)Key * 397) ^ MouseButton;

            public string Save() => IsMouse ? "m:" + MouseButton : "k:" + Key;

            public static bool TryLoad(string s, out Binding b)
            {
                b = default;
                if (string.IsNullOrEmpty(s) || s.Length < 3) return false;
                string v = s.Substring(2);
                if (s.StartsWith("m:") && int.TryParse(v, out int m) && m >= 0 && m <= 4) { b = Mouse(m); return true; }
                if (s.StartsWith("k:") && Enum.TryParse(v, out Key k) && k != Key.None) { b = Keyboard(k); return true; }
                return false;
            }
        }

        const string Prefix = "AstralKin.Key.";

        public static readonly GameAction[] All = (GameAction[])Enum.GetValues(typeof(GameAction));

        static readonly Binding[] current = new Binding[All.Length];
        static bool loaded;

        /// <summary>키가 바뀌면 부른다 (HUD·안내판의 키 글자를 다시 쓴다).</summary>
        public static event Action Changed;

        /// <summary>옵션 창이 새 키를 기다리는 중. 이 동안(과 끝난 그 프레임)에는 게임 조작이 눌리지 않은 것으로 본다.</summary>
        public static bool Capturing => capturing || Time.frameCount == captureEndFrame;
        static bool capturing;
        static int captureEndFrame = -1;

        public static Binding Default(GameAction a)
        {
            switch (a)
            {
                case GameAction.MoveUp: return Binding.Keyboard(Key.W);
                case GameAction.MoveDown: return Binding.Keyboard(Key.S);
                case GameAction.MoveLeft: return Binding.Keyboard(Key.A);
                case GameAction.MoveRight: return Binding.Keyboard(Key.D);
                case GameAction.Attack: return Binding.Mouse(0);
                case GameAction.Heavy: return Binding.Mouse(1);
                case GameAction.Dash: return Binding.Keyboard(Key.Space);
                case GameAction.SkillQ: return Binding.Keyboard(Key.Q);
                case GameAction.SkillE: return Binding.Keyboard(Key.E);
                case GameAction.Ult: return Binding.Keyboard(Key.R);
                case GameAction.Interact: return Binding.Keyboard(Key.F);
                case GameAction.Consumable1: return Binding.Keyboard(Key.Digit1);
                case GameAction.Consumable2: return Binding.Keyboard(Key.Digit2);
                case GameAction.Consumable3: return Binding.Keyboard(Key.Digit3);
                case GameAction.Consumable4: return Binding.Keyboard(Key.Digit4);
                case GameAction.Inventory: return Binding.Keyboard(Key.Tab);
                case GameAction.CharacterInfo: return Binding.Keyboard(Key.C);
                case GameAction.Map: return Binding.Keyboard(Key.M);
                case GameAction.MetaTree: return Binding.Keyboard(Key.F2);
                case GameAction.Ping: return Binding.Mouse(2);
            }
            return default;
        }

        /// <summary>옵션 창에 보이는 조작 이름.</summary>
        public static string ActionName(GameAction a)
        {
            switch (a)
            {
                case GameAction.MoveUp: return "위로 이동";
                case GameAction.MoveDown: return "아래로 이동";
                case GameAction.MoveLeft: return "왼쪽 이동";
                case GameAction.MoveRight: return "오른쪽 이동";
                case GameAction.Attack: return "기본 공격";
                case GameAction.Heavy: return "강공격";
                case GameAction.Dash: return "대시";
                case GameAction.SkillQ: return "스킬 1";
                case GameAction.SkillE: return "스킬 2";
                case GameAction.Ult: return "궁극기";
                case GameAction.Interact: return "상호작용";
                case GameAction.Consumable1: return "소모품 1";
                case GameAction.Consumable2: return "소모품 2";
                case GameAction.Consumable3: return "소모품 3";
                case GameAction.Consumable4: return "소모품 4";
                case GameAction.Inventory: return "인벤토리";
                case GameAction.CharacterInfo: return "캐릭터 정보";
                case GameAction.Map: return "큰 지도";
                case GameAction.MetaTree: return "별빛 나무";
                case GameAction.Ping: return "핑 찍기";
            }
            return a.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadOnStart()
        {
            loaded = false;
            capturing = false;
            captureEndFrame = -1;
            Load();
        }

        static void EnsureLoaded()
        {
            if (!loaded) Load();
        }

        public static void Load()
        {
            loaded = true;
            foreach (var a in All)
            {
                var d = Default(a);
                current[(int)a] = Binding.TryLoad(PlayerPrefs.GetString(Prefix + a, ""), out var b) && !IsReserved(b) ? b : d;
            }
        }

        public static Binding Get(GameAction a)
        {
            EnsureLoaded();
            return current[(int)a];
        }

        /// <summary>
        /// 조작 a의 키를 b로 바꾼다. 다른 조작이 b를 쓰고 있으면 그 조작에 a의 예전 키를 준다.
        /// 맞바꾼 조작을 swapped로 돌려준다 (없으면 false).
        /// </summary>
        public static bool Set(GameAction a, Binding b, out GameAction swapped)
        {
            EnsureLoaded();
            swapped = a;
            bool didSwap = false;
            var old = current[(int)a];
            if (old.Equals(b)) return false;
            foreach (var other in All)
            {
                if (other == a || !current[(int)other].Equals(b)) continue;
                current[(int)other] = old;
                PlayerPrefs.SetString(Prefix + other, old.Save());
                swapped = other;
                didSwap = true;
            }
            current[(int)a] = b;
            PlayerPrefs.SetString(Prefix + a, b.Save());
            PlayerPrefs.Save();
            Changed?.Invoke();
            return didSwap;
        }

        /// <summary>모든 키를 처음 값으로 되돌린다.</summary>
        public static void ResetAll()
        {
            foreach (var a in All)
            {
                current[(int)a] = Default(a);
                PlayerPrefs.DeleteKey(Prefix + a);
            }
            loaded = true;
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // ---- 읽기 ----

        static ButtonControl Control(Binding b)
        {
            if (b.IsMouse)
            {
                var m = UnityEngine.InputSystem.Mouse.current;
                if (m == null) return null;
                switch (b.MouseButton)
                {
                    case 0: return m.leftButton;
                    case 1: return m.rightButton;
                    case 2: return m.middleButton;
                    case 3: return m.backButton;
                    case 4: return m.forwardButton;
                }
                return null;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || b.Key == Key.None) return null;
            return kb[b.Key];
        }

        /// <summary>
        /// 이야기 컷신·대화가 떠 있는 동안 켜진다 (12/12 스토리, StoryView). 켜져 있으면 조작 키를 모두 안 눌린 것으로 친다
        /// (컷신을 넘기는 키가 공격·인벤토리·지도 같은 다른 기능을 건드리지 않게). 컷신 화면만 PressedRaw로 직접 읽는다.
        /// </summary>
        public static bool Blocked;

        /// <summary>Blocked를 무시하고 읽는다 (이야기 화면이 '다음' 키를 읽을 때만 쓴다).</summary>
        public static bool PressedRaw(GameAction a)
        {
            if (Capturing) return false;
            var c = Control(Get(a));
            return c != null && c.wasPressedThisFrame;
        }

        /// <summary>이번 프레임에 눌렀다.</summary>
        public static bool Pressed(GameAction a)
        {
            if (Capturing || Blocked) return false;
            var c = Control(Get(a));
            return c != null && c.wasPressedThisFrame;
        }

        /// <summary>누르고 있다.</summary>
        public static bool Held(GameAction a)
        {
            if (Capturing || Blocked) return false;
            var c = Control(Get(a));
            return c != null && c.isPressed;
        }

        /// <summary>이번 프레임에 뗐다.</summary>
        public static bool Released(GameAction a)
        {
            if (Capturing || Blocked) return false;
            var c = Control(Get(a));
            return c != null && c.wasReleasedThisFrame;
        }

        // ---- 새 키 받기 (옵션 창) ----

        /// <summary>바꿀 수 없는 키: Esc(메뉴·취소), F1(치트), F5(시험용 아이템), 윈도우 키.</summary>
        public static bool IsReserved(Binding b) =>
            !b.IsMouse && (b.Key == Key.Escape || b.Key == Key.F1 || b.Key == Key.F5
                || b.Key == Key.LeftMeta || b.Key == Key.RightMeta || b.Key == Key.ContextMenu || b.Key == Key.PrintScreen);

        public static void BeginCapture() => capturing = true;

        public static void EndCapture()
        {
            if (!capturing) return;
            capturing = false;
            captureEndFrame = Time.frameCount;
        }

        /// <summary>이번 프레임에 새로 누른 키·마우스 버튼을 찾는다. 바꿀 수 없는 키는 건너뛴다.</summary>
        public static bool TryReadAnyPress(out Binding b)
        {
            b = default;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                for (int i = 0; i <= 4; i++)
                {
                    var c = Control(Binding.Mouse(i));
                    if (c != null && c.wasPressedThisFrame) { b = Binding.Mouse(i); return true; }
                }
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            foreach (var k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame || k.keyCode == Key.None) continue;
                var cand = Binding.Keyboard(k.keyCode);
                if (IsReserved(cand)) continue;
                b = cand;
                return true;
            }
            return false;
        }

        /// <summary>마우스 버튼이 하나라도 눌려 있다 (키를 받은 뒤 클릭이 창 버튼에 닿지 않게 뗄 때까지 기다린다).</summary>
        public static bool AnyMouseHeld()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return false;
            return m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed || m.backButton.isPressed || m.forwardButton.isPressed;
        }

        // ---- 글자 ----

        /// <summary>조작 a의 키 이름 (옵션 창·안내 글).</summary>
        public static string Name(GameAction a) => Name(Get(a));

        public static string Name(Binding b)
        {
            if (b.IsMouse)
            {
                switch (b.MouseButton)
                {
                    case 0: return Loc.T("왼쪽 클릭");
                    case 1: return Loc.T("오른쪽 클릭");
                    case 2: return Loc.T("휠 클릭");
                    case 3: return Loc.T("마우스 뒤로");
                    case 4: return Loc.T("마우스 앞으로");
                }
                return "?";
            }
            return KeyName(b.Key, false);
        }

        /// <summary>작은 키 배지용 짧은 이름 (HUD 칸 모서리, 금빛 키). 마우스는 M1~M5.</summary>
        public static string ShortName(GameAction a)
        {
            var b = Get(a);
            if (b.IsMouse) return "M" + (b.MouseButton + 1);
            return KeyName(b.Key, true);
        }

        static string KeyName(Key k, bool shortName)
        {
            if (k >= Key.A && k <= Key.Z) return k.ToString();
            if (k >= Key.Digit1 && k <= Key.Digit9) return ((int)(k - Key.Digit1) + 1).ToString();
            if (k == Key.Digit0) return "0";
            if (k >= Key.F1 && k <= Key.F12) return "F" + ((int)(k - Key.F1) + 1);
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return (shortName ? "N" : "Num ") + (int)(k - Key.Numpad0);
            switch (k)
            {
                case Key.Space: return shortName ? "Spc" : "Space";
                case Key.Tab: return "Tab";
                case Key.Enter: return shortName ? "Ent" : "Enter";
                case Key.Backspace: return shortName ? "BS" : "Backspace";
                case Key.LeftShift: return shortName ? "Sft" : "L Shift";
                case Key.RightShift: return shortName ? "Sft" : "R Shift";
                case Key.LeftCtrl: return shortName ? "Ctl" : "L Ctrl";
                case Key.RightCtrl: return shortName ? "Ctl" : "R Ctrl";
                case Key.LeftAlt: return shortName ? "Alt" : "L Alt";
                case Key.RightAlt: return shortName ? "Alt" : "R Alt";
                case Key.CapsLock: return shortName ? "Cap" : "Caps Lock";
                case Key.UpArrow: return "Up";
                case Key.DownArrow: return shortName ? "Dn" : "Down";
                case Key.LeftArrow: return shortName ? "Lt" : "Left";
                case Key.RightArrow: return shortName ? "Rt" : "Right";
                case Key.Backquote: return "`";
                case Key.Minus: return "-";
                case Key.Equals: return "=";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Backslash: return "\\";
                case Key.Semicolon: return ";";
                case Key.Quote: return "'";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.Insert: return shortName ? "Ins" : "Insert";
                case Key.Delete: return shortName ? "Del" : "Delete";
                case Key.Home: return shortName ? "Hm" : "Home";
                case Key.End: return "End";
                case Key.PageUp: return shortName ? "PU" : "Page Up";
                case Key.PageDown: return shortName ? "PD" : "Page Down";
                case Key.NumpadEnter: return shortName ? "NEn" : "Num Enter";
                case Key.NumpadPlus: return shortName ? "N+" : "Num +";
                case Key.NumpadMinus: return shortName ? "N-" : "Num -";
                case Key.NumpadMultiply: return shortName ? "N*" : "Num *";
                case Key.NumpadDivide: return shortName ? "N/" : "Num /";
                case Key.NumpadPeriod: return shortName ? "N." : "Num .";
            }
            string s = k.ToString();
            return shortName && s.Length > 3 ? s.Substring(0, 3) : s;
        }
    }
}
