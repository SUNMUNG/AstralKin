using System.Collections.Generic;
using AstralKin.Map;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 블랙홀 최종 보스 (고정): 별을 삼킨 자 (2페이즈). 시안 bha_sovereign.
    /// - 1페이즈: 그 판에서 만난 1~5맵 보스의 대표 패턴을 검게 하나씩 흉내 낸다 (판마다 달라짐).
    ///   만난 보스는 판 시드로 보스 목록(BossPool)에서 다시 고른다 (RunDirector와 같은 규칙이라 같은 답).
    /// - 2페이즈 (체력 절반): 후광이 커져 블랙홀이 되고, 방 가장자리가 먹혀 들어와 안전한 원이 좁아진다. 가운데로 약하게 끌린다.
    ///   손에 든 별(objectPrefab) 3개가 방에 떨어진다. 별을 깰 때마다 빛이 돌아와 안전한 원이 넓어진다.
    /// TEMP: 마을 하늘과 이어지는 연출은 아직 없다. 흉내 패턴은 각 보스의 대표 패턴 하나씩만.
    /// 수치 TEMP.
    /// </summary>
    public class StarSwallowerBoss : BossBase
    {
        enum Move { Roots, Spiral, SlowRings, Slam, Thrusts, Fans, Wave, Bolts, Lasers, Shotgun, GapRing, FireLines, StarSpit }

        [SerializeField] float hazardDamage = 14f;
        [SerializeField] float phaseShiftTime = 2.5f;
        [SerializeField] int starCount = 3;
        [SerializeField] float holeMinRadius = 4f;
        [SerializeField] float shrinkPerSecond = 0.18f;
        [SerializeField] float starHoleBonus = 2.5f;
        [SerializeField] float outsideTickDamage = 8f;
        [SerializeField] float pullSpeed = 0.6f;

        static readonly Color Shadow = new Color(0.45f, 0.40f, 0.62f);

        readonly NetworkVariable<float> netHole = new NetworkVariable<float>(-1f);
        readonly List<Move> moves = new List<Move>();
        readonly List<Enemy> stars = new List<Enemy>();
        bool phase2, shifting;
        float hole = -1f;
        float holeMax;
        BossOverlay voidOverlay;
        BossPull pull;

        protected override float HitHeight => 1.5f;
        protected override float PhaseChangeTime => phaseShiftTime;
        float Hole => IsSpawned && !IsServer ? netHole.Value : hole;

        protected override void Awake()
        {
            base.Awake();
            SetBossTint(Shadow);
        }

        // ---- 1페이즈: 흉내 ----

        void BuildMoves()
        {
            var pool = BossPool.Load();
            var run = RunDirector.Instance;
            int seed = run != null && run.Layout != null ? run.Layout.Seed : Random.Range(1, 99999);
            for (int f = 1; f <= 5; f++)
            {
                var pick = pool != null ? pool.Pick(f, seed, false) : null;
                string type = pick != null ? pick.GetType().Name : nameof(StarTreeBoss);
                moves.Add(MoveFor(type));
            }
            Debug.Log($"[Boss] {DisplayName} 흉내 낼 패턴: {string.Join(", ", moves)}");
        }

        static Move MoveFor(string type)
        {
            switch (type)
            {
                case nameof(FlowerQueenBoss): return Move.Spiral;
                case nameof(FireflyLordBoss): return Move.SlowRings;
                case nameof(EclipseGolemBoss): return Move.Slam;
                case nameof(MoonRabbitBoss): return Move.Thrusts;
                case nameof(CrystalSpiderBoss): return Move.Fans;
                case nameof(NebulaWhaleBoss): return Move.Wave;
                case nameof(MirageQueenBoss): return Move.Fans;
                case nameof(StormRayBoss): return Move.Bolts;
                case nameof(ObservatoryBoss): return Move.Lasers;
                case nameof(RingWardenBoss): return Move.Fans;
                case nameof(DevourerBoss): return Move.Shotgun;
                case nameof(DyingGiantBoss): return Move.GapRing;
                case nameof(EmberKnightBoss): return Move.FireLines;
                case nameof(StarBeastBoss): return Move.StarSpit;
                default: return Move.Roots;
            }
        }

        int mimicIndex;

        protected override void DefinePatterns()
        {
            if (moves.Count == 0) BuildMoves();
            // 1페이즈: 만난 보스 순서대로 하나씩. 2페이즈: 흉내를 뒤섞어 쓰고 블랙홀 나선을 섞는다.
            Add("흉내", () => Do(moves[mimicIndex++ % moves.Count])).Phase(1, 1);
            Add("흉내 (뒤섞음)", () => Do(moves[Random.Range(0, moves.Count)])).Phase(2).Weight(1.5f);
            Add("블랙홀 나선", VoidSpiral).Phase(2);
        }

        float Do(Move m)
        {
            if (Debug.isDebugBuild) Debug.Log($"[BossAI] {DisplayName} 흉내 → {m}"); // 패턴 이름은 '흉내'뿐이라 실제로 쓴 동작을 남긴다
            Vector2 hp = HitPoint;
            Vector2 tp = TargetPos;
            float aim = AngleOf(tp - hp);
            switch (m)
            {
                case Move.Roots:
                    Lines(transform.position, new[] { aim - 30f, aim, aim + 30f }, 9f, 1.2f, 0.9f, 0.25f, hazardDamage);
                    return 1.15f;
                case Move.Spiral:
                    for (int s = 0; s < 12; s++) { float a = aim + s * 15f; After(s * 0.1f, () => Shots(HitPoint, new[] { a, a + 120f, a + 240f })); }
                    return 1.2f;
                case Move.SlowRings:
                    Ring(hp, 14, Random.Range(0f, 360f), 0.7f);
                    After(0.6f, () => Ring(HitPoint, 14, Random.Range(0f, 360f), 0.7f));
                    return 0.7f;
                case Move.Slam:
                    Circle(tp, 2.2f, 1.0f, 0.2f, hazardDamage);
                    After(1.0f, () => Ring(tp, 12, Random.Range(0f, 360f)));
                    return 1.2f;
                case Move.Thrusts:
                    for (int i = 0; i < 3; i++) After(i * 0.5f, () => Line(HitPoint, HitPoint + (TargetPos - HitPoint).normalized * 8f, 1f, 0.5f, 0.15f, hazardDamage));
                    return 1.7f;
                case Move.Fans:
                    for (int i = 0; i < 3; i++) { float off = i % 2 == 0 ? 0f : 6f; After(i * 0.4f, () => Fan(HitPoint, AngleOf(TargetPos - HitPoint) + off, 7, 70f)); }
                    return 1.1f;
                case Move.Wave:
                {
                    Rect r = Area();
                    bool left = Random.value < 0.5f;
                    float phase = Random.Range(0f, 6f);
                    for (int v = 0; v < 6; v++)
                    {
                        int vi = v;
                        After(v * 0.5f, () =>
                        {
                            float gap = (Mathf.Sin(phase + vi * 0.8f) * 0.5f + 0.5f) * 10f + 1f;
                            for (int i = 0; i < 14; i++)
                            {
                                if (Mathf.Abs(i - gap) < 1.6f) continue;
                                float y = Mathf.Lerp(r.yMin + 0.4f, r.yMax - 0.4f, i / 13f);
                                Shots(new Vector2(left ? r.xMin + 0.2f : r.xMax - 0.2f, y), new[] { left ? 0f : 180f }, new[] { 0.75f });
                            }
                        });
                    }
                    return 2.8f;
                }
                case Move.Bolts:
                {
                    var pts = PlayerPositions();
                    while (pts.Count < 4) pts.Add(RandomPoint(1f));
                    Circles(pts.ToArray(), 1.3f, 1.0f, 0.2f, hazardDamage);
                    return 1.2f;
                }
                case Move.Lasers:
                    Lines(hp, new[] { aim - 25f, aim, aim + 25f }, 18f, 0.9f, 1.0f, 0.3f, hazardDamage);
                    return 1.3f;
                case Move.Shotgun:
                {
                    var a = new float[13];
                    var s = new float[13];
                    for (int i = 0; i < 13; i++) { a[i] = aim + Random.Range(-35f, 35f); s[i] = Random.Range(0.6f, 1.3f); }
                    After(0.6f, () => Shots(HitPoint, a, s));
                    return 0.8f;
                }
                case Move.GapRing:
                {
                    float start = Random.Range(0f, 360f);
                    var list = new List<float>();
                    int gapAt = Random.Range(0, 28);
                    for (int i = 0; i < 28; i++) if ((i - gapAt + 28) % 28 >= 3 && (i - gapAt + 14 + 28) % 28 >= 3) list.Add(start + i * 360f / 28f);
                    Shots(hp, list.ToArray());
                    return 0.3f;
                }
                case Move.FireLines:
                    Lines(transform.position, new[] { aim }, 8f, 1.4f, 0.7f, 0.15f, hazardDamage);
                    After(0.85f, () => Lines(transform.position, new[] { aim }, 8f, 1.4f, 0f, 3f, 4f, 0.5f));
                    return 1.0f;
                default: // StarSpit
                {
                    var pts = PlayerPositions().ToArray();
                    Circles(pts, 2f, 1.3f, 0.25f, hazardDamage);
                    After(1.4f, () => { foreach (var p in pts) Ring(p, 8, Random.Range(0f, 45f), 0.7f, 0.8f); });
                    return 1.5f;
                }
            }
        }

        // ---- 2페이즈: 블랙홀 ----

        // 체력 절반 선은 BossBase가 지킨다 (한 번에 못 넘고, 전환 연출 동안 맞지 않음).
        protected override void OnPhaseStart(int newPhase)
        {
            if (newPhase != 2) return;
            phase2 = true;
            shifting = true;
            SetVisualScale(1.2f);
            SetBossTint(new Color(0.25f, 0.2f, 0.4f));
            Rect r = Area();
            holeMax = Mathf.Sqrt(r.width * r.width + r.height * r.height) / 2f;
            hole = holeMax;
            if (IsSpawned) netHole.Value = hole;
            Debug.Log($"[Boss] {DisplayName} 2페이즈: 블랙홀");
        }

        protected override void OnPhaseReady(int newPhase)
        {
            if (newPhase != 2) return;
            shifting = false;
            if (objectPrefab != null)
                for (int i = 0; i < starCount; i++)
                {
                    var s = SpawnAdd(objectPrefab, Area().center + Dir(90f + 360f * i / starCount) * 3.5f);
                    if (s != null) stars.Add(s);
                }
        }

        float VoidSpiral()
        {
            float start = Random.Range(0f, 360f);
            PatternFx("swallower_void", HitPoint, 0f, 16 * 0.09f + 0.3f);
            for (int s = 0; s < 16; s++)
            {
                float a = start + s * 19f;
                After(s * 0.09f, () => Shots(HitPoint, new[] { a, a + 90f, a + 180f, a + 270f }, new[] { 0.7f, 0.7f, 0.7f, 0.7f }));
            }
            return 16 * 0.09f;
        }

        protected override void ServerTick()
        {
            if (!phase2 || shifting) return;
            int before = stars.Count;
            stars.RemoveAll(s => s == null || s.IsDead);
            int broken = before - stars.Count;
            if (broken > 0)
            {
                hole = Mathf.Min(holeMax, hole + starHoleBonus * broken);
                Debug.Log($"[Boss] {DisplayName} 별 {broken}개 깨짐, 빛이 돌아온다 (안전한 원 {hole:0.0})");
            }
            hole = Mathf.Max(holeMinRadius, hole - shrinkPerSecond * Time.deltaTime);
            if (IsSpawned) netHole.Value = hole;
        }

        protected override void ClientTick()
        {
            float h = Hole;
            if (IsDead || h <= 0f)
            {
                if (voidOverlay != null) { Destroy(voidOverlay.gameObject); voidOverlay = null; }
                if (pull != null) { Destroy(pull.gameObject); pull = null; }
                return;
            }
            Rect r = Area();
            Vector2 c = r.center;
            if (voidOverlay == null)
            {
                voidOverlay = BossOverlay.Spawn("Boss_Void", r, new Color(0f, 0f, 0.02f, 0.88f), 20000,
                    () => new List<(Vector2, float)> { (Area().center, Hole) }, outsideTickDamage, 0.5f, gameObject);
                voidOverlay.ArmedAt = Time.time + 1.5f;
            }
            if (pull == null) pull = BossPull.Spawn(1f, p => (c - p).sqrMagnitude > 1f ? (c - p).normalized * pullSpeed : Vector2.zero);
            pull.Extend(0.5f);
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (voidOverlay != null) Destroy(voidOverlay.gameObject);
            if (pull != null) Destroy(pull.gameObject);
        }
    }
}
