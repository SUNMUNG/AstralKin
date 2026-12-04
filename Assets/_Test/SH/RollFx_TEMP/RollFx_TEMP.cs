using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 맨손 구르기 시험 이펙트. 그림 파일 없이 코드로 1px 도트를 찍는다 (CLAUDE.md 1-2 임시 도트).
    /// 최종 이펙트가 나오면 이 폴더째 지운다. NK 코드와 Assets/Scripts/Vfx는 건드리지 않는다.
    /// - A: 출발·착지 별가루 (발밑에 점 몇 개가 퍼지며 팔레트 3단계로 어두워지다 사라짐)
    ///      + 혜성 꼬리 (몸이 공처럼 말린 2~5번 장 동안 공 뒤로 하늘색 짧은 선 3개, 0.1초에 사라짐)
    /// - B: A + 무적 테두리 (대시 무적 시간 동안 몸 바깥 1px을 하늘색으로)
    /// F4로 끔 / A / B를 바꾼다. 색은 모두 Docs/ArtStyle/astralkin_core41_palette.hex, 반투명 픽셀 없음, 32 PPU 격자에 맞춤.
    /// </summary>
    public class RollFx_TEMP : MonoBehaviour
    {
        public static int Mode = 1; // 0 끔, 1 A, 2 B
        static readonly string[] ModeNames = { "끔", "A 별가루+꼬리", "B A+무적 테두리" };

        const float PPU = 32f;
        const float FootPx = -24f; // 맨손 그림 기준점에서 발끝까지 (5방향 모두 같음)
        const float BallPx = -9f;  // 공처럼 말린 2~5번 장의 몸 가운데
        const int RollFrames = 9;

        static Color32 C(uint h) => new Color32((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);
        static readonly Color32[] DustPal = { C(0xf6fdfd), C(0xc0c1db), C(0x7073c7) };
        static readonly Color32[] TailPal = { C(0x92e8fa), C(0x4fa5cc), C(0x264969) };
        static readonly Color32 RimColor = C(0x92e8fa);

        class Dot
        {
            public SpriteRenderer r;
            public Vector2 pos, vel;
            public float born, life;
            public Color32[] pal;
            public int orderOffset;
            public bool alive;
        }

        PlayerMotor motor;
        SpriteRenderer body;
        Transform root;
        readonly List<Dot> dots = new List<Dot>();
        SpriteRenderer[] rim;
        static Sprite pixel;
        static Material fillMat;

        float dashStart = -10f, dashLen = 0.4f, invulLen = 0.2f;
        Vector2 dashDir = Vector2.right;
        bool landed;
        float nextTail;
        GUIStyle style;

        public void Init(PlayerMotor m, DirectionalSpriteAnimator anim)
        {
            motor = m;
            body = anim != null ? anim.GetComponentInChildren<SpriteRenderer>() : null;
            motor.Dashed += OnDashed;
            root = new GameObject("RollFx_TEMP dots").transform;
            if (pixel == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0f), PPU);
                pixel.hideFlags = HideFlags.DontSave;
            }
        }

        void OnDestroy()
        {
            if (motor != null) motor.Dashed -= OnDashed;
            if (root != null) Destroy(root.gameObject);
        }

        void OnDashed(Vector2 dir)
        {
            dashStart = Time.time;
            dashDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            if (motor.Config != null)
            {
                dashLen = Mathf.Max(0.05f, motor.Config.dashDuration);
                invulLen = motor.Config.dashInvulnerable;
            }
            landed = false;
            nextTail = 0f;
            if (Mode > 0 && body != null) Puff(Foot(), -dashDir, 10, true);
        }

        Vector2 BodyPos => body != null ? (Vector2)body.transform.position : (Vector2)transform.position;
        Vector2 Foot() => BodyPos + new Vector2(0f, FootPx / PPU);
        static Vector2 Perp(Vector2 d) => new Vector2(-d.y, d.x);
        static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU);

        /// <summary>발밑 별가루: away 쪽으로 조금, 양옆으로 퍼진다. 바닥의 주황 별 무늬와 헷갈리지 않게 흰색·연보라만 쓴다.</summary>
        void Puff(Vector2 at, Vector2 away, int count, bool takeoff)
        {
            Vector2 side = Perp(away);
            for (int i = 0; i < count; i++)
            {
                float s = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.4f, 1f);
                Vector2 v = side * s * Random.Range(36f, 60f) + away * Random.Range(takeoff ? 10f : -6f, takeoff ? 30f : 10f) + Vector2.up * Random.Range(4f, 16f);
                Vector2 p = at + side * s * Random.Range(1f, 4f) / PPU + new Vector2(0f, Random.Range(-1, 2) / PPU);
                Spawn(p, v / PPU, Random.Range(0.18f, 0.24f), DustPal, i < 4 ? 2 : 1, 1);
            }
        }

        /// <summary>혜성 꼬리: 공 뒤로 dashDir 반대쪽 짧은 선 3개 (가운데 6px, 양옆 4px).</summary>
        void Tail()
        {
            Vector2 back = -dashDir, side = Perp(dashDir);
            Vector2 c = BodyPos + new Vector2(0f, BallPx / PPU) + back * (7f / PPU);
            for (int line = -1; line <= 1; line++)
            {
                int len = line == 0 ? 6 : 4;
                Vector2 start = c + side * (line * 3f / PPU) + back * (Mathf.Abs(line) * 2f / PPU);
                for (int k = 0; k < len; k++)
                    Spawn(start + back * (k / PPU), Vector2.zero, 0.1f, TailPal, 1, -2, k >= len - 1 ? 1 : 0);
            }
        }

        void Spawn(Vector2 pos, Vector2 vel, float life, Color32[] pal, int size, int orderOffset, int startStep = 0)
        {
            Dot d = null;
            foreach (var x in dots) if (!x.alive) { d = x; break; }
            if (d == null)
            {
                var go = new GameObject("dot");
                go.transform.SetParent(root, false);
                d = new Dot { r = go.AddComponent<SpriteRenderer>() };
                d.r.sprite = pixel;
                dots.Add(d);
            }
            d.alive = true;
            d.pos = pos;
            d.vel = vel;
            d.life = life;
            d.born = Time.time - life * startStep / 3f;
            d.pal = pal;
            d.orderOffset = orderOffset;
            d.r.transform.localScale = new Vector3(size, size, 1f);
            d.r.enabled = true;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f4Key.wasPressedThisFrame) Mode = (Mode + 1) % 3;

            float t = Time.time - dashStart;
            if (Mode > 0 && body != null && t >= 0f && t <= dashLen + 0.05f)
            {
                int frame = Mathf.FloorToInt(t / dashLen * RollFrames);
                if (frame >= 2 && frame <= 5 && Time.time >= nextTail)
                {
                    nextTail = Time.time + 1f / 30f;
                    Tail();
                }
                if (!landed && frame >= 7)
                {
                    landed = true;
                    Puff(Foot(), dashDir, 8, false);
                }
            }
        }

        void LateUpdate()
        {
            float now = Time.time;
            foreach (var d in dots)
            {
                if (!d.alive) continue;
                float age = now - d.born;
                int step = Mathf.FloorToInt(age / d.life * 3f);
                if (step >= 3 || Mode == 0)
                {
                    d.alive = false;
                    d.r.enabled = false;
                    continue;
                }
                d.pos += d.vel * Time.deltaTime;
                d.r.transform.position = Snap(d.pos);
                d.r.color = d.pal[step];
                if (body != null)
                {
                    d.r.sortingLayerID = body.sortingLayerID;
                    d.r.sortingOrder = body.sortingOrder + d.orderOffset;
                }
            }
            UpdateRim(now - dashStart);
        }

        /// <summary>B: 무적 시간 동안 몸 모양을 1px씩 네 방향으로 밀어 하늘색으로 몸 뒤에 깐다.</summary>
        void UpdateRim(float t)
        {
            bool on = Mode == 2 && body != null && t >= 0f && t < invulLen;
            if (rim == null)
            {
                if (!on) return;
                if (fillMat == null)
                {
                    var sh = Shader.Find("AstralKin/Test/RollFxFill_TEMP");
                    if (sh == null) return;
                    fillMat = new Material(sh) { name = "RollFxFill_TEMP", hideFlags = HideFlags.DontSave };
                }
                rim = new SpriteRenderer[4];
                Vector2[] off = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
                for (int i = 0; i < 4; i++)
                {
                    var go = new GameObject("rim");
                    go.transform.SetParent(body.transform, false);
                    var s = body.transform.lossyScale;
                    go.transform.localPosition = new Vector3(off[i].x / PPU / Mathf.Max(0.0001f, s.x), off[i].y / PPU / Mathf.Max(0.0001f, s.y), 0f);
                    rim[i] = go.AddComponent<SpriteRenderer>();
                    rim[i].sharedMaterial = fillMat;
                    rim[i].color = RimColor;
                }
            }
            foreach (var r in rim)
            {
                r.enabled = on;
                if (!on) continue;
                r.sprite = body.sprite;
                r.flipX = body.flipX;
                r.sortingLayerID = body.sortingLayerID;
                r.sortingOrder = body.sortingOrder - 1;
            }
        }

        void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            GUI.Label(new Rect(12f, Screen.height - 66f, 600f, 22f), $"[F4] 구르기 이펙트 (TEMP): {ModeNames[Mode]}", style);
        }
    }
}
