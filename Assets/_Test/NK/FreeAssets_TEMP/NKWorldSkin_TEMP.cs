using System.Collections.Generic;
using AstralKin.Meta;
using AstralKin.Rooms;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP (NK 12/4 2차): 임시 무료 에셋으로 던전 방, 마을 땅·장식, 마을 NPC, 상점 주인의 겉모습을 바꾼다.
    /// 출처와 라이선스는 같은 폴더의 CREDITS_TEMP.md. 그림은 Resources/NKFree_TEMP에 있고, 없으면 아무 일도 하지 않는다.
    /// - 던전 방 (모든 맵): DungeonSkin이 칠한 픽셀랩 타일은 숨기고, 0x72 DungeonTileset II 타일로 다시 칠한다.
    ///   12/7 NK: SH의 새 던전 타일(#67·#68)이 들어와서 꺼 두었다 (PaintDungeonRooms = false). 몹·마을·NPC 무료 그림은 그대로다.
    ///   벽·장애물 모양은 DungeonSkin과 같은 규칙(방 벽, 문 자리, 장애물)으로 읽는다. 16px 한 칸 = 0.5유닛 (게임과 같은 픽셀 크기).
    ///   벽 아래 줄은 벽돌 앞면 2줄 + 윗면 테두리, 나머지 벽은 어두운 바닥, 바닥 옆 벽에는 테두리를 그린다.
    ///   맵마다 색(틴트), 깃발 색, 소품을 다르게 한다. 충돌은 원래 방 그대로다 (그림만 바뀐다).
    /// - 마을: 땅(풀)과 길(흙길)을 Ninja Adventure 타일로 덮고, 나무·덤불·수정을 Ninja Adventure 그림으로 바꾼다.
    ///   현자·상인 NPC를 Ninja Adventure 캐릭터로 바꾸고, 길을 따라 걷는 마을 사람 4명을 더한다 (PC마다 따로 걷는 그림일 뿐이다).
    /// - 상점 방의 상점 주인 그림을 Ninja Adventure 캐릭터로 바꾼다.
    /// 실제 씬·프리팹과 본 코드는 고치지 않았다 (실행 중에만 바꾼다). 최종 그림(SH)이 나오면 이 폴더째 지운다.
    /// </summary>
    public class NKWorldSkin_TEMP : MonoBehaviour
    {
        const string Root = "NKFree_TEMP/";
        const int Q = 16;          // 타일 한 칸 (px)
        const float DungeonPpu = 32f; // 0x72 타일은 게임과 같은 픽셀 크기
        const float HubPpu = 16f;     // 마을 타일은 2배 (16px 타일 하나 = 마을 칸 하나)
        const string LayerName = "_NK 무료 타일 (TEMP)";
        /// <summary>던전 방을 0x72 타일로 다시 칠할지. 12/7 NK: SH 던전 타일(#67·#68)을 쓰려고 끈다. 다시 보려면 true.</summary>
        const bool PaintDungeonRooms = false;

        static NKWorldSkin_TEMP instance;

        // 0x72 DungeonTileset II 칸 위치 (tile_list_v1.7, 왼쪽 위 기준 px: x y w h)
        static readonly Dictionary<string, RectInt> X72 = new Dictionary<string, RectInt>
        {
            { "floor_1", new RectInt(16, 64, 16, 16) }, { "floor_2", new RectInt(32, 64, 16, 16) }, { "floor_3", new RectInt(48, 64, 16, 16) },
            { "floor_4", new RectInt(16, 80, 16, 16) }, { "floor_5", new RectInt(32, 80, 16, 16) }, { "floor_6", new RectInt(48, 80, 16, 16) },
            { "floor_7", new RectInt(16, 96, 16, 16) }, { "floor_8", new RectInt(32, 96, 16, 16) },
            { "wall_left", new RectInt(16, 16, 16, 16) }, { "wall_mid", new RectInt(32, 16, 16, 16) }, { "wall_right", new RectInt(48, 16, 16, 16) },
            { "wall_top_left", new RectInt(16, 0, 16, 16) }, { "wall_top_mid", new RectInt(32, 0, 16, 16) }, { "wall_top_right", new RectInt(48, 0, 16, 16) },
            { "wall_edge_mid_left", new RectInt(32, 152, 16, 16) }, { "wall_edge_mid_right", new RectInt(48, 152, 16, 16) },
            { "wall_hole_1", new RectInt(48, 32, 16, 16) }, { "wall_hole_2", new RectInt(48, 48, 16, 16) },
            { "wall_banner_red", new RectInt(16, 32, 16, 16) }, { "wall_banner_blue", new RectInt(32, 32, 16, 16) },
            { "wall_banner_green", new RectInt(16, 48, 16, 16) }, { "wall_banner_yellow", new RectInt(32, 48, 16, 16) },
            { "wall_goo", new RectInt(64, 80, 16, 16) }, { "wall_goo_base", new RectInt(64, 96, 16, 16) },
            { "wall_fountain_mid_red", new RectInt(64, 16, 16, 16) }, { "wall_fountain_basin_red", new RectInt(64, 32, 16, 16) },
            { "wall_fountain_mid_blue", new RectInt(64, 48, 16, 16) }, { "wall_fountain_basin_blue", new RectInt(64, 64, 16, 16) },
            { "skull", new RectInt(288, 432, 16, 16) },
        };

        /// <summary>맵(던전 테마 번호 0 별가루 숲 … 5 블랙홀)마다 색과 소품. TEMP: 느낌 보기용 값.</summary>
        class Style
        {
            public Color tint;
            public Color voidColor;
            public string banner;
            public string fountain;
            public bool goo;
            public RectInt[] floorDecor; // na_nature 칸 (왼쪽 위 기준 px)
        }

        static RectInt N(int col, int row) => new RectInt(col * Q, row * Q, Q, Q);

        static readonly Style[] Styles =
        {
            new Style { tint = new Color(0.82f, 1f, 0.84f), voidColor = new Color32(14, 22, 18, 255), banner = "green", fountain = "blue", goo = true,
                floorDecor = new[] { N(0, 10), N(1, 10), N(3, 10), N(4, 10), N(1, 11), N(6, 11), N(2, 11) } },
            new Style { tint = new Color(0.82f, 0.88f, 1f), voidColor = new Color32(14, 16, 26, 255), banner = "blue", fountain = "blue",
                floorDecor = new[] { N(17, 13), N(18, 13), N(12, 13) } },
            new Style { tint = new Color(0.86f, 0.78f, 1f), voidColor = new Color32(18, 12, 30, 255), banner = "blue", fountain = "blue", goo = true,
                floorDecor = new[] { N(1, 14), N(2, 14), N(1, 15), N(2, 15) } },
            new Style { tint = new Color(1f, 0.88f, 0.74f), voidColor = new Color32(24, 16, 12, 255), banner = "yellow", fountain = "red",
                floorDecor = new[] { N(17, 13), N(18, 13), N(5, 13), N(0, 14) } },
            new Style { tint = new Color(1f, 0.74f, 0.68f), voidColor = new Color32(28, 10, 10, 255), banner = "red", fountain = "red",
                floorDecor = new[] { N(0, 14), N(0, 15), N(12, 12) } },
            new Style { tint = new Color(0.66f, 0.58f, 0.9f), voidColor = new Color32(8, 4, 16, 255), banner = "red", fountain = "red",
                floorDecor = new[] { N(2, 14), N(2, 15), N(2, 16) } },
        };

        Texture2D x72, naFloor, naNature;
        readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        class Painted
        {
            public int theme;
            public int version;
            public GameObject layer;
        }

        readonly Dictionary<Room, Painted> painted = new Dictionary<Room, Painted>();
        readonly List<Room> gone = new List<Room>();
        HubVillage skinnedHub;
        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            if (Resources.Load<Texture2D>(Root + "x72_dungeon_TEMP") == null) return; // 임시 에셋을 넣지 않았으면 켜지 않는다
            var go = new GameObject("NKWorldSkin_TEMP");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NKWorldSkin_TEMP>();
        }

        void Awake()
        {
            x72 = Load("x72_dungeon_TEMP");
            naFloor = Load("na_floor_TEMP");
            naNature = Load("na_nature_TEMP");
            Debug.Log($"[NKWorldSkin_TEMP] 던전 타일 {(x72 != null ? "있음" : "없음")}, 마을 타일 {(naFloor != null ? "있음" : "없음")}");
        }

        static Texture2D Load(string name)
        {
            var tex = Resources.Load<Texture2D>(Root + name);
            if (tex != null) tex.filterMode = FilterMode.Point;
            return tex;
        }

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.25f;
            if (PaintDungeonRooms && x72 != null) ScanRooms();
            ScanShopKeepers();
            var hub = HubVillage.Instance;
            if (hub != null && hub != skinnedHub)
            {
                skinnedHub = hub;
                SkinHub(hub);
            }
        }

        // ---------- 그림 조각 ----------

        /// <summary>그림의 왼쪽 위 기준 칸(px)을 스프라이트로 자른다. pivot은 0~1.</summary>
        Sprite Cut(Texture2D tex, RectInt r, float ppu, Vector2 pivot)
        {
            string key = $"{tex.name}|{r.x},{r.y},{r.width},{r.height}|{ppu}|{pivot.x:0.##},{pivot.y:0.##}";
            if (sprites.TryGetValue(key, out var s)) return s;
            var rect = new Rect(r.x, tex.height - r.y - r.height, r.width, r.height);
            s = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
            s.name = key;
            sprites[key] = s;
            return s;
        }

        Tile TileOf(Texture2D tex, RectInt r, float ppu)
        {
            string key = $"{tex.name}|{r.x},{r.y}|{ppu}";
            if (tiles.TryGetValue(key, out var t)) return t;
            t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = Cut(tex, r, ppu, new Vector2(0.5f, 0.5f));
            tiles[key] = t;
            return t;
        }

        Tile X(string name) => X72.TryGetValue(name, out var r) ? TileOf(x72, r, DungeonPpu) : null;

        Tile SolidTile(Color color)
        {
            string key = "solid|" + ColorUtility.ToHtmlStringRGBA(color);
            if (tiles.TryGetValue(key, out var t)) return t;
            var tex = new Texture2D(Q, Q) { filterMode = FilterMode.Point, name = key };
            var px = new Color[Q * Q];
            for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels(px);
            tex.Apply();
            t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = Sprite.Create(tex, new Rect(0, 0, Q, Q), new Vector2(0.5f, 0.5f), DungeonPpu);
            tiles[key] = t;
            return t;
        }

        static int Hash(int a, int b, int c)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ c * 83492791;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                return h & 0x7fffffff;
            }
        }

        // ---------- 던전 방 ----------

        void ScanRooms()
        {
            gone.Clear();
            foreach (var kv in painted) if (kv.Key == null) gone.Add(kv.Key);
            foreach (var r in gone) painted.Remove(r);

            foreach (var skin in FindObjectsByType<DungeonSkin>())
            {
                var room = skin.GetComponent<Room>();
                if (room == null) continue;
                int theme = DungeonSkin.ThemeOf != null ? DungeonSkin.ThemeOf(room) : -1;
                // DungeonSkin이 칠한 픽셀랩 그림은 숨긴다 (다시 칠하면 새로 생기므로 매번 본다)
                for (int i = 0; i < room.transform.childCount; i++)
                {
                    var child = room.transform.GetChild(i);
                    if (child.name.StartsWith("_던전 그림") && child.gameObject.activeSelf) child.gameObject.SetActive(false);
                }
                painted.TryGetValue(room, out var p);
                if (theme < 0)
                {
                    if (p != null && p.layer != null) Destroy(p.layer);
                    painted.Remove(room);
                    continue;
                }
                if (p != null && p.layer != null && p.theme == theme && p.version == room.LayoutVersion) continue;
                if (p != null && p.layer != null) Destroy(p.layer);
                painted[room] = new Painted { theme = theme, version = room.LayoutVersion, layer = PaintRoom(room, theme) };
            }
        }

        GameObject PaintRoom(Room room, int theme)
        {
            var style = Styles[Mathf.Clamp(theme, 0, Styles.Length - 1)];
            const int T = Room.PixelsPerUnit;
            int w = Mathf.RoundToInt(room.SizeUnits.x * T);
            int h = Mathf.RoundToInt(room.SizeUnits.y * T);
            int wall = Mathf.RoundToInt(room.WallUnits * T);
            var obstacles = room.ObstaclesPx;

            bool InWall(int x, int y)
            {
                if (!(x >= wall && x < w - wall && y >= wall && y < h - wall)) return !room.InDoorGapPx(x, y);
                foreach (var o in obstacles)
                {
                    int ox = w / 2 + o.x, oy = h / 2 + o.y;
                    if (x >= ox && x < ox + o.width && y >= oy && y < oy + o.height) return true;
                }
                return false;
            }

            int nx = Mathf.CeilToInt(w / (float)Q), ny = Mathf.CeilToInt(h / (float)Q);
            var solid = new bool[nx, ny];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                    solid[i, j] = InWall(Mathf.Min(i * Q + Q / 2, w - 1), Mathf.Min(j * Q + Q / 2, h - 1));
            // 방 밖은 가장 가까운 안쪽 칸과 같다고 본다 (문 자리가 밖으로 이어지게)
            bool W(int i, int j) => solid[Mathf.Clamp(i, 0, nx - 1), Mathf.Clamp(j, 0, ny - 1)];
            bool Face1(int i, int j) => W(i, j) && !W(i, j - 1);
            bool Face2(int i, int j) => W(i, j) && Face1(i, j - 1);
            bool IsFace(int i, int j) => Face1(i, j) || Face2(i, j);

            var layer = new GameObject(LayerName);
            layer.transform.SetParent(room.transform, false);
            Vector2 bottomLeft = -room.SizeUnits / 2f;
            var grid = layer.AddComponent<Grid>();
            grid.cellSize = new Vector3(0.5f, 0.5f, 1f);
            var baseMap = MakeTilemap(layer.transform, "Base", bottomLeft, -31999, style.tint);
            var overMap = MakeTilemap(layer.transform, "Over", bottomLeft, -31998, style.tint);
            var voidTile = SolidTile(style.voidColor);
            int seed = room.IsSpawned ? (int)(room.NetworkObjectId % 100000) : Mathf.RoundToInt(room.transform.position.x * 7f + room.transform.position.y * 13f);

            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    var cell = new Vector3Int(i, j, 0);
                    int hsh = Hash(i, j, seed);
                    if (!W(i, j))
                    {
                        int v = hsh % 100;
                        baseMap.SetTile(cell, X(v < 88 ? "floor_1" : "floor_" + (2 + v % 7)));
                        // 바닥 아래가 벽(아래쪽 벽)이면 벽 윗면 테두리를 바닥 아래 끝에 겹친다
                        if (W(i, j - 1) && !IsFace(i, j - 1)) overMap.SetTile(cell, X("wall_top_mid"));
                        else if (Face2(i, j - 1)) overMap.SetTile(cell, X("wall_top_mid"));
                        continue;
                    }
                    if (IsFace(i, j))
                    {
                        bool leftEnd = !W(i - 1, j), rightEnd = !W(i + 1, j);
                        string brick = leftEnd ? "wall_left" : rightEnd ? "wall_right" : "wall_mid";
                        baseMap.SetTile(cell, X(brick));
                        continue;
                    }
                    baseMap.SetTile(cell, voidTile);
                    if (Face2(i, j - 1)) overMap.SetTile(cell, X(!IsFace(i - 1, j - 1) && !W(i - 1, j) ? "wall_top_left" : !IsFace(i + 1, j - 1) && !W(i + 1, j) ? "wall_top_right" : "wall_top_mid"));
                    else if (!W(i + 1, j)) overMap.SetTile(cell, X("wall_edge_mid_right"));
                    else if (!W(i - 1, j)) overMap.SetTile(cell, X("wall_edge_mid_left"));
                }

            // 벽 장식: 깃발, 구멍, 분수, 이끼 (벽돌 앞면 2줄에만)
            for (int i = 1; i < nx - 1; i++)
                for (int j = 1; j < ny; j++)
                {
                    if (!Face2(i, j) || !Face2(i - 1, j) || !Face2(i + 1, j)) continue;
                    int v = Hash(i, j, seed + 7) % 100;
                    var up = new Vector3Int(i, j, 0);
                    var down = new Vector3Int(i, j - 1, 0);
                    if (v < 9) baseMap.SetTile(up, X("wall_banner_" + style.banner));
                    else if (v < 12) { baseMap.SetTile(up, X("wall_fountain_mid_" + style.fountain)); baseMap.SetTile(down, X("wall_fountain_basin_" + style.fountain)); }
                    else if (v < 15 && style.goo) { baseMap.SetTile(up, X("wall_goo")); baseMap.SetTile(down, X("wall_goo_base")); }
                    else if (v < 19) baseMap.SetTile(down, X(v % 2 == 0 ? "wall_hole_1" : "wall_hole_2"));
                }

            PlaceFloorDecor(room, layer.transform, style, w, h, (x, y) => InWall(x, y), seed);
            return layer;
        }

        static Tilemap MakeTilemap(Transform parent, string name, Vector2 bottomLeft, int order, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(bottomLeft.x, bottomLeft.y, 0f);
            var map = go.AddComponent<Tilemap>();
            map.color = tint;
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = order;
            return map;
        }

        void PlaceFloorDecor(Room room, Transform parent, Style style, int w, int h, System.Func<int, int, bool> inWall, int seed)
        {
            if (naNature == null) return;
            var rng = new System.Random(seed * 31 + 5);
            float screens = (w * h) / (640f * 360f);
            int count = Mathf.RoundToInt(6f * screens); // TEMP: 화면 한 장에 6개
            var doors = new List<Vector2>();
            if (room.IsFloorRoom)
                for (int s = 0; s < room.FloorDoorCount; s++)
                    doors.Add((room.FloorDoorPosition(s) - room.Center) * Room.PixelsPerUnit + new Vector2(w / 2f, h / 2f));
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, false);
            var skull = X72["skull"];
            for (int n = 0, tries = 0; n < count && tries < count * 20; tries++)
            {
                int x = rng.Next(32, w - 32), y = rng.Next(32, h - 32);
                if (inWall(x, y) || inWall(x - 10, y) || inWall(x + 10, y) || inWall(x, y - 16) || inWall(x, y + 24)) continue;
                bool near = false;
                foreach (var d in doors) if (Vector2.Distance(d, new Vector2(x, y)) < 96f) { near = true; break; }
                if (near) continue;
                bool useSkull = rng.Next(100) < 25;
                var sprite = useSkull
                    ? Cut(x72, skull, DungeonPpu, new Vector2(0.5f, 0.1f))
                    : Cut(naNature, style.floorDecor[rng.Next(style.floorDecor.Length)], DungeonPpu, new Vector2(0.5f, 0.1f));
                var go = new GameObject(sprite.name);
                go.transform.SetParent(decor, false);
                go.transform.localPosition = new Vector3((x - w / 2f) / Room.PixelsPerUnit, (y - h / 2f) / Room.PixelsPerUnit, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = style.tint;
                sr.flipX = rng.Next(2) == 0;
                sr.sortingOrder = Mathf.RoundToInt(-go.transform.position.y * 32f);
                n++;
            }
        }

        // ---------- 상점 주인 ----------

        void ScanShopKeepers()
        {
            foreach (var station in FindObjectsByType<ShopStation>())
            {
                if (station.GetComponent<NpcSkin_TEMP>() != null) continue;
                var sr = station.GetComponentInChildren<SpriteRenderer>();
                var sheet = Load("npc_OldMan3_TEMP");
                if (sr == null || sheet == null) continue;
                station.gameObject.AddComponent<NpcSkin_TEMP>().Setup(sr, sheet, false, null);
            }
        }

        // ---------- 마을 ----------

        void SkinHub(HubVillage hub)
        {
            if (naFloor == null) return;
            var groundGo = GameObject.Find("Grid/Ground");
            var ground = groundGo != null ? groundGo.GetComponent<Tilemap>() : null;
            if (ground == null) return;
            Tilemap blocking = null;
            foreach (var t in ground.transform.parent.GetComponentsInChildren<Tilemap>())
                if (t != ground && t.name.StartsWith("Blocking")) blocking = t;
            var groundRenderer = ground.GetComponent<TilemapRenderer>();

            // 칸 종류: 0 못 감, 1 풀, 2 길
            var b = ground.cellBounds;
            var kind = new Dictionary<Vector3Int, int>();
            foreach (var p in b.allPositionsWithin)
            {
                var s = ground.GetSprite(p);
                if (s == null || (blocking != null && blocking.HasTile(p))) continue;
                kind[p] = s.name.StartsWith("Hub_Path") ? 2 : 1;
            }
            bool Path(Vector3Int p) => kind.TryGetValue(p, out var k) && k == 2;

            var go = new GameObject(LayerName);
            go.transform.SetParent(ground.transform.parent, false);
            go.transform.localPosition = ground.transform.localPosition;
            var map = go.AddComponent<Tilemap>();
            map.color = new Color(0.7f, 0.78f, 0.95f); // TEMP: 밤 마을 느낌으로 조금 어둡고 푸르게
            var r = go.AddComponent<TilemapRenderer>();
            if (groundRenderer != null)
            {
                r.sortingLayerID = groundRenderer.sortingLayerID;
                r.sortingOrder = groundRenderer.sortingOrder + 1;
            }
            int painted = 0;
            foreach (var kv in kind)
            {
                var p = kv.Key;
                RectInt cell;
                if (kv.Value == 1)
                {
                    int v = Hash(p.x, p.y, 3) % 100;
                    cell = v < 70 ? N(11, 12) : N(12 + v % 4, 12);
                }
                else
                {
                    bool n = Path(p + Vector3Int.up), s = Path(p + Vector3Int.down), w = Path(p + Vector3Int.left), e = Path(p + Vector3Int.right);
                    // 흙길 3×3 (11~13, 7~9), 세로 한 줄 (14, 7~9), 가로 한 줄 (11~13, 10), 한 칸 (14, 10)
                    if (!w && !e) cell = !n && !s ? N(14, 10) : N(14, !n ? 7 : !s ? 9 : 8);
                    else if (!n && !s) cell = N(!w ? 11 : !e ? 13 : 12, 10);
                    else cell = N(!w ? 11 : !e ? 13 : 12, !n ? 7 : !s ? 9 : 8);
                }
                map.SetTile(p, TileOf(naFloor, cell, HubPpu));
                painted++;
            }

            // 장식: 나무·덤불·수정 그림만 바꾼다 (충돌과 위치는 그대로)
            int props = 0;
            var propsRoot = GameObject.Find("Props");
            if (propsRoot != null && naNature != null)
                foreach (var sr in propsRoot.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (sr.sprite == null) continue;
                    string n = sr.sprite.name;
                    if (n.StartsWith("Hub_StarTree")) { sr.sprite = Cut(naNature, new RectInt(48, 288, 48, 48), HubPpu, new Vector2(0.5f, 0.06f)); props++; }
                    else if (n.StartsWith("Hub_Bush")) { sr.sprite = Cut(naNature, N(1, 10), 8f, new Vector2(0.5f, 0.1f)); props++; }
                    else if (n.StartsWith("Hub_Crystals")) { sr.sprite = Cut(naNature, N(1, 14), 8f, new Vector2(0.5f, 0.1f)); props++; }
                    else if (n.StartsWith("Hub_NPC_Sage")) { SkinNpc(sr, "npc_Master_TEMP"); props++; }
                    else if (n.StartsWith("Hub_NPC_Merchant")) { SkinNpc(sr, "npc_Noble_TEMP"); props++; }
                }

            // 길을 걷는 마을 사람
            var pathCells = new List<Vector3Int>();
            foreach (var kv in kind) if (kv.Value == 2) pathCells.Add(kv.Key);
            pathCells.Sort((a, c2) => a.x != c2.x ? a.x.CompareTo(c2.x) : a.y.CompareTo(c2.y));
            string[] walkers = { "npc_Villager_TEMP", "npc_Woman_TEMP", "npc_Villager3_TEMP", "npc_OldMan_TEMP" };
            int walking = 0;
            if (pathCells.Count > 0)
                for (int i = 0; i < walkers.Length; i++)
                {
                    var sheet = Load(walkers[i]);
                    if (sheet == null) continue;
                    var npc = new GameObject("마을 사람 (TEMP)");
                    npc.transform.SetParent(go.transform, false);
                    var start = pathCells[(i * 7919 + 13) % pathCells.Count];
                    npc.transform.position = ground.GetCellCenterWorld(start);
                    var sr = npc.AddComponent<SpriteRenderer>();
                    npc.AddComponent<NpcSkin_TEMP>().Setup(sr, sheet, true, new NpcSkin_TEMP.Walker { ground = ground, path = kind, cell = start, seed = i * 101 + 7 });
                    walking++;
                }
            Debug.Log($"[NKWorldSkin_TEMP] 마을: 땅 {painted}칸, 장식·NPC {props}개, 걷는 마을 사람 {walking}명");
        }

        void SkinNpc(SpriteRenderer sr, string sheetName)
        {
            var sheet = Load(sheetName);
            if (sheet == null) return;
            sr.gameObject.AddComponent<NpcSkin_TEMP>().Setup(sr, sheet, false, null);
        }
    }

    /// <summary>
    /// TEMP: Ninja Adventure 캐릭터 한 명 (16×16 칸, 열 = 아래·위·왼쪽·오른쪽, 줄 0~3 = 걷기). 1.5배(PPU 24)로 그린다 (플레이어 키에 맞춤).
    /// 서 있는 NPC는 가까이 온 플레이어 쪽을 본다. 걷는 NPC는 마을 길 칸을 따라 한 칸씩 걷다가 가끔 쉰다.
    /// </summary>
    public class NpcSkin_TEMP : MonoBehaviour
    {
        public class Walker
        {
            public Tilemap ground;
            public Dictionary<Vector3Int, int> path;
            public Vector3Int cell;
            public int seed;
        }

        const int C = 16;
        const float Ppu = 24f; // 1.5배: 2배로 하면 플레이어(전사)보다 커 보였다
        const float Speed = 1.3f; // TEMP: 걷는 속도 (유닛/초)

        SpriteRenderer target;
        Sprite[,] frames; // [방향, 프레임]
        Walker walker;
        System.Random rng;
        Vector3 goal;
        float restUntil;
        int dir;
        float animTime;
        bool sortSelf;

        public void Setup(SpriteRenderer target, Texture2D sheet, bool sortSelf, Walker walker)
        {
            this.target = target;
            this.sortSelf = sortSelf;
            this.walker = walker;
            sheet.filterMode = FilterMode.Point;
            int rows = Mathf.Min(4, sheet.height / C);
            frames = new Sprite[4, rows];
            for (int d = 0; d < 4; d++)
                for (int f = 0; f < rows; f++)
                    frames[d, f] = Sprite.Create(sheet, new Rect(d * C, sheet.height - (f + 1) * C, C, C), new Vector2(0.5f, 0.05f), Ppu, 0, SpriteMeshType.FullRect);
            target.sprite = frames[0, 0];
            if (walker != null)
            {
                rng = new System.Random(walker.seed);
                goal = transform.position;
            }
        }

        void Update()
        {
            if (target == null || frames == null) return;
            bool moving = false;
            if (walker != null && walker.ground != null)
            {
                if (Time.time >= restUntil)
                {
                    Vector3 to = goal - transform.position;
                    if (to.sqrMagnitude < 0.0004f)
                    {
                        transform.position = goal;
                        if (rng.Next(100) < 12) restUntil = Time.time + 1f + (float)rng.NextDouble() * 2f; // 가끔 쉰다
                        else PickNext();
                    }
                    else
                    {
                        transform.position = Vector3.MoveTowards(transform.position, goal, Speed * Time.deltaTime);
                        moving = true;
                        dir = Mathf.Abs(to.x) > Mathf.Abs(to.y) ? (to.x < 0f ? 2 : 3) : (to.y < 0f ? 0 : 1);
                    }
                }
            }
            else
            {
                // 서 있는 NPC: 3유닛 안에 온 내 캐릭터 쪽을 본다
                var me = AstralKin.Player.PlayerMotor.Local;
                if (me != null)
                {
                    Vector2 to = me.transform.position - transform.position;
                    dir = to.sqrMagnitude < 9f ? (Mathf.Abs(to.x) > Mathf.Abs(to.y) ? (to.x < 0f ? 2 : 3) : (to.y < 0f ? 0 : 1)) : 0;
                }
            }
            if (moving) animTime += Time.deltaTime;
            int rows = frames.GetLength(1);
            int f = moving ? Mathf.FloorToInt(animTime * 7f) % rows : 0;
            target.sprite = frames[dir, f];
            target.flipX = false;
            if (sortSelf) target.sortingOrder = Mathf.RoundToInt(-transform.position.y * 32f);
        }

        void PickNext()
        {
            var options = new List<Vector3Int>(4);
            foreach (var d in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right })
            {
                var n = walker.cell + d;
                if (walker.path.TryGetValue(n, out var k) && k == 2) options.Add(n);
            }
            if (options.Count == 0) return;
            // 같은 방향을 조금 더 좋아한다 (왔다 갔다만 하지 않게)
            walker.cell = options[rng.Next(options.Count)];
            goal = walker.ground.GetCellCenterWorld(walker.cell);
        }
    }
}
