using AstralKin.GameUI;
using AstralKin.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Meta
{
    /// <summary>
    /// 별빛 제단 화면을 여는 곳(F2, 마을 장소), 그리고 판이 끝났을 때의 결과 화면 (테스트 기획 9장, Q28, Q31).
    /// - 영구 강화와 선택지 해금은 픽셀 UI 별빛 나무(MetaTreeView)로 옮겼다 (12/4 NK). Upgrades·Unlocks 탭으로 열면 나무가 열린다.
    /// - 맵과 승천·도감은 픽셀 UI MetaAltarView로 옮겼다 (12/8 NK). Maps·Codex 탭으로 열면 그 화면이 열린다.
    /// TEMP: 결과 화면은 아직 IMGUI 임시 화면이다.
    /// - F2로 별빛 나무를 열고 닫는다. 마을에서는 해금·상점(나무), 게시판(맵과 승천) 장소에서 F로도 열린다.
    /// - 사는 것은 판 밖(마을, 판 시작 전)에서만 된다. 판 중에는 보기만 한다.
    /// - 결과 화면은 판이 끝나면 모든 PC에 뜨고, 각자 받은 별빛을 보여 준다.
    /// </summary>
    public class MetaView : MonoBehaviour
    {
        public enum Tab { Upgrades, Unlocks, Maps, Codex }

        static MetaView instance;
        RunResult result;
        float resultShownAt;
        GUIStyle title, label, small, good;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MetaView (F2)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MetaView>();
        }

        /// <summary>화면을 그 탭으로 연다.</summary>
        public static void Open(Tab tab)
        {
            if (instance == null) return;
            // 영구 강화·선택지 해금은 별빛 나무 화면이다
            if (tab == Tab.Upgrades || tab == Tab.Unlocks)
            {
                MetaAltarView.Close();
                MetaTreeView.Open();
                return;
            }
            // 맵과 승천·도감은 픽셀 UI 화면이다
            MetaTreeView.Close();
            MetaAltarView.Open(tab == Tab.Codex ? MetaAltarView.Page.Codex : MetaAltarView.Page.Maps);
        }

        public static bool IsOpen => instance != null && instance.result != null || MetaTreeView.IsOpen || MetaAltarView.IsOpen;

        void OnEnable()
        {
            RunSummary.Settled += OnSettled;
            RunDirector.RunStarted += OnRunStarted;
        }

        void OnDisable()
        {
            RunSummary.Settled -= OnSettled;
            RunDirector.RunStarted -= OnRunStarted;
        }

        /// <summary>새 판이 시작되면 지난 판 결과 화면을 닫는다 (안 닫으면 시작 아이템 카드를 가린다).</summary>
        void OnRunStarted(RunDirector run) => result = null;

        void OnSettled(RunResult r)
        {
            result = r;
            resultShownAt = Time.unscaledTime;
            // 판이 끝났는데 고르기 카드(시작 아이템 등)가 아직 떠 있으면 결과 화면과 겹친다: 닫는다
            if (ChoiceView.Instance != null && ChoiceView.Instance.IsOpen) ChoiceView.Instance.Hide();
        }

        static Texture2D solid;

        /// <summary>뒤의 게임 화면과 글자가 비치지 않게 화면을 어둡게 덮고 창 자리를 칠한다.</summary>
        static void Backdrop(float w, float h, Rect area)
        {
            if (solid == null)
            {
                solid = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                solid.SetPixel(0, 0, Color.white);
                solid.Apply();
            }
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0.03f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), solid);
            GUI.color = new Color(0.05f, 0.05f, 0.13f, 1f);
            GUI.DrawTexture(area, solid);
            GUI.color = old;
        }

        void Update()
        {
            var kb = Keyboard.current;
            // F2: 맵과 승천·도감 화면이 열려 있으면 닫고, 아니면 별빛 나무를 열고 닫는다
            if (kb != null && kb.f2Key.wasPressedThisFrame)
            {
                if (MetaAltarView.IsOpen) MetaAltarView.Close();
                else if (MetaTreeView.IsOpen) MetaTreeView.Close();
                else MetaTreeView.Open();
            }
            // 결과 화면: 자동 시험(봇)이면 4초 뒤, 아니면 30초 뒤 스스로 닫힌다
            if (result != null && Time.unscaledTime - resultShownAt > (ChoiceView.AutoPick ? 4f : 30f)) result = null;
        }

        // ---- 그리기 ----

        void EnsureStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.87f, 0.45f) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Color.white } };
            small = new GUIStyle(label) { fontSize = 13, normal = { textColor = new Color(0.78f, 0.8f, 0.88f) } };
            good = new GUIStyle(label) { normal = { textColor = new Color(0.6f, 0.95f, 0.65f) } };
        }

        void OnGUI()
        {
            if (result == null) return;
            EnsureStyles();
            // 720p 기준으로 그리고 화면 높이에 맞춰 키운다
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            DrawResult(w, h);
            GUI.matrix = old;
        }

        void DrawResult(float w, float h)
        {
            var r = result;
            var area = new Rect((w - 520f) / 2f, (h - 430f) / 2f, 520f, 430f);
            Backdrop(w, h, area);
            GUI.Box(area, "");
            GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 12f, area.width - 40f, area.height - 24f));
            string head = r.Reason == RunResult.End.Cleared ? (r.BlackHole ? "블랙홀 클리어!" : $"{MetaRules.MapName(r.LastMap)}까지 클리어!")
                : r.Reason == RunResult.End.Wiped ? "모두 쓰러졌다" : "판이 끝났다";
            GUILayout.Label(head, title);
            GUILayout.Label($"{MetaRules.MapName(r.LastMap)}  ·  {RunDirector.FormatTime(r.Seconds)}" + (r.Ascension > 0 ? $"  ·  승천 {r.Ascension}단계" : ""), small);
            GUILayout.Space(8f);
            Line($"깬 맵 {r.Maps}", r.Maps * MetaRules.PerMapClear);
            Line($"잡은 보스 {r.Bosses}", r.Bosses * MetaRules.PerBossKill);
            if (r.FirstKills > 0) Line($"보스 첫 처치 {r.FirstKills}", r.FirstKills * MetaRules.FirstBossKill);
            if (r.BlackHole) Line("블랙홀 클리어", MetaRules.BlackHoleClear);
            if (r.BonusStarlight > 0) Line("별빛 획득 강화", r.BonusStarlight);
            GUILayout.Space(4f);
            GUILayout.Label($"받은 {MetaRules.Currency} +{r.TotalStarlight}   (보유 {MetaSave.Starlight})", good);
            GUILayout.Space(6f);
            if (r.FirstEnding) GUILayout.Label("엔딩: 블랙홀이 걷히고 마을 하늘이 조금 밝아졌다. 승천이 열렸다.", label);
            if (r.TrueEnding) GUILayout.Label("진짜 엔딩: 마을 하늘에 별이 모두 돌아왔다.", label);
            if (r.AscensionOpened > 0) GUILayout.Label($"승천 {r.AscensionOpened}단계가 열렸다: {MetaRules.AscensionRules[r.AscensionOpened - 1]}", small);
            if (r.Reason == RunResult.End.Cleared && !r.BlackHole && r.LastMap < MetaRules.LastMap)
                GUILayout.Label($"다음 맵({MetaRules.MapName(r.LastMap + 1)})은 별빛 제단의 '맵과 승천'에서 연다.", small);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("확인", GUILayout.Height(34f))) result = null;
            GUILayout.EndArea();
        }

        void Line(string what, int amount)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(what, label, GUILayout.Width(330f));
            GUILayout.Label($"+{amount}", label);
            GUILayout.EndHorizontal();
        }
    }
}
