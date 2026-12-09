using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.Player.StarChild
{
    /// <summary>
    /// 별의 아이(맨손 몸)의 Q 초승달 검기, R 검기 강화, E 회복을 1단 확정 이펙트 그림으로 보여 준다 (StarChildKit이 붙인다).
    /// - Q 검기: 은색 초승달 그림 8장(15fps)이 검기를 따라 날아간다. 그림은 16방향 중 가장 가까운 방향을 쓴다 (4방향 그림을 90도씩 돌려 씀).
    /// - R 검기 강화(목업 v3): 시전 0.4초 동안 발밑 시전 그림(14장, 20fps), 남동·남서를 볼 때는 주먹을 들어 별의 검이 맺히는 몸 그림 10장,
    ///   강화 중에는 몸 앞뒤의 별빛 오라(12장, 12fps, 끝나기 0.32초 전부터 깜빡임), 기본 공격마다 나가는 하늘색 초승달 검기.
    /// - 검기가 적에게 맞으면 그 자리에 명중 그림 8장(16fps).
    /// 판정, 데미지, 쿨타임, 네트워크는 PlayerCombat 그대로다. Q만 검기가 0.1초 늦게 나가게 한다 (몸이 검을 휘두르는 순간에 맞춤, 미정이라 임시값).
    /// 다른 사람의 플레이어에도 붙는다 (받은 신호로 같은 그림, 옵션 '다른 사람 이펙트'를 따른다). R 시전 몸 그림은 남동(뒤집어서 남서)만 있다.
    /// 그림은 Assets/Art/Effects/StarChild (StarChildArt.sheets). 진화 형태의 이펙트 색은 SetRecolor로 바꾼다 (R 시전 몸 그림은 몸이라 그대로).
    /// </summary>
    [DefaultExecutionOrder(50)] // 별자리 검 컴포넌트(0)가 몸 그림을 정한 뒤, 플레이어 표시(10000)보다는 먼저
    public class StarChildSkillFx : MonoBehaviour
    {
        const float PPU = 32f, Tick = 0.04f;
        const int FootBelowPivot = 23;   // 몸 그림의 기준점에서 발 선까지 (px)
        const int CastTicks = 10;        // 시전 몸 그림 10장 = 0.4초
        const int CastStrikeTick = 5;    // 빛기둥이 터지는 장: 몸이 번쩍이고 그 다음 장부터 오라가 켜진다

        [Tooltip("TEMP(미정이라 임시값): Q를 누른 뒤 검기가 나갈 때까지 (초). 몸이 검을 휘두르는 순간에 맞춘다.")]
        public float qFireDelay = 0.1f;

        PlayerMotor motor;
        PlayerCombat combat;
        DirectionalSpriteAnimator animator;
        CharacterAnimSet baseSet;
        StarChildSwordFx sword;
        StarChildArt art;
        FxRecolor recolor;
        readonly List<Object> recolored = new List<Object>();
        SpriteRenderer body, castBackR, castFrontR, auraBackR, auraFrontR, healBackR, healFrontR;
        CharacterAnimSet.Clip idleClip, runClip;

        readonly Sprite[][] qWave = new Sprite[4][], rWave = new Sprite[4][];
        Sprite[] hitFrames, castBack, castFront, auraBack, auraFront, castBody, healBack, healFront;
        float healStart = -1f;
        const int HealFrames = 14;
        const float HealFps = 20f;   // TEMP(미정이라 임시값): 14장을 0.7초에 재생
        readonly List<VfxFlipbook> hits = new List<VfxFlipbook>();
        readonly List<Object> made = new List<Object>();

        bool active;
        float castStart = -1f;
        bool castUsesBody, castFlip;

        // 방향별 몸 가운데가 기준점에서 벗어난 정도 (px, S·SE·E·NE·N). 시전 그림과 오라를 몸 가운데에 맞춘다.
        static readonly int[] CenterX = { -1, 0, -3, -2, -1 };

        public void Init(PlayerMotor m, PlayerCombat c, DirectionalSpriteAnimator a, StarChildArt artSet, StarChildSwordFx swordFx)
        {
            motor = m; combat = c; animator = a; art = artSet; sword = swordFx;
            baseSet = art != null ? art.bodySet : null;
            body = a != null ? a.GetComponentInChildren<SpriteRenderer>() : null;
            if (motor == null || combat == null || body == null || baseSet == null) { enabled = false; return; }

            BuildEffectSprites();
            if (sword != null) sword.HealArt = healBack != null && healFront != null;
            // 시전 몸 그림(남동): 96x112 칸. 대기 그림(80x80)의 (0,0)이 칸의 (8,24)에 오므로 기준점도 그만큼 옮긴다.
            idleClip = baseSet.Find(PlayerAction.Idle);
            runClip = baseSet.Find(PlayerAction.Run);
            var seIdle = idleClip != null ? idleClip.Get(Dir5.SE) : null;
            // 대기 그림이 80x80보다 작으면(지금 남동은 76x76, 80x80 가운데를 자른 것) 잘린 만큼 기준점을 80x80 칸 기준으로 옮긴다.
            // 이걸 빼면 시전 몸 그림이 대기 그림보다 2px 떠서 시작·끝에 몸이 튄다 (Unity에서 발 줄을 재서 확인).
            float pivotFromBottom = seIdle != null && seIdle.Length > 0 && seIdle[0] != null
                ? seIdle[0].pivot.y + (80f - seIdle[0].rect.height) * 0.5f : 36.84f;
            // 몸 그림 자리에 들어가므로 원래 몸 그림처럼 Tight 메시로 만든다. 발밑 고리(PlayerVisibility)가 메시 맨 아래로 발을 찾아서,
            // FullRect면 시전하는 동안 고리가 발보다 19px 아래로 내려갔다 (Unity에서 잼).
            castBody = Slice("fx_rcast_body_se", 96, 112, CastTicks, new Vector2(0.5f, (pivotFromBottom + 8f) / 112f), true, false);

            castBackR = MakeLayer("StarChildFx cast back");
            castFrontR = MakeLayer("StarChildFx cast front");
            auraBackR = MakeLayer("StarChildFx aura back");
            auraFrontR = MakeLayer("StarChildFx aura front");
            healBackR = MakeLayer("StarChildFx heal back");
            healFrontR = MakeLayer("StarChildFx heal front");

            motor.ActionPlayed += OnActionPlayed;
            combat.WaveSpawned += OnWaveSpawned;
        }

        // 이펙트 그림을 시트에서 자른다. 진화 형태의 이펙트 색이 있으면 색을 바꾼 텍스처에서 자른다 (SetRecolor가 다시 부른다).
        void BuildEffectSprites()
        {
            foreach (var o in recolored) if (o != null) Destroy(o);
            recolored.Clear();
            string[] ang = { "a0", "a22", "a45", "a67" };
            for (int i = 0; i < 4; i++)
            {
                qWave[i] = Slice("fx_qwave_" + ang[i], 120, 120, 8, new Vector2(0.5f, 0.5f));
                rWave[i] = Slice("fx_rwave_" + ang[i], 96, 96, 8, new Vector2(0.5f, 0.5f));
            }
            hitFrames = Slice("fx_rhit", 56, 51, 8, new Vector2(25.5f / 56f, 1f - 27.5f / 51f));
            // 시전 그림과 오라는 칸의 '발 줄'(시전 106, 오라 88)이 발 선에 오게 기준점을 잡는다.
            var castPivot = new Vector2(0.5f, (131f - (106f - FootBelowPivot)) / 131f);
            castBack = Slice("fx_rcast_back", 116, 131, 14, castPivot);
            castFront = Slice("fx_rcast_front", 116, 131, 14, castPivot);
            var auraPivot = new Vector2(0.5f, (103f - (88f - FootBelowPivot)) / 103f);
            auraBack = Slice("fx_raura_back", 68, 103, 12, auraPivot);
            auraFront = Slice("fx_raura_front", 68, 103, 12, auraPivot);
            // E 회복: 73x91 칸 14장 (4칸씩), 발 줄 75. 몸 뒤(빛기둥, 발밑 고리)와 몸 앞(올라가는 고리, 별가루, 금빛 반짝임).
            var healPivot = new Vector2(0.5f, (91f - (75f - FootBelowPivot)) / 91f);
            healBack = Slice("fx_eheal_back", 73, 91, HealFrames, healPivot);
            healFront = Slice("fx_eheal_front", 73, 91, HealFrames, healPivot);
        }

        /// <summary>진화 형태의 이펙트 색을 정한다 (null = 1단 색 그대로). 날아가는 중인 검기도 다음 장부터 새 색이다.</summary>
        public void SetRecolor(FxRecolor r)
        {
            if (r == recolor) return;
            recolor = r;
            if (art != null && baseSet != null) BuildEffectSprites();
        }

        Sprite[] Slice(string name, int fw, int fh, int count, Vector2 pivot, bool tight = false, bool effect = true)
        {
            var tex = art.Sheet(name);
            if (tex == null) return null;
            if (effect && recolor != null) tex = recolor.Texture(tex);
            int cols = Mathf.Max(1, tex.width / fw);
            var frames = new Sprite[count];
            for (int f = 0; f < count; f++)
            {
                frames[f] = Sprite.Create(tex, new Rect(f % cols * fw, tex.height - (f / cols + 1) * fh, fw, fh), pivot, PPU, tight ? 1u : 0u, tight ? SpriteMeshType.Tight : SpriteMeshType.FullRect);
                frames[f].hideFlags = HideFlags.HideAndDontSave;
                (effect ? recolored : made).Add(frames[f]);
            }
            return frames;
        }

        SpriteRenderer MakeLayer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body.transform, false);
            var r = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            r.enabled = false;
            return r;
        }

        void OnDestroy()
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
            if (combat != null) { combat.WaveSpawned -= OnWaveSpawned; combat.HideLocalUltVfx = false; combat.QFireDelay_TEMP = 0f; }
            foreach (var r in new[] { castBackR, castFrontR, auraBackR, auraFrontR, healBackR, healFrontR }) if (r != null) Destroy(r.gameObject);
            foreach (var h in hits) if (h != null) Destroy(h.gameObject);
            foreach (var o in made) if (o != null) Destroy(o);
            foreach (var o in recolored) if (o != null) Destroy(o);
        }

        void Update()
        {
            if (combat == null || animator == null) return;
            active = animator.AnimSet == baseSet;
            combat.HideLocalUltVfx = active;
            // 다른 사람의 플레이어는 검기를 직접 쏘지 않는다 (보여 주기용 검기는 받은 신호로 바로 나온다).
            combat.QFireDelay_TEMP = active && !motor.IsRemote ? Mathf.Max(0f, qFireDelay) : 0f;
        }

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration)
        {
            if (action == PlayerAction.SkillE && active && healBack != null && motor.Config != null && motor.Config.eKind == SkillEKind.Heal)
                healStart = Time.time;
            if (action == PlayerAction.Ult && active && motor.Config != null && motor.Config.ultKind == UltKind.BladeWaves)
            {
                castStart = Time.time;
                var d = Facing.ToDir5(facing, out castFlip);
                castUsesBody = d == Dir5.SE && castBody != null;
            }
            else if (action != PlayerAction.Ult) castUsesBody = false; // 다른 동작이 끼어들면 시전 몸 그림은 그만 (발밑 시전 그림은 끝까지 재생)
        }

        // ---- 검기 ----
        void OnWaveSpawned(CrescentWave wave, PlayerCombat.CastKind kind)
        {
            if (!active || wave == null) return;
            bool ult = kind == PlayerCombat.CastKind.UltWave;
            var sheets = ult ? rWave : qWave;
            if (sheets[0] == null) return;
            var old = wave.GetComponent<SpriteRenderer>();
            if (old != null) old.enabled = false;
            var go = new GameObject("StarChildFx wave art");
            // 검기 오브젝트의 크기는 기본이 Q 1, R 0.8이다. 아이템·형태로 커진 만큼만 그림도 키운다.
            float scale = wave.transform.localScale.x / (ult ? 0.8f : 1f);
            go.AddComponent<WaveArt>().Init(wave, sheets, body.sortingLayerID, scale, motor.IsRemote);
            if (hitFrames != null) wave.TargetHit += (t, amount) => { if (t != null) SpawnHit(t.HitPoint); };
        }

        void SpawnHit(Vector2 at)
        {
            EnemyHitFx.Claim(at); // 이 자리에는 몹 공통 스파크를 내지 않는다
            VfxFlipbook fb = null;
            foreach (var h in hits) if (h != null && !h.Playing) { fb = h; break; }
            if (fb == null)
            {
                if (hits.Count >= 12) return;
                fb = VfxFlipbook.Create(null, "StarChildFx wave hit");
                hits.Add(fb);
            }
            // 맞은 적보다는 앞, 그 적보다 화면 아래쪽(앞)에 선 캐릭터보다는 뒤 (강공격 명중 그림과 같은 식).
            int order = Mathf.RoundToInt(-(at.y - 1f) * 32f) + 2;
            fb.Play(hitFrames, 16f, at, body.sortingLayerID, order, false, Vector3.zero);
        }

        /// <summary>검기 하나를 따라다니며 그림을 재생한다. 검기가 사라지면 같이 사라진다.</summary>
        class WaveArt : MonoBehaviour
        {
            CrescentWave wave;
            Sprite[][] sheets;
            SpriteRenderer sr;
            float born;
            bool remote;

            public void Init(CrescentWave w, Sprite[][] s, int layer, float scale, bool fromRemote)
            {
                wave = w; sheets = s; born = Time.time; remote = fromRemote;
                sr = AstralKin.Vfx.FxGlow.Apply(gameObject.AddComponent<SpriteRenderer>());
                sr.sortingLayerID = layer;
                transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);
                LateUpdate();
            }

            void LateUpdate()
            {
                if (wave == null) { Destroy(gameObject); return; }
                Vector2 v = wave.Velocity;
                Vector3 p = wave.transform.position;
                // 16방향 중 가장 가까운 방향: 0·22.5·45·67.5도 그림을 90도씩 돌려 쓴다 (90도 회전은 픽셀이 뭉개지지 않는다).
                int k = ((Mathf.RoundToInt(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg / 22.5f) % 16) + 16) % 16;
                var frames = sheets[k % 4] ?? sheets[0];
                sr.sprite = frames[Mathf.FloorToInt((Time.time - born) * 15f) % frames.Length];
                transform.rotation = Quaternion.Euler(0f, 0f, 90f * (k / 4));
                transform.position = new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU, p.z);
                // 검기는 몸 높이(발에서 0.6유닛 위)로 날아간다. 발 자리 기준으로 캐릭터·적과 앞뒤를 가린다.
                sr.sortingOrder = Mathf.RoundToInt(-(p.y - 0.6f) * 32f) + 1;
                // 다른 사람이 쏜 검기면 옵션 '다른 사람 이펙트'를 따른다.
                float a = remote ? OtherPlayerFx.Alpha : 1f;
                sr.enabled = a > 0f;
                sr.color = new Color(1f, 1f, 1f, a);
            }
        }

        // ---- R 시전과 오라 ----
        void LateUpdate()
        {
            if (body == null || combat == null) return;
            var d5 = Facing.ToDir5(animator.LastFacing, out bool flip);
            float cx = CenterX[(int)d5] / PPU * (flip ? -1f : 1f);

            int cu = castStart >= 0f ? Mathf.FloorToInt((Time.time - castStart) / Tick) : -1;
            bool casting = cu >= 0 && cu < CastTicks && animator.Current == PlayerAction.Ult;

            // 몸: R 그림이 없어 예전 검 든 공격 그림이 대신 나오므로 바꿔 끼운다.
            // 남동·남서는 주먹을 드는 시전 그림 10장, 다른 방향은 대기(걷는 중이면 달리기) 그림에 번쩍임만.
            if (animator.Current == PlayerAction.Ult && active)
            {
                if (casting && castUsesBody)
                {
                    body.sprite = castBody[cu];
                    body.flipX = castFlip;
                    flip = castFlip;
                    cx = 0f;
                }
                else
                {
                    var clip = motor.IsMoving && runClip != null ? runClip : idleClip;
                    var fr = clip != null ? clip.Get(d5) : null;
                    if (fr != null && fr.Length > 0)
                    {
                        var s = fr[Mathf.FloorToInt(Time.time * Mathf.Max(1f, clip.fps)) % fr.Length];
                        if (sword != null && (cu == CastStrikeTick || cu == CastStrikeTick + 1))
                        {
                            var lit = sword.Lit(s, cu == CastStrikeTick);
                            if (lit != null) s = lit;
                        }
                        if (s != null) body.sprite = s;
                        body.flipX = flip;
                    }
                }
            }

            // 발밑 시전 그림: 20fps 14장 (0.7초). 시전 동작(0.4초)이 끝난 뒤에도 고리가 퍼지는 장까지 재생한다.
            int ef = castStart >= 0f ? Mathf.FloorToInt((Time.time - castStart) * 20f) : -1;
            bool castOn = ef >= 0 && ef < 14 && castBack != null && castFront != null && !motor.IsDowned;
            if (!castOn && ef >= 14) castStart = -1f;
            castBackR.enabled = castFrontR.enabled = castOn;
            if (castOn)
            {
                castBackR.sprite = castBack[ef];
                castFrontR.sprite = castFront[ef];
                // 주먹을 드는 몸 그림일 때는 처음 5장(모이는 별가루)을 든 주먹 쪽으로 옮긴다 (목업과 같은 값).
                bool shift = castUsesBody && ef < 5;
                castBackR.transform.localPosition = new Vector3(cx, 0f, 0f);
                castFrontR.transform.localPosition = new Vector3(cx + (shift ? (flip ? -8f : 8f) / PPU : 0f), shift ? -14f / PPU : 0f, 0f);
                Place(castBackR, -2, flip);
                Place(castFrontR, 2, flip);
            }

            // E 회복: 누른 순간부터 14장 (0.7초). 회복 동작(0.3초)이 끝나도 끝까지 재생하고, 걸어가면 따라온다.
            int hf = healStart >= 0f ? Mathf.FloorToInt((Time.time - healStart) * HealFps) : -1;
            bool healOn = hf >= 0 && hf < HealFrames && healBack != null && healFront != null && !motor.IsDowned;
            if (!healOn && (hf >= HealFrames || motor.IsDowned)) healStart = -1f;
            healBackR.enabled = healFrontR.enabled = healOn;
            if (healOn)
            {
                healBackR.sprite = healBack[hf];
                healFrontR.sprite = healFront[hf];
                healBackR.transform.localPosition = healFrontR.transform.localPosition = new Vector3(cx, 0f, 0f);
                Place(healBackR, -2, flip);
                Place(healFrontR, 2, flip);
            }

            // 강화 중 오라: 빛기둥이 터진 다음 장부터. 끝나기 0.32초 전부터는 한 장 걸러 꺼져서 깜빡인다.
            bool aura = active && combat.UltBuffActive && auraBack != null && auraFront != null && !motor.IsDowned
                && (castStart < 0f || cu > CastStrikeTick);
            if (aura && combat.UltBuffLeft < 8 * Tick && Mathf.FloorToInt(Time.time / Tick) % 2 != 0) aura = false;
            auraBackR.enabled = auraFrontR.enabled = aura;
            if (aura)
            {
                int af = Mathf.FloorToInt(Time.time * 12f) % 12;
                auraBackR.sprite = auraBack[af];
                auraFrontR.sprite = auraFront[af];
                auraBackR.transform.localPosition = auraFrontR.transform.localPosition = new Vector3(cx, 0f, 0f);
                Place(auraBackR, -3, flip);
                Place(auraFrontR, 3, flip);
            }
        }

        void Place(SpriteRenderer r, int orderOffset, bool flip)
        {
            // 다른 사람의 플레이어면 옵션 '다른 사람 이펙트'를 따른다 (줄임 = 옅게, 끔 = 그리지 않음).
            float a = motor.IsRemote ? OtherPlayerFx.Alpha : 1f;
            r.color = new Color(1f, 1f, 1f, a);
            if (a <= 0f) r.enabled = false;
            r.flipX = flip;
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder + orderOffset;
        }
    }
}
