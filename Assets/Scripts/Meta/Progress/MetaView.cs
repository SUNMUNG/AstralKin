using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Meta
{
    /// <summary>
    /// TEMP: 거점의 영구 강화·해금·맵과 승천·도감 화면, 그리고 판이 끝났을 때의 결과 화면 (테스트 기획 9장, Q28, Q31).
    /// 임시 화면이라 IMGUI로 그린다. 정식 화면(픽셀 UI)은 6단계 UI 작업에서 바꾼다.
    /// - F2로 열고 닫는다. 마을에서는 해금·상점·게시판 장소에서 F로도 열린다.
    /// - 사는 것은 판 밖(마을, 판 시작 전)에서만 된다. 판 중에는 보기만 한다.
    /// - 결과 화면은 판이 끝나면 모든 PC에 뜨고, 각자 받은 별빛을 보여 준다.
    /// </summary>
    public class MetaView : MonoBehaviour
    {
        public enum Tab { Upgrades, Unlocks, Maps, Codex }

        static MetaView instance;
        static readonly string[] TabNames = { "영구 강화", "선택지 해금", "맵과 승천", "도감" };

        bool open;
        Tab tab;
        Vector2 scroll;
        RunResult result;
        float resultShownAt;
        PlayerMotor lockedMotor;
        GUIStyle title, label, small, good, warn;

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
            instance.tab = tab;
            instance.SetOpen(true);
        }

        public static bool IsOpen => instance != null && (instance.open || instance.result != null);

        void OnEnable() => RunSummary.Settled += OnSettled;
        void OnDisable() => RunSummary.Settled -= OnSettled;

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

        static bool InRun
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            }
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            scroll = Vector2.zero;
            // 화면이 열려 있는 동안은 캐릭터가 움직이거나 공격하지 않는다
            if (open)
            {
                var motor = PlayerMotor.Local;
                if (motor != null && motor.InputEnabled)
                {
                    motor.InputEnabled = false;
                    lockedMotor = motor;
                }
            }
            else
            {
                if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
                lockedMotor = null;
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f2Key.wasPressedThisFrame) SetOpen(!open);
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
            warn = new GUIStyle(small) { normal = { textColor = new Color(0.95f, 0.6f, 0.5f) } };
        }

        void OnGUI()
        {
            if (!open && result == null) return;
            EnsureStyles();
            // 720p 기준으로 그리고 화면 높이에 맞춰 키운다
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            if (result != null) DrawResult(w, h);
            else DrawMeta(w, h);
            GUI.matrix = old;
        }

        void DrawMeta(float w, float h)
        {
            var area = new Rect((w - 760f) / 2f, (h - 560f) / 2f, 760f, 560f);
            Backdrop(w, h, area);
            GUI.Box(area, "");
            GUILayout.BeginArea(new Rect(area.x + 16f, area.y + 10f, area.width - 32f, area.height - 20f));
            GUILayout.Label($"별빛 제단 (임시 화면)   {MetaRules.Currency} {MetaSave.Starlight}", title);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabNames.Length; i++)
            {
                GUI.enabled = (int)tab != i;
                if (GUILayout.Button(TabNames[i], GUILayout.Height(30f))) { tab = (Tab)i; scroll = Vector2.zero; }
            }
            GUI.enabled = true;
            if (GUILayout.Button("닫기 (F2)", GUILayout.Height(30f), GUILayout.Width(100f))) SetOpen(false);
            GUILayout.EndHorizontal();
            bool canBuy = !InRun;
            if (!canBuy) GUILayout.Label("판이 진행 중이라 보기만 할 수 있다. 사는 것은 판 밖에서 한다.", warn);
            scroll = GUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case Tab.Upgrades: DrawUpgrades(canBuy); break;
                case Tab.Unlocks: DrawUnlocks(canBuy); break;
                case Tab.Maps: DrawMaps(canBuy); break;
                case Tab.Codex: DrawCodex(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawUpgrades(bool canBuy)
        {
            GUILayout.Label("수치 강화는 낮은 상한까지만 있다. 그 뒤로는 선택지 해금에 별빛을 쓴다.", small);
            for (int i = 0; i < MetaRules.Upgrades.Length; i++)
            {
                var def = MetaRules.Upgrades[i];
                int level = MetaSave.UpgradeLevel((MetaUpgrade)i);
                bool max = level >= def.MaxLevel;
                int cost = MetaRules.UpgradeCost(level);
                GUILayout.BeginHorizontal(GUILayout.Height(34f));
                GUILayout.Label($"{def.Name}  {level}/{def.MaxLevel}단계   지금 +{level * def.PerLevel:0.#}{def.Unit}" +
                                (max ? "" : $"  →  +{(level + 1) * def.PerLevel:0.#}{def.Unit}"), label, GUILayout.Width(500f));
                GUI.enabled = canBuy && !max && MetaSave.Starlight >= cost;
                if (GUILayout.Button(max ? "최대" : $"강화 ({cost})", GUILayout.Width(150f), GUILayout.Height(30f))) MetaSave.TryBuyUpgrade((MetaUpgrade)i);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        void DrawUnlocks(bool canBuy)
        {
            foreach (var u in MetaRules.Unlocks)
            {
                bool owned = MetaSave.HasUnlock(u.Id);
                bool ready = string.IsNullOrEmpty(u.NotReady);
                GUILayout.BeginHorizontal(GUILayout.Height(40f));
                GUILayout.BeginVertical(GUILayout.Width(540f));
                GUILayout.Label(u.Name, owned ? good : label);
                GUILayout.Label(ready ? u.Description : $"{u.Description} (준비 중: {u.NotReady})", small);
                GUILayout.EndVertical();
                GUI.enabled = canBuy && !owned && ready && MetaSave.Starlight >= u.Cost;
                if (GUILayout.Button(owned ? "열림" : !ready ? "준비 중" : $"열기 ({u.Cost})", GUILayout.Width(130f), GUILayout.Height(34f))) MetaSave.TryBuyUnlock(u.Id);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        void DrawMaps(bool canBuy)
        {
            var data = MetaSave.Data;
            GUILayout.Label($"열린 맵: 1맵 ~ {MetaRules.MapName(data.openMaps)}. 한 판은 열린 마지막 맵까지 이어진다.", label);
            if (data.openMaps < MetaRules.LastMap)
            {
                int next = data.openMaps + 1;
                bool can = MetaSave.CanOpenNextMap(out string reason);
                GUILayout.BeginHorizontal(GUILayout.Height(34f));
                GUILayout.Label($"{MetaRules.MapName(next)} 열기: {MetaRules.MapName(next - 1)} 보스를 한 번 잡고 {MetaRules.Currency} {MetaRules.MapCost(next)}" +
                                (can ? "" : $"  ({reason})"), can ? label : small, GUILayout.Width(540f));
                GUI.enabled = canBuy && can;
                if (GUILayout.Button($"열기 ({MetaRules.MapCost(next)})", GUILayout.Width(130f), GUILayout.Height(30f))) MetaSave.TryOpenNextMap();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (MetaSave.AllMapsOpenForTest) GUILayout.Label("시험용으로 모든 맵이 열려 있다 (저장되지 않는다).", warn);

            GUILayout.Space(10f);
            GUILayout.Label($"마을 하늘 밝기 {Mathf.Min(MetaRules.TrueEndingAscension, data.clears)}/{MetaRules.TrueEndingAscension}  (블랙홀을 깬 횟수 {data.clears})" +
                            (data.sawTrueEnding ? "  진짜 엔딩을 봤다" : data.sawEnding ? "  첫 엔딩을 봤다" : ""), label);
            GUILayout.Space(6f);
            if (data.ascension <= 0)
            {
                GUILayout.Label("승천: 블랙홀을 처음 깨면 열린다. 깰 때마다 한 단계씩 열리고 규칙이 하나씩 쌓인다 (최대 20).", small);
                return;
            }
            GUILayout.BeginHorizontal(GUILayout.Height(34f));
            GUILayout.Label($"승천: 다음 판 {data.ascensionSelected}단계  (열린 단계 0 ~ {data.ascension}). 내가 방을 열 때 쓰인다.", label, GUILayout.Width(480f));
            GUI.enabled = canBuy && data.ascensionSelected > 0;
            if (GUILayout.Button("-", GUILayout.Width(60f), GUILayout.Height(30f))) MetaSave.SelectAscension(data.ascensionSelected - 1);
            GUI.enabled = canBuy && data.ascensionSelected < data.ascension;
            if (GUILayout.Button("+", GUILayout.Width(60f), GUILayout.Height(30f))) MetaSave.SelectAscension(data.ascensionSelected + 1);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            for (int rule = 1; rule <= MetaRules.MaxAscension; rule++)
            {
                bool on = rule <= data.ascensionSelected;
                bool opened = rule <= data.ascension;
                string text = $"{rule}. {MetaRules.AscensionRules[rule - 1]}" + (MetaRules.AscensionRuleReady(rule) ? "" : "  (준비 중: 지금은 효과 없음)");
                GUILayout.Label((on ? "● " : opened ? "○ " : "    ") + text, on ? good : small);
            }
        }

        void DrawCodex()
        {
            var data = MetaSave.Data;
            GUILayout.Label($"판 {data.runs}번, 얻어 본 아이템 {data.seenItems.Count}종, 해 본 형태 {data.seenForms.Count}종, 보스 첫 처치 {data.bossFirstKills.Count}/6", label);
            GUILayout.Space(6f);
            GUILayout.Label("히든 진화 (조건을 채우면 열린다. 열린 뒤에는 진화의 돌을 가지고 진화의 방에 가면 고를 수 있다)", small);
            var me = PlayerNetwork.LocalPlayer;
            var character = me != null && me.Form != null ? me.Form.Character : null;
            if (character == null)
            {
                GUILayout.Label("캐릭터가 있어야 형태 목록이 보인다.", small);
                return;
            }
            foreach (var parent in character.forms)
            {
                if (parent == null || parent.next == null) continue;
                foreach (var next in parent.next)
                {
                    if (next == null || !next.isHidden) continue;
                    bool unlocked = HiddenUnlocks.IsUnlocked(next);
                    bool tried = data.seenForms.Contains(next.name);
                    // 힌트(Q27): 히든 4단은 그 3단 형태로 3맵 보스, 히든 5단은 그 4단 형태로 4맵 보스
                    string hint = $"{parent.displayName}(으)로 {(next.tier >= 5 ? 4 : 3)}맵 보스를 잡는다";
                    GUILayout.Label($"{(unlocked ? "● " : "○ ")}{next.tier}단 {(unlocked || tried ? next.displayName : "???")}   조건: {hint}" +
                                    (tried ? "  (해 봄)" : unlocked ? "  (열림)" : ""), unlocked ? good : small);
                }
            }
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
