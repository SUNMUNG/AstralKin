using System;
using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Meta;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Story
{
    /// <summary>
    /// 이야기를 게임 흐름에 끼워 넣는 곳 (12/12 NK: 스토리 초안 3안 '끝나지 않는 밤'을 게임 전체에 넣기).
    /// 씬·프리팹은 고치지 않는다. 플레이가 시작되면 스스로 생겨서 씬이 바뀌어도 남는다.
    /// - 마을에 처음 들어오면 인트로 컷신 (세이브마다 한 번, MetaData.storySeen).
    /// - 마을 관측소 옆 현자(Hub_NPC_Sage)에게 상호작용 키로 말을 걸 수 있다. 진행(끝낸 판 수, 블랙홀을 깬 횟수, 진짜 엔딩)에 따라
    ///   이야기가 8단계로 바뀌고, 새 이야기가 있으면 머리 위에 노란 별이 뜬다. 들은 뒤에는 컷신을 다시 볼 수 있다.
    /// - 맵에 들어설 때 맵 이름 카드, 보스가 나타날 때 한 줄 자막, 최종 보스 '별을 삼킨 자'의 말 (시작할 때·체력 절반).
    /// - 첫 엔딩·진짜 엔딩은 판 결과 창 앞에서 컷신으로 (RunResultView가 PlayEnding을 부른다).
    /// 모두 이 PC에서만 보인다 (협동에서도 각자 자기 세이브 기준). 자동 시험(봇·배치 모드)에서는 아무것도 띄우지 않는다.
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        const string SageObjectName = "Hub_NPC_Sage";
        const float Ppu = 32f;

        static StoryDirector instance;

        // 마을
        HubVillage hub;
        HubSpot sageSpot;
        SpriteRenderer sageMark;
        float inHubSince = -1f;
        bool introPlaying;
        int sageIdleIndex;

        // 판
        int shownFloor;
        float cardAt = -1f;
        float nextPoll;
        readonly HashSet<Enemy> announced = new HashSet<Enemy>(); // 이미 글을 띄운 보스
        Enemy finalBoss;
        bool halfSaid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("StoryDirector (이야기)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StoryDirector>();
        }

        // ---- 본 이야기 기록 ----

        public static bool Seen(string id) => MetaSave.Data.storySeen.Contains(id);

        static void Mark(string id)
        {
            if (MetaSave.MarkSeen(MetaSave.Data.storySeen, id)) MetaSave.Save();
        }

        /// <summary>시험용 (F1 창): 본 이야기 기록을 지운다. 다음에 마을에 들어오면 인트로부터 다시 나온다.</summary>
        public static void ForgetAll()
        {
            MetaSave.Data.storySeen.Clear();
            MetaSave.Save();
            if (instance != null) instance.inHubSince = -1f;
        }

        /// <summary>컷신을 다시 본다 (현자 대화, F1 창). 기록은 바꾸지 않는다.</summary>
        public static void Replay(string id) => StoryView.PlayCutscene(StoryText.Find(id), null);

        /// <summary>엔딩 컷신 (판 결과 창 앞). 끝나거나 건너뛰면 onDone.</summary>
        public static void PlayEnding(bool trueEnding, Action onDone)
        {
            var cs = trueEnding ? StoryText.TrueEnding : StoryText.Ending;
            StoryCaption.Clear();
            StoryView.PlayCutscene(cs, () =>
            {
                Mark(cs.Id);
                onDone?.Invoke();
            });
        }

        void OnEnable()
        {
            HubSpot.Used += OnSpotUsed;
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.RunEnded += OnRunEnded;
        }

        void OnDisable()
        {
            HubSpot.Used -= OnSpotUsed;
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.RunEnded -= OnRunEnded;
        }

        void OnRunStarted(RunDirector run)
        {
            // 마을에서 이야기를 보는 중에 방장이 출발하면 닫는다 (던전에서 못 움직이면 안 된다)
            StoryView.Close();
            StoryCaption.Clear();
            ResetRun();
        }

        void OnRunEnded(RunDirector run)
        {
            StoryCaption.Clear();
            ResetRun();
        }

        void ResetRun()
        {
            shownFloor = 0;
            cardAt = -1f;
            announced.Clear();
            finalBoss = null;
            halfSaid = false;
        }

        void Update()
        {
            if (StoryView.Muted) return;
            var run = RunDirector.Instance;
            bool inRun = run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            TickHub(inRun);
            if (inRun) TickRun(run);
            else if (shownFloor != 0 || announced.Count > 0) ResetRun();
        }

        // ---- 마을 ----

        void TickHub(bool inRun)
        {
            var now = HubVillage.Instance;
            if (now != hub)
            {
                hub = now;
                sageSpot = null;
                sageMark = null;
                inHubSince = -1f;
                if (hub != null) BuildSage();
            }
            if (hub == null) return;

            var motor = PlayerMotor.Local;
            if (motor == null || inRun) { inHubSince = -1f; return; }
            if (inHubSince < 0f) inHubSince = Time.unscaledTime;

            if (sageMark != null)
            {
                bool news = !Seen(SageKey(SageStageNow()));
                if (sageMark.enabled != news) sageMark.enabled = news;
                if (news)
                {
                    // 1픽셀씩 위아래로 (픽셀에 맞춰 움직인다)
                    int bob = Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2;
                    sageMark.transform.localPosition = new Vector3(0f, (62f + bob) / Ppu, 0f);
                }
            }

            // 인트로: 이 세이브에서 아직 안 봤으면, 마을에 서고 조금 뒤에 한 번
            if (introPlaying || Seen(StoryText.IntroId)) return;
            if (Time.unscaledTime - inHubSince < 0.8f) return;
            if (StoryView.Blocking || PauseMenu.IsOpen || MetaView.IsOpen || !motor.InputEnabled) return;
            introPlaying = true;
            StoryView.PlayCutscene(StoryText.Intro, () =>
            {
                introPlaying = false;
                Mark(StoryText.IntroId);
                if (HubVillage.Instance != null && sageSpot != null) HubVillage.Instance.Say("관측소 옆 현자에게 말을 걸어 보자.", 5f);
            });
        }

        /// <summary>마을 씬의 현자 그림에 말 걸기 장소와 '새 이야기' 표시를 붙인다 (씬은 고치지 않는다).</summary>
        void BuildSage()
        {
            GameObject sage = null;
            foreach (var sr in FindObjectsByType<SpriteRenderer>())
                if (sr.gameObject.scene == hub.gameObject.scene && sr.name == SageObjectName) { sage = sr.gameObject; break; }
            if (sage == null)
            {
                Debug.LogWarning("[StoryDirector] 마을에서 현자(Hub_NPC_Sage)를 찾지 못해 말 걸기 장소를 만들지 않았다.");
                return;
            }
            var spotGo = new GameObject("StorySpot");
            spotGo.transform.SetParent(sage.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            sageSpot = spotGo.AddComponent<HubSpot>();
            sageSpot.Setup(HubSpot.Kind.Sage, StoryText.Sage, "", 1.5f);

            var art = new MenuKit().Art;
            if (art != null && art.spark != null)
            {
                var markGo = new GameObject("StoryMark");
                markGo.transform.SetParent(sage.transform, false);
                markGo.transform.localPosition = new Vector3(0f, 62f / Ppu, 0f);
                sageMark = markGo.AddComponent<SpriteRenderer>();
                sageMark.sprite = art.spark;
                sageMark.color = MenuKit.Yellow;
                var body = sage.GetComponent<SpriteRenderer>();
                sageMark.sortingLayerID = body.sortingLayerID;
                sageMark.sortingOrder = body.sortingOrder + 1;
                sageMark.enabled = false;
            }
        }

        static int SageStageNow()
        {
            var d = MetaSave.Data;
            return StoryText.SageStage(d.runs, d.clears, d.sawTrueEnding);
        }

        static string SageKey(int stage) => "sage" + stage;

        void OnSpotUsed(HubSpot spot)
        {
            if (spot == null || spot != sageSpot || StoryView.Blocking) return;
            int stage = SageStageNow();
            string key = SageKey(stage);
            var face = StoryArt.Load().sage;
            if (!Seen(key))
            {
                // 이 단계의 이야기를 처음 듣는다
                StoryView.PlayDialog(StoryText.Sage, face, StoryText.SageTalk[stage], null, () => Mark(key));
                return;
            }
            // 이미 들었으면 한마디 + 다시 보기
            var idle = StoryText.SageIdle[stage];
            string line = idle[sageIdleIndex++ % idle.Length];
            var d = MetaSave.Data;
            var choices = new List<(string, Action)>
            {
                ("다시 듣기", () => StoryView.PlayDialog(StoryText.Sage, face, StoryText.SageTalk[stage])),
                ("처음 이야기", () => Replay(StoryText.IntroId)),
            };
            if (d.sawEnding && Seen(StoryText.EndingId)) choices.Add(("엔딩", () => Replay(StoryText.EndingId)));
            if (d.sawTrueEnding && Seen(StoryText.TrueEndingId)) choices.Add(("진짜 엔딩", () => Replay(StoryText.TrueEndingId)));
            choices.Add(("닫기", null));
            StoryView.PlayDialog(StoryText.Sage, face, new[] { line }, choices.ToArray());
        }

        // ---- 판 ----

        void TickRun(RunDirector run)
        {
            float now = Time.unscaledTime;

            // 맵 이름 카드: 대기방을 나와 새 맵에 들어섰을 때
            if (!run.InRestStop && run.Floor != shownFloor)
            {
                shownFloor = run.Floor;
                cardAt = now + 0.9f;
            }
            if (cardAt > 0f && now >= cardAt)
            {
                cardAt = -1f;
                int i = run.IsBlackHole ? StoryText.MapNames.Length - 1 : Mathf.Clamp(shownFloor, 1, StoryText.MapNames.Length - 1) - 1;
                StoryCaption.Card(StoryText.MapNames[i], StoryText.MapLines[i]);
            }

            if (now < nextPoll) return;
            nextPoll = now + 0.3f;
            var d = MetaSave.Data;

            // 보스가 나타났을 때 한 줄
            foreach (var e in Enemy.Alive)
            {
                if (e == null || !e.IsBoss || !announced.Add(e)) continue;
                string name = e.DisplayName;
                if (name == StoryText.Swallower)
                {
                    finalBoss = e;
                    halfSaid = false;
                    if (d.sawTrueEnding) StoryCaption.Say("", StoryText.SwallowerShadow);
                    else foreach (var line in StoryText.SwallowerStart(d.clears, false)) StoryCaption.Say(StoryText.Swallower, line);
                }
                else if (!run.IsBlackHole && StoryText.BossLines.TryGetValue(name ?? "", out var epithet))
                    StoryCaption.Say(name, epithet); // 블랙홀에서는 최종 보스가 흉내 내는 보스들이 나와서 맵 보스 글은 띄우지 않는다
            }

            // 최종 보스 체력 절반
            if (finalBoss != null && !halfSaid && finalBoss.MaxHealth > 0f && finalBoss.Health <= finalBoss.MaxHealth * 0.5f && finalBoss.Health > 0f)
            {
                halfSaid = true;
                if (!d.sawTrueEnding) StoryCaption.Say(StoryText.Swallower, StoryText.SwallowerHalf(d.clears));
            }
        }
    }
}
