using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 손맛 묶음 중 캐릭터 움직임 쪽 (GameFeel 4·5번). 모든 플레이어, 각자 화면에만 보여 준다.
    /// 4 찌그러짐·기울기: 달리기 시작하면 몸이 잠깐 길쭉해지고, 멈추거나 방향을 확 바꾸거나 구르기가 끝나면 잠깐 납작해진다.
    ///   달리는 동안에는 머리 쪽이 가는 방향으로 1~2픽셀 기운다. 그림을 늘리거나 돌리지 않고, 픽셀 줄을 빼고 더하거나 민 그림(SpriteSquash)으로
    ///   바꿔 끼우기 때문에 픽셀이 깨지지 않는다. 서 있기·달리기 그림에만 한다 (공격·스킬 모션은 건드리지 않는다).
    /// 5 발 먼지: 달리는 모션에서 발이 땅에 닿는 장마다 작은 뭉게 먼지, 멈추거나 방향을 확 바꾸면 가던 쪽으로 쓸리는 먼지.
    ///   이게 켜져 있으면 예전의 점 먼지(PixelParticles)는 쉰다. 옵션 '픽셀 입자'가 꺼져 있으면 먼지도 안 낸다.
    /// 수치는 모두 TEMP.
    /// </summary>
    [DefaultExecutionOrder(5000)] // 캐릭터 모션이 그림을 정한 뒤, 테두리 빛·가려짐 실루엣(10000)이 그림을 베끼기 전
    public class PlayerFeel : MonoBehaviour
    {
        const float PPU = 32f;
        const float StartStretch = 0.07f;                 // 달리기 시작: 길쭉
        const float StopSquash = 0.08f, StopSettle = 0.13f; // 멈춤·착지: 납작 → 살짝 납작 → 원래
        const float LeanStep = 0.04f;                     // 기울기가 한 픽셀씩 바뀌는 간격
        const float MinRunForSkid = 0.25f;                // 이만큼은 달린 뒤에 멈춰야 쓸리는 먼지가 난다
        const float SkidGap = 0.25f;
        // 달리기 8장 중 발이 땅에 닿는 장 (별의아이 1단 달리기 그림 기준: 3번, 7번 장에서 몸이 가장 낮다)
        const int StepFrameA = 3, StepFrameB = 7;

        class St
        {
            public PlayerMotor motor;
            public DirectionalSpriteAnimator anim;
            public SpriteRenderer body;
            public Vector2 lastPos, vel, moveDir;
            public bool wasRun, wasDash, hasPos;
            public float squashAt = -10f, stretchAt = -10f, lastSkid = -10f, leanAt, runAt;
            public int lean, lastFrame = -1;
        }

        static PlayerFeel instance;
        readonly Dictionary<PlayerMotor, St> states = new Dictionary<PlayerMotor, St>();
        readonly List<PlayerMotor> motors = new List<PlayerMotor>();
        readonly List<PlayerMotor> gone = new List<PlayerMotor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("PlayerFeel (runtime)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlayerFeel>();
        }

        void LateUpdate()
        {
            motors.Clear();
            var all = PlayerNetwork.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || !all[i].isActiveAndEnabled) continue;
                var m = all[i].GetComponent<PlayerMotor>();
                if (m != null) motors.Add(m);
            }
            // 네트워크 없이 씬에 놓인 플레이어 (혼자 테스트)
            if (motors.Count == 0 && PlayerMotor.Local != null) motors.Add(PlayerMotor.Local);

            float dt = Time.deltaTime;
            for (int i = 0; i < motors.Count; i++)
            {
                var m = motors[i];
                if (!states.TryGetValue(m, out var st))
                {
                    st = new St { motor = m };
                    states[m] = st;
                }
                if (st.anim == null) st.anim = m.Animator;
                if (st.anim == null) continue;
                if (st.body == null) st.body = st.anim.Target;
                if (st.body == null) continue;
                Tick(st, dt);
            }
            if (states.Count > motors.Count)
            {
                gone.Clear();
                foreach (var kv in states) if (kv.Key == null) gone.Add(kv.Key);
                foreach (var g in gone) states.Remove(g);
            }
        }

        void Tick(St st, float dt)
        {
            float now = Time.time;
            Vector2 pos = st.motor.transform.position;
            if (!st.hasPos) { st.lastPos = pos; st.hasPos = true; }
            if (dt > 0f)
            {
                Vector2 v = (pos - st.lastPos) / dt;
                // 방을 옮기는 순간처럼 한 번에 멀리 옮겨진 것은 움직임으로 치지 않는다
                st.vel = v.sqrMagnitude > 30f * 30f ? Vector2.zero : Vector2.Lerp(st.vel, v, 0.5f);
                st.lastPos = pos;
            }
            float speed = st.vel.magnitude;
            var action = st.anim.Current;
            bool run = action == PlayerAction.Run;
            bool dash = action == PlayerAction.Dash;
            bool calm = run || action == PlayerAction.Idle;
            bool squashOn = GameFeel.On(GameFeel.PlayerSquash);
            bool dustOn = GameFeel.On(GameFeel.StepDust) && ScreenJuice.Enabled && PixelParticles.Amount > 0f && st.body.enabled;

            // 방향을 확 바꿨는지 (달리는 중에 가던 방향과 반대에 가깝게)
            bool turned = false;
            if (run && speed > 1.5f)
            {
                Vector2 dir = st.vel / speed;
                if (st.moveDir != Vector2.zero && Vector2.Dot(dir, st.moveDir) < -0.3f)
                {
                    turned = true;
                    Skid(st, st.moveDir, now, dustOn);
                }
                st.moveDir = dir; // 느려진 동안에는 안 바꾸므로, 반대로 꺾으면 꺾기 전 방향과 비교된다
            }

            if (run && !st.wasRun)
            {
                st.stretchAt = now;
                st.runAt = now;
            }
            if (!run && st.wasRun && action == PlayerAction.Idle)
            {
                st.squashAt = now;
                // 잠깐 톡톡 움직인 것 말고, 어느 정도 달리다 멈췄을 때만 먼지
                if (now - st.runAt > MinRunForSkid) Skid(st, st.moveDir, now, dustOn);
            }
            if (turned) st.squashAt = now;
            if (!dash && st.wasDash && calm) st.squashAt = now; // 구르기·대시가 끝나 발을 디딜 때
            if (!run) st.moveDir = Vector2.zero;

            // 발이 닿는 장에 걸음 먼지
            int frame = run ? st.anim.FrameIndex : -1;
            if (run && dustOn && frame != st.lastFrame && (frame == StepFrameA || frame == StepFrameB) && speed > 1.5f)
            {
                Vector2 back = -st.vel / Mathf.Max(0.01f, speed) * (3f / PPU);
                FeelFxArt.Play(FeelFxArt.StepDust, pos + back, st.body.sortingLayerID, st.body.sortingOrder - 1, st.vel.x > 0f);
            }
            st.lastFrame = frame;
            st.wasRun = run;
            st.wasDash = dash;

            // 기울기: 좌우로 달릴 때만. 한 번에 한 픽셀씩 바뀐다.
            int wantLean = 0;
            if (run && squashOn && speed > 1.5f)
            {
                float ax = Mathf.Abs(st.vel.x), ay = Mathf.Abs(st.vel.y);
                if (ax >= ay * 0.4f) wantLean = (ax >= ay * 1.5f ? 2 : 1) * (st.vel.x > 0f ? 1 : -1);
            }
            if (st.lean != wantLean && now - st.leanAt >= LeanStep)
            {
                st.lean += wantLean > st.lean ? 1 : -1;
                st.leanAt = now;
            }

            int dw = 0, dh = 0, lean = 0;
            if (squashOn && calm)
            {
                lean = st.body.flipX ? -st.lean : st.lean; // 그림이 좌우로 뒤집혀 있으면 미는 방향도 뒤집는다
                float a = now - st.stretchAt, b = now - st.squashAt;
                if (b >= 0f && b < StopSquash) { dw = 2; dh = -2; lean = 0; }
                else if (b >= 0f && b < StopSettle) { dw = 0; dh = -1; }
                else if (a >= 0f && a < StartStretch) { dw = -2; dh = 2; }
            }

            Sprite cur = st.body.sprite;
            Sprite original = SpriteSquash.Original(cur);
            Sprite want = dw != 0 || dh != 0 || lean != 0 ? SpriteSquash.Get(original, dw, dh, lean) : original;
            if (want != cur) st.body.sprite = want;
        }

        // 가던 쪽으로 쓸리는 먼지. 그림은 오른쪽으로 쓸리는 모양이라 왼쪽이면 뒤집는다. 위아래로만 가던 중이면 걸음 먼지 하나로 대신한다.
        void Skid(St st, Vector2 dir, float now, bool dustOn)
        {
            if (!dustOn || dir == Vector2.zero || now - st.lastSkid < SkidGap) return;
            st.lastSkid = now;
            Vector2 feet = st.motor.transform.position;
            int layer = st.body.sortingLayerID, order = st.body.sortingOrder - 1;
            if (Mathf.Abs(dir.x) >= 0.4f) FeelFxArt.Play(FeelFxArt.SkidDust, feet, layer, order, dir.x < 0f);
            else FeelFxArt.Play(FeelFxArt.StepDust, feet + dir * (4f / PPU), layer, dir.y > 0f ? order : order + 2);
        }
    }
}
