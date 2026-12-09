using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 손맛 묶음 중 적과 타격 쪽 (GameFeel 1·2·3·6·7·8번). 모든 적, 모든 PC에서 각자 화면에만 보여 준다.
    /// 1 몹 피격 반응: 맞으면 몸이 한 번 납작해졌다 길어졌다 돌아오고(픽셀 줄을 빼고 더한 그림으로 바꿔 끼운다) 좌우로 1px 떤다. 밀려나지는 않는다.
    /// 2 마무리 연출: 방의 마지막 적이 쓰러지면 그 자리에 별 고리가 퍼지고 화면이 툭 밀린다. 혼자 할 때만 아주 잠깐 멈췄다가 느려진다
    ///   (여럿이 할 때는 한 사람 때문에 모두의 시간이 느려지면 안 되므로 그림만).
    /// 3 3타·치명타 강조: 불꽃을 더 튀기고 화면을 더 민다 (멈춤 시간은 GameFeel.TierHitStop).
    /// 6 근접 몹 공격 예고 강조: 느낌표가 크게 떴다 줄고, 몸이 점점 움츠러들고, 때리기 직전에 느낌표가 빠르게 깜빡이고 몸이 한 번 번쩍인 뒤 쭉 펴지며 때린다.
    /// 7 방향 있는 화면 밀림: 내가 때린 방향으로 화면이 1~3픽셀 밀렸다 돌아온다.
    /// 8 적 등장 연출: 바닥에 어두운 틈이 열리고 빛기둥이 내려온 뒤 연기 속에서 나타난다. 그동안(0.5초) 몹은 가만히 있고 닿아도 아프지 않다.
    /// 보스는 1·8번을 하지 않는다. 수치는 모두 TEMP.
    /// </summary>
    [DefaultExecutionOrder(5000)] // 몹 모션·피격 번쩍(HitFlash)이 그림을 정한 뒤에 바꿔 끼운다
    public class EnemyFeel : MonoBehaviour
    {
        const float PPU = 32f;
        // 1번: 납작(넓고 낮게) → 길쭉(좁고 높게) → 살짝 납작 → 원래
        const float HurtSquash = 0.05f, HurtStretch = 0.1f, HurtSettle = 0.14f, HurtJitter = 0.12f;
        // 6번
        const float MarkPop = 0.08f, PreFlash = 0.09f, StrikePop = 0.08f, MarkBlink = 0.06f;
        static readonly Color MarkWarn = new Color(0.929f, 0.588f, 0.490f); // #ed967d 경고색
        // 8번
        const float IntroHold = 0.62f, RevealPop = 0.12f;
        // 2번
        const float FinisherWindow = 0.6f;      // 마지막 적이 쓰러지고 이 시간 안에 방이 깨졌을 때만
        const float FinisherRing = 3.4f;        // 별 고리 지름 (유닛)
        const float FinisherFreeze = 0.09f, FinisherSlowTime = 0.4f, BossSlowTime = 0.7f;
        public const float FinisherSlowScale = 0.34f;

        class St
        {
            public Enemy e;
            public SpriteRenderer body;
            public MeleeEnemy melee;
            public HitFlash flash;
            public float hurtAt = -10f, popAt = -10f, popLen = StrikePop;
            public bool wasWindup, preFlashed;
            public float windupAt;
            public SpriteRenderer mark;
            public Vector3 markScale;
            public Color markColor;
            public bool intro;
            public float introAt;
            public List<SpriteRenderer> hidden;
        }

        static EnemyFeel instance;

        readonly Dictionary<Enemy, St> states = new Dictionary<Enemy, St>();
        readonly List<Enemy> gone = new List<Enemy>();
        readonly List<SpriteRenderer> scratch = new List<SpriteRenderer>();
        Room hookedRoom;
        Vector2 lastDeathAt, lastDeathFeet;
        float lastDeathTime = -10f;
        bool lastDeathBoss;
        int lastDeathLayer, lastDeathOrder;
        float bootTime;
        Slow slow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("EnemyFeel (runtime)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<EnemyFeel>();
        }

        void Awake()
        {
            bootTime = Time.unscaledTime;
            slow = gameObject.AddComponent<Slow>();
        }

        void OnEnable()
        {
            Enemy.AnyDamaged += OnDamaged;
            Enemy.AnyDeathShown += OnDeathShown;
            GameFeel.MeleeHit += OnMeleeHit;
        }

        void OnDisable()
        {
            Enemy.AnyDamaged -= OnDamaged;
            Enemy.AnyDeathShown -= OnDeathShown;
            GameFeel.MeleeHit -= OnMeleeHit;
            HookRoom(null);
        }

        // ---- 적을 찾고 지운다 ----

        void Update()
        {
            HookRoom(Room.Current);
            FindNew();
        }

        // Update에서도, 그리기 직전(LateUpdate)에도 찾는다. 이 Update보다 늦게 생긴 적(방의 다음 무리 등)을
        // 다음 프레임에야 숨기면 등장 연출 전에 한 프레임 보였다가 사라졌다.
        void FindNew()
        {
            var alive = Enemy.Alive;
            for (int i = 0; i < alive.Count; i++)
            {
                var e = alive[i];
                if (e == null || states.ContainsKey(e)) continue;
                var st = new St { e = e, body = e.Visual, melee = e as MeleeEnemy, flash = e.GetComponent<HitFlash>() };
                if (st.melee != null && st.melee.TelegraphMark != null)
                {
                    st.mark = st.melee.TelegraphMark.GetComponent<SpriteRenderer>();
                    if (st.mark != null)
                    {
                        st.markScale = st.mark.transform.localScale;
                        st.markColor = st.mark.color;
                    }
                }
                states[e] = st;
                // 씬이 막 열렸을 때 이미 있던 적은 등장 연출 없이 둔다
                if (GameFeel.On(GameFeel.SpawnIntro) && !e.IsBoss && !e.IsDead && Time.unscaledTime - bootTime > 0.5f) BeginIntro(st);
            }
            if (states.Count > alive.Count)
            {
                gone.Clear();
                foreach (var kv in states) if (kv.Key == null) gone.Add(kv.Key);
                foreach (var g in gone) states.Remove(g);
            }
        }

        // ---- 1번: 피격 반응 ----

        void OnDamaged(Enemy e)
        {
            if (e == null || !states.TryGetValue(e, out var st)) return;
            if (st.intro) Reveal(st, false);
            if (!GameFeel.On(GameFeel.MobHurt) || e.IsBoss || e.IsDead) return;
            st.hurtAt = Time.time;
            HitStop.Shake_TEMP(e.gameObject, HurtJitter);
        }

        void OnDeathShown(Enemy e)
        {
            if (e == null) return;
            lastDeathAt = e.HitPoint;
            lastDeathFeet = e.transform.position;
            lastDeathTime = Time.unscaledTime;
            lastDeathBoss = e.IsBoss;
            var body = e.Visual;
            lastDeathLayer = body != null ? body.sortingLayerID : 0;
            lastDeathOrder = body != null ? body.sortingOrder : 0;
            if (states.TryGetValue(e, out var st))
            {
                if (st.intro) Reveal(st, false);
                RestoreMark(st);
            }
        }

        // ---- 그림 바꿔 끼우기 (피격·예고·등장 뒤 튀어 오름) ----

        void LateUpdate()
        {
            FindNew();
            float now = Time.time;
            foreach (var kv in states)
            {
                var st = kv.Value;
                var e = st.e;
                if (e == null || st.body == null) continue;
                if (st.intro)
                {
                    if (now - st.introAt >= FeelFxArt.SpawnRevealTime || !GameFeel.On(GameFeel.SpawnIntro)) Reveal(st, true);
                    else continue;
                }

                int dw = 0, dh = 0;
                bool dead = e.IsDead;
                if (!dead && st.melee != null) Telegraph(st, now, ref dw, ref dh);

                // 등장·공격 순간: 길쭉하게 튀었다가 돌아온다
                float pop = now - st.popAt;
                if (!dead && pop >= 0f && pop < st.popLen) { dw = -2; dh = pop < st.popLen * 0.6f ? 3 : 1; }

                if (!dead && GameFeel.On(GameFeel.MobHurt))
                {
                    float t = now - st.hurtAt;
                    if (t >= 0f && t < HurtSquash) { dw = 2; dh = -3; }
                    else if (t < HurtStretch) { dw = -2; dh = 2; }
                    else if (t < HurtSettle) { dw = 0; dh = -1; }
                }

                Sprite cur = st.body.sprite;
                Sprite original = SpriteSquash.Original(cur);
                Sprite want = original;
                if ((dw != 0 || dh != 0) && original != null)
                {
                    // 큰 몹은 그만큼 더 크게 (키 32픽셀마다 한 단계)
                    int k = Mathf.Clamp(Mathf.RoundToInt(SpriteSquash.BodyHeight(original) / 32f), 1, 3);
                    want = SpriteSquash.Get(original, dw * k, dh * k, 0);
                }
                if (want != cur) Swap(st.body, original, want);
            }
        }

        // 몸 그림과, 몸 위에 같은 그림으로 덮는 것(피격 때의 흰 실루엣)을 같이 바꾼다.
        void Swap(SpriteRenderer body, Sprite original, Sprite want)
        {
            body.sprite = want;
            scratch.Clear();
            body.GetComponentsInChildren(false, scratch);
            for (int i = 0; i < scratch.Count; i++)
            {
                var c = scratch[i];
                if (c != body && c.enabled && SpriteSquash.Original(c.sprite) == original) c.sprite = want;
            }
        }

        // ---- 6번: 근접 몹 공격 예고 ----

        void Telegraph(St st, float now, ref int dw, ref int dh)
        {
            bool on = GameFeel.On(GameFeel.Telegraph);
            bool w = st.melee.IsWindingUp && on;
            if (w && !st.wasWindup)
            {
                st.windupAt = now;
                st.preFlashed = false;
            }
            if (w)
            {
                float len = Mathf.Max(0.05f, st.e.Config.windup);
                float t = now - st.windupAt;
                float k = Mathf.Clamp01(t / len);
                // 몸을 늘려서 예고하는 몹(모션이 없는 몹)은 이미 늘어나므로 움츠리지 않는다
                if (!st.melee.ScalesTelegraph)
                {
                    if (k < 0.3f) { dw = 0; dh = -1; }
                    else if (k < 0.65f) { dw = 2; dh = -2; }
                    else { dw = 2; dh = -3; }
                }
                if (st.mark != null)
                {
                    // 느낌표: 처음에 두 배로 떴다가 줄고, 끝 35%는 경고색과 번갈아 빠르게 깜빡인다
                    st.mark.transform.localScale = t < MarkPop ? st.markScale * 2f : st.markScale;
                    bool blink = k > 0.65f && Mathf.FloorToInt(t / MarkBlink) % 2 == 0;
                    st.mark.color = blink ? MarkWarn : st.markColor;
                }
                if (!st.preFlashed && t >= len - PreFlash)
                {
                    st.preFlashed = true;
                    // 피격 번쩍임(흰색)과 헷갈리지 않게 경고색으로 덮는다
                    if (st.flash != null) st.flash.Flash(0.07f, MarkWarn);
                }
            }
            else if (st.wasWindup)
            {
                RestoreMark(st);
                // 예고가 끝나며 실제로 때렸으면 (맞아서 취소된 것이 아니면) 쭉 펴지며 튄다
                if (on && now - st.melee.LastStrikeTime < 0.1f)
                {
                    st.popAt = now;
                    st.popLen = StrikePop;
                }
            }
            st.wasWindup = w;
        }

        static void RestoreMark(St st)
        {
            if (st.mark == null) return;
            st.mark.transform.localScale = st.markScale;
            st.mark.color = st.markColor;
        }

        // ---- 8번: 등장 연출 ----

        void BeginIntro(St st)
        {
            if (st.body == null || FeelFxArt.Frames(FeelFxArt.SpawnAir) == null || FeelFxArt.Frames(FeelFxArt.SpawnGround) == null) return;
            var e = st.e;
            st.intro = true;
            st.introAt = Time.time;
            st.hidden = new List<SpriteRenderer>();
            foreach (var r in e.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                st.hidden.Add(r);
            }
            e.HoldFor(IntroHold);
            Vector2 feet = e.transform.position;
            // 바닥 장은 캐릭터 아래(아이템 고리의 바닥 장과 같은 순서), 위 장은 몸 바로 위
            FeelFxArt.Play(FeelFxArt.SpawnGround, feet, 0, -30990);
            FeelFxArt.Play(FeelFxArt.SpawnAir, feet, st.body.sortingLayerID, Mathf.RoundToInt(-feet.y * PPU) + 2);
        }

        void Reveal(St st, bool pop)
        {
            if (!st.intro) return;
            st.intro = false;
            if (st.hidden != null)
            {
                foreach (var r in st.hidden) if (r != null) r.enabled = true;
                st.hidden = null;
            }
            if (st.e != null && !pop) st.e.EndHold();
            if (pop)
            {
                st.popAt = Time.time;
                st.popLen = RevealPop;
            }
        }

        // ---- 3·7번: 내 근접 공격이 맞았을 때 ----

        void OnMeleeHit(GameFeel.MeleeHitInfo hit)
        {
            bool strong = hit.Crit || !hit.Basic || hit.Step == 3;
            if (GameFeel.On(GameFeel.Kick))
            {
                float px = !hit.Basic ? 3f : hit.Step == 3 ? 2.6f : 1.4f;
                if (hit.Crit) px += 1f;
                CameraShake.Kick(hit.Aim, px);
            }
            if (GameFeel.On(GameFeel.HitTiers) && strong && hit.First != null)
            {
                var enemy = hit.First.GetComponent<Enemy>();
                var body = enemy != null ? enemy.Visual : hit.First.GetComponentInChildren<SpriteRenderer>();
                Vector2 at = enemy != null ? enemy.HitPoint : (Vector2)hit.First.transform.position;
                // 치명타는 금빛 불꽃만, 3타·강공격은 평소 색으로 조금 더 세게
                PixelParticles.Sparks(at, hit.Crit ? 10 : 6, body != null ? body.sortingLayerID : 0, body != null ? body.sortingOrder : 0, hit.Crit ? 1.6f : 1.35f, hit.Crit);
            }
        }

        // ---- 2번: 방의 마지막 적 마무리 ----

        void HookRoom(Room room)
        {
            if (room == hookedRoom) return;
            if (hookedRoom != null) hookedRoom.Cleared -= OnRoomCleared;
            hookedRoom = room;
            if (hookedRoom != null) hookedRoom.Cleared += OnRoomCleared;
        }

        void OnRoomCleared(Room room)
        {
            if (!GameFeel.On(GameFeel.KillFinisher)) return;
            if (Time.unscaledTime - lastDeathTime > FinisherWindow) return; // 싸움 없이 열린 방
            Vector2 at = lastDeathAt;
            RingBurstVfx.SpawnItem(lastDeathFeet, FinisherRing, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star), 0.4f);
            PixelParticles.Sparks(at, 14, lastDeathLayer, lastDeathOrder, 1.5f, true);
            var me = PlayerMotor.Local;
            Vector2 dir = me != null ? at - (Vector2)me.transform.position : Vector2.up;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
            CameraShake.Kick(dir, 3.5f);
            if (!lastDeathBoss) CameraShake.Add(0.3f); // 보스는 RoomCamera가 이미 크게 흔든다
            // 혼자 할 때만 시간을 건드린다 (여럿이 할 때 HitStop.SuppressFreeze가 켜진다)
            if (HitStop.Enabled && !HitStop.SuppressFreeze)
            {
                HitStop.Do(FinisherFreeze);
                slow.Begin(FinisherFreeze + (lastDeathBoss ? BossSlowTime : FinisherSlowTime));
            }
        }

        /// <summary>
        /// 마무리 연출의 느린 시간. 실제 시간으로 seconds 동안 게임 시간을 FinisherSlowScale로 둔다.
        /// 히트스톱이나 일시정지가 시간을 멈춘 동안(0)에는 건드리지 않고, 끝나면 자기가 바꾼 값일 때만 1로 되돌린다.
        /// </summary>
        class Slow : MonoBehaviour
        {
            float until;
            bool active;
            float baseFixed;

            public void Begin(float seconds)
            {
                until = Mathf.Max(until, Time.unscaledTime + seconds);
                if (!active) baseFixed = Time.fixedDeltaTime;
                active = true;
            }

            void Update()
            {
                bool mine = Mathf.Approximately(Time.timeScale, FinisherSlowScale);
                if (!active)
                {
                    // 다른 코드가 느린 값을 기억했다가 되돌려 놓은 경우에도 남지 않게 한다
                    if (mine) Time.timeScale = 1f;
                    return;
                }
                if (Time.unscaledTime >= until || !GameFeel.Enabled || HitStop.SuppressFreeze)
                {
                    End();
                    return;
                }
                if (Mathf.Approximately(Time.timeScale, 1f))
                {
                    Time.timeScale = FinisherSlowScale;
                    Time.fixedDeltaTime = baseFixed * FinisherSlowScale; // 느린 동안에도 움직임이 뚝뚝 끊기지 않게
                }
            }

            void End()
            {
                if (!active) return;
                active = false;
                if (Mathf.Approximately(Time.timeScale, FinisherSlowScale)) Time.timeScale = 1f;
                if (baseFixed > 0f) Time.fixedDeltaTime = baseFixed;
            }

            void OnDisable() => End();
        }
    }
}
