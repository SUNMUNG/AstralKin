using System;
using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Player;
using AstralKin.Sound;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Story
{
    /// <summary>
    /// 이야기를 보여 주는 화면 (12/12 NK: 스토리 3안을 컷신으로). 두 가지 모양이 있다.
    /// - 컷신: 검은 화면 가운데에 금테 그림 칸(456×256), 그 아래에 글. 그림 위에서 인물·별 연출이 움직인다 (StoryStage).
    /// - 대화: 게임 화면 아래쪽에 금빛 창 하나 (마을 현자). 얼굴 그림 + 이름 + 글, 끝나면 고르기 단추.
    /// 글은 한 글자씩 나온다. 상호작용 키·Space·Enter·왼쪽 클릭 = 다음, Esc = 건너뛰기 (컷신은 두 번 눌러야 건너뛴다).
    /// 보는 동안에는 캐릭터가 움직이지 않고 (PlayerMotor.InputEnabled), 다른 조작 키도 듣지 않는다 (KeyBindings.Blocked).
    /// 이 PC에서만 뜬다 (협동에서 각자 따로 본다). 자동 시험(봇, 배치 모드)에서는 바로 끝난다.
    /// </summary>
    public partial class StoryView : MonoBehaviour
    {
        public const int PanelW = 456;
        public const int PanelH = 256;
        const int PanelX = (MenuKit.RefWidth - PanelW) / 2;
        const int PanelY = MenuKit.RefHeight - 12 - PanelH;
        const float CharsPerSecond = 38f;
        const float CurtainSeconds = 0.4f;

        enum Mode { None, Cutscene, Dialog }

        static StoryView instance;

        /// <summary>컷신이나 대화가 떠 있는지 (떠 있는 동안, 그리고 닫은 그 프레임까지 일시정지 메뉴 등은 열리지 않는다).</summary>
        public static bool Blocking => instance != null && (instance.mode != Mode.None || instance.releaseFrame >= 0);
        /// <summary>컷신(검은 화면)이 떠 있는지.</summary>
        public static bool InCutscene => instance != null && instance.mode == Mode.Cutscene;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        GameObject holder;
        Mode mode;
        Action onDone;
        int openedFrame;

        // 글
        Text speakerText;
        Text bodyText;
        Text hintText;
        string fullText = "";
        float shown;
        bool typing;

        // 컷신
        Cutscene cutscene;
        int sceneIndex;
        int beatIndex;
        float curtain = 1f;
        float curtainTarget;
        Action atCurtainClosed;
        float skipArmedUntil;

        // 대화
        List<Beat> dialogBeats;
        (string label, Action action)[] dialogChoices;
        RectTransform dialogWindow;
        bool choicesShown;

        // 조작 잠금
        PlayerMotor lockedMotor;
        int releaseFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            instance = null;
            ForceShow = false;
            KeyBindings.Blocked = false;
        }

        static StoryView Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("StoryView (이야기)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StoryView>();
            return instance;
        }

        /// <summary>자동 시험(봇·배치 모드)에서는 이야기를 보여 주지 않는다.</summary>
        public static bool Muted => !ForceShow && (Application.isBatchMode || ChoiceView.AutoPick);

        /// <summary>시험용: 배치 모드에서도 이야기 화면을 띄운다 (컷신 화면을 찍어 보는 시험 스크립트가 켠다).</summary>
        public static bool ForceShow;

        // ---- 열기 ----

        /// <summary>컷신을 처음부터 보여 준다. 끝나거나 건너뛰면 onDone.</summary>
        public static void PlayCutscene(Cutscene cs, Action onDone)
        {
            if (cs == null || cs.Scenes == null || cs.Scenes.Length == 0 || Muted)
            {
                onDone?.Invoke();
                return;
            }
            var view = Ensure();
            if (view.mode != Mode.None) view.Finish(false);
            view.OpenCutscene(cs, onDone);
        }

        /// <summary>
        /// 화면 아래 대화 창. lines를 차례로 보여 주고, 마지막 글 뒤에 choices 단추가 뜬다 (없으면 그냥 닫힌다).
        /// </summary>
        public static void PlayDialog(string speaker, Sprite portrait, IList<string> lines, (string label, Action action)[] choices = null, Action onDone = null)
        {
            if (lines == null || lines.Count == 0 || Muted)
            {
                onDone?.Invoke();
                return;
            }
            var view = Ensure();
            if (view.mode != Mode.None) view.Finish(false);
            view.OpenDialog(speaker, portrait, lines, choices, onDone);
        }

        /// <summary>떠 있는 이야기를 바로 닫는다 (판이 시작될 때 등).</summary>
        public static void Close()
        {
            if (instance != null && instance.mode != Mode.None) instance.Finish(true);
        }

        void Awake()
        {
            kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 250, out scaler); // 판 결과(220) 위, 일시정지 메뉴(300) 아래
            GetComponent<Canvas>().enabled = false;
        }

        void Begin(Mode newMode, Action done)
        {
            mode = newMode;
            onDone = done;
            openedFrame = Time.frameCount;
            releaseFrame = -1;
            KeyBindings.Blocked = true;
            MenuKit.EnsureEventSystem();
            GetComponent<Canvas>().enabled = true;
            holder = kit.Rect(root, newMode == Mode.Cutscene ? "Cutscene" : "Dialog", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight)).gameObject;
        }

        // ---- 컷신 ----

        void OpenCutscene(Cutscene cs, Action done)
        {
            Begin(Mode.Cutscene, done);
            cutscene = cs;
            var page = holder.transform;
            // 검은 바탕: 화면보다 넓게 (정수 배율 밖 여백까지 가린다)
            kit.Box(page, "Black", new Vector2(-MenuKit.RefWidth, -MenuKit.RefHeight), new Vector2(MenuKit.RefWidth * 3, MenuKit.RefHeight * 3), MenuKit.Hex(0x010407), true);
            // 그림 칸: 금테 1px + 남색 1px
            kit.Box(page, "FrameGold", new Vector2(PanelX - 2, PanelY - 2), new Vector2(PanelW + 4, PanelH + 4), MenuKit.Gold);
            kit.Box(page, "FrameInk", new Vector2(PanelX - 1, PanelY - 1), new Vector2(PanelW + 2, PanelH + 2), MenuKit.Ink);
            BuildStage(page, new Vector2(PanelX, PanelY));
            kit.Deco(page, "SparkL", new Vector2(PanelX - 2, PanelY + PanelH + 1), kit.Art.sparkSmall, MenuKit.Yellow);
            kit.Deco(page, "SparkR", new Vector2(PanelX + PanelW + 1, PanelY - 2), kit.Art.sparkSmall, MenuKit.Yellow);

            speakerText = kit.Label(page, "Speaker", new Vector2(PanelX + 8, PanelY - 24), new Vector2(PanelW - 16, 14), "", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            bodyText = kit.Para(page, "Body", new Vector2(PanelX + 8, 16), new Vector2(PanelW - 16, PanelY - 42), "", MenuKit.FontSize, MenuKit.TextColor);
            bodyText.lineSpacing = 1.25f;
            hintText = kit.Label(page, "Hint", new Vector2(PanelX, 3), new Vector2(PanelW, 10), "", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);
            SetHint(false);

            sceneIndex = -1;
            curtain = 1f;
            curtainTarget = 1f;
            ApplyCurtain();
            NextScene();
        }

        void SetHint(bool skipArmed)
        {
            if (hintText == null) return;
            string key = KeyBindings.ShortName(KeyBindings.GameAction.Interact);
            hintText.text = skipArmed ? "[Esc] 한 번 더 누르면 건너뛴다" : mode == Mode.Cutscene ? $"[{key}] 다음   [Esc] 건너뛰기" : $"[{key}] 다음   [Esc] 닫기";
            hintText.color = skipArmed ? MenuKit.Yellow : MenuKit.DimText;
        }

        /// <summary>막을 닫고 다음 그림으로 넘어간다. 마지막 그림이었으면 끝낸다.</summary>
        void NextScene()
        {
            // 지난 그림의 글은 막이 닫히는 동안 지워 둔다
            fullText = "";
            typing = false;
            if (bodyText != null) bodyText.text = "";
            if (speakerText != null) speakerText.text = "";
            curtainTarget = 1f;
            atCurtainClosed = () =>
            {
                sceneIndex++;
                if (sceneIndex >= cutscene.Scenes.Length)
                {
                    Finish(true);
                    return;
                }
                var scene = cutscene.Scenes[sceneIndex];
                ClearStage();
                SetBackground(scene.Bg);
                RunCue(scene.Setup);
                beatIndex = -1;
                NextBeat();
                curtainTarget = 0f;
            };
        }

        void NextBeat()
        {
            var beats = mode == Mode.Cutscene ? (IList<Beat>)cutscene.Scenes[sceneIndex].Beats : dialogBeats;
            beatIndex++;
            if (beatIndex >= beats.Count)
            {
                if (mode == Mode.Cutscene) NextScene();
                else if (dialogChoices != null && dialogChoices.Length > 0 && !choicesShown) ShowChoices();
                else Finish(true);
                return;
            }
            var beat = beats[beatIndex];
            bool narration = string.IsNullOrEmpty(beat.Speaker);
            if (mode == Mode.Cutscene)
            {
                speakerText.text = narration ? "" : beat.Speaker;
                bodyText.alignment = narration ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
                bodyText.color = narration ? MenuKit.LabelText : MenuKit.TextColor;
                // 해설은 이름 줄이 비므로 그만큼 올려 쓴다
                bodyText.rectTransform.anchoredPosition = new Vector2(PanelX + 8, narration ? 28 : 16);
                RunCue(beat.Cue);
            }
            fullText = beat.Text ?? "";
            shown = 0f;
            typing = fullText.Length > 0;
            ApplyText();
        }

        /// <summary>
        /// 아직 안 나온 글자는 투명하게 둔다 (글 전체를 넣어 두어야 줄바꿈 자리가 글자가 나오는 동안 바뀌지 않는다).
        /// </summary>
        void ApplyText()
        {
            int n = Mathf.Clamp(Mathf.FloorToInt(shown), 0, fullText.Length);
            bodyText.text = n >= fullText.Length ? fullText : fullText.Substring(0, n) + "<color=#00000000>" + fullText.Substring(n) + "</color>";
        }

        // ---- 대화 ----

        void OpenDialog(string speaker, Sprite portrait, IList<string> lines, (string label, Action action)[] choices, Action done)
        {
            Begin(Mode.Dialog, done);
            dialogBeats = new List<Beat>();
            foreach (var line in lines) dialogBeats.Add(new Beat(line));
            dialogChoices = choices;
            choicesShown = false;

            const int w = 430, h = 92;
            var page = holder.transform;
            // 창 밖을 눌러도 '다음'이 되게 화면 전체가 클릭을 받는다 (보이지 않는 판)
            kit.Box(page, "ClickCatcher", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight), Color.clear, true);
            dialogWindow = kit.Window(page, "Window", new Vector2((MenuKit.RefWidth - w) / 2, 18), new Vector2(w, h), speaker);
            float textX = 18;
            if (portrait != null)
            {
                var frame = kit.FigureFrame(dialogWindow, "Portrait", new Vector2(14, 14), new Vector2(58, 64), false);
                var size = portrait.rect.size;
                var pic = kit.Picture(frame.transform, "Face", new Vector2(Mathf.Round((58 - size.x) / 2f), 4), portrait);
                pic.raycastTarget = false;
                textX = 82;
            }
            speakerText = null;
            bodyText = kit.Para(dialogWindow, "Body", new Vector2(textX, 22), new Vector2(w - textX - 16, h - 22 - 20), "", MenuKit.FontSize, MenuKit.TextColor);
            bodyText.lineSpacing = 1.25f;
            hintText = kit.Label(dialogWindow, "Hint", new Vector2(textX, 9), new Vector2(w - textX - 16, 10), "", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);
            SetHint(false);
            Sfx.Play("ui_open");

            beatIndex = -1;
            NextBeat();
        }

        void ShowChoices()
        {
            choicesShown = true;
            hintText.text = "";
            const int bh = 21, gap = 6;
            float total = -gap;
            var widths = new float[dialogChoices.Length];
            for (int i = 0; i < dialogChoices.Length; i++)
            {
                widths[i] = Mathf.Max(64, dialogChoices[i].label.Length * 12 + 34);
                total += widths[i] + gap;
            }
            var win = dialogWindow.sizeDelta;
            float x = Mathf.Round((MenuKit.RefWidth - total) / 2f);
            float y = 18 + win.y + 12; // 창 위 리본 이름표 위
            for (int i = 0; i < dialogChoices.Length; i++)
            {
                var choice = dialogChoices[i];
                kit.Button(holder.transform, "Choice" + i, new Vector2(x, y), new Vector2(widths[i], bh), choice.label, () =>
                {
                    Sfx.Play("ui_click");
                    Finish(false);
                    choice.action?.Invoke();
                });
                x += widths[i] + gap;
            }
        }

        // ---- 진행 ----

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            ReleaseIfDue();
            if (mode == Mode.None) return;
            if (Muted) { Finish(true); return; }
            LockMotor();

            float dt = Time.unscaledDeltaTime;
            if (mode == Mode.Cutscene)
            {
                TickStage(dt);
                if (!Mathf.Approximately(curtain, curtainTarget))
                {
                    curtain = Mathf.MoveTowards(curtain, curtainTarget, dt / CurtainSeconds);
                    ApplyCurtain();
                }
                if (curtain >= 1f && atCurtainClosed != null)
                {
                    var act = atCurtainClosed;
                    atCurtainClosed = null;
                    act();
                    if (mode == Mode.None) return;
                }
            }

            // 막이 열리기 전에는 글이 나오지 않는다
            bool curtainBusy = mode == Mode.Cutscene && (curtain > 0.35f || atCurtainClosed != null);
            if (typing && !curtainBusy)
            {
                shown += CharsPerSecond * dt;
                if (shown >= fullText.Length) { shown = fullText.Length; typing = false; }
                ApplyText();
            }

            if (Time.frameCount == openedFrame) return; // 이 창을 연 키 입력을 '다음'으로 세지 않는다
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (mode == Mode.Dialog || Time.unscaledTime < skipArmedUntil) { Finish(true); return; }
                skipArmedUntil = Time.unscaledTime + 2.5f;
                SetHint(true);
            }
            else if (skipArmedUntil > 0f && Time.unscaledTime >= skipArmedUntil)
            {
                skipArmedUntil = 0f;
                SetHint(false);
            }

            if (curtainBusy) return;
            bool key = KeyPressed(kb);
            var mouse = Mouse.current;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (!key && !click) return;
            if (typing)
            {
                shown = fullText.Length;
                typing = false;
                ApplyText();
                return;
            }
            if (choicesShown)
            {
                // 고르기 단추가 떠 있으면 단추를 누르거나, 키로 닫는다 (빈 곳 클릭은 아무 일도 없다)
                if (key) Finish(true);
                return;
            }
            Sfx.Play("ui_click", 0.5f);
            NextBeat();
        }

        static bool KeyPressed(Keyboard kb)
        {
            if (KeyBindings.PressedRaw(KeyBindings.GameAction.Interact)) return true;
            return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        }

        void ApplyCurtain()
        {
            if (curtainImage != null) curtainImage.color = new Color(0.004f, 0.016f, 0.03f, Mathf.Clamp01(curtain));
        }

        /// <summary>닫는다. callDone이 false면 onDone을 부르지 않는다 (다른 이야기로 바로 넘어갈 때).</summary>
        void Finish(bool callDone)
        {
            var done = onDone;
            bool wasDialog = mode == Mode.Dialog;
            onDone = null;
            mode = Mode.None;
            cutscene = null;
            dialogBeats = null;
            dialogChoices = null;
            atCurtainClosed = null;
            skipArmedUntil = 0f;
            typing = false;
            ClearStage();
            DropStage();
            if (holder != null) Destroy(holder);
            holder = null;
            speakerText = bodyText = hintText = null;
            dialogWindow = null;
            GetComponent<Canvas>().enabled = false;
            // 닫은 키 입력이 같은 프레임에 마을 장소를 다시 쓰거나 공격이 되지 않게, 조작은 다음 프레임에 돌려준다
            releaseFrame = Time.frameCount;
            if (mode == Mode.None && wasDialog) Sfx.Play("ui_close");
            if (callDone) done?.Invoke();
        }

        void LockMotor()
        {
            var motor = PlayerMotor.Local;
            if (motor == null || !motor.InputEnabled) return;
            motor.InputEnabled = false;
            lockedMotor = motor;
        }

        void ReleaseIfDue()
        {
            if (releaseFrame < 0 || Time.frameCount <= releaseFrame || mode != Mode.None) return;
            releaseFrame = -1;
            KeyBindings.Blocked = false;
            if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
            lockedMotor = null;
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            KeyBindings.Blocked = false;
        }
    }
}
