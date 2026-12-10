using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// TEMP(시험, 공격 가시성 3번): 내 캐릭터 발밑에 정확한 조준 방향을 가리키는 작은 바늘, 마우스 자리에 별 커서.
    /// 몸 그림은 8방향으로 맞춰 그려지지만 판정은 정확한 마우스 방향으로 나간다 (최대 22.5도 차이) → 실제로 칠 방향을 보인다.
    /// 바늘은 매번 픽셀로 다시 그린다 (스프라이트를 돌리면 픽셀이 깨진다). 바닥 바로 위, 캐릭터 아래에 그린다.
    /// AttackReadability.Enabled가 꺼지면 둘 다 숨기고 OS 커서로 돌아간다. 각자 화면에서만 그린다.
    /// </summary>
    public class AimMarker : MonoBehaviour
    {
        const int Size = 64, Mid = 32;
        const int SortingOrder = -30984; // 바닥(-32000~)·예고 장판(-31000)·바닥 이펙트(-30990) 위, 캐릭터(y 정렬) 아래
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Out = new Color32(0x06, 0x07, 0x2c, 255);
        static readonly Color32 Wh = new Color32(0xe6, 0xec, 0xf7, 255);
        static readonly Color32 Sky = new Color32(0x92, 0xcb, 0xf6, 255);
        static readonly Color32 Cy = new Color32(0x92, 0xe8, 0xfa, 255);
        static readonly Color32 Dim = new Color32(0x52, 0x59, 0x94, 255);

        static AimMarker instance;
        SpriteRenderer sr;
        Texture2D tex;
        readonly Color32[] px = new Color32[Size * Size];
        readonly bool[] solid = new bool[Size * Size];
        int drawnAngle = int.MinValue;
        Texture2D cursorTex;
        int cursorScale;
        bool cursorSet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("AimMarker (TEMP)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AimMarker>();
        }

        void Awake()
        {
            tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "AimMarker" };
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            sr.sortingOrder = SortingOrder;
            sr.enabled = false;
        }

        void OnDestroy()
        {
            if (cursorSet) Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        void LateUpdate()
        {
            var m = PlayerMotor.Local;
            bool on = AttackReadability.Enabled && m != null && !m.IsRemote && m.isActiveAndEnabled;
            SetCursor(on);
            bool needle = on && m.InputEnabled && !m.IsDowned;
            sr.enabled = needle;
            if (!needle) return;
            // 발 위치에 픽셀 단위로 맞춘다
            Vector3 p = m.transform.position;
            transform.position = new Vector3(Mathf.Round(p.x * 32f) / 32f, Mathf.Round(p.y * 32f) / 32f, 0f);
            Vector2 aim = m.Aim;
            int deg = Mathf.RoundToInt(Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
            if (deg != drawnAngle) { drawnAngle = deg; Draw(deg); }
        }

        void Put(float x, float y, Color32 c)
        {
            int ix = Mathf.FloorToInt(Mid + x), iy = Mathf.FloorToInt(Mid + y);
            if (ix < 1 || iy < 1 || ix >= Size - 1 || iy >= Size - 1) return;
            px[iy * Size + ix] = c;
            solid[iy * Size + ix] = true;
        }

        // 바늘: 발에서 11~15px 점선, 17~21px에 끝이 뾰족한 갈매기 표시 (텍스처는 y가 위쪽).
        void Draw(int deg)
        {
            for (int i = 0; i < px.Length; i++) { px[i] = Clear; solid[i] = false; }
            float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad);
            Vector2 Pt(float along, float side) => new Vector2(c * along - s * side, s * along + c * side);
            for (int r = 11; r <= 15; r += 2) { var q = Pt(r, 0f); Put(q.x, q.y, r == 15 ? Sky : Dim); }
            for (float t = 0f; t <= 4.01f; t += 0.5f)
            {
                var a = Pt(21f - t, t); var b = Pt(21f - t, -t);
                Color32 col = t < 1.5f ? Wh : t < 3f ? Cy : Sky;
                Put(a.x, a.y, col); Put(b.x, b.y, col);
            }
            var tip = Pt(21.5f, 0f); Put(tip.x, tip.y, Wh);
            // 어두운 테두리 (4방향)
            for (int y = 1; y < Size - 1; y++)
                for (int x = 1; x < Size - 1; x++)
                {
                    int i = y * Size + x;
                    if (solid[i]) continue;
                    if (solid[i - 1] || solid[i + 1] || solid[i - Size] || solid[i + Size]) px[i] = Out;
                }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        // 별 커서: 가운데 점 + 네 갈래 (가운데는 1px 비워 정확한 자리가 보이게), 어두운 테두리. 화면 크기에 맞춰 정수배로 키운다.
        void SetCursor(bool on)
        {
            if (!on)
            {
                if (cursorSet) { Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); cursorSet = false; }
                return;
            }
            int scale = Mathf.Clamp(Mathf.FloorToInt(Screen.height / 360f * 0.75f), 1, 4);
            if (cursorSet && scale == cursorScale) return;
            cursorScale = scale;
            const int n = 13, h = 6;
            var shape = new Color32[n * n];
            var on1 = new bool[n * n];
            void S(int x, int y, Color32 col) { shape[(h + y) * n + (h + x)] = col; on1[(h + y) * n + (h + x)] = true; }
            S(0, 0, Wh);
            for (int r = 2; r <= 5; r++)
            {
                Color32 col = r <= 3 ? Wh : r == 4 ? Cy : Sky;
                S(r, 0, col); S(-r, 0, col); S(0, r, col); S(0, -r, col);
            }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (on1[i]) continue;
                    bool near = (x > 0 && on1[i - 1]) || (x < n - 1 && on1[i + 1]) || (y > 0 && on1[i - n]) || (y < n - 1 && on1[i + n]);
                    shape[i] = near ? Out : Clear;
                }
            int w = n * scale;
            if (cursorTex == null || cursorTex.width != w)
            {
                if (cursorTex != null) Destroy(cursorTex);
                cursorTex = new Texture2D(w, w, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "StarCursor" };
            }
            var big = new Color32[w * w];
            for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                    big[y * w + x] = shape[(y / scale) * n + (x / scale)];
            cursorTex.SetPixels32(big);
            cursorTex.Apply(false);
            float hot = h * scale + scale * 0.5f;
            Cursor.SetCursor(cursorTex, new Vector2(hot, hot), CursorMode.Auto);
            cursorSet = true;
        }
    }
}
