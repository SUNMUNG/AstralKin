using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Vfx;
using UnityEngine;
using Data = AstralKin.Player.StarChild.StarSwordData;
using Cv = AstralKin.Player.StarChild.StarSwordCanvas;

namespace AstralKin.Player.StarChild
{
    /// <summary>
    /// 별의 아이(맨손 몸)의 기본 공격 1·2·3타, 강공격, E 회복을 1단 확정 모습대로 보여 준다 (StarChildKit이 붙인다).
    /// - 몸: 공격하는 동안 맨손 공격 그림(StarChildArt.hit1~3, heavy)으로 바꿔 끼운다.
    /// - 별자리 검, 궤적, 3타의 별 잇기, 강공격의 손 별빛: 몸 앞뒤에 겹친 픽셀 판에 코드로 찍는다 (StarSwordCanvas).
    /// - 강공격의 베기·모으기·명중 그림: StarChildArt의 이펙트 시트.
    /// - 진화 형태의 이펙트 색: SetRecolor (판에 찍는 모든 점과 명중 그림).
    /// 판정, 데미지, 입력은 PlayerCombat 그대로다. 다만 타마다 길이가 달라서, 이 컴포넌트가 붙은 플레이어의 수치 복사본에서
    /// 기본 공격 간격과 명중 시점을 타마다 바꾼다 (아래 StepTicks, 기획서에 수치가 없어 1단 확정 때의 값).
    /// 다른 사람의 플레이어에도 붙는다 (받은 동작 신호로 같은 그림을 그린다, 옵션 '다른 사람 이펙트'를 따른다).
    /// </summary>
    public class StarChildSwordFx : MonoBehaviour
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
        const int Hit3LockTicks = 9;   // 3타에서 터짐이 끝나는 장 (Hit3 표에서 P3.End가 시작하는 자리)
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
        float tlHoldUntil = -1f, tlHoldAt;   // TEMP(시험): 히트스톱으로 시간표를 멈춰 둔 끝 시각과, 멈춘 순간의 지난 시간
        int tlLen, dirIdx;
        bool tlFlip;
        float lastCharge, heavyCharge, heavyAt = -99f, fullSince = -1f;
        int heavyBursts;
        Sprite[] basicHit;   // 기본 공격 명중 그림 (작은 별, 6장)
        int basicBursts;     // 이번 타에 낸 명중 그림 수
        bool hitThisStep;    // 이번 타가 맞았는가 (맞으면 멈추는 장에서 검 그림이 1px 떤다)
        bool markedThisStep;
        long lastKey = long.MinValue;
        PlayerConfig seenCfg;       // 공격 중 이동 배율의 원래 값을 기억해 둔 수치 에셋
        float seenMoveMul;

        // TEMP(시험, 미정이라 임시값): 움직이며 공격 고침이 켜져 있을 때, 이동 키를 누른 채 공격하면 그 방향으로 내딛는 한 걸음 (유닛, 초).
        // 1·2타는 준비 장 동안 한 걸음, 3타(찌르기)는 조금 더 길게 내딛는다. 옆으로는 60%만, 조준 반대쪽으로는 내딛지 않는다.
        const float StepDist = 0.45f, StepDist3 = 0.6f, StepDistHeavy = 0.35f, SideStepMul = 0.6f;
        const float StepTime = 0.1f, StepTime3 = 0.14f, StepTimeHeavy = 0.08f;

        // TEMP(시험): 달리던 방향과 공격 방향이 80도 넘게 다르면 첫 장(0.04초)에 그 사이 방향의 서 있는 그림을 끼워, 몸이 한 장 만에 확 돌지 않게 한다.
        Vector2 locoFacing = Vector2.down;
        int turnTicks;
        Sprite turnSprite;
        bool turnFlip;

        // ---- E 회복 (확정 시안 v2, Art/Characters/StarChild/T1/Heal/_tools~/healmock_v2.js를 옮긴 것). 시전 자세 없이 대기 그림 그대로, 이펙트 12장(0.48초).
        const int HealTicks = 12, HealFy = 155, HealCy = 131;   // 판 좌표: 발 선, 몸 가운데
        static readonly int[] HealFx = { 127, 128, 125, 126, 127 };   // 방향별 몸 가운데 x (S, SE, E, NE, N)
        float healStart = -1f;
        /// <summary>TEMP: 회복 이펙트를 그림 시트로 그리는 쪽(StarChildSkillFx)이 켠다. 켜지면 여기서는 점·선 이펙트를 그리지 않는다.</summary>
        public bool HealArt;
        bool healLifted;
        CharacterAnimSet.Clip idleClip, runClip;
        readonly Dictionary<Sprite, Sprite> flashCache = new Dictionary<Sprite, Sprite>(), glowCache = new Dictionary<Sprite, Sprite>();
        readonly List<Object> made = new List<Object>();
        StarChildArt art;
        FxRecolor recolor;
        readonly List<Sprite> hitSprites = new List<Sprite>();

        // TEMP(시험, 공격 가시성 1·2번, AttackReadability): 진짜 판정 크기의 휘두르기·찌르기 그림과 작은 베기 불꽃.
        // 명중 시점 2장(0.08초) 전에 몸 가운데(판정 기준점)에 띄운다 (1장 전이면 PC 캡처에서 검 그림보다 1~2장 늦게 지나갔다).
        const float BodyHeight = 0.6f;          // PlayerCombat.bodyHeight와 같은 값
        const int AttackFxOrder = -30985;       // 바닥 이펙트(-30990) 위, 캐릭터·적(y 정렬) 아래: 띠가 적의 흰 번쩍임을 가리지 않는다
        // 1타가 화면에서 시계 방향으로 도는가 (S, SE, E, NE, N; StarSwordData의 arc1 각도 a0 → a1). 좌우 뒤집힌 그림이면 반대, 2타는 1타의 반대.
        static readonly bool[] Hit1Clockwise = { true, true, true, false, false };
        readonly List<VfxFlipbook> attackFx = new List<VfxFlipbook>();
        float attackFxAt = -1f;
        int attackFxStep;
        Vector2 attackFxAim;
        bool attackFxCw;
        bool curCw;   // 지금 타가 시계 방향인가 (베기 불꽃 방향)

