using System;
using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstralKin.Net
{
    /// <summary>
    /// 스팀 연결: 스팀이 켜져 있으면 방장이 연 방을 스팀 친구가 IP 없이 들어올 수 있게 한다.
    /// - 게임을 켜면 스팀에 붙는다 (시험용 공용 App ID 480 = Spacewar. 우리 App ID가 나오면 바꾼다).
    /// - 방장이 방을 열면 친구만 보이는 스팀 로비를 하나 만든다. 친구는 타이틀 '참가하기'의 친구 방 목록에서 누르거나 스팀 초대를 수락해 들어온다.
    /// - 실제 게임 데이터는 Facepunch 전송(스팀 릴레이)으로 오간다. 공유기·방화벽 설정이 필요 없다.
    /// 스팀이 꺼져 있거나 실행 인자에 -nosteam이 있으면 예전처럼 IP로만 접속한다.
    /// </summary>
    public class SteamNet : MonoBehaviour
    {
        /// <summary>시험용 공용 App ID (Spacewar). 스팀에서 우리 게임 ID를 받으면 바꾼다.</summary>
        public const uint AppId = 480;
        /// <summary>우리 로비 표시. 같은 480을 쓰는 다른 게임의 로비와 구분한다.</summary>
        const string LobbyKey = "astralkin";

        public struct FriendRoom
        {
            public SteamId Friend;
            public string Name;
            public Lobby Lobby;
        }

        static SteamNet instance;
        static bool disabled;
        float nextInitTry;
        Lobby? lobby;
        bool joining;

        /// <summary>스팀에 붙어 있으면 true.</summary>
        public static bool Available => instance != null && SteamClient.IsValid;
        /// <summary>내 스팀 이름 (없으면 빈 문자열).</summary>
        public static string MyName => Available ? SteamClient.Name : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            disabled = Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-nosteam", StringComparison.OrdinalIgnoreCase));
            if (disabled) return;
            var go = new GameObject("SteamNet");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SteamNet>();
        }

        void Awake()
        {
            TryInit();
            SteamFriends.OnGameLobbyJoinRequested += OnJoinRequested;
            Application.quitting += OnQuit;
        }

        void OnDestroy()
        {
            SteamFriends.OnGameLobbyJoinRequested -= OnJoinRequested;
            Application.quitting -= OnQuit;
            if (instance == this) instance = null;
        }

        static void OnQuit()
        {
            LeaveLobby();
            if (SteamClient.IsValid) SteamClient.Shutdown();
        }

        void TryInit()
        {
            if (SteamClient.IsValid) return;
            nextInitTry = Time.unscaledTime + 5f;
            try
            {
                SteamClient.Init(AppId, false);
                Debug.Log($"[SteamNet] 스팀 연결됨: {SteamClient.Name}");
            }
            catch (Exception e)
            {
                // 스팀이 꺼져 있으면 여기로 온다. IP 접속은 그대로 쓸 수 있다.
                Debug.Log($"[SteamNet] 스팀 없이 실행 (IP 접속만): {e.Message}");
            }
        }

        void Update()
        {
            // 접속을 끝낼 때 Facepunch 전송이 스팀 연결까지 닫는다. 닫혔으면 다시 붙는다.
            if (!SteamClient.IsValid)
            {
                if (Time.unscaledTime >= nextInitTry) TryInit();
                return;
            }
            SteamClient.RunCallbacks();
        }

        // ---- 방장 ----

        /// <summary>방장이 방을 연 뒤 부른다. 친구만 보이는 로비를 만든다.</summary>
        public static async void OpenLobby(int maxPlayers)
        {
            if (!Available) return;
            LeaveLobby();
            try
            {
                var created = await SteamMatchmaking.CreateLobbyAsync(maxPlayers);
                if (!created.HasValue) { Debug.LogWarning("[SteamNet] 로비를 만들지 못했다."); return; }
                var l = created.Value;
                l.SetFriendsOnly();
                l.SetJoinable(true);
                l.SetData(LobbyKey, "1");
                l.SetData("host", SteamClient.SteamId.Value.ToString());
                if (instance != null) instance.lobby = l;
                else l.Leave();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SteamNet] 로비 만들기 실패: {e.Message}");
            }
        }

        /// <summary>스팀 친구 초대 창을 연다 (빌드에서 스팀 오버레이가 켜져 있을 때).</summary>
        public static void OpenInviteOverlay()
        {
            if (!Available || instance == null || !instance.lobby.HasValue) return;
            SteamFriends.OpenGameInviteOverlay(instance.lobby.Value.Id);
        }

        /// <summary>방에서 나갈 때 로비도 나간다.</summary>
        public static void LeaveLobby()
        {
            if (instance == null || !instance.lobby.HasValue) return;
            try { if (SteamClient.IsValid) instance.lobby.Value.Leave(); }
            catch (Exception) { }
            instance.lobby = null;
        }

        // ---- 참가자 ----

        /// <summary>지금 방을 열고 있는 스팀 친구 목록 (같은 App ID로 게임 중이고 로비에 있는 친구).</summary>
        public static List<FriendRoom> FriendRooms()
        {
            var list = new List<FriendRoom>();
            if (!Available) return list;
            foreach (var f in SteamFriends.GetFriends())
            {
                if (!f.IsPlayingThisGame) continue;
                var info = f.GameInfo;
                if (!info.HasValue || !info.Value.Lobby.HasValue) continue;
                list.Add(new FriendRoom { Friend = f.Id, Name = f.Name, Lobby = info.Value.Lobby.Value });
            }
            return list;
        }

        /// <summary>친구 방에 들어간다: 로비에 들어가 방장을 확인한 뒤 마을 씬을 열고 스팀으로 접속한다.</summary>
        public static void Join(Lobby target, string label)
        {
            if (instance != null) instance.JoinLobby(target, label);
        }

        void OnJoinRequested(Lobby target, SteamId friend)
        {
            // 스팀 초대를 수락했을 때. 판이나 마을에 있을 때는 받지 않는다 (타이틀에서만 참가한다).
            if (SceneManager.GetActiveScene().name != SessionLaunch.TitleScene)
            {
                AstralKin.Shared.Notice.Show("초대를 받으려면 타이틀로 나간 뒤 다시 수락해 주세요.", 4f);
                return;
            }
            JoinLobby(target, new Friend(friend).Name);
        }

        async void JoinLobby(Lobby target, string label)
        {
            if (joining || !Available) return;
            joining = true;
            try
            {
                LeaveLobby();
                var result = await target.Join();
                if (result != RoomEnter.Success)
                {
                    SessionLaunch.TitleMessage = "친구 방에 들어가지 못했다 (방이 닫혔거나 가득 찼다).";
                    if (SceneManager.GetActiveScene().name == SessionLaunch.TitleScene) SceneManager.LoadScene(SessionLaunch.TitleScene);
                    return;
                }
                lobby = target;
                var host = target.Owner.Id;
                SessionLaunch.RequestJoinSteam(host.Value, string.IsNullOrEmpty(label) ? target.Owner.Name : label);
                SceneManager.LoadScene(SessionLaunch.HubScene);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SteamNet] 친구 방 참가 실패: {e.Message}");
            }
            finally
            {
                joining = false;
            }
        }
    }
}
