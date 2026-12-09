using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 보스 몸 그림 애니메이션 (12/9, PixelLab 보스 애니메이션 시험 3차 결과를 게임에 넣음).
    ///
    /// 그림: Assets/Art/Enemies/Anim/Resources/BossAnim/&lt;몸 그림 이름&gt;_idle.png, _cast.png
    /// - 가로 한 줄 띠. 한 장 크기 = 몸 그림(SpriteRenderer.sprite)과 같고, 첫 장 = 몸 그림 그대로라서 기준점(발밑)이 맞는다.
    /// - 몸 그림 이름으로 찾으므로 프리팹은 고치지 않는다. 그림이 없는 보스는 지금처럼 멈춘 그림.
    ///
    /// 재생 (모든 PC, 보스 상태는 방장이 보내 준다):
    /// - 대기·빈틈: 대기 동작을 반복.
    /// - 예고·공격·페이즈 전환: 시전 동작. 들어 올리는 장들 → 최고 자세 장들을 왕복하며 버팀 → 공격이 끝나면 내리는 장들 → 대기로.
    /// 장 번호(버티기 시작·내리기 시작·끝)는 그림을 재서 정했다 (TEMP, 보스별 표 Clips).
    /// </summary>
    public sealed class BossBodyAnim
    {
        /// <summary>시전 띠의 장 구간: hold = 최고 자세가 시작되는 장, release = 내리기 시작하는 장, end = 이 장부터는 원래 자세와 같아 건너뜀.</summary>
        struct Clip { public int hold, release, end; public Clip(int h, int r, int e) { hold = h; release = r; end = e; } }

        // 그림에서 잰 값 (TEMP). 키 = 몸 그림 이름.
        static readonly Dictionary<string, Clip> Clips = new Dictionary<string, Clip>
        {
            { "boss_star_tree", new Clip(6, 13, 16) },
            { "boss_flower_queen", new Clip(5, 6, 12) },
            { "boss_firefly_lord", new Clip(4, 8, 16) },
            { "boss_eclipse_golem", new Clip(4, 9, 16) },
            { "boss_moon_rabbit", new Clip(2, 12, 13) },
            { "boss_crystal_spider", new Clip(4, 13, 14) },
            { "boss_nebula_whale", new Clip(3, 7, 8) },
            { "boss_mirage_queen", new Clip(7, 13, 16) },
            { "boss_storm_ray", new Clip(5, 13, 15) },
            { "boss_observatory", new Clip(2, 4, 16) },
            { "boss_ring_warden", new Clip(4, 15, 16) },
            { "boss_devourer", new Clip(4, 15, 16) },
            { "boss_dying_giant", new Clip(5, 15, 16) },
            { "boss_ember_knight", new Clip(4, 13, 16) },
            { "boss_star_beast", new Clip(3, 15, 16) },
            { "boss_star_swallower", new Clip(7, 13, 16) },
        };

        const float IdleFps = 8f;   // 시험 페이지와 같은 빠르기 (TEMP)
        const float CastFps = 12f;

        readonly SpriteRenderer target;
        readonly Sprite still;
        readonly Sprite[] idle, cast;
        readonly Clip clip;

        enum Phase { Idle, Rise, Hold, Release }
        Phase phase = Phase.Idle;
        float t;

        BossBodyAnim(SpriteRenderer target, Sprite[] idle, Sprite[] cast, Clip clip)
        {
            this.target = target;
            still = target.sprite;
            this.idle = idle;
            this.cast = cast;
            this.clip = clip;
        }

        /// <summary>몸 그림 이름에 맞는 애니메이션 그림이 있으면 만든다. 없으면 null (멈춘 그림 그대로).</summary>
        public static BossBodyAnim TryCreate(SpriteRenderer visual)
        {
            if (visual == null || visual.sprite == null) return null;
            var body = visual.sprite;
            string name = body.texture != null ? body.texture.name : body.name;
            var idle = Slice(Resources.Load<Texture2D>("BossAnim/" + name + "_idle"), body);
            var cast = Slice(Resources.Load<Texture2D>("BossAnim/" + name + "_cast"), body);
            if (idle == null && cast == null) return null;
            Clip c;
            if (cast != null)
            {
                if (!Clips.TryGetValue(name, out c)) c = new Clip(cast.Length / 3, cast.Length * 2 / 3, cast.Length);
                c.end = Mathf.Clamp(c.end, 1, cast.Length);
                c.release = Mathf.Clamp(c.release, 1, c.end);
                c.hold = Mathf.Clamp(c.hold, 0, c.release - 1);
            }
            else c = default;
            return new BossBodyAnim(visual, idle, cast, c);
        }

        static Sprite[] Slice(Texture2D tex, Sprite body)
        {
            if (tex == null) return null;
            Rect r = body.rect;
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (w <= 0 || tex.height != h || tex.width < w) { Debug.LogWarning($"[보스 애니] {tex.name}: 한 장 크기가 몸 그림({w}x{h})과 다르다"); return null; }
            Vector2 pivot = new Vector2(body.pivot.x / r.width, body.pivot.y / r.height);
            int n = tex.width / w;
            var frames = new Sprite[n];
            for (int i = 0; i < n; i++)
            {
                frames[i] = Sprite.Create(tex, new Rect(i * w, 0, w, h), pivot, body.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                frames[i].name = tex.name + "_" + i;
            }
            return frames;
        }

        /// <param name="casting">예고·공격·페이즈 전환 중이면 true.</param>
        public void Tick(bool casting, float dt)
        {
            if (target == null) return;
            t += dt;
            bool hasCast = cast != null && cast.Length > 1;
            switch (phase)
            {
                case Phase.Idle:
                    if (casting && hasCast) { phase = Phase.Rise; t = 0f; goto case Phase.Rise; }
                    Show(idle != null && idle.Length > 0 ? idle[(int)(t * IdleFps) % idle.Length] : still);
                    break;
                case Phase.Rise:
                {
                    int f = (int)(t * CastFps);
                    if (f >= clip.hold) { phase = Phase.Hold; t = 0f; goto case Phase.Hold; }
                    Show(cast[f]);
                    break;
                }
                case Phase.Hold:
                {
                    if (!casting) { phase = Phase.Release; t = 0f; goto case Phase.Release; }
                    int len = clip.release - clip.hold;
                    int f = (int)(t * CastFps);
                    if (len > 1)
                    {
                        int cycle = (len - 1) * 2; // 왕복 (끝 장이 갑자기 처음으로 튀지 않게)
                        f %= cycle;
                        if (f >= len) f = cycle - f;
                    }
                    else f = 0;
                    Show(cast[clip.hold + f]);
                    break;
                }
                case Phase.Release:
                {
                    if (casting) { phase = Phase.Hold; t = 0f; goto case Phase.Hold; } // 내리다가 다음 공격이 이어지면 (2페이즈 연속기) 최고 자세로 돌아간다
                    int f = clip.release + (int)(t * CastFps);
                    if (f >= clip.end) { phase = Phase.Idle; t = 0f; goto case Phase.Idle; }
                    Show(cast[f]);
                    break;
                }
            }
        }

        void Show(Sprite s)
        {
            if (s != null && target.sprite != s) target.sprite = s;
        }

        /// <summary>죽을 때 등: 원래 멈춘 그림으로 돌린다.</summary>
        public void Reset()
        {
            phase = Phase.Idle; t = 0f;
            if (target != null) target.sprite = still;
        }
    }
}
