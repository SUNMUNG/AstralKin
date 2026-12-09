using AstralKin.GameUI;
using AstralKin.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Meta
{
    /// <summary>
    /// 별빛 제단 화면을 여는 곳(F2, 마을 장소), 그리고 판이 끝났을 때의 결과 화면 (테스트 기획 9장, Q28, Q31).
    /// - 영구 강화와 선택지 해금은 픽셀 UI 별빛 나무(MetaTreeView)로 옮겼다 (12/4 NK). Upgrades·Unlocks 탭으로 열면 나무가 열린다.
    /// - 맵과 승천·도감은 픽셀 UI MetaAltarView로 옮겼다 (12/8 NK). Maps·Codex로 열면 그 창이 열린다.
    /// - 12/9 NK: 세 화면은 탭으로 묶지 않고 따로 된 창이다.
    ///   별빛 나무 = F2, 마을 해금·상점 장소(F). 맵과 승천 = 마을 게시판 장소(F). 도감 = ESC 메뉴의 '도감' 버튼.
    /// - 사는 것은 판 밖(마을, 판 시작 전)에서만 된다. 판 중에는 보기만 한다.
    /// - 결과 화면은 판이 끝나면 모든 PC에 뜨고, 각자 받은 별빛을 보여 준다.
    ///   12/8 SH: 결과 화면은 금빛 장식 uGUI(RunResultView)로 그린다.
    /// </summary>
    public class MetaView : MonoBehaviour
    {
        public enum Tab { Upgrades, Unlocks, Maps, Codex }

        static MetaView instance;
        RunResult result;
        float resultShownAt;
        RunResultView resultView;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MetaView (F2)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MetaView>();
            instance.resultView = RunResultView.Create(go.transform, () => instance.result = null);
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

        void Update()
        {
            var kb = Keyboard.current;
            // F2: 맵과 승천·도감 창이 열려 있으면 닫고, 아니면 별빛 나무를 열고 닫는다
            if (kb != null && kb.f2Key.wasPressedThisFrame)
            {
                if (MetaAltarView.IsOpen) MetaAltarView.Close();
                else if (MetaTreeView.IsOpen) MetaTreeView.Close();
                else MetaTreeView.Open();
            }
            // 결과 화면: 자동 시험(봇)이면 4초 뒤, 아니면 30초 뒤 스스로 닫힌다
            if (resultView != null && resultView.ShowingEnding && !ChoiceView.AutoPick) resultShownAt = Time.unscaledTime; // 엔딩 보는 동안은 세지 않는다
            if (result != null && Time.unscaledTime - resultShownAt > (ChoiceView.AutoPick ? 4f : 30f)) result = null;
            if (resultView != null) resultView.Sync(result);
        }
    }
}
