using System;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace AstralKin.Map
{
    /// <summary>
    /// 한 판의 진행: 노드 지도를 만들고, 고른 노드의 방을 차례로 띄우고, 방을 깨면 다음 방·다음 노드로 넘긴다.
    /// 방장이 소환하는 네트워크 오브젝트다. 진행(지도 seed, 지금 칸, 고른 길, 방)은 방장이 정하고 모두에게 보낸다.
    /// - 전투 노드는 방 2개, 나머지 노드는 방 1개. 전투 방은 방 배치 10개 중에서 랜덤으로 고른다 (바로 앞 방과 겹치지 않게).
    /// - 방을 깨면 문이 열리고, 쓰러지지 않은 플레이어가 모두 문 앞에 모이면 다음 방으로 넘어간다.
    ///   새 방이 생기면 각자 자기 플레이어를 방의 시작 자리로 옮긴다.
    /// - 갈림길에서는 지도를 띄우고 고른 노드로 간다. TEMP: 누가 고를지는 기획서에 없어서 지금은 방장이 고른다.
    /// - 보스를 깨면 층 클리어. 2층부터(5단계)는 아직 없다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RunDirector : NetworkBehaviour
    {
        public enum Phase : byte { Idle, InRoom, Choosing, FloorCleared }

        [Header("방 프리팹 (모두 DefaultNetworkPrefabs에 들어 있어야 한다)")]
        [Tooltip("전투 방 배치들. 전투 노드마다 여기서 랜덤으로 2개를 고른다.")]
        [SerializeField] Room[] combatRooms = Array.Empty<Room>();
        [SerializeField] Room eliteRoom;
        [SerializeField] Room shopRoom;
        [SerializeField] Room treasureRoom;
        [SerializeField] Room evolutionRoom;
        [SerializeField] Room bossRoom;

        [Header("진행")]
        [Tooltip("새 방이 생기고 싸움을 시작할 때까지 (초)")]
        [SerializeField] float fightStartDelay = 0.8f;
        [Tooltip("방이 놓이는 자리 (한 화면이라 모든 방이 같은 자리에 놓인다)")]
        [SerializeField] Vector2 roomPosition = Vector2.zero;

        readonly NetworkVariable<int> netSeed = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netFloor = new NetworkVariable<int>(1);
        readonly NetworkVariable<int> netStep = new NetworkVariable<int>(-1);
        readonly NetworkVariable<int> netRoomInNode = new NetworkVariable<int>(0);
        readonly NetworkVariable<double> netRunStartedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<double> netFloorClearedAt = new NetworkVariable<double>(0);
        /// <summary>칸마다 고른 노드 번호 (지도에 지나온 길을 그리는 데 쓴다).</summary>
        readonly NetworkList<byte> netPath = new NetworkList<byte>();
        readonly NetworkVariable<Phase> netPhase = new NetworkVariable<Phase>(Phase.Idle);

        public static RunDirector Instance { get; private set; }

        /// <summary>새 판이 시작됐을 때 (모든 PC).</summary>
        public static event Action<RunDirector> RunStarted;

        // 방장만 쓰는 값
        Room currentRoom;
        int lastCombatIndex = -1;
        readonly System.Collections.Generic.HashSet<ulong> atDoor = new System.Collections.Generic.HashSet<ulong>();
        System.Random rng = new System.Random();

        // 모든 PC
        FloorMap map;
        bool reportedAtDoor;

        public Phase CurrentPhase => netPhase.Value;
        public FloorMap Map => map;
        public int Floor => netFloor.Value;
        /// <summary>지금 칸 (0부터, 아직 시작 전이면 -1).</summary>
        public int Step => netStep.Value;
        /// <summary>지금 노드에서 몇 번째 방인지 (0부터).</summary>
        public int RoomInNode => netRoomInNode.Value;
        public int PathCount => netPath.Count;
        public int ChoiceAt(int step) => step >= 0 && step < netPath.Count ? netPath[step] : -1;
        public NodeType? CurrentNode
        {
            get
            {
                if (map == null || Step < 0 || Step >= map.Steps.Count) return null;
                int c = ChoiceAt(Step);
                var opts = map.Steps[Step].Options;
                return c >= 0 && c < opts.Length ? opts[c] : (NodeType?)null;
            }
        }
        /// <summary>판을 시작한 뒤 지난 시간 (층을 깨면 멈춘다).</summary>
        public float RunElapsed
        {
            get
            {
                if (!IsSpawned || netPhase.Value == Phase.Idle) return 0f;
                double end = netPhase.Value == Phase.FloorCleared ? netFloorClearedAt.Value : NetworkManager.ServerTime.Time;
                return (float)(end - netRunStartedAt.Value);
            }
        }
        /// <summary>문 앞에 모인 사람 수 / 모여야 하는 사람 수 (안내 문구용, 방장 기준 값을 모두에게 보낸다).</summary>
        public int AtDoorCount => netAtDoor.Value;
        public int NeededAtDoor => netNeeded.Value;

        readonly NetworkVariable<int> netAtDoor = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netNeeded = new NetworkVariable<int>(0);

        public override void OnNetworkSpawn()
        {
            Instance = this;
            netSeed.OnValueChanged += OnMapChanged;
            netFloor.OnValueChanged += OnMapChanged;
            Room.Spawned += OnRoomSpawned;
            RebuildMap();
            if (IsServer && NetSession.Instance != null) NetSession.Instance.SpawnPoint = SpawnPointForNewPlayer;
        }

        public override void OnNetworkDespawn()
        {
            netSeed.OnValueChanged -= OnMapChanged;
            netFloor.OnValueChanged -= OnMapChanged;
            Room.Spawned -= OnRoomSpawned;
            if (Instance == this) Instance = null;
        }

        void OnMapChanged(int previous, int current)
        {
            RebuildMap();
            // 방이 층 번호보다 먼저 도착할 수 있으므로, 층 번호가 바뀌면 지금 방의 진화의 방에도 다시 넣는다.
            if (Room.Current != null)
                foreach (var evo in Room.Current.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;
        }

        void RebuildMap() => map = netSeed.Value != 0 ? FloorMap.Generate(netFloor.Value, netSeed.Value) : null;

        Vector3 SpawnPointForNewPlayer(int index)
        {
            if (currentRoom != null) return currentRoom.PlayerSpawnPoint(index);
            return (Vector3)roomPosition + new Vector3((index - 1.5f) * 1.5f, -2f, 0f);
        }

        // ---- 방장: 진행 ----

        /// <summary>방장 전용: 새 판을 1층 첫 칸부터 시작한다. 진행 중이던 판은 버린다.</summary>
        public void StartRun()
        {
            if (!IsServer) return;
            int seed;
            do seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue); while (seed == 0);
            rng = new System.Random(seed);
            lastCombatIndex = -1;
            netFloor.Value = 1;
            netSeed.Value = seed;
            RebuildMap();
            netPath.Clear();
            netRunStartedAt.Value = NetworkManager.ServerTime.Time;
            foreach (var item in WorldItem.All.ToArray())
                if (item.IsSpawned) item.NetworkObject.Despawn(true);
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true);
            RunStartedRpc();
            EnterStep(0, 0);
        }

        /// <summary>방장 전용: 갈림길에서 노드를 고른다 (0 또는 1).</summary>
        public void Choose(int option)
        {
            if (!IsServer || netPhase.Value != Phase.Choosing || map == null) return;
            int next = netStep.Value + 1;
            if (next >= map.Steps.Count) return;
            EnterStep(next, Mathf.Clamp(option, 0, map.Steps[next].Options.Length - 1));
        }

        void EnterStep(int step, int choice)
        {
            netStep.Value = step;
            while (netPath.Count > step) netPath.RemoveAt(netPath.Count - 1);
            netPath.Add((byte)choice);
            netRoomInNode.Value = 0;
            netPhase.Value = Phase.InRoom;
            SpawnRoom(map.Steps[step].Options[choice]);
        }

        void SpawnRoom(NodeType type)
        {
            DespawnCurrentRoom();
            var prefab = PrefabFor(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[RunDirector] {FloorMap.NameOf(type)} 방 프리팹이 없습니다. 건너뜁니다.");
                Advance();
                return;
            }
            var room = Instantiate(prefab, roomPosition, Quaternion.identity);
            room.name = $"{prefab.name} ({Step + 1}칸 {FloorMap.NameOf(type)})";
            room.NetworkObject.Spawn(true);
            currentRoom = room;
            room.Cleared += OnRoomCleared;
            atDoor.Clear();
            room.Invoke(nameof(Room.StartFight), fightStartDelay);
        }

        Room PrefabFor(NodeType type)
        {
            switch (type)
            {
                case NodeType.Combat:
                    if (combatRooms.Length == 0) return null;
                    int i = rng.Next(combatRooms.Length);
                    if (combatRooms.Length > 1 && i == lastCombatIndex) i = (i + 1 + rng.Next(combatRooms.Length - 1)) % combatRooms.Length;
                    lastCombatIndex = i;
                    return combatRooms[i];
                case NodeType.Elite: return eliteRoom;
                case NodeType.Shop: return shopRoom;
                case NodeType.Treasure: return treasureRoom;
                case NodeType.Evolution: return evolutionRoom;
                case NodeType.Boss: return bossRoom;
                default: return null;
            }
        }

        void DespawnCurrentRoom()
        {
            if (currentRoom == null) return;
            currentRoom.Cleared -= OnRoomCleared;
            currentRoom.ResetRoom();
            // 방에 남겨 둔 바닥 아이템은 방과 함께 사라진다.
            foreach (var item in WorldItem.All.ToArray())
                if (item.IsSpawned) item.NetworkObject.Despawn(true);
            if (currentRoom.IsSpawned) currentRoom.NetworkObject.Despawn(true);
            currentRoom = null;
        }

        void OnRoomCleared(Room room)
        {
            if (CurrentNode == NodeType.Boss)
            {
                netFloorClearedAt.Value = NetworkManager.ServerTime.Time;
                netPhase.Value = Phase.FloorCleared;
                FloorClearedRpc();
            }
        }

        /// <summary>지금 방을 나가 다음 방(같은 노드) 또는 다음 칸으로 간다.</summary>
        void Advance()
        {
            var node = CurrentNode;
            if (node != null && netRoomInNode.Value + 1 < FloorMap.RoomsIn(node.Value))
            {
                netRoomInNode.Value++;
                SpawnRoom(node.Value);
                return;
            }
            int next = netStep.Value + 1;
            if (map == null || next >= map.Steps.Count)
            {
                netPhase.Value = Phase.FloorCleared;
                return;
            }
            if (map.Steps[next].IsFork) netPhase.Value = Phase.Choosing;
            else EnterStep(next, 0);
        }

        void Update()
        {
            if (!IsSpawned) return;
            ReportDoor();
            if (IsServer) ServerCheckDoor();
        }

        void ServerCheckDoor()
        {
            if (netPhase.Value != Phase.InRoom || currentRoom == null || currentRoom.CurrentState != Room.State.Cleared)
            {
                if (netAtDoor.Value != 0) netAtDoor.Value = 0;
                return;
            }
            if (CurrentNode == NodeType.Boss) return;
            int needed = 0, at = 0;
            foreach (var p in PlayerNetwork.All)
            {
                if (p.IsDown) continue;
                needed++;
                if (atDoor.Contains(p.OwnerClientId)) at++;
            }
            if (netNeeded.Value != needed) netNeeded.Value = needed;
            if (netAtDoor.Value != at) netAtDoor.Value = at;
            if (needed > 0 && at >= needed) Advance();
        }

        // ---- 모든 PC ----

        /// <summary>이 PC의 플레이어가 열린 문 앞에 있는지 방장에게 알린다.</summary>
        void ReportDoor()
        {
            bool at = false;
            var room = Room.Current;
            if (room != null && room.CurrentState == Room.State.Cleared)
            {
                foreach (var door in room.GetComponentsInChildren<RoomDoor>())
                    if (door.LocalPlayerAtDoor) { at = true; break; }
            }
            if (at == reportedAtDoor || room == null || !room.IsSpawned) return;
            reportedAtDoor = at;
            SetAtDoorRpc(at, room.NetworkObjectId);
        }

        /// <summary>문 앞에 있는지 알림. 방 번호가 지금 방과 다르면(이미 다음 방으로 넘어갔으면) 무시한다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetAtDoorRpc(bool at, ulong roomId, RpcParams rpcParams = default)
        {
            if (currentRoom == null || !currentRoom.IsSpawned || currentRoom.NetworkObjectId != roomId) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            if (at) atDoor.Add(sender);
            else atDoor.Remove(sender);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RunStartedRpc()
        {
            RunCurrency.ResetRun();
            RunStarted?.Invoke(this);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FloorClearedRpc()
        {
            Debug.Log($"[RunDirector] {netFloor.Value}층 클리어! {FormatTime(RunElapsed)}");
        }

        /// <summary>새 방이 생기면 이 PC의 플레이어를 그 방의 시작 자리로 옮기고, 방 안의 진화의 방에 층 번호를 넣는다.</summary>
        void OnRoomSpawned(Room room)
        {
            reportedAtDoor = false;
            foreach (var evo in room.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;

            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
            int index = 0;
            foreach (var p in PlayerNetwork.All)
                if (p != me && p.OwnerClientId < me.OwnerClientId) index++;
            Vector3 pos = room.PlayerSpawnPoint(index);
            var nt = me.GetComponent<NetworkTransform>();
            if (nt != null && nt.CanCommitToTransform) nt.Teleport(pos, me.transform.rotation, me.transform.localScale);
            else me.transform.position = pos;
            var body = me.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.position = pos;
                body.linearVelocity = Vector2.zero;
            }
        }

        public static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
