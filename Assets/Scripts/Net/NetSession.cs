using System;
using AstralKin.Combat;
using AstralKin.Player;
using Netcode.Transports.Facepunch;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace AstralKin.Net
{
    /// <summary>
    /// 접속 관리: 방 열기(호스트), 참가, 나가기. 한 명이 방을 열고 나머지가 들어오는 방식이다.
    /// 혼자 할 때도 방을 혼자 여는 것으로 실행한다 (StartHost).
    /// 스팀이 켜져 있으면 스팀 릴레이(Facepunch 전송)로 방을 열고 친구가 IP 없이 들어온다 (SteamNet).
    /// 스팀이 없으면 IP 주소로 참가한다 (UnityTransport, UDP 포트 7777).
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public class NetSession : MonoBehaviour
    {
        /// <summary>한 방의 최대 인원 (기획: 4인).</summary>
        public const int MaxPlayers = 4;

        public static NetSession Instance { get; private set; }

        [Tooltip("방장이 접속을 기다리는 포트")]
        [SerializeField] ushort port = 7777;

        NetworkManager manager;
        UnityTransport transport;
        FacepunchTransport steamTransport;
        bool backToTitle;
        const int ConnectAttempts = 10;

        /// <summary>몇 번째 플레이어가 어디에서 시작할지. 방(SH)이 정해 준다. 없으면 가운데 근처.</summary>
        public Func<int, Vector3> SpawnPoint;

        public bool IsRunning => manager != null && manager.IsListening;
        public bool IsHost => manager != null && manager.IsHost;
        /// <summary>지금 접속이 스팀을 쓰면 true.</summary>
        public bool UsesSteam => manager != null && steamTransport != null && manager.NetworkConfig.NetworkTransport == steamTransport;
        public int PlayerCount => PlayerNetwork.All.Count;
        public ushort Port => port;
        /// <summary>접속이 끊겼을 때의 이유 (없으면 빈 문자열).</summary>
        public string LastDisconnectReason { get; private set; } = "";

        void Awake()
        {
            Instance = this;
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            // 창이 뒤로 가도 게임이 멈추지 않아야 접속이 끊기지 않는다.
            Application.runInBackground = true;
            // 시험용 실행 인자 -port N: 한 PC에서 여러 판을 따로 돌릴 때 포트를 바꾼다 (IP 접속에만 쓰인다).
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-port" && ushort.TryParse(args[i + 1], out ushort p) && p > 0) port = p;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            HitStop.SuppressFreeze = false;
        }

        void Update()
        {
            HitStop.SuppressFreeze = PlayerNetwork.All.Count > 1;
            // 참가자가 아직 방장과 이어지지 않았으면 기다리는 중이라고 알린다 (빈 마을만 보이지 않게).
            if (manager.IsListening && manager.IsClient && !manager.IsServer && !manager.IsConnectedClient)
                AstralKin.Shared.Notice.Show($"방장({SessionLaunch.TargetLabel})에게 접속하는 중…", 0.5f);
            // 참가를 거절당했거나 방장과 끊긴 참가자는 빈 마을에 남지 않고 타이틀로 돌아가 이유를 본다.
            if (backToTitle && !manager.IsListening)
            {
                backToTitle = false;
                if (!SessionLaunch.Leaving && SessionLaunch.HasScene(SessionLaunch.TitleScene))
                {
                    SessionLaunch.TitleMessage = Explain(LastDisconnectReason);
                    SessionLaunch.LeaveTo(SessionLaunch.TitleScene);
                }
            }
        }

        const string InRunReason = "판이 진행 중이다. 마을로 돌아온 뒤 참가할 수 있다.";
        const string FullReason = "room is full";

        // 방장이 보낸 거절 이유만 그대로 보여 주고, 나머지(Netcode 원문 포함)는 짧은 우리 문구로 바꾼다.
        static string Explain(string reason)
        {
            if (reason == InRunReason) return reason;
            if (reason == FullReason) return $"방이 가득 찼다 (최대 {MaxPlayers}명).";
            return "방장에게 접속하지 못했다 (주소가 틀렸거나 방이 닫혔다).";
        }

        /// <summary>
        /// 방을 연다 (혼자 하기 포함). listenAddress가 "0.0.0.0"이면 다른 PC에서 들어올 수 있고,
        /// "127.0.0.1"이면 이 PC 안에서만 들어올 수 있다.
        /// </summary>
        public bool StartHost(string listenAddress = "0.0.0.0")
        {
            if (IsRunning) return false;
            LastDisconnectReason = "";
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            // 스팀이 있으면 스팀으로 연다. 친구는 '참가하기'의 친구 방 목록이나 스팀 초대로 들어온다.
            if (SteamNet.Available)
            {
                UseSteam(0);
                if (manager.StartHost())
                {
                    SteamNet.OpenLobby(MaxPlayers);
                    AstralKin.Shared.Notice.Show("스팀 방을 열었다. 친구는 '참가하기'에서 들어온다.", 6f);
                    return true;
                }
                Debug.LogWarning("[NetSession] 스팀으로 방을 열지 못해 IP로 연다.");
            }
            UseIp();
            transport.SetConnectionData("127.0.0.1", port, listenAddress);
            return manager.StartHost();
        }

        /// <summary>스팀 친구(방장)의 방에 스팀으로 참가한다.</summary>
        public bool StartClientSteam(ulong hostSteamId)
        {
            if (IsRunning || !SteamNet.Available) return false;
            LastDisconnectReason = "";
            manager.NetworkConfig.ConnectionApproval = true;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            UseSteam(hostSteamId);
            return manager.StartClient();
        }

        void UseSteam(ulong target)
        {
            if (steamTransport == null) steamTransport = GetComponent<FacepunchTransport>();
            if (steamTransport == null) steamTransport = gameObject.AddComponent<FacepunchTransport>();
            steamTransport.targetSteamId = target;
            manager.NetworkConfig.NetworkTransport = steamTransport;
        }

        void UseIp() => manager.NetworkConfig.NetworkTransport = transport;

        /// <summary>방장의 IP 주소로 참가한다.</summary>
        public bool StartClient(string address)
        {
            if (IsRunning) return false;
            LastDisconnectReason = "";
            manager.NetworkConfig.ConnectionApproval = true;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            // 주소가 틀렸을 때 기본값(1초 × 60번)만큼 기다리지 않게 약 10초에서 포기한다.
            UseIp();
            transport.MaxConnectAttempts = ConnectAttempts;
            transport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim(), port);
            return manager.StartClient();
        }

        /// <summary>방에서 나간다. 방장이 나가면 방이 닫힌다.</summary>
        public void Leave()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
            SteamNet.LeaveLobby();
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            int index = manager.ConnectedClientsIds.Count;
            bool ok = index < MaxPlayers;
            // 기획 Q32: 동료는 마을(거점)에서만 들어온다. 판이 진행 중이면 받지 않는다 (방장 자신은 판 전에 들어온다).
            var run = AstralKin.Map.RunDirector.Instance;
            bool inRun = run != null && run.IsSpawned && run.CurrentPhase != AstralKin.Map.RunDirector.Phase.Idle;
            bool isHost = request.ClientNetworkId == NetworkManager.ServerClientId;
            if (inRun && !isHost) ok = false;
            response.Approved = ok;
            response.CreatePlayerObject = ok;
            response.Position = SpawnPoint != null ? SpawnPoint(index) : new Vector3((index - 1.5f) * 1.5f, 0f, 0f);
            response.Rotation = Quaternion.identity;
            response.Pending = false;
            if (!ok) response.Reason = inRun && !isHost ? InRunReason : FullReason;
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (manager.IsServer) return;
            LastDisconnectReason = string.IsNullOrEmpty(manager.DisconnectReason) ? "disconnected" : manager.DisconnectReason;
            // 콜백 안에서 NetworkManager를 지우지 않도록 다음 Update에서 타이틀로 보낸다.
            if (!SessionLaunch.Leaving) backToTitle = true;
        }
    }
}
