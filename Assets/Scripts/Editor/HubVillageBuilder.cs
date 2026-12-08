using System;
using System.Collections.Generic;
using System.IO;
using AstralKin.Meta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace AstralKin.EditorTools
{
    /// <summary>
    /// 거점 마을 씬(Assets/Scenes/Hub.unity)을 만드는 에디터 도구.
    /// - 땅: Art/Tiles/Hub/Hub_Layout.txt (한 글자 = 타일 꼭짓점 하나, '.' 우주, 'g' 흙바닥, 'p' 사암 돌길, 'q' 별돌 광장, 'm' 이끼 잔디)를 읽어
    ///   픽셀랩 Wang 타일셋 네 장(섬 가장자리·절벽 / 돌길 / 광장 / 이끼)으로 칠한다. 우주와 절벽 칸은 막힌 칸이 된다.
    ///   흙·광장·돌길·이끼의 속 칸은 반복 무늬가 덜 보이게 칸마다 정해진 규칙으로 좌우를 뒤집는다.
    /// - 소품: 아래 Props 표대로 놓고 발밑에 충돌 상자를 붙인다. 땅 장식(D)은 충돌 없이 캐릭터 아래에 깐다.
    /// 12/8 (SH): 마을 그림을 별의아이 64px 스타일로 다시 그렸다 (Docs/Tiles/HubVillage_v2.md). 배치도 52×32칸으로 넓혔다.
    /// 메뉴 AstralKin > 마을(거점)에서 "땅 다시 칠하기"(배치 글만 고쳤을 때)나 "씬 새로 만들기"를 누른다.
    /// TEMP (NK 12/2): 배치·크기는 기획서에 없어서 임시로 정했다. 거점은 SH 담당이라 SH가 고쳐 쓰면 된다.
    /// </summary>
    public static class HubVillageBuilder
    {
        const string TileDir = "Assets/Art/Tiles/Hub/";
        const string PropDir = "Assets/Art/Props/Hub/";
        const string ScenePath = "Assets/Scenes/Hub.unity";
        const int T = 32;
        public const int MapW = 52, MapH = 32;
        static readonly Vector2Int Origin = new Vector2Int(-MapW / 2, -MapH / 2);

        // ---- 소품 배치 (칸 좌표: 마을 왼쪽 아래가 0,0. 그림 발밑 가운데 자리) ----

        struct Prop
        {
            public string file;
            public float x, y;
            public Vector2 collider; // 발밑 충돌 상자 (px). 0이면 없음
            public HubSpot.Kind? spot;
            public string title, message;
            public Vector2 spotOffset;
            public float spotRadius;
            public float scale;      // 0이면 1. NPC는 플레이어 그림(Visual ×0.75)과 같은 배율
            public bool flip;        // 좌우 반전
            public bool decal;       // 땅 장식: 충돌 없음, 캐릭터 아래
        }

        const int DecalOrder = -31990; // 바닥(-32000) 바로 위, 캐릭터·소품 아래
        const int BackdropOrder = -32500; // 우주 배경: 바닥(-32000)보다 뒤
        const float BackdropScale = 3f; // 256×144 그림을 픽셀 3배(768×432)로: 화면 640×360 + 시차 여유

        static Prop P(string file, float x, float y, float cw = 0, float ch = 0, float scale = 1f, bool flip = false) =>
            new Prop { file = file, x = x, y = y, collider = new Vector2(cw, ch), scale = scale, flip = flip };

        static Prop D(string file, float x, float y) =>
            new Prop { file = file, x = x, y = y, decal = true, scale = 1f };

        static Prop S(string file, float x, float y, float cw, float ch, HubSpot.Kind kind, string title, string message, Vector2 offset, float radius) =>
            new Prop { file = file, x = x, y = y, collider = new Vector2(cw, ch), spot = kind, title = title, message = message, spotOffset = offset, spotRadius = radius, scale = 1f };

        static readonly Prop[] Props =
        {
            P("Hub_Fountain", 25.5f, 14.4f, 66, 30),
            S("Hub_NoticeBoard", 21.4f, 18.4f, 34, 8, HubSpot.Kind.Board, "게시판", "아직 붙은 글이 없다.", new Vector2(0, -0.6f), 1.3f),
            P("Hub_Banner", 29.8f, 18.6f, 6, 4),
            P("Hub_Banner", 21.2f, 11.6f, 6, 4),
            P("Hub_Banner", 29.8f, 11.6f, 6, 4),
            S("Hub_Portal", 44.2f, 16.8f, 80, 14, HubSpot.Kind.Portal, "출발 포털 (던전 지도)", "", new Vector2(0, -0.9f), 1.6f),
            P("Hub_Lamp", 41f, 18.2f, 6, 4),
            P("Hub_Lamp", 41f, 12.4f, 6, 4),
            P("Hub_Crystals", 47.8f, 17.6f, 26, 10),
            P("Hub_Crystals", 47.6f, 13.2f, 26, 10),
            P("Hub_Rocks", 46.6f, 19.6f, 32, 12),
            S("Hub_Observatory", 25.6f, 25.4f, 92, 36, HubSpot.Kind.Unlock, "별 관측소 (해금)", "히든 진화 해금은 아직 준비 중이다.", new Vector2(0.2f, -0.8f), 1.7f),
            P("Hub_NPC_Sage", 28.6f, 23.8f, 18, 8, 0.75f, false),
            P("Hub_Lamp", 23.6f, 22.4f, 6, 4),
            P("Hub_Lamp", 28.2f, 20.6f, 6, 4),
            P("Hub_Sapling", 21.6f, 26.2f, 8, 6),
            P("Hub_Sapling", 30f, 26.6f, 8, 6),
            P("Hub_Rocks", 31.8f, 28f, 32, 12),
            D("Hub_Flowers", 22.6f, 24.2f),
            D("Hub_Flowers", 29.6f, 25f),
            P("Hub_Crates", 34.4f, 23.6f, 40, 16),
            S("Hub_ShopStall", 37.8f, 23.4f, 86, 26, HubSpot.Kind.Shop, "떠돌이 상점", "영구 강화 상점은 아직 준비 중이다.", new Vector2(0, -0.8f), 1.6f),
            P("Hub_NPC_Merchant", 40.6f, 23f, 18, 8, 0.75f, false),
            P("Hub_LanternString", 43f, 23.5f, 0, 0),
            P("Hub_Banner", 45.4f, 23f, 6, 4),
            P("Hub_Bench", 37.4f, 19.4f, 38, 10),
            P("Hub_Well", 35.6f, 18f, 42, 22),
            P("Hub_Lamp", 46.8f, 21f, 6, 4),
            P("Hub_StarTree", 32.6f, 27.2f, 16, 8),
            P("Hub_StarTree", 45.6f, 26.2f, 16, 8),
            P("Hub_Sapling", 42.4f, 27f, 8, 6),
            P("Hub_Bush", 40f, 25.6f, 30, 10),
            P("Hub_Cottage", 6.8f, 20.4f, 78, 38),
            P("Hub_House2", 14.4f, 20.8f, 66, 34),
            P("Hub_House3", 6.6f, 25.8f, 62, 30, 1f, true),
            P("Hub_Fence", 4.6f, 18f, 68, 6),
            P("Hub_Fence", 17.2f, 18.1f, 68, 6),
            P("Hub_Lamp", 9f, 17.6f, 6, 4),
            P("Hub_Lamp", 13f, 17.6f, 6, 4),
            P("Hub_Signpost", 19.4f, 17.7f, 8, 6),
            P("Hub_Bush", 12.2f, 24.6f, 30, 10),
            D("Hub_Flowers", 15.6f, 24.4f),
            P("Hub_StarTree", 17.8f, 27.4f, 16, 8),
            P("Hub_StarTree", 4.8f, 22.6f, 16, 8),
            P("Hub_Sapling", 12.8f, 28.2f, 8, 6),
            P("Hub_Crates", 17f, 21.6f, 40, 16),
            P("Hub_MushroomHouse", 19f, 10f, 70, 34),
            P("Hub_Cottage", 8f, 10f, 78, 38, 1f, true),
            P("Hub_House3", 12f, 5.4f, 62, 30),
            P("Hub_Well", 11.8f, 10.8f, 42, 22),
            P("Hub_Lamp", 13.2f, 12.4f, 6, 4),
            P("Hub_Lamp", 16.6f, 7f, 6, 4),
            P("Hub_Fence", 20.8f, 7.4f, 68, 6),
            P("Hub_Bush", 5f, 13.2f, 30, 10),
            D("Hub_Flowers", 5.6f, 7.4f),
            P("Hub_StarTree", 6.6f, 10.6f, 16, 8),
            P("Hub_Sapling", 15.2f, 4.4f, 8, 6),
            P("Hub_GardenBed", 27.6f, 3.8f, 42, 18),
            P("Hub_GardenBed", 31.2f, 3.8f, 42, 18),
            P("Hub_Fence", 34.6f, 4.2f, 68, 6),
            P("Hub_House2", 35.8f, 8.8f, 66, 34, 1f, true),
            P("Hub_House3", 30f, 9.4f, 62, 30),
            P("Hub_Lamp", 24f, 9.4f, 6, 4),
            P("Hub_Lamp", 28f, 5.4f, 6, 4),
            P("Hub_Bench", 22.4f, 9.2f, 38, 10),
            D("Hub_Flowers", 33f, 11.2f),
            P("Hub_StarTree", 22.8f, 4.6f, 16, 8),
            P("Hub_StarTree", 39.8f, 5.6f, 16, 8),
            P("Hub_StarTree", 41.8f, 10.4f, 16, 8),
            P("Hub_Sapling", 44.4f, 8f, 8, 6),
            P("Hub_Bush", 38.4f, 11.8f, 30, 10),
            P("Hub_Rocks", 46.2f, 10.8f, 32, 12),
            P("Hub_Crystals", 24.6f, 2.4f, 26, 10),
            P("Hub_Crystals", 11.6f, 4.8f, 26, 10),
            P("Hub_Crystals", 40.2f, 28.8f, 26, 10),
            D("Hub_Flowers", 43f, 9.8f),
            D("Hub_Flowers", 8.6f, 28f),
        };

        static readonly Vector2[] Spawns = { new Vector2(22.6f, 15.0f), new Vector2(22.6f, 16.6f), new Vector2(28.4f, 15.0f), new Vector2(28.4f, 16.6f) }; // 분수 광장 둘레

        // ---- 메뉴 ----

        [MenuItem("AstralKin/마을(거점)/씬 새로 만들기 (덮어쓰기)")]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            var cameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Camera/MainCamera.prefab");
            var cam = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab);
            cam.AddComponent<HubCamera>();
            var c = cam.GetComponent<Camera>();
            if (c != null) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color32(6, 7, 44, 255); }

            var netPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Net/NetSession.prefab");
            PrefabUtility.InstantiatePrefab(netPrefab);

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // 던전에서 쓰는 화면: HUD(체력·스킬, 고르기·상점 화면)와 던전 안내 (SH)
            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Hud.prefab");
            if (hudPrefab != null) PrefabUtility.InstantiatePrefab(hudPrefab);
            new GameObject("MapView").AddComponent<AstralKin.GameUI.MapView>();

            var grid = new GameObject("Grid").AddComponent<Grid>();
            var ground = new GameObject("Ground").AddComponent<Tilemap>();
            ground.transform.SetParent(grid.transform, false);
            var gr = ground.gameObject.AddComponent<TilemapRenderer>();
            gr.sortingOrder = -32000;
            ground.color = Color.white; // 바닥 그림 자체를 맵별 색 표(Docs/ArtStyle README 4-3)로 어둡게 칠했다
            var blocking = new GameObject("Blocking (우주·절벽)").AddComponent<Tilemap>();
            blocking.transform.SetParent(grid.transform, false);
            var body = blocking.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var tc = blocking.gameObject.AddComponent<TilemapCollider2D>();
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            blocking.gameObject.AddComponent<CompositeCollider2D>();

            Paint(ground, blocking);
            AddBackdrop();

            var village = new GameObject("HubVillage");
            var spawnParent = new GameObject("Spawns").transform;
            spawnParent.SetParent(village.transform, false);
            var spawnList = new List<Transform>();
            for (int i = 0; i < Spawns.Length; i++)
            {
                var s = new GameObject("Spawn" + (i + 1)).transform;
                s.SetParent(spawnParent, false);
                s.position = World(Spawns[i]);
                spawnList.Add(s);
            }
            var hub = village.AddComponent<HubVillage>();
            var so = new SerializedObject(hub);
            var sp = so.FindProperty("spawnPoints");
            sp.arraySize = spawnList.Count;
            for (int i = 0; i < spawnList.Count; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = spawnList[i];
            so.FindProperty("bounds").rectValue = new Rect(Origin.x, Origin.y, MapW, MapH);
            var director = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Map/RunDirector.prefab");
            if (director != null) so.FindProperty("runDirectorPrefab").objectReferenceValue = director.GetComponent<AstralKin.Map.RunDirector>();
            so.ApplyModifiedPropertiesWithoutUndo();

            PlaceProps();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Debug.Log("[HubVillageBuilder] 마을 씬을 만들었다: " + ScenePath);
        }

        [MenuItem("AstralKin/마을(거점)/땅 다시 칠하기 (배치 글 반영)")]
        public static void RepaintGround()
        {
            var ground = GameObject.Find("Grid/Ground")?.GetComponent<Tilemap>();
            var blocking = GameObject.Find("Grid/Blocking (우주·절벽)")?.GetComponent<Tilemap>();
            if (ground == null || blocking == null)
            {
                Debug.LogWarning("[HubVillageBuilder] Hub 씬을 열고 눌러야 한다.");
                return;
            }
            Paint(ground, blocking);
            EditorSceneManager.MarkSceneDirty(ground.gameObject.scene);
        }

        static Vector3 World(Vector2 cell) => new Vector3(cell.x + Origin.x, cell.y + Origin.y, 0f);

        static void AddToBuild()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == ScenePath)) return;
            int title = list.FindIndex(s => s.path == "Assets/Scenes/Title.unity");
            list.Insert(title >= 0 ? title + 1 : 0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---- 땅 칠하기 ----

        [Serializable] class Meta { public Data tileset_data; }
        [Serializable] class Data { public TileJson[] tiles; }
        [Serializable] class TileJson { public string name; public Corners corners; public Pattern pattern_4x4; public Box bounding_box; }
        [Serializable] class Corners { public string NW, NE, SW, SE; }
        [Serializable] class Pattern { public int[] row_0, row_1, row_2, row_3; }
        [Serializable] class Box { public int x, y, width, height; }

        class TileInfo
        {
            public string corners; // NW NE SW SE, l/u/t
            public int[][] pattern;
            public TileBase tile;
        }

        static void Paint(Tilemap ground, Tilemap blocking)
        {
            var island = LoadSet("Hub_Island");
            var path = LoadSet("Hub_Path");
            var plaza = LoadSet("Hub_Plaza");
            var moss = LoadSet("Hub_Moss");
            var block = BlockTile();
            var layout = File.ReadAllLines(TileDir + "Hub_Layout.txt");

            char Terrain(int x, int y)
            {
                int row = MapH - y;
                if (row < 0 || row >= layout.Length || x < 0 || x >= layout[row].Length) return '.';
                return layout[row][x];
            }
            char Isl(int x, int y)
            {
                if (Terrain(x, y) != '.') return 'u';
                return Terrain(x, y + 1) != '.' ? 't' : 'l';
            }

            ground.ClearAllTiles();
            blocking.ClearAllTiles();
            TileBase grass = island.Find(t => t.corners == "uuuu")?.tile;
            var ctx = new char[16];
            for (int j = 0; j < MapH; j++)
            for (int i = 0; i < MapW; i++)
            {
                string c = new string(new[] { Isl(i, j + 1), Isl(i + 1, j + 1), Isl(i, j), Isl(i + 1, j) });
                var cell = new Vector3Int(i + Origin.x, j + Origin.y, 0);
                TileBase tile;
                bool flip = false;
                if (c != "uuuu")
                {
                    for (int r = 0; r < 4; r++)
                    for (int k = 0; k < 4; k++)
                        ctx[r * 4 + k] = Isl(i - 1 + k, j + 2 - r);
                    tile = Choose(island, c, ctx).tile;
                    blocking.SetTile(cell, block);
                    // 온통 우주인 칸은 땅 그림을 두지 않는다 (뒤의 우주 배경 그림이 보이게)
                    if (c == "llll") continue;
                }
                else
                {
                    char nw = Terrain(i, j + 1), ne = Terrain(i + 1, j + 1), sw = Terrain(i, j), se = Terrain(i + 1, j);
                    bool anyQ = nw == 'q' || ne == 'q' || sw == 'q' || se == 'q';
                    bool anyP = nw == 'p' || ne == 'p' || sw == 'p' || se == 'p';
                    bool anyM = nw == 'm' || ne == 'm' || sw == 'm' || se == 'm';
                    if (anyQ)
                    {
                        // 광장: lower = 광장(q, 이어지는 돌길 p도 광장으로), upper = 흙
                        string qc = new string(new[] { Q(nw), Q(ne), Q(sw), Q(se) });
                        tile = plaza.Find(t => t.corners == qc)?.tile ?? grass;
                    }
                    else if (anyP)
                    {
                        // 돌길: lower = 돌길(p), upper = 흙 (이끼 꼭짓점은 흙으로 본다)
                        string pc = new string(new[] { P(nw), P(ne), P(sw), P(se) });
                        tile = pc == "uuuu" ? grass : path.Find(t => t.corners == pc)?.tile ?? grass;
                    }
                    else if (anyM)
                    {
                        string mc = new string(new[] { M(nw), M(ne), M(sw), M(se) });
                        tile = moss.Find(t => t.corners == mc)?.tile ?? grass;
                    }
                    else tile = grass;
                    // 속 칸(네 꼭짓점이 같은 땅)은 칸마다 정해진 규칙으로 좌우 반전해 반복 무늬를 줄인다
                    flip = nw == ne && ne == sw && sw == se && (((i * 73856093) ^ (j * 19349663)) & 1) == 1;
                }
                ground.SetTile(cell, tile);
                if (flip) ground.SetTransformMatrix(cell, Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)));
            }
            ground.CompressBounds();
            blocking.CompressBounds();
        }

        static char P(char terrain) => terrain == 'p' ? 'l' : 'u';
        static char Q(char terrain) => terrain == 'q' || terrain == 'p' ? 'l' : 'u';
        static char M(char terrain) => terrain == 'm' ? 'l' : 'u';

        static TileInfo Choose(List<TileInfo> set, string corners, char[] ctx)
        {
            TileInfo best = set[0];
            int bestScore = int.MinValue;
            foreach (var t in set)
            {
                int s = 0;
                for (int c = 0; c < 4; c++) if (t.corners[c] == corners[c]) s += 100;
                if (t.pattern != null)
                    for (int r = 0; r < 4; r++)
                    for (int k = 0; k < 4; k++)
                    {
                        int p = t.pattern[r][k];
                        if (p == 255) continue;
                        int v = ctx[r * 4 + k] == 'u' ? 1 : ctx[r * 4 + k] == 't' ? 2 : 0;
                        s += p == v ? 1 : -1;
                    }
                if (s > bestScore) { bestScore = s; best = t; }
            }
            return best;
        }

        static List<TileInfo> LoadSet(string name)
        {
            string png = TileDir + name + ".png";
            var meta = JsonUtility.FromJson<Meta>(File.ReadAllText(TileDir + name + "_Meta.json"));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            int texH = tex.height;

            var imp = (TextureImporter)AssetImporter.GetAtPath(png);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = T;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
            dp.InitSpriteEditorDataProvider();
            var rects = new List<SpriteRect>();
            var old = dp.GetSpriteRects();
            for (int i = 0; i < meta.tileset_data.tiles.Length; i++)
            {
                var b = meta.tileset_data.tiles[i].bounding_box;
                string spriteName = $"{name}_{i:00}";
                var existing = Array.Find(old, r => r.name == spriteName);
                var sr = existing ?? new SpriteRect { name = spriteName, spriteID = GUID.Generate() };
                sr.rect = new Rect(b.x, texH - b.y - b.height, b.width, b.height);
                sr.alignment = SpriteAlignment.Center;
                sr.pivot = new Vector2(0.5f, 0.5f);
                rects.Add(sr);
            }
            dp.SetSpriteRects(rects.ToArray());
            // 이름과 ID를 이어 줘야 다시 가져와도 연결이 유지된다
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null)
            {
                var pairs = new List<SpriteNameFileIdPair>();
                foreach (var r in rects) pairs.Add(new SpriteNameFileIdPair(r.name, r.spriteID));
                names.SetNameFileIdPairs(pairs);
            }
            dp.Apply();
            imp.SaveAndReimport();

            var sprites = new Dictionary<string, Sprite>();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(png))
                if (o is Sprite s) sprites[s.name] = s;

            Directory.CreateDirectory(TileDir + "Tiles");
            var list = new List<TileInfo>();
            for (int i = 0; i < meta.tileset_data.tiles.Length; i++)
            {
                var j = meta.tileset_data.tiles[i];
                string spriteName = $"{name}_{i:00}";
                string tilePath = TileDir + "Tiles/" + spriteName + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, tilePath);
                }
                tile.sprite = sprites.TryGetValue(spriteName, out var sp) ? sp : null;
                tile.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);

                var info = new TileInfo
                {
                    corners = new string(new[] { C(j.corners.NW), C(j.corners.NE), C(j.corners.SW), C(j.corners.SE) }),
                    tile = tile,
                };
                if (j.pattern_4x4 != null && j.pattern_4x4.row_0 != null && j.pattern_4x4.row_0.Length == 4)
                    info.pattern = new[] { j.pattern_4x4.row_0, j.pattern_4x4.row_1, j.pattern_4x4.row_2, j.pattern_4x4.row_3 };
                list.Add(info);
            }
            AssetDatabase.SaveAssets();
            return list;
        }

        static char C(string corner) => corner == "upper" ? 'u' : corner == "transition" ? 't' : 'l';

        static Tile BlockTile()
        {
            string p = TileDir + "Tiles/Hub_Block.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(p);
            if (tile != null) return tile;
            Directory.CreateDirectory(TileDir + "Tiles");
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, p);
            return tile;
        }

        // ---- 소품 ----

        static void PlaceProps()
        {
            var parent = new GameObject("Props").transform;
            foreach (var p in Props)
            {
                var sprite = PropSprite(p.file);
                var go = new GameObject(p.file);
                go.transform.SetParent(parent, false);
                go.transform.position = World(new Vector2(p.x, p.y));
                float scale = p.scale > 0f ? p.scale : 1f;
                if (scale != 1f) go.transform.localScale = new Vector3(scale, scale, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.flipX = p.flip;
                sr.sortingOrder = p.decal ? DecalOrder : Mathf.RoundToInt(-go.transform.position.y * T);
                if (!p.decal && p.collider.x > 0 && p.collider.y > 0)
                {
                    // 충돌 상자는 그림 배율과 상관없이 표의 px 크기 그대로 (부모 배율을 되돌린다)
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = p.collider / T / scale;
                    box.offset = new Vector2(0, p.collider.y / T / 2f / scale);
                }
                if (p.spot.HasValue)
                {
                    var spot = new GameObject("Spot").AddComponent<HubSpot>();
                    spot.transform.SetParent(go.transform, false);
                    spot.transform.localPosition = p.spotOffset;
                    spot.Setup(p.spot.Value, p.title, p.message, p.spotRadius);
                }
            }
        }

        /// <summary>
        /// 섬 바깥 우주 배경 그림 (Art/Tiles/Hub/Hub_Backdrop.png). 픽셀 3배로 키워 화면(640×360)보다 조금 크게 깔고,
        /// HubBackdrop이 카메라를 따라가며 시차를 준다. 그림이 없으면 카메라 바탕색(남색)만 보인다.
        /// </summary>
        static void AddBackdrop()
        {
            string path = TileDir + "Hub_Backdrop.png";
            if (!File.Exists(path)) return;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = T;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Center;
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();

            var go = new GameObject("Backdrop (우주 배경)");
            go.transform.position = new Vector3(Origin.x + MapW / 2f, Origin.y + MapH / 2f, 0f);
            go.transform.localScale = new Vector3(BackdropScale, BackdropScale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sortingOrder = BackdropOrder;
            go.AddComponent<HubBackdrop>();
        }

        /// <summary>소품 그림: Single, 발밑(보이는 픽셀의 맨 아래) 가운데를 기준점으로.</summary>
        static Sprite PropSprite(string file)
        {
            string path = PropDir + file + ".png";
            var probe = new Texture2D(2, 2);
            probe.LoadImage(File.ReadAllBytes(path));
            int bottom = 0;
            var px = probe.GetPixels32();
            for (int y = 0; y < probe.height && bottom == 0; y++)
            for (int x = 0; x < probe.width; x++)
                if (px[y * probe.width + x].a > 0) { bottom = y; break; }
            float pivotY = (float)bottom / probe.height;
            UnityEngine.Object.DestroyImmediate(probe);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = T;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMode = (int)SpriteImportMode.Single;
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = new Vector2(0.5f, pivotY);
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
