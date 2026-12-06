using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 쓰러짐 "별 남기기"(12/5 확정 시안 A)와 부활 연출을 SH 시험 씬에서 보여 준다. 웹 목업(star_remnant.html)의 계산을 그대로 옮겼다.
    /// - 쓰러짐: 0.16초 동안 무너지는 그림 2장, 그 뒤 몸이 바깥부터 밝은 별빛 색으로 바뀌며 0.5초에 걸쳐 흩어지고,
    ///   흩어진 점의 20%가 가슴 자리로 모여 작은 별 하나가 된다. 별은 천천히 깜빡이고 점 3개가 그 둘레를 돈다.
    /// - 부활: 0.65초. 고리가 퍼지고, 별빛이 모여 몸이 가운데부터 돌아온다 (그때의 대기·달리기 그림 위에 그대로 입힌다).
    /// 그림 파일은 남동쪽 무너지는 그림 3장뿐이다. 다른 방향은 그 방향의 피격 그림 2장을 무너지는 그림 대신 쓴다.
    /// 쓰러짐·부활 규칙(판정, F로 일으키기, 게이지)은 그대로이고 몸 그림만 바꾼다. 발밑 고리와 게이지는 원래 있던 쓰러짐 표시(DownedIndicator)가 그린다.
    /// 목업의 발밑 점 고리는 그 표시와 겹쳐서 넣지 않았다. 최종 연출이 정해지면 이 파일은 지운다.
    /// </summary>
    [DefaultExecutionOrder(60)] // 다른 TEMP 컴포넌트가 몸 그림을 정한 뒤, 플레이어 표시(10000)보다는 먼저
    public class StarChildDownFx_TEMP : MonoBehaviour
    {
        const int W = 80;
        const float PPU = 32f;
        const float ReviveLength = 0.65f; // TEMP(미정이라 임시값)

        static readonly Color32 Cw = Hex(0xf6fdfd), Cc = Hex(0x92e8fa), Cs = Hex(0x7bbdf2), Cd = Hex(0x4fa5cc), Cg = Hex(0xf2d768);
        static Color32 Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        struct Px { public int x, y; public Color32 col, lt; public float n, n2, k, life, pc; public bool sp; }
        class Prep { public Px[] px; public int cx, cy; public Vector2 pivot; }

        enum State { None, Down, Revive }

        PlayerHealth health;
        DirectionalSpriteAnimator animator;
        CharacterAnimSet baseSet;
        SpriteRenderer body, fx;
        Sprite[] collapseSE;
        readonly Dictionary<Sprite, Prep> preps = new Dictionary<Sprite, Prep>();
        readonly Dictionary<int, Sprite> outSprites = new Dictionary<int, Sprite>();
        readonly List<Object> made = new List<Object>();
        Texture2D tex;
        Color32[] buf;

        State state;
        float t0;
        bool flip, active;
        Prep lead1, lead2, pose;

        public void Init(PlayerHealth h, DirectionalSpriteAnimator a, CharacterAnimSet emptyHandSet)
        {
            health = h; animator = a; baseSet = emptyHandSet;
            body = a != null ? a.GetComponentInChildren<SpriteRenderer>() : null;
            if (health == null || body == null || baseSet == null) { enabled = false; return; }

            var sheet = Resources.Load<Texture2D>("SkillFx_TEMP/fx_down_se_TEMP");
            var seIdle = baseSet.Find(PlayerAction.Idle);
            var se = seIdle != null ? seIdle.Get(Dir5.SE) : null;
            if (sheet != null && se != null && se.Length > 0 && se[0] != null)
            {
                collapseSE = new Sprite[3];
                // 대기 그림이 80x80보다 작으면(지금 남동은 76x76, 80x80 가운데를 자른 것) 잘린 만큼 기준점을 옮긴다. 안 하면 무너지는 그림이 2px 뜨고 2px 오른쪽으로 밀린다.
                var pv = new Vector2((se[0].pivot.x + (W - se[0].rect.width) * 0.5f) / W, (se[0].pivot.y + (W - se[0].rect.height) * 0.5f) / W);
                for (int i = 0; i < 3; i++)
                {
                    collapseSE[i] = Sprite.Create(sheet, new Rect(i * W, 0, W, W), pv, PPU, 0, SpriteMeshType.FullRect);
                    collapseSE[i].hideFlags = HideFlags.HideAndDontSave;
                    made.Add(collapseSE[i]);
                }
            }

            tex = new Texture2D(W, W, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            buf = new Color32[W * W];
            made.Add(tex);
            var go = new GameObject("DownFx_TEMP");
            go.transform.SetParent(body.transform, false);
            fx = go.AddComponent<SpriteRenderer>();
            fx.enabled = false;

            health.Downed += OnDowned;
            health.Revived += OnRevived;
        }

        void OnDestroy()
        {
            if (health != null) { health.Downed -= OnDowned; health.Revived -= OnRevived; }
            if (fx != null) Destroy(fx.gameObject);
            foreach (var o in made) if (o != null) Destroy(o);
        }

        void Update()
        {
            // Q를 쓰는 동안에는 그림 묶음이 잠깐 바뀌므로 직전 상태를 그대로 둔다.
            if (animator != null && animator.Current != PlayerAction.SkillQ) active = animator.AnimSet == baseSet;
        }

        void OnDowned()
        {
            state = State.None;
            if (!active || animator == null) return;
            var d = Facing.ToDir5(animator.LastFacing, out flip);
            Sprite s1 = null, s2 = null, s3 = null;
            if (d == Dir5.SE && collapseSE != null) { s1 = collapseSE[0]; s2 = collapseSE[1]; s3 = collapseSE[2]; }
            else
            {
                // 무너지는 그림이 없는 방향: 그 방향의 피격 그림(없으면 대기 그림)으로 대신한다.
                var clip = baseSet.Find(PlayerAction.Hurt) ?? baseSet.Find(PlayerAction.Idle);
                var fr = clip != null ? clip.Get(d) : null;
                if (fr != null && fr.Length > 0)
                {
                    s1 = fr[Mathf.Min(1, fr.Length - 1)];
                    s2 = s3 = fr[Mathf.Min(3, fr.Length - 1)];
                }
            }
            lead1 = Get(s1); lead2 = Get(s2); pose = Get(s3);
            if (lead1 == null || lead2 == null || pose == null) return; // 그림을 읽을 수 없으면 예전처럼 둔다
            state = State.Down;
            t0 = Time.time;
        }

        void OnRevived()
        {
            if (state != State.Down) { state = State.None; return; }
            state = State.Revive;
            t0 = Time.time;
        }

        void LateUpdate()
        {
            if (fx == null || body == null) return;
            if (state == State.Revive && Time.time - t0 >= ReviveLength) state = State.None;
            if (state == State.None) { if (fx.enabled) fx.enabled = false; return; }

            Prep p = pose;
            if (state == State.Revive)
            {
                // 일어난 뒤에는 바로 움직일 수 있으므로, 그 순간의 몸 그림(대기·달리기)에 그대로 입힌다.
                p = Get(body.sprite);
                flip = body.flipX;
                if (p == null) { fx.enabled = false; return; }
            }
            System.Array.Clear(buf, 0, buf.Length);
            if (state == State.Down) RenderDown(Time.time);
            else RenderRevive(Time.time, p);
            tex.SetPixels32(buf);
            tex.Apply(false);

            body.sprite = null; // 몸은 이 판이 대신 그린다 (다음 프레임에 애니메이터가 다시 넣는다)
            fx.sprite = Out(p.pivot);
            fx.flipX = flip;
            fx.sortingLayerID = body.sortingLayerID;
            fx.sortingOrder = body.sortingOrder;
            fx.enabled = true;
        }

        // ---- 목업(star_remnant.html)의 계산 ----
        static float Cl(float v) => Mathf.Clamp01(v);
        static int Rd(float v) => Mathf.FloorToInt(v + 0.5f);

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = (x * 374761393) ^ (y * 668265263) ^ (s * 982451653);
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (float)((uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0);
            }
        }

        static Color32 Tone(float l) => l < 45f ? Cd : l < 115f ? Cs : l < 185f ? Cc : Cw;
        static Color32 PCol(float pc) => pc < 0.08f ? Cg : pc < 0.45f ? Cw : pc < 0.8f ? Cc : Cs;

        void Put(float fx0, float fy0, Color32 c)
        {
            int x = Rd(fx0), y = Rd(fy0);
            if (x < 0 || y < 0 || x >= W || y >= W) return;
            buf[(W - 1 - y) * W + x] = c;
        }

        void Star(int cx, int cy, int arm)
        {
            if (arm < 0) return;
            for (int i = -arm; i <= arm; i++)
            {
                int a = Mathf.Abs(i);
                var c = a <= 1 ? Cw : a == 2 ? Cc : Cs;
                Put(cx + i, cy, c);
                Put(cx, cy + i, c);
            }
            if (arm >= 2) for (int i = 0; i < 4; i++) Put(cx + (i % 2 == 0 ? 1 : -1), cy + (i < 2 ? 1 : -1), arm >= 3 ? Cg : Cc);
            if (arm >= 5) for (int i = 0; i < 4; i++) Put(cx + (i % 2 == 0 ? 2 : -2), cy + (i < 2 ? 2 : -2), Cc);
        }

        void DrawAll(Prep p)
        {
            foreach (var e in p.px) Put(e.x, e.y, e.col);
        }

        void RenderDown(float t)
        {
            float td = t - t0;
            if (td < 0.08f) { DrawAll(lead1); return; }
            if (td < 0.16f) { DrawAll(lead2); return; }
            var P = pose;
            int cx = P.cx, sy = P.cy - 2 + Rd(Mathf.Sin(t * 2.6f));
            float q = Cl((td - 0.16f) / 0.16f), p = Cl((td - 0.24f) / 0.5f);
            // 몸: 가운데에서 먼 점부터 사라지고, 사라지기 전에 밝은 별빛 색으로 바뀐다.
            if (p < 1f)
                foreach (var e in P.px)
                    if (p < 1f - e.k) Put(e.x, e.y, q > e.n ? e.lt : e.col);
            // 흩어진 점의 일부가 가슴 자리로 날아가 모인다.
            foreach (var e in P.px)
            {
                if (!e.sp) continue;
                float age = td - (0.24f + 0.5f * (1f - e.k));
                if (age < 0f || age >= e.life) continue;
                float u = age / e.life, m = u * u;
                Put(e.x + (cx - e.x) * m + (e.n2 - 0.5f) * 8f * u * (1f - u), e.y + (sy - e.y) * m - 14f * u * (1f - u), PCol(e.pc));
            }
            if (td <= 0.5f) return;
            // 남은 별: 0.3초에 걸쳐 커지고, 그 뒤 가끔 한 칸 더 커지며 깜빡인다. 다 커지면 점 3개가 둘레를 돈다.
            float g = Cl((td - 0.5f) / 0.3f);
            int arm = Mathf.FloorToInt(g * 3f) + (td > 0.9f && Mathf.Sin(t * 5.2f) > 0.55f ? 1 : 0);
            Orbit(t, g, cx, sy, false);
            Star(cx, sy, arm);
            Orbit(t, g, cx, sy, true);
        }

        void Orbit(float t, float g, int cx, int sy, bool front)
        {
            if (g < 1f) return;
            for (int i = 0; i < 3; i++)
            {
                float a = t * 1.6f + i * 2.094f, sn = Mathf.Sin(a);
                if (sn >= 0f == front) Put(cx + 8f * Mathf.Cos(a), sy + 3f * sn, front ? Cc : Cs);
            }
        }

        void RenderRevive(float t, Prep P)
        {
            float tr = t - t0;
            int cx = P.cx, cy = P.cy - 2;
            float a = Cl((tr - 0.05f) / 0.4f), c = Cl((tr - 0.42f) / 0.2f);
            if (tr < 0.32f)
            {
                float r = 5f + tr * 46f;
                for (int i = 0; i < 22; i++)
                {
                    float an = i / 22f * 6.283f + tr * 3f;
                    Put(cx + r * Mathf.Cos(an), cy + r * 0.8f * Mathf.Sin(an), tr < 0.16f ? Cw : Cs);
                }
            }
            // 몸: 가운데부터 별빛 색으로 돌아오고, 끝에 원래 색으로 바뀐다.
            foreach (var e in P.px)
                if (a > e.k) Put(e.x, e.y, c > e.n ? e.col : e.lt);
            foreach (var e in P.px)
            {
                if (!e.sp) continue;
                float ta = 0.05f + 0.4f * e.k, span = e.life * 0.7f, age = tr - (ta - span);
                if (age < 0f || tr >= ta) continue;
                float u = Cl(age / span), m = 1f - (1f - u) * (1f - u);
                Put(cx + (e.x - cx) * m, cy + (e.y - cy) * m - 8f * u * (1f - u), PCol(e.pc));
            }
            Star(cx, cy, tr < 0.1f ? 5 : Rd(3f * (1f - a)));
        }

        /// <summary>
        /// 몸 그림 한 장의 점 목록을 만든다 (한 번 만들어 두고 다시 쓴다). 80x80보다 크거나 읽을 수 없는 그림이면 null.
        /// 80x80보다 작은 그림(지금 남동 대기·달리기는 76x76)은 80x80 판 가운데에 놓고 기준점도 그만큼 옮긴다.
        /// 예전에는 80x80만 받아서, 남동·남서를 보고 일어나면 부활 연출 없이 그냥 일어났다.
        /// </summary>
        Prep Get(Sprite s)
        {
            if (s == null) return null;
            if (preps.TryGetValue(s, out var done)) return done;
            Prep result = null;
            var t = s.texture;
            var rc = s.rect;
            int rw = Mathf.RoundToInt(rc.width), rh = Mathf.RoundToInt(rc.height);
            if (t != null && t.isReadable && !s.packed && rw <= W && rh <= W)
            {
                try
                {
                    var src = t.GetPixels32();
                    int x0 = Mathf.RoundToInt(rc.x), y0 = Mathf.RoundToInt(rc.y), tw = t.width;
                    int ol = (W - rw) / 2, ob = (W - rh) / 2;      // 판 안에서 그림 왼쪽·아래 여백
                    var pivot = new Vector2(s.pivot.x + ol, s.pivot.y + ob);
                    int cx = Mathf.RoundToInt(pivot.x), cy = Mathf.RoundToInt(W - pivot.y) + 1; // 가슴 자리 (화면 방식 좌표: 위가 0)
                    var list = new List<Px>(1600);
                    float dm = 0.0001f;
                    for (int ry = 0; ry < rh; ry++)
                        for (int rx = 0; rx < rw; rx++)
                        {
                            Color32 c = src[(y0 + rh - 1 - ry) * tw + x0 + rx];
                            if (c.a == 0) continue;
                            int x = rx + ol, y = ry + (W - rh - ob);
                            c.a = 255;
                            float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                            if (dist > dm) dm = dist;
                            list.Add(new Px
                            {
                                x = x, y = y, col = c, lt = Tone(0.3f * c.r + 0.59f * c.g + 0.11f * c.b),
                                n = Hash(x, y, 1), n2 = Hash(x, y, 2), k = dist, sp = Hash(x, y, 3) < 0.2f,
                                life = 0.3f + 0.3f * Hash(x, y, 4), pc = Hash(x, y, 5)
                            });
                        }
                    var px = list.ToArray();
                    for (int i = 0; i < px.Length; i++) px[i].k = 0.65f * (px[i].k / dm) + 0.35f * px[i].n;
                    result = new Prep { px = px, cx = cx, cy = cy, pivot = pivot };
                }
                catch (System.Exception) { result = null; }
            }
            if (result == null) Debug.LogWarning("[StarChildDownFx_TEMP] 몸 그림을 읽을 수 없어 이 장은 연출 없이 둔다: " + s.name);
            preps[s] = result;
            return result;
        }

        /// <summary>이 판을 몸 그림과 같은 기준점으로 그릴 스프라이트 (기준점마다 하나).</summary>
        Sprite Out(Vector2 pivotPx)
        {
            int key = Mathf.RoundToInt(pivotPx.x * 100f) * 100000 + Mathf.RoundToInt(pivotPx.y * 100f);
            if (outSprites.TryGetValue(key, out var s) && s != null) return s;
            s = Sprite.Create(tex, new Rect(0, 0, W, W), new Vector2(pivotPx.x / W, pivotPx.y / W), PPU, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            made.Add(s);
            outSprites[key] = s;
            return s;
        }
    }
}
