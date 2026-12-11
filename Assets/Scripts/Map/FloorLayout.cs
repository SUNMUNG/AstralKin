using System;
using System.Collections.Generic;

namespace AstralKin.Map
{
    /// <summary>방과 방을 잇는 문 하나 (한쪽 방에서 본 것). 건너편 방에도 짝이 되는 문이 하나 있다.</summary>
    public sealed class LayoutDoor
    {
        /// <summary>문이 난 벽: 0 위, 1 오른쪽, 2 아래, 3 왼쪽 (Room.Side와 같은 순서).</summary>
        public int Side;
        /// <summary>그 벽에서 몇 번째 칸인지 (왼쪽·아래부터 0).</summary>
        public int Offset;
        /// <summary>문 너머 방 번호.</summary>
        public int Target;
        /// <summary>건너편 방의 Doors에서 짝이 되는 문 번호.</summary>
        public int TargetDoor;
    }

    /// <summary>층 배치 안의 방 하나. 크기 단위는 화면 한 장(640×360)짜리 칸.</summary>
    public sealed class LayoutRoom
    {
        public int Index;
        public NodeType Type;
        /// <summary>왼쪽 아래 칸.</summary>
        public int X, Y;
        /// <summary>칸 수 (1×1, 2×1, 2×2).</summary>
        public int W = 1, H = 1;
        /// <summary>시작 방에서 문을 몇 번 지나야 닿는지.</summary>
        public int Depth;
        /// <summary>방 배치·장애물을 고르는 값 (모든 PC에서 같다).</summary>
        public int Variant;
        public readonly List<LayoutDoor> Doors = new List<LayoutDoor>();

        public bool Contains(int cx, int cy) => cx >= X && cx < X + W && cy >= Y && cy < Y + H;
        public bool HasDoor(int side, int offset)
        {
            foreach (var d in Doors) if (d.Side == side && d.Offset == offset) return true;
            return false;
        }
        public bool IsConnectedTo(int other)
        {
            foreach (var d in Doors) if (d.Target == other) return true;
            return false;
        }
    }

