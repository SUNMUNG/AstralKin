using System;
using System.Collections.Generic;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace AstralKin.Map
{
    /// <summary>지나온 방 하나 (지도 그리기용): 격자 칸, 노드 종류, 몇 번째 칸인지.</summary>
    public struct MapCell : INetworkSerializeByMemcpy, IEquatable<MapCell>
    {
        public short x, y;
        public byte type;
        public byte step;

        public Vector2Int Cell => new Vector2Int(x, y);
        public NodeType Type => (NodeType)type;
        public bool Equals(MapCell other) => x == other.x && y == other.y && type == other.type && step == other.step;
        public override bool Equals(object obj) => obj is MapCell other && Equals(other);
        public override int GetHashCode() => (x * 397) ^ (y * 31) ^ (type << 8) ^ step;
    }

    /// <summary>
    /// 한 판의 진행: 노드 지도를 만들고, 방을 격자 위에 실제로 이어 붙여 가며 띄운다 (아이작·세피리아처럼 방이 붙어 있는 방식).
    /// 방장이 소환하는 네트워크 오브젝트다. 진행(지도 seed, 지금 칸, 고른 길, 방)은 방장이 정하고 모두에게 보낸다.
    /// - 방은 한 화면 크기 칸으로 격자에 놓인다. 다음 방은 지금 방의 위·오른쪽·왼쪽 중 비어 있는 칸에 붙는다 (아래로는 가지 않아서 길이 막히지 않는다).
    /// - 전투 노드는 방 2개, 나머지 노드는 방 1개. 전투 방은 방 배치 10개 중에서 랜덤으로 고른다 (바로 앞 방과 겹치지 않게).
    /// - 방을 깨면 나가는 문이 열린다. 쓰러지지 않은 플레이어가 모두 같은 문 앞에 모이면 그 문 너머 방으로 넘어간다.
    ///   들어간 사람은 새 방의 들어온 문 안쪽에 서고, 카메라는 새 방으로 미끄러지듯 옮겨 간다.
    /// - 갈림길에서는 문이 2개 열리고 문마다 방 종류만 보여 준다 (질답지 3-6). 모두가 모인 문이 고른 길이다.
    ///   TEMP: 멀티에서 길을 누가 고를지 기획서에 없어서 "모두 같은 문에 모이기"로 정했다.
    /// - 보스를 깨면 층 클리어. 2층부터(5단계)는 아직 없다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RunDirector : NetworkBehaviour
    {
        public enum Phase : byte { Idle, InRoom, FloorCleared }

        [Header("방 프리팹 (모두 DefaultNetworkPrefabs에 들어 있어야 한다)")]
        [Tooltip("전투 방 배치들. 전투 노드마다 여기서 랜덤으로 2개를 고른다.")]
        [SerializeField] Room[] combatRooms = Array.Empty<Room>();
        [SerializeField] Room eliteRoom;
        [SerializeField] Room shopRoom;
        [SerializeField] Room treasureRoom;
        [SerializeField] Room evolutionRoom;
        [SerializeField] Room bossRoom;

        [Header("진행")]
        [Tooltip("새 방이 생기고 싸움을 시작할 때까지 (초). TEMP: 기획서에 없음.")]
        [SerializeField] float fightStartDelay = 0.8f;
        [Tooltip("격자 한 칸 크기 = 방 크기 (유닛). 640×360 픽셀 = 20×11.25")]
        [SerializeField] Vector2 cellSize = new Vector2(20f, 11.25f);
        [Tooltip("첫 방이 놓이는 자리")]
        [SerializeField] Vector2 origin = Vector2.zero;

        readonly NetworkVariable<int> netSeed = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netFloor = new NetworkVariable<int>(1);
        readonly NetworkVariable<int> netStep = new NetworkVariable<int>(-1);
        readonly NetworkVariable<int> netRoomInNode = new NetworkVariable<int>(0);
        readonly NetworkVariable<double> netRunStartedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<double> netFloorClearedAt = new NetworkVariable<double>(0);
        /// <summary>칸마다 고른 노드 번호.</summary>
        readonly NetworkList<byte> netPath = new NetworkList<byte>();
        /// <summary>이번 층에서 지나온 방들 (지도에 그린다).</summary>
        readonly NetworkList<MapCell> netVisited = new NetworkList<MapCell>();
        readonly NetworkVariable<Phase> netPhase = new NetworkVariable<Phase>(Phase.Idle);
        readonly NetworkVariable<int> netAtDoor = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netNeeded = new NetworkVariable<int>(0);

        public static RunDirector Instance { get; private set; }

        /// <summary>새 판이 시작됐을 때 (모든 PC).</summary>
        public static event Action<RunDirector> RunStarted;

        /// <summary>나가는 문 너머에 무엇이 있는지 (방장만): 같은 노드의 다음 방이면 sameNode, 아니면 다음 칸과 고른 노드 번호.</summary>
        struct ExitTarget
        {
            public bool sameNode;
            public int step;
            public int choice;
        }

        static readonly Room.Side[] Forward = { Room.Side.North, Room.Side.East, Room.Side.West };

        // 방장만 쓰는 값
        Room currentRoom;
        Vector2Int currentCell;
        int lastCombatIndex = -1;
        readonly HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        readonly Dictionary<Room.Side, ExitTarget> exitTargets = new Dictionary<Room.Side, ExitTarget>();
        readonly Dictionary<ulong, byte> atDoor = new Dictionary<ulong, byte>();
        readonly int[] doorCounts = new int[4];
        System.Random rng = new System.Random();

        // 모든 PC
        FloorMap map;
        byte reportedDoor = Room.NoTag;

        public Phase CurrentPhase => netPhase.Value;
        public FloorMap Map => map;
        public int Floor => netFloor.Value;
        /// <summary>지금 칸 (0부터, 아직 시작 전이면 -1).</summary>
        public int Step => netStep.Value;
        /// <summary>지금 노드에서 몇 번째 방인지 (0부터).</summary>
        public int RoomInNode => netRoomInNode.Value;
        public int PathCount => netPath.Count;
        public int ChoiceAt(int step) => step >= 0 && step < netPath.Count ? netPath[step] : -1;
        /// <summary>이번 층에서 지나온 방 수와 i번째 방.</summary>
        public int VisitedCount => netVisited.Count;
        public MapCell VisitedAt(int i) => netVisited[i];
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
        /// <summary>가장 많이 모인 문 앞의 사람 수 / 모여야 하는 사람 수 (안내 문구용, 방장 기준 값을 모두에게 보낸다).</summary>
        public int AtDoorCount => netAtDoor.Value;
        public int NeededAtDoor => netNeeded.Value;

        public Vector2 CellToWorld(Vector2Int cell) => origin + new Vector2(cell.x * cellSize.x, cell.y * cellSize.y);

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
            return (Vector3)origin + new Vector3((index - 1.5f) * 1.5f, -2f, 0f);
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
            netVisited.Clear();
            visited.Clear();
            netRunStartedAt.Value = NetworkManager.ServerTime.Time;
            DespawnCurrentRoom();
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true);
            RunStartedRpc();
            EnterStep(0, 0, Vector2Int.zero, null);
        }

        void EnterStep(int step, int choice, Vector2Int cell, Room.Side? entry)
        {
            netStep.Value = step;
            while (netPath.Count > step) netPath.RemoveAt(netPath.Count - 1);
            netPath.Add((byte)choice);
            netRoomInNode.Value = 0;
            netPhase.Value = Phase.InRoom;
            SpawnRoom(map.Steps[step].Options[choice], cell, entry);
        }

        void SpawnRoom(NodeType type, Vector2Int cell, Room.Side? entry)
        {
            DespawnCurrentRoom();
            var prefab = PrefabFor(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[RunDirector] {FloorMap.NameOf(type)} 방 프리팹이 없습니다.");
                return;
            }

            // 나가는 문: 같은 노드의 다음 방이 남았으면 1개, 다음 칸이 갈림길이면 노드 수만큼, 보스 방이면 없음.
            exitTargets.Clear();
            var exits = new List<Room.Side>();
            var tags = new byte[] { Room.NoTag, Room.NoTag, Room.NoTag, Room.NoTag };
            var free = FreeSides(cell, entry);
            if (netRoomInNode.Value + 1 < FloorMap.RoomsIn(type))
            {
                var side = TakeRandom(free);
                exits.Add(side);
                exitTargets[side] = new ExitTarget { sameNode = true };
            }
            else if (netStep.Value + 1 < map.Steps.Count)
            {
                int next = netStep.Value + 1;
                var options = map.Steps[next].Options;
                for (int k = 0; k < options.Length && free.Count > 0; k++)
                {
                    var side = TakeRandom(free);
                    exits.Add(side);
                    tags[(int)side] = (byte)options[k];
                    exitTargets[side] = new ExitTarget { step = next, choice = k };
                }
            }

            var room = Instantiate(prefab, CellToWorld(cell), Quaternion.identity);
            room.name = $"{prefab.name} ({Step + 1}칸 {FloorMap.NameOf(type)})";
            room.SetLayout(entry, exits, tags);
            room.NetworkObject.Spawn(true);
            currentRoom = room;
            currentCell = cell;
            visited.Add(cell);
            netVisited.Add(new MapCell { x = (short)cell.x, y = (short)cell.y, type = (byte)type, step = (byte)Mathf.Max(0, Step) });
            room.Cleared += OnRoomCleared;
            atDoor.Clear();
            room.Invoke(nameof(Room.StartFight), fightStartDelay);
        }

        /// <summary>위·오른쪽·왼쪽 중 들어온 쪽이 아니고 아직 방이 없던 칸 쪽. 아래로 가지 않으니 위쪽은 늘 비어 있다.</summary>
        List<Room.Side> FreeSides(Vector2Int cell, Room.Side? entry)
        {
            var list = new List<Room.Side>();
            foreach (var side in Forward)
            {
                if (entry.HasValue && side == entry.Value) continue;
                if (visited.Contains(cell + Room.StepOf(side))) continue;
                list.Add(side);
            }
            if (list.Count == 0) list.Add(Room.Side.North);
            return list;
        }

        Room.Side TakeRandom(List<Room.Side> list)
        {
            int i = rng.Next(list.Count);
            var side = list[i];
            list.RemoveAt(i);
            return side;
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

        /// <summary>지금 방의 그 쪽 문으로 나가 옆 칸의 방으로 간다.</summary>
        void Advance(Room.Side side)
        {
            if (!exitTargets.TryGetValue(side, out var target)) return;
            var cell = currentCell + Room.StepOf(side);
            var entry = Room.Opposite(side);
            var node = CurrentNode;
            if (target.sameNode && node != null)
            {
                netRoomInNode.Value++;
                SpawnRoom(node.Value, cell, entry);
            }
            else EnterStep(target.step, target.choice, cell, entry);
        }

        void Update()
        {
            if (!IsSpawned) return;
            ReportDoor();
            if (IsServer) ServerCheckDoor();
        }

        void ServerCheckDoor()
        {
            if (netPhase.Value != Phase.InRoom || currentRoom == null || currentRoom.CurrentState != Room.State.Cleared || exitTargets.Count == 0)
            {
                if (netAtDoor.Value != 0) netAtDoor.Value = 0;
                return;
            }
            Array.Clear(doorCounts, 0, doorCounts.Length);
            int needed = 0;
            foreach (var p in PlayerNetwork.All)
            {
                if (p.IsDown) continue;
                needed++;
                if (atDoor.TryGetValue(p.OwnerClientId, out var side) && side < 4) doorCounts[side]++;
            }
            int best = 0;
            for (int i = 1; i < 4; i++) if (doorCounts[i] > doorCounts[best]) best = i;
            if (netNeeded.Value != needed) netNeeded.Value = needed;
            if (netAtDoor.Value != doorCounts[best]) netAtDoor.Value = doorCounts[best];
            if (needed > 0 && doorCounts[best] >= needed) Advance((Room.Side)best);
        }

        // ---- 모든 PC ----

        /// <summary>이 PC의 플레이어가 어느 열린 문 앞에 있는지 방장에게 알린다.</summary>
        void ReportDoor()
        {
            byte at = Room.NoTag;
            var room = Room.Current;
            if (room != null && room.CurrentState == Room.State.Cleared)
            {
                for (int i = 0; i < 4; i++)
                {
                    var door = room.DoorAt((Room.Side)i);
                    if (door != null && door.isActiveAndEnabled && door.IsOpen && door.LocalPlayerAtDoor) { at = (byte)i; break; }
                }
            }
            if (at == reportedDoor || room == null || !room.IsSpawned) return;
            reportedDoor = at;
            SetAtDoorRpc(at, room.NetworkObjectId);
        }

        /// <summary>어느 문 앞에 있는지 알림 (255면 문 앞이 아님). 방 번호가 지금 방과 다르면(이미 다음 방으로 넘어갔으면) 무시한다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetAtDoorRpc(byte side, ulong roomId, RpcParams rpcParams = default)
        {
            if (currentRoom == null || !currentRoom.IsSpawned || currentRoom.NetworkObjectId != roomId) return;
            atDoor[rpcParams.Receive.SenderClientId] = side;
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

        /// <summary>새 방이 생기면 이 PC의 플레이어를 그 방의 들어온 문 안쪽으로 옮기고, 방 안의 진화의 방에 층 번호를 넣는다.</summary>
        void OnRoomSpawned(Room room)
        {
            reportedDoor = Room.NoTag;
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
