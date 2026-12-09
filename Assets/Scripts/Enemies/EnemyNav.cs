using System.Collections.Generic;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 몹 길찾기 (NK 12/9: 벽·장애물이 사이에 있으면 몹이 플레이어 쪽으로 오지 못했다).
    /// - 방마다 바닥을 작은 칸(CellSize)으로 나누고, 칸마다 "가장 가까운 벽까지 거리"를 적어 둔다 (방 벽, 방 안 장애물, 닫힌 문 등
    ///   움직이지 않는 단단한 충돌체. 플레이어·적처럼 Rigidbody2D가 붙은 것은 벽으로 보지 않는다).
    /// - 몹은 자기 몸 반지름보다 벽에서 먼 칸만 지나간다. 플레이어까지 곧게 가도 벽에 안 걸리면 예전처럼 곧장 간다.
    ///   막혀 있을 때만 A*로 돌아가는 길을 찾아 따라간다.
    /// - 방장·혼자일 때만 쓴다 (몹 움직임은 방장이 정한다). 보스(BossBase)는 쓰지 않는다.
    /// 칸 지도는 방 배치가 바뀌면(Room.LayoutVersion) 다시 만들고, 문이 열리고 닫히는 것도 반영되게 몇 초마다 다시 만든다.
    /// </summary>
    public static class EnemyNav
    {
        /// <summary>칸 한 변 (유닛). 0.25 = 8픽셀.</summary>
        public const float CellSize = 0.25f;
        /// <summary>벽까지 거리는 이 값까지만 잰다 (가장 큰 몹 몸 반지름보다 커야 한다).</summary>
        const float MaxClearance = 1.2f;
        /// <summary>칸 지도를 다시 만드는 간격 (초). 문 열림·닫힘, 장애물 충돌 모양 바뀜을 따라간다.</summary>
        const float RebuildInterval = 2f;
        /// <summary>A*가 한 번에 살펴보는 칸 수 상한 (넘으면 지금까지 찾은 가장 가까운 곳까지 간다).</summary>
        const int MaxExpand = 8000;
        /// <summary>길을 찾을 때 몸 반지름에 더하는 여유 (유닛). 칸 가운데 사이를 지날 때 모서리를 긁지 않게.</summary>
        public const float Skin = 0.06f;
        /// <summary>벽 속이 아니라고 보는 최소 거리 (유닛).</summary>
        const float MinGap = 0.05f;

        /// <summary>한 방의 칸 지도.</summary>
        public sealed class NavGrid
        {
            public Room Room;
            public int Version;
            public float BuiltAt;
            public Vector2 Origin; // 왼쪽 아래 모서리 (월드)
            public int W, H;
            public float[] Clear;  // 칸 가운데에서 가장 가까운 벽까지 거리 (유닛, MaxClearance까지)

            public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
            public Vector2Int CellOf(Vector2 p) => new Vector2Int(Mathf.FloorToInt((p.x - Origin.x) / CellSize), Mathf.FloorToInt((p.y - Origin.y) / CellSize));
            public Vector2 CenterOf(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);
            public float ClearAt(int x, int y) => InBounds(x, y) ? Clear[y * W + x] : 0f;
            public bool Walkable(int x, int y, float radius) => ClearAt(x, y) >= radius;

            /// <summary>
            /// 점 p에서 벽까지 거리의 안전한 아래값: 칸 가운데 값에서 p가 칸 가운데에서 떨어진 만큼 뺀다.
            /// (칸 가운데 값만 보면 칸 안의 다른 점은 최대 칸 대각선 절반만큼 벽에 더 가까울 수 있어서 모서리를 긁었다.)
            /// </summary>
            public float ClearAtPoint(Vector2 p)
            {
                var c = CellOf(p);
                if (!InBounds(c.x, c.y)) return 0f;
                return Mathf.Max(0f, Clear[c.y * W + c.x] - (p - CenterOf(c.x, c.y)).magnitude);
            }
        }

        static readonly Dictionary<Room, NavGrid> grids = new Dictionary<Room, NavGrid>();
        static readonly List<Collider2D> colliderBuffer = new List<Collider2D>(64);
        static Room[] sceneRooms = new Room[0];
        static float sceneRoomsAt = -10f;

        /// <summary>몸 반지름을 칸 지도가 다룰 수 있는 크기로 맞춘다.</summary>
        public static float AgentRadius(float bodyRadius) => Mathf.Clamp(bodyRadius, 0.05f, MaxClearance - 0.05f);

        /// <summary>점 p가 들어 있는 방의 칸 지도 (방이 없으면 null: 그때는 곧장 간다).</summary>
        public static NavGrid GridAt(Vector2 p)
        {
            var room = RoomAt(p);
            if (room == null) return null;
            if (!grids.TryGetValue(room, out var grid) || grid == null)
            {
                grid = new NavGrid { Room = room };
                grids[room] = grid;
                Build(grid);
            }
            else if (grid.Version != room.LayoutVersion || Time.time - grid.BuiltAt > RebuildInterval)
            {
                Build(grid);
            }
            return grid;
        }

        static Room RoomAt(Vector2 p)
        {
            foreach (var r in Room.FloorRooms)
                if (r != null && r.WorldRect.Contains(p)) return r;
            // 층 배치가 아닌 방 (시험 씬에 놓은 방 프리팹 등)
            if (Time.time - sceneRoomsAt > 2f)
            {
                sceneRoomsAt = Time.time;
                sceneRooms = Object.FindObjectsByType<Room>();
                CleanUp();
            }
            foreach (var r in sceneRooms)
                if (r != null && r.isActiveAndEnabled && r.WorldRect.Contains(p)) return r;
            return null;
        }

        /// <summary>사라진 방의 칸 지도를 버린다.</summary>
        static void CleanUp()
        {
            List<Room> dead = null;
            foreach (var kv in grids)
                if (kv.Key == null) (dead ??= new List<Room>()).Add(kv.Key);
            if (dead != null) foreach (var r in dead) grids.Remove(r);
        }

        static void Build(NavGrid g)
        {
            Rect rect = g.Room.WorldRect;
            int w = Mathf.Max(1, Mathf.CeilToInt(rect.width / CellSize));
            int h = Mathf.Max(1, Mathf.CeilToInt(rect.height / CellSize));
            if (g.Clear == null || g.Clear.Length != w * h) g.Clear = new float[w * h];
            g.W = w; g.H = h;
            g.Origin = rect.min;
            g.Version = g.Room.LayoutVersion;
            g.BuiltAt = Time.time;
            for (int i = 0; i < g.Clear.Length; i++) g.Clear[i] = MaxClearance;

            var filter = ContactFilter2D.noFilter;
            filter.useTriggers = false;
            colliderBuffer.Clear();
            Physics2D.OverlapBox(rect.center, rect.size + Vector2.one * MaxClearance * 2f, 0f, filter, colliderBuffer);
            foreach (var col in colliderBuffer)
            {
                if (!IsWall(col)) continue;
                Bounds b = col.bounds;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((b.min.x - MaxClearance - g.Origin.x) / CellSize));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((b.min.y - MaxClearance - g.Origin.y) / CellSize));
                int x1 = Mathf.Min(w - 1, Mathf.FloorToInt((b.max.x + MaxClearance - g.Origin.x) / CellSize));
                int y1 = Mathf.Min(h - 1, Mathf.FloorToInt((b.max.y + MaxClearance - g.Origin.y) / CellSize));
                // 90도 단위로만 돌아간 네모는 bounds가 곧 모양이라 바로 계산한다 (방 벽, 장애물, 문). 나머지는 ClosestPoint로 잰다.
                bool axisBox = col is BoxCollider2D && Mathf.Abs(Mathf.DeltaAngle(0f, Mathf.Round(col.transform.eulerAngles.z / 90f) * 90f - col.transform.eulerAngles.z)) < 0.01f;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * w + x;
                    if (g.Clear[i] <= 0f) continue;
                    Vector2 c = g.CenterOf(x, y);
                    float d;
                    if (axisBox)
                    {
                        float dx = Mathf.Max(Mathf.Max(b.min.x - c.x, c.x - b.max.x), 0f);
                        float dy = Mathf.Max(Mathf.Max(b.min.y - c.y, c.y - b.max.y), 0f);
                        d = Mathf.Sqrt(dx * dx + dy * dy);
                    }
                    else
                    {
                        Vector2 cp = col.ClosestPoint(c);
                        d = (cp - c).magnitude;
                        if (d < 0.0001f || col.OverlapPoint(c)) d = 0f;
                    }
                    if (d < g.Clear[i]) g.Clear[i] = d;
                }
            }
        }

        /// <summary>
        /// 벽으로 볼 충돌체인지: 켜져 있고 트리거가 아니며, 움직이는 몸(Rigidbody2D: 플레이어, 적, 소환물)에 붙지 않은 것.
        /// 방 벽·장애물·닫힌 문·숨겨진 벽은 Rigidbody2D 없이 놓여 있다.
        /// </summary>
        static bool IsWall(Collider2D col)
        {
            if (col == null || !col.enabled || col.isTrigger) return false;
            var rb = col.attachedRigidbody;
            return rb == null || rb.bodyType == RigidbodyType2D.Static;
        }

        /// <summary>from에서 to까지 반지름 radius의 몸이 벽에 걸리지 않고 곧게 갈 수 있는지 (칸 지도 기준).</summary>
        public static bool LineClear(NavGrid g, Vector2 from, Vector2 to, float radius)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / (CellSize * 0.5f)));
            // 양 끝 가까이(몸 반지름 안)는 그 끝점만큼은 벽에 붙어 있어도 된다: 몹이 밀려 벽에 붙었거나, 플레이어가 벽에 붙어 서 있을 때.
            // 끝점보다 벽에 더 가까워지는 선은 안 된다 (예전에는 끝 근처를 다 봐줘서 플레이어 옆 모서리를 긁으며 비볐다).
            float needFrom = Mathf.Min(radius, Mathf.Max(MinGap, g.ClearAtPoint(from) - 0.01f));
            float needTo = Mathf.Min(radius, Mathf.Max(MinGap, g.ClearAtPoint(to) - 0.01f));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 p = from + d * t;
                float need = radius;
                if (len * t < radius) need = Mathf.Min(need, needFrom);
                if (len * (1f - t) < radius) need = Mathf.Min(need, needTo);
                if (g.ClearAtPoint(p) < need) return false;
            }
            return true;
        }

        // ---- A* ----

        static float[] gScore = new float[0];
        static int[] parent = new int[0];
        static int[] stamp = new int[0];
        static bool[] closed = new bool[0];
        static int stampNow;
        static readonly List<(float f, int i)> heap = new List<(float f, int i)>(256);
        static readonly List<Vector2> rawPath = new List<Vector2>(128);

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const float Diag = 1.41421356f;

        /// <summary>
        /// from에서 goal까지 돌아가는 길을 찾아 path에 웨이포인트(월드)로 넣는다. goal에 못 가면 goal에 가장 가까이 갈 수 있는 곳까지.
        /// 길이 없으면 false.
        /// </summary>
        public static bool FindPath(NavGrid g, Vector2 from, Vector2 goal, float radius, List<Vector2> path)
        {
            path.Clear();
            int n = g.W * g.H;
            if (gScore.Length < n)
            {
                gScore = new float[n];
                parent = new int[n];
                stamp = new int[n];
                closed = new bool[n];
            }
            stampNow++;
            if (stampNow == int.MaxValue) { stampNow = 1; System.Array.Clear(stamp, 0, stamp.Length); }

            var s = g.CellOf(from);
            s.x = Mathf.Clamp(s.x, 0, g.W - 1);
            s.y = Mathf.Clamp(s.y, 0, g.H - 1);
            Vector2 goalCellF = (goal - g.Origin) / CellSize - Vector2.one * 0.5f;
            int start = s.y * g.W + s.x;
            Touch(start);
            gScore[start] = 0f;
            parent[start] = -1;
            heap.Clear();
            Push(H(s.x, s.y, goalCellF), start);

            int best = start;
            float bestH = H(s.x, s.y, goalCellF);
            int expanded = 0;
            while (heap.Count > 0 && expanded < MaxExpand)
            {
                int cur = Pop();
                if (closed[cur]) continue;
                closed[cur] = true;
                expanded++;
                int cx = cur % g.W, cy = cur / g.W;
                float curClear = g.ClearAt(cx, cy);
                float h = H(cx, cy, goalCellF);
                if (h < bestH) { bestH = h; best = cur; }
                if (h < 0.75f) break; // 목표 칸에 닿았다
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], ny = cy + DY[k];
                    // 몸이 벽에 붙은 칸(밀려서 들어간 곳)에서는 벽에서 멀어지는 쪽으로는 갈 수 있다.
                    float need = curClear < radius ? Mathf.Min(radius, curClear + 0.01f) : radius;
                    if (!g.Walkable(nx, ny, need)) continue;
                    // 대각선은 양옆 두 칸이 모두 비어 있을 때만 (모서리를 깎지 않는다)
                    if (k >= 4 && (!g.Walkable(cx + DX[k], cy, need) || !g.Walkable(cx, cy + DY[k], need))) continue;
                    int ni = ny * g.W + nx;
                    Touch(ni);
                    if (closed[ni]) continue;
                    float ng = gScore[cur] + (k >= 4 ? Diag : 1f);
                    if (ng >= gScore[ni]) continue;
                    gScore[ni] = ng;
                    parent[ni] = cur;
                    Push(ng + H(nx, ny, goalCellF), ni);
                }
            }
            if (best == start) return false;

            rawPath.Clear();
            for (int i = best; i != -1 && i != start; i = parent[i])
                rawPath.Add(g.CenterOf(i % g.W, i / g.W));
            rawPath.Reverse();
            // 목표 칸까지 닿았으면 마지막 점은 목표 그 자리로
            if (bestH < 0.75f && rawPath.Count > 0) rawPath[rawPath.Count - 1] = goal;

            // 줄 당기기: 곧게 갈 수 있는 점은 건너뛰어 꺾이는 곳만 남긴다.
            Vector2 anchor = from;
            int idx = 0;
            while (idx < rawPath.Count)
            {
                int far = idx;
                for (int j = rawPath.Count - 1; j > idx; j--)
                    if (LineClear(g, anchor, rawPath[j], radius)) { far = j; break; }
                path.Add(rawPath[far]);
                anchor = rawPath[far];
                idx = far + 1;
            }
            return path.Count > 0;
        }

        static void Touch(int i)
        {
            if (stamp[i] == stampNow) return;
            stamp[i] = stampNow;
            gScore[i] = float.MaxValue;
            parent[i] = -1;
            closed[i] = false;
        }

        /// <summary>목표까지 남은 거리 추정 (칸 단위, 8방향 거리).</summary>
        static float H(int x, int y, Vector2 goal)
        {
            float dx = Mathf.Abs(goal.x - x), dy = Mathf.Abs(goal.y - y);
            return Mathf.Max(dx, dy) + (Diag - 1f) * Mathf.Min(dx, dy);
        }

        static void Push(float f, int i)
        {
            heap.Add((f, i));
            int c = heap.Count - 1;
            while (c > 0)
            {
                int p = (c - 1) / 2;
                if (heap[p].f <= heap[c].f) break;
                (heap[p], heap[c]) = (heap[c], heap[p]);
                c = p;
            }
        }

        static int Pop()
        {
            int top = heap[0].i;
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int c = 0;
            while (true)
            {
                int l = c * 2 + 1, r = l + 1, m = c;
                if (l < heap.Count && heap[l].f < heap[m].f) m = l;
                if (r < heap.Count && heap[r].f < heap[m].f) m = r;
                if (m == c) break;
                (heap[m], heap[c]) = (heap[c], heap[m]);
                c = m;
            }
            return top;
        }

        // ---- 몹 하나의 길 따라가기 ----

        /// <summary>몹 하나가 들고 다니는 길 (방장·혼자일 때만 쓴다).</summary>
        public sealed class Agent
        {
            readonly List<Vector2> path = new List<Vector2>(16);
            int next;
            Vector2 pathGoal;
            float repathAt;
            NavGrid pathGrid;

            /// <summary>지금 따라가는 길 (디버그 표시용). 곧장 갈 때는 비어 있다.</summary>
            public IReadOnlyList<Vector2> Path => path;

            /// <summary>
            /// pos에 있는 반지름 radius의 몸이 goal 쪽으로 가려면 어느 방향으로 움직여야 하는지 (길이 1, 또는 0).
            /// 곧게 갈 수 있으면 곧장 goal 쪽, 벽이 막고 있으면 돌아가는 길의 다음 꺾이는 곳 쪽.
            /// </summary>
            public Vector2 DirectionTo(Vector2 pos, Vector2 goal, float radius)
            {
                Vector2 direct = goal - pos;
                if (direct.sqrMagnitude < 0.0001f) return Vector2.zero;
                var g = GridAt(pos);
                if (g == null || LineClear(g, pos, goal, radius))
                {
                    path.Clear();
                    return direct.normalized;
                }

                if (g != pathGrid || path.Count == 0 || next >= path.Count || Time.time >= repathAt || (goal - pathGoal).sqrMagnitude > 0.75f * 0.75f)
                {
                    pathGrid = g;
                    pathGoal = goal;
                    next = 0;
                    // 여러 몹이 같은 프레임에 몰려 길을 찾지 않게 조금씩 어긋나게 한다
                    repathAt = Time.time + Random.Range(0.3f, 0.5f);
                    if (!FindPath(g, pos, goal, radius, path)) return direct.normalized;
                }

                // 닿은 점은 넘기고, 곧게 보이는 더 먼 점이 있으면 그쪽으로 (밀려서 길을 벗어나도 다시 붙는다)
                while (next < path.Count - 1 && (path[next] - pos).sqrMagnitude < 0.2f * 0.2f) next++;
                for (int j = Mathf.Min(path.Count - 1, next + 4); j > next; j--)
                    if (LineClear(g, pos, path[j], radius)) { next = j; break; }
                Vector2 to = path[next] - pos;
                if (to.sqrMagnitude < 0.0001f) return direct.normalized;
                return to.normalized;
            }
        }
    }
}