    /// <summary>
    /// 한 맵(층)의 방 배치 (테스트 기획 Q18~Q20, Q23, 4장 "맵", 12/3 최종).
    /// - 세피리아 방식: 방들이 칸 격자 위에 실제로 붙어 있고, 문으로 옆방에 걸어간다. 노드 지도는 없다.
    /// - 방 수 12개: 일반 전투 6 + 엘리트 2 + 보물상자 2 + 상점 1 + 보스 1.
    ///   첫 방은 전투로 고정이고 그 방이 시작 방이다 (0번 방, 한 화면 크기). 따로 쉬는 시작 방은 없다.
    ///   1·2맵은 일반 전투 방 하나가 진화의 방으로 바뀐다 (전투 5 + 진화 1). 3맵부터는 진화의 방이 없다.
    /// - 방 크기: 한 화면(1×1), 가로 두 화면(2×1), 가로세로 두 화면(2×2). 시작 방이 아닌 전투 방만 6:3:1로 섞는다.
    /// - 시작 방에서 전투 방 2~3개를 더 지나면 보스 방에 닿는다 (큰길). 나머지 전투 방과 특수 방은 가지로 붙는다.
    ///   특수 방과 보스 방은 문이 하나뿐인 막다른 방이다. 보스 방은 찾으면 바로 들어갈 수 있다 (Q20).
    /// - 전투 방끼리는 가끔 문이 하나 더 나서 길이 돌아 이어진다.
    /// - 블랙홀(6번째 층)은 방 5개짜리 짧은 맵이다 (3장): 전투 3(첫 방이 시작 방) + 휴식·상점 1 + 최종 보스.
    ///   시작 방 → 전투 → 전투 → 보스로 한 줄로 이어지고, 휴식·상점 방은 마지막 전투 방 옆에 붙는다 (TEMP: 이어지는 모양은 기획서에 없다).
    /// - 3·4맵에는 히든 맵 방이 하나 더 있다 (12개 방과 따로, 12/3). 시작 방이 아닌 전투 방 뒤에 막다른 방으로 붙고,
    ///   들어가는 문은 숨겨진 벽이다: 금 간 벽(공격으로 부숨) 또는 봉인된 벽(특정 아이템을 가지고 상호작용). 어느 쪽인지는 배치가 정한다 (TEMP: 반반).
    /// 같은 seed면 모든 PC에서 같은 배치가 나온다 (방장이 seed만 보내면 된다). 유니티 없이도 도는 순수 C#이다.
    /// TEMP: 큰길 길이, 가지가 붙는 규칙, 돌아 이어지는 문의 확률은 기획서에 없어서 임시로 정했다.
    /// </summary>
    public sealed class FloorLayout
    {
        /// <summary>일반 맵 수 (1~5맵).</summary>
        public const int MapCount = 5;
        /// <summary>마지막 층 (블랙홀).</summary>
        public const int LastFloor = MapCount + 1;
        /// <summary>한 맵의 방 수 (12/3 최종 기획서 4장).</summary>
        public const int RoomsPerMap = 12;
        /// <summary>일반 전투 방 수. 시작 방(첫 전투 방)을 포함한다. 1·2맵은 이 가운데 하나가 진화의 방으로 바뀐다.</summary>
        public const int CombatRooms = 6;
        public const int EliteRooms = 2;
        public const int TreasureRooms = 2;
        /// <summary>진화의 방이 있는 마지막 맵. 그다음 맵부터는 진화의 방이 없다.</summary>
        public const int LastEvolutionFloor = 2;
        /// <summary>블랙홀의 방 수와 그중 전투 방 수 (3장: 전투 3, 휴식·상점 1, 최종 보스).</summary>
        public const int BlackHoleRooms = 5;
        public const int BlackHoleCombatRooms = 3;
        /// <summary>히든 맵이 있는 맵 (3·4맵, 12/3).</summary>
        public const int FirstHiddenFloor = 3;
        public const int LastHiddenFloor = 4;

        public readonly int Floor;
        public readonly int Seed;
        public readonly IReadOnlyList<LayoutRoom> Rooms;
        public readonly int BossIndex;
        public const int StartIndex = 0;
        /// <summary>히든 맵 방의 번호 (없으면 -1).</summary>
        public readonly int HiddenIndex;
        /// <summary>
        /// 히든 맵으로 가는 숨겨진 벽의 종류: 0 = 금 간 벽(공격으로 부숨), 1 = 봉인된 벽(아이템을 가지고 상호작용). Rooms.HiddenWall의 값과 같다.
        /// TEMP: 어느 벽이 나올지는 기획서에 없어서 배치 값의 홀짝으로 정한다 (반반).
        /// </summary>
        public int HiddenWallKind => HiddenIndex >= 0 ? Rooms[HiddenIndex].Variant & 1 : 0;

        FloorLayout(int floor, int seed, List<LayoutRoom> rooms, int boss)
        {
            Floor = floor;
            Seed = seed;
            Rooms = rooms;
            BossIndex = boss;
            HiddenIndex = -1;
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Type == NodeType.Hidden) HiddenIndex = i;
        }

        public static bool IsBlackHole(int floor) => floor >= LastFloor;
        public static bool HasEvolutionRoom(int floor) => floor <= LastEvolutionFloor;
        public static bool HasHiddenMap(int floor) => floor >= FirstHiddenFloor && floor <= LastHiddenFloor;
        /// <summary>그 맵의 일반 전투 방 수 (시작 방 포함).</summary>
        public static int CombatCount(int floor) => IsBlackHole(floor) ? BlackHoleCombatRooms : HasEvolutionRoom(floor) ? CombatRooms - 1 : CombatRooms;