        // 모으는 동안 손의 별빛을 놓을 자리: 대기·달리기 그림 한 장마다의 오른손 주먹 (판 좌표, 그림에서 살색 덩어리 중심을 잰 값).
        // 북쪽 달리기 0~2장은 주먹이 몸에 가려 안 보여서 가려지기 직전 자리를 쓴다.
        static readonly int[,] IdleHand =
        {
            { 114, 139, 114, 140, 114, 140, 114, 138, 114, 138, 114, 139, 114, 138, 114, 139 },
            { 119, 141, 119, 141, 119, 141, 119, 140, 119, 140, 119, 140, 119, 140, 119, 141 },
            { 126, 140, 126, 140, 126, 140, 126, 140, 126, 140, 126, 140, 126, 140, 126, 140 },
            { 137, 141, 137, 141, 137, 141, 137, 140, 137, 140, 137, 140, 137, 140, 137, 141 },
            { 141, 140, 141, 140, 141, 141, 142, 140, 142, 140, 141, 139, 141, 139, 141, 140 }
        };
        static readonly int[,] RunHand =
        {
            { 114, 140, 116, 136, 116, 134, 116, 136, 117, 137, 121, 134, 122, 133, 120, 136 },
            { 123, 140, 128, 138, 131, 137, 129, 139, 124, 139, 119, 138, 117, 137, 115, 136 },
            { 132, 137, 137, 132, 136, 134, 132, 139, 124, 138, 119, 135, 119, 137, 122, 140 },
            { 141, 137, 141, 132, 138, 134, 134, 136, 134, 137, 138, 137, 141, 130, 141, 127 },
            { 140, 140, 140, 140, 140, 140, 140, 141, 140, 141, 139, 136, 140, 138, 140, 139 }
        };
        // TEMP: Unity에서 잰 보정값 (남, 남동, 동, 북동, 북). 표의 자리가 실제 주먹보다 아래·옆으로 어긋나 있었다.
        static readonly int[] HandFixX = { 0, -2, 0, 0, 0 };
        static readonly int[] HandFixY = { -2, -3, 0, -2, -2 };
        readonly Dictionary<Sprite, Vector2> handOf = new Dictionary<Sprite, Vector2>();

        // 공용 팔레트 41색 + 별의 아이 44색 (Docs/ArtStyle). 번쩍일 때 밝힌 색을 이 안의 가장 가까운 색으로 맞춘다.
        static readonly int[] Palette = { 0x000000, 0x010407, 0x010421, 0x06072c, 0x151342, 0x2a2760, 0x3a3971, 0x484a80, 0x525994, 0x7073c7, 0x3e0e27, 0x4a2b7b, 0x60469a, 0x7061af, 0x7d52b7, 0x8a75b3, 0x9787c0, 0xa08ae2, 0xc683ed, 0xa094c7, 0xb1acd1, 0xc0c1db, 0xcbcfe0, 0xd2e0ec, 0xe6ecf7, 0xf6fdfd, 0x6fa0e3, 0x7bbdf2, 0x92cbf6, 0xb25654, 0xc9695b, 0xe07e6c, 0xed967d, 0xf3ad92, 0xf7caaa, 0x264969, 0x4fa5cc, 0x92e8fa, 0xe59936, 0xf0be55, 0xf2d768, 0x05052b, 0x06061d, 0x09060a, 0x11103e, 0x272459, 0x39396c, 0x494d8a, 0x545a9b, 0x5c67ad, 0x657bbd, 0x3a1f69, 0x503780, 0x5e498d, 0x6b4da0, 0x7f66a5, 0x8c64c2, 0xa17dd2, 0xb28ede, 0x878fad, 0x9084bf, 0x9c95c4, 0xaaa6cc, 0xb5b4d0, 0xbfc1d8, 0xd4dce8, 0xe8eaf2, 0xf8f8f9, 0xfefefd, 0x6c8ecd, 0x6da2d7, 0x7ab2e1, 0x7cc3ea, 0x82d4ee, 0x622731, 0x974b53, 0xc16d69, 0xd38577, 0xe59c87, 0xf5ccab, 0x854928, 0xb27242, 0xd99d55, 0xf4c676, 0xfeedd0 };

        struct Mark { public Vector2 world; public int born; }
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Vector2> pts = new List<Vector2>();

        bool Active => animator != null && baseSet != null && animator.AnimSet == baseSet;
        static int GlobalTick => Mathf.FloorToInt(Time.time / Tick);

        /// <summary>그림과 이펙트 시트를 읽고 플레이어에 연결한다. 파일이 없으면 false를 돌려주고 아무것도 하지 않는다.</summary>
        public bool Init(PlayerMotor m, PlayerCombat c, DirectionalSpriteAnimator a, StarChildArt artSet)
        {
            motor = m; combat = c; animator = a; art = artSet;
            baseSet = art != null ? art.bodySet : null;
            body = a != null ? a.GetComponentInChildren<SpriteRenderer>() : null;
            hit1 = FirstClip(art != null ? art.hit1 : null); hit2 = FirstClip(art != null ? art.hit2 : null);
            hit3 = FirstClip(art != null ? art.hit3 : null); heavy = FirstClip(art != null ? art.heavy : null);
            if (motor == null || combat == null || body == null || baseSet == null || hit1 == null || hit2 == null || hit3 == null || heavy == null)
            {
                Debug.LogWarning("[StarChildSwordFx] 그림 묶음을 찾지 못해 끈다 (StarChildArt).");
                enabled = false;
                return false;
            }
            shCharge = LoadSheet("fx_charge");
            shTw = LoadSheet("fx_tw");
            string[] d = { "s", "se", "e", "ne", "n" };
            for (int i = 0; i < 5; i++) { shSlash[i] = LoadSheet("fx_sl_" + d[i]); shSlashSmall[i] = LoadSheet("fx_ss_" + d[i]); }
            BuildHitSprites();

            idleClip = baseSet.Find(PlayerAction.Idle);
            runClip = baseSet.Find(PlayerAction.Run);
            for (int di = 0; di < 5; di++)
            {
                var fi = idleClip != null ? idleClip.Get((Dir5)di) : null;
                for (int i = 0; fi != null && i < fi.Length; i++)
                    if (fi[i] != null) handOf[fi[i]] = new Vector2(IdleHand[di, i % 8 * 2] + HandFixX[di], IdleHand[di, i % 8 * 2 + 1] + HandFixY[di]);
                var fr = runClip != null ? runClip.Get((Dir5)di) : null;
                for (int i = 0; fr != null && i < fr.Length; i++)
                    if (fr[i] != null) handOf[fr[i]] = new Vector2(RunHand[di, i % 8 * 2] + HandFixX[di], RunHand[di, i % 8 * 2 + 1] + HandFixY[di]);
            }

            canvas = new Cv { Recolor = recolor };
            frontR = MakeLayer("StarSwordFx front", canvas.SpriteFront);
            backR = MakeLayer("StarSwordFx back", canvas.SpriteBack);
            motor.ActionPlayed += OnActionPlayed;
            motor.HitPaused_TEMP += OnHitPaused_TEMP;
            combat.MeleeHitLanded += OnMeleeHit;
            return true;
        }

