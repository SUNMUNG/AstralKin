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

            bool InWall(int x, int y)
            {
                if (!(x >= wall && x < w - wall && y >= wall && y < h - wall)) return !room.InDoorGapPx(x, y); // 문 자리는 바닥
                foreach (var o in obstacles)
                {
                    int ox = w / 2 + o.x, oy = h / 2 + o.y;
                    if (x >= ox && x < ox + o.width && y >= oy && y < oy + o.height) return true;
                }
                return false;
            }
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

            // 층 배치 방은 이웃 방과 붙어 있어서, 벽 두께의 절반(반 칸)까지만 넘치게 칠한다 (이웃의 바닥을 덮지 않게).
            // 방 높이 360픽셀은 11.25칸이라 위쪽은 8픽셀만 넘친다.
            int nx = room.IsFloorRoom ? w / T + 1 : (w + T) / T + 1;
            int ny = room.IsFloorRoom ? Mathf.CeilToInt((h + T / 2f) / T) : (h + T) / T + 1;
            var ctx = new char[16];
            var corners = new char[4];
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
                if (tile != null) map.SetTile(new Vector3Int(i, j, 0), tile);
            }

            PlaceDecor(theme, w, h, InWall);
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

        void PlaceDecor(DungeonTheme theme, int w, int h, Func<int, int, bool> inWall)
        {
            if (theme.decor == null || theme.decor.Length == 0) return;
            float screens = (w * h) / (640f * 360f);
            int count = Mathf.RoundToInt(theme.decorPerScreen * screens);
            ulong id = room.IsSpawned ? room.NetworkObjectId : 0;
            var rng = new System.Random((int)(id * 7919 % int.MaxValue) ^ StableHash(theme.displayName));
            var parent = new GameObject("Decor").transform;
            parent.SetParent(layer.transform, false);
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

            for (int n = 0, tries = 0; n < count && tries < count * 20; tries++)
            {
                var sprite = theme.decor[rng.Next(theme.decor.Length)];
                if (sprite == null) continue;
                int sw = Mathf.CeilToInt(sprite.rect.width), sh = Mathf.CeilToInt(sprite.rect.height);
                int x = rng.Next(T, w - T), y = rng.Next(T, h - T);
                // 발밑 둘레가 모두 바닥이어야 한다 (벽 앞면에 걸치지 않게 한 칸 여유).
                if (inWall(x, y) || inWall(x - sw / 2, y) || inWall(x + sw / 2, y) || inWall(x, y - T / 2) || inWall(x, y + T)) continue;
                bool nearDoor = false;
                foreach (var d in doorSpots) if (Vector2.Distance(d, new Vector2(x, y)) < 3.5f * T) { nearDoor = true; break; }
                if (nearDoor) continue;
                var go = new GameObject(sprite.name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3((x - w / 2f) / T, (y - h / 2f) / T, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.flipX = rng.Next(2) == 0;
                sr.sortingOrder = Mathf.RoundToInt(-go.transform.position.y * T);
                n++;
            }
        }
    }
}
