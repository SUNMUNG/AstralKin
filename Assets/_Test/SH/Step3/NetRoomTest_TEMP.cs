using System.Collections.Generic;
using System.Text;
using AstralKin.Enemies;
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
    /// TEMP: SH 3단계(적 동기화) 테스트용. 노드 지도·메뉴(4~5단계)가 나오면 지운다.
    /// - 접속 전: 방 열기(혼자 하기 포함) / IP로 참가 버튼.
    /// - 방장이 방을 열면 Room_Battle_01을 소환한다. 방장이 Enter를 누르면 싸움 시작, Backspace는 처음부터 다시.
    /// - 화면 왼쪽 위에 접속 상태·방 상태와 적마다 체력을 적어서, 두 PC 화면의 적 체력이 같은지 비교할 수 있다.
    /// - 방을 클리어하면 사람마다 시험용 아이템이 하나씩 떨어진다 (각자 드랍). 주우면 아래 '가방'에 들어가고,
    ///   G를 누르면 마지막 아이템을 발밑에 내려놓는다 (동료가 주울 수 있다).
    ///   가방은 인벤토리(NK 담당)가 나오기 전까지 쓰는 가짜다.
    /// - TEMP 규칙: 모두 쓰러지면 2초 뒤 전원이 체력 가득으로 일어난다 (전멸 뒤 흐름은 기획 미정, NK 테스트 방과 같음).
    /// 실행 인자(빌드 시험용): -shhost 방 열기, -shjoin 주소 참가, -shbot 자동 조종, -shgive 봇이 주운 아이템을 2초 뒤 내려놓음,
    /// -shstart N 방장이 N명이 모이면 자동으로 싸움 시작, -shlog 2초마다 상태를 로그에 남김.
    /// </summary>
    public class NetRoomTest_TEMP : MonoBehaviour
    {
        [SerializeField] Room roomPrefab;
        [SerializeField] string testItemId = "TEMP_item";

        readonly List<string> bag = new List<string>(); // 가짜 가방 (NK의 인벤토리 대신)
        string joinAddress = "127.0.0.1";
        int autoStartPlayers;
        bool autoStarted;
        bool logStatus;
        float nextLog;
        float allDownAt = -1f;
        int clearCount;
        Room hookedRoom;
        GUIStyle style;
        GUIStyle smallStyle;

        public IReadOnlyList<string> Bag => bag;

        void Start()
        {
            var session = NetSession.Instance;
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                nm.OnServerStarted += SpawnRoom;
            }
            // 방장 자신의 플레이어도 방 안에서 시작하도록 미리 자리를 알려 준다 (방은 (0,0)에 놓는다).
            if (session != null && roomPrefab != null) session.SpawnPoint = roomPrefab.PlayerSpawnPoint;
            WorldItem.LocalPickedUp += OnPickedUp;
            PlayerNetwork.AllPlayersDown += OnAllPlayersDown;

            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-shbot":
                        if (GetComponent<NetRoomBot_TEMP>() == null) gameObject.AddComponent<NetRoomBot_TEMP>();
                        break;
                    case "-shgive":
                        NetRoomBot_TEMP.GiveItems = true;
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
            if (nm != null) nm.OnServerStarted -= SpawnRoom;
            WorldItem.LocalPickedUp -= OnPickedUp;
            PlayerNetwork.AllPlayersDown -= OnAllPlayersDown;
            if (hookedRoom != null) hookedRoom.Cleared -= OnRoomCleared;
        }

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void SpawnRoom()
        {
            if (roomPrefab == null) return;
            var room = Instantiate(roomPrefab, Vector3.zero, Quaternion.identity);
            room.NetworkObject.Spawn(true);
            autoStarted = false;
        }

        void Update()
        {
            var room = Room.Current;
            if (room != hookedRoom)
            {
                if (hookedRoom != null) hookedRoom.Cleared -= OnRoomCleared;
                hookedRoom = room;
                if (room != null) room.Cleared += OnRoomCleared;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (IsServer && room != null && kb.enterKey.wasPressedThisFrame) room.StartFight();
                if (IsServer && room != null && kb.backspaceKey.wasPressedThisFrame) Restart(room);
                if (kb.gKey.wasPressedThisFrame) DropLast();
            }

            if (IsServer && room != null && autoStartPlayers > 0 && !autoStarted
                && room.CurrentState == Room.State.Idle && PlayerNetwork.All.Count >= autoStartPlayers)
            {
                autoStarted = true;
                room.Invoke(nameof(Room.StartFight), 2f);
            }

            if (IsServer && allDownAt > 0f && Time.time - allDownAt > 2f)
            {
                allDownAt = -1f;
                foreach (var p in PlayerNetwork.All) p.ServerResetFull();
            }

            if (logStatus && Time.time >= nextLog)
            {
                nextLog = Time.time + 2f;
                Debug.Log("[NetRoomTest] " + StatusLine(room) + " | " + EnemyLine());
            }
        }

        void Restart(Room room)
        {
            room.ResetRoom();
            foreach (var item in WorldItem.All.ToArray())
                if (item.IsSpawned) item.NetworkObject.Despawn(true);
            foreach (var p in PlayerNetwork.All) p.ServerResetFull();
            autoStarted = autoStartPlayers > 0; // 자동 시작은 처음 한 번만
        }

        void OnRoomCleared(Room room)
        {
            Debug.Log($"[NetRoomTest] 방 클리어 {room.Elapsed:0.0}초, 인원 {Room.PlayerCount}명");
            if (!IsServer) return;
            clearCount++;
            WorldItem.ServerSpawnForEachPlayer($"{testItemId}_{clearCount}", room.Center + Vector2.up * 0.5f);
        }

        void OnPickedUp(string itemId) => bag.Add(itemId);

        /// <summary>가방의 마지막 아이템을 발밑에 내려놓는다.</summary>
        public bool DropLast()
        {
            if (bag.Count == 0) return false;
            string id = bag[bag.Count - 1];
            if (!WorldItem.DropFromLocalPlayer(id)) return false;
            bag.RemoveAt(bag.Count - 1);
            Debug.Log($"[NetRoomTest] 아이템을 내려놓았습니다: {id}");
            return true;
        }

        void OnAllPlayersDown()
        {
            if (IsServer) allDownAt = Time.time;
        }

        // ---- 화면 표시 ----

        static string StatusLine(Room room)
        {
            var nm = NetworkManager.Singleton;
            string role = nm == null || !nm.IsListening ? "OFFLINE" : nm.IsHost ? "HOST" : "CLIENT";
            string s = $"{role} 인원 {PlayerNetwork.All.Count}/{NetSession.MaxPlayers}  재화 {RunCurrency.Amount}";
            if (room == null) return s + "  방 없음";
            string state = room.CurrentState switch
            {
                Room.State.Idle => "준비",
                Room.State.Fighting => $"웨이브 {room.WaveIndex + 1}/{room.WaveCount} · 남은 적 {room.AliveCount}",
                _ => "방 클리어!"
            };
            return $"{s}  {state}  {room.Elapsed:0.0}초";
        }

        static string EnemyLine()
        {
            var list = new List<Enemy>(Enemy.Alive);
            list.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            var sb = new StringBuilder("적 체력:");
            foreach (var e in list) sb.Append($" #{e.NetworkObjectId} {e.Health:0}/{e.MaxHealth:0}");
            return sb.ToString();
        }

        void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Color.white } };
            smallStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            float y = 8f;
            var session = NetSession.Instance;
            if (session != null && !session.IsRunning)
            {
                Line(ref y, "접속 안 됨 (SH 3단계 테스트)");
                if (GUI.Button(new Rect(12f, y, 220f, 28f), "방 열기 (혼자 하기도 여기)")) session.StartHost();
                y += 34f;
                joinAddress = GUI.TextField(new Rect(12f, y, 140f, 24f), joinAddress);
                if (GUI.Button(new Rect(158f, y, 74f, 24f), "참가")) session.StartClient(joinAddress);
                y += 30f;
                if (!string.IsNullOrEmpty(session.LastDisconnectReason)) Line(ref y, "끊김: " + session.LastDisconnectReason);
                return;
            }

            var room = Room.Current;
            Line(ref y, StatusLine(room));
            if (session != null && GUI.Button(new Rect(Screen.width - 90f, 8f, 80f, 24f), "나가기")) session.Leave();

            // 적 체력 목록 (두 화면을 나란히 놓고 비교하는 용도)
            var list = new List<Enemy>(Enemy.Alive);
            list.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            foreach (var e in list) Line(ref y, $"  적 #{e.NetworkObjectId}  체력 {e.Health:0}/{e.MaxHealth:0}");

            Line(ref y, bag.Count == 0 ? "가방(가짜): 비었음" : "가방(가짜): " + string.Join(", ", bag) + "   [G] 마지막 것 내려놓기");
            Line(ref y, IsServer ? "[Enter] 싸움 시작   [Backspace] 처음부터 다시" : "싸움 시작·다시 하기는 방장이 합니다");

            // 적 머리 위 체력 숫자
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var e in list)
            {
                Vector3 sp = cam.WorldToScreenPoint((Vector2)e.transform.position + Vector2.up * 1.1f);
                GUI.Label(new Rect(sp.x - 40f, Screen.height - sp.y - 10f, 80f, 20f), $"{e.Health:0}", smallStyle);
            }
        }

        void Line(ref float y, string text)
        {
            GUI.Label(new Rect(12f, y, 1200f, 22f), text, style);
            y += 20f;
        }
    }
}
