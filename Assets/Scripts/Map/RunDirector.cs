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
    /// <summary>지나온 노드 하나 (지도 그리기용): x = 칸 안의 노드 번호, y = 칸 번호.</summary>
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

    /// <summary>지도 화면에서 누가 어느 노드를 골랐는지 (화면에 보여 주기용).</summary>
    public struct RouteVote : INetworkSerializeByMemcpy, IEquatable<RouteVote>
    {
        public ulong client;
        public byte node;

        public bool Equals(RouteVote other) => client == other.client && node == other.node;
        public override bool Equals(object obj) => obj is RouteVote other && Equals(other);
        public override int GetHashCode() => client.GetHashCode() ^ (node << 16);
    }

    /// <summary>
    /// 한 판의 진행: 갈래 지도(RouteMap)를 만들고, 지도 화면에서 고른 던전(방)을 띄운다.
    /// 방장이 소환하는 네트워크 오브젝트다. 진행(지도 seed, 지금 칸, 고른 길, 방)은 방장이 정하고 모두에게 보낸다.
    ///
    /// NK 12/2에 SH의 "방을 격자로 이어 붙이는 방식(아이작형)"을 "갈래 지도에서 던전을 골라 들어가는 방식"으로 바꿨다.
    /// - 판을 시작하면 지도 화면이 뜬다 (Phase.MapSelect). 이어진 다음 칸 노드 중 하나를 고른다.
    ///   여럿이면 쓰러지지 않은 모두가 같은 노드를 골라야 출발한다 (SH의 "같은 문에 모이기"와 같은 규칙. TEMP).
    /// - 고른 노드의 방이 origin 자리에 생긴다. 전투 노드는 넓은 던전(combatDungeons, 화면 3×3장)이고, 나머지는 SH의 방이다.
    ///   방마다 노드의 테마(DungeonTheme)로 칠한다. 카메라는 캐릭터를 따라간다 (RoomCamera).
    /// - 들어온 문(아래)의 반대쪽 출구(위)가 방을 깨면 열린다. 쓰러지지 않은 모두가 출구에 모이면 다시 지도 화면이 뜬다.
    /// - 보스를 깨면 층 클리어. FloorCleared를 알리고, 마을(HubVillage)이 듣고 있으면 EndRun으로 판을 끝낸다.
    ///   2층부터는 아직 없다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RunDirector : NetworkBehaviour
    {
        public enum Phase : byte { Idle, InRoom, FloorCleared, MapSelect }

        [Header("방 프리팹 (모두 DefaultNetworkPrefabs에 들어 있어야 한다)")]
        [Tooltip("넓은 전투 던전 (화면 3×3장). 전투 노드마다 여기서 랜덤으로 고른다. 비어 있으면 아래 전투 방을 쓴다.")]
        [SerializeField] Room[] combatDungeons = Array.Empty<Room>();
        [Tooltip("SH의 한 화면 전투 방 배치들 (combatDungeons가 비어 있을 때만 쓴다).")]
        [SerializeField] Room[] combatRooms = Array.Empty<Room>();
        [SerializeField] Room eliteRoom;
        [SerializeField] Room shopRoom;
        [SerializeField] Room treasureRoom;
        [SerializeField] Room evolutionRoom;
        [SerializeField] Room bossRoom;

        [Header("진행")]
        [Tooltip("새 방이 생기고 싸움을 시작할 때까지 (초). TEMP: 기획서에 없음.")]
        [SerializeField] float fightStartDelay = 0.8f;
        [Tooltip("방이 놓이는 자리")]
        [SerializeField] Vector2 origin = Vector2.zero;

        readonly NetworkVariable<int> netSeed = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netFloor = new NetworkVariable<int>(1);
        readonly NetworkVariable<int> netStep = new NetworkVariable<int>(-1);
        readonly NetworkVariable<int> netRoomInNode = new NetworkVariable<int>(0);
        readonly NetworkVariable<double> netRunStartedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<double> netFloorClearedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<Vector2> netOrigin = new NetworkVariable<Vector2>(Vector2.zero);
        /// <summary>칸마다 고른 노드 번호.</summary>
        readonly NetworkList<byte> netPath = new NetworkList<byte>();
        /// <summary>이번 층에서 지나온 노드들.</summary>
        readonly NetworkList<MapCell> netVisited = new NetworkList<MapCell>();
        readonly NetworkList<RouteVote> netVotes = new NetworkList<RouteVote>();
        readonly NetworkVariable<Phase> netPhase = new NetworkVariable<Phase>(Phase.Idle);
        readonly NetworkVariable<int> netAtDoor = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netNeeded = new NetworkVariable<int>(0);

        public static RunDirector Instance { get; private set; }

        /// <summary>새 판이 시작됐을 때 (모든 PC).</summary>
        public static event Action<RunDirector> RunStarted;
        /// <summary>층을 깼을 때 (모든 PC).</summary>
        public static event Action<RunDirector> FloorCleared;
        /// <summary>판이 끝났을 때 (EndRun, 모든 PC).</summary>
        public static event Action<RunDirector> RunEnded;

        // 방장만 쓰는 값
        Room currentRoom;
        int lastCombatIndex = -1;
        readonly Dictionary<ulong, byte> atDoor = new Dictionary<ulong, byte>();
        readonly Dictionary<ulong, byte> votes = new Dictionary<ulong, byte>();
        readonly int[] doorCounts = new int[4];
        System.Random rng = new System.Random();

        // 모든 PC
        RouteMap route;
        byte reportedDoor = Room.NoTag;

        public Phase CurrentPhase => netPhase.Value;
        /// <summary>칸 종류 뼈대 (SH FloorMap).</summary>
        public FloorMap Map => route?.Steps;
        /// <summary>이번 층의 갈래 지도.</summary>
        public RouteMap Route => route;
        public int Floor => netFloor.Value;
        /// <summary>지금 칸 (0부터, 아직 첫 노드를 고르기 전이면 -1).</summary>
        public int Step => netStep.Value;
        /// <summary>지금 노드에서 몇 번째 방인지 (넓은 던전이 생긴 뒤로는 늘 0).</summary>
        public int RoomInNode => netRoomInNode.Value;
        public int PathCount => netPath.Count;
        /// <summary>그 칸에서 고른 노드 번호.</summary>
        public int ChoiceAt(int step) => step >= 0 && step < netPath.Count ? netPath[step] : -1;
        public int VisitedCount => netVisited.Count;
        public MapCell VisitedAt(int i) => netVisited[i];
        public Vector2 Origin => netOrigin.Value;

        public RouteNode CurrentRouteNode => route != null && Step >= 0 ? route.Node(Step, ChoiceAt(Step)) : null;
        public NodeType? CurrentNode => CurrentRouteNode?.Type;
        /// <summary>지금 방의 던전 테마 번호 (모르면 -1).</summary>
        public int CurrentTheme => CurrentRouteNode?.Theme ?? -1;

        /// <summary>지금 고를 수 있는 다음 노드 번호들 (지도 화면용).</summary>
        public List<int> SelectableNodes()
        {
            var list = new List<int>();
            if (route == null) return list;
            if (Step < 0)
            {
                for (int i = 0; i < route.Layers[0].Count; i++) list.Add(i);
                return list;
            }
            var node = CurrentRouteNode;
            if (node != null && Step + 1 < route.LayerCount) list.AddRange(node.Next);
            return list;
        }

        public int VoteCount => netVotes.Count;
        public RouteVote VoteAt(int i) => netVotes[i];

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
        /// <summary>출구 앞에 모인 사람 수 / 모여야 하는 사람 수. 지도 화면에서는 같은 노드를 고른 사람 수.</summary>
        public int AtDoorCount => netAtDoor.Value;
        public int NeededAtDoor => netNeeded.Value;

        public Vector2 CellToWorld(Vector2Int cell) => netOrigin.Value;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            netSeed.OnValueChanged += OnMapChanged;
            netFloor.OnValueChanged += OnMapChanged;
            Room.Spawned += OnRoomSpawned;
            DungeonSkin.ThemeOf = ThemeOfRoom;
            if (IsServer) netOrigin.Value = origin;
            RebuildMap();
            if (IsServer && NetSession.Instance != null) NetSession.Instance.SpawnPoint = SpawnPointForNewPlayer;
            if (GameUI.RouteMapView.Instance == null) new GameObject("RouteMapView").AddComponent<GameUI.RouteMapView>();
        }

        public override void OnNetworkDespawn()
        {
            netSeed.OnValueChanged -= OnMapChanged;
            netFloor.OnValueChanged -= OnMapChanged;
            Room.Spawned -= OnRoomSpawned;
            if (DungeonSkin.ThemeOf == (Func<Room, int>)ThemeOfRoom) DungeonSkin.ThemeOf = null;
            if (Instance == this) Instance = null;
        }

        int ThemeOfRoom(Room room) => room != null && room == Room.Current ? CurrentTheme : -1;

        void OnMapChanged(int previous, int current)
        {
            RebuildMap();
            if (Room.Current != null)
                foreach (var evo in Room.Current.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;
        }

        void RebuildMap() => route = netSeed.Value != 0 ? RouteMap.Generate(netFloor.Value, netSeed.Value) : null;

        Vector3 SpawnPointForNewPlayer(int index)
        {
            if (currentRoom != null) return currentRoom.PlayerSpawnPoint(index);
            return (Vector3)netOrigin.Value + new Vector3((index - 1.5f) * 1.5f, -2f, 0f);
        }

        // ---- 방장: 진행 ----

        /// <summary>방장 전용: 방을 놓을 자리를 바꾼다 (판을 시작하기 전에).</summary>
        public void SetOrigin(Vector2 value)
        {
            if (!IsServer) return;
            origin = value;
            netOrigin.Value = value;
        }

        /// <summary>방장 전용: 새 판을 1층부터 시작한다. 지도 화면에서 첫 노드를 고른다. 진행 중이던 판은 버린다.</summary>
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
            netStep.Value = -1;
            netRoomInNode.Value = 0;
            netRunStartedAt.Value = NetworkManager.ServerTime.Time;
            DespawnCurrentRoom();
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true);
            RunStartedRpc();
            OpenMap();
        }

        /// <summary>방장 전용: 판을 끝낸다 (방을 치우고 처음 상태로).</summary>
        public void EndRun()
        {
            if (!IsServer) return;
            DespawnCurrentRoom();
            ClearVotes();
            netPhase.Value = Phase.Idle;
            netStep.Value = -1;
            netPath.Clear();
            netVisited.Clear();
            RunEndedRpc();
        }

        void OpenMap()
        {
            ClearVotes();
            netAtDoor.Value = 0;
            netPhase.Value = Phase.MapSelect;
        }

        void ClearVotes()
        {
            votes.Clear();
            netVotes.Clear();
        }

        void EnterStep(int step, int nodeIndex)
        {
            var node = route.Node(step, nodeIndex);
            if (node == null) return;
            ClearVotes();
            netStep.Value = step;
            while (netPath.Count > step) netPath.RemoveAt(netPath.Count - 1);
            netPath.Add((byte)nodeIndex);
            netRoomInNode.Value = 0;
            netVisited.Add(new MapCell { x = (short)nodeIndex, y = (short)step, type = (byte)node.Type, step = (byte)step });
            netPhase.Value = Phase.InRoom;
            SpawnRoom(node.Type);
        }

        void SpawnRoom(NodeType type)
        {
            DespawnCurrentRoom();
            var prefab = PrefabFor(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[RunDirector] {FloorMap.NameOf(type)} 방 프리팹이 없습니다.");
                return;
            }

            // 아래 문으로 들어와서 위 문(출구)으로 나간다. 보스 방은 출구가 없다.
            var exits = new List<Room.Side>();
            if (type != NodeType.Boss) exits.Add(Room.Side.North);

            var room = Instantiate(prefab, (Vector3)netOrigin.Value, Quaternion.identity);
            room.name = $"{prefab.name} ({Step + 1}칸 {FloorMap.NameOf(type)})";
            room.SetLayout(Room.Side.South, exits, null);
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
                    var pool = combatDungeons.Length > 0 ? combatDungeons : combatRooms;
                    if (pool.Length == 0) return null;
                    int i = rng.Next(pool.Length);
                    if (pool.Length > 1 && i == lastCombatIndex) i = (i + 1 + rng.Next(pool.Length - 1)) % pool.Length;
                    lastCombatIndex = i;
                    return pool[i];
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

        void Update()
        {
            if (!IsSpawned) return;
            ReportDoor();
            if (!IsServer) return;
            if (netPhase.Value == Phase.MapSelect) ServerCheckVotes();
            else ServerCheckDoor();
        }

        /// <summary>쓰러지지 않은 사람 수 (혼자면 1).</summary>
        int AliveNeeded()
        {
            int needed = 0;
            foreach (var p in PlayerNetwork.All) if (!p.IsDown) needed++;
            return needed;
        }

        void ServerCheckVotes()
        {
            int needed = AliveNeeded();
            var allowed = SelectableNodes();
            if (allowed.Count == 0)
            {
                if (netNeeded.Value != needed) netNeeded.Value = needed;
                return;
            }
            var counts = new Dictionary<byte, int>();
            foreach (var p in PlayerNetwork.All)
            {
                if (p.IsDown || !votes.TryGetValue(p.OwnerClientId, out var v) || !allowed.Contains(v)) continue;
                counts[v] = counts.TryGetValue(v, out var c) ? c + 1 : 1;
            }
            byte best = 0;
            int bestCount = 0;
            foreach (var kv in counts) if (kv.Value > bestCount) { best = kv.Key; bestCount = kv.Value; }
            if (netNeeded.Value != needed) netNeeded.Value = needed;
            if (netAtDoor.Value != bestCount) netAtDoor.Value = bestCount;
            if (needed > 0 && bestCount >= needed) EnterStep(Step + 1, best);
        }

        void ServerCheckDoor()
        {
            if (netPhase.Value != Phase.InRoom || currentRoom == null || currentRoom.CurrentState != Room.State.Cleared || CurrentNode == NodeType.Boss)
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
            if (needed > 0 && doorCounts[best] >= needed) OpenMap();
        }

        // ---- 모든 PC ----

        /// <summary>이 PC의 플레이어가 지도 화면에서 노드를 고른다 (다시 고르면 바뀐다).</summary>
        public void Vote(int nodeIndex)
        {
            if (!IsSpawned || netPhase.Value != Phase.MapSelect) return;
            VoteRpc((byte)nodeIndex);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void VoteRpc(byte node, RpcParams rpcParams = default)
        {
            if (netPhase.Value != Phase.MapSelect || !SelectableNodes().Contains(node)) return;
            ulong client = rpcParams.Receive.SenderClientId;
            votes[client] = node;
            for (int i = 0; i < netVotes.Count; i++)
            {
                if (netVotes[i].client != client) continue;
                netVotes[i] = new RouteVote { client = client, node = node };
                return;
            }
            netVotes.Add(new RouteVote { client = client, node = node });
        }

        /// <summary>이 PC의 플레이어가 고른 노드 (안 골랐으면 -1).</summary>
        public int MyVote()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return -1;
            for (int i = 0; i < netVotes.Count; i++)
                if (netVotes[i].client == nm.LocalClientId) return netVotes[i].node;
            return -1;
        }

        /// <summary>이 PC의 플레이어가 어느 열린 문(출구) 앞에 있는지 방장에게 알린다.</summary>
        void ReportDoor()
        {
            byte at = Room.NoTag;
            var room = Room.Current;
            if (room != null && room.CurrentState == Room.State.Cleared && netPhase.Value == Phase.InRoom)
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

        /// <summary>어느 문 앞에 있는지 알림 (255면 문 앞이 아님). 방 번호가 지금 방과 다르면 무시한다.</summary>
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
            FloorCleared?.Invoke(this);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RunEndedRpc()
        {
            RunEnded?.Invoke(this);
        }

        /// <summary>새 방이 생기면 테마로 칠하고, 이 PC의 플레이어를 들어온 문 안쪽으로 옮기고, 진화의 방에 층 번호를 넣는다.</summary>
        void OnRoomSpawned(Room room)
        {
            reportedDoor = Room.NoTag;
            DungeonSkin.Attach(room);
            foreach (var evo in room.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;

            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
            int index = 0;
            foreach (var p in PlayerNetwork.All)
                if (p != me && p.OwnerClientId < me.OwnerClientId) index++;
            TeleportLocal(room.PlayerSpawnPoint(index));
        }

        /// <summary>이 PC의 플레이어를 그 자리로 옮긴다 (네트워크 위치도 같이).</summary>
        public static void TeleportLocal(Vector3 pos)
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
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
