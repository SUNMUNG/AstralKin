using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 히트스톱: 맞는 순간 게임 시간을 아주 잠깐 멈춰 타격감을 준다.
    /// 여러 번 겹치면 가장 늦게 끝나는 시점까지 멈춘다.
    /// </summary>
    public static class HitStop
    {
        /// <summary>옵션에서 끌 수 있게 열어 둔 값 (옵션 화면은 SH가 연결).</summary>
        public static bool Enabled = true;

        /// <summary>
        /// 켜져 있으면 시간을 멈추지 않는다. 여러 명이 같이 할 때는 한 사람의 타격으로 모두의 시간이 멈추면 안 되므로
        /// 접속 관리(NetSession)가 2명 이상일 때 켠다.
        /// TEMP: 멀티용 히트스톱(맞은 대상만 잠깐 멈추기)은 따로 정해서 만든다.
        /// </summary>
        public static bool SuppressFreeze;

        /// <summary>
        /// TEMP(시험): 켜면 히트스톱이 게임 전체를 멈추지 않는다. 때린 쪽(PlayerCombat)과 맞은 쪽(PlayerHealth)이 자기 동작만 잠깐 멈추고,
        /// 맞은 대상의 그림이 그 시간 동안 좌우로 1px 떤다 (Shake_TEMP). 다른 적, 탄, 다른 플레이어는 계속 움직인다.
        /// 기본은 꺼짐(예전 동작 그대로)이고, 지금은 SH 시험 씬(RunTest_TEMP)만 켠다. 미정이라 임시.
        /// </summary>
        public static bool LocalOnly_TEMP;

        /// <summary>
        /// 게임 전체 대신 때린 쪽·맞은 쪽만 멈추는 방식인지. 시험 옵션(LocalOnly_TEMP)이 켜져 있거나,
        /// 여럿이 같이 하는 중(SuppressFreeze)이면 이 방식이다. 같이 할 때 게임 전체를 멈출 수는 없어서
        /// 예전에는 히트스톱이 통째로 꺼졌는데, 이제 내 캐릭터의 동작만 잠깐 멈추고 맞은 대상의 그림이 떤다.
        /// </summary>
        public static bool LocalMode => LocalOnly_TEMP || SuppressFreeze;

        /// <summary>
        /// TEMP(시험, 미정이라 임시값): 0보다 크면 근접 공격이 맞을 때마다 맞은 대상의 그림을 적어도 이 시간(초)만큼 좌우로 1px 떤다 (Shake_TEMP).
        /// 게임 전체가 멈추는 방식에서도 떨고, 멈춤이 풀린 뒤에 떤다. 기본 0(꺼짐)이고 지금은 SH 시험 씬(RunTest_TEMP)만 켠다.
        /// </summary>
        public static float ShakeMin_TEMP;

        static Runner runner;

        /// <summary>TEMP(시험): 대상의 그림을 seconds 동안 좌우로 1px 떤다. 그림이 대상의 자식 오브젝트일 때만 (몸통째 움직이지 않게).</summary>
        public static void Shake_TEMP(GameObject target, float seconds)
        {
            if (!Enabled || target == null || seconds <= 0f) return;
            var s = target.GetComponent<Shaker>();
            if (s == null) s = target.AddComponent<Shaker>();
            s.Begin(seconds);
        }

        [DefaultExecutionOrder(20000)]
        class Shaker : MonoBehaviour
        {
            Transform visual;
            float until, applied;

            public void Begin(float seconds)
            {
                if (visual == null)
                {
                    var sr = GetComponentInChildren<SpriteRenderer>();
                    visual = sr != null && sr.transform != transform ? sr.transform : null;
                }
                until = Mathf.Max(until, Time.time + seconds);
                enabled = visual != null;
            }

            void LateUpdate()
            {
                if (visual == null) { enabled = false; return; }
                bool on = Time.time < until;
                float want = on ? (Mathf.FloorToInt(Time.time / 0.02f) % 2 == 0 ? 1f : -1f) / 32f : 0f;
                if (want != applied)
                {
                    visual.localPosition += new Vector3(want - applied, 0f, 0f);
                    applied = want;
                }
                if (!on) enabled = false;
            }

            void OnDisable()
            {
                if (visual != null && applied != 0f) visual.localPosition -= new Vector3(applied, 0f, 0f);
                applied = 0f;
            }
        }

        public static void Do(float seconds)
        {
            if (!Enabled || SuppressFreeze || seconds <= 0f) return;
            if (runner == null)
            {
                var go = new GameObject("[HitStop]");
                go.hideFlags = HideFlags.HideInHierarchy;
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
            runner.Begin(seconds);
        }

        class Runner : MonoBehaviour
        {
            float until;
            bool active;

            public void Begin(float seconds)
            {
                until = Mathf.Max(until, Time.unscaledTime + seconds);
                if (!active)
                {
                    active = true;
                    Time.timeScale = 0f;
                }
            }

            void Update()
            {
                if (active && Time.unscaledTime >= until)
                {
                    active = false;
                    Time.timeScale = 1f;
                }
            }

            void OnDisable()
            {
                if (active) Time.timeScale = 1f;
                active = false;
            }
        }
    }
}
