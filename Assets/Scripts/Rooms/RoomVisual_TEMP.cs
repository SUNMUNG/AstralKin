using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// TEMP: 타일 그림이 나오기 전까지 방 바닥과 벽을 코드로 그린다 (회색 상자).
    /// 만든 오브젝트는 씬·프리팹에 저장하지 않는다(DontSave). 타일맵이 생기면 이 컴포넌트를 빼고 지운다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Room))]
    public class RoomVisual_TEMP : MonoBehaviour
    {
        [SerializeField] int checkerPx = 32;
        [SerializeField] Color floorA = Hex(0xC0C1DB);
        [SerializeField] Color floorB = Hex(0xCBCFE0);
        [SerializeField] Color wall = Hex(0x525994);
        [SerializeField] Color wallEdge = Hex(0x151342);
        [Tooltip("바닥은 맨 아래. 캐릭터 정렬(YSort)이 -y×32라서 위쪽 칸의 방일수록 값이 작아지므로, 바닥은 그보다 훨씬 작게 둔다.")]
        [SerializeField] int sortingOrder = -32000;

        GameObject generated;
        Texture2D texture;
        Sprite sprite;

        void OnEnable()
        {
            if (gameObject.scene.IsValid()) Build();
        }

        void OnDisable() => Clear();

#if UNITY_EDITOR
        void OnValidate()
        {
            checkerPx = Mathf.Max(1, checkerPx);
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled && gameObject.scene.IsValid()) Build();
            };
        }
#endif

        void Build()
        {
            Clear();
            var room = GetComponent<Room>();
            Vector2 size = room.SizeUnits * Room.PixelsPerUnit;
            int w = Mathf.RoundToInt(size.x), h = Mathf.RoundToInt(size.y);
            int wallPx = Mathf.RoundToInt(room.WallUnits * Room.PixelsPerUnit);

            texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "RoomVisual_TEMP",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[w * h];
            Color32 a = floorA, b = floorB, wl = wall, edge = wallEdge;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool inWall = x < wallPx || x >= w - wallPx || y < wallPx || y >= h - wallPx;
                bool onEdge = wallPx > 0 && !inWall &&
                              (x == wallPx || x == w - wallPx - 1 || y == wallPx || y == h - wallPx - 1);
                pixels[y * w + x] = inWall ? wl : onEdge ? edge
                    : ((x - wallPx) / checkerPx + (y - wallPx) / checkerPx) % 2 == 0 ? a : b;
            }
            // 장애물: 벽 색으로 채우고 가장자리는 어둡게
            foreach (var o in room.ObstaclesPx)
            {
                int x0 = w / 2 + o.x, y0 = h / 2 + o.y;
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y0 + o.height); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x0 + o.width); x++)
                {
                    bool edgePx = x == x0 || y == y0 || x == x0 + o.width - 1 || y == y0 + o.height - 1;
                    pixels[y * w + x] = edgePx ? edge : wl;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Room.PixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;

            generated = new GameObject("_바닥·벽 그림 (TEMP, 저장 안 됨)");
            generated.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            generated.transform.SetParent(transform, false);
            var sr = generated.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }

        void Clear()
        {
            DestroySafe(generated);
            DestroySafe(sprite);
            DestroySafe(texture);
            generated = null;
            sprite = null;
            texture = null;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else DestroyImmediate(obj);
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
