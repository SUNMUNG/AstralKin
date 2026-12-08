using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstralKin.Net
{
    /// <summary>
    /// 씬을 넘어가며 접속을 시작하고 끝내는 도우미.
    /// - 타이틀에서 "방 열기 / 참가"를 고르면 여기에 적어 두고 마을(거점) 씬을 연다. 마을 씬의 NetSession이 깨어나면 Consume으로 실제 접속을 시작한다.
    /// - 메뉴에서 "타이틀로 / 마을로"를 고르면 LeaveTo로 방에서 나가고, 남아 있는 NetworkManager를 지운 뒤 씬을 연다.
    /// 지금은 IP 주소로 참가한다. 스팀 초대가 생기면 같은 자리에 붙인다.
    /// </summary>
    public static class SessionLaunch
    {
        public enum Mode { None, Host, Client }

        public const string TitleScene = "Title";
        public const string HubScene = "Hub";

        public static Mode Pending { get; private set; }

        /// <summary>참가하지 못했거나 방에서 끊겨 타이틀로 돌아왔을 때 타이틀에 보여 줄 이유. 타이틀이 읽고 지운다.</summary>
        public static string TitleMessage = "";

        /// <summary>메뉴에서 스스로 나가는 중이면 true. 이때의 끊김은 '쫓겨남'으로 보지 않는다.</summary>
        public static bool Leaving { get; private set; }
        public static string Address { get; private set; } = "127.0.0.1";
        /// <summary>스팀으로 참가할 방장의 스팀 ID (0이면 IP로 참가).</summary>
        public static ulong SteamHost { get; private set; }
        /// <summary>'접속하는 중' 안내에 쓰는 방장 이름이나 주소.</summary>
        public static string TargetLabel { get; private set; } = "";

        /// <summary>마을에서 방을 연다 (혼자 하기 포함).</summary>
        public static void RequestHost() { Pending = Mode.Host; Leaving = false; }

        /// <summary>마을에서 이 주소의 방에 참가한다.</summary>
        public static void RequestJoin(string address)
        {
            Pending = Mode.Client;
            Leaving = false;
            SteamHost = 0;
            Address = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            TargetLabel = Address;
        }

        /// <summary>마을에서 이 스팀 친구(방장)의 방에 스팀으로 참가한다.</summary>
        public static void RequestJoinSteam(ulong hostSteamId, string hostName)
        {
            Pending = Mode.Client;
            Leaving = false;
            SteamHost = hostSteamId;
            TargetLabel = string.IsNullOrEmpty(hostName) ? "스팀 친구" : hostName;
        }

        /// <summary>적어 둔 접속을 시작한다. 시작했으면 true.</summary>
        public static bool Consume(NetSession session)
        {
            if (session == null || Pending == Mode.None || session.IsRunning) return false;
            var mode = Pending;
            Pending = Mode.None;
            if (mode == Mode.Host) return session.StartHost();
            return SteamHost != 0 ? session.StartClientSteam(SteamHost) : session.StartClient(Address);
        }

        /// <summary>빌드 설정에 그 씬이 들어 있는지.</summary>
        public static bool HasScene(string sceneName) =>
            SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/{sceneName}.unity") >= 0;

        /// <summary>방에서 나가고 그 씬으로 간다. 방장이 나가면 방이 닫혀서 다른 사람도 끊긴다.</summary>
        public static void LeaveTo(string sceneName)
        {
            Pending = Mode.None;
            Leaving = true;
            SteamNet.LeaveLobby();
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                if (nm.IsListening) nm.Shutdown();
                // NetworkManager는 씬이 바뀌어도 남을 수 있다. 다음 씬의 것과 겹치지 않게 지운다.
                Object.Destroy(nm.gameObject);
            }
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }
    }
}
