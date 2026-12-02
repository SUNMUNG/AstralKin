using AstralKin.Map;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 4단계(노드 지도, 방 이어지기) 테스트용. 메뉴·거점(5단계 이후)이 나오면 지운다.
    /// - 접속 전: 방 열기(혼자 하기 포함) / IP로 참가 버튼.
    /// - 방장이 방을 열면 RunDirector를 소환한다. 방장이 Enter를 누르면 1층 첫 칸부터 판을 시작한다 (진행 중이면 처음부터 다시).
    /// - 방을 깨면 문이 열리고, 모두 같은 문 앞에 모이면 옆 방으로 간다. 갈림길에서는 문이 2개 열리고, 모인 문이 고른 길이다. M을 누르면 큰 지도 (Tab은 NK의 인벤토리).
    /// - TEMP 규칙: 모두 쓰러지면 2초 뒤 전원이 체력 가득으로 일어난다 (전멸 뒤 흐름은 기획 미정, 3단계 테스트와 같음).
    /// 실행 인자(빌드 시험용): -shhost 방 열기, -shjoin 주소 참가, -shbot 자동 조종,
    /// -shstart N 방장이 N명이 모이면 자동으로 판 시작, -shlog 2초마다 상태와 방이 바뀔 때마다 로그.
    /// -shdashtest 8방향 대시를 하며 잔상 프레임을 PNG로 저장 (DashFxTest_TEMP), -shquit 다 찍으면 끄기.
    /// </summary>
    public class RunTest_TEMP : MonoBehaviour
    {
        [SerializeField] RunDirector directorPrefab;
        [Tooltip("TEMP: 별의 아이 기본 공격 2타·3타 그림 묶음 (StarChildCombo_TEMP가 쓴다).")]
        [SerializeField] CharacterAnimSet comboHit2_TEMP;
        [SerializeField] CharacterAnimSet comboHit3_TEMP;
        [Tooltip("TEMP: 이 테스트 씬에서만 쓰는 기본 공격 간격(초). 0이면 NK 설정 그대로. 모션을 보기 쉽게 늦춘 임시값.")]
        [SerializeField] float attackIntervalOverride_TEMP = 0.5f;

        string joinAddress = "127.0.0.1";
        int autoStartPlayers;
        bool autoStarted;
        bool logStatus;
        float nextLog;
        float allDownAt = -1f;
        int loggedStep = -2, loggedRoomInNode = -1;
        GUIStyle style;

        void Start()
        {
            var session = NetSession.Instance;
            var nm = NetworkManager.Singleton;
            if (nm != null) nm.OnServerStarted += SpawnDirector;
            // 방장 자신의 플레이어가 방이 생기기 전에 놓일 자리 (방은 (0,0)에 놓인다).
            if (session != null) session.SpawnPoint = i => new Vector3((i - 1.5f) * 1.5f, -2f, 0f);
            PlayerNetwork.AllPlayersDown += OnAllPlayersDown;

            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-shbot":
                        if (GetComponent<RunBot_TEMP>() == null) gameObject.AddComponent<RunBot_TEMP>();
                        AstralKin.GameUI.ChoiceView.AutoPick = true; // 진화·보상 고르기를 자동으로
                        AstralKin.GameUI.ShopView.AutoBot = true; // 상점에서 하나 사고 닫기
                        AstralKin.GameUI.RouteMapView.AutoPick = true; // 갈래 지도에서 첫 노드 고르기 (NK 12/2)
                        break;
                    case "-shlog":
                        logStatus = true;
                        break;
                    case "-shstart":
                        if (i + 1 < args.Length) int.TryParse(args[i + 1], out autoStartPlayers);
                        break;
                    case "-shhost":
                        session?.StartHost();
                        break;
                    case "-shdashtest":
                        if (GetComponent<DashFxTest_TEMP>() == null) gameObject.AddComponent<DashFxTest_TEMP>();
                        break;
                    case "-shquit":
                        var dashTest = GetComponent<DashFxTest_TEMP>();
                        if (dashTest == null) dashTest = gameObject.AddComponent<DashFxTest_TEMP>();
                        dashTest.QuitWhenDone = true;
                        break;
                    case "-shjoin":
                        if (i + 1 < args.Length) joinAddress = args[i + 1];
                        session?.StartClient(joinAddress);
                        break;
                }
            }
        }

        void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null) nm.OnServerStarted -= SpawnDirector;
            PlayerNetwork.AllPlayersDown -= OnAllPlayersDown;
        }

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void SpawnDirector()
        {
            if (directorPrefab == null) return;
            var director = Instantiate(directorPrefab);
            director.NetworkObject.Spawn(true);
            autoStarted = false;
        }

        // TEMP: 플레이어 프리팹은 시작할 때 NK의 48px TEMP 그림 묶음을 쓰고, 형태의 그림은 진화할 때만 적용된다.
        // 이 테스트 씬에서만 새로 생긴 플레이어에 현재 형태(1단)의 그림 묶음을 한 번 적용해 64px 그림을 바로 본다.
        // NK가 시작 시 형태 그림을 적용하게 바꾸면 지운다.
        readonly System.Collections.Generic.HashSet<PlayerNetwork> formArtApplied = new System.Collections.Generic.HashSet<PlayerNetwork>();

        void ApplyFormArt_TEMP()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || formArtApplied.Contains(p)) continue;
                var form = p.Form != null ? p.Form.Current : null;
                var animator = p.GetComponentInChildren<DirectionalSpriteAnimator>();
                if (form == null || form.animSet == null || animator == null) continue;
                if (animator.AnimSet != form.animSet) animator.AnimSet = form.animSet;
                // TEMP: 내 플레이어에 1~3타 콤보 그림 연결 (Combo_TEMP 폴더 참고).
                if (p.IsOwner && comboHit2_TEMP != null && p.GetComponent<StarChildCombo_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildCombo_TEMP>().Init(p.Motor, animator, form.animSet, comboHit2_TEMP, comboHit3_TEMP);
                // TEMP: 공격 간격을 늦춰 모션을 보기 쉽게 한다. NK 설정 에셋은 건드리지 않고 복사본만 바꾼다 (진화하면 원래 수치로 돌아간다).
                if (p.IsOwner && attackIntervalOverride_TEMP > 0f && p.Motor != null && p.Motor.Config != null)
                {
                    var cfg = Instantiate(p.Motor.Config);
                    cfg.attackInterval = attackIntervalOverride_TEMP;
                    p.Motor.SetConfig(cfg);
                }
                formArtApplied.Add(p);
            }
            formArtApplied.RemoveWhere(x => x == null);
        }

        // TEMP: 대시 잔상(SH 이펙트)을 플레이어에 붙인다. NK가 플레이어 프리팹에 DashAfterimage를 붙이면 지운다.
        void AttachDashAfterimage_TEMP()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                var motor = p.GetComponent<PlayerMotor>();
                if (motor != null && motor.GetComponent<AstralKin.Vfx.DashAfterimage>() == null)
                    motor.gameObject.AddComponent<AstralKin.Vfx.DashAfterimage>();
            }
        }

        // TEMP: NK 인벤토리를 바로 시험하려고 F7로 상자 아이템 3개를 내 플레이어에게 준다 (NK의 공개 API만 쓴다).
        void GiveTestItems_TEMP()
        {
            var inv = AstralKin.Inventory.PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;
            for (int i = 0; i < 3; i++)
            {
                var item = inv.Database.Roll(AstralKin.Inventory.DropSource.Chest);
                if (item != null) inv.Acquire(item);
            }
        }

        void Update()
        {
            ApplyFormArt_TEMP();
            AttachDashAfterimage_TEMP();
            var run = RunDirector.Instance;
            var kb = Keyboard.current;
            if (IsServer && run != null && kb != null && kb.enterKey.wasPressedThisFrame) run.StartRun();
            if (kb != null && kb.f7Key.wasPressedThisFrame) GiveTestItems_TEMP();

            if (IsServer && run != null && autoStartPlayers > 0 && !autoStarted && PlayerNetwork.All.Count >= autoStartPlayers)
            {
                autoStarted = true;
                run.Invoke(nameof(RunDirector.StartRun), 2f);
            }

            if (IsServer && allDownAt > 0f && Time.time - allDownAt > 2f)
            {
                allDownAt = -1f;
                foreach (var p in PlayerNetwork.All) p.ServerResetFull();
            }

            if (logStatus && run != null && (run.Step != loggedStep || run.RoomInNode != loggedRoomInNode))
            {
                loggedStep = run.Step;
                loggedRoomInNode = run.RoomInNode;
                if (run.Step >= 0) LogRoom(run);
            }

            if (logStatus && Time.time >= nextLog)
            {
                nextLog = Time.time + 2f;
                Debug.Log("[RunTest] " + StatusLine());
            }
        }

        /// <summary>칸이나 방이 바뀌면 한 줄 남긴다. 방 오브젝트가 칸 정보보다 먼저 도착할 수 있어서 칸이 바뀐 때를 기준으로 한다.</summary>
        static void LogRoom(RunDirector run)
        {
            var room = Room.Current;
            string node = run.CurrentNode != null ? FloorMap.NameOf(run.CurrentNode.Value) : "?";
            string roomName = room != null ? room.name.Replace("(Clone)", "").Trim() : "없음";
            int obstacles = room != null ? room.ObstaclesPx.Count : 0;
            int waves = room != null ? room.WaveCount : 0;
            string cell = run.VisitedCount > 0 ? $" 격자 {run.VisitedAt(run.VisitedCount - 1).x},{run.VisitedAt(run.VisitedCount - 1).y}" : "";
            Debug.Log($"[RunTest] 새 방: {roomName} ({run.Floor}층 {run.Step + 1}칸 {node}, 방 {run.RoomInNode + 1}{cell}) 판 시간 {RunDirector.FormatTime(run.RunElapsed)}, 장애물 {obstacles}개, 웨이브 {waves}개");
        }

        void OnAllPlayersDown()
        {
            if (IsServer) allDownAt = Time.time;
        }

        static string StatusLine()
        {
            var nm = NetworkManager.Singleton;
            string role = nm == null || !nm.IsListening ? "OFFLINE" : nm.IsHost ? "HOST" : "CLIENT";
            string s = $"{role} 인원 {PlayerNetwork.All.Count}/{NetSession.MaxPlayers}  재화 {RunCurrency.Amount}";
            var run = RunDirector.Instance;
            if (run == null || run.Map == null) return s + "  판 시작 전";
            s += $"  {run.Floor}층 {run.Step + 1}/{run.Map.Steps.Count}칸 방 {run.RoomInNode + 1}  {run.CurrentPhase}  {RunDirector.FormatTime(run.RunElapsed)}";
            var room = Room.Current;
            if (room != null)
            {
                s += room.CurrentState switch
                {
                    Room.State.Idle => "  준비",
                    Room.State.Fighting => $"  웨이브 {room.WaveIndex + 1}/{room.WaveCount} 남은 적 {room.AliveCount}",
                    _ => $"  클리어 문 {run.AtDoorCount}/{run.NeededAtDoor}"
                };
            }
            return s;
        }

        void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            float y = 8f;
            var session = NetSession.Instance;
            if (session != null && !session.IsRunning)
            {
                Line(ref y, "접속 안 됨 (SH 4단계 테스트)");
                if (GUI.Button(new Rect(12f, y, 220f, 28f), "방 열기 (혼자 하기도 여기)")) session.StartHost();
                y += 34f;
                joinAddress = GUI.TextField(new Rect(12f, y, 140f, 24f), joinAddress);
                if (GUI.Button(new Rect(158f, y, 74f, 24f), "참가")) session.StartClient(joinAddress);
                y += 30f;
                if (!string.IsNullOrEmpty(session.LastDisconnectReason)) Line(ref y, "끊김: " + session.LastDisconnectReason);
                return;
            }
            y = Screen.height - 48f;
            Line(ref y, StatusLine());
            Line(ref y, IsServer ? "[Enter] 판 시작 / 처음부터   [M] 큰 지도   [Tab] 인벤토리   [F7] 아이템 3개 (TEMP)   갈림길: 모두 같은 문으로" : "[M] 큰 지도   [Tab] 인벤토리   [F7] 아이템 3개 (TEMP)   판 시작은 방장이 합니다   갈림길: 모두 같은 문으로");
            if (session != null && GUI.Button(new Rect(Screen.width - 90f, Screen.height - 32f, 80f, 24f), "나가기")) session.Leave();
        }

        void Line(ref float y, string text)
        {
            GUI.Label(new Rect(12f, y, 1200f, 22f), text, style);
            y += 18f;
        }
    }
}