        /// <summary>그 맵의 특수 방들 (전투 방 뒤에 막다른 방으로 붙는다).</summary>
        static List<NodeType> SpecialRooms(int floor)
        {
            var list = new List<NodeType>();
            if (HasEvolutionRoom(floor)) list.Add(NodeType.Evolution);
            list.Add(NodeType.Shop);
            for (int i = 0; i < TreasureRooms; i++) list.Add(NodeType.Treasure);
            for (int i = 0; i < EliteRooms; i++) list.Add(NodeType.Elite);
            return list;
        }

        /// <summary>그 칸에 있는 방 번호 (없으면 -1).</summary>
        public int RoomAtCell(int cx, int cy)
        {
            for (int i = 0; i < Rooms.Count; i++) if (Rooms[i].Contains(cx, cy)) return i;
            return -1;
        }

        /// <summary>모든 방을 감싸는 칸 범위.</summary>
        public void Bounds(out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = minY = int.MaxValue;
            maxX = maxY = int.MinValue;
            foreach (var r in Rooms)
            {
                if (r.X < minX) minX = r.X;
                if (r.Y < minY) minY = r.Y;
                if (r.X + r.W - 1 > maxX) maxX = r.X + r.W - 1;
                if (r.Y + r.H - 1 > maxY) maxY = r.Y + r.H - 1;
            }
        }

        /// <summary>
        /// 맵과 맵 사이의 대기방 (12/9 NK: "층을 깨고 넘어갈 때 대기방으로, 대기방에서 다음 층으로. 대기방엔 상점이 항상 있다").
        /// 상점 방 하나뿐인 배치다. 보스 방이 없어서 BossIndex는 -1이다. floor는 방금 깬 맵 번호다 (테마도 그 맵을 따른다).
        /// TEMP: 대기방 전용 방 그림·구성이 없어서 상점 방 프리팹을 그대로 쓴다.
        /// shop이 false면 판을 시작할 때 1맵 전에 들르는 시작 대기방이다 (12/10 NK: "맨 처음 던전 시작할 때도 대기방으로, 상점은 없다").
        /// 그때 방 종류는 시작(NodeType.Start)이고, floor는 곧 들어갈 맵 번호다.
        /// </summary>
        public static FloorLayout RestStop(int floor, int seed, bool shop = true)
        {
            var room = new LayoutRoom { Index = 0, Type = shop ? NodeType.Shop : NodeType.Start, Variant = unchecked(seed ^ (floor * 7919)) & 0x7FFFFFFF };
            return new FloorLayout(floor, seed, new List<LayoutRoom> { room }, -1);
        }

        /// <summary>대기방 배치인지 (보스 방이 없다).</summary>
        public bool IsRestStop => BossIndex < 0;

