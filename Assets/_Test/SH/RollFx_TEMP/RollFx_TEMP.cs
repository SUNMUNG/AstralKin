using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 맨손 구르기 시험 이펙트. 그림 파일 없이 코드로 1px 도트를 찍는다 (CLAUDE.md 1-2 임시 도트).
    /// 최종 이펙트가 나오면 이 폴더째 지운다. NK 코드와 Assets/Scripts/Vfx는 건드리지 않는다.
    /// - 출발·착지 별가루: 발밑에 점 몇 개가 퍼지며 팔레트 3단계로 어두워지다 사라짐
    /// - 무적 테두리: 대시 무적 시간 동안 몸 바깥 1px 밝은 하늘색 + 그 바깥 1px 어두운 하늘색 (2px 밝은 띠보다 살짝만 두껍게)
    /// 혜성 꼬리 등 나머지 이펙트는 나중에 정한다 (SH 결정 2026-12-04). F4로 끔 / 켬을 바꾼다. 색은 모두 Docs/ArtStyle/astralkin_core41_palette.hex, 반투명 픽셀 없음, 32 PPU 격자에 맞춤.
    /// </summary>
    public class RollFx_TEMP : MonoBehaviour
    {
        public static int Mode = 1; // 0 끔, 1 켬 (별가루 + 무적 테두리)
        static readonly string[] ModeNames = { "끔", "별가루 + 무적 테두리" };

        const float PPU = 32f;
        const float FootPx = -24f; // 맨손 그림 기준점에서 발끝까지 (5방향 모두 같음)
        const int RollFrames = 9;

        static Color32 C(uint h) => new Color32((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);
        static readonly Color32[] DustPal = { C(0xf6fdfd), C(0xc0c1db), C(0x7073c7) };
        static readonly Color32 RimInner = C(0x92e8fa);
        static readonly Color32 RimOuter = C(0x4fa5cc);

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
        int[] rimOrder;
        static Sprite pixel;
        static Material fillMat;

        float dashStart = -10f, dashLen = 0.4f, invulLen = 0.2f;
        Vector2 dashDir = Vector2.right;
        bool landed;
        GUIStyle style;
        int hintCheck = -1; // 안내 글은 시험 씬(RunTest_TEMP)에서만 보인다. 실제 흐름에서는 카드와 겹쳐서 숨긴다.

        public void Init(PlayerMotor m, DirectionalSpriteAnimator anim)
        {
            motor = m;
            body = anim != null ? anim.GetComponentInChildren<SpriteRenderer>() : null;
            motor.Dashed += OnDashed;
            // 다른 사람의 플레이어는 대시 신호(Dashed)가 오지 않는다. 받은 동작이 구르기면 그때 시작한다.
            if (motor.IsRemote) motor.ActionPlayed += OnRemoteAction;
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
            if (motor != null) { motor.Dashed -= OnDashed; motor.ActionPlayed -= OnRemoteAction; }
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
            if (Mode > 0 && body != null && Alpha > 0f) Puff(Foot(), -dashDir, 10, true);
        }

        void OnRemoteAction(PlayerAction action, Vector2 facing, float duration)
        {
            if (action != PlayerAction.Dash || !motor.IsRemote) return;
            OnDashed(facing);
            // 보내온 길이는 '구르기 시간 + 0.1초'다 (PlayerMotor.TryDash). 그 사람의 구르기 시간은 이 PC 설정과 다를 수 있어서 보내온 값을 쓴다.
            dashLen = Mathf.Max(0.05f, duration - 0.1f);
        }

        /// <summary>다른 사람의 플레이어면 옵션 '다른 사람 이펙트'에 맞춘 불투명도 (줄임 0.35, 끔 0). 내 플레이어는 1.</summary>
        float Alpha => motor != null && motor.IsRemote ? AstralKin.Combat.OtherPlayerFx.Alpha : 1f;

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
            // Mode는 모두가 같이 쓰는 값이라 내 플레이어에서만 바꾼다 (플레이어 수만큼 바뀌면 둘이면 제자리가 된다).
            if (kb != null && !motor.IsRemote && kb.f4Key.wasPressedThisFrame) Mode = (Mode + 1) % 2;

            float t = Time.time - dashStart;
            if (Mode > 0 && body != null && t >= 0f && t <= dashLen + 0.05f)
            {
                int frame = Mathf.FloorToInt(t / dashLen * RollFrames);
                if (!landed && frame >= 7)
                {
                    landed = true;
                    if (Alpha > 0f) Puff(Foot(), dashDir, 8, false);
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
                Color c = d.pal[step];
                c.a *= Alpha;
                d.r.color = c;
                if (body != null)
                {
                    d.r.sortingLayerID = body.sortingLayerID;
                    d.r.sortingOrder = body.sortingOrder + d.orderOffset;
                }
            }
            UpdateRim(now - dashStart);
        }

        /// <summary>무적 시간 동안 몸 모양을 밀어 몸 뒤에 깐다: 1px 둘레(8방향)는 밝은 하늘색, 그 바깥 1px(모서리 뺀 12방향)은 어두운 하늘색.</summary>
        void UpdateRim(float t)
        {
            float alpha = Alpha;
            // 무적 테두리는 셰이더(RollFxFill_TEMP)가 알파를 1로 내보내서 옅게 그릴 수 없다. 다른 사람 것은 '줄임'·'끔'이면 그리지 않는다.
            bool on = Mode == 1 && body != null && t >= 0f && t < invulLen && alpha >= 1f;
            if (rim == null)
            {
                if (!on) return;
                if (fillMat == null)
                {
                    var sh = Shader.Find("AstralKin/Test/RollFxFill_TEMP");
                    if (sh == null) return;
                    fillMat = new Material(sh) { name = "RollFxFill_TEMP", hideFlags = HideFlags.DontSave };
                }
                var offs = new List<Vector2Int>();
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++)
                    {
                        int r = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                        if (r == 1 || (r == 2 && !(Mathf.Abs(x) == 2 && Mathf.Abs(y) == 2))) offs.Add(new Vector2Int(x, y));
                    }
                rim = new SpriteRenderer[offs.Count];
                rimOrder = new int[offs.Count];
                for (int i = 0; i < offs.Count; i++)
                {
                    bool inner = Mathf.Max(Mathf.Abs(offs[i].x), Mathf.Abs(offs[i].y)) == 1;
                    var go = new GameObject("rim");
                    go.transform.SetParent(body.transform, false);
                    var s = body.transform.lossyScale;
                    go.transform.localPosition = new Vector3(offs[i].x / PPU / Mathf.Max(0.0001f, s.x), offs[i].y / PPU / Mathf.Max(0.0001f, s.y), 0f);
                    rim[i] = go.AddComponent<SpriteRenderer>();
                    rim[i].sharedMaterial = fillMat;
                    rim[i].color = inner ? RimInner : RimOuter;
                    rimOrder[i] = inner ? -1 : -2;
                }
            }
            for (int i = 0; i < rim.Length; i++)
            {
                var r = rim[i];
                r.enabled = on;
                if (!on) continue;
                r.sprite = body.sprite;
                r.flipX = body.flipX;
                r.sortingLayerID = body.sortingLayerID;
                r.sortingOrder = body.sortingOrder + rimOrder[i];
                Color rc = rimOrder[i] == -1 ? (Color)RimInner : RimOuter;
                rc.a *= alpha;
                r.color = rc;
            }
        }

        void OnGUI()
        {
            if (hintCheck < 0) hintCheck = FindAnyObjectByType<RunTest_TEMP>() != null ? 1 : 0;
            if (hintCheck == 0 || motor == null || motor.IsRemote) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            GUI.Label(new Rect(12f, Screen.height - 138f - RunTest_TEMP.GuiLift_TEMP, 600f, 22f), $"[F4] 구르기 이펙트 (TEMP): {ModeNames[Mode]}", style);
        }
    }
}
