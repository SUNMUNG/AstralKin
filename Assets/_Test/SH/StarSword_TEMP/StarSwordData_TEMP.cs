// 자동 생성 파일 (TEMP). 웹 목업(기본 공격 별자리 검 v1, 강공격 10차)에서 잰 값을 그대로 옮긴 것이라 손으로 고치지 않는다.
// 좌표는 80x80 몸 그림의 픽셀 (왼쪽 위가 0,0, 아래로 +y). 각도는 도, 화면 기준 (오른쪽 0, 아래 +90).
using UnityEngine;

namespace AstralKin.TestSH
{
    public static class StarSwordData_TEMP
    {
        public enum Ph { Ready, Ready2, SwingA, StopA, SwingB, Swing, Stop, Follow, Rec, Rec2 }
        public struct Tick { public int frame; public Ph ph; public Tick(int f, Ph p) { frame = f; ph = p; } }
        public struct Arc { public float a0, a1, hitQ; public Vector2 fs, fe; }
        /// <summary>3타의 한 장: 손잡이(g)와 칼끝(t). st는 검이 생기는 단계 (0 별만, 1 흐린 선, -1 완성).</summary>
        public struct T3 { public bool has; public Vector2 g, t; public int st; }
        public class Dir
        {
            public Vector2 aim;
            public Arc arc1, arc2;
            public Tick[] h1, h2;
            public int beat;
            /// <summary>장마다 잰 주먹 위치. x가 음수면 재지 않은 장이라 호를 따라 보간한다.</summary>
            public Vector2[] fist1, fist2;
            public T3[] t3;
        }
        public class Heavy
        {
            public float th, wdeg, w0;
            public bool wind;
            public Vector2 hand, wf, fa, fb;
        }

