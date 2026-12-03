using System.Collections;
using System.Collections.Generic;
using System.IO;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 맵 테마별 1차 타일셋(PixelLab, 32px, 느낌 보기용)을 방에 입혀 보는 테스트.
    /// RunTest_TEMP 씬에서 자동으로 켜진다. F8 다음 테마, F7 이전 테마 (첫 칸은 원래 회색 상자).
    /// - 방(Room)의 크기·벽 두께·장애물을 읽어서 바닥과 벽을 타일로 그린다. 방 프리팹은 고치지 않고, 이 PC 화면에만 그린다.
    /// - 그리는 동안 방의 RoomVisual_TEMP는 꺼 두고, 회색 상자로 돌아가면 다시 켠다.
    /// - 타일셋 그림은 최종 그림이 아니다 (Resources/MapTheme_TEMP/, 파일 이름 _TEMP).
    /// - 실행 인자 -shthemeshots 폴더: 첫 방과 두 번째 방에서 테마마다 스크린샷을 찍는다 (빌드 확인용).
    /// 최종 타일맵(SH 담당)이 생기면 이 폴더째 지운다.
    /// </summary>
    public class MapThemeSkin_TEMP : MonoBehaviour
    {
        const int T = 32; // 타일 한 칸 (px). Room.PixelsPerUnit와 같다.

        enum Kind { Wall, Island, Hub }

        // 원래 그림(회색 상자)은 null.
        // Wall: 아래 지형 = 걷는 바닥, 위 지형 = 벽. Island: 위 지형 = 걷는 섬·발판, 아래 지형 = 허공. Hub: 둘 다 걷는 땅 (흙길·풀).
        static readonly (string key, string title, Kind kind)[] Themes =
        {
            (null, "원래 회색 상자", Kind.Wall),
            ("hub", "거점 · 별씨 마을", Kind.Hub),
            ("m1", "1맵 · 별가루 숲", Kind.Wall),
            ("m2", "2맵 · 달의 뒷면", Kind.Wall),
            ("m3", "3맵 · 성운 바다", Kind.Island),
            ("m4", "4맵 · 고리 잔해 지대", Kind.Wall),
            ("m5", "5맵 · 스러지는 별", Kind.Wall),
            ("bh", "블랙홀 · 사건의 지평선", Kind.Island),
        };

        // 타일 모서리 정보 (PixelLab 타일셋 메타데이터). 모서리 순서 NW NE SW SE, l=아래 지형 u=위 지형 t=절벽면(아래 지형인데 바로 위가 위 지형).
        // 패턴은 주변 4×4 꼭짓점 (위 줄부터, '.' 상관없음, 0 아래 1 위 2 절벽면). 좌표는 시트 왼쪽 위 기준 px.
        const string TransitionTiles =
            "llll ....|.00.|.00.|.... 64,64;lllu ....|.00.|.01.|.... 96,64;lluu ....|.00.|.11.|.... 32,128;" +
            "llul ....|.00.|.10.|.... 64,128;lulu .00.|.01.|.01.|.... 96,96;lulu ....|.01.|.01.|.... 96,128;" +
            "uuuu ....|.11.|.11.|.... 0,192;ulul .11.|.10.|.10.|.... 32,0;ulul ....|.10.|.10.|.... 32,32;" +
            "uluu ....|.10.|.11.|.... 0,128;luuu ....|.01.|.11.|.... 96,192;uuut ....|.11.|.12.|..0. 32,192;" +
            "uutt ....|.11.|.22.|.00. 96,0;ultl ....|.10.|.20.|.00. 32,64;utul .1..|.12.|.10.|.... 32,224;" +
            "ttll .11.|.22.|.00.|.... 96,32;tlll ....|.20.|.00.|.... 32,96;lult ....|.01.|.02.|.00. 64,0;" +
            "uutu ....|.11.|.21.|.0.. 0,0;ultu ....|.10.|.21.|.01. 64,192;ltll ....|.02.|.00.|.... 64,32;" +
            "tulu ..1.|.21.|.01.|.... 0,32;tulu .10.|.21.|.01.|.... 64,224;luut ....|.01.|.12.|.10. 0,64;" +
            "utul .01.|.12.|.10.|.... 0,96";
        const string HubTiles =
            "uulu 0,0;ulul 32,0;lull 64,0;uull 96,0;luul 0,32;ulll 32,32;llll 64,32;lllu 96,32;" +
            "uluu 0,64;lluu 32,64;llul 64,64;lulu 96,64;uuuu 0,96;uuul 32,96;ullu 64,96;luuu 96,96";

        struct Tile
        {
            public string corners;
            public string[] pattern; // null이면 모서리만 본다
            public Color32[] pixels; // 32×32, 아래 줄부터
        }

        class Sheet
        {
            public Tile[] tiles;
            public Color32[] lower, upper; // 꽉 찬 아래/위 지형 타일
        }

        class Skin
        {
            public GameObject go;
            public Texture2D texture;
            public Sprite sprite;
            public RoomVisual_TEMP hiddenVisual;
        }

        static int themeIndex = 0; // 처음엔 원래 그림 (NK 12/2: 던전 테마 그림(DungeonSkin)과 겹치지 않게)
        readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        readonly Dictionary<Room, Skin> skins = new Dictionary<Room, Skin>();
        readonly List<Room> scratch = new List<Room>();
        GUIStyle style;
        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            SceneManager.sceneLoaded += (scene, _) => TryCreate(scene);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "RunTest_TEMP" || FindAnyObjectByType<MapThemeSkin_TEMP>() != null) return;
            new GameObject("MapThemeSkin_TEMP (F7/F8 맵 테마)").AddComponent<MapThemeSkin_TEMP>();
        }

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            string dir = null;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shthemeshots") dir = args[i + 1];
            if (dir == null) yield break;
            Directory.CreateDirectory(dir);

            Room shotRoom = null;
            for (int round = 1; round <= 2; round++)
            {
                float t0 = Time.unscaledTime;
                while ((Room.Current == null || Room.Current == shotRoom) && Time.unscaledTime - t0 < 180f) yield return null;
                if (Room.Current == null || Room.Current == shotRoom) break;
                shotRoom = Room.Current;
                yield return new WaitForSecondsRealtime(round == 1 ? 6f : 3f);
                for (int i = 0; i < Themes.Length; i++)
                {
                    themeIndex = i;
                    ClearAll();
                    nextScan = 0f;
                    yield return new WaitForSecondsRealtime(0.5f);
                    string file = Path.Combine(dir, $"room{round}_theme{i}_{Themes[i].key ?? "grey"}.png");
                    ScreenCapture.CaptureScreenshot(file);
                    Debug.Log("[MapThemeSkin_TEMP] 스크린샷 " + file);
                    yield return new WaitForSecondsRealtime(0.2f);
                }
            }
            themeIndex = 2;
            ClearAll();
            Debug.Log("[MapThemeSkin_TEMP] 스크린샷 끝");
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.f8Key.wasPressedThisFrame || kb.f7Key.wasPressedThisFrame))
            {
                int step = kb.f8Key.wasPressedThisFrame ? 1 : -1;
                themeIndex = (themeIndex + step + Themes.Length) % Themes.Length;
                ClearAll();
            }

            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.2f;

            // 사라진 방 정리
            scratch.Clear();
            // 층 배치 방(테스트 기획)은 DungeonSkin이 맵 테마로 칠하므로 이 시험 그림을 입히지 않는다 (두 그림이 겹쳐 보였다)
            foreach (var kv in skins) if (kv.Key == null || kv.Key.IsFloorRoom) scratch.Add(kv.Key);
            foreach (var r in scratch) { DestroySkin(skins[r]); skins.Remove(r); }

            if (Themes[themeIndex].key == null) return;
            foreach (var room in FindObjectsByType<Room>())
                if (!room.IsFloorRoom && !skins.ContainsKey(room)) skins[room] = Build(room);
        }

        void OnDestroy() => ClearAll();

        void ClearAll()
        {
            foreach (var kv in skins) DestroySkin(kv.Value);
            skins.Clear();
        }

        static void DestroySkin(Skin s)
        {
            if (s == null) return;
            if (s.hiddenVisual != null) s.hiddenVisual.enabled = true;
            if (s.go != null) Destroy(s.go);
            if (s.sprite != null) Destroy(s.sprite);
            if (s.texture != null) Destroy(s.texture);
        }

        void OnGUI()
        {
            if (skins.Count == 0) return; // 칠한 방이 없으면(층 배치) 안내 글도 숨긴다
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } };
            // 오른쪽 위는 미니맵, 가운데 위는 층 정보가 있어서 그 아래에 둔다.
            GUI.Label(new Rect(Screen.width / 2f - 260f, 40f, 520f, 22f),
                $"맵 테마 {themeIndex}/{Themes.Length - 1}: {Themes[themeIndex].title}   [F7/F8] 바꾸기 (TEMP 타일셋)", style);
        }

        // ---------- 방 그리기 ----------

        Skin Build(Room room)
        {
            var theme = Themes[themeIndex];
            var sheet = LoadSheet(theme.key, theme.kind == Kind.Hub);
            if (sheet == null) return new Skin();

            int w = Mathf.RoundToInt(room.SizeUnits.x * Room.PixelsPerUnit);
            int h = Mathf.RoundToInt(room.SizeUnits.y * Room.PixelsPerUnit);
            int wall = Mathf.RoundToInt(room.WallUnits * Room.PixelsPerUnit);
            var canvas = new Color32[w * h];
            bool trans = theme.kind != Kind.Hub;

            bool InWall(int x, int y) => !(x >= wall && x < w - wall && y >= wall && y < h - wall);

            // 꼭짓점 (i, j)는 방 왼쪽 아래 기준 (-16 + 32i, -16 + 32j). 타일 경계가 32px 칸 경계(=벽 충돌 경계)에 오도록 반 칸 밀어 둔다.
            System.Func<int, int, bool> up;
            switch (theme.kind)
            {
                case Kind.Island:
                    // 위 지형(발판)이 걷는 곳. 방 높이 360이 32의 배수가 아니라 위쪽 가장자리는 허공에 서 보이지 않게 넉넉히 덮는다.
                    up = (x, y) => !InWall(x, y - 24);
                    break;
                case Kind.Hub:
                {
                    int pathRow = NearestVertex(h / 2);
                    up = (x, y) => !InWall(x, y) && y != pathRow && Mathf.Abs(x - w / 2) >= T; // 가운데 흙길 십자
                    break;
                }
                default:
                    // 벽. 위쪽 벽은 절벽면(벽의 앞면)이 충돌 영역 안에 오도록 한 칸 줄여서 잡는다.
                    up = (x, y) => InWall(x, y) && InWall(x, y - T);
                    break;
            }
            int nx = (w + T) / T + 1, ny = (h + T) / T + 1; // 칸 수 (가장자리 반 칸씩 넘침)
            DrawGrid(canvas, w, h, -T / 2, -T / 2, nx, ny, sheet, (i, j) => Vertex(up, trans, -T / 2 + T * i, -T / 2 + T * j));

            // 장애물: 장애물마다 작은 격자를 따로 그려서 배경(바닥 타일과 같은 픽셀)을 지우고 정확한 자리에 얹는다.
            foreach (var o in room.ObstaclesPx) DrawObstacle(canvas, w, h, o, theme.kind, sheet, trans);

            if (theme.kind == Kind.Hub)
            {
                // 거점 타일셋에는 벽이 없다. 벽과 장애물 자리를 어둡게 덮어 충돌 범위만 보이게 한다.
                var shade = new Color32(1, 4, 33, 150);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (InWall(x, y) || InObstacle(room, w, h, x, y)) canvas[y * w + x] = Blend(canvas[y * w + x], shade);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "MapThemeSkin_TEMP",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixels32(canvas);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Room.PixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;

            var go = new GameObject($"_맵 테마 그림 (TEMP {theme.key})");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(room.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -32000; // RoomVisual_TEMP와 같은 자리 (바닥)

            var visual = room.GetComponent<RoomVisual_TEMP>();
            if (visual != null && visual.enabled) visual.enabled = false;
            else visual = null;
            return new Skin { go = go, texture = tex, sprite = sprite, hiddenVisual = visual };
        }

        static int NearestVertex(int v) => Mathf.RoundToInt((v + T / 2f) / T) * T - T / 2;

        static char Vertex(System.Func<int, int, bool> up, bool trans, int x, int y)
        {
            if (up(x, y)) return 'u';
            return trans && up(x, y + T) ? 't' : 'l';
        }

        static bool InObstacle(Room room, int w, int h, int x, int y)
        {
            foreach (var o in room.ObstaclesPx)
            {
                int x0 = w / 2 + o.x, y0 = h / 2 + o.y;
                if (x >= x0 && x < x0 + o.width && y >= y0 && y < y0 + o.height) return true;
            }
            return false;
        }

        void DrawObstacle(Color32[] canvas, int w, int h, Room.ObstaclePx o, Kind kind, Sheet sheet, bool trans)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(o.width / (float)T));
            int m = Mathf.Max(1, Mathf.RoundToInt(o.height / (float)T));
            bool Inside(int i, int j) => i >= 1 && i <= n && j >= 1 && j <= m;
            // Wall: 장애물 = 위 지형(바위·벽) / Island·Hub: 장애물 = 아래 지형(구멍·흙)
            bool Up(int i, int j) => kind == Kind.Wall ? Inside(i, j) : !Inside(i, j);

            // 칸 i = 0..n, j = -1..m. 꼭짓점 j는 아래로 한 줄 더 (절벽면 자리).
            int lw = (n + 1) * T, lh = (m + 2) * T;
            var local = new Color32[lw * lh];
            DrawGrid(local, lw, lh, 0, 0, n + 1, m + 2, sheet, (i, j) =>
            {
                int jj = j - 1;
                if (Up(i, jj)) return 'u';
                return trans && Up(i, jj + 1) ? 't' : 'l';
            });

            // 배경 지우기: 꽉 찬 배경 타일과 같은 픽셀은 투명으로.
            var bg = kind == Kind.Wall ? sheet.lower : sheet.upper;
            int minX = lw, minY = lh, maxX = -1, maxY = -1;
            for (int y = 0; y < lh; y++)
            for (int x = 0; x < lw; x++)
            {
                int k = y * lw + x;
                if (Same(local[k], bg[(y % T) * T + x % T])) { local[k] = default; continue; }
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (maxX < 0) return;
            int bw = maxX - minX + 1, bh = maxY - minY + 1;

            // 놓을 자리: 가로는 가운데 맞춤. 세로는 벽(바위)이면 그림 아래가 장애물 아래에 닿게(위로 솟아 보이게), 구멍이면 가운데 맞춤.
            int rx0 = w / 2 + o.x, ry0 = h / 2 + o.y;
            int left = Mathf.RoundToInt(rx0 + o.width / 2f - bw / 2f) - minX;
            int bottom = kind == Kind.Wall ? ry0 - 4 - minY : Mathf.RoundToInt(ry0 + o.height / 2f - bh / 2f) - minY;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var c = local[y * lw + x];
                if (c.a == 0) continue;
                int cx = left + x, cy = bottom + y;
                if (cx < 0 || cy < 0 || cx >= w || cy >= h) continue;
                canvas[cy * w + cx] = Blend(canvas[cy * w + cx], c);
            }
        }

        /// <summary>꼭짓점 지형으로 타일을 골라 칸마다 찍는다. 칸 (i, j)의 왼쪽 아래 = (ox + 32i, oy + 32j).</summary>
        static void DrawGrid(Color32[] dst, int dw, int dh, int ox, int oy, int nx, int ny, Sheet sheet, System.Func<int, int, char> vertex)
        {
            var ctx = new char[16];
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                string corners = new string(new[] { vertex(i, j + 1), vertex(i + 1, j + 1), vertex(i, j), vertex(i + 1, j) });
                for (int r = 0; r < 4; r++)
                for (int k = 0; k < 4; k++)
                    ctx[r * 4 + k] = vertex(i - 1 + k, j + 2 - r);
                var tile = Choose(sheet, corners, ctx);
                int x0 = ox + T * i, y0 = oy + T * j;
                for (int ty = 0; ty < T; ty++)
                {
                    int y = y0 + ty;
                    if (y < 0 || y >= dh) continue;
                    for (int tx = 0; tx < T; tx++)
                    {
                        int x = x0 + tx;
                        if (x < 0 || x >= dw) continue;
                        var c = tile.pixels[ty * T + tx];
                        dst[y * dw + x] = c.a == 255 ? c : Blend(dst[y * dw + x], c);
                    }
                }
            }
        }

        /// <summary>모서리가 가장 많이 맞는 타일, 같으면 주변 패턴이 더 맞는 타일 (목록 앞쪽 우선).</summary>
        static Tile Choose(Sheet sheet, string corners, char[] ctx)
        {
            Tile best = sheet.tiles[0];
            int bestScore = int.MinValue;
            foreach (var t in sheet.tiles)
            {
                int s = 0;
                for (int c = 0; c < 4; c++) if (t.corners[c] == corners[c]) s += 100;
                if (t.pattern != null)
                    for (int r = 0; r < 4; r++)
                    for (int k = 0; k < 4; k++)
                    {
                        char p = t.pattern[r][k];
                        if (p == '.') continue;
                        char v = ctx[r * 4 + k] == 'u' ? '1' : ctx[r * 4 + k] == 't' ? '2' : '0';
                        s += p == v ? 1 : -1;
                    }
                if (s > bestScore) { bestScore = s; best = t; }
            }
            return best;
        }

        Sheet LoadSheet(string key, bool hub)
        {
            if (sheets.TryGetValue(key, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>($"MapTheme_TEMP/{key}_tileset_32px_TEMP");
            if (tex == null || !tex.isReadable)
            {
                Debug.LogWarning($"[MapThemeSkin_TEMP] 타일셋을 못 읽었다: {key} (Read/Write 켜져 있어야 함)");
                sheets[key] = null;
                return null;
            }
            var all = tex.GetPixels32();
            int sw = tex.width, sh = tex.height;
            var list = new List<Tile>();
            foreach (var entry in (hub ? HubTiles : TransitionTiles).Split(';'))
            {
                var parts = entry.Split(' ');
                var xy = parts[parts.Length - 1].Split(',');
                int x = int.Parse(xy[0]), yTop = int.Parse(xy[1]);
                var px = new Color32[T * T];
                int y0 = sh - yTop - T; // 시트 좌표(위 기준) → 텍스처 좌표(아래 기준)
                for (int ty = 0; ty < T; ty++)
                for (int tx = 0; tx < T; tx++)
                    px[ty * T + tx] = all[(y0 + ty) * sw + x + tx];
                list.Add(new Tile { corners = parts[0], pattern = parts.Length == 3 ? parts[1].Split('|') : null, pixels = px });
            }
            var sheet = new Sheet { tiles = list.ToArray() };
            sheet.lower = list.Find(t => t.corners == "llll").pixels;
            sheet.upper = list.Find(t => t.corners == "uuuu").pixels;
            sheets[key] = sheet;
            return sheet;
        }

        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

        static Color32 Blend(Color32 dst, Color32 src)
        {
            if (src.a == 255) return src;
            if (src.a == 0) return dst;
            float a = src.a / 255f;
            return new Color32(
                (byte)(src.r * a + dst.r * (1 - a)),
                (byte)(src.g * a + dst.g * (1 - a)),
                (byte)(src.b * a + dst.b * (1 - a)),
                (byte)Mathf.Max(dst.a, src.a));
        }
    }
}
