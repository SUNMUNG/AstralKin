using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Meta;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.DevTools
{
    /// <summary>
    /// 시험용 치트 패널 (F1). 에디터와 개발 빌드에서만 생긴다.
    /// 기능을 볼 때마다 1맵 처음부터 돌지 않고 원하는 방·맵으로 바로 가서 그 기능만 확인하려고 만들었다 (11/30 요청).
    /// - 판: 원하는 맵부터 시작, 다음 맵, 판 끝내기 (모두에게. 참가자가 누르면 방장 PC가 대신 한다, 12/11)
    /// - 방: 종류별 방으로 모두 옮기기, 지금 방 깨기(방장 캐릭터가 있는 방), 지도 다 보기, 히든 맵 벽 열기 (위와 같다)
    /// - 나: 무적, 체력 가득, 재화 +100, 아이템 3개 (각자)
    /// - 궤도: 자리 효과 아이템 3개, 신화 1개, 일반 3개, 지금 행운 효과 보기, 궤도 방식(이전 궤도 / 별자리 잇기) 고르기 (각자)
    /// - 영구 진행: 별빛 +500, 맵 모두 열기(저장 안 됨), 승천 +1 열기, 아이템 묶음 모두 열기, 세이브 지우기 (각자)
    /// - 진화: 진화의 방 없이 다음 형태로 바로 진화, 히든 모두 해금, 진화의 돌 +1, 1단으로 되돌리기 (각자)
    /// TEMP: 테스트 기획 구현을 확인하는 도구다. 출시 빌드에는 들어가지 않는다 (Debug.isDebugBuild).
    /// 12/10 NK: ESC 메뉴의 디버그 모드(DevMode)가 꺼져 있으면 F1이 열리지 않는다. 끄면 무적·외형 미리보기를 되돌린다.
    /// 12/11 NK: ESC 메뉴의 '디버그 모드' 버튼이 이 창을 연다 (TogglePanel). 켜고 끄기는 창 맨 위 줄로 옮겼다.
    ///   디버그 모드가 꺼져 있어도 메뉴에서는 열린다 (그때는 켜기 줄만 보인다). 내용이 길어서 창 안을 굴려 본다 (스크롤).
    /// </summary>
    public class DevCheats : MonoBehaviour
    {
        static DevCheats instance;

        bool open;
        bool god;
        Vector2 scroll;
        CharacterAnimSet previewBackup; // 외형 미리보기 전에 쓰던 그림 묶음
        GUIStyle label;

        /// <summary>무적 치트가 켜져 있는지.</summary>
        public static bool God => instance != null && instance.god;

        /// <summary>ESC 메뉴의 '디버그 모드' 버튼: 창을 열고 닫는다 (디버그 모드가 꺼져 있어도 연다).</summary>
        public static void TogglePanel()
        {
            if (instance != null) instance.open = !instance.open;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || !(Application.isEditor || Debug.isDebugBuild)) return;
            var go = new GameObject("DevCheats (F1)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DevCheats>();
        }

        void OnEnable() => DevMode.Changed += OnDevModeChanged;
        void OnDisable() => DevMode.Changed -= OnDevModeChanged;

        /// <summary>디버그 모드를 끄면 켜 둔 치트를 되돌린다. 창은 그대로 두어 바로 다시 켤 수 있다.</summary>
        void OnDevModeChanged(bool on)
        {
            if (on) return;
            god = false;
            var meNet = PlayerNetwork.LocalPlayer;
            var meAnim = meNet != null ? meNet.GetComponentInChildren<DirectionalSpriteAnimator>() : null;
            var nebula = AstralKin.Player.NebulaChild.NebulaChildArt.T1;
            if (meAnim != null && nebula != null && meAnim.AnimSet == nebula)
            {
                var form = meNet.Form;
                meAnim.AnimSet = previewBackup != null ? previewBackup : form != null && form.Current != null ? form.Current.animSet : null;
            }
            previewBackup = null;
        }

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void Update()
        {
            if (!DevMode.On) { god = false; return; }
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) open = !open;
            if (god && PlayerMotor.Local != null) PlayerMotor.Local.AddInvulnerable(0.5f);
        }

        void OnGUI()
        {
            if (!open) return;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            var run = RunDirector.Instance;
            const float w = 330f;
            var area = new Rect(Screen.width - w - 10f, 60f, w, Mathf.Min(720f, Screen.height - 70f));
            GUI.Box(area, "디버그 모드 (F1)");
            GUILayout.BeginArea(new Rect(area.x + 8f, area.y + 24f, area.width - 16f, area.height - 30f));

            // 12/11 NK: 켜고 끄기는 메뉴 버튼에서 이 줄로 옮겼다
            GUILayout.BeginHorizontal();
            GUILayout.Label(DevMode.Label, label);
            if (GUILayout.Button(DevMode.On ? "끄기" : "켜기", GUILayout.Width(56f))) DevMode.Toggle();
            if (GUILayout.Button("닫기", GUILayout.Width(56f))) open = false;
            GUILayout.EndHorizontal();
            if (!DevMode.On)
            {
                GUILayout.Label("꺼짐: F1·F4·F5, 치트 멈춤", label);
                GUILayout.EndArea();
                return;
            }
            if (DevMode.ToggleSoundPanel != null && GUILayout.Button("음악·효과음 듣기 (F4)")) DevMode.ToggleSoundPanel();

            scroll = GUILayout.BeginScrollView(scroll);
            if (run == null)
            {
                GUILayout.Label("판 진행(RunDirector)이 아직 없다. 방을 열면 생긴다.", label);
            }
            else
            {
                // 12/11 NK: 참가자도 쓴다. 참가자가 누르면 방장 PC가 대신 한다 (RunDirector.DevCheat)
                if (!IsServer && run.IsSpawned) GUILayout.Label("참가자: 방장 PC가 실행 · 모두에게 적용", label);
                GUILayout.Label("판: 이 맵부터 새로 시작", label);
                GUILayout.BeginHorizontal();
                for (int f = 1; f <= FloorLayout.LastFloor; f++)
                    if (GUILayout.Button(f == FloorLayout.LastFloor ? "블랙홀" : f + "맵")) run.DevCheat(RunDirector.DevOp.StartAt, f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("다음 맵")) run.DevCheat(RunDirector.DevOp.NextFloor);
                if (GUILayout.Button("판 끝내기")) run.DevCheat(RunDirector.DevOp.EndRun);
                GUILayout.EndHorizontal();

                GUILayout.Label("방: 모두 이 방으로", label);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("전투")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Combat);
                if (GUILayout.Button("상점")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Shop);
                if (GUILayout.Button("보물")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Treasure);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("진화")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Evolution);
                if (GUILayout.Button("엘리트")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Elite);
                if (GUILayout.Button("보스")) run.DevCheat(RunDirector.DevOp.Jump, (int)NodeType.Boss);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("보스 후보 (다음에 놓는 맵부터)", label);
                if (GUILayout.Button(AstralKin.Enemies.BossPool.ForcedLabel))
                {
                    // 이 PC 값을 돌리고 방장에게도 같은 값을 보낸다 (보스는 방장 PC가 고른다)
                    AstralKin.Enemies.BossPool.CycleForced();
                    run.DevCheat(RunDirector.DevOp.BossPick, AstralKin.Enemies.BossPool.ForcedIndex);
                }
                GUILayout.EndHorizontal();
                if (run.Layout != null && run.Layout.HiddenIndex >= 0)
                {
                    // 3·4맵: 히든 맵으로 가는 숨겨진 벽
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(run.HiddenOpen ? "히든 벽: 열림" : run.Layout.HiddenWallKind == AstralKin.Rooms.HiddenWall.Breakable ? "히든 벽: 금 간 벽" : "히든 벽: 봉인된 벽", label);
                    if (GUILayout.Button("벽 열기")) run.DevCheat(RunDirector.DevOp.OpenHidden);
                    if (GUILayout.Button("히든 맵으로")) run.DevCheat(RunDirector.DevOp.HiddenJump);
                    GUILayout.EndHorizontal();
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("지금 방 깨기")) run.DevCheat(RunDirector.DevOp.ClearRoom);
                if (GUILayout.Button("지도 다 보기")) run.DevCheat(RunDirector.DevOp.RevealMap);
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("나", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(god ? "무적 끄기" : "무적 켜기")) god = !god;
            if (GUILayout.Button("체력 가득"))
            {
                var me = PlayerNetwork.LocalPlayer;
                if (me != null && me.Health != null) me.Health.ResetFull();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("재화 +100")) RunCurrency.Add(100);
            if (GUILayout.Button("아이템 3개")) GiveItems(3);
            GUILayout.EndHorizontal();
            // 4단계 시험: 자리 효과 아이템, 신화(핵에 넣으면 깨어남), 행운 값
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("자리 효과 3개")) GiveWhere(3, it => it.IsPositionEffect);
            if (GUILayout.Button("신화 1개")) GiveWhere(1, it => it.IsOrbitItem && it.grade == ItemGrade.Mythic);
            if (GUILayout.Button("일반 3개")) GiveWhere(3, it => it.IsOrbitItem && it.grade == ItemGrade.Common);
            GUILayout.EndHorizontal();
            // 12/10 NK 시험: 아이템 등장 연출 (등급별로 하나씩 받아 보기, 끄고 켜기). 켜고 끄기는 이 PC에 저장된다
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(AstralKin.Combat.ItemReveal.Enabled ? "등장 연출 끄기" : "등장 연출 켜기")) AstralKin.Combat.ItemReveal.Enabled = !AstralKin.Combat.ItemReveal.Enabled;
            if (GUILayout.Button("희귀 1개")) GiveWhere(1, it => it.IsOrbitItem && it.grade == ItemGrade.Rare);
            if (GUILayout.Button("전설 1개")) GiveWhere(1, it => it.IsOrbitItem && it.grade == ItemGrade.Legendary);
            GUILayout.EndHorizontal();
            // 12/9 NK 시험: 궤도 방식 고르기 (이전 궤도 = 입구 칸 / 별자리 잇기 = 화살표로 이어진 선만큼 수치 상승). 이 PC에 저장된다
            GUILayout.BeginHorizontal();
            GUILayout.Label("궤도 방식: " + OrbitMode.Label(OrbitMode.Current), label);
            var other = OrbitMode.IsConstellation ? OrbitMode.Kind.Classic : OrbitMode.Kind.Constellation;
            if (GUILayout.Button("→ " + OrbitMode.Label(other)))
            {
                OrbitMode.Current = other;
                PlayerInventory.Local?.Orbit.Refresh();
            }
            GUILayout.EndHorizontal();
            var fx = ItemEffects.Local;
            if (fx != null) GUILayout.Label($"행운: 등급 상승 +{fx.LuckGradeUpPercent:0.#}% · 상자 확률은 {ItemDrops.Map}맵 기준", label);

            // 진화 시험: 진화의 방 없이 바로 진화, 히든 해금, 진화의 돌
            var meNet = PlayerNetwork.LocalPlayer;
            var form = meNet != null ? meNet.Form : null;
            if (form != null && form.Current != null)
            {
                GUILayout.Label($"진화: {form.Current.displayName} ({form.Current.tier}단)", label);
                GUILayout.BeginHorizontal();
                for (int i = 0; i < form.Current.next.Count && i < 2; i++)
                {
                    var next = form.Current.next[i];
                    if (next != null && GUILayout.Button("→ " + next.displayName)) form.Evolve(next);
                }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("히든 모두 해금")) HiddenUnlocks.UnlockAll(form.Character);
                if (GUILayout.Button("진화의 돌 +1")) GiveStone();
                if (GUILayout.Button("1단으로")) form.ResetToBase();
                GUILayout.EndHorizontal();
            }

            // 새 캐릭터 외형 미리보기 (12/10): 내 화면에서만 내 캐릭터 겉모습을 성운의 아이 정지 그림으로 바꾼다.
            // 동작 그림이 없어서 걷거나 공격해도 방향만 바뀌고, 별자리 검 이펙트는 저절로 꺼진다. 다른 사람 화면은 그대로.
            var meAnim = meNet != null ? meNet.GetComponentInChildren<DirectionalSpriteAnimator>() : null;
            var nebula = AstralKin.Player.NebulaChild.NebulaChildArt.T1;
            if (meAnim != null && nebula != null)
            {
                bool previewing = meAnim.AnimSet == nebula;
                if (GUILayout.Button(previewing ? "외형 되돌리기" : "외형 미리보기: 성운의 아이"))
                {
                    if (previewing) meAnim.AnimSet = previewBackup != null ? previewBackup : form != null && form.Current != null ? form.Current.animSet : null;
                    else { previewBackup = meAnim.AnimSet; meAnim.AnimSet = nebula; }
                }
            }

            // 5단계 시험: 영구 진행 (별빛, 해금, 승천, 세이브). 별빛 제단 화면은 F2
            GUILayout.Label($"영구 진행: {MetaRules.Currency} {MetaSave.Starlight}, 열린 맵 {MetaRules.MapName(MetaSave.OpenMaps)}, 승천 {MetaSave.RunAscension}/{MetaSave.OpenAscension} (화면은 F2)", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("별빛 +500")) MetaSave.AddStarlight(500);
            if (GUILayout.Button(MetaSave.AllMapsOpenForTest ? "맵 잠금 되돌리기" : "맵 모두 열기")) MetaSave.AllMapsOpenForTest = !MetaSave.AllMapsOpenForTest;
            if (GUILayout.Button("승천 +1 열기"))
            {
                MetaSave.Data.ascension = Mathf.Min(MetaRules.MaxAscension, MetaSave.Data.ascension + 1);
                MetaSave.Data.ascensionSelected = MetaSave.Data.ascension;
                MetaSave.Commit();
            }
            GUILayout.EndHorizontal();
            // 12/9 NK: 엔딩 전 세이브에서도 승천 20단계를 바로 시험한다 (마을 승천 오브젝트에서 고른다). 저장하지 않는다
            if (GUILayout.Button(MetaSave.AllAscensionOpenForTest ? "승천 잠금 되돌리기" : "승천 모두 열기 (저장 안 됨)"))
                MetaSave.SetAllAscensionOpenForTest(!MetaSave.AllAscensionOpenForTest);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("아이템 묶음 모두 열기"))
            {
                // 별빛 나무의 도감 노드를 모두 최대 단계로 (시험용)
                foreach (var node in MetaTree.Nodes)
                {
                    if (node.Bundles == null) continue;
                    MetaSave.Data.tree.RemoveAll(e => e.id == node.Id);
                    MetaSave.Data.tree.Add(new TreeLevel { id = node.Id, level = node.MaxLevel });
                }
                MetaSave.Commit();
            }
            if (GUILayout.Button("세이브 지우기")) MetaSave.Wipe();
            GUILayout.EndHorizontal();

            // 12/12 NK 스토리: 컷신을 바로 본다 (창은 닫는다). '기록 지우기' = 인트로·현자 이야기를 처음부터 다시
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("컷신: 인트로")) { open = false; AstralKin.Story.StoryDirector.Replay(AstralKin.Story.StoryText.IntroId); }
            if (GUILayout.Button("엔딩")) { open = false; AstralKin.Story.StoryDirector.Replay(AstralKin.Story.StoryText.EndingId); }
            if (GUILayout.Button("진짜 엔딩")) { open = false; AstralKin.Story.StoryDirector.Replay(AstralKin.Story.StoryText.TrueEndingId); }
            if (GUILayout.Button("이야기 기록 지우기")) AstralKin.Story.StoryDirector.ForgetAll();
            GUILayout.EndHorizontal();
            // 12/12 NK 스토리 다듬기: 기억 조각 1~5, 다시 깨어남, 밝아지는 하늘(블랙홀 2~4번째)
            GUILayout.BeginHorizontal();
            GUILayout.Label("기억", label, GUILayout.Width(28));
            for (int n = 1; n <= AstralKin.Story.StoryText.MemoryCount; n++)
                if (GUILayout.Button(n.ToString())) { open = false; AstralKin.Story.StoryDirector.Replay(AstralKin.Story.StoryText.MemoryId(n)); }
            if (GUILayout.Button("다시 깨어남")) { open = false; AstralKin.Story.StoryDirector.Replay(AstralKin.Story.StoryText.ReawakenId); }
            if (GUILayout.Button("하늘 2")) { open = false; AstralKin.Story.StoryDirector.ReplaySky(2); }
            if (GUILayout.Button("3")) { open = false; AstralKin.Story.StoryDirector.ReplaySky(3); }
            if (GUILayout.Button("4")) { open = false; AstralKin.Story.StoryDirector.ReplaySky(4); }
            GUILayout.EndHorizontal();
            // 마을 밝기 미리 보기 (세이브는 바꾸지 않는다): 진짜 엔딩 뒤의 아침 마을을 바로 본다
            GUILayout.BeginHorizontal();
            GUILayout.Label("마을", label, GUILayout.Width(28));
            if (GUILayout.Button("밤")) HubMoodLighting.DayOverride = 0f;
            if (GUILayout.Button("새벽")) HubMoodLighting.DayOverride = HubMoodLighting.DawnBeforeMorning;
            if (GUILayout.Button("아침")) HubMoodLighting.DayOverride = 1f;
            if (GUILayout.Button("세이브대로")) HubMoodLighting.DayOverride = -1f;
            GUILayout.EndHorizontal();

            var room = Room.Current;
            if (run != null && run.Layout != null && room != null)
                GUILayout.Label($"{(run.InRestStop ? "대기방 · " : "")}{(run.IsBlackHole ? "블랙홀" : run.Floor + "맵")} · 방 {run.LocalRoomIndex} · 가 본 방 {run.VisitedCount}/{run.Layout.Rooms.Count} · {room.CurrentState}", label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static void GiveStone()
        {
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;
            foreach (var it in inv.Database.items)
            {
                if (it == null || it.kind != ItemKind.EvolutionStone) continue;
                inv.Acquire(it);
                return;
            }
        }

        /// <summary>조건에 맞는 아이템을 무작위로 count개 준다 (같은 것은 한 번만).</summary>
        static void GiveWhere(int count, System.Predicate<ItemData> match)
        {
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;
            var pool = new System.Collections.Generic.List<ItemData>();
            foreach (var it in inv.Database.items) if (it != null && match(it)) pool.Add(it);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int pick = Random.Range(0, pool.Count);
                inv.Acquire(pool[pick]);
                pool.RemoveAt(pick);
            }
        }

        static void GiveItems(int count)
        {
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;
            for (int i = 0; i < count; i++)
            {
                var item = inv.Database.Roll(DropSource.Chest);
                if (item != null) inv.Acquire(item);
            }
        }
    }
}