        static CharacterAnimSet.Clip FirstClip(CharacterAnimSet set)
        {
            return set != null && set.clips != null && set.clips.Count > 0 ? set.clips[0] : null;
        }

        SheetPx LoadSheet(string name)
        {
            var t = art.Sheet(name);
            if (t == null) return null;
            if (!t.isReadable) { Debug.LogWarning("[StarChildSwordFx] 이펙트 시트의 Read/Write가 꺼져 있다: " + name); return null; }
            return new SheetPx { px = t.GetPixels32(), w = t.width, h = t.height };
        }

        // 강공격 명중 그림 104x97 9칸, 기본 공격 명중 그림 68x51 6장 (3칸 x 2줄, 기준점 33,23).
        // 진화 형태의 이펙트 색이 있으면 색을 바꾼 텍스처에서 자른다.
        void BuildHitSprites()
        {
            foreach (var sp in hitSprites) if (sp != null) Destroy(sp);
            hitSprites.Clear();
            var hitTex = Recolored(art.Sheet("fx_hit"));
            hitBurst = null;
            if (hitTex != null)
            {
                hitBurst = new Sprite[HitBurstFrames.Length];
                var cells = new Sprite[9];
                for (int i = 0; i < HitBurstFrames.Length; i++)
                {
                    int f = HitBurstFrames[i];
                    if (cells[f] == null)
                    {
                        cells[f] = Sprite.Create(hitTex, new Rect(f % 3 * 104, hitTex.height - (f / 3 + 1) * 97, 104, 97), new Vector2(0.5f, 0.5f), Cv.PPU, 0, SpriteMeshType.FullRect);
                        hitSprites.Add(cells[f]);
                    }
                    hitBurst[i] = cells[f];
                }
            }
            var basicTex = Recolored(art.Sheet("fx_hit_basic"));
            basicHit = null;
            if (basicTex != null)
            {
                basicHit = new Sprite[6];
                for (int i = 0; i < 6; i++)
                {
                    basicHit[i] = Sprite.Create(basicTex, new Rect(i % 3 * 68, basicTex.height - (i / 3 + 1) * 51, 68, 51), new Vector2(33.5f / 68f, 1f - 23.5f / 51f), Cv.PPU, 0, SpriteMeshType.FullRect);
                    hitSprites.Add(basicHit[i]);
                }
            }
        }

        Texture2D Recolored(Texture2D t) => recolor != null ? recolor.Texture(t) : t;

        /// <summary>
        /// 진화 형태의 이펙트 색을 정한다 (null = 1단 색 그대로). 별자리 검·궤적·베기·모으기는 판에 찍을 때, 명중 그림은 텍스처째 바꾼다.
        /// 몸 그림과 번쩍임은 바꾸지 않는다.
        /// </summary>
        public void SetRecolor(FxRecolor r)
        {
            if (r == recolor) return;
            recolor = r;
            if (canvas != null) canvas.Recolor = r;
            if (art != null) BuildHitSprites();
            lastKey = long.MinValue;
        }

