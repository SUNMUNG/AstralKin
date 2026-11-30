using System;
using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방 하나: 한 화면 크기의 벽, 적 웨이브, 방 클리어 판정, 문.
    /// 싸움이 시작되면 문이 닫히고, 마지막 웨이브의 적이 다 죽으면 방 클리어가 되고 문이 열린다.
    /// 카메라는 RoomCamera가 Room.Current의 가운데에 고정한다.
    /// </summary>
    public class Room : MonoBehaviour
    {
        public const int PixelsPerUnit = 32;

        public enum State { Idle, Fighting, Cleared }

        [Serializable]
        public class SpawnEntry
        {
            public Enemy prefab;
            [Min(0)] public int count = 1;
        }

        [Serializable]
        public class Wave
        {
            public SpawnEntry[] spawns = Array.Empty<SpawnEntry>();
        }

        [Header("크기 (픽셀)")]
        [Tooltip("방 전체 크기. 640×360 = 한 화면.")]
        [SerializeField] Vector2Int sizePx = new Vector2Int(640, 360);
        [Tooltip("TEMP: 벽 두께는 기획서에 없음. 타일 크기가 정해지면 맞춘다.")]
        [SerializeField] int wallPx = 32;

        [Header("적")]
        [Tooltip("차례대로 나오는 웨이브. 앞 웨이브를 다 잡으면 다음 웨이브가 나온다.")]
        [SerializeField] Wave[] waves = Array.Empty<Wave>();
        [Tooltip("적이 생기는 곳이 벽에서 떨어진 거리 (유닛)")]
        [SerializeField] float spawnMargin = 1f;
        [Tooltip("적이 플레이어 바로 옆에 생기지 않게 하는 거리 (유닛)")]
        [SerializeField] float minSpawnDistanceFromPlayer = 4f;

        [Header("시작")]
        [Tooltip("켜면 씬이 시작될 때 바로 싸움을 시작한다. 노드 지도(4단계) 전까지 쓰는 방식.")]
        [SerializeField] bool startOnPlay = true;
        [SerializeField] float startDelay = 0.5f;

        [Header("문")]
        [SerializeField] RoomDoor[] doors = Array.Empty<RoomDoor>();

        readonly List<Enemy> alive = new List<Enemy>();

        /// <summary>지금 플레이어가 있는 방. 카메라와 HUD가 쓴다.</summary>
        public static Room Current { get; private set; }

        public State CurrentState { get; private set; } = State.Idle;
        public int WaveIndex { get; private set; } = -1;
        public int WaveCount => waves.Length;
        public int AliveCount => alive.Count;
        /// <summary>싸움을 시작한 뒤 지난 시간. 클리어하면 멈춘다.</summary>
        public float Elapsed => CurrentState == State.Idle ? 0f : (CurrentState == State.Cleared ? clearedAt : Time.time) - startedAt;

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

        public event Action<Room> FightStarted;
        public event Action<Room, int> WaveStarted;
        public event Action<Room> Cleared;

        float startedAt;
        float clearedAt;

        void Awake()
        {
            BuildWalls();
            if (doors.Length == 0) doors = GetComponentsInChildren<RoomDoor>(true);
            foreach (var d in doors) d.Room = this;
        }

        void OnEnable()
        {
            if (Current == null) Current = this;
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        void Start()
        {
            SetDoorsOpen(true);
            if (startOnPlay) Invoke(nameof(StartFight), startDelay);
        }

        /// <summary>싸움 시작: 문을 닫고 첫 웨이브를 부른다. 적이 없는 방이면 바로 클리어.</summary>
        public void StartFight()
        {
            if (CurrentState != State.Idle) return;
            Current = this;
            CurrentState = State.Fighting;
            startedAt = Time.time;
            SetDoorsOpen(false);
            FightStarted?.Invoke(this);
            NextWave();
        }

        void NextWave()
        {
            WaveIndex++;
            if (WaveIndex >= waves.Length)
            {
                Clear();
                return;
            }
            foreach (var entry in waves[WaveIndex].spawns)
            {
                if (entry == null || entry.prefab == null) continue;
                for (int i = 0; i < entry.count; i++) Spawn(entry.prefab);
            }
            WaveStarted?.Invoke(this, WaveIndex);
            if (alive.Count == 0) NextWave();
        }

        void Spawn(Enemy prefab)
        {
            var enemy = Instantiate(prefab, PickSpawnPoint(), Quaternion.identity, transform);
            alive.Add(enemy);
            enemy.Died += OnEnemyDied;
        }

        Vector2 PickSpawnPoint()
        {
            Rect r = InnerRect;
            r.xMin += spawnMargin; r.xMax -= spawnMargin;
            r.yMin += spawnMargin; r.yMax -= spawnMargin;
            Vector2 player = PlayerMotor.Local != null ? (Vector2)PlayerMotor.Local.transform.position : Center;
            Vector2 best = r.center;
            float bestDist = -1f;
            for (int i = 0; i < 20; i++)
            {
                var p = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), UnityEngine.Random.Range(r.yMin, r.yMax));
                float d = Vector2.Distance(p, player);
                if (d >= minSpawnDistanceFromPlayer) return Snap(p);
                if (d > bestDist) { bestDist = d; best = p; }
            }
            return Snap(best);
        }

        static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x * PixelsPerUnit), Mathf.Round(p.y * PixelsPerUnit)) / PixelsPerUnit;

        void OnEnemyDied(Enemy enemy)
        {
            enemy.Died -= OnEnemyDied;
            alive.Remove(enemy);
            if (CurrentState == State.Fighting && alive.Count == 0) NextWave();
        }

        void Clear()
        {
            CurrentState = State.Cleared;
            clearedAt = Time.time;
            SetDoorsOpen(true);
            Cleared?.Invoke(this);
        }

        void SetDoorsOpen(bool open)
        {
            foreach (var d in doors) if (d != null) d.SetOpen(open);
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
        }
    }
}
