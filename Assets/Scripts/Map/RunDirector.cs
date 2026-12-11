using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shared;
using AstralKin.Shop;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace AstralKin.Map
{
    /// <summary>
    /// 한 판의 진행 (테스트 기획 Q18~Q21, Q31. 세피리아 방식).
    /// 방장이 소환하는 네트워크 오브젝트다. 진행(seed, 맵 번호, 가 본 방, 따라가기, 포털)은 방장이 정하고 모두에게 보낸다.
    ///
    /// - 맵 하나는 서로 붙어 있는 방들의 묶음이다 (FloorLayout). 맵을 시작할 때 방을 모두 한꺼번에 놓고, 문으로 옆방에 걸어서 간다.
    ///   노드 지도와 투표는 없다 (NK 12/2의 갈래 지도 방식을 뺐다. main에는 그대로 있다).
    /// - 아직 싸우지 않은 방에 누가 들어가면 잠깐 뒤 싸움이 시작되고 그 방의 문이 닫힌다. 방을 깨면 문이 열린다.
    /// - 협동(Q21): 누가 처음 가 보는 방에 들어가면 3초 뒤 나머지도 모두 그 방 입구로 옮겨진다.
    /// - 보스 방(Q20): 찾으면 바로 도전할 수 있다. 다만 보스 문 앞에 쓰러지지 않은 모두가 모여야 들어간다.
    ///   보스 문은 크고 붉게 깜박여서 누가 봐도 보스 방이다.
    /// - 방을 깨면 쓰러진 동료가 체력 30%로 일어난다 (Q31).
    /// - 마을에서 판을 시작하면 1맵 전에 시작 대기방(상점 없음)에 먼저 들른다. 그 방의 포털에 모두 모이면 1맵으로 간다 (12/10 NK).
    /// - 보스를 깨면 보스 방에 포털이 열린다. 모두 포털에 모이면 대기방으로 간다 (12/9 NK). 대기방은 상점 방 하나뿐이고(FloorLayout.RestStop),
    ///   그 방의 포털에 모두 모이면 다음 맵으로 간다. 1~5맵 다음은 블랙홀(방 5개: 전투 3, 휴식·상점 1, 최종 보스)이고,
    ///   블랙홀 보스를 깨면 판 클리어(RunCleared)다. 열린 마지막 맵을 깨면 대기방 없이 판이 끝난다.
    /// - 맵이 오를수록 적 체력·피해가 는다 (16-3 "맵별 적 체력·피해").
    /// - 3·4맵의 히든 맵 (12/3): 들어가는 문은 숨겨진 벽이다 (Rooms.HiddenWall). 금 간 벽은 몇 번 때리면 부서지고,
    ///   봉인된 벽은 특정 아이템(TEMP: 진화의 돌)을 가진 사람이 F를 누르면 열린다. 누가 열든 모두에게 열린다.
    /// - Room.Current는 PC마다 "내 캐릭터가 있는 방"이다 (카메라·HUD가 쓴다).
    ///
    /// TEMP: 2맵부터의 몹·보스가 아직 없어서 1맵 것을 배율만 올려 다시 쓴다. 큰 방의 적 수 배율, 모이는 거리·시간,
    /// 싸움 시작까지의 시간, 포털 자리는 기획서에 없어서 임시로 정했다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RunDirector : NetworkBehaviour
    {
        public enum Phase : byte { Idle, InRoom, FloorCleared, RunCleared }
        /// <summary>지금 모두가 모여야 하는 곳.</summary>
        public enum Gather : byte { None, BossDoor, Portal }

        [Header("방 프리팹 (모두 DefaultNetworkPrefabs에 들어 있어야 한다)")]
        [Tooltip("(쓰지 않음) NK 12/2의 넓은 전투 던전. 테스트 기획에서는 층 배치가 방 크기를 정한다.")]
        [SerializeField] Room[] combatDungeons = Array.Empty<Room>();
        [Tooltip("한 화면 전투 방 배치들. 전투 방(시작 방 포함)에 쓴다 (큰 방은 크기만 키우고 장애물을 새로 놓는다).")]
        [SerializeField] Room[] combatRooms = Array.Empty<Room>();
        [SerializeField] Room eliteRoom;
        [SerializeField] Room shopRoom;
        [SerializeField] Room treasureRoom;
        [SerializeField] Room evolutionRoom;
        [SerializeField] Room bossRoom;

        [Header("진행")]
        [Tooltip("방에 들어간 뒤 싸움을 시작할 때까지 (초). TEMP: 기획서에 없음.")]
        [SerializeField] float fightStartDelay = 0.8f;
        [Tooltip("맵의 첫 방(시작 방)에서 싸움을 시작할 때까지 (초). 첫 방도 전투 방이라, 맵에 들어오자마자 싸우지 않게 조금 더 둔다. TEMP: 기획서에 없음.")]
        [SerializeField] float startRoomFightDelay = 2f;
        [Tooltip("누가 고르기 카드(시작 아이템·진화·보상)를 보고 있으면 새 싸움 시작을 미루는 최대 시간 (초). 이 시간이 지나면 고르는 중이어도 시작한다. TEMP: 기획서에 없음.")]
        [SerializeField] float maxChoiceHold = 60f;
        [Tooltip("히든 맵으로 가는 금 간 벽이 부서지는 타격 수 (모두의 타격을 합쳐 센다). TEMP: 기획서에 없음.")]
        [SerializeField] int hiddenWallHits = 5;
        [Tooltip("시작 방(칸 0,0)이 놓이는 자리")]
        [SerializeField] Vector2 origin = Vector2.zero;

        [Header("층 배치 (테스트 기획)")]
        [Tooltip("격자 한 칸 크기 = 화면 한 장 (유닛). 640×360 픽셀 = 20×11.25")]
        [SerializeField] Vector2 cellSize = new Vector2(20f, 11.25f);
        [Tooltip("누가 새 방에 들어간 뒤 나머지가 옮겨질 때까지 (초). 16-3 '방 이동'")]
        [SerializeField] float followDelay = 3f;
        [Tooltip("보스 문·포털 앞에 모였다고 보는 거리 (유닛). TEMP")]
        [SerializeField] float gatherRadius = 1.8f;
        [Tooltip("모두 모인 뒤 들어갈 때까지 (초). 지나가다 실수로 들어가지 않게 한다. TEMP")]
        [SerializeField] float gatherTime = 1.5f;
        [Tooltip("방을 깨면 쓰러진 동료가 일어날 때의 체력 비율. 16-3 '방을 깨면 일어나기'")]
        [SerializeField] float reviveOnClearRatio = 0.3f;
        [Tooltip("맵별 적 체력 배율 (1~5맵, 블랙홀). 16-3")]
        // TEMP (12/7 밸런스 봇): 16-3 값(1, 1.4, 1.9, 2.5, 3.2, 3.6)으로는 플레이어 DPS가 5맵까지 약 6배 크는 동안 적 체력은 3.2배라
        // 3맵부터 방이 4~10초에 끝나고 받는 피해가 거의 0이 됐다. 1맵은 그대로 두고 2맵부터 올렸다 (1, 1.8, 2.9, 4, 5.2, 6).
        // TEMP (12/9 밸런스 다시 맞추기, NK 요청): 사람이 한 판 기록(RunLogs 12/8~12/9)에서 팀 DPS가 1맵 → 2맵 약 2.7배, 3맵 약 4.2배로 컸는데
        // 적 체력은 1.8배·2.9배라 2~3맵 전투 방이 5~10초, 보스가 11~21초에 끝났다. 2맵부터 약 30% 올렸다.
        // 목표: 보통 빌드로 전투 방 20~30초 (Docs/Balance/balance_sim.py로 다시 계산해 볼 수 있다). 미정이라 임시값.
        // 주의: floorHealth, bossHealthScale, eliteHealthScale은 Prefabs/Map/RunDirector.prefab에도 적혀 있고, 프리팹 값이 우선이다.
        [SerializeField] float[] floorHealth = { 1f, 2.3f, 3.8f, 5.2f, 6.6f, 7.6f };
        [Tooltip("맵별 적 피해 배율 (1~5맵, 블랙홀). 16-3")]
        // TEMP (12/7 밸런스 봇): 16-3 값은 1, 1.2, 1.45, 1.7, 2, 2.2. 4맵 이후 방당 받은 피해가 0~7이라 올렸다. 미정이라 임시값.
        // 12/9 밸런스에서는 그대로 뒀다: 적 체력을 올려 싸움이 길어지는 것만으로 방당 받는 피해가 약 1.4배가 되고,
        // 더 올리면 방어가 없는 빌드가 5맵 보스의 큰 공격 한 방에 체력 절반을 넘게 잃는다.
        [SerializeField] float[] floorDamage = { 1f, 1.3f, 1.7f, 2.1f, 2.5f, 2.8f };
        [Tooltip("맵별 보스 체력에만 더 곱하는 배율 (1~5맵, 블랙홀). TEMP (12/7 밸런스 봇: 1~5맵 보스가 승천 0에서 10~22초에 잡혔다)")]
        // 별나무(체력 900) 기준 x1.8로 맞췄다. 12/7 새 보스들은 기본 체력이 맵마다 이미 커서(1맵 약 900 → 5맵 약 1,470, 블랙홀 2,600)
        // 같은 목표 체력이 되도록 뒤 맵일수록 낮췄다 (1.8, 1.6, 1.45, 1.25, 1.1, 1).
        // TEMP (12/9): 2~5맵을 조금 올렸다. 위 floorHealth와 합쳐 보통 빌드 혼자서 보스 한 판이 60~90초 (블랙홀 최종 보스는 약 2분)가 목표다.
        [SerializeField] float[] bossHealthScale = { 1.8f, 1.7f, 1.55f, 1.35f, 1.2f, 1f };
        [Tooltip("엘리트 체력에만 더 곱하는 배율. TEMP (12/7 밸런스 봇: 3맵부터 엘리트가 1~5초에 잡혔다)")]
        // TEMP (12/9): 2 → 3.5. 사람 기록에서 1맵 엘리트 방이 혼자 10~13초, 둘이 6~16초였다. 보상(3개 중 1개)에 맞게 약 25~30초짜리 중간 보스가 되게 한다.
        [SerializeField] float eliteHealthScale = 3.5f;
        [Tooltip("큰 방의 적 수 배율: 가로 두 화면, 가로세로 두 화면. TEMP")]
        [SerializeField] float wideRoomCount = 1.6f;
        [SerializeField] float bigRoomCount = 2.4f;

        readonly NetworkVariable<int> netSeed = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netFloor = new NetworkVariable<int>(1);
        readonly NetworkVariable<double> netRunStartedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<double> netClearedAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<Vector2> netOrigin = new NetworkVariable<Vector2>(Vector2.zero);
        /// <summary>이번 맵에서 누군가 들어가 본 방 번호들.</summary>
        readonly NetworkList<byte> netVisited = new NetworkList<byte>();
        readonly NetworkVariable<Phase> netPhase = new NetworkVariable<Phase>(Phase.Idle);
        readonly NetworkVariable<int> netFollowRoom = new NetworkVariable<int>(-1);
        readonly NetworkVariable<double> netFollowAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<Gather> netGather = new NetworkVariable<Gather>(Gather.None);
        readonly NetworkVariable<int> netAtDoor = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> netNeeded = new NetworkVariable<int>(0);
        readonly NetworkVariable<bool> netPortal = new NetworkVariable<bool>(false);
        /// <summary>이번 맵에서 히든 맵으로 가는 숨겨진 벽이 열렸는지.</summary>
        readonly NetworkVariable<bool> netHiddenOpen = new NetworkVariable<bool>(false);
        /// <summary>이번 판의 승천 단계 (방장이 고른 값, Q29). 단계 N이면 규칙 1~N이 켜진다.</summary>
        readonly NetworkVariable<int> netAscension = new NetworkVariable<int>(0);
        /// <summary>맵을 깨고 대기방에 있는지 (netFloor는 방금 깬 맵 그대로다).</summary>
        readonly NetworkVariable<bool> netRest = new NetworkVariable<bool>(false);
        /// <summary>대기방이 판을 시작할 때의 시작 대기방인지 (상점 없음. netFloor는 곧 들어갈 맵이다).</summary>
        readonly NetworkVariable<bool> netRestStart = new NetworkVariable<bool>(false);

        public static RunDirector Instance { get; private set; }

        /// <summary>새 판이 시작됐을 때 (모든 PC).</summary>
        public static event Action<RunDirector> RunStarted;
        /// <summary>맵의 보스를 깼을 때 (모든 PC). 블랙홀 보스는 RunCleared로 알린다.</summary>
        public static event Action<RunDirector> FloorCleared;
        /// <summary>블랙홀 보스까지 깼을 때 (모든 PC).</summary>
        public static event Action<RunDirector> RunCleared;
        /// <summary>판이 끝났을 때 (EndRun, 모든 PC).</summary>
        public static event Action<RunDirector> RunEnded;

        // 방장만 쓰는 값
        readonly List<Room> rooms = new List<Room>();
        /// <summary>금 간 벽이 지금까지 맞은 횟수.</summary>
        int hiddenHits;
        readonly Dictionary<ulong, int> roomOf = new Dictionary<ulong, int>();
        int followDoor;
        float gatherTimer;
        /// <summary>새 맵이 놓인 뒤 아직 시작 방에 도착하지 않은 사람들 (도착 전의 옛 위치로 방을 판정하지 않으려고).</summary>
        readonly HashSet<ulong> settling = new HashSet<ulong>();
        /// <summary>방장: 곧 싸움을 시작할 방 번호와 그 시각 (들어온 사람이 그때도 안에 있어야 시작한다).</summary>
        readonly Dictionary<int, float> pendingFights = new Dictionary<int, float>();

        // ---- 고르는 동안 싸움 미루기 (12/8 SH: "던전 들어가자마자 시작 아이템 고르는데 그사이 몬스터가 나와서 고를 수가 없다") ----

        /// <summary>
        /// 이 PC에서 고르기 카드가 곧 뜰 예정인지 (판을 시작할 때 시작 아이템 카드가 뜨기 전까지). MetaHooks가 켜고 끈다.
        /// 카드가 떠 있는 동안은 ChoiceView.IsOpen이 같은 일을 한다.
        /// </summary>
        public static bool LocalPickPending;
        /// <summary>방장: 지금 고르기 카드를 보고 있는 사람 (클라이언트 번호).</summary>
        readonly HashSet<ulong> choosingClients = new HashSet<ulong>();
        bool reportedChoosing;
        float choiceHoldSince = -1f;
        /// <summary>방장: 싸우는 중인데 안에 아무도 없는 방 번호와 비기 시작한 시각.</summary>
        readonly Dictionary<int, float> emptySince = new Dictionary<int, float>();
        /// <summary>방마다 마지막으로 누가 들어올 때 지난 문 (따라가기로 옮겨 놓을 자리).</summary>
        readonly Dictionary<int, int> entryDoor = new Dictionary<int, int>();
        readonly List<int> scratchRooms = new List<int>();
        float settleUntil;

        // 모든 PC
        FloorLayout layout;
        bool pendingStartTeleport;
        /// <summary>시작 방으로 옮긴 직후, 자리가 동기화되는 동안 이 PC의 지금 방을 바꾸지 않는 시각.</summary>
        float localSettleUntil;
        GameObject portalVisual;
        /// <summary>포털 그림을 놓은 자리 (포털 자리가 바뀌면 그림을 옮긴다).</summary>
        Vector2 portalVisualAt;

        public Phase CurrentPhase => netPhase.Value;
        /// <summary>이번 맵의 방 배치 (판 시작 전이면 null).</summary>
        public FloorLayout Layout => layout;
        /// <summary>지금 맵 번호 (1~5, 6은 블랙홀).</summary>
        public int Floor => netFloor.Value;
        /// <summary>이번 판의 승천 단계 (0 = 없음).</summary>
        public int Ascension => netAscension.Value;
        /// <summary>이번 판의 시드 (판별 기록기가 남긴다).</summary>
        public int Seed => netSeed.Value;
        /// <summary>방장만: 이번 판이 끝나는 맵 (방장에게 열린 마지막 맵. 시험용으로 더 뒤에서 시작했으면 그 맵).</summary>
        int lastOpenFloor = FloorLayout.LastFloor;
        public bool IsBlackHole => FloorLayout.IsBlackHole(netFloor.Value);
        /// <summary>대기방에 있는지 (맵을 깨고 다음 맵으로 가기 전이면 Floor는 방금 깬 맵, 시작 대기방이면 곧 들어갈 맵).</summary>
        public bool InRestStop => netRest.Value;
        /// <summary>판을 시작하고 첫 맵에 들어가기 전의 시작 대기방에 있는지 (상점 없음, 12/10 NK).</summary>
        public bool InStartRest => netRest.Value && netRestStart.Value;
        /// <summary>대기방 포털로 갈 다음 맵 번호 (6은 블랙홀). 시작 대기방이면 지금 맵(곧 들어갈 맵)이다.</summary>
        public int NextFloorNumber => netRestStart.Value ? netFloor.Value : Mathf.Min(FloorLayout.LastFloor, netFloor.Value + 1);
        public Vector2 Origin => netOrigin.Value;
        /// <summary>지금 맵의 던전 테마 번호 (1맵 = 0번 … 블랙홀 = 5번).</summary>
        public int CurrentTheme => Mathf.Clamp(netFloor.Value - 1, 0, FloorLayout.LastFloor - 1);

        /// <summary>이 PC의 캐릭터가 있는 방 번호 (없으면 -1).</summary>
        public int LocalRoomIndex => Room.Current != null ? Room.Current.FloorIndex : -1;
        /// <summary>이 PC의 캐릭터가 있는 방의 종류.</summary>
        public NodeType? CurrentNode
        {
            get
            {
                int i = LocalRoomIndex;
                return layout != null && i >= 0 && i < layout.Rooms.Count ? layout.Rooms[i].Type : (NodeType?)null;
            }
        }

        public int VisitedCount => netVisited.Count;
        public bool IsVisited(int roomIndex) => roomIndex >= 0 && netVisited.Contains((byte)roomIndex);
        /// <summary>지도에 보이는 방인지: 가 본 방이거나, 가 본 방과 문으로 이어진 방.</summary>
        public bool IsKnown(int roomIndex)
        {
            if (layout == null || roomIndex < 0 || roomIndex >= layout.Rooms.Count) return false;
            if (IsVisited(roomIndex)) return true;
            // 히든 맵은 숨겨진 벽이 열리기 전에는 지도에 보이지 않는다
            if (layout.Rooms[roomIndex].Type == NodeType.Hidden && !netHiddenOpen.Value) return false;
            foreach (var d in layout.Rooms[roomIndex].Doors)
                if (IsVisited(d.Target)) return true;
            return false;
        }

        /// <summary>그 번호의 방 오브젝트 (이 PC에 아직 없으면 null).</summary>
        public Room RoomObject(int roomIndex)
        {
            foreach (var r in Room.FloorRooms)
                if (r != null && r.FloorIndex == roomIndex) return r;
            return null;
        }

        /// <summary>판을 시작한 뒤 지난 시간 (판을 깨면 멈춘다).</summary>
        public float RunElapsed
        {
            get
            {
                if (!IsSpawned || netPhase.Value == Phase.Idle) return 0f;
                double end = netPhase.Value == Phase.RunCleared ? netClearedAt.Value : NetworkManager.ServerTime.Time;
                return (float)(end - netRunStartedAt.Value);
            }
        }

        /// <summary>곧 모두가 옮겨질 방 번호 (없으면 -1)와 남은 시간.</summary>
        public int FollowRoom => netFollowRoom.Value;
        public float FollowSecondsLeft => netFollowRoom.Value < 0 ? 0f : Mathf.Max(0f, (float)(netFollowAt.Value - NetworkManager.ServerTime.Time));

        public Gather GatherKind => netGather.Value;
        /// <summary>보스 문·포털 앞에 모인 사람 수 / 모여야 하는 사람 수.</summary>
        public int AtDoorCount => netAtDoor.Value;
        public int NeededAtDoor => netNeeded.Value;

        /// <summary>다음 맵으로 가는 포털이 열렸는지 (보스를 깬 뒤).</summary>
        public bool PortalOpen => netPortal.Value;
        /// <summary>히든 맵으로 가는 숨겨진 벽이 열렸는지 (히든 맵이 없는 맵이면 늘 false).</summary>
        public bool HiddenOpen => netHiddenOpen.Value;
        public Vector2 PortalPosition
        {
            get
            {
                if (layout == null) return netOrigin.Value;
                // 대기방은 보스 방이 없어서 그 방(0번) 가운데 위에 연다. 상점 주인(왼쪽 위)·시작 자리(아래)와 겹치지 않는다
                int at = layout.BossIndex >= 0 ? layout.BossIndex : FloorLayout.StartIndex;
                return RoomCenter(layout.Rooms[at]) + Vector2.up * 3f;
            }
        }

        /// <summary>층 배치의 방이 놓이는 자리 (방 가운데, 월드 좌표).</summary>
        public Vector2 RoomCenter(LayoutRoom r) =>
            netOrigin.Value + new Vector2((r.X + (r.W - 1) / 2f) * cellSize.x, (r.Y + (r.H - 1) / 2f) * cellSize.y);

        public override void OnNetworkSpawn()
        {
            Instance = this;
            Room.DirectorManaged = true;
            HiddenWall.Damaged += OnHiddenWallDamaged;
            HiddenWall.Interacted += OnHiddenWallInteracted;
            netSeed.OnValueChanged += OnMapChanged;
            netFloor.OnValueChanged += OnMapChanged;
            netPhase.OnValueChanged += OnPhaseChanged;
            netRest.OnValueChanged += OnRestChanged;
            netRestStart.OnValueChanged += OnRestChanged;
            Room.Spawned += OnRoomSpawned;
            EvolutionRoom.RewardRequested += OnEvolutionReward;
            DungeonSkin.ThemeOf = ThemeOfRoom;
            if (IsServer) netOrigin.Value = origin;
            RebuildLayout();
            ApplyScaling();
            if (IsServer && NetSession.Instance != null) NetSession.Instance.SpawnPoint = SpawnPointForNewPlayer;
        }

        public override void OnNetworkDespawn()
        {
            HiddenWall.Damaged -= OnHiddenWallDamaged;
            HiddenWall.Interacted -= OnHiddenWallInteracted;
            Room.SetHiddenWall(false, 0);
            netSeed.OnValueChanged -= OnMapChanged;
            netFloor.OnValueChanged -= OnMapChanged;
            netPhase.OnValueChanged -= OnPhaseChanged;
            netRest.OnValueChanged -= OnRestChanged;
            netRestStart.OnValueChanged -= OnRestChanged;
            Room.Spawned -= OnRoomSpawned;
            EvolutionRoom.RewardRequested -= OnEvolutionReward;
            if (DungeonSkin.ThemeOf == (Func<Room, int>)ThemeOfRoom) DungeonSkin.ThemeOf = null;
            if (portalVisual != null) Destroy(portalVisual);
            RunScaling.EnemyDamage = 1f;
            if (Instance == this)
            {
                Instance = null;
                Room.DirectorManaged = false;
            }
        }

        int ThemeOfRoom(Room room) => room != null && room.IsFloorRoom ? CurrentTheme : -1;

        void OnMapChanged(int previous, int current)
        {
            RebuildLayout();
            ApplyScaling();
            foreach (var room in Room.FloorRooms)
                if (room != null)
                    foreach (var evo in room.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;
        }

        void OnPhaseChanged(Phase previous, Phase current) => ApplyScaling();

        void OnRestChanged(bool previous, bool current) => OnMapChanged(netFloor.Value, netFloor.Value);

        void RebuildLayout()
        {
            if (netSeed.Value == 0) layout = null;
            else layout = netRest.Value ? FloorLayout.RestStop(netFloor.Value, netSeed.Value, !netRestStart.Value) : FloorLayout.Generate(netFloor.Value, netSeed.Value);
        }

        /// <summary>맵별 적 피해 배율을 이 PC에 넣는다 (맞는 사람 PC에서 피해를 계산하므로 모든 PC에서 한다).</summary>
        void ApplyScaling()
        {
            bool idle = netPhase.Value == Phase.Idle;
            RunScaling.EnemyDamage = idle ? 1f : Pick(floorDamage, netFloor.Value) * Meta.Ascension.EnemyDamage(netAscension.Value);
            AstralKin.Inventory.ItemDrops.Map = idle ? 1 : Mathf.Max(1, netFloor.Value); // 상자 등급 확률이 맵마다 다르다 (16-3)
            Meta.Ascension.Current = idle ? 0 : netAscension.Value; // 적 패턴·재화 드랍이 읽는 승천 단계 (모든 PC)
        }

        static float Pick(float[] values, int floor)
        {
            if (values == null || values.Length == 0) return 1f;
            return values[Mathf.Clamp(floor, 1, values.Length) - 1];
        }

        Vector3 SpawnPointForNewPlayer(int index)
        {
            if (rooms.Count > 0 && rooms[0] != null) return rooms[0].PlayerSpawnPoint(index);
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

        /// <summary>
        /// 방장 전용: 새 판을 1맵부터 시작한다. 진행 중이던 판은 버린다.
        /// 마을에서 출발하면 먼저 시작 대기방(상점 없음)에 들르고, 그 방의 포털로 1맵에 간다 (12/10 NK).
        /// </summary>
        public void StartRun() => BeginRun(1, true);

        /// <summary>방장 전용: 새 판을 그 맵부터 시작한다 (시험용. 6이면 블랙홀). 시작 대기방 없이 바로 그 맵으로 간다.</summary>
        public void StartRunAt(int floor) => BeginRun(floor, false);

        /// <summary>방장 전용: 새 판을 그 맵부터 시작한다. startRest면 그 맵 전에 시작 대기방(상점 없음)에 먼저 들른다.</summary>
        void BeginRun(int floor, bool startRest)
        {
            if (!IsServer) return;
            int seed;
            do seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue); while (seed == 0);
            netFloor.Value = Mathf.Clamp(floor, 1, FloorLayout.LastFloor);
            // 열린 맵과 승천 단계는 방을 연 사람의 세이브를 따른다 (Q38). 열린 마지막 맵을 깨면 판이 끝난다 (Q1)
            lastOpenFloor = Mathf.Clamp(Mathf.Max(netFloor.Value, Meta.MetaSave.OpenMaps), 1, FloorLayout.LastFloor);
            netAscension.Value = Meta.MetaSave.RunAscension;
            netSeed.Value = seed;
            netRest.Value = startRest;
            netRestStart.Value = startRest;
            netRunStartedAt.Value = NetworkManager.ServerTime.Time;
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true);
            RunStartedRpc();
            BuildFloor();
        }

        /// <summary>방장 전용: 판을 끝낸다 (방을 치우고 처음 상태로).</summary>
        public void EndRun()
        {
            if (!IsServer) return;
            DespawnFloor();
            ClearFollow();
            SetGather(Gather.None, 0, 0);
            netPortal.Value = false;
            netHiddenOpen.Value = false;
            netRest.Value = false;
            netRestStart.Value = false;
            netVisited.Clear();
            netPhase.Value = Phase.Idle;
            ApplyScaling();
            RunEndedRpc();
        }

        /// <summary>방장 전용: 지금 맵의 방을 모두 놓는다.</summary>
        void BuildFloor()
        {
            DespawnFloor();
            RebuildLayout();
            netVisited.Clear();
            roomOf.Clear();
            pendingFights.Clear();
            emptySince.Clear();
            entryDoor.Clear();
            ClearFollow();
            SetGather(Gather.None, 0, 0);
            netPortal.Value = false;
            netHiddenOpen.Value = false;
            hiddenHits = 0;
            if (layout == null) return;

            float hp = Pick(floorHealth, netFloor.Value) * Meta.Ascension.EnemyHealth(netAscension.Value);
            // 보스 배율은 방 전체가 아니라 보스 자신에게만 곱한다 (보스 방의 부하·승천 10의 부하는 일반 체력)
            float bossHp = Meta.Ascension.BossHealth(netAscension.Value) * Pick(bossHealthScale, netFloor.Value);
            var doorList = new List<Room.FloorDoor>();
            foreach (var r in layout.Rooms)
            {
                var prefab = PrefabFor(r);
                if (prefab == null)
                {
                    Debug.LogWarning($"[RunDirector] {FloorMap.NameOf(r.Type)} 방 프리팹이 없습니다.");
                    rooms.Add(null);
                    continue;
                }
                doorList.Clear();
                foreach (var d in r.Doors)
                    doorList.Add(new Room.FloorDoor { side = (Room.Side)d.Side, offset = d.Offset, tag = (byte)layout.Rooms[d.Target].Type });
                byte flags = r.Type == NodeType.Start || layout.IsRestStop ? Room.FlagPeaceful : r.Type == NodeType.Boss ? Room.FlagSealed : (byte)0;
                int area = r.W * r.H;
                float count = area <= 1 ? 1f : area == 2 ? wideRoomCount : bigRoomCount;

                var room = Instantiate(prefab, (Vector3)RoomCenter(r), Quaternion.identity);
                room.name = $"{prefab.name} ({netFloor.Value}맵 {r.Index}번 {FloorMap.NameOf(r.Type)})";
                room.ConfigureForFloor(r.Index, new Vector2Int(r.W, r.H), doorList, flags, r.Variant, hp, count);
                room.SetSpecialHealth(bossHp, eliteHealthScale);
                if (r.Type == NodeType.Boss)
                {
                    // 12/7: 맵마다 보스 후보 3마리 중 하나 (BossPool). 후보가 없는 맵은 보스 방 프리팹의 보스 그대로.
                    var pool = AstralKin.Enemies.BossPool.Load();
                    var pick = pool != null ? pool.Pick(netFloor.Value, layout.Seed, IsBlackHole) : null;
                    if (pick != null)
                    {
                        room.SetBossOverride(pick);
                        Debug.Log($"[RunDirector] {(IsBlackHole ? "블랙홀" : netFloor.Value + "맵")} 보스: {pick.DisplayName}");
                    }
                }
                room.NetworkObject.Spawn(true);
                room.Cleared += OnRoomCleared;
                rooms.Add(room);
            }

            MixElites();

            settling.Clear();
            foreach (var p in PlayerNetwork.All)
                if (p != null) settling.Add(p.OwnerClientId);
            settleUntil = Time.unscaledTime + 5f;

            netPhase.Value = Phase.InRoom;
            ApplyScaling();
            MarkVisited(FloorLayout.StartIndex);
            // 모든 맵의 첫 방은 전투 방이다 (12/3: 첫 방은 전투로 고정, 그 방이 시작 방). 누가 들어오면 다른 방처럼 싸움이 시작된다.
            // 싸움 없는 시작 방(NodeType.Start)은 지금 배치에 없다. 있으면 적이 없어서 바로 깬 방이 된다.
            if (rooms.Count > 0 && rooms[0] != null && rooms[0].Peaceful) rooms[0].StartFight();
            if (layout.IsRestStop)
            {
                // 대기방: 싸움이 없고 다음 맵으로 가는 포털이 처음부터 열려 있다
                netPhase.Value = Phase.FloorCleared;
                netPortal.Value = true;
            }
            FloorBuiltRpc();
        }

        /// <summary>
        /// 승천 규칙 12: 맵마다 전투 방 2곳(첫 방 빼고)에 엘리트 하나를 섞는다. 고르는 방은 seed로 정해서 판마다 같다.
        /// 엘리트는 엘리트 방 프리팹에 든 엘리트를 쓴다. TEMP: 맵별 엘리트가 생기면 그 맵 엘리트로.
        /// </summary>
        void MixElites()
        {
            if (!Meta.Ascension.Has(netAscension.Value, 12) || layout == null || eliteRoom == null || IsBlackHole) return;
            var elite = eliteRoom.FindElitePrefab();
            if (elite == null) return;
            var candidates = new List<int>();
            foreach (var r in layout.Rooms)
                if (r.Type == NodeType.Combat && r.Index != FloorLayout.StartIndex && r.Index < rooms.Count && rooms[r.Index] != null) candidates.Add(r.Index);
            var rng = new System.Random(netSeed.Value ^ (netFloor.Value * 7919));
            for (int n = 0; n < Meta.Ascension.EliteMixRooms && candidates.Count > 0; n++)
            {
                int pick = rng.Next(candidates.Count);
                rooms[candidates[pick]].SetExtraElite(elite);
                candidates.RemoveAt(pick);
            }
        }

        /// <summary>방장 전용: 그 맵의 일반 몹 프리팹 하나 (전투 방 프리팹에서 고른다). 승천 규칙 10(보스가 부하를 부름)이 쓴다.</summary>
        public Enemies.Enemy PickMobPrefab()
        {
            if (combatRooms.Length == 0) return null;
            var rng = new System.Random(UnityEngine.Random.Range(0, int.MaxValue));
            for (int tries = 0; tries < 8; tries++)
            {
                var room = combatRooms[rng.Next(combatRooms.Length)];
                var mob = room != null ? room.PickMobPrefab(rng) : null;
                if (mob != null) return mob;
            }
            return null;
        }

        Room PrefabFor(LayoutRoom r)
        {
            switch (r.Type)
            {
                case NodeType.Combat:
                case NodeType.Start:
                    // 시작 대기방: 장애물 없는 빈 방이 필요해서 상점 방 프리팹을 빌려 쓰고 상점 주인은 끈다 (HideStartRestShop). TEMP: 전용 방이 없다
                    if (layout != null && layout.IsRestStop) return shopRoom;
                    if (combatRooms.Length == 0) return null;
                    return combatRooms[r.Variant % combatRooms.Length];
                case NodeType.Elite: return eliteRoom;
                case NodeType.Shop: return shopRoom;
                case NodeType.Treasure: return treasureRoom;
                case NodeType.Evolution: return evolutionRoom;
                case NodeType.Hidden: return evolutionRoom; // TEMP: 히든 맵 전용 방이 아직 없어서 진화의 방을 쓴다 (3·4맵이라 히든 진화 또는 보상이 나온다)
                case NodeType.Boss: return bossRoom;
                default: return null;
            }
        }

        void DespawnFloor()
        {
            foreach (var room in rooms)
            {
                if (room == null) continue;
                room.Cleared -= OnRoomCleared;
                room.CancelInvoke(nameof(Room.StartFight));
                room.ResetRoom();
            }
            // 방에 남겨 둔 바닥 아이템은 맵과 함께 사라진다.
            foreach (var item in WorldItem.All.ToArray())
                if (item != null && item.IsSpawned) item.NetworkObject.Despawn(true);
            foreach (var room in rooms)
                if (room != null && room.IsSpawned) room.NetworkObject.Despawn(true);
            rooms.Clear();
        }

        void MarkVisited(int roomIndex)
        {
            if (roomIndex < 0 || netVisited.Contains((byte)roomIndex)) return;
            netVisited.Add((byte)roomIndex);
        }

        void OnRoomCleared(Room room)
        {
            // Q31: 방을 깨면 쓰러진 동료가 다시 일어난다
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsDown) p.ServerRevive(Meta.Ascension.ReviveOnClear(netAscension.Value, reviveOnClearRatio));

            if (layout == null) return;
            if (room.FloorIndex != layout.BossIndex) return;
            if (IsBlackHole || netFloor.Value >= lastOpenFloor)
            {
                // 블랙홀을 깼거나, 열린 마지막 맵을 깼다: 판이 끝난다 (Q1 "열린 마지막 맵까지 한 번에")
                if (!IsBlackHole) FloorClearedRpc();
                netClearedAt.Value = NetworkManager.ServerTime.Time;
                netPhase.Value = Phase.RunCleared;
                RunClearedRpc();
            }
            else
            {
                netPhase.Value = Phase.FloorCleared;
                netPortal.Value = true;
                FloorClearedRpc();
            }
        }

        /// <summary>맵을 깬 뒤 보스 방 포털에 모두 모였다: 상점이 있는 대기방으로 간다 (12/9 NK).</summary>
        void EnterRestStop()
        {
            netRest.Value = true;
            BuildFloor();
            Debug.Log($"[RunDirector] {netFloor.Value}맵을 깨고 대기방으로 감 (다음: {(FloorLayout.IsBlackHole(NextFloorNumber) ? "블랙홀" : NextFloorNumber + "맵")})");
        }

        void NextFloor()
        {
            int next = NextFloorNumber; // 시작 대기방 표시를 끄기 전에 정한다 (시작 대기방이면 지금 맵 그대로)
            netRest.Value = false;
            netRestStart.Value = false;
            netFloor.Value = next;
            BuildFloor();
        }

        // ---- 시험용 치트 (방장만. DevCheats 패널이 부른다) ----

        /// <summary>모두를 그 종류의 방으로 옮긴다 (아직 안 가 본 방 먼저). 보스 방이면 바로 보스전을 시작한다.</summary>
        public void CheatJump(NodeType type)
        {
            if (!IsServer || layout == null || netPhase.Value == Phase.Idle) return;
            int target = -1;
            foreach (var r in layout.Rooms)
            {
                if (r.Type != type) continue;
                if (target < 0) target = r.Index;
                if (!netVisited.Contains((byte)r.Index)) { target = r.Index; break; }
            }
            if (target < 0 || target >= rooms.Count || rooms[target] == null) return;
            if (type == NodeType.Boss && rooms[target].CurrentState == Room.State.Idle)
            {
                EnterBoss();
                return;
            }
            MarkVisited(target);
            ClearFollow();
            PullAll(target, 0, false);
        }

        /// <summary>방장의 캐릭터가 있는 방을 바로 깬다.</summary>
        public void CheatClearRoom()
        {
            if (!IsServer) return;
            var room = Room.Current;
            if (room != null && room.IsFloorRoom) room.ForceClear();
        }

        /// <summary>다음 맵으로 바로 넘어간다 (블랙홀이 마지막). 대기방은 건너뛴다. 시작 대기방에서는 곧 들어갈 맵으로 간다.</summary>
        public void CheatNextFloor()
        {
            if (!IsServer || layout == null || netPhase.Value == Phase.Idle || IsBlackHole) return;
            // 시작 대기방이면 곧 들어갈 맵(1맵)으로 간다
            if (!InStartRest) lastOpenFloor = Mathf.Max(lastOpenFloor, netFloor.Value + 1); // 치트는 잠긴 맵도 넘어간다
            NextFloor();
        }

        // ---- 히든 맵으로 가는 숨겨진 벽 (3·4맵) ----

        /// <summary>모든 PC: 숨겨진 벽의 상태를 이 PC의 방들에 알린다. 방금 열렸으면 알림을 띄운다.</summary>
        void UpdateHiddenWall()
        {
            bool open = netPhase.Value != Phase.Idle && netHiddenOpen.Value;
            int kind = layout != null ? layout.HiddenWallKind : 0;
            if (open == Room.HiddenWallOpen && kind == Room.HiddenWallKind) return;
            bool justOpened = open && !Room.HiddenWallOpen;
            Room.SetHiddenWall(open, kind);
            if (justOpened) Notice.Show("숨겨진 길이 열렸어요");
        }

        /// <summary>이 PC의 플레이어가 금 간 벽을 때렸다: 방장에게 알린다.</summary>
        void OnHiddenWallDamaged(HiddenWall wall)
        {
            if (IsSpawned && !netHiddenOpen.Value) HiddenWallHitRpc();
        }

        /// <summary>
        /// 이 PC의 플레이어가 봉인된 벽 앞에서 F를 눌렀다: 특정 아이템이 있으면 방장에게 열어 달라고 한다.
        /// TEMP: "특정 아이템"이 무엇인지 기획서에 없어서 진화의 돌로 둔다. 가지고 있기만 하면 되고 벽에서는 쓰이지 않는다.
        /// </summary>
        void OnHiddenWallInteracted(HiddenWall wall)
        {
            if (!IsSpawned || netHiddenOpen.Value) return;
            var inventory = AstralKin.Inventory.PlayerInventory.Local;
            if (inventory != null && inventory.EvolutionStones > 0) HiddenWallUnsealRpc();
            else Notice.Show("진화의 돌이 있어야 열 수 있어요");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void HiddenWallHitRpc()
        {
            if (!CanOpenHiddenWall(HiddenWall.Breakable)) return;
            hiddenHits++;
            if (hiddenHits >= Mathf.Max(1, hiddenWallHits)) OpenHiddenWall("부숨");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void HiddenWallUnsealRpc()
        {
            if (CanOpenHiddenWall(HiddenWall.ItemSeal)) OpenHiddenWall("아이템으로 엶");
        }

        bool CanOpenHiddenWall(int kind) =>
            IsServer && layout != null && netPhase.Value != Phase.Idle && layout.HiddenIndex >= 0 && !netHiddenOpen.Value && layout.HiddenWallKind == kind;

        void OpenHiddenWall(string how)
        {
            netHiddenOpen.Value = true;
            Debug.Log($"[RunDirector] 히든 맵으로 가는 벽이 열림 ({how}): {netFloor.Value}맵 {layout.HiddenIndex}번 방");
        }

        /// <summary>히든 맵으로 가는 숨겨진 벽을 바로 연다 (시험용).</summary>
        public void CheatOpenHiddenWall()
        {
            if (IsServer && layout != null && netPhase.Value != Phase.Idle && layout.HiddenIndex >= 0 && !netHiddenOpen.Value) OpenHiddenWall("치트");
        }

        /// <summary>미니맵에 모든 방을 보이게 한다.</summary>
        public void CheatRevealMap()
        {
            if (!IsServer || layout == null) return;
            foreach (var r in layout.Rooms) MarkVisited(r.Index);
        }

        // ---- 시험용 치트 요청 (12/11 NK: 멀티 참가자도 디버그 창의 판·방 치트를 쓴다) ----

        /// <summary>디버그 창의 판·방 치트 종류.</summary>
        public enum DevOp : byte { StartAt, NextFloor, EndRun, Jump, BossPick, OpenHidden, HiddenJump, ClearRoom, RevealMap }

        /// <summary>
        /// 디버그 창이 부른다. 방장이면 바로 하고, 참가자면 방장에게 보내 방장 PC가 대신 한다.
        /// arg: StartAt = 맵 번호, Jump = NodeType, BossPick = 보스 후보 번호(-1 = 랜덤).
        /// </summary>
        public void DevCheat(DevOp op, int arg = 0)
        {
            if (IsServer) RunDevCheat(op, arg);
            else if (IsSpawned) DevCheatRpc(op, arg);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void DevCheatRpc(DevOp op, int arg)
        {
            if (!AstralKin.DevTools.DevMode.Available) return; // 출시 빌드 방장은 받지 않는다
            RunDevCheat(op, arg);
        }

        /// <summary>방장 PC: 치트를 한다. 방 깨기는 방장 캐릭터가 있는 방이다.</summary>
        void RunDevCheat(DevOp op, int arg)
        {
            switch (op)
            {
                case DevOp.StartAt: StartRunAt(arg); break;
                case DevOp.NextFloor: CheatNextFloor(); break;
                case DevOp.EndRun: EndRun(); break;
                case DevOp.Jump: CheatJump((NodeType)arg); break;
                case DevOp.BossPick: AstralKin.Enemies.BossPool.ForcedIndex = arg; break;
                case DevOp.OpenHidden: CheatOpenHiddenWall(); break;
                case DevOp.HiddenJump: CheatOpenHiddenWall(); CheatJump(NodeType.Hidden); break;
                case DevOp.ClearRoom: CheatClearRoom(); break;
                case DevOp.RevealMap: CheatRevealMap(); break;
            }
        }

        void Update()
        {
            if (!IsSpawned) return;
            LocalTrack();
            LocalReportChoosing();
            UpdatePortalVisual();
            UpdateHiddenWall();
            HideStartRestShop();
            if (!IsServer || netPhase.Value == Phase.Idle || layout == null) return;
            ServerTrackPlayers();
            ServerCheckFights();
            ServerCheckFollow();
            ServerCheckGather();
        }

        /// <summary>
        /// 모든 PC: 시작 대기방은 상점 방 프리팹을 빌려 쓰지만 상점이 없다 (12/10 NK). 이 PC의 상점 주인을 끈다.
        /// 방이 생기는 때와 대기방 값이 오는 때가 PC마다 달라서 방 소환 때가 아니라 매 프레임 본다 (시작 대기방에 있을 때만).
        /// </summary>
        void HideStartRestShop()
        {
            if (!InStartRest || layout == null || !layout.IsRestStop) return;
            foreach (var room in Room.FloorRooms)
            {
                if (room == null || room.FloorIndex != FloorLayout.StartIndex) continue;
                foreach (var shop in room.GetComponentsInChildren<ShopStation>()) shop.gameObject.SetActive(false);
            }
        }

        /// <summary>쓰러지지 않은 사람 수.</summary>
        static int AliveCount()
        {
            int n = 0;
            foreach (var p in PlayerNetwork.All) if (p != null && !p.IsDown) n++;
            return n;
        }

        /// <summary>
        /// 방장: 그 자리가 어느 방의 걸어 다니는 곳(벽 안쪽, InnerRect) 안인지. 벽·문턱 위면 -1이다 (부르는 쪽은 앞 방을 그대로 둔다).
        /// 12/9 NK 버그 "친구가 방을 먼저 넘어가면 내가 안 넘어갈 때가 있다": 예전에는 벽까지 포함한 방 전체(WorldRect)로 셌다.
        /// 위쪽 방에서 내려가다 닫힌 문에 막히면 발이 두 방의 경계선에 딱 붙어서, 물리 오차 몇 밀리 차이로 "이미 싸우는 방 안"으로 세어질 수 있었다.
        /// 그러면 따라가기가 그 사람을 "이미 안에 있다"며 건너뛰고, 안에 있는 사람 수도 다 찬 것으로 보여서 다시 걸리지도 않았다 (싸움이 끝날 때까지 밖에 갇힘).
        /// 벽 안쪽으로만 세면 닫힌 문 앞(벽 띠)에 선 사람은 늘 원래 방에 있는 것으로 센다.
        /// </summary>
        int ServerRoomIndexAt(Vector2 pos)
        {
            foreach (var room in rooms)
                if (room != null && room.InnerRect.Contains(pos)) return room.FloorIndex;
            return -1;
        }

        /// <summary>플레이어마다 어느 방에 있는지 보고, 방을 옮겼으면 그 방의 싸움과 따라가기를 시작한다.</summary>
        void ServerTrackPlayers()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                int idx = ServerRoomIndexAt(p.transform.position);
                if (idx < 0) continue;
                if (settling.Contains(p.OwnerClientId))
                {
                    if (idx != FloorLayout.StartIndex && Time.unscaledTime < settleUntil) continue;
                    settling.Remove(p.OwnerClientId);
                }
                if (!roomOf.TryGetValue(p.OwnerClientId, out int prev)) prev = -1;
                if (idx == prev) continue;
                roomOf[p.OwnerClientId] = idx;
                OnPlayerEntered(idx, prev);
            }
        }

        void OnPlayerEntered(int roomIndex, int previous)
        {
            var room = roomIndex < rooms.Count ? rooms[roomIndex] : null;
            if (room == null) return;
            if (previous >= 0) entryDoor[roomIndex] = DoorFrom(roomIndex, previous);
            if (!netVisited.Contains((byte)roomIndex))
            {
                MarkVisited(roomIndex);
                // Q21: 누가 새 방에 들어가면 3초 뒤 나머지도 그 방 입구로 옮겨진다 (혼자면 그냥 지나간다)
                // 12/8 NK 버그 "가끔 다른 플레이어가 안 넘어간다": 따라가기가 걸려 있는 3초 안에 앞사람이 또 새 방으로 가면
                // 예전에는 새 방 따라가기를 버렸다. 그 방이 싸움 없는 방(상점·보물·진화)이면 뒷사람은 끝내 옮겨지지 않았다.
                // 이제는 가장 최근에 처음 들어간 방으로 목표를 바꾼다.
                if (PlayerNetwork.All.Count > 1) StartFollow(roomIndex, DoorFrom(roomIndex, previous));
            }
            if (room.CurrentState == Room.State.Idle && !room.SealedUntilFight && !pendingFights.ContainsKey(roomIndex))
                pendingFights[roomIndex] = Time.time + (!room.HasEnemies ? 0.05f : roomIndex == FloorLayout.StartIndex ? startRoomFightDelay : fightStartDelay);
        }

        /// <summary>그 방 안에 있는 사람 수 (쓰러진 사람 포함).</summary>
        int PlayersIn(int roomIndex)
        {
            int n = 0;
            foreach (var p in PlayerNetwork.All)
                if (p != null && roomOf.TryGetValue(p.OwnerClientId, out int at) && at == roomIndex) n++;
            return n;
        }

        /// <summary>
        /// 들어온 뒤 잠깐 있다가 싸움을 시작한다. 그사이 모두 다른 방으로 옮겨졌으면(3초 따라가기) 시작하지 않는다:
        /// 빈 방에서 싸움이 시작되면 문이 닫혀 그 방에 다시 들어갈 수 없게 된다.
        /// 싸우는 중에 방이 비면(따라가기로 끌려 나감) 방을 처음 상태로 되돌려 다음에 들어올 때 다시 싸우게 한다.
        /// </summary>
        void ServerCheckFights()
        {
            bool hold = ServerChoiceHold();
            scratchRooms.Clear();
            foreach (var kv in pendingFights) if (Time.time >= kv.Value) scratchRooms.Add(kv.Key);
            foreach (int index in scratchRooms)
            {
                // 누가 고르기 카드를 보고 있으면 아직 시작하지 않는다. 다 고르면 조금(fightStartDelay) 있다가 시작한다.
                if (hold)
                {
                    pendingFights[index] = Time.time + fightStartDelay;
                    continue;
                }
                pendingFights.Remove(index);
                var room = index < rooms.Count ? rooms[index] : null;
                if (room == null || room.CurrentState != Room.State.Idle) continue;
                if (!room.HasEnemies || PlayersIn(index) > 0) room.StartFight();
            }

            int everyone = PlayerNetwork.All.Count;
            for (int index = 0; index < rooms.Count; index++)
            {
                var room = rooms[index];
                int inside = room != null && room.CurrentState == Room.State.Fighting ? PlayersIn(index) : 0;
                // 싸움이 시작됐는데 밖에 남은 사람이 있으면(문이 닫혀 걸어서는 못 들어온다) 3초 뒤 안으로 옮긴다.
                // 이미 가 본 방이거나 다른 따라가기와 겹쳐 처음 들어갈 때 따라가기가 걸리지 않은 경우를 여기서 잡는다.
                if (inside > 0 && inside < everyone && netFollowRoom.Value < 0)
                    StartFollow(index, entryDoor.TryGetValue(index, out int door) ? door : 0);
                if (room == null || room.CurrentState != Room.State.Fighting || inside > 0)
                {
                    emptySince.Remove(index);
                    continue;
                }
                if (!emptySince.TryGetValue(index, out float since)) emptySince[index] = Time.time;
                else if (Time.time - since > 1.5f)
                {
                    emptySince.Remove(index);
                    Debug.Log($"[RunDirector] {index}번 방이 싸우는 중에 비어서 처음 상태로 되돌림");
                    room.ResetRoom();
                }
            }
        }

        /// <summary>
        /// 모든 PC: 내가 고르기 카드를 보고 있는지(또는 곧 볼지) 바뀌면 방장에게 알린다.
        /// 판이 진행 중일 때만 센다 (판이 끝나면 '안 고름'으로 알린다).
        /// </summary>
        void LocalReportChoosing()
        {
            var view = AstralKin.GameUI.ChoiceView.Instance;
            bool now = netPhase.Value != Phase.Idle && (LocalPickPending || (view != null && view.IsOpen));
            if (now == reportedChoosing) return;
            reportedChoosing = now;
            ReportChoosingRpc(now);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void ReportChoosingRpc(bool choosing, RpcParams rpcParams = default)
        {
            ulong id = rpcParams.Receive.SenderClientId;
            if (choosing) choosingClients.Add(id);
            else choosingClients.Remove(id);
        }

        /// <summary>
        /// 방장: 새 싸움 시작을 미룰지. 접속해 있는 누군가가 고르기 카드를 보고 있으면 미룬다.
        /// 한 번 미루기 시작해서 maxChoiceHold초가 지나면(자리를 비운 사람 등) 더 미루지 않는다.
        /// </summary>
        bool ServerChoiceHold()
        {
            bool anyone = false;
            if (choosingClients.Count > 0)
                foreach (var p in PlayerNetwork.All)
                    if (p != null && choosingClients.Contains(p.OwnerClientId)) { anyone = true; break; }
            if (!anyone)
            {
                choiceHoldSince = -1f;
                return false;
            }
            if (choiceHoldSince < 0f)
            {
                choiceHoldSince = Time.time;
                Debug.Log("[RunDirector] 고르기 카드를 보는 사람이 있어서 새 싸움 시작을 미룸");
            }
            return Time.time - choiceHoldSince < maxChoiceHold;
        }

        /// <summary>previous 방에서 roomIndex 방으로 들어올 때 지나는 문 (roomIndex 방의 문 번호, 모르면 0).</summary>
        int DoorFrom(int roomIndex, int previous)
        {
            var doors = layout.Rooms[roomIndex].Doors;
            for (int i = 0; i < doors.Count; i++)
                if (doors[i].Target == previous) return i;
            return 0;
        }

        void StartFollow(int roomIndex, int door)
        {
            followDoor = door;
            netFollowAt.Value = NetworkManager.ServerTime.Time + followDelay;
            netFollowRoom.Value = roomIndex;
        }

        void ClearFollow()
        {
            if (netFollowRoom.Value != -1) netFollowRoom.Value = -1;
        }

        void ServerCheckFollow()
        {
            int target = netFollowRoom.Value;
            if (target < 0 || NetworkManager.ServerTime.Time < netFollowAt.Value) return;
            ClearFollow();
            // 그사이 그 방에 아무도 없게 됐으면(앞사람이 되돌아감) 아무도 옮기지 않는다. 빈 방으로 끌려가 혼자 남지 않게
            if (PlayersIn(target) == 0)
            {
                Debug.Log($"[RunDirector] 따라가기 취소: {target}번 방이 비어 있음");
                return;
            }
            PullAll(target, followDoor, true);
        }

        /// <summary>모두를 그 방의 그 문 안쪽으로 옮긴다. onlyOutside면 이미 그 방에 있는 사람은 두고 간다.</summary>
        void PullAll(int roomIndex, int door, bool onlyOutside)
        {
            var room = roomIndex < rooms.Count ? rooms[roomIndex] : null;
            if (room == null) return;
            int slot = 0;
            Rect inner = room.InnerRect;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                int mySlot = slot++;
                // 이미 안에 있는지는 기록(roomOf)이 아니라 지금 자리로 본다: 기록은 앞 방을 그대로 두는 경우가 있어서 늦을 수 있다
                if (onlyOutside && inner.Contains(p.transform.position)) continue;
                Debug.Log($"[RunDirector] 따라가기: P{p.Slot + 1}을(를) {roomIndex}번 방으로 옮김");
                PullRpc(p.OwnerClientId, room.FloorDoorInside(door, mySlot));
            }
        }

        /// <summary>보스 문(싸우기 전)이나 포털(보스를 깬 뒤) 앞에 모두 모였는지 본다.</summary>
        void ServerCheckGather()
        {
            Gather kind = Gather.None;
            Vector2 spot = default;
            float radius = gatherRadius;
            // 대기방은 보스 방이 없다 (BossIndex -1)
            var bossLayout = layout.BossIndex >= 0 ? layout.Rooms[layout.BossIndex] : null;
            var boss = bossLayout != null && layout.BossIndex < rooms.Count ? rooms[layout.BossIndex] : null;
            if (netPhase.Value == Phase.InRoom && boss != null && boss.CurrentState == Room.State.Idle && bossLayout.Doors.Count > 0)
            {
                var link = bossLayout.Doors[0];
                var parent = link.Target < rooms.Count ? rooms[link.Target] : null;
                if (parent != null && parent.CurrentState != Room.State.Fighting && link.TargetDoor < parent.FloorDoorCount)
                {
                    kind = Gather.BossDoor;
                    spot = parent.FloorDoorPosition(link.TargetDoor);
                }
            }
            else if (netPhase.Value == Phase.FloorCleared && netPortal.Value)
            {
                kind = Gather.Portal;
                spot = PortalPosition;
            }

            int at = 0, needed = 0;
            if (kind != Gather.None)
            {
                needed = AliveCount();
                foreach (var p in PlayerNetwork.All)
                    if (p != null && !p.IsDown && Vector2.Distance(p.transform.position, spot) <= radius) at++;
                if (at == 0) kind = Gather.None;
            }
            SetGather(kind, at, needed);

            if (kind == Gather.None || needed <= 0 || at < needed)
            {
                gatherTimer = 0f;
                return;
            }
            gatherTimer += Time.deltaTime;
            if (gatherTimer < gatherTime) return;
            gatherTimer = 0f;
            if (kind == Gather.BossDoor) EnterBoss();
            else if (netRest.Value) NextFloor();
            else EnterRestStop();
        }

        void SetGather(Gather kind, int at, int needed)
        {
            if (netGather.Value != kind) netGather.Value = kind;
            if (netAtDoor.Value != at) netAtDoor.Value = at;
            if (netNeeded.Value != needed) netNeeded.Value = needed;
        }

        /// <summary>모두 보스 방 안으로 옮기고 싸움을 시작한다.</summary>
        void EnterBoss()
        {
            int index = layout.BossIndex;
            var boss = rooms[index];
            if (boss == null) return;
            MarkVisited(index);
            ClearFollow();
            foreach (var p in PlayerNetwork.All)
                if (p != null) roomOf[p.OwnerClientId] = index;
            PullAll(index, 0, false);
            if (!boss.IsInvoking(nameof(Room.StartFight))) boss.Invoke(nameof(Room.StartFight), fightStartDelay + 0.5f);
        }

        // ---- 모든 PC ----

        /// <summary>이 PC의 캐릭터가 있는 방을 Room.Current로 정한다. 새 맵이 놓였으면 시작 방으로 옮긴다.</summary>
        void LocalTrack()
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
            if (pendingStartTeleport)
            {
                var start = RoomObject(FloorLayout.StartIndex);
                if (start == null) return;
                pendingStartTeleport = false;
                int index = 0;
                foreach (var p in PlayerNetwork.All)
                    if (p != me && p.OwnerClientId < me.OwnerClientId) index++;
                TeleportLocal(start.PlayerSpawnPoint(index));
                Room.SetCurrent(start);
                localSettleUntil = Time.unscaledTime + 1.5f;
                return;
            }
            if (netPhase.Value == Phase.Idle) return;
            // 옮긴 직후에는 참가자 쪽 자리가 옛 자리와 새 자리 사이를 잠깐 오간다: 그동안 지금 방이 깜빡이지 않게 한다
            if (Time.unscaledTime < localSettleUntil) return;
            Vector2 pos = me.transform.position;
            var current = Room.Current;
            if (current != null && current.IsFloorRoom && current.WorldRect.Contains(pos)) return;
            foreach (var room in Room.FloorRooms)
            {
                if (room == null || !room.WorldRect.Contains(pos)) continue;
                Room.SetCurrent(room);
                return;
            }
        }

        void UpdatePortalVisual()
        {
            bool show = netPortal.Value && netPhase.Value == Phase.FloorCleared && layout != null;
            if (!show)
            {
                if (portalVisual != null) Destroy(portalVisual);
                portalVisual = null;
                return;
            }
            if (portalVisual == null)
            {
                // TEMP: 포털 그림이 없어서 코드로 그린 고리 (최종 그림 필요)
                portalVisual = new GameObject("NextMapPortal_TEMP");
                var outer = portalVisual.AddComponent<SpriteRenderer>();
                outer.sprite = ProceduralSprites.Circle(48);
                outer.color = new Color32(0xA0, 0x8A, 0xE2, 255);
                var inner = new GameObject("Core").AddComponent<SpriteRenderer>();
                inner.transform.SetParent(portalVisual.transform, false);
                inner.sprite = ProceduralSprites.Disc(32);
                inner.color = new Color32(0x92, 0xE8, 0xFA, 220);
                PlacePortalVisual(PortalPosition);
            }
            // 보스 방 포털로 대기방에 들어가면 포털이 닫혔다가 같은 프레임에 대기방 포털로 다시 열린다.
            // 그래서 그림이 지워지지 않고 사라진 보스 방 자리에 남아 대기방에서는 포털이 안 보였다 (12/10). 자리가 바뀌면 옮긴다.
            Vector2 want = PortalPosition;
            if ((want - portalVisualAt).sqrMagnitude > 0.0001f) PlacePortalVisual(want);
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f);
            portalVisual.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        void PlacePortalVisual(Vector2 at)
        {
            portalVisualAt = at;
            portalVisual.transform.position = at;
            int order = Mathf.RoundToInt(-at.y * Room.PixelsPerUnit) - 40;
            foreach (var sr in portalVisual.GetComponentsInChildren<SpriteRenderer>()) sr.sortingOrder = order;
        }

        /// <summary>
        /// 진화의 방이 보상 방이 됐을 때 (3·4맵에서 히든 진화를 못 하거나 5맵): 이 PC의 플레이어에게 보스 등급 아이템 하나를 준다.
        /// TEMP: 보상 방의 내용은 기획서에 "보상 방"으로만 있어서 임시로 정했다.
        /// </summary>
        void OnEvolutionReward(EvolutionRoom room, PlayerForm who)
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null || who == null || who.gameObject != me.gameObject) return;
            var item = AstralKin.Inventory.ItemDrops.GiveToLocalPlayer(AstralKin.Inventory.DropSource.Boss);
            if (item != null) Notice.Show($"진화의 방 보상: {item.displayName}");
        }

        /// <summary>새 방이 이 PC에 생기면 테마로 칠하고, 보스 문을 꾸미고, 진화의 방에 맵 번호를 넣는다.</summary>
        void OnRoomSpawned(Room room)
        {
            if (!room.IsFloorRoom) return;
            DungeonSkin.Attach(room);
            foreach (var evo in room.GetComponentsInChildren<EvolutionRoom>(true)) evo.floor = netFloor.Value;
            room.LayoutChanged += DressDoors;
            room.FightStarted += OnRoomFightStarted;
            DressDoors(room);
        }

        /// <summary>Q20: 보스 방으로 가는 문은 누가 봐도 보스 방이게 크고 붉게 깜박인다. TEMP: 맵별 보스 입구 그림이 나오면 바꾼다.</summary>
        static void DressDoors(Room room)
        {
            for (int i = 0; i < room.FloorDoorCount; i++)
            {
                var door = room.FloorDoorAt(i);
                if (door == null) continue;
                if (door.Tag == (byte)NodeType.Boss) door.SetLook(1.6f, new Color32(0xED, 0x96, 0x7D, 255), new Color32(0xF2, 0xD7, 0x68, 255));
                else if (door.Tag == (byte)NodeType.Elite) door.SetLook(1f, new Color32(0xC6, 0x83, 0xED, 255), Color.white);
            }
        }

        /// <summary>싸움이 시작돼 문이 닫힐 때 내 캐릭터가 문턱에 걸쳐 있으면 방 안쪽으로 옮긴다.</summary>
        void OnRoomFightStarted(Room room)
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null || !room.IsFloorRoom) return;
            Vector2 p = me.transform.position;
            if (!room.WorldRect.Contains(p)) return;
            Rect inner = room.InnerRect;
            const float margin = 0.6f;
            inner.xMin += margin; inner.xMax -= margin;
            inner.yMin += margin; inner.yMax -= margin;
            if (inner.Contains(p)) return;
            TeleportLocal(new Vector3(Mathf.Clamp(p.x, inner.xMin, inner.xMax), Mathf.Clamp(p.y, inner.yMin, inner.yMax), 0f));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PullRpc(ulong clientId, Vector3 pos)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.LocalClientId != clientId) return;
            TeleportLocal(pos);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FloorBuiltRpc()
        {
            pendingStartTeleport = true;
            GachaState.ResetMap(); // 뽑기 값은 맵이 바뀌면 첫 값으로 돌아간다 (16-3)
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RunStartedRpc()
        {
            RunCurrency.ResetRun();
            GachaState.ResetMap();
            RunStarted?.Invoke(this);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FloorClearedRpc()
        {
            Debug.Log($"[RunDirector] {netFloor.Value}맵 클리어! {FormatTime(RunElapsed)}");
            HiddenUnlocks.OnBossDefeated(netFloor.Value); // Q27: 히든 진화 해금 조건
            FloorCleared?.Invoke(this);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RunClearedRpc()
        {
            Debug.Log($"[RunDirector] 판 클리어! ({(IsBlackHole ? "블랙홀" : netFloor.Value + "맵까지")}, 승천 {netAscension.Value}) {FormatTime(RunElapsed)}");
            RunCleared?.Invoke(this);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RunEndedRpc()
        {
            RunEnded?.Invoke(this);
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
