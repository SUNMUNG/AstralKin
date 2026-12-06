using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Vfx;
using UnityEngine;
using Data = AstralKin.TestSH.StarSwordData_TEMP;
using Cv = AstralKin.TestSH.StarSwordCanvas_TEMP;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 별의 아이 1단(맨손 몸)의 기본 공격 1·2·3타와 강공격을 웹 목업에서 1차로 정한 모습대로 게임에서 보여 준다.
    /// - 몸: 공격하는 동안 맨손 공격 그림(EmptyHand_TEMP/Attack, Heavy)으로 바꿔 끼운다.
    /// - 별자리 검, 궤적, 3타의 별 잇기, 강공격의 손 별빛: 몸 앞뒤에 겹친 픽셀 판에 코드로 찍는다 (StarSwordCanvas_TEMP).
    /// - 강공격의 베기·모으기·명중 그림: Resources/StarSword_TEMP의 이펙트 시트.
    /// 판정, 데미지, 입력은 PlayerCombat 그대로다. 다만 타마다 길이가 달라서, 이 컴포넌트가 붙은 플레이어의 수치 복사본에서
    /// 기본 공격 간격과 명중 시점을 타마다 바꾼다 (아래 StepTicks, 모두 임시값이고 기획서에 없다).
    /// 한계: 내 캐릭터에만 붙는다. 다른 사람 화면에는 예전 그림이 보인다. 콤보를 PlayerCombat에 정식으로 넣으면 이 파일은 지운다.
    /// </summary>
    public class StarChildSwordFx_TEMP : MonoBehaviour
    {
        [Tooltip("TEMP: 마지막 공격 뒤 이 시간이 지나면 1타부터 다시 시작한다 (초). 기획 미정.")]
        public float resetAfter = 0.8f;

        const float Tick = 0.04f;       // 목업의 한 장 길이
        const float SwordLen = 24f;
        const float SQ = 0.85f;         // 강공격 목업의 세로 원근
        const int FootX = 40, FootY = 66, Reach = 16, BodyH = 19;

        enum Mode { None, Basic, Heavy }
        enum P3 { Charge, Link, Burst, End, End2, Scatter }
        struct T3Tick { public int t; public P3 ph; public int sub; public T3Tick(int t, P3 ph, int sub) { this.t = t; this.ph = ph; this.sub = sub; } }
        enum HP { Wind, Swing, Stop, Follow, Follow2, Out }
        struct HTick { public HP ph; public int sub; public HTick(HP ph, int sub) { this.ph = ph; this.sub = sub; } }

        // 3타: 모으기 4장, 찌르기(별 잇기) 2장, 터짐 3장, 마무리 2장, 별가루 2장. 목업은 찌르기 4장 + 마무리 4장이었는데, 게임의 히트스톱이 따로 있어서 줄였다.
        static readonly T3Tick[] Hit3 =
        {
            new T3Tick(0, P3.Charge, 0), new T3Tick(1, P3.Charge, 1), new T3Tick(2, P3.Charge, 2), new T3Tick(3, P3.Charge, 3),
            new T3Tick(4, P3.Link, 0), new T3Tick(4, P3.Link, 1),
            new T3Tick(5, P3.Burst, 1), new T3Tick(6, P3.Burst, 2), new T3Tick(7, P3.Burst, 3),
            new T3Tick(8, P3.End, 0), new T3Tick(9, P3.End2, 0), new T3Tick(9, P3.Scatter, 0), new T3Tick(9, P3.Scatter, 1),
        };
        // 강공격: 놓는 순간 팔을 당기며 검이 번쩍(1장), 휘두르기 1장, 멈춤 2장, 마무리 3 + 2장, 별가루 1장 = 0.4초 (코드의 후딜레이와 같다).
        static readonly HTick[] HeavyT =
        {
            new HTick(HP.Wind, 0), new HTick(HP.Swing, 0), new HTick(HP.Stop, 0), new HTick(HP.Stop, 1),
            new HTick(HP.Follow, 0), new HTick(HP.Follow, 1), new HTick(HP.Follow, 2), new HTick(HP.Follow2, 0), new HTick(HP.Follow2, 1), new HTick(HP.Out, 0),
        };
        static readonly int[] HitBurstFrames = { 0, 0, 1, 2, 3, 3, 4, 5, 6, 7, 7 };

        PlayerMotor motor;
        PlayerCombat combat;
        DirectionalSpriteAnimator animator;
        CharacterAnimSet baseSet;
        SpriteRenderer body, frontR, backR;
        Cv canvas;
        CharacterAnimSet.Clip hit1, hit2, hit3, heavy;

        class SheetPx { public Color32[] px; public int w, h; }
        SheetPx shCharge, shTw;
        readonly SheetPx[] shSlash = new SheetPx[5], shSlashSmall = new SheetPx[5];
        Sprite[] hitBurst;
        readonly List<VfxFlipbook> bursts = new List<VfxFlipbook>();

        Mode mode;
        int step;                   // 지금(마지막) 기본 공격이 몇 타인지 (0 = 아직 없음)
        float lastAttack = -99f;
        float tlStart, tlTick = Tick;
        int tlLen, dirIdx;
        bool tlFlip;
        float lastCharge, heavyCharge, heavyAt = -99f, fullSince = -1f;
        int heavyBursts;
        bool markedThisStep;
        long lastKey = long.MinValue;
        PlayerConfig seenCfg;       // 공격 중 이동 배율의 원래 값을 기억해 둔 수치 에셋
        float seenMoveMul;

        // TEMP(시험, 미정이라 임시값): 움직이며 공격 고침이 켜져 있을 때, 이동 키를 누른 채 공격하면 그 방향으로 내딛는 한 걸음 (유닛, 초).
        const float StepDist = 0.25f, StepDist3 = 0.3f, StepDistHeavy = 0.3f, StepTime = 0.08f;

        struct Mark { public Vector2 world; public int born; }
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Vector2> pts = new List<Vector2>();

        bool Active => animator != null && baseSet != null && animator.AnimSet == baseSet;
        static int GlobalTick => Mathf.FloorToInt(Time.time / Tick);

        /// <summary>그림과 이펙트 시트를 읽고 플레이어에 연결한다. 파일이 없으면 false를 돌려주고 아무것도 하지 않는다.</summary>
        public bool Init(PlayerMotor m, PlayerCombat c, DirectionalSpriteAnimator a, CharacterAnimSet emptyHandSet)
        {
            motor = m; combat = c; animator = a; baseSet = emptyHandSet;
            body = a != null ? a.GetComponentInChildren<SpriteRenderer>() : null;
            hit1 = LoadClip("Frames_Hit1_TEMP"); hit2 = LoadClip("Frames_Hit2_TEMP"); hit3 = LoadClip("Frames_Hit3_TEMP"); heavy = LoadClip("Frames_Heavy_TEMP");
            if (motor == null || combat == null || body == null || hit1 == null || hit2 == null || hit3 == null || heavy == null)
            {
                Debug.LogWarning("[StarChildSwordFx_TEMP] 그림 묶음을 찾지 못해 끈다 (Resources/StarSword_TEMP).");
                enabled = false;
                return false;
            }
            shCharge = LoadSheet("fx_charge_TEMP");
            shTw = LoadSheet("fx_tw_TEMP");
            string[] d = { "s", "se", "e", "ne", "n" };
            for (int i = 0; i < 5; i++) { shSlash[i] = LoadSheet("fx_sl_" + d[i] + "_TEMP"); shSlashSmall[i] = LoadSheet("fx_ss_" + d[i] + "_TEMP"); }
            var hitTex = Resources.Load<Texture2D>("StarSword_TEMP/fx_hit_TEMP");
            if (hitTex != null)
            {
                hitBurst = new Sprite[HitBurstFrames.Length];
                var cells = new Sprite[9];
                for (int i = 0; i < HitBurstFrames.Length; i++)
                {
                    int f = HitBurstFrames[i];
                    if (cells[f] == null)
                        cells[f] = Sprite.Create(hitTex, new Rect(f % 3 * 104, hitTex.height - (f / 3 + 1) * 97, 104, 97), new Vector2(0.5f, 0.5f), Cv.PPU, 0, SpriteMeshType.FullRect);
                    hitBurst[i] = cells[f];
                }
            }

            canvas = new Cv();
            frontR = MakeLayer("StarSwordFx_TEMP front", canvas.SpriteFront);
            backR = MakeLayer("StarSwordFx_TEMP back", canvas.SpriteBack);
            motor.ActionPlayed += OnActionPlayed;
            combat.MeleeHitLanded += OnMeleeHit;
            return true;
        }

        static CharacterAnimSet.Clip LoadClip(string name)
        {
            var set = Resources.Load<CharacterAnimSet>("StarSword_TEMP/" + name);
            return set != null && set.clips != null && set.clips.Count > 0 ? set.clips[0] : null;
        }

        static SheetPx LoadSheet(string name)
        {
            var t = Resources.Load<Texture2D>("StarSword_TEMP/" + name);
            if (t == null) { Debug.LogWarning("[StarChildSwordFx_TEMP] 이펙트 시트가 없다: " + name); return null; }
            if (!t.isReadable) { Debug.LogWarning("[StarChildSwordFx_TEMP] 이펙트 시트의 Read/Write가 꺼져 있다: " + name); return null; }
            return new SheetPx { px = t.GetPixels32(), w = t.width, h = t.height };
        }

        SpriteRenderer MakeLayer(string name, Sprite s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.enabled = false;
            return r;
        }

        void OnDestroy()
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
            if (combat != null) { combat.MeleeHitLanded -= OnMeleeHit; combat.HideLocalSlashVfx = false; }
            if (frontR != null) Destroy(frontR.gameObject);
            if (backR != null) Destroy(backR.gameObject);
            foreach (var b in bursts) if (b != null) Destroy(b.gameObject);
            canvas?.Destroy();
        }

        // ---- 타마다 다른 길이 (임시값) ----
        static int StepTicks(int s, Data.Dir g) => s == 1 ? g.h1.Length : s == 2 ? g.h2.Length + 1 : Hit3.Length;

        static int HitTick(int s, Data.Dir g)
        {
            if (s == 3) return 4;
            var list = s == 1 ? g.h1 : g.h2;
            for (int i = 0; i < list.Length; i++)
                if (list[i].ph == Data.Ph.Swing || list[i].ph == Data.Ph.SwingA) return i;
            return 2;
        }

        int NextStep => step == 0 || Time.time - lastAttack > resetAfter ? 1 : step % 3 + 1;

        void Update()
        {
            if (combat == null) return;
            bool active = Active;
            combat.HideLocalSlashVfx = active;
            if (!active) { lastCharge = 0f; return; }

            // 다음 기본 공격의 간격과 명중 시점을 그 타의 그림 길이에 맞춘다. 원본 수치 에셋은 건드리지 않고 복사본만 바꾼다.
            var cfg = motor.Config;
            if (cfg != null && !motor.IsRemote)
            {
                if (!cfg.name.EndsWith("(Clone)")) { cfg = Instantiate(cfg); motor.SetConfig(cfg); }
                var g = Data.Atk[(int)Facing.ToDir5(motor.Aim, out _)];
                int next = NextStep;
                cfg.attackInterval = StepTicks(next, g) * Tick / 0.9f;
                cfg.attackHitDelay = HitTick(next, g) * Tick + 0.02f;
                // TEMP(시험): 움직이며 공격 고침이 켜져 있으면 공격·강공격 동작 중에는 제자리에 선다 (발을 디딘 자세가 미끄러지지 않게).
                // 꺼지면 원래 배율로 돌아간다.
                if (cfg != seenCfg) { seenCfg = cfg; seenMoveMul = cfg.attackMoveMultiplier; }
                cfg.attackMoveMultiplier = motor.MoveAttackFix_TEMP ? 0f : seenMoveMul;
            }

            if (combat.IsCharging)
            {
                lastCharge = combat.Charge01;
                if (lastCharge >= 1f) { if (fullSince < 0f) fullSince = Time.time; }
                else fullSince = -1f;
            }
            else fullSince = -1f;

            if (marks.Count > 0 && mode != Mode.Basic && Time.time - lastAttack > resetAfter) marks.Clear();
        }

        /// <summary>TEMP(시험): 이동 키를 누른 채 공격하면 그 방향으로 짧게 한 걸음 내딛는다. 그 뒤에는 동작이 끝날 때까지 제자리.</summary>
        void Step_TEMP(float dist)
        {
            if (!motor.MoveAttackFix_TEMP || motor.IsRemote || !motor.IsMoving) return;
            Vector2 move = motor.Input.Move;
            if (move.sqrMagnitude <= 0.01f) return;
            // 조준 반대쪽으로 물러나는 중이면 내딛지 않는다 (앞으로 베는 자세로 뒤로 밀려나 보인다).
            if (Vector2.Dot(move.normalized, motor.Aim) < -0.3f) return;
            motor.ApplyKnockback(move.normalized * dist, StepTime);
        }

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration)
        {
            // TEMP(시험): 휘두르기 전에 구르기로 끊은 타는 세지 않는다 (판정도 안 나갔으므로 다음 공격이 같은 타부터 다시 나온다).
            if (action == PlayerAction.Dash && mode == Mode.Basic && step > 0 && motor.MoveAttackFix_TEMP
                && Time.time - tlStart < HitTick(step, Data.Atk[dirIdx]) * Tick + 0.02f)
            {
                step--;
                if (step == 0) lastAttack = -99f;
            }
            // TEMP(시험): 공격을 구르기로 끊으면 '공격 중 제자리'가 구른 뒤까지 남지 않게 푼다 (구른 직후 제자리 달리기가 된다).
            if (action == PlayerAction.Dash && motor.MoveAttackFix_TEMP && !motor.IsRemote) motor.SlowMove(1f, 0f);
            mode = Mode.None;
            if (!Active) return;
            if (action == PlayerAction.Attack)
            {
                step = NextStep;
                if (step == 1) marks.Clear();
                lastAttack = Time.time;
                markedThisStep = false;
                dirIdx = (int)Facing.ToDir5(facing, out tlFlip);
                tlLen = StepTicks(step, Data.Atk[dirIdx]);
                StartTimeline(Mode.Basic, duration);
                Step_TEMP(step == 3 ? StepDist3 : StepDist);
            }
            else if (action == PlayerAction.Heavy)
            {
                heavyCharge = lastCharge;
                lastCharge = 0f;
                heavyAt = Time.time;
                heavyBursts = 0;
                dirIdx = (int)Facing.ToDir5(facing, out tlFlip);
                tlLen = HeavyT.Length;
                StartTimeline(Mode.Heavy, duration);
                Step_TEMP(StepDistHeavy);
            }
        }

        void StartTimeline(Mode m, float duration)
        {
            mode = m;
            tlStart = Time.time;
            // 동작 길이 안에 모든 장이 들어가게 한다 (공격 속도가 빨라지면 장도 같이 빨라진다). 기본은 1장 0.04초.
            tlTick = duration > 0f ? Mathf.Min(Tick, duration / tlLen) : Tick;
            lastKey = long.MinValue;
        }

        void OnMeleeHit(Vector2 at, bool basic)
        {
            if (!Active) return;
            if (basic)
            {
                // 1·2타가 맞으면 맞은 자리에 별을 하나씩 남긴다. 3타가 그 별과 칼끝을 이어 터뜨린다.
                if (mode != Mode.Basic || step >= 3 || markedThisStep || marks.Count >= 2) return;
                markedThisStep = true;
                marks.Add(new Mark { world = at + (step == 1 ? new Vector2(-5f, 6f) : new Vector2(6f, -3f)) / Cv.PPU, born = GlobalTick });
                lastKey = long.MinValue;
            }
            else if (Time.time - heavyAt < 0.5f && hitBurst != null && heavyBursts < 6)
            {
                heavyBursts++;
                VfxFlipbook fb = null;
                foreach (var b in bursts) if (b != null && !b.Playing) { fb = b; break; }
                if (fb == null) { fb = VfxFlipbook.Create(null, "StarSwordFx_TEMP hit"); bursts.Add(fb); }
                // 맞은 적보다는 앞, 그 적보다 화면 아래쪽(앞)에 선 캐릭터보다는 뒤에 그린다 (YSort와 같은 식, 1칸 아래 기준).
                int order = Mathf.RoundToInt(-(at.y - 1f) * 32f) + 2;
                fb.Play(hitBurst, 1f / Tick, at, body.sortingLayerID, order, false, Vector3.zero);
            }
        }

        void LateUpdate()
        {
            if (canvas == null || body == null) return;
            int tick = -1;
            if (mode != Mode.None)
            {
                // 마지막 장은 동작이 끝나 대기·달리기로 넘어갈 때까지 붙잡는다 (그 사이에 예전 공격 그림이 한 프레임 비치지 않게).
                tick = Mathf.Clamp(Mathf.FloorToInt((Time.time - tlStart) / tlTick), 0, tlLen - 1);
                var want = mode == Mode.Basic ? PlayerAction.Attack : PlayerAction.Heavy;
                if (animator.Current != want || !Active) { mode = Mode.None; tick = -1; }
            }

            // 구르는 동안에는 손의 별빛을 그리지 않는다 (구르는 몸 위에 떠 보인다).
            bool charging = mode == Mode.None && Active && combat.IsCharging && !motor.IsForcedMoving;
            bool flip = mode != Mode.None ? tlFlip : body.flipX;
            if (mode != Mode.None)
            {
                var s = BodyFrame(tick);
                if (s != null) body.sprite = s;
                body.flipX = tlFlip;
            }

            // 다시 그릴 필요가 있을 때만 그린다: 장이 바뀌었거나, 반짝이는 것이 있을 때는 0.04초마다.
            int gt = GlobalTick;
            bool anim = charging || marks.Count > 0;
            long key = ((long)mode << 40) | ((long)(tick + 1) << 28) | (flip ? 1L << 27 : 0) | (charging ? 1L << 26 : 0) | (uint)(anim ? gt & 0xffffff : 0);
            if (mode == Mode.None && !anim) key = 0;
            // 적에게 남긴 별은 월드에 붙어 있어서, 내가 움직이면 판 안에서의 자리가 매 프레임 바뀐다.
            if (key != lastKey || marks.Count > 0)
            {
                lastKey = key;
                canvas.Begin();
                canvas.Twinkle = gt;
                if (mode == Mode.Basic) DrawBasic(tick, flip, gt);
                else if (mode == Mode.Heavy) DrawHeavy(tick);
                else
                {
                    if (charging) DrawCharging(gt);
                    if (marks.Count > 0) { canvas.Layer(false); DrawMarks(flip, gt, false); }
                }
                canvas.End();
            }

            frontR.enabled = canvas.HasFront;
            backR.enabled = canvas.HasBack;
            frontR.flipX = backR.flipX = flip;
            frontR.sortingLayerID = backR.sortingLayerID = body.sortingLayerID;
            frontR.sortingOrder = body.sortingOrder + 1;
            backR.sortingOrder = body.sortingOrder - 1;
        }

        Sprite BodyFrame(int tick)
        {
            var d = (Dir5)dirIdx;
            if (mode == Mode.Heavy)
            {
                var ph = HeavyT[tick].ph;
                if (ph == HP.Out) return baseSet.Rotation(d); // 검이 흩어지는 장은 대기 그림
                return Pick(heavy.Get(d), ph == HP.Wind ? 0 : ph == HP.Follow2 ? 2 : 1);
            }
            var g = Data.Atk[dirIdx];
            if (step == 1) return Pick(hit1.Get(d), g.h1[tick].frame);
            if (step == 2) return Pick(hit2.Get(d), tick < g.h2.Length ? g.h2[tick].frame : g.beat);
            return Pick(hit3.Get(d), Hit3[tick].t);
        }

        static Sprite Pick(Sprite[] a, int i) => a == null || a.Length == 0 ? null : a[Mathf.Clamp(i, 0, a.Length - 1)];

        static Vector2 Px(Vector2 p) => new Vector2(Cv.OX + p.x, Cv.OY + p.y);
        static float Cos(float deg) => Mathf.Cos(deg * Mathf.Deg2Rad);
        static float Sin(float deg) => Mathf.Sin(deg * Mathf.Deg2Rad);

        /// <summary>월드 좌표를 판 좌표로. 판이 좌우로 뒤집혀 그려질 때는 뒤집기 전 좌표로 돌려준다.</summary>
        Vector2 WorldToCanvas(Vector2 world, bool flip)
        {
            Vector2 d = (world - (Vector2)body.transform.position) * Cv.PPU;
            return new Vector2(Cv.OX + 40f + (flip ? -d.x : d.x), Cv.OY + 44f - d.y);
        }

        // ---- 기본 공격 1·2·3타 ----
        void DrawBasic(int tick, bool flip, int gt)
        {
            var g = Data.Atk[dirIdx];
            var c = canvas;
            bool linkOrBurst = false;
            Vector2 tip = Vector2.zero;
            bool hasTip = false;
            T3Tick s3 = default;

            if (step < 3)
            {
                var list = step == 1 ? g.h1 : g.h2;
                if (tick < list.Length)
                {
                    var tk = list[tick];
                    var arc = step == 1 ? g.arc1 : g.arc2;
                    var fists = step == 1 ? g.fist1 : g.fist2;
                    Vector2 f0 = Px(arc.fs), f1 = Px(arc.fe);
                    float hq = arc.hitQ;
                    float Th(float q) => arc.a0 + (arc.a1 - arc.a0) * q;
                    Vector2 Fq(float q) => Vector2.LerpUnclamped(f0, f1, q);
                    Vector2 TipQ(float q) { var f = Fq(q); float d = Th(q); return new Vector2(f.x + SwordLen * Cos(d), f.y + SwordLen * 0.5f * Sin(d)); }
                    void Trail(float q0, float q1, Color32 col, int every, int nodes)
                    {
                        const int n = 24;
                        for (int i = 0; i < n; i++)
                        {
                            float a = q0 + (q1 - q0) * i / n, b = q0 + (q1 - q0) * (i + 1) / n;
                            Vector2 p = TipQ(a), r = TipQ(b);
                            c.LayerByAngle(Th((a + b) / 2f));
                            c.Line(p.x, p.y, r.x, r.y, col, every);
                        }
                        if (nodes < 0) return;
                        foreach (float q in new[] { 0f, 0.34f, 0.67f, 1f })
                        {
                            if (q < Mathf.Min(q0, q1) - 1e-6f || q > Mathf.Max(q0, q1) + 1e-6f) continue;
                            var p = TipQ(q);
                            c.LayerByAngle(Th(q));
                            c.Plus(p.x, p.y, nodes, Cv.Wh, Cv.L);
                        }
                    }
                    void Blade(float q, int stage = 3, int tw = 0)
                    {
                        var m = tk.frame < fists.Length ? fists[tk.frame] : new Vector2(-1f, -1f);
                        Vector2 f = m.x >= 0f ? Px(m) : Fq(q);
                        float d = Th(q);
                        c.LayerByAngle(d);
                        c.Sword(f, Cos(d), 0.5f * Sin(d), SwordLen, false, stage, tw, Cv.Base, true);
                    }
                    switch (tk.ph)
                    {
                        case Data.Ph.Ready:
                            // 검은 휘두르려고 팔을 당기는 그림에서 생긴다: 별이 켜지고(0), 흐린 선으로 이어진 뒤(1) 휘두를 때 완성.
                            if (step == 1) Blade(0f, tick + 1 < list.Length && list[tick + 1].ph == Data.Ph.Ready ? 0 : 1, tick);
                            else Blade(0f);
                            break;
                        case Data.Ph.Ready2: Blade(0f, 1); break;
                        case Data.Ph.SwingA: Trail(0f, hq, Cv.V, 0, 1); Blade(hq); break;
                        case Data.Ph.StopA: Trail(0f, hq, Cv.B, 0, 1); Blade(hq); break;
                        case Data.Ph.SwingB: Trail(0f, hq, Cv.D, 2, -1); Trail(hq, 1f, Cv.V, 0, 1); Blade(1f); break;
                        case Data.Ph.Swing: Trail(0f, 1f, Cv.V, 0, 1); Blade(1f); break;
                        case Data.Ph.Stop: Trail(0f, 1f, Cv.B, 0, 1); Blade(1f); break;
                        case Data.Ph.Follow: Trail(step == 1 ? hq % 1f : 0f, 1f, Cv.D, 3, 0); break;
                        case Data.Ph.Rec:
                            foreach (float q in new[] { 0.3f, 0.7f }) { var p = TipQ(q); c.LayerByAngle(Th(q)); c.Set(p.x, p.y + 2f, Cv.D); }
                            break;
                    }
                }
            }
            else
            {
                s3 = Hit3[tick];
                if (s3.ph == P3.Link) c.Shake = s3.sub == 0 ? 1 : -1;
                var q = g.t3[Mathf.Min(s3.t, 6)];
                if (s3.t <= 6 && g.t3[s3.t].has)
                {
                    Vector2 gp = Px(q.g), tp = Px(q.t);
                    float vx = (tp.x - gp.x) / SwordLen, vy = (tp.y - gp.y) / SwordLen, vl = Mathf.Sqrt(vx * vx + vy * vy);
                    int st = q.st == 0 ? 0 : q.st == 1 ? 1 : s3.ph == P3.Link && s3.sub == 0 ? 2 : 3;
                    c.Layer(vl > 0f && vy / vl < -0.1f);
                    c.Sword(gp, vx, vy, SwordLen, false, st, 0, Cv.Base, true);
                    if (s3.ph == P3.Link)
                    {
                        // 찌르는 순간의 속도선 두 줄
                        float nx = -vy / Mathf.Max(vl, 0.0001f), ny = vx / Mathf.Max(vl, 0.0001f);
                        c.Layer(false);
                        foreach (float o in new[] { -5f, 5f })
                            c.Line(gp.x + vx * SwordLen * 0.15f + nx * o, gp.y + vy * SwordLen * 0.15f + ny * o, gp.x + vx * SwordLen * 0.7f + nx * o, gp.y + vy * SwordLen * 0.7f + ny * o, s3.sub > 0 ? Cv.D : Cv.L);
                    }
                }
                if (s3.t >= 4 && q.has) { tip = Px(q.t); hasTip = true; }
                if (s3.t == 7 && q.has)
                {
                    // 검이 별가루로 흩어진다
                    Vector2 gp = Px(q.g), tp = Px(q.t);
                    c.Layer(false);
                    for (int i = 0; i < 6; i++)
                        c.Set(gp.x + (tp.x - gp.x) * (i + 0.5f) / 6f + ((i * 3) % 3 - 1), gp.y + (tp.y - gp.y) * (i + 0.5f) / 6f - (i * 2) % 3, i % 2 != 0 ? Cv.Cy : Cv.L);
                }
                linkOrBurst = s3.ph == P3.Link || s3.ph == P3.Burst;
            }

            // 적에게 남긴 별, 3타의 별 잇기와 터짐 (모두 몸 앞 판)
            c.Layer(false);
            if (linkOrBurst)
            {
                pts.Clear();
                foreach (var m in marks) pts.Add(WorldToCanvas(m.world, flip));
                if (hasTip) pts.Add(tip);
                if (s3.ph == P3.Link)
                {
                    for (int i = 1; i < pts.Count; i++) Thick(pts[i - 1], pts[i], Cv.Wh);
                    if (pts.Count > 2) Thick(pts[0], pts[2], Cv.Cy);
                    if (s3.sub == 0 && hasTip)
                    {
                        float[] ra = { -60f, 30f, 120f, 210f, -15f, 165f }, rl = { 16f, 20f, 16f, 20f, 12f, 12f };
                        for (int i = 0; i < ra.Length; i++)
                            c.Line(tip.x + 5f * Cos(ra[i]), tip.y + 5f * Sin(ra[i]), tip.x + rl[i] * Cos(ra[i]), tip.y + rl[i] * 0.8f * Sin(ra[i]), Cv.Wh);
                    }
                    foreach (var p in pts)
                    {
                        c.Plus(p.x, p.y, 4, Cv.Wh, Cv.Wh);
                        c.Gold(p.x, p.y, 2);
                        c.Set(p.x + 3, p.y + 3, Cv.Wh); c.Set(p.x - 3, p.y - 3, Cv.Wh); c.Set(p.x + 3, p.y - 3, Cv.Wh); c.Set(p.x - 3, p.y + 3, Cv.Wh);
                    }
                }
                else
                {
                    int b = s3.sub;
                    float rr = b * 7f;
                    foreach (var p in pts)
                    {
                        for (int a = 0; a < 360; a += 45)
                        {
                            bool main = a % 90 == 0;
                            float r = rr + (main ? 1f : -1f);
                            var col = b == 3 ? Cv.D : main ? Cv.Wh : Cv.L;
                            if (b < 3 || main) c.Plus(p.x + r * Cos(a), p.y + r * 0.8f * Sin(a), b == 1 && main ? 1 : 0, col);
                        }
                        if (b == 1) c.Plus(p.x, p.y, 2, Cv.Wh, Cv.L);
                    }
                    if (b == 1) for (int i = 1; i < pts.Count; i++) c.Line(pts[i - 1].x, pts[i - 1].y, pts[i].x, pts[i].y, Cv.D, 3);
                }
            }
            else DrawMarks(flip, gt, step == 3 && s3.ph == P3.Charge);

            if (step == 3 && s3.t >= 8) marks.Clear();
            if (step == 3 && s3.ph == P3.Scatter && hasTip)
            {
                float r = 3f + s3.sub * 3f;
                for (int a = 0; a < 360; a += 72)
                    c.Set(tip.x - g.aim.x * 10f + r * Cos(a), tip.y - g.aim.y * 10f + r * Sin(a) - s3.sub * 2f, s3.sub > 0 ? Cv.D : Cv.L);
            }
        }

        void Thick(Vector2 a, Vector2 b, Color32 col)
        {
            canvas.Line(a.x, a.y, b.x, b.y, col);
            canvas.Line(a.x + 1f, a.y, b.x + 1f, b.y, col);
        }

        void DrawMarks(bool flip, int gt, bool charge)
        {
            var c = canvas;
            foreach (var m in marks)
            {
                var p = WorldToCanvas(m.world, flip);
                int age = gt - m.born;
                bool tw = (age / 2) % 2 != 0;
                if (age <= 0)
                {
                    c.Plus(p.x, p.y, 2, Cv.Wh, Cv.G);
                    // 별이 막 생길 때 네 귀퉁이로 튀는 빛
                    for (int k = 3; k <= 5; k++) { c.Set(p.x + k, p.y + k, Cv.Wh); c.Set(p.x - k, p.y - k, Cv.Wh); c.Set(p.x + k, p.y - k, Cv.Wh); c.Set(p.x - k, p.y + k, Cv.Wh); }
                }
                else c.Plus(p.x, p.y, 1, charge ? Cv.Wh : tw ? Cv.G : Cv.Wh, charge ? Cv.G : tw ? Cv.O : Cv.G);
                c.Set(p.x, p.y, Cv.Wh);
            }
        }

        // ---- 강공격 ----
        void HeavyBlade(Vector2 fist, float deg, bool hot, int stage = 3)
        {
            canvas.LayerByAngle(deg);
            canvas.Sword(Px(fist), Cos(deg), SQ * Sin(deg), SwordLen, hot, stage, 0, Cv.Heavy, false);
        }

        void DrawHeavy(int tick)
        {
            var d = Data.Hv[dirIdx];
            var s = HeavyT[tick];
            var c = canvas;
            bool full = heavyCharge >= 1f, big = heavyCharge >= 0.5f;
            if (s.ph == HP.Stop && s.sub == 1) c.Shake = big ? 2 : 1;
            switch (s.ph)
            {
                // 검은 놓는 순간, 팔을 당기는 그림에서 한 번 하얗게 번쩍이며 생긴다 (대기 자세에서는 검이 없다).
                case HP.Wind: HeavyBlade(d.wind ? d.wf : d.fa, d.wind ? d.wdeg : d.th + d.w0, full, 2); break;
                case HP.Swing: HeavyBlade(d.fa, d.th - 35f, full); break;
                case HP.Stop: HeavyBlade(d.fa, d.th - 72f, full); break;
                case HP.Follow: HeavyBlade(d.fa, d.th - 72f, false); break;
                case HP.Follow2: HeavyBlade(d.fb, d.th - 58f, false); break;
                case HP.Out:
                {
                    Vector2 f = Px(d.fb);
                    float a = d.th - 58f;
                    c.Layer(false);
                    for (int i = 0; i < 6; i++)
                        c.Set(f.x + (4 + i * 4) * Cos(a) + ((i * 3) % 4 - 1), f.y + (4 + i * 4) * SQ * Sin(a) - (i * 3) % 3, i % 2 != 0 ? Cv.Cy : Cv.L);
                    break;
                }
            }
            // 베기 그림: 게임 판정과 같은 자리(몸 가운데에서 조준 쪽으로 0.5칸)를 중심으로 한다.
            int sf = s.ph == HP.Swing ? 1 : s.ph == HP.Stop ? 2 : s.ph == HP.Follow ? 3 + s.sub : s.ph == HP.Follow2 && s.sub == 0 ? 6 : -1;
            var sheet = big ? shSlash[dirIdx] : shSlashSmall[dirIdx];
            if (sf >= 0 && sheet != null)
            {
                float hx = Cv.OX + FootX + Reach * Cos(d.th), hy = Cv.OY + FootY - BodyH + Reach * Sin(d.th);
                c.Layer(false);
                c.Sheet(sheet.px, sheet.w, sheet.h, sf, 176, 160, hx - 80f, hy - 80f);
            }
        }

        /// <summary>모으는 동안: 검은 없고 손에 별빛만 모인다. 몸은 대기·달리기 그림 그대로다.</summary>
        void DrawCharging(int gt)
        {
            var d = Data.Hv[(int)Facing.ToDir5(animator.LastFacing, out _)];
            var c = canvas;
            float hx = Cv.OX + d.hand.x, hy = Cv.OY + d.hand.y;
            c.Layer(false);
            if (lastCharge < 1f)
            {
                int cf = Mathf.FloorToInt(lastCharge * 12f);
                if (cf < 10 && shCharge != null) c.Sheet(shCharge.px, shCharge.w, shCharge.h, cf, 86, 85, hx - 42f, hy - 42f);
                else { c.Plus(hx, hy, 2, Cv.Wh, Cv.Cy); c.Gold(hx, hy, 2); }
                return;
            }
            int hold = fullSince >= 0f ? Mathf.FloorToInt((Time.time - fullSince) / Tick) : 0;
            if (shTw != null) c.Sheet(shTw.px, shTw.w, shTw.h, gt * 2 % 12, 68, 103, Cv.OX + FootX - 34f, Cv.OY + 67f - 88f);
            bool wide = hold % 4 < 2;
            c.Plus(hx, hy, wide ? 3 : 2, Cv.Wh, Cv.Cy);
            c.Plus(hx, hy, 1, Cv.Wh);
            c.Gold(hx, hy, 2);
            if (wide) c.Gold(hx, hy, 3);
        }
    }
}
