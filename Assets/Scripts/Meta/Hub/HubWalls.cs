using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 가장자리와 물(호수·개울)을 못 지나가게 막는 벽을 실행할 때 만든다.
    /// 12/9 NK: "마을 가장자리에 가면 맵 밖으로 나가지고, 호수도 그냥 뚫고 간다."
    /// 원인: 막힌 칸 타일(Hub_Block)은 그림이 없는 타일이라 TilemapCollider2D가 충돌 모양을 만들지 않았다.
    /// 그래서 물가 절반 막기(BoxCollider2D)만 막고, 가장자리 한 칸과 물 속 칸은 그냥 지나갔다.
    /// 여기서는 막힌 칸 타일맵(Grid/Blocking)의 칸을 읽어 가로로 이어진 칸마다 상자 하나씩 붙이고 (합쳐서 한 덩어리로 만든다),
    /// 마을 범위(HubVillage.Bounds) 바깥에 두꺼운 벽을 한 번 더 둘러 어떤 틈으로도 마을 밖에 못 나가게 한다.
    /// 씬은 고치지 않는다. 마을 배치(Hub_Layout.txt)를 바꿔 땅을 다시 칠해도 막힌 칸을 그대로 따라간다.
    /// </summary>
    public class HubWalls : MonoBehaviour
    {
        /// <summary>마을 범위 바깥 벽 두께 (유닛).</summary>
        const float OuterThickness = 4f;

        void Start()
        {
            var village = GetComponent<HubVillage>();
            var blocking = FindBlocking();

            var go = new GameObject("HubWalls (실행 중 생성)");
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.zero;
            go.layer = blocking != null ? blocking.gameObject.layer : 0;
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var composite = go.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons; // 속이 찬 모양 (밀려 들어가도 밖으로 밀어낸다)

            int boxes = 0;
            if (blocking != null) boxes += AddBlockedCells(go, blocking);
            if (village != null) boxes += AddOuterWalls(go, village.Bounds);
            composite.GenerateGeometry();
            Debug.Log($"[HubWalls] 마을 벽 상자 {boxes}개를 만들었다 (막힌 칸 타일맵 {(blocking != null ? "있음" : "없음")}).");
        }

        /// <summary>마을 씬의 막힌 칸 타일맵: TilemapCollider2D가 붙은 타일맵 (HubVillageBuilder의 "Blocking (물·가장자리)").</summary>
        Tilemap FindBlocking()
        {
            foreach (var tc in FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
                if (tc.gameObject.scene == gameObject.scene && tc.TryGetComponent<Tilemap>(out var map)) return map;
            return null;
        }

        /// <summary>막힌 칸을 줄마다 읽어 가로로 이어진 칸을 상자 하나로 붙인다.</summary>
        static int AddBlockedCells(GameObject go, Tilemap map)
        {
            map.CompressBounds();
            var b = map.cellBounds;
            Vector3 cell = map.layoutGrid != null ? map.layoutGrid.cellSize : Vector3.one;
            int count = 0;
            for (int y = b.yMin; y < b.yMax; y++)
            {
                int x = b.xMin;
                while (x < b.xMax)
                {
                    if (!map.HasTile(new Vector3Int(x, y, 0))) { x++; continue; }
                    int start = x;
                    while (x < b.xMax && map.HasTile(new Vector3Int(x, y, 0))) x++;
                    Vector3 min = map.CellToWorld(new Vector3Int(start, y, 0));
                    Vector3 max = map.CellToWorld(new Vector3Int(x, y + 1, 0));
                    AddBox(go, (min + max) / 2f, new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y)));
                    count++;
                }
            }
            return count;
        }

        /// <summary>마을 범위 바로 바깥 네 변에 두꺼운 벽.</summary>
        static int AddOuterWalls(GameObject go, Rect r)
        {
            const float t = OuterThickness;
            AddBox(go, new Vector2(r.center.x, r.yMax + t / 2f), new Vector2(r.width + t * 2f, t));
            AddBox(go, new Vector2(r.center.x, r.yMin - t / 2f), new Vector2(r.width + t * 2f, t));
            AddBox(go, new Vector2(r.xMin - t / 2f, r.center.y), new Vector2(t, r.height));
            AddBox(go, new Vector2(r.xMax + t / 2f, r.center.y), new Vector2(t, r.height));
            return 4;
        }

        static void AddBox(GameObject go, Vector2 center, Vector2 size)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.offset = center - (Vector2)go.transform.position;
            box.compositeOperation = Collider2D.CompositeOperation.Merge;
        }
    }
}