        SpriteRenderer MakeLayer(string name, Sprite s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body.transform, false);
            var r = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            r.sprite = s;
            r.enabled = false;
            return r;
        }

        void OnDestroy()
        {
            if (motor != null) { motor.ActionPlayed -= OnActionPlayed; motor.HitPaused_TEMP -= OnHitPaused_TEMP; }
            if (combat != null) { combat.MeleeHitLanded -= OnMeleeHit; combat.HideLocalSlashVfx = false; combat.HideLocalHealVfx = false; }
            if (healLifted && body != null) body.transform.localPosition -= new Vector3(0f, 1f / Cv.PPU, 0f);
            foreach (var o in made) if (o != null) Destroy(o);
            if (frontR != null) Destroy(frontR.gameObject);
            if (backR != null) Destroy(backR.gameObject);
            foreach (var b in bursts) if (b != null) Destroy(b.gameObject);
            foreach (var b in attackFx) if (b != null) Destroy(b.gameObject);
            canvas?.Destroy();
            foreach (var sp in hitSprites) if (sp != null) Destroy(sp);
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
            combat.HideLocalHealVfx = active;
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
        void Step_TEMP(float dist, float time)
        {
            if (!motor.MoveAttackFix_TEMP || motor.IsRemote || !motor.IsMoving) return;
            Vector2 move = motor.Input.Move;
            if (move.sqrMagnitude <= 0.01f) return;
            // 조준 반대쪽으로 물러나는 중이면 내딛지 않는다 (앞으로 베는 자세로 뒤로 밀려나 보인다).
            float dot = Vector2.Dot(move.normalized, motor.Aim);
            if (dot < -0.3f) return;
            if (dot < 0.5f) dist *= SideStepMul;
            motor.ApplyKnockback(move.normalized * dist, time);
        }

        /// <summary>TEMP(시험): 달리던 방향과 공격 방향이 크게 다르면 첫 장에 끼울 '돌아서는 그림'을 정한다.</summary>
        void SetupTurn_TEMP(Vector2 facing)
        {
            turnTicks = 0;
            if (motor.MoveAttackFix_TEMP && !motor.IsRemote && locoFacing.sqrMagnitude > 0.01f)
            {
                float ang = Vector2.SignedAngle(locoFacing, facing);
                if (Mathf.Abs(ang) >= 80f)
                {
                    Vector2 mid = Quaternion.Euler(0f, 0f, ang * 0.5f) * (Vector3)locoFacing;
                    turnSprite = baseSet.Rotation(Facing.ToDir5(mid, out turnFlip));
                    if (turnSprite != null) turnTicks = 1;
                }
            }
            locoFacing = facing;
        }

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration)
        {
            // TEMP(시험): 휘두르기 전에 구르기로 끊은 타는 세지 않는다 (판정도 안 나갔으므로 다음 공격이 같은 타부터 다시 나온다).
            if (action == PlayerAction.Dash && mode == Mode.Basic && step > 0 && motor.MoveAttackFix_TEMP
                && TlElapsed < HitTick(step, Data.Atk[dirIdx]) * Tick + 0.02f)
            {
                step--;
                if (step == 0) lastAttack = -99f;
            }
            // TEMP(시험): 공격을 구르기로 끊으면 '공격 중 제자리'가 구른 뒤까지 남지 않게 푼다 (구른 직후 제자리 달리기가 된다).
            if (action == PlayerAction.Dash && motor.MoveAttackFix_TEMP && !motor.IsRemote) motor.SlowMove(1f, 0f);
            mode = Mode.None;
            attackFxAt = -1f;
            if (!Active) return;
            if (action == PlayerAction.Attack)
            {
                step = NextStep;
                if (step == 1) marks.Clear();
                lastAttack = Time.time;
                markedThisStep = false;
                hitThisStep = false;
                basicBursts = 0;
                dirIdx = (int)Facing.ToDir5(facing, out tlFlip);
                tlLen = StepTicks(step, Data.Atk[dirIdx]);
                StartTimeline(Mode.Basic, duration);
                curCw = Hit1Clockwise[dirIdx] ^ tlFlip ^ (step == 2);
                if (AttackReadability.Enabled)
                {
                    attackFxStep = step;
                    attackFxAim = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector2.down;
                    attackFxCw = curCw;
                    attackFxAt = Time.time + Mathf.Max(0f, HitTick(step, Data.Atk[dirIdx]) * tlTick + 0.02f - 2f / AttackReadability.Fps);
                }
                // TEMP(시험, 미정이라 임시값): 조작감 옵션이 켜져 있으면 3타는 터지는 장(9장째, 0.36초)까지만 붙잡고, 마무리 4장은 다음 공격으로 끊을 수 있다.
                if (step == 3 && !motor.IsRemote) combat.ShortenAttackLock_TEMP(duration / 0.9f - Hit3LockTicks * tlTick);
                SetupTurn_TEMP(facing);
                Step_TEMP(step == 3 ? StepDist3 : StepDist, step == 3 ? StepTime3 : StepTime);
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
                SetupTurn_TEMP(facing);
                Step_TEMP(StepDistHeavy, StepTimeHeavy);
            }
            else if (action == PlayerAction.SkillE && motor.Config != null && motor.Config.eKind == SkillEKind.Heal)
            {
                // E 회복: 이펙트만 시작한다. 몸은 LateUpdate에서 대기 그림으로 바꾼다 (맨손 묶음에 E 그림이 없어 구르기 그림이 대신 나오기 때문).
                healStart = Time.time;
                lastKey = long.MinValue;
            }
        }

        // TEMP(시험): 내 캐릭터만 멈추는 히트스톱이 걸리면 공격 시간표를 지금 장에서 멈췄다가, 풀리면 그만큼 늦게 이어 간다 (몸과 검이 같은 장에서 같이 멈춘다).
        // tlStart만 미루면 멈추는 순간 그림이 1~2장 뒤로 감겼다가 다시 나왔다 (Unity에서 잼: 1타 휘두름 장 → 앞 장, 강공격 휘두름 → 준비 자세).
        void OnHitPaused_TEMP(float seconds)
        {
            if (mode != Mode.None)
            {
                if (Time.time >= tlHoldUntil) tlHoldAt = Time.time - tlStart;
                tlHoldUntil = Mathf.Max(tlHoldUntil, Time.time) + seconds;
                tlStart += seconds;
            }
            lastAttack += seconds;
        }

        /// <summary>시간표가 시작된 뒤 지난 시간. 히트스톱으로 멈춘 동안은 멈춘 순간 값 그대로다.</summary>
        float TlElapsed => Time.time < tlHoldUntil ? tlHoldAt : Time.time - tlStart;

        void StartTimeline(Mode m, float duration)
        {
            mode = m;
            tlStart = Time.time;
            tlHoldUntil = -1f;
            // 동작 길이 안에 모든 장이 들어가게 한다 (공격 속도가 빨라지면 장도 같이 빨라진다). 기본은 1장 0.04초.
            tlTick = duration > 0f ? Mathf.Min(Tick, duration / tlLen) : Tick;
            lastKey = long.MinValue;
        }

        void OnMeleeHit(Vector2 at, bool basic)
        {
            if (!Active) return;
            if (basic)
            {
                // TEMP(시험): 기본 공격이 맞으면 맞은 자리마다 작은 별이 튄다 (한 타에 4개까지). 강공격보다 작고 짧다 (0.3초).
                if (mode == Mode.Basic)
                {
                    if (!hitThisStep) { hitThisStep = true; lastKey = long.MinValue; }
                    // 화면 생동감(ScreenJuice) 켬: 여러 마리를 한 번에 치면 큰 별이 겹쳐 하얀 덩어리가 되어 눈부셨다 → 한 타에 2개까지 (끄면 예전 4개).
                    // TEMP(시험, 공격 가시성 2번): 켜져 있으면 큰 별 대신 작은 베기 불꽃 (맞은 적의 흰 번쩍임이 보이게). 작아서 4개까지.
                    var cut = AttackReadability.Enabled ? AttackReadability.Cut : null;
                    if (cut != null) { if (basicBursts < 4) { basicBursts++; Burst(cut, AttackReadability.Fps, at, !curCw); } }
                    else if (basicHit != null && basicBursts < (ScreenJuice.Enabled ? 2 : 4)) { basicBursts++; Burst(basicHit, 20f, at); }
                }
                // 1·2타가 맞으면 맞은 자리에 별을 하나씩 남긴다. 3타가 그 별과 칼끝을 이어 터뜨린다.
                if (mode != Mode.Basic || step >= 3 || markedThisStep || marks.Count >= 2) return;
                markedThisStep = true;
                marks.Add(new Mark { world = at + (step == 1 ? new Vector2(-5f, 6f) : new Vector2(6f, -3f)) / Cv.PPU, born = GlobalTick });
                lastKey = long.MinValue;
            }
            else if (Time.time - heavyAt < 0.5f && hitBurst != null && heavyBursts < 2)
            {
                // TEMP(시험): 강공격 명중 그림은 한 번에 2개까지 (6개에서 줄임), 그림도 작은 것으로 바꿨다 (큰 번쩍임 원반과 고리를 뺌).
                heavyBursts++;
                Burst(hitBurst, 1f / Tick, at);
            }
        }

        void Burst(Sprite[] frames, float fps, Vector2 at, bool flipX = false)
        {
            EnemyHitFx.Claim(at); // 이 자리에는 몹 공통 스파크를 내지 않는다
            VfxFlipbook fb = null;
            foreach (var b in bursts) if (b != null && !b.Playing) { fb = b; break; }
            if (fb == null) { fb = VfxFlipbook.Create(null, "StarSwordFx hit"); bursts.Add(fb); }
            // 맞은 적보다는 앞, 그 적보다 화면 아래쪽(앞)에 선 캐릭터보다는 뒤에 그린다 (YSort와 같은 식, 1칸 아래 기준).
            int order = Mathf.RoundToInt(-(at.y - 1f) * 32f) + 2;
            fb.Play(frames, fps, at, body.sortingLayerID, order, flipX, Vector3.zero);
        }

        /// <summary>TEMP(시험, 공격 가시성 1번): 1·2타 휘두르기 / 3타 찌르기 그림을 판정 기준점에 띄운다. 플레이어를 따라 움직인다.</summary>
        void SpawnAttackFx()
        {
            attackFxAt = -1f;
            float alpha = motor.IsRemote ? AstralKin.Combat.OtherPlayerFx.Alpha : 1f;
            if (alpha <= 0f) return;
            bool fx, fy;
            var frames = attackFxStep == 3 ? AttackReadability.Thrust(attackFxAim, out fx, out fy) : AttackReadability.Swing(attackFxAim, attackFxCw, out fx, out fy);
            if (frames == null) return;
            VfxFlipbook fb = null;
            foreach (var b in attackFx) if (b != null && !b.Playing) { fb = b; break; }
            if (fb == null) { fb = VfxFlipbook.Create(motor.transform, "StarSwordFx attack (TEMP)"); attackFx.Add(fb); }
            Vector3 at = motor.transform.position + Vector3.up * BodyHeight;
            at = new Vector3(Mathf.Round(at.x * Cv.PPU) / Cv.PPU, Mathf.Round(at.y * Cv.PPU) / Cv.PPU, 0f);
            // 그림의 판정 원은 1.6유닛. 수치가 다르면(아이템 등) 그만큼 키운다 (TEMP: 정수배가 아니면 픽셀이 조금 어긋난다).
            float range = motor.Config != null ? motor.Config.attackRange : AttackReadability.DrawnRange;
            float sc = Mathf.Abs(range - AttackReadability.DrawnRange) < 0.05f ? 1f : range / AttackReadability.DrawnRange;
            fb.transform.localScale = new Vector3(sc, sc, 1f);
            fb.Play(frames, AttackReadability.Fps, at, body.sortingLayerID, AttackFxOrder, fx, Vector3.zero);
            fb.Renderer.flipY = fy;
            fb.Renderer.color = new Color(1f, 1f, 1f, alpha);
        }

        void LateUpdate()
        {
            if (canvas == null || body == null) return;
            if (attackFxAt >= 0f && Time.time >= attackFxAt)
            {
                if (mode == Mode.Basic && AttackReadability.Enabled) SpawnAttackFx();
                else attackFxAt = -1f;
            }
            int tick = -1;
            if (mode != Mode.None)
            {
                // 마지막 장은 동작이 끝나 대기·달리기로 넘어갈 때까지 붙잡는다 (그 사이에 예전 공격 그림이 한 프레임 비치지 않게).
                tick = Mathf.Clamp(Mathf.FloorToInt(TlElapsed / tlTick), 0, tlLen - 1);
                var want = mode == Mode.Basic ? PlayerAction.Attack : PlayerAction.Heavy;
                if (animator.Current != want || !Active) { mode = Mode.None; tick = -1; }
            }

            if (mode == Mode.None && (animator.Current == PlayerAction.Idle || animator.Current == PlayerAction.Run)) locoFacing = animator.LastFacing;

            // E 회복 이펙트가 몇 장째인지 (-1 = 없음)
            int ht = -1;
            if (healStart >= 0f)
            {
                ht = Mathf.FloorToInt((Time.time - healStart) / Tick);
                if (ht < 0 || ht >= HealTicks || !Active) { ht = -1; healStart = -1f; }
            }

            // 구르는 동안에는 손의 별빛을 그리지 않는다 (구르는 몸 위에 떠 보인다).
            bool charging = mode == Mode.None && Active && combat.IsCharging && !motor.IsForcedMoving;
            bool turning = mode != Mode.None && tick < turnTicks;
            if (mode != Mode.None)
            {
                var s = turning ? turnSprite : BodyFrame(tick);
                if (s != null) body.sprite = s;
                body.flipX = turning ? turnFlip : tlFlip;
            }
            else if (Active && animator.Current == PlayerAction.SkillE && motor.Config != null && motor.Config.eKind == SkillEKind.Heal)
            {
                // E 회복은 시전 자세가 없다: 구르기 그림(E 그림이 없을 때의 대체) 대신 대기 그림을, 걷는 중이면 달리기 그림을 보인다.
                var clip = motor.IsMoving && runClip != null ? runClip : idleClip;
                var d5 = Facing.ToDir5(animator.LastFacing, out bool fl);
                var fr = clip != null ? clip.Get(d5) : null;
                if (fr != null && fr.Length > 0)
                {
                    body.sprite = fr[Mathf.FloorToInt(Time.time * Mathf.Max(1f, clip.fps)) % fr.Length];
                    body.flipX = fl;
                }
            }
            // 회복 순간(5장)에는 몸이 하얗게 번쩍이고, 다음 장에는 약하게 빛난다. 3~5장에는 몸이 1px 떠오른다.
            if (ht >= 0 && mode == Mode.None && (ht == 5 || ht == 6))
            {
                var lit = Lit(body.sprite, ht == 5);
                if (lit != null) body.sprite = lit;
            }
            bool lift = ht >= 3 && ht <= 5 && mode == Mode.None && body.transform != motor.transform;
            if (lift != healLifted)
            {
                healLifted = lift;
                body.transform.localPosition += new Vector3(0f, (lift ? 1f : -1f) / Cv.PPU, 0f);
                var keep = new Vector3(0f, lift ? -1f / Cv.PPU : 0f, 0f);   // 발밑 원은 같이 떠오르지 않는다
                frontR.transform.localPosition = keep;
                backR.transform.localPosition = keep;
            }
            bool flip = mode != Mode.None ? tlFlip : body.flipX;

            // 다시 그릴 필요가 있을 때만 그린다: 장이 바뀌었거나, 반짝이는 것이 있을 때는 0.04초마다.
            int gt = GlobalTick;
            bool anim = charging || marks.Count > 0;
            long key = ((long)(ht + 1) << 48) | ((long)mode << 40) | ((long)(tick + 1) << 28) | (flip ? 1L << 27 : 0) | (charging ? 1L << 26 : 0) | (uint)(anim ? gt & 0xffffff : 0);
            if (mode == Mode.None && !anim && ht < 0) key = 0;
            // 적에게 남긴 별은 월드에 붙어 있어서, 내가 움직이면 판 안에서의 자리가 매 프레임 바뀐다.
            if (key != lastKey || marks.Count > 0)
            {
                lastKey = key;
                canvas.Begin();
                canvas.Twinkle = gt;
                if (mode == Mode.Basic && !turning) DrawBasic(tick, flip, gt);
                else if (mode == Mode.Heavy && !turning) DrawHeavy(tick);
                else
                {
                    if (charging) DrawCharging(gt);
                    if (marks.Count > 0) { canvas.Layer(false); DrawMarks(flip, gt, false); }
                }
                // 회복 이펙트 그림(StarChildSkillFx)이 있으면 점과 선으로 그리던 예전 이펙트는 그리지 않는다 (몸 번쩍임과 1px 뜨는 것만 남긴다).
                if (ht >= 0 && !HealArt) DrawHeal(ht, (int)Facing.ToDir5(animator.LastFacing, out _));
                canvas.End();
            }

            // 다른 사람의 플레이어면 옵션 '다른 사람 이펙트'를 따른다 (줄임 = 옅게, 끔 = 검·궤적을 그리지 않음. 몸 동작은 그대로).
            float alpha = motor.IsRemote ? AstralKin.Combat.OtherPlayerFx.Alpha : 1f;
            frontR.enabled = canvas.HasFront && alpha > 0f;
            backR.enabled = canvas.HasBack && alpha > 0f;
            frontR.color = backR.color = new Color(1f, 1f, 1f, alpha);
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
            // R 검기 강화 중(목업 v3): 검이 조금 길어지고(30px), 궤적 안쪽에 하늘색 줄 두 개, 별 마디와 칼끝에 금색 점이 붙는다.
            bool buffed = combat != null && combat.UltBuffActive;
            float len = buffed ? 30f : SwordLen;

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
                    Vector2 TipQ(float q, float dl = 0f) { var f = Fq(q); float d = Th(q); return new Vector2(f.x + (len + dl) * Cos(d), f.y + (len + dl) * 0.5f * Sin(d)); }
                    void Trail(float q0, float q1, Color32 col, int every, int nodes, float dl = 0f)
                    {
                        if (AttackReadability.Enabled) return; // TEMP(시험): 새 휘두르기 그림이 궤적을 대신한다 (검 그림은 그대로)
                        const int n = 24;
                        for (int i = 0; i < n; i++)
                        {
                            float a = q0 + (q1 - q0) * i / n, b = q0 + (q1 - q0) * (i + 1) / n;
                            Vector2 p = TipQ(a, dl), r = TipQ(b, dl);
                            c.LayerByAngle(Th((a + b) / 2f));
                            c.Line(p.x, p.y, r.x, r.y, col, every);
                        }
                        if (nodes < 0) return;
                        foreach (float q in new[] { 0f, 0.34f, 0.67f, 1f })
                        {
                            if (q < Mathf.Min(q0, q1) - 1e-6f || q > Mathf.Max(q0, q1) + 1e-6f) continue;
                            var p = TipQ(q);
                            c.LayerByAngle(Th(q));
                            c.Plus(p.x, p.y, nodes, Cv.Wh, buffed ? Cv.G : Cv.L);
                            if (buffed && nodes > 0) c.Gold(p.x, p.y, 1);
                        }
                    }
                    void Main(float q0, float q1, Color32 col)
                    {
                        if (buffed) { Trail(q0, q1, Cv.B, 0, -1, -4f); Trail(q0, q1, Cv.Cy, 0, -1, -2f); }
                        Trail(q0, q1, buffed ? Cv.Wh : col, 0, 1);
                    }
                    void Blade(float q, int stage = 3, int tw = 0)
                    {
                        var m = tk.frame < fists.Length ? fists[tk.frame] : new Vector2(-1f, -1f);
                        Vector2 f = m.x >= 0f ? Px(m) : Fq(q);
                        float d = Th(q);
                        c.LayerByAngle(d);
                        c.Sword(f, Cos(d), 0.5f * Sin(d), len, false, stage, tw, Cv.Base, true);
                        if (buffed && stage >= 3)
                        {
                            float tx = f.x + len * Cos(d), ty = f.y + len * 0.5f * Sin(d);
                            c.Set(f.x + (tx - f.x) * 0.3f, f.y + (ty - f.y) * 0.3f, Cv.G);
                            c.Set(f.x + (tx - f.x) * 0.6f, f.y + (ty - f.y) * 0.6f, Cv.G);
                            c.Plus(tx, ty, 2, Cv.Wh, Cv.Cy);
                            c.Gold(tx, ty, 1);
                        }
                    }
                    // TEMP(시험): 1·2타가 맞았으면 멈추는 장과 그다음 장에서 검과 궤적이 좌우로 1px 떤다 (강공격은 2px, 3타는 별을 이을 때 떤다).
                    if (hitThisStep) c.Shake = tk.ph == Data.Ph.Stop || tk.ph == Data.Ph.StopA ? 1 : tk.ph == Data.Ph.Follow ? -1 : 0;
                    switch (tk.ph)
                    {
                        case Data.Ph.Ready:
                            // 검은 휘두르려고 팔을 당기는 그림에서 생긴다: 별이 켜지고(0), 흐린 선으로 이어진 뒤(1) 휘두를 때 완성.
                            if (step == 1) Blade(0f, tick + 1 < list.Length && list[tick + 1].ph == Data.Ph.Ready ? 0 : 1, tick);
                            else Blade(0f);
                            break;
                        case Data.Ph.Ready2: Blade(0f, 1); break;
                        case Data.Ph.SwingA: Main(0f, hq, Cv.V); Blade(hq); break;
                        case Data.Ph.StopA: Main(0f, hq, Cv.B); Blade(hq); break;
                        case Data.Ph.SwingB: Trail(0f, hq, Cv.D, 2, -1); Main(hq, 1f, Cv.V); Blade(1f); break;
                        case Data.Ph.Swing: Main(0f, 1f, Cv.V); Blade(1f); break;
                        case Data.Ph.Stop: Main(0f, 1f, Cv.B); Blade(1f); break;
                        case Data.Ph.Follow: Trail(step == 1 ? hq % 1f : 0f, 1f, buffed ? Cv.Cy : Cv.D, buffed ? 2 : 3, 0); break;
                        case Data.Ph.Rec:
                            if (AttackReadability.Enabled) break;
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
                if (buffed && linkOrBurst && hasTip) { c.Layer(false); c.Plus(tip.x, tip.y, 2, Cv.Wh, Cv.Cy); c.Gold(tip.x, tip.y, 2); }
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
                case HP.Swing: HeavyBlade(d.fa, d.th - 35f, full, turnTicks > 0 ? 2 : 3); break;   // 첫 장이 돌아서는 그림이었으면 여기서 번쩍이며 생긴다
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
            // 지금 보이는 대기·달리기 그림의 주먹 자리에 맞춘다 (걸으면 주먹을 따라 움직인다).
            if (body.sprite != null && handOf.TryGetValue(body.sprite, out var hp)) { hx = hp.x; hy = hp.y; }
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

        // ---- E 회복 이펙트 ----
        static readonly int[] DustA = new int[10], DustR = new int[10], DustH = new int[10];
        static readonly int[] RiseX = { -10, 9, -3, 13, -14 }, RiseY = { -30, -36, -44, -24, -20 }, RiseS = { 0, 1, 0, 2, 1 };
        static readonly bool[] RiseBig = { false, true, false, false, true };
        static readonly int[] RingRx = { 16, 22, 28, 33 }, RingRy = { 7, 9, 11, 13 };
        readonly float[] nodeX = new float[5], nodeY = new float[5];

        static StarChildSwordFx()
        {
            for (int i = 0; i < 10; i++) { DustA[i] = i * 97 % 360; DustR[i] = 16 + i * 7 % 9; DustH[i] = 30 + i * 13 % 14; }
        }

        /// <summary>발 선보다 위쪽 점은 몸 뒤에, 아래쪽 점은 발 앞에 찍는다.</summary>
        void GSet(float x, float y, Color32 col)
        {
            canvas.Layer(Mathf.FloorToInt(y + 0.5f) < HealFy);
            canvas.Set(x, y, col);
        }

        void GLine(float x0, float y0, float x1, float y1, Color32 col, int every)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 0.5f));
            for (int i = 0; i <= n; i++)
            {
                if (every > 0 && i % every != 0) continue;
                GSet(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, col);
            }
        }

        void Sq(float x, float y, Color32 a, Color32 b)
        {
            canvas.Set(x, y, a); canvas.Set(x + 1, y, b); canvas.Set(x, y + 1, b); canvas.Set(x + 1, y + 1, b);
        }

        /// <summary>E 회복 h장째(0~11): 발밑 별자리 원, 모이는 별가루, 퍼지는 별빛 고리, 올라가는 별.</summary>
        void DrawHeal(int h, int dir)
        {
            var c = canvas;
            float FX = HealFx[Mathf.Clamp(dir, 0, 4)], FY = HealFy, CY = HealCy;
            // 1) 발밑 별자리 원 (0~9장): 별 5개를 잇는 선과 둘레 점. 0~3장에 그려지고 7~9장에 흐려진다.
            if (h <= 9)
            {
                const float rx = 19f, ry = 7f;
                float prog = Mathf.Min(1f, (h + 1) / 4f);
                Color32 col = h <= 5 ? Cv.B : h <= 7 ? Cv.D : Cv.D3;
                int every = h >= 8 ? 2 : 0;
                for (int i = 0; i < 5; i++) { nodeX[i] = FX + rx * Cos(i * 72 - 90); nodeY[i] = FY + ry * Sin(i * 72 - 90); }
                for (int i = 0; i < 5 * prog; i++)
                {
                    int q = (i + 2) % 5;
                    float part = Mathf.Min(1f, 5 * prog - i);
                    GLine(nodeX[i], nodeY[i], nodeX[i] + (nodeX[q] - nodeX[i]) * part, nodeY[i] + (nodeY[q] - nodeY[i]) * part, col, every);
                }
                for (int d = 0; d < 360 * prog; d += 10)
                    if (h < 8 || d % 20 == 0) GSet(FX + rx * Cos(d - 90), FY + ry * Sin(d - 90), h <= 5 ? Cv.D : Cv.D3);
                for (int i = 0; i < 5; i++)
                {
                    if (i >= 5 * prog + 0.5f) continue;
                    c.Layer(Mathf.FloorToInt(nodeY[i] + 0.5f) < HealFy);
                    c.Plus(nodeX[i], nodeY[i], h == 5 ? 1 : 0, h <= 6 ? Cv.Wh : Cv.D, Cv.L);
                }
            }
            // 2) 위에서 몸으로 모이는 별가루 (0~4장)
            if (h <= 4)
            {
                c.Layer(false);
                for (int i = 0; i < 10; i++)
                {
                    float k = (h + i % 3 * 0.5f) / 5f;
                    if (k > 1f) continue;
                    float r = DustR[i] * (1f - k), yy = CY - DustH[i] * (1f - k);
                    float x = FX + r * Cos(DustA[i]), y = yy + r * 0.4f * Sin(DustA[i]);
                    Color32 col = k > 0.6f ? Cv.Wh : i % 3 == 0 ? Cv.G : Cv.B;
                    if (i % 4 == 0 && k < 0.7f) c.Plus(x, y, 1, Cv.Wh, col);
                    else Sq(x, y, Cv.Wh, col);
                }
            }
            // 3) 퍼지는 별빛 고리 (5~8장): 하양, 하늘색, 보라, 남색
            if (h >= 5 && h <= 8)
            {
                int k = h - 5;
                Color32 col = k == 0 ? Cv.Wh : k == 1 ? Cv.B : k == 2 ? Cv.D : Cv.D3;
                int stepDeg = k < 2 ? 8 : 16;
                for (int d = 0; d < 360; d += stepDeg)
                {
                    float x = FX + RingRx[k] * Cos(d), y = FY - 2 + RingRy[k] * Sin(d);
                    c.Layer(Sin(d) < 0f);
                    if (k == 0 && d % 24 == 0) c.Plus(x, y, 1, Cv.Wh, Cv.L);
                    else c.Set(x, y, col);
                }
            }
            // 4) 올라가며 사라지는 별 5개 (5~11장)
            if (h >= 5)
            {
                c.Layer(false);
                for (int i = 0; i < 5; i++)
                {
                    int k = h - 5 - RiseS[i];
                    if (k < 0 || k > 5) continue;
                    bool gold = i == 1 || i == 4;
                    Color32 own = gold ? Cv.G : i == 2 ? Cv.Cy : Cv.B;
                    float x = FX + RiseX[i], y = CY + RiseY[i] * 0.6f - k * 3;
                    if (k < 2) c.Plus(x, y, RiseBig[i] ? 2 : 1, Cv.Wh, RiseBig[i] && k == 0 ? own : k < 1 ? Cv.L : own);
                    else if (k < 4) c.Plus(x, y, 1, own, gold ? Cv.O : Cv.D);
                    else Sq(x, y, Cv.D, Cv.D);
                }
            }
        }

        static Color32 Lighten(Color32 p, float k)
        {
            float r = p.r + (246 - p.r) * k, g = p.g + (253 - p.g) * k, b = p.b + (253 - p.b) * k;
            int best = Palette[0];
            float bd = float.MaxValue;
            for (int i = 0; i < Palette.Length; i++)
            {
                int q = Palette[i];
                float dr = ((q >> 16) & 255) - r, dg = ((q >> 8) & 255) - g, db = (q & 255) - b;
                float dd = dr * dr + dg * dg + db * db;
                if (dd < bd) { bd = dd; best = q; }
            }
            return new Color32((byte)(best >> 16), (byte)(best >> 8), (byte)best, 255);
        }

        /// <summary>
        /// 회복 순간의 몸 그림을 만든다 (한 번 만들어 두고 다시 쓴다). flash: 45% 밝히고 바깥 외곽선은 하늘색. 아니면 20% 밝히고 위쪽 외곽선만 보라.
        /// 그림을 읽을 수 없으면(Read/Write 꺼짐) null을 돌려주고, 그때는 번쩍임 없이 이펙트만 나온다.
        /// </summary>
        public Sprite Lit(Sprite s, bool flash)
        {
            if (s == null) return null;
            var cache = flash ? flashCache : glowCache;
            if (cache.TryGetValue(s, out var done)) return done;
            Sprite result = null;
            var tex = s.texture;
            if (tex != null && tex.isReadable && !s.packed)
            {
                try
                {
                    // 그림 전체 칸(80x80)을 읽는다. textureRect는 투명한 가장자리를 잘라 낸 칸이라, 그대로 쓰면 원래 기준점과 어긋나 몸이 옆·아래로 밀려 그려진다.
                    var rc = s.rect;
                    int w = Mathf.RoundToInt(rc.width), h = Mathf.RoundToInt(rc.height), x0 = Mathf.RoundToInt(rc.x), y0 = Mathf.RoundToInt(rc.y), tw = tex.width;
                    var src = tex.GetPixels32();
                    var dst = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            Color32 p = src[(y0 + y) * tw + x0 + x];
                            if (p.a == 0) continue;
                            bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
                                || src[(y0 + y) * tw + x0 + x - 1].a == 0 || src[(y0 + y) * tw + x0 + x + 1].a == 0
                                || src[(y0 + y - 1) * tw + x0 + x].a == 0 || src[(y0 + y + 1) * tw + x0 + x].a == 0;
                            int lum = (p.r + p.g + p.b) / 3;
                            bool upper = h - 1 - y < h * 0.55f;   // 그림의 위쪽 (텍스처는 아래 줄부터)
                            if (flash) { if (edge && lum < 40) p = Cv.B; else if (lum >= 40) p = Lighten(p, 0.45f); }
                            else { if (edge && lum < 40 && upper) p = Cv.D; else if (lum >= 40) p = Lighten(p, 0.2f); }
                            p.a = 255;
                            dst[y * w + x] = p;
                        }
                    var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    t2.SetPixels32(dst);
                    t2.Apply(false);
                    // 원래 그림처럼 Tight 메시(가장자리 1칸)로 만든다. 발밑 고리(PlayerVisibility)가 메시의 맨 아래로 발 위치를 찾기 때문에, FullRect면 고리가 발보다 아래로 내려간다.
                    result = Sprite.Create(t2, new Rect(0, 0, w, h), new Vector2(s.pivot.x / w, s.pivot.y / h), s.pixelsPerUnit, 1, SpriteMeshType.Tight);
                    result.hideFlags = HideFlags.HideAndDontSave;
                    made.Add(t2);
                    made.Add(result);
                }
                catch (System.Exception) { result = null; }
            }
            cache[s] = result;
            return result;
        }
    }
}
