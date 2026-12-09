using AstralKin.Meta;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using A = AstralKin.Player.KeyBindings.GameAction;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 처음 하는 사람용 키 안내 (12/8 SH ⑩, 시안 '튜토리얼 방').
    /// 마을에서 금빛 키 안내판(이동·구르기·공격·강공격·Q·E·R·인벤토리·지도)을 화면 양옆에 띄우고,
    /// 아래 할 일 판에 "키를 한 번씩 눌러 보세요"와 진행 막대를 보여 준다. 눌러 본 키의 판은 흐려진다.
    /// 다 눌러 보면 끝나고, 이 PC에 기록해서 다시 뜨지 않는다 (PlayerPrefs).
    /// TEMP: 따로 된 튜토리얼 방이 아직 없어서 마을에 띄운다. 순서·문구는 미정 (기획서에 없음).
    /// </summary>
    public class TutorialGuide : MonoBehaviour
    {
        const string DoneKey = "AstralKin.TutorialKeysDone";

        struct Step
        {
            public KeyBindings.GameAction[] Actions;
            public string Label;
            public bool Done;
            public RectTransform Plate;
        }

        static TutorialGuide instance;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        Step[] steps;
        Image progress;
        Text task;
        float finishAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || PlayerPrefs.GetInt(DoneKey, 0) == 1) return;
            var go = new GameObject("TutorialGuide (키 안내)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TutorialGuide>();
        }

        /// <summary>안내를 다시 보이게 한다 (시험용).</summary>
        public static void ResetDone() => PlayerPrefs.DeleteKey(DoneKey);

        /// <summary>옵션 '게임 > 키 안내 다시 보기' (12/9): 기록을 지우고 안내를 다시 만든다 (마을에 있을 때 보인다).</summary>
        public static void ShowAgain()
        {
            ResetDone();
            if (instance != null) { Destroy(instance.gameObject); instance = null; }
            Boot();
        }

        void Awake()
        {
            kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 90, out scaler);
            // 12/9: 키 글자는 옵션에서 바꾼 키(KeyBindings)로 쓴다. 키를 바꾸면 판을 다시 만든다.
            steps = new[]
            {
                new Step { Actions = new[] { A.MoveUp, A.MoveLeft, A.MoveDown, A.MoveRight }, Label = "이동" },
                new Step { Actions = new[] { A.Dash }, Label = "구르기" },
                new Step { Actions = new[] { A.Attack }, Label = "기본 공격" },
                new Step { Actions = new[] { A.Heavy }, Label = "강공격 (누르고 있기)" },
                new Step { Actions = new[] { A.SkillQ }, Label = "스킬" },
                new Step { Actions = new[] { A.SkillE }, Label = "스킬" },
                new Step { Actions = new[] { A.Ult }, Label = "궁극기" },
                new Step { Actions = new[] { A.Inventory }, Label = "궤도 인벤토리" },
                new Step { Actions = new[] { A.Map }, Label = "지도" },
            };
            BuildPlates();
            KeyBindings.Changed += BuildPlates;
            // 아래 가운데 할 일 판
            var plate = kit.Plate(root, "Task", new Vector2(250, 20), new Vector2(140, 40), false);
            task = kit.Label(plate.transform, "Text", new Vector2(0, 22), new Vector2(140, 12), "키를 한 번씩 눌러 보세요", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.LabelText);
            progress = kit.Bar(plate.transform, "Progress", new Vector2(12, 10), new Vector2(116, 6), MenuKit.Gold, MenuKit.Yellow, MenuKit.Navy);
            MenuKit.SetBar(progress, 0f);
            root.gameObject.SetActive(false);
        }

        void OnDestroy() => KeyBindings.Changed -= BuildPlates;

        /// <summary>안내판을 (다시) 만든다. 이미 눌러 본 판은 흐리게 둔다.</summary>
        void BuildPlates()
        {
            if (root == null || steps == null) return;
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i].Plate != null) Destroy(steps[i].Plate.gameObject);
                bool left = i < 4;
                var pos = left ? new Vector2(40, 270 - i * 26) : new Vector2(430, 270 - (i - 4) * 26);
                var keys = new string[steps[i].Actions.Length];
                for (int k = 0; k < keys.Length; k++) keys[k] = KeyBindings.Name(steps[i].Actions[k]);
                steps[i].Plate = KeyPlate(root, pos, keys, steps[i].Label);
                if (steps[i].Done) Dim(steps[i].Plate);
            }
        }

        static void Dim(RectTransform plate)
        {
            foreach (var g in plate.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r, g.color.g, g.color.b, g.color.a * 0.4f);
        }

        /// <summary>금테 알림판 + 금빛 키들 + 노란 글.</summary>
        RectTransform KeyPlate(Transform parent, Vector2 pos, string[] keys, string label)
        {
            var holder = kit.Rect(parent, "Plate_" + label, pos, Vector2.zero);
            var plateImg = kit.Toast(holder, "Back", Vector2.zero, new Vector2(10, 20));
            float x = 6;
            foreach (var k in keys)
            {
                var probe = kit.Label(holder, "Probe", Vector2.zero, Vector2.zero, k, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Ink);
                float w = Mathf.Max(13f, MenuKit.TextWidth(probe) + 6f);
                Destroy(probe.gameObject);
                var key = kit.Skin(holder, "Key", new Vector2(x, 4), new Vector2(w, 12), kit.Art.key, MenuKit.Orange);
                var t = kit.Label(key.transform, "Text", new Vector2(0, 1), new Vector2(w, 11), k, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Ink);
                Destroy(t.GetComponent<Shadow>());
                x += w + 2;
            }
            var text = kit.Label(holder, "Label", new Vector2(x + 4, 4), new Vector2(0, 12), label, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Yellow);
            plateImg.rectTransform.sizeDelta = new Vector2(Mathf.Round(x + 4 + MenuKit.TextWidth(text) + 8), 20);
            return holder;
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            var motor = PlayerMotor.Local;
            bool inHub = HubVillage.Instance != null && motor != null && Rooms.Room.Current == null;
            bool show = inHub && !PauseMenu.IsOpen && !MetaView.IsOpen;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;

            for (int i = 0; i < steps.Length; i++)
            {
                bool pressed = false;
                foreach (var a in steps[i].Actions) pressed |= KeyBindings.Pressed(a);
                Mark(i, pressed);
            }

            if (finishAt > 0f && Time.unscaledTime >= finishAt)
            {
                PlayerPrefs.SetInt(DoneKey, 1);
                PlayerPrefs.Save();
                instance = null;
                Destroy(gameObject);
            }
        }

        void Mark(int i, bool pressed)
        {
            if (!pressed || steps[i].Done) return;
            steps[i].Done = true;
            // 눌러 본 키의 판은 흐리게
            Dim(steps[i].Plate);
            int done = 0;
            foreach (var s in steps) if (s.Done) done++;
            MenuKit.SetBar(progress, done / (float)steps.Length);
            if (done == steps.Length)
            {
                task.text = "다 해 봤어요!";
                task.color = MenuKit.Yellow;
                finishAt = Time.unscaledTime + 2f;
            }
        }
    }
}
