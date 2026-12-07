using System;
using AstralKin.Combat;
using AstralKin.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace AstralKin.Net
{
    /// <summary>
    /// 접속 관리: 방 열기(호스트), 참가, 나가기. 한 명이 방을 열고 나머지가 들어오는 방식이다.
    /// 혼자 할 때도 방을 혼자 여는 것으로 실행한다 (StartHost).
    /// 지금은 IP 주소로 참가한다. 스팀 친구 초대는 다음 작업에서 이 클래스에 붙인다.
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
        bool backToTitle;

        /// <summary>몇 번째 플레이어가 어디에서 시작할지. 방(SH)이 정해 준다. 없으면 가운데 근처.</summary>
        public Func<int, Vector3> SpawnPoint;

        public bool IsRunning => manager != null && manager.IsListening;
        public bool IsHost => manager != null && manager.IsHost;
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
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            HitStop.SuppressFreeze = false;
        }

        void Update()
        {
            HitStop.SuppressFreeze = PlayerNetwork.All.Count > 1;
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

        static string Explain(string reason)
        {
            if (string.IsNullOrEmpty(reason) || reason == "disconnected") return "방장과 연결이 끊겼다 (주소가 틀렸거나 방이 닫혔다).";
            if (reason == "room is full") return $"방이 가득 찼다 (최대 {MaxPlayers}명).";
            return reason;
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
            transport.SetConnectionData("127.0.0.1", port, listenAddress);
            return manager.StartHost();
        }

        /// <summary>방장의 IP 주소로 참가한다.</summary>
        public bool StartClient(string address)
        {
            if (IsRunning) return false;
            LastDisconnectReason = "";
            manager.NetworkConfig.ConnectionApproval = true;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            transport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim(), port);
            return manager.StartClient();
        }

        /// <summary>방에서 나간다. 방장이 나가면 방이 닫힌다.</summary>
        public void Leave()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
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
            if (!ok) response.Reason = inRun && !isHost ? "판이 진행 중이다. 마을로 돌아온 뒤 참가할 수 있다." : "room is full";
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
