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
    /// 12/12 추가 (NK: "더 구체적으로 다듬고 컷신·애니메이션을 더 자주"):
    /// - 기억 조각 1~5: 1~5맵 보스를 이 세이브에서 처음 잡으면 보스 방에서 바로 (판이 거기서 끝나면 마을에 돌아와서) 컷신. 본 뒤 현자에게 말을 걸면 그 기억 이야기를 한다.
    /// - 처음 모두 쓰러진 뒤 마을에서 '다시 깨어남' 컷신, 블랙홀을 2~4번째 깨고 돌아오면 '하늘이 밝아진다' 컷신.
    /// - 대기방에 들어서면 한 줄 (시작 대기방 = 해설, 맵 사이 대기방 = 별을 삼킨 자의 속삭임).
    /// - 진짜 엔딩 뒤 마을에 돌아오면 해가 뜬다 (HubMoodLighting이 밝기를 바꾸고, 여기서는 처음 한 번 해 뜨는 모습을 보여 주게 한다).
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
        bool cutscenePlaying;
        int sageIdleIndex;

        // 기억 조각 (보스 방에서 바로 보여 줄 것)
        int pendingMemory;
        float memoryAt;

        // 판
        int shownFloor;
        float cardAt = -1f;
        float nextPoll;
        readonly HashSet<Enemy> announced = new HashSet<Enemy>(); // 이미 글을 띄운 보스
        Enemy finalBoss;
        bool halfSaid;
        bool wasRest;
        float restLineAt = -1f;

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

        /// <summary>시험용 (F1 창): 블랙홀을 n번 깬 뒤의 '하늘이 밝아진다' 컷신.</summary>
        public static void ReplaySky(int clears) => StoryView.PlayCutscene(StoryText.Sky(clears), null);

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
            RunDirector.FloorCleared += OnFloorCleared;
            RunSummary.Settled += OnSettled;
        }

        void OnDisable()
        {
            HubSpot.Used -= OnSpotUsed;
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.RunEnded -= OnRunEnded;
            RunDirector.FloorCleared -= OnFloorCleared;
            RunSummary.Settled -= OnSettled;
        }

        /// <summary>맵 보스를 잡았다: 이 세이브에서 그 맵의 기억 조각을 아직 못 봤으면 조금 뒤에 보여 준다.</summary>
        void OnFloorCleared(RunDirector run)
        {
            if (run == null || run.IsBlackHole) return;
            int map = run.Floor;
            if (map < 1 || map > StoryText.MemoryCount || Seen(StoryText.MemoryId(map))) return;
            pendingMemory = map;
            memoryAt = Time.unscaledTime + 2.2f; // 보스가 쓰러지는 모습과 클리어 글자가 지나간 뒤
        }

        /// <summary>판이 정산됐다: 처음 모두 쓰러졌으면 마을에서 '다시 깨어남' 컷신을 보여 줄 것으로 적어 둔다.</summary>
        void OnSettled(RunResult r)
        {
            if (r == null || r.Reason != RunResult.End.Wiped || StoryView.Muted) return;
            if (!Seen(StoryText.ReawakenId)) Mark(ReawakenDue);
        }

        const string ReawakenDue = "reawaken_due";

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
            wasRest = false;
            restLineAt = -1f;
        }

        void Update()
        {
            if (StoryView.Muted) return;
            var run = RunDirector.Instance;
            bool inRun = run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            TickHub(inRun);
            TickMemory(run, inRun);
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
                if (hub != null)
                {
                    BuildSage();
                    // 진짜 엔딩을 봤는데 아침 마을은 아직 못 봤으면 (엔딩 직후 게임을 껐다 켠 경우), 새벽빛에서 시작해 해 뜨는 모습을 보여 준다
                    if (MetaSave.Data.sawTrueEnding && !Seen(StoryText.MorningId)) HubMoodLighting.Rewind(HubMoodLighting.DawnBeforeMorning);
                }
            }
            if (hub == null) return;

            var motor = PlayerMotor.Local;
            if (motor == null || inRun) { inHubSince = -1f; return; }
            if (inHubSince < 0f) inHubSince = Time.unscaledTime;

            if (sageMark != null)
            {
                bool news = !Seen(SageKey(SageStageNow())) || NextSageMemory() > 0;
                if (sageMark.enabled != news) sageMark.enabled = news;
                if (news)
                {
                    // 1픽셀씩 위아래로 (픽셀에 맞춰 움직인다)
                    int bob = Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2;
                    sageMark.transform.localPosition = new Vector3(0f, (62f + bob) / Ppu, 0f);
                }
            }

            // 마을에서 보여 줄 컷신: 마을에 서고 조금 뒤, 한 번에 하나씩 (인트로 → 다시 깨어남 → 밝아지는 하늘)
            if (cutscenePlaying || !CanInterrupt(motor)) return;
            if (Time.unscaledTime - inHubSince < 0.8f) return;
            var d = MetaSave.Data;
            if (!Seen(StoryText.IntroId))
            {
                PlayOnce(StoryText.Intro, () =>
                {
                    if (HubVillage.Instance != null && sageSpot != null) HubVillage.Instance.Say("관측소 옆 현자에게 말을 걸어 보자.", 5f);
                });
                return;
            }
            if (pendingMemory > 0) return; // 기억 조각이 먼저 (TickMemory)
            if (Seen(ReawakenDue) && !Seen(StoryText.ReawakenId))
            {
                PlayOnce(StoryText.Reawaken, null);
                return;
            }
            var sky = d.sawTrueEnding ? null : StoryText.Sky(d.clears);
            if (sky != null && !Seen(sky.Id))
            {
                PlayOnce(sky, null);
                return;
            }
            // 진짜 엔딩 뒤 처음 마을에 섰다: 해가 뜬다 (밝기는 HubMoodLighting이 천천히 올린다)
            if (d.sawTrueEnding && !Seen(StoryText.MorningId))
            {
                Mark(StoryText.MorningId);
                if (HubVillage.Instance != null) HubVillage.Instance.Say("별씨 마을에 아침이 왔다.", 6f);
            }
        }

        /// <summary>지금 컷신을 끼워 넣어도 되는지 (다른 창이 없고, 캐릭터를 움직일 수 있을 때).</summary>
        static bool CanInterrupt(PlayerMotor motor)
        {
            if (motor == null || !motor.InputEnabled || motor.IsDowned) return false;
            if (StoryView.Blocking || PauseMenu.IsOpen || MetaView.IsOpen) return false;
            return ChoiceView.Instance == null || !ChoiceView.Instance.IsOpen;
        }

        void PlayOnce(Cutscene cs, Action after)
        {
            cutscenePlaying = true;
            StoryView.PlayCutscene(cs, () =>
            {
                cutscenePlaying = false;
                inHubSince = Time.unscaledTime + 0.7f; // 다음 컷신이 있으면 조금 쉬었다가
                Mark(cs.Id);
                after?.Invoke();
            });
        }

        /// <summary>
        /// 기억 조각: 보스를 잡고 방이 조용해졌을 때 (포털이 열린 뒤나 대기방), 또는 판이 거기서 끝나 마을에 돌아왔을 때 보여 준다.
        /// 싸움 중인 방에서는 띄우지 않는다 (보는 동안 캐릭터가 멈추므로).
        /// </summary>
        void TickMemory(RunDirector run, bool inRun)
        {
            if (pendingMemory <= 0 || cutscenePlaying || Time.unscaledTime < memoryAt) return;
            if (Seen(StoryText.MemoryId(pendingMemory))) { pendingMemory = 0; return; }
            if (!CanInterrupt(PlayerMotor.Local)) return;
            if (inRun)
            {
                if (run.CurrentPhase != RunDirector.Phase.FloorCleared) return;
            }
            else if (HubVillage.Instance == null || !Seen(StoryText.IntroId) || Time.unscaledTime - inHubSince < 0.8f) return;
            int n = pendingMemory;
            pendingMemory = 0;
            StoryCaption.Clear();
            PlayOnce(StoryText.Memory(n), null);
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
        static string SageMemoryKey(int n) => "sagem" + n;

        /// <summary>기억 조각을 봤는데 현자와 아직 그 이야기를 안 한 것 중 가장 앞의 번호 (없으면 0).</summary>
        static int NextSageMemory()
        {
            for (int n = 1; n <= StoryText.MemoryCount; n++)
                if (Seen(StoryText.MemoryId(n)) && !Seen(SageMemoryKey(n))) return n;
            return 0;
        }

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
            // 새로 본 기억 조각이 있으면 그 이야기
            int memory = NextSageMemory();
            if (memory > 0)
            {
                string memoryKey = SageMemoryKey(memory);
                StoryView.PlayDialog(StoryText.Sage, face, StoryText.SageMemory[memory - 1], null, () => Mark(memoryKey));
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
            if (Seen(StoryText.MemoryId(1)) || Seen(StoryText.MemoryId(2)) || Seen(StoryText.MemoryId(3)) || Seen(StoryText.MemoryId(4)) || Seen(StoryText.MemoryId(5)))
                choices.Add(("기억 조각", () => AskMemory(face)));
            choices.Add(("닫기", null));
            StoryView.PlayDialog(StoryText.Sage, face, new[] { line }, choices.ToArray());
        }

        /// <summary>본 기억 조각 중 하나를 골라 다시 본다.</summary>
        static void AskMemory(Sprite face)
        {
            var choices = new List<(string, Action)>();
            for (int n = 1; n <= StoryText.MemoryCount; n++)
            {
                if (!Seen(StoryText.MemoryId(n))) continue;
                string id = StoryText.MemoryId(n);
                choices.Add(("기억 " + n, () => Replay(id)));
            }
            choices.Add(("닫기", null));
            StoryView.PlayDialog(StoryText.Sage, face, new[] { "어느 기억을 다시 보겠느냐." }, choices.ToArray());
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

            var d = MetaSave.Data;

            // 대기방에 들어섰을 때 한 줄 (시작 대기방 = 해설, 맵 사이 = 별을 삼킨 자의 속삭임)
            if (run.InRestStop != wasRest)
            {
                wasRest = run.InRestStop;
                restLineAt = wasRest ? now + 1.4f : -1f;
            }
            if (restLineAt > 0f && now >= restLineAt && !StoryView.Blocking)
            {
                restLineAt = -1f;
                if (run.InStartRest) StoryCaption.Say("", StoryText.StartRestLine(d.runs, d.sawTrueEnding));
                else if (!d.sawTrueEnding)
                {
                    string whisper = StoryText.RestWhisper(run.Floor, d.runs);
                    if (whisper != null) StoryCaption.Say(StoryText.Swallower, whisper);
                }
            }

            if (now < nextPoll) return;
            nextPoll = now + 0.3f;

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
