using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 1단계 회색 상자 방. 한 화면(640×360 픽셀 = 20×11.25 유닛) 크기의 바닥과 벽을 만든다.
    /// 캐릭터 크기(48px·64px)를 NK와 정하고, 해상도별로 흐림 없이 보이는지 확인하는 용도다.
    /// 실제 방(2단계, 타일·문·방 클리어 판정)이 나오면 지운다.
    ///
    /// 그림 파일 없이 코드로 텍스처를 만들고, 만든 오브젝트는 씬·프리팹에 저장하지 않는다(DontSave).
    /// NK는 이 프리팹을 자기 테스트 씬(Assets/_Test/NK/)에 끌어다 놓고 쓰면 된다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class GreyboxRoom_TEMP : MonoBehaviour
    {
        const int PixelsPerUnit = 32;

        [Header("크기 (픽셀)")]
        [Tooltip("방 전체 크기. 640×360 = Pixel Perfect Camera 내부 해상도 = 한 화면.")]
        [SerializeField] Vector2Int roomSizePx = new Vector2Int(640, 360);

        [Tooltip("TEMP: 벽 두께는 기획서에 아직 없다. 타일 크기가 정해지면 맞춘다.")]
        [SerializeField] int wallPx = 32;

        [Tooltip("바닥 격자 한 칸. 32px = 1유닛. 캐릭터 크기를 눈으로 재는 용도.")]
        [SerializeField] int checkerPx = 32;

        [Header("색 (Docs/ArtStyle 팔레트에서 고름)")]
        [SerializeField] Color floorA = Hex(0xC0C1DB);
        [SerializeField] Color floorB = Hex(0xCBCFE0);
        [SerializeField] Color wall = Hex(0x525994);
        [SerializeField] Color wallEdge = Hex(0x151342);

        [Header("그리기 순서")]
        [Tooltip("캐릭터보다 뒤에 그려지도록 아주 낮게.")]
        [SerializeField] int sortingOrder = -1000;

        GameObject generated;
        Texture2D texture;
        Sprite sprite;

        /// <summary>벽 안쪽(걸어 다닐 수 있는 곳)의 크기, 유닛.</summary>
        public Vector2 InnerSize => new Vector2(roomSizePx.x - wallPx * 2, roomSizePx.y - wallPx * 2) / PixelsPerUnit;

        void OnEnable()
        {
            // 프로젝트 창의 프리팹 원본에는 만들지 않는다(씬이나 프리팹 편집 화면에 놓였을 때만).
            if (gameObject.scene.IsValid()) Build();
        }

        void OnDisable() => Clear();

#if UNITY_EDITOR
        void OnValidate()
        {
            roomSizePx = Vector2Int.Max(roomSizePx, new Vector2Int(64, 64));
            wallPx = Mathf.Clamp(wallPx, 0, Mathf.Min(roomSizePx.x, roomSizePx.y) / 2 - 1);
            checkerPx = Mathf.Max(1, checkerPx);
            // OnValidate 안에서는 오브젝트를 만들거나 지울 수 없어서 한 프레임 미룬다.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled && gameObject.scene.IsValid()) Build();
            };
        }
#endif

        void Build()
        {
            Clear();

            texture = new Texture2D(roomSizePx.x, roomSizePx.y, TextureFormat.RGBA32, false)
            {
                name = "GreyboxRoom_TEMP",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(Paint());
            texture.Apply(false, true);

            sprite = Sprite.Create(texture, new Rect(0, 0, roomSizePx.x, roomSizePx.y), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            sprite.name = "GreyboxRoom_TEMP";
            sprite.hideFlags = HideFlags.HideAndDontSave;

            generated = new GameObject("_자동 생성 (저장 안 됨)");
            generated.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            generated.transform.SetParent(transform, false);

            var sr = generated.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            if (wallPx > 0) AddWallColliders(generated);
        }

        Color32[] Paint()
        {
            int w = roomSizePx.x, h = roomSizePx.y;
            var pixels = new Color32[w * h];
            Color32 a = floorA, b = floorB, wl = wall, edge = wallEdge;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool inWall = x < wallPx || x >= w - wallPx || y < wallPx || y >= h - wallPx;
                    bool onEdge = wallPx > 0 && !inWall &&
                                  (x == wallPx || x == w - wallPx - 1 || y == wallPx || y == h - wallPx - 1);
                    Color32 c;
                    if (inWall) c = wl;
                    else if (onEdge) c = edge;
                    else c = ((x - wallPx) / checkerPx + (y - wallPx) / checkerPx) % 2 == 0 ? a : b;
                    pixels[y * w + x] = c;
                }
            }
            return pixels;
        }

        void AddWallColliders(GameObject go)
        {
            float w = roomSizePx.x / (float)PixelsPerUnit;
            float h = roomSizePx.y / (float)PixelsPerUnit;
            float t = wallPx / (float)PixelsPerUnit;
            AddBox(go, new Vector2(0, h / 2 - t / 2), new Vector2(w, t)); // 위
            AddBox(go, new Vector2(0, -h / 2 + t / 2), new Vector2(w, t)); // 아래
            AddBox(go, new Vector2(-w / 2 + t / 2, 0), new Vector2(t, h)); // 왼쪽
            AddBox(go, new Vector2(w / 2 - t / 2, 0), new Vector2(t, h)); // 오른쪽
        }

        static void AddBox(GameObject go, Vector2 offset, Vector2 size)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.offset = offset;
            box.size = size;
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
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);

        void OnDrawGizmos()
        {
            // 선택하지 않아도 방 경계가 보이게.
            Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.6f);
            Gizmos.DrawWireCube(transform.position, (Vector2)roomSizePx / PixelsPerUnit);
        }
    }
}