        public static FloorLayout Generate(int floor, int seed)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var rng = new Random(unchecked(seed ^ (floor * 7919) ^ (attempt * 104729)));
                var b = new Builder(rng);
                if (b.Build(floor)) return b.Finish(floor, seed);
            }
            var fallback = new Builder(new Random(unchecked(seed ^ (floor * 7919))));
            fallback.BuildLine(floor);
            return fallback.Finish(floor, seed);
        }

        // ---- 만들기 ----

        sealed class Builder
        {
            readonly Random rng;
            readonly List<LayoutRoom> rooms = new List<LayoutRoom>();
            readonly Dictionary<long, int> cells = new Dictionary<long, int>();
            int boss = -1;

            public Builder(Random rng) => this.rng = rng;

            static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

            public FloorLayout Finish(int floor, int seed)
            {
                // 깊이: 시작 방에서 문을 지나는 수
                foreach (var r in rooms) r.Depth = -1;
                var queue = new Queue<int>();
                rooms[0].Depth = 0;
                queue.Enqueue(0);
                while (queue.Count > 0)
                {
                    var r = rooms[queue.Dequeue()];
                    foreach (var d in r.Doors)
                    {
                        var t = rooms[d.Target];
                        if (t.Depth >= 0) continue;
                        t.Depth = r.Depth + 1;
                        queue.Enqueue(t.Index);
                    }
                }
                return new FloorLayout(floor, seed, rooms, boss);
            }

            /// <summary>
            /// 블랙홀 (3장: 방 5개짜리 짧은 마지막 맵. 전투 3, 휴식·상점 1, 최종 보스).
            /// 시작 방(전투) → 전투 → 전투 → 보스로 이어지고, 휴식·상점 방은 마지막 전투 방 옆에 붙어서 보스 직전에 들른다.
            /// TEMP: 이어지는 모양은 기획서에 없다. 휴식 방이 따로 없어서 상점 방(회복을 판다)을 쓴다.
            /// </summary>
            bool BuildBlackHole()
            {
                Place(NodeType.Combat, 0, 0, 1, 1);
                int prev = 0;
                for (int i = 1; i < BlackHoleCombatRooms; i++)
                {
                    int idx = AttachCombat(prev, true);
                    if (idx < 0) return false;
                    prev = idx;
                }
                boss = Attach(NodeType.Boss, 1, 1, prev, true);
                if (boss < 0) return false;
                return Attach(NodeType.Shop, 1, 1, prev, false) >= 0;
            }

            public bool Build(int floor)
            {
                if (IsBlackHole(floor)) return BuildBlackHole();

                // 첫 방은 전투로 고정이고 그 방이 시작 방이다 (12/3). 한 화면 크기로 둔다.
                Place(NodeType.Combat, 0, 0, 1, 1);
                var combats = new List<int> { 0 };
                int combatCount = CombatCount(floor);

                // 큰길: 시작 방 → 전투 2~3개 → 보스
                int mainLength = 2 + rng.Next(2);
                int prev = 0;
                for (int i = 0; i < mainLength; i++)
                {
                    int idx = AttachCombat(prev, true);
                    if (idx < 0) return false;
                    combats.Add(idx);
                    prev = idx;
                }
                boss = Attach(NodeType.Boss, 1, 1, prev, true);
                if (boss < 0) return false;

                // 가지: 남은 전투 방
                for (int i = combats.Count; i < combatCount; i++)
                {
                    int idx = -1;
                    for (int tries = 0; tries < 12 && idx < 0; tries++)
                    {
                        int parent = combats[rng.Next(combats.Count)];
                        if (rooms[parent].Doors.Count >= 4) continue;
                        idx = AttachCombat(parent, false);
                    }
                    if (idx < 0) return false;
                    combats.Add(idx);
                }

                // 특수 방: 전투 방 뒤에 막다른 방으로 붙는다. 1맵의 진화의 방은 시작 방 다음 전투 방 옆 (질답지 3-5 "시작 방 가까이").
                foreach (var type in SpecialRooms(floor))
                {
                    int idx = -1;
                    if (type == NodeType.Evolution && floor == 1) idx = Attach(type, 1, 1, combats[1], false);
                    for (int tries = 0; tries < 20 && idx < 0; tries++)
                    {
                        int parent = combats[rng.Next(combats.Count)];
                        // 특수 방이 한 방에 몰리지 않게 문이 적은 방을 먼저 쓴다
                        if (tries < 10 && rooms[parent].Doors.Count >= 3) continue;
                        idx = Attach(type, 1, 1, parent, false);
                    }
                    if (idx < 0) return false;
                }

                // 히든 맵 (3·4맵): 시작 방이 아닌 전투 방 뒤에 막다른 방으로 붙는다. 들어가는 문은 숨겨진 벽이다
                if (HasHiddenMap(floor))
                {
                    int hidden = -1;
                    for (int tries = 0; tries < 20 && hidden < 0; tries++)
                        hidden = Attach(NodeType.Hidden, 1, 1, combats[1 + rng.Next(combats.Count - 1)], false);
                    if (hidden < 0) return false;
                }

                AddLoops(2, 25);
                return true;
            }

            /// <summary>배치를 못 만들었을 때 쓰는 일자 배치 (위로 한 줄, 특수 방은 옆에).</summary>
            public void BuildLine(int floor)
            {
                rooms.Clear();
                cells.Clear();
                if (IsBlackHole(floor))
                {
                    int last = Place(NodeType.Combat, 0, 0, 1, 1);
                    for (int i = 1; i < BlackHoleCombatRooms; i++)
                    {
                        int next = Place(NodeType.Combat, 0, i, 1, 1);
                        Connect(last, 0, 0, next, 2, 0);
                        last = next;
                    }
                    boss = Place(NodeType.Boss, 0, BlackHoleCombatRooms, 1, 1);
                    Connect(last, 0, 0, boss, 2, 0);
                    int shop = Place(NodeType.Shop, 1, rooms[last].Y, 1, 1);
                    Connect(last, 1, 0, shop, 3, 0);
                    return;
                }
                Place(NodeType.Combat, 0, 0, 1, 1);
                int prev = 0;
                var combats = new List<int> { 0 };
                int combatCount = CombatCount(floor);
                for (int i = 1; i < combatCount; i++)
                {
                    int idx = Place(NodeType.Combat, 0, i, 1, 1);
                    Connect(prev, 0, 0, idx, 2, 0);
                    combats.Add(idx);
                    prev = idx;
                }
                boss = Place(NodeType.Boss, 0, combatCount, 1, 1);
                Connect(prev, 0, 0, boss, 2, 0);
                // 특수 방은 전투 방의 양옆에 하나씩 (전투 방 하나에 둘까지)
                var specials = SpecialRooms(floor);
                for (int i = 0; i < specials.Count; i++)
                {
                    var parent = rooms[combats[i / 2]];
                    bool east = i % 2 == 0;
                    int idx = Place(specials[i], east ? 1 : -1, parent.Y, 1, 1);
                    Connect(parent.Index, east ? 1 : 3, 0, idx, east ? 3 : 1, 0);
                }
                // 히든 맵 (3·4맵): 마지막 전투 방의 왼쪽
                if (HasHiddenMap(floor))
                {
                    var lastCombat = rooms[combats[combats.Count - 1]];
                    int hidden = Place(NodeType.Hidden, -1, lastCombat.Y, 1, 1);
                    Connect(lastCombat.Index, 3, 0, hidden, 1, 0);
                }
            }

            int AttachCombat(int parent, bool far)
            {
                // 방 크기 6:3:1 (분량표 16-1)
                int roll = rng.Next(10);
                int w = roll < 6 ? 1 : 2;
                int h = roll < 9 ? 1 : 2;
                int idx = Attach(NodeType.Combat, w, h, parent, far);
                if (idx < 0 && (w > 1 || h > 1)) idx = Attach(NodeType.Combat, 1, 1, parent, far);
                return idx;
            }

            struct Candidate
            {
                public int side, offset, x, y, otherOffset;
            }

            /// <summary>parent 방의 빈 문 자리 중 하나에 새 방을 붙인다. 붙일 자리가 없으면 -1.</summary>
            int Attach(NodeType type, int w, int h, int parentIndex, bool far)
            {
                var p = rooms[parentIndex];
                var list = new List<Candidate>();
                for (int side = 0; side < 4; side++)
                {
                    int len = side % 2 == 0 ? p.W : p.H;
                    for (int off = 0; off < len; off++)
                    {
                        if (p.HasDoor(side, off)) continue;
                        NeighborCell(p, side, off, out int nx, out int ny);
                        int opp = (side + 2) % 4;
                        int otherLen = opp % 2 == 0 ? w : h;
                        for (int j = 0; j < otherLen; j++)
                        {
                            int x, y;
                            switch (opp)
                            {
                                case 0: x = nx - j; y = ny - h + 1; break; // 새 방의 위쪽 벽이 닿는다
                                case 2: x = nx - j; y = ny; break;         // 아래쪽 벽
                                case 1: x = nx - w + 1; y = ny - j; break; // 오른쪽 벽
                                default: x = nx; y = ny - j; break;        // 왼쪽 벽
                            }
                            if (!IsFree(x, y, w, h)) continue;
                            list.Add(new Candidate { side = side, offset = off, x = x, y = y, otherOffset = j });
                        }
                    }
                }
                if (list.Count == 0) return -1;

                var pick = list[rng.Next(list.Count)];
                if (far)
                {
                    // 큰길은 시작 방에서 멀어지는 쪽으로: 후보 셋 중 가장 먼 것
                    for (int k = 0; k < 2; k++)
                    {
                        var other = list[rng.Next(list.Count)];
                        if (Distance(other, w, h) > Distance(pick, w, h)) pick = other;
                    }
                }
                int idx = Place(type, pick.x, pick.y, w, h);
                Connect(parentIndex, pick.side, pick.offset, idx, (pick.side + 2) % 4, pick.otherOffset);
                return idx;
            }

            static int Distance(Candidate c, int w, int h)
            {
                int cx = c.x * 2 + w - 1, cy = c.y * 2 + h - 1; // 가운데의 두 배
                return Math.Abs(cx) + Math.Abs(cy);
            }

            /// <summary>문이 없는데 벽이 맞닿은 전투 방(시작 방 포함)끼리 문을 더 낸다.</summary>
            void AddLoops(int max, int chancePercent)
            {
                int made = 0;
                for (int a = 0; a < rooms.Count && made < max; a++)
                {
                    var ra = rooms[a];
                    if (!CanLoop(ra)) continue;
                    for (int side = 0; side < 2 && made < max; side++) // 위·오른쪽만 보면 모든 쌍을 한 번씩 본다
                    {
                        int len = side % 2 == 0 ? ra.W : ra.H;
                        for (int off = 0; off < len && made < max; off++)
                        {
                            if (ra.HasDoor(side, off)) continue;
                            NeighborCell(ra, side, off, out int nx, out int ny);
                            if (!cells.TryGetValue(Key(nx, ny), out int b)) continue;
                            var rb = rooms[b];
                            if (b == a || !CanLoop(rb) || ra.IsConnectedTo(b)) continue;
                            int opp = (side + 2) % 4;
                            int j = opp % 2 == 0 ? nx - rb.X : ny - rb.Y;
                            if (rb.HasDoor(opp, j)) continue;
                            if (rng.Next(100) >= chancePercent) continue;
                            Connect(a, side, off, b, opp, j);
                            made++;
                        }
                    }
                }
            }

            static bool CanLoop(LayoutRoom r) => (r.Type == NodeType.Combat || r.Type == NodeType.Start) && r.Doors.Count < 4;

            static void NeighborCell(LayoutRoom r, int side, int offset, out int x, out int y)
            {
                switch (side)
                {
                    case 0: x = r.X + offset; y = r.Y + r.H; break;
                    case 2: x = r.X + offset; y = r.Y - 1; break;
                    case 1: x = r.X + r.W; y = r.Y + offset; break;
                    default: x = r.X - 1; y = r.Y + offset; break;
                }
            }

            bool IsFree(int x, int y, int w, int h)
            {
                for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                    if (cells.ContainsKey(Key(x + i, y + j))) return false;
                return true;
            }

            int Place(NodeType type, int x, int y, int w, int h)
            {
                var r = new LayoutRoom { Index = rooms.Count, Type = type, X = x, Y = y, W = w, H = h, Variant = rng.Next(1, int.MaxValue) };
                rooms.Add(r);
                for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                    cells[Key(x + i, y + j)] = r.Index;
                return r.Index;
            }

            void Connect(int a, int sideA, int offsetA, int b, int sideB, int offsetB)
            {
                var ra = rooms[a];
                var rb = rooms[b];
                ra.Doors.Add(new LayoutDoor { Side = sideA, Offset = offsetA, Target = b, TargetDoor = rb.Doors.Count });
                rb.Doors.Add(new LayoutDoor { Side = sideB, Offset = offsetB, Target = a, TargetDoor = ra.Doors.Count - 1 });
            }
        }
    }
}
