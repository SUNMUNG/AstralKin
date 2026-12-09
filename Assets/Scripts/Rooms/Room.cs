using System;
using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Net;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방 하나: 한 화면 크기의 벽, 적 웨이브, 방 클리어 판정, 문.
    /// 싸움이 시작되면 문이 닫히고, 마지막 웨이브의 적이 다 죽으면 방 클리어가 되고 문이 열린다.
    /// 카메라는 RoomCamera가 Room.Current의 가운데에 고정한다.
    /// 문은 위·오른쪽·아래·왼쪽 벽 가운데에 하나씩 있을 수 있다. 노드 지도(RunDirector)가 방을 놓을 때
    /// 들어온 쪽(닫힌 채로 보임)과 나가는 쪽(클리어하면 열림)을 정한다. 아무도 정하지 않으면 위쪽 문 하나.
    ///
    /// 멀티(SH 3단계): 방은 방장이 소환(Spawn)하는 네트워크 오브젝트다. 싸움 시작, 적 소환, 클리어 판정은 방장만 하고,
    /// 상태(준비·싸움·클리어), 웨이브 번호, 남은 적 수, 시간은 모든 PC에 보낸다. 문은 그 상태를 보고 각자 열고 닫는다.
    /// 적 수와 체력은 PartyScaling으로 인원에 맞춰 늘린다.
    /// 네트워크 없이 씬에 놓아도 혼자서 그대로 돈다.
    ///
    /// 테스트 기획(Q18~Q21, 세피리아 방식): RunDirector가 한 층의 방을 모두 한꺼번에 놓는다 (ConfigureForFloor).
    /// 그때는 방 크기(한 화면·가로 두 화면·가로세로 두 화면)와 문 자리를 층 배치에서 받고, 문 자리의 벽을 뚫어 옆방으로 걸어서 건너간다.
    /// 문은 아직 싸우지 않은 방과 깬 방에서는 열려 있고, 싸우는 동안만 닫힌다 (보스 방은 싸우기 전에도 잠겨 있다).
    /// 그때 Room.Current는 방이 스스로 정하지 않고 RunDirector가 "내 캐릭터가 있는 방"으로 정한다 (DirectorManaged).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class Room : NetworkBehaviour
    {
        public const int PixelsPerUnit = 32;

        public enum State : byte { Idle, Fighting, Cleared }

        /// <summary>문이 나는 벽. 번호 순서대로 비트(1 위, 2 오른쪽, 4 아래, 8 왼쪽)로도 쓴다.</summary>
        public enum Side : byte { North, East, South, West }
        public const byte NoTag = 255;

        /// <summary>화면 한 장 크기 (픽셀). 층 배치의 한 칸.</summary>
        public const int ScreenWidthPx = 640, ScreenHeightPx = 360;
        /// <summary>문 자리에 뚫는 벽의 폭 (픽셀). TEMP: 기획서에 없음.</summary>
        public const int DoorGapPx = 64;
        /// <summary>층 배치 표시: 적도 보상도 없는 방 (시작 방).</summary>
        public const byte FlagPeaceful = 1;
        /// <summary>층 배치 표시: 싸움을 시작하기 전에도 문이 잠겨 있는 방 (보스 방).</summary>
        public const byte FlagSealed = 2;
        /// <summary>층 배치 표시: 히든 맵으로 가는 문의 태그 (Map.NodeType.Hidden과 같은 값). 열리기 전에는 숨겨진 벽이 길을 막는다.</summary>
        public const byte HiddenTag = 7;

        /// <summary>히든 맵으로 가는 숨겨진 벽이 열렸는지. RunDirector가 모든 PC에서 정한다 (SetHiddenWall).</summary>
        public static bool HiddenWallOpen { get; private set; }
        /// <summary>숨겨진 벽의 종류 (HiddenWall.Breakable / HiddenWall.ItemSeal).</summary>
        public static int HiddenWallKind { get; private set; }

        /// <summary>숨겨진 벽의 상태를 정하고 이 PC의 모든 방의 문에 바로 반영한다.</summary>
        public static void SetHiddenWall(bool open, int kind)
        {
            HiddenWallOpen = open;
            HiddenWallKind = kind;
            foreach (var r in FloorRooms)
            {
                if (r == null) continue;
                // 숨겨진 벽이 있는 방은 벽 그림이 바뀐다 (열리기 전에는 문 자리도 벽으로 칠한다): 다시 칠하게 한다
                foreach (var d in r.floorDoorList)
                    if (d.tag == HiddenTag) { r.LayoutVersion++; break; }
                r.ApplyDoors(r.CurrentState);
            }
        }

        /// <summary>층 배치에서 받은 문 하나.</summary>
        public struct FloorDoor
        {
            public Side side;
            /// <summary>그 벽에서 몇 번째 칸인지 (왼쪽·아래부터 0).</summary>
            public int offset;
            /// <summary>문 너머 방 종류 (Map.NodeType 값).</summary>
            public byte tag;
        }

        /// <summary>그 쪽으로 한 칸 옮기면 격자에서 얼마나 움직이는지.</summary>
        public static Vector2Int StepOf(Side side) => side switch
        {
            Side.North => Vector2Int.up,
            Side.East => Vector2Int.right,
            Side.South => Vector2Int.down,
            _ => Vector2Int.left
        };
        public static Side Opposite(Side side) => (Side)(((int)side + 2) % 4);

        [Serializable]
        public class SpawnEntry
        {
            public Enemy prefab;
            [Tooltip("1명일 때 수. 여럿이면 PartyScaling의 수 배율을 곱한다.")]
            [Min(0)] public int count = 1;
            [Tooltip("켜면 무작위 자리 대신 정한 자리(방 가운데 기준 유닛)에 나오고, 인원이 많아도 수가 늘지 않는다 (보스·엘리트용).")]
            public bool fixedPoint;
            public Vector2 point;
        }

        [Serializable]
        public class Wave
        {
            public SpawnEntry[] spawns = Array.Empty<SpawnEntry>();
        }

        /// <summary>장애물 하나 (방 가운데 기준 픽셀, x·y는 왼쪽 아래 모서리).</summary>
        [Serializable]
        public struct ObstaclePx
        {
            public int x, y, width, height;
            public ObstaclePx(int x, int y, int width, int height) { this.x = x; this.y = y; this.width = width; this.height = height; }
            public int xMin => x;
            public int yMin => y;
            public int xMax => x + width;
            public int yMax => y + height;
        }

        [Header("이름")]
        [Tooltip("화면에 보여 줄 방 이름 (예: 전투, 상점). 비우면 보여 주지 않는다.")]
        [SerializeField] string displayName = "";

        [Header("크기 (픽셀)")]
        [Tooltip("방 전체 크기. 640×360 = 한 화면.")]
        [SerializeField] Vector2Int sizePx = new Vector2Int(640, 360);
        [Tooltip("TEMP: 벽 두께는 기획서에 없음. 타일 크기가 정해지면 맞춘다.")]
        [SerializeField] int wallPx = 32;
        [Tooltip("방 안의 장애물 (방 가운데 기준 픽셀. x, y는 왼쪽 아래 모서리). 벽처럼 막힌다. 방 배치마다 다르다.")]
        [SerializeField] ObstaclePx[] obstaclesPx = Array.Empty<ObstaclePx>();

        [Header("방 안에 놓을 것")]
        [Tooltip("방이 생길 때 모든 PC에서 자식으로 만드는 프리팹 (예: NK의 진화의 방). 네트워크 오브젝트가 아닌 것만.")]
        [SerializeField] GameObject[] features = Array.Empty<GameObject>();

        [Header("적")]
        [Tooltip("차례대로 나오는 웨이브. 앞 웨이브를 다 잡으면 다음 웨이브가 나온다.")]
        [SerializeField] Wave[] waves = Array.Empty<Wave>();
        [Tooltip("적이 생기는 곳이 벽에서 떨어진 거리 (유닛)")]
        [SerializeField] float spawnMargin = 1f;
        [Tooltip("적이 플레이어 바로 옆에 생기지 않게 하는 거리 (유닛)")]
        [SerializeField] float minSpawnDistanceFromPlayer = 4f;
        [Tooltip("인원에 따른 적 체력·수 배율. 비우면 인원과 상관없이 1배.")]
        [SerializeField] PartyScaling partyScaling;

        [Header("시작")]
        [Tooltip("켜면 방이 생기자마자 싸움을 시작한다. 끄면 StartFight()를 불러야 시작한다 (노드 지도가 부르게 될 예정).")]
        [SerializeField] bool startOnPlay;
        [SerializeField] float startDelay = 0.5f;

        [Header("플레이어 시작 위치")]
        [Tooltip("방 가운데 기준, 1~4번째 플레이어가 들어올 자리 (유닛)")]
        [SerializeField] Vector2[] playerSpawns =
        {
            new Vector2(-1.5f, -2f), new Vector2(1.5f, -2f), new Vector2(-1.5f, -3.5f), new Vector2(1.5f, -3.5f)
        };

        [Header("문")]
        [Tooltip("벽마다 하나씩 만들어 쓰는 문 프리팹 (위쪽 문 모양 기준, 옆 벽에서는 돌려서 놓는다)")]
        [SerializeField] RoomDoor doorPrefab;

        // 방장이 쓰고 모두가 읽는 값. 시간 값을 상태보다 먼저 둔다 (같은 순간에 바뀌면 시간이 먼저 도착하도록).
        readonly NetworkVariable<double> netStartedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<double> netClearedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<int> netWave = new NetworkVariable<int>(-1);
        readonly NetworkVariable<int> netAlive = new NetworkVariable<int>(0);
        readonly NetworkVariable<State> netState = new NetworkVariable<State>(State.Idle);
        // 문 배치: 들어온 쪽(255면 없음), 나가는 쪽 비트, 나가는 쪽마다 붙는 표시 값(노드 지도가 정함, 쪽마다 1바이트)
        readonly NetworkVariable<byte> netEntry = new NetworkVariable<byte>(NoTag);
        readonly NetworkVariable<byte> netExits = new NetworkVariable<byte>(1);
        readonly NetworkVariable<uint> netExitTags = new NetworkVariable<uint>(uint.MaxValue);
        // 층 배치 (RunDirector가 정한다): 방 번호(-1이면 층 배치가 아님), 크기, 문(문마다 1바이트), 표시, 배치 고르는 값
        readonly NetworkVariable<int> netFloorIndex = new NetworkVariable<int>(-1);
        readonly NetworkVariable<int> netFloorSize = new NetworkVariable<int>(0);
        readonly NetworkVariable<ulong> netFloorDoors = new NetworkVariable<ulong>(0);
        readonly NetworkVariable<byte> netFloorFlags = new NetworkVariable<byte>(0);
        readonly NetworkVariable<int> netFloorVariant = new NetworkVariable<int>(0);

        readonly RoomDoor[] doors = new RoomDoor[4];
        byte entry = NoTag, exits = 1;
        uint exitTags = uint.MaxValue;

        // 층 배치 값 (방장이 소환 전에 정한다)
        int floorIndex = -1;
        int floorSize;
        ulong floorDoors;
        byte floorFlags;
        int floorVariant;
        float floorHealth = 1f, floorCount = 1f;
        /// <summary>보스·엘리트에게만 더 곱하는 체력 배율 (RunDirector가 맵마다 정함).</summary>
        float bossHealth = 1f, eliteHealth = 1f;
        // 승천 규칙 12: 첫 웨이브에 섞어 낼 엘리트 (방장만, 없으면 null)
        Enemy extraElite;
        bool floorApplied;
        int appliedSize, appliedVariant;
        ulong appliedDoors;
        GameObject wallsRoot;
        readonly List<FloorDoor> floorDoorList = new List<FloorDoor>();
        readonly List<RoomDoor> floorDoorObjects = new List<RoomDoor>();
        readonly List<float> gapBuffer = new List<float>();

        // 방장·혼자일 때 쓰는 값
        readonly List<Enemy> alive = new List<Enemy>();
        State state = State.Idle;
        int waveIndex = -1;
        double startedAt;
        double clearedAt;
        bool clearedEventPending; // 참가자: 클리어 시간이 아직 안 왔으면 받은 뒤에 Cleared를 알린다

        /// <summary>지금 플레이어가 있는 방. 카메라와 HUD가 쓴다.</summary>
        public static Room Current { get; private set; }

        /// <summary>층 배치로 놓인 방 전부 (모든 PC).</summary>
        public static readonly List<Room> FloorRooms = new List<Room>();
        /// <summary>
        /// 켜져 있으면 방이 스스로 Current가 되지 않는다. RunDirector가 내 캐릭터가 있는 방을 SetCurrent로 정한다.
        /// </summary>
        public static bool DirectorManaged;
        public static void SetCurrent(Room room) => Current = room;

        /// <summary>네트워크 방이 이 PC에 생겼을 때 (모든 PC). 노드 지도가 플레이어를 방 안으로 옮기는 데 쓴다.</summary>
        public static event Action<Room> Spawned;

        bool IsClientCopy => IsSpawned && !IsServer;
        static bool NetActive
        {
            get
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }
        /// <summary>이 PC가 싸움 진행을 정하는지. 방장이거나, 네트워크 없이 혼자 돌 때 true.</summary>
        public bool RunsLogic => IsSpawned ? IsServer : !NetActive;

        public State CurrentState => IsClientCopy ? netState.Value : state;
        public int WaveIndex => IsClientCopy ? netWave.Value : waveIndex;
        public int WaveCount => waves.Length;
        public int AliveCount => IsClientCopy ? netAlive.Value : alive.Count;
        /// <summary>싸움을 시작한 뒤 지난 시간. 클리어하면 멈춘다. 모든 PC에서 같은 값(방장 시계 기준).</summary>
        public float Elapsed
        {
            get
            {
                var s = CurrentState;
                if (s == State.Idle) return 0f;
                double start = IsClientCopy ? netStartedAt.Value : startedAt;
                double end = s == State.Cleared ? (IsClientCopy ? netClearedAt.Value : clearedAt) : Now;
                return (float)(end - start);
            }
        }

        double Now => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        /// <summary>지금 접속한 플레이어 수 (혼자면 1).</summary>
        public static int PlayerCount => Mathf.Max(1, PlayerNetwork.All.Count);

        public string DisplayName => displayName;
        /// <summary>들어온 쪽 (없으면 null).</summary>
        public Side? EntrySide
        {
            get
            {
                byte e = IsClientCopy ? netEntry.Value : entry;
                return e == NoTag ? (Side?)null : (Side)e;
            }
        }
        byte ExitMask => IsClientCopy ? netExits.Value : exits;
        public bool HasExit(Side side) => (ExitMask & (1 << (int)side)) != 0;
        /// <summary>나가는 쪽에 노드 지도가 붙인 값 (없으면 NoTag).</summary>
        public byte ExitTag(Side side) => (byte)(((IsClientCopy ? netExitTags.Value : exitTags) >> ((int)side * 8)) & 0xFF);
        public RoomDoor DoorAt(Side side) => doors[(int)side];

        // ---- 층 배치 ----
        /// <summary>층 배치에서 이 방의 번호 (층 배치가 아니면 -1).</summary>
        public int FloorIndex => IsClientCopy ? netFloorIndex.Value : floorIndex;
        public bool IsFloorRoom => FloorIndex >= 0;
        byte FloorFlags => IsClientCopy ? netFloorFlags.Value : floorFlags;
        /// <summary>적도 보상도 없는 방인지 (시작 방).</summary>
        public bool Peaceful => (FloorFlags & FlagPeaceful) != 0;
        /// <summary>싸우기 전에도 문이 잠겨 있는 방인지 (보스 방).</summary>
        public bool SealedUntilFight => (FloorFlags & FlagSealed) != 0;
        /// <summary>벽·문이 다시 만들어질 때마다 1씩 오른다 (그림을 다시 칠하는 데 쓴다).</summary>
        public int LayoutVersion { get; private set; }
        public int FloorDoorCount => floorDoorList.Count;
        public FloorDoor FloorDoorSpec(int i) => floorDoorList[i];
        public RoomDoor FloorDoorAt(int i) => i >= 0 && i < floorDoorObjects.Count ? floorDoorObjects[i] : null;
        /// <summary>방 전체(벽 포함), 월드 좌표.</summary>
        public Rect WorldRect => new Rect(Center - SizeUnits / 2f, SizeUnits);
        public bool HasEnemies => waves.Length > 0 && !Peaceful;

        public IReadOnlyList<ObstaclePx> ObstaclesPx => obstaclesPx;
        public Vector2 SizeUnits => (Vector2)sizePx / PixelsPerUnit;
        public float WallUnits => wallPx / (float)PixelsPerUnit;
        public Vector2 Center => transform.position;
        /// <summary>벽 안쪽(걸어 다닐 수 있는 곳), 월드 좌표.</summary>
        public Rect InnerRect
        {
            get
            {
                Vector2 inner = SizeUnits - Vector2.one * WallUnits * 2f;
                return new Rect(Center - inner / 2f, inner);
            }
        }

        /// <summary>싸움이 시작됐을 때 (모든 PC).</summary>
        public event Action<Room> FightStarted;
        /// <summary>새 웨이브가 나왔을 때 (방장·혼자일 때만).</summary>
        public event Action<Room, int> WaveStarted;
        /// <summary>방을 클리어했을 때 (모든 PC).</summary>
        public event Action<Room> Cleared;
        /// <summary>층 배치의 벽·문이 다시 만들어졌을 때 (모든 PC).</summary>
        public event Action<Room> LayoutChanged;

        void Awake()
        {
            BuildWalls();
            foreach (var f in features)
                if (f != null) Instantiate(f, transform);
            BuildDoors();
        }

        /// <summary>
        /// 방장 전용, 소환(Spawn)하기 전에 부른다: 들어온 쪽(null이면 없음), 나가는 쪽들, 나가는 쪽마다 붙일 값(tags[쪽 번호], 없으면 NoTag).
        /// </summary>
        public void SetLayout(Side? entrySide, IReadOnlyList<Side> exitSides, byte[] tags = null)
        {
            entry = entrySide.HasValue ? (byte)entrySide.Value : NoTag;
            exits = 0;
            foreach (var side in exitSides) exits |= (byte)(1 << (int)side);
            exitTags = uint.MaxValue;
            if (tags != null)
            {
                for (int i = 0; i < 4 && i < tags.Length; i++)
                {
                    exitTags &= ~(0xFFu << (i * 8));
                    exitTags |= (uint)tags[i] << (i * 8);
                }
            }
            if (IsSpawned && IsServer) WriteLayout();
            ApplyLayout();
        }

        void WriteLayout()
        {
            netEntry.Value = entry;
            netExits.Value = exits;
            netExitTags.Value = exitTags;
        }

        void BuildDoors()
        {
            if (doorPrefab == null) return;
            Vector2 half = SizeUnits / 2f - Vector2.one * WallUnits / 2f;
            for (int i = 0; i < 4; i++)
            {
                var side = (Side)i;
                Vector2 dir = StepOf(side);
                var door = Instantiate(doorPrefab, transform);
                door.name = $"Door_{side}";
                door.transform.localPosition = new Vector3(dir.x * half.x, dir.y * half.y, 0f);
                door.transform.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
                door.Room = this;
                door.Side = side;
                door.gameObject.SetActive(false);
                doors[i] = door;
            }
            ApplyLayout();
        }

        /// <summary>문 배치에 맞춰 문을 켜고 끈다 (모든 PC).</summary>
        void ApplyLayout()
        {
            if (floorApplied)
            {
                ApplyDoors(CurrentState);
                return;
            }
            var e = EntrySide;
            for (int i = 0; i < 4; i++)
            {
                if (doors[i] == null) continue;
                bool used = HasExit((Side)i) || (e.HasValue && (int)e.Value == i);
                doors[i].gameObject.SetActive(used);
            }
            ApplyDoors(CurrentState);
        }

        void OnNetLayoutChanged(byte previous, byte current) => ApplyLayout();
        void OnNetLayoutChanged(uint previous, uint current) => ApplyLayout();

        void OnEnable()
        {
            if (Current == null && !DirectorManaged) Current = this;
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            FloorRooms.Remove(this);
            base.OnDestroy();
        }

        void Start()
        {
            if (IsSpawned || NetActive) return; // 네트워크일 때는 OnNetworkSpawn에서 시작한다.
            ApplyDoors(State.Idle);
            if (startOnPlay) Invoke(nameof(StartFight), startDelay);
        }

        public override void OnNetworkSpawn()
        {
            if (!DirectorManaged) Current = this;
            if (IsServer)
            {
                // 나중에 들어오는 플레이어가 이 방 안에서 시작하도록 접속 관리(NK)에 자리를 알려 준다.
                if (!DirectorManaged && NetSession.Instance != null) NetSession.Instance.SpawnPoint = PlayerSpawnPoint;
                WriteLayout();
                netFloorSize.Value = floorSize;
                netFloorDoors.Value = floorDoors;
                netFloorFlags.Value = floorFlags;
                netFloorVariant.Value = floorVariant;
                netFloorIndex.Value = floorIndex;
                ApplyLayout();
                if (startOnPlay && !IsFloorRoom) Invoke(nameof(StartFight), startDelay);
            }
            else
            {
                netState.OnValueChanged += OnNetStateChanged;
                netClearedAt.OnValueChanged += OnNetClearedAtChanged;
                netEntry.OnValueChanged += OnNetLayoutChanged;
                netExits.OnValueChanged += OnNetLayoutChanged;
                netExitTags.OnValueChanged += OnNetLayoutChanged;
                netFloorIndex.OnValueChanged += OnNetFloorChanged;
                netFloorSize.OnValueChanged += OnNetFloorChanged;
                netFloorVariant.OnValueChanged += OnNetFloorChanged;
                netFloorDoors.OnValueChanged += OnNetFloorChanged;
                netFloorFlags.OnValueChanged += OnNetFloorChanged;
                ApplyLayout();
            }
            ApplyFloorConfig();
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            netState.OnValueChanged -= OnNetStateChanged;
            netClearedAt.OnValueChanged -= OnNetClearedAtChanged;
            netEntry.OnValueChanged -= OnNetLayoutChanged;
            netExits.OnValueChanged -= OnNetLayoutChanged;
            netExitTags.OnValueChanged -= OnNetLayoutChanged;
            netFloorIndex.OnValueChanged -= OnNetFloorChanged;
            netFloorSize.OnValueChanged -= OnNetFloorChanged;
            netFloorVariant.OnValueChanged -= OnNetFloorChanged;
            netFloorDoors.OnValueChanged -= OnNetFloorChanged;
            netFloorFlags.OnValueChanged -= OnNetFloorChanged;
            FloorRooms.Remove(this);
            if (IsServer && NetSession.Instance != null && NetSession.Instance.SpawnPoint == (Func<int, Vector3>)PlayerSpawnPoint)
                NetSession.Instance.SpawnPoint = null;
            if (Current == this) Current = null;
        }

        /// <summary>몇 번째 플레이어(0부터)가 이 방에서 시작할 자리. 들어온 문이 있으면 그 문 안쪽에 나란히 선다.</summary>
        public Vector3 PlayerSpawnPoint(int index)
        {
            var e = EntrySide;
            if (e.HasValue)
            {
                Vector2 dir = StepOf(e.Value);
                Vector2 half = SizeUnits / 2f - Vector2.one * WallUnits / 2f;
                Vector2 door = Center + new Vector2(dir.x * half.x, dir.y * half.y);
                Vector2 inward = -dir;
                Vector2 lateral = new Vector2(inward.y, -inward.x);
                int k = Mathf.Abs(index) % 4;
                float offset = k == 0 ? -0.6f : k == 1 ? 0.6f : k == 2 ? -1.8f : 1.8f;
                return door + inward * 1.4f + lateral * offset;
            }
            if (playerSpawns == null || playerSpawns.Length == 0) return Center;
            return Center + Mirrored(playerSpawns[Mathf.Abs(index) % playerSpawns.Length]);
        }

        /// <summary>싸움 시작: 문을 닫고 첫 웨이브를 부른다. 적이 없는 방이면 바로 클리어. 방장·혼자일 때만 동작한다.</summary>
        public void StartFight()
        {
            if (!RunsLogic || state != State.Idle) return;
            if (!DirectorManaged) Current = this;
            startedAt = Now;
            if (IsSpawned) netStartedAt.Value = startedAt;
            SetState(State.Fighting);
            if (Peaceful) Clear();
            else NextWave();
        }

        /// <summary>
        /// 처음 상태로 되돌린다: 남은 적을 지우고 문을 연다 (테스트의 "다시 하기"용). 방장·혼자일 때만 동작한다.
        /// </summary>
        public void ResetRoom()
        {
            if (!RunsLogic) return;
            CancelInvoke(nameof(StartFight));
            foreach (var e in alive.ToArray())
            {
                if (e == null) continue;
                e.Died -= OnEnemyDied;
                if (e.IsSpawned) e.NetworkObject.Despawn(true);
                else Destroy(e.gameObject);
            }
            alive.Clear();
            SetWave(-1);
            SyncAlive();
            SetState(State.Idle);
        }

        /// <summary>
        /// 방장·혼자일 때: 싸움을 시작하지 않았으면 시작하고, 남은 웨이브의 적을 모두 죽여 방을 깬다 (시험용 치트).
        /// </summary>
        public void ForceClear()
        {
            if (!RunsLogic) return;
            CancelInvoke(nameof(StartFight));
            if (state == State.Idle) StartFight();
            for (int guard = 0; guard < 50 && state == State.Fighting; guard++)
                foreach (var e in alive.ToArray())
                    if (e != null) e.ForceKill();
        }

        void NextWave()
        {
            SetWave(waveIndex + 1);
            if (waveIndex >= waves.Length)
            {
                Clear();
                return;
            }
            int players = PlayerCount;
            float hp = (partyScaling != null ? partyScaling.HealthMultiplier(players) : 1f) * floorHealth;
            foreach (var entry in waves[waveIndex].spawns)
            {
                if (entry == null || entry.prefab == null) continue;
                var prefab = bossOverride != null && entry.prefab.IsBoss ? bossOverride : entry.prefab;
                int count = partyScaling != null && !entry.fixedPoint ? partyScaling.Count(entry.count, players) : entry.count;
                // 큰 방은 넓이만큼 적이 는다 (층 배치)
                if (!entry.fixedPoint && count > 0 && floorCount != 1f) count = Mathf.Max(1, Mathf.RoundToInt(count * floorCount));
                for (int i = 0; i < count; i++)
                    Spawn(prefab, hp, entry.fixedPoint ? Snap(Center + Mirrored(entry.point)) : PickSpawnPoint());
            }
            if (waveIndex == 0 && extraElite != null) Spawn(extraElite, hp, PickSpawnPoint()); // 승천 규칙 12
            SyncAlive();
            WaveStarted?.Invoke(this, waveIndex);
            if (alive.Count == 0) NextWave();
        }

        Enemy bossOverride;

        /// <summary>방장 전용: 이 방의 보스 자리(IsBoss인 적)에 대신 낼 보스. 맵별 보스 후보(BossPool)에서 고른다. null이면 프리팹 그대로.</summary>
        public void SetBossOverride(Enemy boss) => bossOverride = boss;

        void Spawn(Enemy prefab, float healthMultiplier, Vector2 at)
        {
            if (prefab.IsBoss) healthMultiplier *= bossHealth;
            else if (prefab.IsElite) healthMultiplier *= eliteHealth;
            // 보스·엘리트는 인원이 많아도 수가 늘지 않아서, 일반 몹과 다른 인원 체력 배율을 쓴다 (PartyScaling.bossHealthMultiplier, 12/9 TEMP)
            if ((prefab.IsBoss || prefab.IsElite) && partyScaling != null) healthMultiplier *= partyScaling.BossHealthRatio(PlayerCount);
            Enemy enemy;
            if (IsSpawned)
            {
                // 네트워크 오브젝트는 네트워크 오브젝트가 아닌 부모 밑에 둘 수 없어서 맨 위에 만든다.
                enemy = Instantiate(prefab, at, Quaternion.identity);
                enemy.ApplyHealthMultiplier(healthMultiplier);
                enemy.NetworkObject.Spawn(true);
            }
            else
            {
                enemy = Instantiate(prefab, at, Quaternion.identity, transform);
                enemy.ApplyHealthMultiplier(healthMultiplier);
            }
            alive.Add(enemy);
            enemy.Died += OnEnemyDied;
        }

        Vector2 PickSpawnPoint()
        {
            Rect r = InnerRect;
            r.xMin += spawnMargin; r.xMax -= spawnMargin;
            r.yMin += spawnMargin; r.yMax -= spawnMargin;
            Vector2 best = r.center;
            float bestDist = -1f;
            for (int i = 0; i < 20; i++)
            {
                var p = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), UnityEngine.Random.Range(r.yMin, r.yMax));
                if (InsideObstacle(p, 0.5f)) continue;
                float d = DistanceToNearestPlayer(p);
                if (d >= minSpawnDistanceFromPlayer) return Snap(p);
                if (d > bestDist) { bestDist = d; best = p; }
            }
            return Snap(best);
        }

        /// <summary>점 p가 장애물(여유 margin 유닛 포함) 안에 있는지.</summary>
        public bool InsideObstacle(Vector2 p, float margin = 0f)
        {
            Vector2 local = (p - Center) * PixelsPerUnit;
            float m = margin * PixelsPerUnit;
            foreach (var o in obstaclesPx)
            {
                if (local.x >= o.xMin - m && local.x <= o.xMax + m && local.y >= o.yMin - m && local.y <= o.yMax + m) return true;
            }
            return false;
        }

        static float DistanceToNearestPlayer(Vector2 p)
        {
            float best = float.MaxValue;
            if (PlayerNetwork.All.Count > 0)
            {
                foreach (var player in PlayerNetwork.All)
                    if (player != null) best = Mathf.Min(best, Vector2.Distance(p, player.transform.position));
            }
            else if (PlayerMotor.Local != null)
            {
                best = Vector2.Distance(p, PlayerMotor.Local.transform.position);
            }
            return best;
        }

        static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x * PixelsPerUnit), Mathf.Round(p.y * PixelsPerUnit)) / PixelsPerUnit;

        void OnEnemyDied(Enemy enemy)
        {
            enemy.Died -= OnEnemyDied;
            alive.Remove(enemy);
            SyncAlive();
            if (state == State.Fighting && alive.Count == 0) NextWave();
        }

        void Clear()
        {
            clearedAt = Now;
            if (IsSpawned) netClearedAt.Value = clearedAt;
            SetState(State.Cleared);
        }

        // ---- 상태 바꾸기 (방장·혼자) ----

        void SetState(State next)
        {
            state = next;
            if (IsSpawned) netState.Value = next;
            OnStateEntered(next);
        }

        void SetWave(int index)
        {
            waveIndex = index;
            if (IsSpawned) netWave.Value = index;
        }

        void SyncAlive()
        {
            if (IsSpawned) netAlive.Value = alive.Count;
        }

        // ---- 참가자 PC ----

        void OnNetStateChanged(State previous, State current) => OnStateEntered(current);

        void OnNetClearedAtChanged(double previous, double current)
        {
            if (!clearedEventPending || netState.Value != State.Cleared) return;
            clearedEventPending = false;
            Cleared?.Invoke(this);
        }

        /// <summary>상태가 바뀌었을 때 모든 PC에서: 문을 열고 닫고 이벤트를 알린다.</summary>
        void OnStateEntered(State s)
        {
            ApplyDoors(s);
            clearedEventPending = false;
            if (s == State.Fighting) FightStarted?.Invoke(this);
            else if (s == State.Cleared)
            {
                // 참가자 PC에서 클리어 시간이 상태보다 늦게 오면 Elapsed가 틀리므로, 시간을 받은 뒤에 알린다.
                if (IsClientCopy && netClearedAt.Value < netStartedAt.Value) clearedEventPending = true;
                else Cleared?.Invoke(this);
            }
        }

        /// <summary>나가는 문은 클리어하면 열린다. 들어온 문은 늘 닫혀 있다 (되돌아가기 없음).</summary>
        void ApplyDoors(State s)
        {
            if (floorApplied)
            {
                // 층 배치: 싸우는 동안만 닫힌다. 보스 방은 싸우기 전에도 잠겨 있다.
                bool open = s == State.Cleared || (s == State.Idle && !SealedUntilFight);
                foreach (var d in floorDoorObjects)
                {
                    if (d == null) continue;
                    // 히든 맵으로 가는 문은 숨겨진 벽이 열리기 전까지 벽처럼 막혀 있다
                    bool hiddenWall = d.Tag == HiddenTag && !HiddenWallOpen;
                    d.SetHiddenWall(hiddenWall, HiddenWallKind);
                    d.SetOpen(open && !hiddenWall);
                }
                return;
            }
            var e = EntrySide;
            for (int i = 0; i < 4; i++)
            {
                var d = doors[i];
                if (d == null) continue;
                bool isEntry = e.HasValue && (int)e.Value == i;
                d.SetOpen(!isEntry && HasExit((Side)i) && s == State.Cleared);
            }
        }

        // ---- 층 배치 (세피리아 방식, 테스트 기획 Q18~Q21) ----

        /// <summary>
        /// 방장 전용, 소환(Spawn)하기 전에 부른다: 층 배치에서 이 방의 번호, 칸 수(가로·세로 화면 장수), 문, 표시(FlagPeaceful·FlagSealed),
        /// 배치를 고르는 값, 적 체력·수 배율.
        /// </summary>
        public void ConfigureForFloor(int index, Vector2Int cells, IReadOnlyList<FloorDoor> doorList, byte flags, int variant, float healthMultiplier, float countMultiplier)
        {
            floorIndex = index;
            floorSize = ((Mathf.Max(1, cells.x) * ScreenWidthPx) << 16) | (Mathf.Max(1, cells.y) * ScreenHeightPx);
            floorDoors = 0;
            for (int i = 0; i < doorList.Count && i < 8; i++)
            {
                var d = doorList[i];
                ulong b = 0x80UL | ((ulong)(byte)d.side & 3UL) | (((ulong)d.offset & 3UL) << 2) | (((ulong)d.tag & 7UL) << 4);
                floorDoors |= b << (i * 8);
            }
            floorFlags = flags;
            floorVariant = variant;
            floorHealth = Mathf.Max(0.01f, healthMultiplier);
            floorCount = Mathf.Max(0.01f, countMultiplier);
            ApplyFloorConfig();
        }

        /// <summary>방장 전용: 보스와 엘리트에게만 더 곱하는 체력 배율 (맵 배율·인원 배율 위에 곱한다).</summary>
        public void SetSpecialHealth(float boss, float elite)
        {
            bossHealth = Mathf.Max(0.01f, boss);
            eliteHealth = Mathf.Max(0.01f, elite);
        }

        /// <summary>방장 전용: 승천 규칙 12로 첫 웨이브에 이 엘리트 하나를 섞는다.</summary>
        public void SetExtraElite(Enemy prefab) => extraElite = prefab;

        /// <summary>
        /// 방장 전용: 싸우는 중에 적을 더 부른다 (승천 규칙 10: 보스가 부하를 부름). 이 방의 체력 배율(맵·인원)을 그대로 쓰고,
        /// 방을 깨려면 이 적들도 잡아야 한다.
        /// </summary>
        public void SpawnAdds(Enemy prefab, int count)
        {
            if (IsClientCopy || prefab == null || state != State.Fighting) return;
            int players = PlayerCount;
            float hp = (partyScaling != null ? partyScaling.HealthMultiplier(players) : 1f) * floorHealth;
            for (int i = 0; i < count; i++) Spawn(prefab, hp, PickSpawnPoint());
            SyncAlive();
        }

        /// <summary>이 방 웨이브의 일반 몹(엘리트·보스·움직이지 않는 것 빼고) 프리팹 하나를 고른다 (없으면 null).</summary>
        public Enemy PickMobPrefab(System.Random rng)
        {
            var list = new List<Enemy>();
            foreach (var w in waves)
                if (w != null)
                    foreach (var e in w.spawns)
                        if (e != null && e.prefab != null && !e.prefab.IsBoss && e.prefab.Config != null && !e.prefab.Config.elite && e.prefab.Config.moveSpeed > 0f)
                            list.Add(e.prefab);
            return list.Count > 0 ? list[rng.Next(list.Count)] : null;
        }

        /// <summary>이 방 웨이브에 들어 있는 엘리트(설정의 elite) 프리팹 하나 (없으면 null). 규칙 12가 엘리트 방에서 가져다 쓴다.</summary>
        public Enemy FindElitePrefab()
        {
            foreach (var w in waves)
                if (w != null)
                    foreach (var e in w.spawns)
                        if (e != null && e.prefab != null && e.prefab.Config != null && e.prefab.Config.elite) return e.prefab;
            return null;
        }

        void OnNetFloorChanged(int previous, int current) => ApplyFloorConfig();
        void OnNetFloorChanged(ulong previous, ulong current) => ApplyFloorConfig();
        void OnNetFloorChanged(byte previous, byte current) => ApplyFloorConfig();

        /// <summary>층 배치 값대로 크기·장애물·벽·문을 다시 만든다 (모든 PC). 같은 값이면 아무것도 하지 않는다.</summary>
        void ApplyFloorConfig()
        {
            if (FloorIndex < 0) return;
            int size = IsClientCopy ? netFloorSize.Value : floorSize;
            ulong bits = IsClientCopy ? netFloorDoors.Value : floorDoors;
            int variant = IsClientCopy ? netFloorVariant.Value : floorVariant;
            if (size == 0) return; // 참가자 PC에 값이 아직 다 오지 않았다
            if (floorApplied && size == appliedSize && bits == appliedDoors && variant == appliedVariant)
            {
                ApplyDoors(CurrentState);
                return;
            }
            floorApplied = true;
            appliedSize = size;
            appliedDoors = bits;
            appliedVariant = variant;

            var want = new Vector2Int(size >> 16, size & 0xFFFF);
            if (prefabObstacles == null)
            {
                prefabObstacles = obstaclesPx;
                prefabSize = sizePx;
            }
            mirroredX = false;
            if (want != prefabSize)
            {
                // 큰 방(가로 두 화면, 가로세로 두 화면)은 프리팹의 한 화면 배치 대신 장애물을 새로 놓는다
                sizePx = want;
                obstaclesPx = GenerateObstacles(want, variant);
            }
            else
            {
                // 프리팹 크기 그대로인 방은 층 배치 값에 따라 장애물 배치를 좌우로 뒤집어, 같은 배치가 덜 반복돼 보이게 한다 (SH 12/6).
                // 가로 640은 32의 배수라 뒤집어도 타일 칸에 맞는다. 세로는 360이 32의 배수가 아니라서 뒤집지 않는다.
                sizePx = want;
                mirroredX = ((variant >> 3) & 1) == 1;
                obstaclesPx = mirroredX ? MirrorX(prefabObstacles) : prefabObstacles;
            }

            floorDoorList.Clear();
            for (int i = 0; i < 8; i++)
            {
                byte b = (byte)((bits >> (i * 8)) & 0xFF);
                if ((b & 0x80) == 0) break;
                floorDoorList.Add(new FloorDoor { side = (Side)(b & 3), offset = (b >> 2) & 3, tag = (byte)((b >> 4) & 7) });
            }

            BuildWalls();
            BuildFloorDoors();
            if (!FloorRooms.Contains(this)) FloorRooms.Add(this);
            LayoutVersion++;
            ApplyDoors(CurrentState);
            LayoutChanged?.Invoke(this);
        }

        /// <summary>문이 그 벽을 따라 어디에 있는지 (방 가운데 기준 유닛).</summary>
        float DoorAlong(FloorDoor d)
        {
            bool horizontal = d.side == Side.North || d.side == Side.South;
            int screenPx = horizontal ? ScreenWidthPx : ScreenHeightPx;
            int cells = Mathf.Max(1, (horizontal ? sizePx.x : sizePx.y) / screenPx);
            return (-cells / 2f + d.offset + 0.5f) * screenPx / PixelsPerUnit;
        }

        /// <summary>층 배치 문의 자리 (방 가운데 기준 유닛, 벽 두께의 가운데).</summary>
        Vector2 FloorDoorLocal(FloorDoor d)
        {
            Vector2 half = SizeUnits / 2f - Vector2.one * WallUnits / 2f;
            Vector2 dir = StepOf(d.side);
            float along = DoorAlong(d);
            return d.side == Side.North || d.side == Side.South ? new Vector2(along, dir.y * half.y) : new Vector2(dir.x * half.x, along);
        }

        public Vector2 FloorDoorPosition(int i) => Center + FloorDoorLocal(floorDoorList[i]);

        /// <summary>그 문으로 들어온 몇 번째 플레이어(0부터)가 설 자리 (문 안쪽에 나란히).</summary>
        public Vector3 FloorDoorInside(int doorIndex, int playerIndex)
        {
            if (doorIndex < 0 || doorIndex >= floorDoorList.Count) return PlayerSpawnPoint(playerIndex);
            var spec = floorDoorList[doorIndex];
            Vector2 inward = -(Vector2)StepOf(spec.side);
            Vector2 lateral = new Vector2(inward.y, -inward.x);
            int k = Mathf.Abs(playerIndex) % 4;
            float offset = k == 0 ? -0.6f : k == 1 ? 0.6f : k == 2 ? -1.8f : 1.8f;
            return FloorDoorPosition(doorIndex) + inward * 1.8f + lateral * offset;
        }

        /// <summary>방 왼쪽 아래 기준 픽셀 (x, y)가 층 배치 문 자리(뚫린 벽)인지. 그림을 칠할 때 쓴다.</summary>
        public bool InDoorGapPx(int x, int y)
        {
            foreach (var d in floorDoorList)
            {
                // 히든 맵으로 가는 문은 숨겨진 벽이 열리기 전까지 벽으로 칠한다 (뚫린 자리가 보이지 않게)
                if (d.tag == HiddenTag && !HiddenWallOpen) continue;
                Vector2 c = FloorDoorLocal(d) * PixelsPerUnit + (Vector2)sizePx / 2f;
                bool horizontal = d.side == Side.North || d.side == Side.South;
                float hw = horizontal ? DoorGapPx / 2f : wallPx / 2f;
                float hh = horizontal ? wallPx / 2f : DoorGapPx / 2f;
                // 방 바깥쪽으로는 이웃 방의 벽 두께만큼 더 뚫린 것으로 본다 (이웃 방도 같은 자리가 문 자리라서 그림이 이어진다)
                float xMin = c.x - hw - (d.side == Side.West ? wallPx : 0), xMax = c.x + hw + (d.side == Side.East ? wallPx : 0);
                float yMin = c.y - hh - (d.side == Side.South ? wallPx : 0), yMax = c.y + hh + (d.side == Side.North ? wallPx : 0);
                if (x >= xMin && x < xMax && y >= yMin && y < yMax) return true;
            }
            return false;
        }

        void BuildFloorDoors()
        {
            for (int i = 0; i < 4; i++)
                if (doors[i] != null) doors[i].gameObject.SetActive(false);
            foreach (var old in floorDoorObjects)
                if (old != null) Destroy(old.gameObject);
            floorDoorObjects.Clear();
            for (int i = 0; i < floorDoorList.Count; i++)
            {
                var spec = floorDoorList[i];
                RoomDoor door;
                if (doorPrefab != null) door = Instantiate(doorPrefab, transform);
                else
                {
                    var go = new GameObject();
                    go.transform.SetParent(transform, false);
                    door = go.AddComponent<RoomDoor>();
                }
                door.name = $"FloorDoor_{i}_{spec.side}";
                door.transform.localPosition = FloorDoorLocal(spec);
                door.transform.localRotation = Quaternion.Euler(0f, 0f, -90f * (int)spec.side);
                door.Room = this;
                door.Side = spec.side;
                door.SetupFloorDoor(i, spec.tag, new Vector2(DoorGapPx / (float)PixelsPerUnit, WallUnits));
                floorDoorObjects.Add(door);
            }
        }

        /// <summary>
        /// 큰 방의 장애물: 화면 한 장 칸마다 네 귀퉁이 구역 중 1~2곳에 바위를 놓는다. 칸 가운데 십자(문 앞 길)는 늘 비운다.
        /// 같은 variant면 모든 PC에서 같은 배치가 나온다. TEMP: 방 틀(분량표 16-1)이 나오기 전까지 쓰는 임시 배치.
        /// </summary>
        ObstaclePx[] prefabObstacles; // 프리팹의 원래 장애물 배치 (층 배치가 바꾸기 전)
        Vector2Int prefabSize;
        bool mirroredX;                // 층 배치에서 장애물 배치를 좌우로 뒤집었는지

        static ObstaclePx[] MirrorX(ObstaclePx[] src)
        {
            var dst = new ObstaclePx[src.Length];
            for (int i = 0; i < src.Length; i++) dst[i] = new ObstaclePx(-src[i].x - src[i].width, src[i].y, src[i].width, src[i].height);
            return dst;
        }

        /// <summary>프리팹에 적힌 방 안 위치(가운데 기준)를, 배치를 좌우로 뒤집었으면 같이 뒤집는다.</summary>
        Vector2 Mirrored(Vector2 p) => mirroredX ? new Vector2(-p.x, p.y) : p;

        static ObstaclePx[] GenerateObstacles(Vector2Int size, int variant)
        {
            const int T = PixelsPerUnit;
            var rng = new System.Random(variant);
            var list = new List<ObstaclePx>();
            int cellsX = Mathf.Max(1, size.x / ScreenWidthPx), cellsY = Mathf.Max(1, size.y / ScreenHeightPx);
            for (int cy = 0; cy < cellsY; cy++)
            for (int cx = 0; cx < cellsX; cx++)
            {
                // 장애물은 그림 타일 칸(32픽셀)에 맞춰야 화면에 제대로 그려진다. 한 화면 높이 360은 32의 배수가 아니라서 칸 단위로 내린다.
                int originX = -size.x / 2 + cx * ScreenWidthPx, originY = -size.y / 2 + (cy * ScreenHeightPx / T) * T;
                int count = 1 + rng.Next(2);
                int used = 0;
                for (int n = 0; n < count; n++)
                {
                    int q = rng.Next(4);
                    if ((used & (1 << q)) != 0) q = (q + 1) % 4;
                    used |= 1 << q;
                    bool right = (q & 1) != 0, top = (q & 2) != 0;
                    int w = 2 + rng.Next(2), h = 2;
                    int x0 = right ? 12 + rng.Next(2) : 4 + rng.Next(2);
                    int y0 = top ? 6 : 3;
                    list.Add(new ObstaclePx(originX + x0 * T, originY + y0 * T, w * T, h * T));
                }
            }
            return list.ToArray();
        }

        void BuildWalls()
        {
            if (wallsRoot != null)
            {
                wallsRoot.SetActive(false);
                Destroy(wallsRoot);
            }
            wallsRoot = new GameObject("Walls (자동 생성)");
            wallsRoot.transform.SetParent(transform, false);
            for (int i = 0; i < 4; i++) AddWallSide(wallsRoot, (Side)i);
            foreach (var o in obstaclesPx)
                AddWall(wallsRoot, new Vector2(o.x + o.width / 2f, o.y + o.height / 2f) / PixelsPerUnit, new Vector2(o.width, o.height) / PixelsPerUnit);
        }

        /// <summary>
        /// 큰 장식물 그림으로 그린 장애물의 충돌을 그림 모양에 맞춘다 (SH 12/8): 네모(장애물 칸) 대신, 그림 너비보다 조금 좁고
        /// 모서리가 둥근 캡슐로 바꾼다. 줄인 장식물 그림이 64px 네모보다 좁고 아래가 둥글어서 그림 옆에 안 보이는 벽이 있었다.
        /// 장애물 칸보다 넓어지지는 않는다 (길이 막히지 않게). 모든 PC에서 같은 값으로 부른다 (DungeonSkin). 벽을 다시 만들면 원래 네모로 돌아간다.
        /// </summary>
        public void FitObstacleCollider(ObstaclePx o, float artWidthPx)
        {
            if (wallsRoot == null) return;
            Vector2 center = new Vector2(o.x + o.width / 2f, o.y + o.height / 2f) / PixelsPerUnit;
            Vector2 size = new Vector2(o.width, o.height) / PixelsPerUnit;
            foreach (var box in wallsRoot.GetComponents<BoxCollider2D>())
            {
                if (!box.enabled || (box.offset - center).sqrMagnitude > 0.0001f || (box.size - size).sqrMagnitude > 0.0001f) continue;
                box.enabled = false;
                float wPx = Mathf.Clamp(artWidthPx - 8f, o.width * 0.6f, o.width);
                float hPx = o.height - 4f;
                var cap = wallsRoot.AddComponent<CapsuleCollider2D>();
                cap.direction = wPx >= hPx ? CapsuleDirection2D.Horizontal : CapsuleDirection2D.Vertical;
                cap.offset = center + new Vector2(0f, 2f / PixelsPerUnit);
                cap.size = new Vector2(wPx, hPx) / PixelsPerUnit;
                return;
            }
        }

        /// <summary>벽 한 면. 층 배치의 문 자리는 비워 둔다 (문이 닫히면 문이 막는다).</summary>
        void AddWallSide(GameObject go, Side side)
        {
            Vector2 s = SizeUnits;
            float t = WallUnits;
            bool horizontal = side == Side.North || side == Side.South;
            float length = horizontal ? s.x : s.y;
            float fixedPos = side == Side.North ? s.y / 2 - t / 2 : side == Side.South ? -s.y / 2 + t / 2
                : side == Side.East ? s.x / 2 - t / 2 : -s.x / 2 + t / 2;
            gapBuffer.Clear();
            foreach (var d in floorDoorList)
                if (d.side == side) gapBuffer.Add(DoorAlong(d));
            gapBuffer.Sort();
            float half = DoorGapPx / (float)PixelsPerUnit / 2f;
            float cur = -length / 2f;
            foreach (float c in gapBuffer)
            {
                if (c - half > cur) AddWallSegment(go, horizontal, fixedPos, cur, c - half, t);
                cur = Mathf.Max(cur, c + half);
            }
            if (length / 2f > cur) AddWallSegment(go, horizontal, fixedPos, cur, length / 2f, t);
        }

        static void AddWallSegment(GameObject go, bool horizontal, float fixedPos, float from, float to, float t)
        {
            float mid = (from + to) / 2f, len = to - from;
            AddWall(go, horizontal ? new Vector2(mid, fixedPos) : new Vector2(fixedPos, mid), horizontal ? new Vector2(len, t) : new Vector2(t, len));
        }

        static void AddWall(GameObject go, Vector2 offset, Vector2 size)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.offset = offset;
            box.size = size;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(transform.position, SizeUnits);
            Rect r = InnerRect;
            Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.3f);
            Gizmos.DrawWireCube(r.center, r.size);
            Gizmos.color = new Color(1f, 0.6f, 0.3f, 0.8f);
            if (obstaclesPx != null)
                foreach (var o in obstaclesPx)
                    Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(o.x + o.width / 2f, o.y + o.height / 2f) / PixelsPerUnit, new Vector2(o.width, o.height) / PixelsPerUnit);
            Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.8f);
            if (playerSpawns != null)
                foreach (var p in playerSpawns) Gizmos.DrawWireSphere((Vector2)transform.position + p, 0.3f);
        }
    }
}
