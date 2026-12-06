using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방 안을 떠다니는 작은 빛 입자 (1맵 반딧불 등, SH 12/6). 그림일 뿐이라 네트워크로 맞추지 않는다.
    /// 입자마다 천천히 떠돌고, 깜빡이듯 밝아졌다 어두워진다. 바람이 있으면 그 방향으로 흘러가다 반대편에서 다시 나온다.
    /// </summary>
    public class AmbientMotes : MonoBehaviour
    {
        const int T = Room.PixelsPerUnit;
        static Sprite moteSprite;

        Transform[] motes;
        SpriteRenderer[] renderers;
        Vector2[] basePos;
        float[] phase, speed;
        Vector2 half, wind;
        float drift;
        Color color;

        public static void Spawn(Transform parent, DungeonTheme theme, int w, int h, int seed)
        {
            if (theme == null || theme.motesPerScreen <= 0f || theme.moteColor.a <= 0f) return;
            int count = Mathf.RoundToInt(theme.motesPerScreen * (w * h) / (640f * 360f));
            if (count <= 0) return;
            var go = new GameObject("Motes");
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<AmbientMotes>();
            m.Init(theme, w, h, count, seed);
        }

        static Sprite MoteSprite()
        {
            if (moteSprite != null) return moteSprite;
            // 5x5: 가운데 1픽셀이 가장 밝고 둘레로 갈수록 옅어지는 점
            var tex = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[25];
            for (int y = 0; y < 5; y++)
            for (int x = 0; x < 5; x++)
            {
                int d = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                byte a = d == 0 ? (byte)255 : d == 1 ? (byte)150 : d == 2 ? (byte)50 : (byte)0;
                px[y * 5 + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            moteSprite = Sprite.Create(tex, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), T);
            moteSprite.name = "Mote (runtime)";
            return moteSprite;
        }

        void Init(DungeonTheme theme, int w, int h, int count, int seed)
        {
            var rng = new System.Random(seed ^ 0x3c1d);
            half = new Vector2(w / 2f / T - 1.2f, h / 2f / T - 1.2f);
            wind = theme.moteWind;
            drift = theme.moteDrift;
            color = theme.moteColor;
            motes = new Transform[count];
            renderers = new SpriteRenderer[count];
            basePos = new Vector2[count];
            phase = new float[count];
            speed = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Mote");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = MoteSprite();
                sr.sortingOrder = 30000; // 공중에 떠 있으니 캐릭터·소품 위
                motes[i] = go.transform;
                renderers[i] = sr;
                basePos[i] = new Vector2((float)(rng.NextDouble() * 2 - 1) * half.x, (float)(rng.NextDouble() * 2 - 1) * half.y);
                phase[i] = (float)rng.NextDouble() * 100f;
                speed[i] = 0.6f + (float)rng.NextDouble() * 0.8f;
            }
        }

        void Update()
        {
            if (motes == null) return;
            float t = Time.time;
            for (int i = 0; i < motes.Length; i++)
            {
                float p = phase[i], s = speed[i];
                // 떠돌기: 펄린 노이즈로 부드럽게
                float nx = (Mathf.PerlinNoise(p, t * 0.15f * s) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(p + 31.7f, t * 0.15f * s) - 0.5f) * 2f;
                Vector2 pos = basePos[i] + new Vector2(nx, ny) * drift * 6f + wind * t * s;
                // 바람에 흘러가면 방 안으로 감아 돌린다
                if (wind != Vector2.zero)
                {
                    pos.x = Mathf.Repeat(pos.x + half.x, half.x * 2f) - half.x;
                    pos.y = Mathf.Repeat(pos.y + half.y, half.y * 2f) - half.y;
                }
                // 1픽셀 칸에 맞춰 그린다 (픽셀 아트가 번지지 않게)
                pos.x = Mathf.Round(pos.x * T) / T;
                pos.y = Mathf.Round(pos.y * T) / T;
                motes[i].localPosition = pos;
                float blink = Mathf.Clamp01(Mathf.Sin(t * 1.3f * s + p) * 0.6f + 0.5f);
                var c = color;
                c.a *= blink;
                renderers[i].color = c;
            }
        }
    }
}