        /// <summary>방향 순서는 Dir5와 같다: S, SE, E, NE, N.</summary>
        public static readonly Dir[] Atk =
        {
            new Dir // south
            {
                aim = new Vector2(0f, 1f),
                arc1 = new Arc { a0 = -10f, a1 = 190f, hitQ = 1f, fs = new Vector2(53.9f, 42.6f), fe = new Vector2(25.8f, 42.2f) },
                arc2 = new Arc { a0 = 190f, a1 = -10f, hitQ = 1f, fs = new Vector2(23.5f, 42.1f), fe = new Vector2(56.3f, 42.1f) },
                h1 = new[] { new Tick(0, Ph.Ready), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec), new Tick(4, Ph.Rec2) },
                h2 = new[] { new Tick(0, Ph.Ready2), new Tick(1, Ph.Ready), new Tick(2, Ph.Swing), new Tick(2, Ph.Stop), new Tick(3, Ph.Follow), new Tick(4, Ph.Rec) },
                beat = 5,
                fist1 = new[] { new Vector2(53.9f, 42.6f), new Vector2(25.8f, 42.2f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                fist2 = new[] { new Vector2(23.5f, 42.1f), new Vector2(-1f, -1f), new Vector2(56.3f, 42.1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                t3 = new[]
                {
                    new T3 { has = true, g = new Vector2(25.7f, 49.6f), t = new Vector2(27.2f, 68.6f), st = 0 },
                    new T3 { has = true, g = new Vector2(23.3f, 43.4f), t = new Vector2(24.8f, 62.4f), st = 1 },
                    new T3 { has = true, g = new Vector2(23.3f, 43.4f), t = new Vector2(24.8f, 62.4f), st = -1 },
                    new T3 { has = true, g = new Vector2(23.3f, 43.4f), t = new Vector2(24.8f, 62.4f), st = -1 },
                    new T3 { has = true, g = new Vector2(42.4f, 54.4f), t = new Vector2(44.4f, 78.4f), st = -1 },
                    new T3 { has = true, g = new Vector2(41.3f, 53.7f), t = new Vector2(43.3f, 77.7f), st = -1 },
                    new T3 { has = true, g = new Vector2(40.3f, 53.2f), t = new Vector2(42.3f, 77.2f), st = -1 },
                    new T3(),
                    new T3(),
                    new T3(),
                },
            },
            new Dir // south-east
            {
                aim = new Vector2(0.82f, 0.57f),
                arc1 = new Arc { a0 = -15f, a1 = 185f, hitQ = 0.22f, fs = new Vector2(54.3f, 44.4f), fe = new Vector2(26f, 42f) },
                arc2 = new Arc { a0 = 185f, a1 = -15f, hitQ = 1f, fs = new Vector2(22.1f, 43.1f), fe = new Vector2(56.6f, 42.6f) },
                h1 = new[] { new Tick(0, Ph.Ready), new Tick(0, Ph.SwingA), new Tick(0, Ph.StopA), new Tick(1, Ph.SwingB), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec), new Tick(3, Ph.Rec2) },
                h2 = new[] { new Tick(0, Ph.Ready2), new Tick(1, Ph.Ready), new Tick(2, Ph.Swing), new Tick(2, Ph.Stop), new Tick(3, Ph.Follow), new Tick(4, Ph.Rec) },
                beat = 5,
                fist1 = new[] { new Vector2(54.3f, 44.4f), new Vector2(26f, 42f), new Vector2(23.9f, 43.4f), new Vector2(24.9f, 45.5f) },
                fist2 = new[] { new Vector2(22.6f, 44.9f), new Vector2(22.1f, 43.1f), new Vector2(56.6f, 42.6f), new Vector2(53.7f, 45f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                t3 = new[]
                {
                    new T3 { has = true, g = new Vector2(46.2f, 49.8f), t = new Vector2(66.7f, 59.9f), st = 0 },
                    new T3 { has = true, g = new Vector2(41f, 49f), t = new Vector2(61.5f, 59.1f), st = 1 },
                    new T3 { has = true, g = new Vector2(39.4f, 48.1f), t = new Vector2(59.9f, 58.2f), st = -1 },
                    new T3 { has = true, g = new Vector2(39.4f, 48.1f), t = new Vector2(59.9f, 58.2f), st = -1 },
                    new T3 { has = true, g = new Vector2(56.4f, 53.1f), t = new Vector2(77.6f, 63.7f), st = -1 },
                    new T3 { has = true, g = new Vector2(56.5f, 53f), t = new Vector2(79.4f, 64.2f), st = -1 },
                    new T3 { has = true, g = new Vector2(56.4f, 53.1f), t = new Vector2(76.9f, 63.2f), st = -1 },
                    new T3(),
                    new T3(),
                    new T3(),
                },
            },
            new Dir // east
            {
                aim = new Vector2(1f, 0f),
                arc1 = new Arc { a0 = -125f, a1 = 25f, hitQ = 1f, fs = new Vector2(37.9f, 52.4f), fe = new Vector2(56.2f, 41.9f) },
                arc2 = new Arc { a0 = 95f, a1 = -45f, hitQ = 1f, fs = new Vector2(37.9f, 52.4f), fe = new Vector2(55f, 38f) },
                h1 = new[] { new Tick(0, Ph.Ready), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec), new Tick(4, Ph.Rec2) },
                h2 = new[] { new Tick(0, Ph.Ready2), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec) },
                beat = 4,
                fist1 = new[] { new Vector2(37.9f, 52.4f), new Vector2(56.2f, 41.9f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                fist2 = new[] { new Vector2(37.9f, 52.4f), new Vector2(55f, 38f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                t3 = new[]
                {
                    new T3 { has = true, g = new Vector2(33.9f, 51.4f), t = new Vector2(54.7f, 56.3f), st = 0 },
                    new T3 { has = true, g = new Vector2(33.9f, 51.4f), t = new Vector2(54.7f, 56.3f), st = 1 },
                    new T3 { has = true, g = new Vector2(32.2f, 50.2f), t = new Vector2(53f, 55.1f), st = -1 },
                    new T3 { has = true, g = new Vector2(32.2f, 50.2f), t = new Vector2(53f, 55.1f), st = -1 },
                    new T3 { has = true, g = new Vector2(61f, 39.7f), t = new Vector2(86f, 39.5f), st = -1 },
                    new T3 { has = true, g = new Vector2(61f, 39.6f), t = new Vector2(88f, 39.8f), st = -1 },
                    new T3 { has = true, g = new Vector2(61f, 39.7f), t = new Vector2(85f, 39.5f), st = -1 },
                    new T3(),
                    new T3(),
                    new T3(),
                },
            },
            new Dir // north-east
            {
                aim = new Vector2(0.82f, -0.57f),
                arc1 = new Arc { a0 = 35f, a1 = -150f, hitQ = 1f, fs = new Vector2(49.4f, 50.6f), fe = new Vector2(22.3f, 40.1f) },
                arc2 = new Arc { a0 = -150f, a1 = 35f, hitQ = 1f, fs = new Vector2(21.1f, 41.8f), fe = new Vector2(58f, 43f) },
                h1 = new[] { new Tick(0, Ph.Ready), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec), new Tick(4, Ph.Rec2) },
                h2 = new[] { new Tick(0, Ph.Ready2), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec) },
                beat = 3,
                fist1 = new[] { new Vector2(49.4f, 50.6f), new Vector2(22.3f, 40.1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(21.1f, 41.8f) },
                fist2 = new[] { new Vector2(21.1f, 41.8f), new Vector2(58f, 43f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                t3 = new[]
                {
                    new T3 { has = true, g = new Vector2(55.9f, 42.5f), t = new Vector2(69f, 32.4f), st = 0 },
                    new T3 { has = true, g = new Vector2(55.9f, 42.5f), t = new Vector2(69f, 32.4f), st = 1 },
                    new T3 { has = true, g = new Vector2(57.4f, 39.5f), t = new Vector2(70.5f, 29.4f), st = -1 },
                    new T3 { has = true, g = new Vector2(57.4f, 39.5f), t = new Vector2(70.5f, 29.4f), st = -1 },
                    new T3 { has = true, g = new Vector2(61.4f, 27.5f), t = new Vector2(76.1f, 15.8f), st = -1 },
                    new T3 { has = true, g = new Vector2(61.4f, 27.5f), t = new Vector2(77.8f, 14.5f), st = -1 },
                    new T3 { has = true, g = new Vector2(61.4f, 27.6f), t = new Vector2(75.4f, 16.3f), st = -1 },
                    new T3(),
                    new T3(),
                    new T3(),
                },
            },
            new Dir // north
            {
                aim = new Vector2(0f, -1f),
                arc1 = new Arc { a0 = 10f, a1 = -190f, hitQ = 1f, fs = new Vector2(59.4f, 43.6f), fe = new Vector2(16.5f, 42.8f) },
                arc2 = new Arc { a0 = -190f, a1 = 10f, hitQ = 1f, fs = new Vector2(18.7f, 39f), fe = new Vector2(59.9f, 39f) },
                h1 = new[] { new Tick(0, Ph.Ready), new Tick(0, Ph.Ready), new Tick(1, Ph.Swing), new Tick(1, Ph.Stop), new Tick(2, Ph.Follow), new Tick(3, Ph.Rec), new Tick(4, Ph.Rec2) },
                h2 = new[] { new Tick(0, Ph.Ready2), new Tick(1, Ph.Ready), new Tick(2, Ph.Swing), new Tick(2, Ph.Stop), new Tick(3, Ph.Follow), new Tick(4, Ph.Rec) },
                beat = 5,
                fist1 = new[] { new Vector2(59.4f, 43.6f), new Vector2(16.5f, 42.8f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                fist2 = new[] { new Vector2(18.7f, 39f), new Vector2(-1f, -1f), new Vector2(59.9f, 39f), new Vector2(-1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, -1f) },
                t3 = new[]
                {
                    new T3 { has = true, g = new Vector2(52.6f, 50.2f), t = new Vector2(53f, 41.7f), st = 0 },
                    new T3 { has = true, g = new Vector2(53.1f, 49.3f), t = new Vector2(53.5f, 40.8f), st = 1 },
                    new T3 { has = true, g = new Vector2(53f, 43f), t = new Vector2(53.4f, 34.5f), st = -1 },
                    new T3 { has = true, g = new Vector2(53.5f, 42f), t = new Vector2(57.5f, 34f), st = -1 },
                    new T3 { has = true, g = new Vector2(42.1f, 28f), t = new Vector2(42.1f, 4f), st = -1 },
                    new T3 { has = true, g = new Vector2(42.1f, 26f), t = new Vector2(42.1f, 2f), st = -1 },
                    new T3 { has = true, g = new Vector2(42.1f, 29f), t = new Vector2(42.1f, 5f), st = -1 },
                    new T3(),
                    new T3(),
                    new T3(),
                },
            },
        };

        public static readonly Heavy[] Hv =
        {
            new Heavy { th = 90f, wind = true, wdeg = 200f, w0 = 0f, hand = new Vector2(26f, 47f), wf = new Vector2(23f, 41f), fa = new Vector2(52f, 39f), fb = new Vector2(51f, 41f) }, // south
            new Heavy { th = 34.8f, wind = true, wdeg = 205f, w0 = 0f, hand = new Vector2(31f, 52f), wf = new Vector2(24f, 45f), fa = new Vector2(59f, 42f), fb = new Vector2(56f, 44f) }, // south-east
            new Heavy { th = 0f, wind = false, wdeg = 0f, w0 = 40f, hand = new Vector2(38f, 50f), wf = new Vector2(0f, 0f), fa = new Vector2(58f, 38f), fb = new Vector2(53f, 42f) }, // east
            new Heavy { th = -34.8f, wind = false, wdeg = 0f, w0 = 40f, hand = new Vector2(49f, 49f), wf = new Vector2(0f, 0f), fa = new Vector2(61f, 31f), fb = new Vector2(59f, 36f) }, // north-east
            new Heavy { th = -90f, wind = false, wdeg = 0f, w0 = 40f, hand = new Vector2(53f, 48f), wf = new Vector2(0f, 0f), fa = new Vector2(20f, 37f), fb = new Vector2(22f, 43f) }, // north
        };
    }
}
