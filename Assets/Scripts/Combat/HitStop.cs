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

        static Runner runner;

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
