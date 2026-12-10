using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방(Room)을 던전 테마 그림으로 칠한다: 벽과 장애물은 벽 타일, 나머지는 바닥 타일, 바닥에 소품을 흩뿌린다.
    /// 노드 지도(RunDirector)가 방이 생길 때 모든 PC에서 붙이고, ThemeOf로 테마 번호를 알려 준다.
    /// 테마 번호가 바뀌면(네트워크 값이 늦게 오면) 다시 칠한다. 칠하는 동안 회색 상자(RoomVisual_TEMP)는 꺼 둔다.
    /// 소품 자리는 방 번호(NetworkObjectId)로 정해서 모든 PC에서 같다. 소품에는 충돌이 없다.
    /// 칠하는 규칙은 SH의 MapThemeSkin_TEMP(벽 모양)를 따랐다: 벽 칸 바로 아래 줄은 벽 앞면이 된다.
    /// </summary>
    public class DungeonSkin : MonoBehaviour
    {
        const int T = Room.PixelsPerUnit;

        /// <summary>방마다 칠할 테마 번호를 돌려준다 (모르면 -1). 노드 지도가 정한다.</summary>
        public static Func<Room, int> ThemeOf;

        Room room;
        int painted = -2;
        int paintedVersion = -1;
        GameObject layer;

        public static DungeonSkin Attach(Room room)
        {
            if (room == null) return null;
            var skin = room.GetComponent<DungeonSkin>();
            return skin != null ? skin : room.gameObject.AddComponent<DungeonSkin>();
        }

        void Awake() => room = GetComponent<Room>();

        internal Room Room => room;

        void OnDestroy()
        {
            if (layer != null) Destroy(layer);
        }

        void LateUpdate()
        {
            int theme = ThemeOf != null ? ThemeOf(room) : -1;
            // 층 배치에서 방 크기·문이 바뀌면(LayoutVersion) 다시 칠한다
            if (theme == painted && room.LayoutVersion == paintedVersion) return;
            painted = theme;
            paintedVersion = room.LayoutVersion;
            Paint(DungeonThemeSet.Get(theme));
        }

        void Paint(DungeonTheme theme)
        {
            if (layer != null) Destroy(layer);
            layer = null;
            var visual = GetComponent<RoomVisual_TEMP>();
            if (theme == null || theme.tiles == null || theme.tiles.Length == 0)
            {
                if (visual != null) visual.enabled = true;
                return;
            }
            if (visual != null) visual.enabled = false;

            int w = Mathf.RoundToInt(room.SizeUnits.x * T);
            int h = Mathf.RoundToInt(room.SizeUnits.y * T);
            int wall = Mathf.RoundToInt(room.WallUnits * T);
            var obstacles = room.ObstaclesPx;
            // 벽 타일은 32픽셀 칸 꼭짓점에 맞춰 칠한다. 칸에 안 맞거나 높이가 두 칸보다 낮은 장애물은 화면에 안 그려지고 충돌만 남는다.
            foreach (var o in obstacles)
            {
                int ox = w / 2 + o.x, oy = h / 2 + o.y;
                if (ox % T != 0 || oy % T != 0 || o.width % T != 0 || o.height % T != 0 || o.height < 2 * T)
                    Debug.LogWarning($"[DungeonSkin] {room.name}: 장애물 ({o.x}, {o.y}, {o.width}x{o.height})이 타일 칸에 안 맞아 그림이 어긋난다. 방 왼쪽 아래 기준 32픽셀 칸에 맞추고 높이는 64 이상으로.", room);
            }

            // 큰 장식물로 그릴 장애물 (벽 타일로는 칠하지 않는다, 충돌은 그대로)
            var asLandmark = new HashSet<int>();
            bool InWallImpl(int x, int y, bool skipLandmarks)
            {
                if (!(x >= wall && x < w - wall && y >= wall && y < h - wall)) return !room.InDoorGapPx(x, y); // 문 자리는 바닥
                for (int n = 0; n < obstacles.Count; n++)
                {
                    if (skipLandmarks && asLandmark.Contains(n)) continue;
                    var o = obstacles[n];
                    int ox = w / 2 + o.x, oy = h / 2 + o.y;
                    if (x >= ox && x < ox + o.width && y >= oy && y < oy + o.height) return true;
                }
                return false;
            }
            bool InWall(int x, int y) => InWallImpl(x, y, true);       // 벽 타일로 칠하는 곳
            bool InWallAll(int x, int y) => InWallImpl(x, y, false);   // 막힌 곳 전부 (소품 자리 고르기용)
            // 벽 윗면: 벽이고 한 칸 아래도 벽인 곳. 벽 맨 아래 줄은 앞면(t)이 된다.
            bool Up(int x, int y) => InWall(x, y) && InWall(x, y - T);
            char Vertex(int x, int y) => Up(x, y) ? 'u' : Up(x, y + T) ? 't' : 'l';

            layer = new GameObject("_던전 그림 (" + theme.displayName + ")");
            layer.transform.SetParent(transform, false);
            // 꼭짓점이 방 왼쪽 아래 기준 (-16 + 32i, -16 + 32j)에 오도록 반 칸 밀어 둔다 (타일 경계 = 벽 충돌 경계).
            Vector2 bottomLeft = -room.SizeUnits / 2f;
            var grid = layer.AddComponent<Grid>();
            grid.cellSize = Vector3.one;
            var tmGo = new GameObject("Ground");
            tmGo.transform.SetParent(layer.transform, false);
            tmGo.transform.localPosition = new Vector3(bottomLeft.x - 0.5f, bottomLeft.y - 0.5f, 0f);
            var map = tmGo.AddComponent<Tilemap>();
            map.color = theme.groundTint;
            var renderer = tmGo.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = -32000;
            // 분위기 조명: 바닥·벽 타일은 조명 재질로 그린다 (조명을 안 쓰는 테마면 null이라 기본 재질 그대로)
            var moodTiles = MoodLighting.MaterialFor(theme, true);
            if (moodTiles != null) renderer.sharedMaterial = moodTiles;

            // 층 배치 방은 이웃 방과 붙어 있어서, 벽 두께의 절반(반 칸)까지만 넘치게 칠한다 (이웃의 바닥을 덮지 않게).
            // 방 높이 360픽셀은 11.25칸이라 위쪽은 8픽셀만 넘친다.
            int nx = room.IsFloorRoom ? w / T + 1 : (w + T) / T + 1;
            int ny = room.IsFloorRoom ? Mathf.CeilToInt((h + T / 2f) / T) : (h + T) / T + 1;
            var ctx = new char[16];
            var corners = new char[4];
            var floorCell = new bool[nx, ny];
            var cellKey = new string[nx, ny];
            ulong roomId = room.IsSpawned ? room.NetworkObjectId : 0;
            int seed = (int)(roomId * 7919 % int.MaxValue) ^ StableHash(theme.displayName);
            if (theme.landmarks != null && theme.landmarks.Length > 0 && theme.landmarkObstacleChance > 0f)
            {
                // 12/8 녹이기: 큰 장식물은 화면 한 장에 하나까지, 벽에 가까운 장애물부터 고른다 (방 한가운데 혼자 서지 않게).
                // 그림(줄여서 56~80픽셀)이 장애물을 덮도록 2칸×2칸 장애물만 쓴다 (3칸짜리는 그림보다 넓어 안 보이는 벽이 생긴다).
                var lrng = new System.Random(seed ^ 0x1a2b);
                var cands = new List<int>();
                for (int n = 0; n < obstacles.Count; n++)
                {
                    var o = obstacles[n];
                    if (o.width == 2 * T && o.height == 2 * T) cands.Add(n);
                }
                int WallGap(int n)
                {
                    var o = obstacles[n];
                    int ox = w / 2 + o.x, oy = h / 2 + o.y;
                    return Mathf.Min(Mathf.Min(ox - wall, w - wall - (ox + o.width)), Mathf.Min(oy - wall, h - wall - (oy + o.height)));
                }
                cands.Sort((a, b) => WallGap(a) != WallGap(b) ? WallGap(a).CompareTo(WallGap(b)) : a.CompareTo(b));
                int maxLandmarks = Mathf.Max(1, Mathf.RoundToInt((w * h) / (640f * 360f)));
                foreach (int n in cands)
                {
                    if (asLandmark.Count >= maxLandmarks) break;
                    if (lrng.NextDouble() < theme.landmarkObstacleChance) asLandmark.Add(n);
                }
            }
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int x0 = -T / 2 + T * i, y0 = -T / 2 + T * j;
                corners[0] = Vertex(x0, y0 + T);
                corners[1] = Vertex(x0 + T, y0 + T);
                corners[2] = Vertex(x0, y0);
                corners[3] = Vertex(x0 + T, y0);
                for (int r = 0; r < 4; r++)
                for (int k = 0; k < 4; k++)
                    ctx[r * 4 + k] = Vertex(x0 + T * (k - 1), y0 + T * (2 - r));
                var tile = Choose(theme, corners, ctx);
                if (tile == null) continue;
                var cell = new Vector3Int(i, j, 0);
                map.SetTile(cell, tile);
                floorCell[i, j] = corners[0] == 'l' && corners[1] == 'l' && corners[2] == 'l' && corners[3] == 'l';
                cellKey[i, j] = new string(corners);
                if (theme.mirrorTiles) Mirror(map, cell, corners, ctx, seed);
            }

            PaintPatches(theme, layer.transform, tmGo.transform.localPosition, nx, ny, floorCell, seed);
            PaintWallShadow(theme, layer.transform, tmGo.transform.localPosition, nx, ny, cellKey);
            var dressing = new RoomDressing(this, theme, layer.transform, w, h, seed, InWallAll);
            dressing.Landmarks(obstacles, asLandmark);
            dressing.WallHangings(nx, ny, cellKey);
            dressing.Decals();
            dressing.MidProps();
            PlaceDecor(theme, w, h, InWallAll, dressing);
            AmbientMotes.Spawn(layer.transform, theme, w, h, seed);
            // 작은 생물 (GameFeel 13번, 보여 주기만): 맵마다 한 종이 방에 한두 마리 돌아다닌다
            AstralKin.Vfx.CritterFeel.Spawn(layer.transform, theme, room, w, h, seed, InWallAll, MoodLighting.MaterialFor(theme, false));
        }

        /// <summary>
        /// 좌우가 같은 자리(긴 벽 앞면, 넓은 바닥, 벽 윗면 한가운데)의 타일을 칸마다 무작위로 좌우 뒤집는다.
        /// 벽 윗면 한가운데(둘레가 모두 벽)는 위아래도 뒤집는다. 같은 무늬가 32픽셀마다 반복돼 보이는 것을 줄인다.
        /// 뒤집은 타일끼리 만나는 곳은 거울처럼 이어져서 이음매가 안 생긴다.
        /// </summary>
        static void Mirror(Tilemap map, Vector3Int cell, char[] corners, char[] ctx, int seed)
        {
            if (corners[0] != corners[1] || corners[2] != corners[3]) return;
            for (int r = 0; r < 4; r++)
                if (ctx[r * 4] != ctx[r * 4 + 3] || ctx[r * 4 + 1] != ctx[r * 4 + 2]) return;
            int h = CellHash(cell.x, cell.y, seed);
            bool flipX = (h & 1) == 1;
            bool allWall = true;
            foreach (var c in ctx) if (c != 'u') { allWall = false; break; }
            bool flipY = allWall && (h & 2) == 2;
            if (!flipX && !flipY) return;
            map.SetTransformMatrix(cell, Matrix4x4.Scale(new Vector3(flipX ? -1f : 1f, flipY ? -1f : 1f, 1f)));
        }

        static int CellHash(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed ^ (x * 73856093) ^ (y * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        /// <summary>
        /// 바닥에 두 번째 바닥 무늬(이끼 덩어리, 재 웅덩이 등)를 덩어리로 깐다. 같은 바닥 타일 반복을 깨는 용도.
        /// 무늬 꼭짓점은 벽에서 한 칸 떨어진 바닥에만 두어서, 무늬가 벽에 잘려 보이지 않게 한다. 방 번호로 정해서 모든 PC에서 같다.
        /// </summary>
        void PaintPatches(DungeonTheme theme, Transform parent, Vector3 origin, int nx, int ny, bool[,] floorCell, int seed)
        {
            if (theme.patchTiles == null || theme.patchTiles.Length == 0 || theme.patchesPerScreen <= 0f) return;
            // 꼭짓점 (i, j) = 칸 (i-1..i, j-1..j)의 공통 꼭짓점. 둘레 네 칸이 모두 바닥이어야 무늬를 둘 수 있다.
            bool CanPatch(int i, int j)
            {
                for (int a = i - 1; a <= i; a++)
                for (int b = j - 1; b <= j; b++)
                    if (a < 0 || b < 0 || a >= nx || b >= ny || !floorCell[a, b]) return false;
                return true;
            }
            var patch = new bool[nx + 1, ny + 1];
            var rng = new System.Random(seed ^ 0x2f6b);
            int count = Mathf.RoundToInt(theme.patchesPerScreen * nx * ny / (20f * 11.25f));
            for (int n = 0; n < count; n++)
            {
                float cx = (float)(rng.NextDouble() * nx), cy = (float)(rng.NextDouble() * ny);
                float rx = 0.9f + (float)rng.NextDouble() * 1.1f, ry = 0.7f + (float)rng.NextDouble() * 0.8f;
                for (int i = Mathf.FloorToInt(cx - rx); i <= Mathf.CeilToInt(cx + rx); i++)
                for (int j = Mathf.FloorToInt(cy - ry); j <= Mathf.CeilToInt(cy + ry); j++)
                {
                    if (i < 0 || j < 0 || i > nx || j > ny) continue;
                    float dx = (i - cx) / rx, dy = (j - cy) / ry;
                    if (dx * dx + dy * dy <= 1f && CanPatch(i, j)) patch[i, j] = true;
                }
            }

            var go = new GameObject("Patches");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = origin;
            var map = go.AddComponent<Tilemap>();
            map.color = theme.groundTint;
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = -31999;
            var moodTiles = MoodLighting.MaterialFor(theme, true);
            if (moodTiles != null) renderer.sharedMaterial = moodTiles;
            var key = new char[4];
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                if (!floorCell[i, j]) continue;
                // 칸 (i, j)의 꼭짓점: NW (i, j+1), NE (i+1, j+1), SW (i, j), SE (i+1, j)
                key[0] = patch[i, j + 1] ? 'u' : 'l';
                key[1] = patch[i + 1, j + 1] ? 'u' : 'l';
                key[2] = patch[i, j] ? 'u' : 'l';
                key[3] = patch[i + 1, j] ? 'u' : 'l';
                if (key[0] == 'l' && key[1] == 'l' && key[2] == 'l' && key[3] == 'l') continue;
                string k = new string(key);
                var cell = new Vector3Int(i, j, 0);
                foreach (var t in theme.patchTiles)
                    if (t != null && t.tile != null && t.corners == k) { map.SetTile(cell, t.tile); break; }
                if (!theme.mirrorTiles || !map.HasTile(cell)) continue;
                // 무늬 덩어리 안쪽이 같은 그림으로 반복돼 보이지 않게, 좌우(위아래)가 같은 모양인 칸은 무작위로 뒤집는다.
                int hsh = CellHash(i, j, seed ^ 0x51ed);
                bool fx = key[0] == key[1] && key[2] == key[3] && (hsh & 1) == 1;
                bool fy = key[0] == key[2] && key[1] == key[3] && (hsh & 2) == 2;
                if (fx || fy) map.SetTransformMatrix(cell, Matrix4x4.Scale(new Vector3(fx ? -1f : 1f, fy ? -1f : 1f, 1f)));
            }
        }

        static Tile[] shadowTiles; // 0 = 칸 전체, 1 = 오른쪽 절반(왼쪽 벽 옆 칸), 2 = 왼쪽 절반(오른쪽 벽 옆 칸)

        /// <summary>
        /// 벽 앞면 바로 아래 바닥에 남색 그림자 띠(3단)를 깐다. 벽이 바닥에 붙어 보이게 한다.
        /// 앞면 타일(위 꼭짓점이 't')의 아랫부분 몇 픽셀은 바닥 그림이라서, 띠를 theme.wallShadowLiftPx만큼 올려
        /// 앞면 바로 밑에서 시작하게 한다. 옆 벽과 만나는 모서리 칸은 바닥 쪽 절반에만 깐다.
        /// </summary>
        void PaintWallShadow(DungeonTheme theme, Transform parent, Vector3 origin, int nx, int ny, string[,] cellKey)
        {
            if (theme.wallShadow <= 0f) return;
            if (shadowTiles == null)
            {
                shadowTiles = new Tile[3];
                for (int v = 0; v < 3; v++)
                {
                    var tex = new Texture2D(T, T, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    var px = new Color32[T * T];
                    for (int y = 0; y < T; y++)
                    {
                        int fromTop = T - 1 - y;
                        float a = fromTop < 3 ? 1f : fromTop < 6 ? 0.62f : fromTop < 8 ? 0.31f : 0f;
                        for (int x = 0; x < T; x++)
                        {
                            bool on = v == 0 || (v == 1 ? x >= T / 2 : x < T / 2);
                            px[y * T + x] = new Color32(6, 6, 29, (byte)(on ? a * 255 : 0));
                        }
                    }
                    tex.SetPixels32(px);
                    tex.Apply();
                    shadowTiles[v] = ScriptableObject.CreateInstance<Tile>();
                    shadowTiles[v].sprite = Sprite.Create(tex, new Rect(0, 0, T, T), new Vector2(0.5f, 0.5f), T);
                    shadowTiles[v].name = "WallShadow (runtime) " + v;
                }
            }
            var go = new GameObject("WallShadow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = origin + new Vector3(0f, theme.wallShadowLiftPx / (float)T, 0f);
            var map = go.AddComponent<Tilemap>();
            map.color = new Color(1f, 1f, 1f, theme.wallShadow);
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = -31998;
            for (int j = 0; j < ny - 1; j++)
            for (int i = 0; i < nx; i++)
            {
                string me = cellKey[i, j], above = cellKey[i, j + 1];
                if (me == null || above == null) continue;
                // 위 칸의 윗 꼭짓점이 벽 앞면('t')이고 이 칸의 같은 쪽 윗 꼭짓점이 바닥('l')인 절반에만 깐다.
                bool left = above[0] == 't' && me[0] == 'l', right = above[1] == 't' && me[1] == 'l';
                int v = left && right ? 0 : right ? 1 : left ? 2 : -1;
                if (v >= 0) map.SetTile(new Vector3Int(i, j, 0), shadowTiles[v]);
            }
        }

        static TileBase Choose(DungeonTheme theme, char[] corners, char[] ctx)
        {
            TileBase best = null;
            int bestScore = int.MinValue;
            foreach (var t in theme.tiles)
            {
                if (t == null || t.tile == null || t.corners == null || t.corners.Length != 4) continue;
                int s = 0;
                for (int c = 0; c < 4; c++) if (t.corners[c] == corners[c]) s += 100;
                if (t.pattern != null && t.pattern.Length == 16)
                    for (int p = 0; p < 16; p++)
                    {
                        if (t.pattern[p] == 255) continue;
                        int v = ctx[p] == 'u' ? 1 : ctx[p] == 't' ? 2 : 0;
                        s += t.pattern[p] == v ? 1 : -1;
                    }
                if (s > bestScore) { bestScore = s; best = t.tile; }
            }
            return best;
        }

        /// <summary>모든 PC에서 같은 값이 나오는 글자 해시.</summary>
        static int StableHash(string text)
        {
            int h = 17;
            if (text != null) foreach (char c in text) h = h * 31 + c;
            return h;
        }

        /// <summary>문 자리 (방 왼쪽 아래 기준 픽셀). 소품이 문을 막지 않게 피하는 데 쓴다.</summary>
        internal List<Vector2> DoorSpotsPx(int w, int h)
        {
            var doorSpots = new List<Vector2>();
            if (room.IsFloorRoom)
            {
                for (int s = 0; s < room.FloorDoorCount; s++)
                    doorSpots.Add((room.FloorDoorPosition(s) - room.Center) * T + new Vector2(w / 2f, h / 2f));
            }
            else
            {
                for (int s = 0; s < 4; s++)
                {
                    var side = (Room.Side)s;
                    Vector2 dir = Room.StepOf(side);
                    doorSpots.Add(new Vector2(w / 2f + dir.x * w / 2f, h / 2f + dir.y * h / 2f));
                }
            }
            return doorSpots;
        }

        void PlaceDecor(DungeonTheme theme, int w, int h, Func<int, int, bool> inWall, RoomDressing dressing)
        {
            if (theme.decor == null || theme.decor.Length == 0) return;
            float screens = (w * h) / (640f * 360f);
            int count = Mathf.RoundToInt(theme.decorPerScreen * screens);
            ulong id = room.IsSpawned ? room.NetworkObjectId : 0;
            var rng = new System.Random((int)(id * 7919 % int.MaxValue) ^ StableHash(theme.displayName));
            var parent = new GameObject("Decor").transform;
            parent.SetParent(layer.transform, false);
            var doorSpots = DoorSpotsPx(w, h);
            var moodProps = MoodLighting.MaterialFor(theme, false);

            for (int n = 0, tries = 0; n < count && tries < count * 60; tries++)
            {
                var sprite = theme.decor[rng.Next(theme.decor.Length)];
                if (sprite == null) continue;
                int sw = Mathf.CeilToInt(sprite.rect.width), sh = Mathf.CeilToInt(sprite.rect.height);
                int x = rng.Next(T, w - T), y = rng.Next(T, h - T);
                // 발밑 둘레가 모두 바닥이어야 한다. 위쪽은 소품 머리까지 벽 앞면(충돌 경계보다 12~16픽셀 아래로 내려온다)에 걸치지 않게 한다.
                if (inWall(x, y) || inWall(x - sw / 2, y) || inWall(x + sw / 2, y) || inWall(x, y - T / 2) || inWall(x, y + Mathf.Max(T, sh + T / 2))) continue;
                bool nearDoor = false;
                foreach (var d in doorSpots) if (Vector2.Distance(d, new Vector2(x, y)) < 3.5f * T) { nearDoor = true; break; }
                if (nearDoor) continue;
                // 12/8 모으기: 벽·장애물 옆이나 큰 장식물·중간 소품 둘레가 아니면 대부분 버린다
                bool anchored = RoomDressing.NearBlocked(inWall, x, y, T * 3 / 2);
                if (!anchored)
                    foreach (var a in dressing.Anchors)
                        if (Vector2.Distance(new Vector2(a.x, a.y), new Vector2(x, y)) < a.z + 1.5f * T) { anchored = true; break; }
                if (!anchored && rng.NextDouble() < 0.85) continue;
                var go = new GameObject(sprite.name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3((x - w / 2f) / T, (y - h / 2f) / T, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.flipX = rng.Next(2) == 0;
                sr.sortingOrder = Mathf.RoundToInt(-go.transform.position.y * T);
                if (moodProps != null) sr.sharedMaterial = moodProps;
                AstralKin.Vfx.DecorFeel.Register(sr); // 지나가면 흔들리고 베면 부서지는 소품 (GameFeel 12번, 보여 주기만)
                n++;
            }
        }
    }
}
