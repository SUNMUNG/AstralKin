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
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class Room : NetworkBehaviour
    {
        public const int PixelsPerUnit = 32;

        public enum State : byte { Idle, Fighting, Cleared }

        /// <summary>문이 나는 벽. 번호 순서대로 비트(1 위, 2 오른쪽, 4 아래, 8 왼쪽)로도 쓴다.</summary>
        public enum Side : byte { North, East, South, West }
        public const byte NoTag = 255;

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

        readonly RoomDoor[] doors = new RoomDoor[4];
        byte entry = NoTag, exits = 1;
        uint exitTags = uint.MaxValue;

        // 방장·혼자일 때 쓰는 값
        readonly List<Enemy> alive = new List<Enemy>();
        State state = State.Idle;
        int waveIndex = -1;
        double startedAt;
        double clearedAt;
        bool clearedEventPending; // 참가자: 클리어 시간이 아직 안 왔으면 받은 뒤에 Cleared를 알린다

        /// <summary>지금 플레이어가 있는 방. 카메라와 HUD가 쓴다.</summary>
        public static Room Current { get; private set; }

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
            if (Current == null) Current = this;
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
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
            Current = this;
            if (IsServer)
            {
                // 나중에 들어오는 플레이어가 이 방 안에서 시작하도록 접속 관리(NK)에 자리를 알려 준다.
                if (NetSession.Instance != null) NetSession.Instance.SpawnPoint = PlayerSpawnPoint;
                WriteLayout();
                ApplyLayout();
                if (startOnPlay) Invoke(nameof(StartFight), startDelay);
            }
            else
            {
                netState.OnValueChanged += OnNetStateChanged;
                netClearedAt.OnValueChanged += OnNetClearedAtChanged;
                netEntry.OnValueChanged += OnNetLayoutChanged;
                netExits.OnValueChanged += OnNetLayoutChanged;
                netExitTags.OnValueChanged += OnNetLayoutChanged;
                ApplyLayout();
            }
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            netState.OnValueChanged -= OnNetStateChanged;
            netClearedAt.OnValueChanged -= OnNetClearedAtChanged;
            netEntry.OnValueChanged -= OnNetLayoutChanged;
            netExits.OnValueChanged -= OnNetLayoutChanged;
            netExitTags.OnValueChanged -= OnNetLayoutChanged;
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
            return Center + playerSpawns[Mathf.Abs(index) % playerSpawns.Length];
        }

        /// <summary>싸움 시작: 문을 닫고 첫 웨이브를 부른다. 적이 없는 방이면 바로 클리어. 방장·혼자일 때만 동작한다.</summary>
        public void StartFight()
        {
            if (!RunsLogic || state != State.Idle) return;
            Current = this;
            startedAt = Now;
            if (IsSpawned) netStartedAt.Value = startedAt;
            SetState(State.Fighting);
            NextWave();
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

        void NextWave()
        {
            SetWave(waveIndex + 1);
            if (waveIndex >= waves.Length)
            {
                Clear();
                return;
            }
            int players = PlayerCount;
            float hp = partyScaling != null ? partyScaling.HealthMultiplier(players) : 1f;
            foreach (var entry in waves[waveIndex].spawns)
            {
                if (entry == null || entry.prefab == null) continue;
                int count = partyScaling != null && !entry.fixedPoint ? partyScaling.Count(entry.count, players) : entry.count;
                for (int i = 0; i < count; i++)
                    Spawn(entry.prefab, hp, entry.fixedPoint ? Snap(Center + entry.point) : PickSpawnPoint());
            }
            SyncAlive();
            WaveStarted?.Invoke(this, waveIndex);
            if (alive.Count == 0) NextWave();
        }

        void Spawn(Enemy prefab, float healthMultiplier, Vector2 at)
        {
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
            var e = EntrySide;
            for (int i = 0; i < 4; i++)
            {
                var d = doors[i];
                if (d == null) continue;
                bool isEntry = e.HasValue && (int)e.Value == i;
                d.SetOpen(!isEntry && HasExit((Side)i) && s == State.Cleared);
            }
        }

        void BuildWalls()
        {
            var walls = new GameObject("Walls (자동 생성)");
            walls.transform.SetParent(transform, false);
            Vector2 s = SizeUnits;
            float t = WallUnits;
            AddWall(walls, new Vector2(0, s.y / 2 - t / 2), new Vector2(s.x, t));
            AddWall(walls, new Vector2(0, -s.y / 2 + t / 2), new Vector2(s.x, t));
            AddWall(walls, new Vector2(-s.x / 2 + t / 2, 0), new Vector2(t, s.y));
            AddWall(walls, new Vector2(s.x / 2 - t / 2, 0), new Vector2(t, s.y));
            foreach (var o in obstaclesPx)
                AddWall(walls, new Vector2(o.x + o.width / 2f, o.y + o.height / 2f) / PixelsPerUnit, new Vector2(o.width, o.height) / PixelsPerUnit);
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
