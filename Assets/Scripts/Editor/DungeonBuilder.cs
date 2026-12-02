using System;
using System.Collections.Generic;
using System.IO;
using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Rooms;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.EditorTools
{
    /// <summary>
    /// 던전 테마 6종과 넓은 전투 던전 프리팹을 만드는 에디터 도구 (메뉴 AstralKin > 던전 > 테마·던전 다시 만들기).
    /// - 테마: Art/Tiles/Dungeon/{키}.png (픽셀랩 Wang 타일셋) + {키}_Meta.json을 잘라 타일을 만들고,
    ///   Art/Props/Dungeon/{키}_*.png를 바닥 소품으로 넣어 Data/Dungeons/Theme_{키}.asset을 만든다.
    ///   목록은 Data/Dungeons/Resources/DungeonThemes.asset (순서 = 테마 번호, RouteMap.ThemeCount와 같아야 한다).
    /// - 지도 아이콘: Art/UI/Route/Icon_Node_{종류}.png → Art/UI/Route/Resources/RouteMapArt.asset.
    /// - 넓은 전투 던전: SH의 Room_Battle_01~03을 복사해 1920×1088(화면 3×3장)으로 키우고 장애물을 새로 놓는다.
    ///   네트워크 프리팹 목록과 RunDirector 프리팹의 combatDungeons에 넣는다.
    /// TEMP (NK 12/2): 던전 크기, 장애물 배치 규칙, 적 수(원래 방의 2배), 적이 나오는 최소 거리 12는 기획서에 없어서 임시로 정했다.
    /// </summary>
    public static class DungeonBuilder
    {
        const int T = 32;
        const string TileDir = "Assets/Art/Tiles/Dungeon/";
        const string PropDir = "Assets/Art/Props/Dungeon/";
        const string IconDir = "Assets/Art/UI/Route/";
        const string DataDir = "Assets/Data/Dungeons/";
        const string RoomDir = "Assets/Prefabs/Rooms/";

        public static readonly Vector2Int DungeonSize = new Vector2Int(1920, 1088);

        struct ThemeDef
        {
            public string key, name, shortName;
            public int color;
            public float tint;
        }

        // 순서 = 테마 번호 (RouteMap 테마 번호와 같다)
        static readonly ThemeDef[] Themes =
        {
            new ThemeDef { key = "StardustForest", name = "별가루 숲", shortName = "별가루 숲", color = 0x92E8FA, tint = 1f },
            new ThemeDef { key = "MoonFarSide", name = "달의 뒷면", shortName = "달의 뒷면", color = 0xD2E0EC, tint = 0.8f },
            new ThemeDef { key = "NebulaSea", name = "성운 바다", shortName = "성운 바다", color = 0xC683ED, tint = 0.95f },
            new ThemeDef { key = "RingDebris", name = "고리 잔해 지대", shortName = "고리 잔해", color = 0xB1ACD1, tint = 1f },
            new ThemeDef { key = "DyingStar", name = "스러지는 별", shortName = "스러지는 별", color = 0xF0BE55, tint = 1f },
            new ThemeDef { key = "BlackHole", name = "블랙홀 · 사건의 지평선", shortName = "블랙홀", color = 0xA08AE2, tint = 1f },
        };

        static readonly string[] IconNames = { "Combat", "Shop", "Treasure", "Evolution", "Elite", "Boss" };

        [MenuItem("AstralKin/던전/테마·던전 다시 만들기")]
        public static void BuildAll()
        {
            BuildThemes();
            BuildIcons();
            BuildDungeons();
            AssetDatabase.SaveAssets();
            Debug.Log("[DungeonBuilder] 테마·아이콘·던전 프리팹을 만들었다.");
        }

        // ---- 테마 ----

        static void BuildThemes()
        {
            Directory.CreateDirectory(DataDir + "Resources");
            var list = new List<DungeonTheme>();
            foreach (var def in Themes)
            {
                string path = DataDir + "Theme_" + def.key + ".asset";
                var theme = AssetDatabase.LoadAssetAtPath<DungeonTheme>(path);
                if (theme == null)
                {
                    theme = ScriptableObject.CreateInstance<DungeonTheme>();
                    AssetDatabase.CreateAsset(theme, path);
                }
                theme.displayName = def.name;
                theme.shortName = def.shortName;
                theme.mapColor = Hex(def.color);
                theme.groundTint = new Color(def.tint, def.tint, def.tint, 1f);
                theme.tiles = WangTiles(def.key);
                var decor = new List<Sprite>();
                if (Directory.Exists(PropDir))
                    foreach (var f in Directory.GetFiles(PropDir, def.key + "_*.png"))
                        decor.Add(BottomPivotSprite(f.Replace('\\', '/')));
                theme.decor = decor.ToArray();
                EditorUtility.SetDirty(theme);
                list.Add(theme);
            }
            string setPath = DataDir + "Resources/DungeonThemes.asset";
            var set = AssetDatabase.LoadAssetAtPath<DungeonThemeSet>(setPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DungeonThemeSet>();
                AssetDatabase.CreateAsset(set, setPath);
            }
            set.themes = list.ToArray();
            EditorUtility.SetDirty(set);
        }

        [Serializable] class Meta { public Data tileset_data; }
        [Serializable] class Data { public TileJson[] tiles; }
        [Serializable] class TileJson { public Corners corners; public Pattern pattern_4x4; public Box bounding_box; }
        [Serializable] class Corners { public string NW, NE, SW, SE; }
        [Serializable] class Pattern { public int[] row_0, row_1, row_2, row_3; }
        [Serializable] class Box { public int x, y, width, height; }

        /// <summary>타일셋 그림을 메타데이터대로 잘라 타일을 만들고, 꼭짓점·주변 정보와 함께 돌려준다.</summary>
        static DungeonTheme.WangTile[] WangTiles(string key)
        {
            string png = TileDir + key + ".png";
            var meta = JsonUtility.FromJson<Meta>(File.ReadAllText(TileDir + key + "_Meta.json"));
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
            var old = dp.GetSpriteRects();
            var rects = new List<SpriteRect>();
            for (int i = 0; i < meta.tileset_data.tiles.Length; i++)
            {
                var b = meta.tileset_data.tiles[i].bounding_box;
                string name = $"{key}_{i:00}";
                var sr = Array.Find(old, r => r.name == name) ?? new SpriteRect { name = name, spriteID = GUID.Generate() };
                sr.rect = new Rect(b.x, texH - b.y - b.height, b.width, b.height);
                sr.alignment = SpriteAlignment.Center;
                sr.pivot = new Vector2(0.5f, 0.5f);
                rects.Add(sr);
            }
            dp.SetSpriteRects(rects.ToArray());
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

            string tileDir = TileDir + "Tiles/";
            Directory.CreateDirectory(tileDir);
            var result = new List<DungeonTheme.WangTile>();
            for (int i = 0; i < meta.tileset_data.tiles.Length; i++)
            {
                var j = meta.tileset_data.tiles[i];
                string name = $"{key}_{i:00}";
                string tilePath = tileDir + name + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, tilePath);
                }
                tile.sprite = sprites.TryGetValue(name, out var sp) ? sp : null;
                tile.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);

                var w = new DungeonTheme.WangTile
                {
                    corners = new string(new[] { C(j.corners.NW), C(j.corners.NE), C(j.corners.SW), C(j.corners.SE) }),
                    tile = tile,
                };
                var p = j.pattern_4x4;
                if (p != null && p.row_0 != null && p.row_0.Length == 4)
                {
                    w.pattern = new int[16];
                    Array.Copy(p.row_0, 0, w.pattern, 0, 4);
                    Array.Copy(p.row_1, 0, w.pattern, 4, 4);
                    Array.Copy(p.row_2, 0, w.pattern, 8, 4);
                    Array.Copy(p.row_3, 0, w.pattern, 12, 4);
                }
                result.Add(w);
            }
            return result.ToArray();
        }

        static char C(string corner) => corner == "upper" ? 'u' : corner == "transition" ? 't' : 'l';

        /// <summary>소품 그림: Single, 보이는 픽셀의 맨 아래 가운데를 기준점으로.</summary>
        static Sprite BottomPivotSprite(string path)
        {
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

        // ---- 지도 아이콘 ----

        static void BuildIcons()
        {
            Directory.CreateDirectory(IconDir + "Resources");
            var icons = new Sprite[IconNames.Length];
            for (int i = 0; i < IconNames.Length; i++)
            {
                string path = IconDir + "Icon_Node_" + IconNames[i] + ".png";
                if (!File.Exists(path)) continue;
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = T;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
                icons[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            string artPath = IconDir + "Resources/RouteMapArt.asset";
            var art = AssetDatabase.LoadAssetAtPath<RouteMapArt>(artPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<RouteMapArt>();
                AssetDatabase.CreateAsset(art, artPath);
            }
            art.nodeIcons = icons;
            EditorUtility.SetDirty(art);
        }

        // ---- 넓은 전투 던전 ----

        static void BuildDungeons()
        {
            var made = new List<Room>();
            for (int k = 0; k < 3; k++)
            {
                string src = RoomDir + $"Room_Battle_{k + 1:00}.prefab";
                string dst = RoomDir + $"Dungeon_Combat_{k + 1:00}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) == null) AssetDatabase.CopyAsset(src, dst);

                var root = PrefabUtility.LoadPrefabContents(dst);
                var room = root.GetComponent<Room>();
                var so = new SerializedObject(room);
                so.FindProperty("sizePx").vector2IntValue = DungeonSize;
                so.FindProperty("displayName").stringValue = "";
                // 넓은 던전에서는 적이 멀리서 나와 다가오게 한다 (TEMP)
                so.FindProperty("minSpawnDistanceFromPlayer").floatValue = 12f;

                var obstacles = Obstacles(k);
                var obsProp = so.FindProperty("obstaclesPx");
                obsProp.arraySize = obstacles.Count;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    var e = obsProp.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("x").intValue = obstacles[i].x;
                    e.FindPropertyRelative("y").intValue = obstacles[i].y;
                    e.FindPropertyRelative("width").intValue = obstacles[i].width;
                    e.FindPropertyRelative("height").intValue = obstacles[i].height;
                }

                // 적 수: 원래 방(한 화면)의 2배 (TEMP)
                var srcRoom = AssetDatabase.LoadAssetAtPath<GameObject>(src).GetComponent<Room>();
                var srcWaves = new SerializedObject(srcRoom).FindProperty("waves");
                var waves = so.FindProperty("waves");
                waves.arraySize = srcWaves.arraySize;
                for (int w = 0; w < srcWaves.arraySize; w++)
                {
                    var from = srcWaves.GetArrayElementAtIndex(w).FindPropertyRelative("spawns");
                    var to = waves.GetArrayElementAtIndex(w).FindPropertyRelative("spawns");
                    to.arraySize = from.arraySize;
                    for (int s = 0; s < from.arraySize; s++)
                    {
                        var f = from.GetArrayElementAtIndex(s);
                        var t = to.GetArrayElementAtIndex(s);
                        t.FindPropertyRelative("prefab").objectReferenceValue = f.FindPropertyRelative("prefab").objectReferenceValue;
                        bool fixedPoint = f.FindPropertyRelative("fixedPoint").boolValue;
                        t.FindPropertyRelative("fixedPoint").boolValue = fixedPoint;
                        t.FindPropertyRelative("point").vector2Value = f.FindPropertyRelative("point").vector2Value;
                        t.FindPropertyRelative("count").intValue = f.FindPropertyRelative("count").intValue * (fixedPoint ? 1 : 2);
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, dst);
                PrefabUtility.UnloadPrefabContents(root);
                made.Add(AssetDatabase.LoadAssetAtPath<GameObject>(dst).GetComponent<Room>());
            }

            RegisterNetworkPrefabs(made);

            var directorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Map/RunDirector.prefab");
            if (directorPrefab != null)
            {
                var dso = new SerializedObject(directorPrefab.GetComponent<RunDirector>());
                var list = dso.FindProperty("combatDungeons");
                list.arraySize = made.Count;
                for (int i = 0; i < made.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = made[i];
                dso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(directorPrefab);
            }
        }

        static void RegisterNetworkPrefabs(List<Room> rooms)
        {
            var listAsset = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (listAsset == null)
            {
                Debug.LogWarning("[DungeonBuilder] DefaultNetworkPrefabs.asset을 찾지 못했다. 던전 프리팹을 직접 넣어야 한다.");
                return;
            }
            foreach (var r in rooms)
            {
                bool has = false;
                foreach (var p in listAsset.PrefabList) if (p.Prefab == r.gameObject) { has = true; break; }
                if (!has) listAsset.Add(new NetworkPrefab { Prefab = r.gameObject });
            }
            EditorUtility.SetDirty(listAsset);
        }

        /// <summary>
        /// 장애물 배치: 안쪽을 3×3 구역으로 나누고 구역마다 바위 1~2개를 구역 가장자리에서 2칸 떨어뜨려 놓는다
        /// (구역 사이 길이 늘 열려 있다). 아래·위 가운데 구역은 문 앞 길을 비워 둔다.
        /// 좌표는 방 가운데 기준 픽셀 (Room.ObstaclePx).
        /// </summary>
        static List<Room.ObstaclePx> Obstacles(int layout)
        {
            var rng = new System.Random(1009 + layout * 7);
            int tw = DungeonSize.x / T, th = DungeonSize.y / T; // 60 × 34
            int[] xs = { 1, 20, 40, tw - 1 };
            int[] ys = { 1, 12, 23, th - 1 };
            var rects = new List<RectInt>();
            for (int sy = 0; sy < 3; sy++)
            for (int sx = 0; sx < 3; sx++)
            {
                int count = 1 + rng.Next(2);
                for (int n = 0, tries = 0; n < count && tries < 30; tries++)
                {
                    int w = 2 + rng.Next(5), h = 2 + rng.Next(3);
                    int x0 = xs[sx] + 2, x1 = xs[sx + 1] - 2 - w;
                    int y0 = ys[sy] + 2, y1 = ys[sy + 1] - 2 - h;
                    if (x1 < x0 || y1 < y0) continue;
                    var r = new RectInt(rng.Next(x0, x1 + 1), rng.Next(y0, y1 + 1), w, h);
                    // 문 앞 길 (가운데 6칸 폭)
                    if (sx == 1 && (sy == 0 || sy == 2) && r.xMax > tw / 2 - 4 && r.xMin < tw / 2 + 4) continue;
                    bool overlap = false;
                    foreach (var o in rects)
                        if (r.xMin - 2 < o.xMax && o.xMin - 2 < r.xMax && r.yMin - 2 < o.yMax && o.yMin - 2 < r.yMax) { overlap = true; break; }
                    if (overlap) continue;
                    rects.Add(r);
                    n++;
                }
            }
            var list = new List<Room.ObstaclePx>();
            foreach (var r in rects)
                list.Add(new Room.ObstaclePx((r.xMin - tw / 2) * T, (r.yMin - th / 2) * T, r.width * T, r.height * T));
            return list;
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
