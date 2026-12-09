using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 2맵 보스 후보 A: 월식 골렘 (기믹). 12/7 보스 시안에서 확정. 방 가운데 위쪽에 서서 움직이지 않는다. 수치는 모두 TEMP.
    /// - 기믹: 방이 골렘을 기준으로 왼쪽·오른쪽 반으로 나뉜다. 한쪽은 달빛 구역, 다른 쪽은 월식 그림자 구역.
    ///   달빛 구역에 선 사람이 때리면 피해가 그대로 들어가고, 그림자 구역에서 때리면 약하게 들어간다(wrongZoneDamageTaken).
    ///   몇 초마다 구역이 뒤바뀐다. 바뀌기 전에 바뀔 쪽이 깜빡인다. 협동이면 두 구역에 나눠 서서 쉬지 않고 때릴 수 있다.
    /// - 패턴: 주먹 내려찍기(원 예고 → 떨어진 자리에서 고리 탄), 달빛 기둥(달빛 구역에 원 예고 여러 개),
    ///   2페이즈(체력 절반)부터 수정 파편(부채꼴 탄 3번).
    /// - 12/9: 보스 공통 AI(BossBase)로 옮겼다. 예고 동작 → 공격 → 빈틈, 페이즈 전환, 멀티 노릴 사람 고르기는 BossBase.
    /// - 넉백 없음 (12/2 규칙): 장판·탄의 밀어내기는 모두 0.
    /// 멀티: 패턴·구역은 방장이 정해서 보내고, 맞았는지는 각자 화면에서 정한다 (EnemyHazard, EnemyProjectile).
    /// 그림: 보스 시안 128px 그대로 확정 (boss_eclipse_golem.png, 2026-12-09 SH). 동작(애니메이션)은 따로 만든다.
    /// </summary>
    public class EclipseGolemBoss : BossBase
    {
        [Header("구역 기믹")]
        [SerializeField] float zoneSwapInterval = 9f;
        [Tooltip("구역이 바뀌기 전 깜빡이는 시간")]
        [SerializeField] float zoneWarnTime = 1.5f;
        [Tooltip("그림자 구역에서 때렸을 때 들어가는 피해 배율")]
        [SerializeField] float wrongZoneDamageTaken = 0.25f;

        [Header("주먹 내려찍기")]
        [SerializeField] float slamRadius = 2.2f;
        [SerializeField] float slamDamage = 16f;
        [SerializeField] float slamWarn = 1.0f;
        [SerializeField] int slamBullets = 12;

        [Header("달빛 기둥")]
        [SerializeField] float pillarRadius = 1.1f;
        [SerializeField] float pillarDamage = 12f;
        [SerializeField] int pillarCount = 5;

        [Header("수정 파편 (2페이즈)")]
        [SerializeField] int shardBullets = 5;
        [SerializeField] float shardSpread = 50f;

        static readonly Color LitColor = new Color(0.78f, 0.9f, 1f, 0.10f);
        static readonly Color ShadowColor = new Color(0.02f, 0.02f, 0.12f, 0.28f);
        static readonly Color LineColor = new Color(0.85f, 0.93f, 1f, 0.35f);

        readonly NetworkVariable<bool> netLitLeft = new NetworkVariable<bool>(true);
        readonly NetworkVariable<bool> netWarn = new NetworkVariable<bool>(false);

        bool litLeft = true, warn;
        float nextSwap;

        SpriteRenderer leftZone, rightZone, splitLine;
        static Sprite pixel;

        protected override float HitHeight => 1.6f;

        bool LitLeft => IsSpawned && !IsServer ? netLitLeft.Value : litLeft;
        bool Warn => IsSpawned && !IsServer ? netWarn.Value : warn;

        protected override void Awake()
        {
            base.Awake();
            nextSwap = Time.time + zoneSwapInterval;
        }

        // ---- 패턴 (12/9: 보스 공통 AI로 옮김) ----

        protected override void DefinePatterns()
        {
            Add("주먹 내려찍기", Slam).Weight(1.5f);
            Add("달빛 기둥", MoonPillars).Cooldown(3f);
            Add("수정 파편", Shards).Phase(2);
        }

        float Slam()
        {
            Vector2 at = TargetPos;
            Circle(at, slamRadius, slamWarn, 0.2f, slamDamage);
            PatternFx("golem_slam", at, slamWarn);
            After(slamWarn, () => Ring(at, slamBullets, Random.Range(0f, 360f)));
            return slamWarn + 0.3f;
        }

        float MoonPillars()
        {
            Rect r = Area();
            float split = transform.position.x;
            float x0 = litLeft ? r.xMin + 1f : split + 1f;
            float x1 = litLeft ? split - 1f : r.xMax - 1f;
            var points = new List<Vector2>();
            // 달빛 구역에 선 사람 발밑에 하나씩
            foreach (var pos in PlayerPositions())
                if ((pos.x < split) == litLeft) points.Add(pos);
            for (int i = 0; i < pillarCount; i++)
                points.Add(new Vector2(Random.Range(x0, x1), Random.Range(r.yMin + 1f, r.yMax - 2.5f)));
            Circles(points.ToArray(), pillarRadius, 1.1f, 0.25f, pillarDamage);
            return 1.35f;
        }

        float Shards()
        {
            float half = shardSpread / Mathf.Max(1, shardBullets - 1) / 2f;
            for (int i = 0; i < 3; i++)
            {
                float offset = i % 2 == 0 ? 0f : half;
                After(0.3f + i * 0.5f, () => Fan(HitPoint, AngleOf(TargetPos - HitPoint) + offset, shardBullets, shardSpread));
            }
            return 0.3f + 2 * 0.5f + 0.3f;
        }

        // ---- 구역 (방장) ----

        protected override void ServerTick() => UpdateZones();

        void UpdateZones()
        {
            if (!warn && Time.time >= nextSwap - zoneWarnTime) SetZone(litLeft, true);
            if (Time.time >= nextSwap)
            {
                nextSwap = Time.time + zoneSwapInterval;
                SetZone(!litLeft, false);
            }
        }

        void SetZone(bool left, bool warning)
        {
            if (left != litLeft) Debug.Log($"[Boss] {DisplayName} 달빛 구역 → {(left ? "왼쪽" : "오른쪽")}");
            litLeft = left;
            warn = warning;
            if (IsSpawned && IsServer)
            {
                netLitLeft.Value = left;
                netWarn.Value = warning;
            }
        }

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (IsInvulnerable) return 0f;
            bool fromLeft = from.x < transform.position.x;
            return fromLeft == litLeft ? amount : amount * wrongZoneDamageTaken;
        }

        protected override void ClientTick() => DrawZones();

        // ---- 구역 그림 (TEMP: 단색 반투명 판) ----

        void DrawZones()
        {
            if (IsDead)
            {
                SetZonesVisible(false);
                return;
            }
            if (leftZone == null) BuildZones();
            SetZonesVisible(true);
            Rect r = Area();
            float split = transform.position.x;
            Place(leftZone, new Rect(r.xMin, r.yMin, split - r.xMin, r.height));
            Place(rightZone, new Rect(split, r.yMin, r.xMax - split, r.height));
            Place(splitLine, new Rect(split - 1f / 32f, r.yMin, 2f / 32f, r.height));
            bool left = LitLeft;
            bool blink = Warn && Mathf.Repeat(Time.time * 4f, 1f) < 0.5f;
            leftZone.color = (left != blink) ? LitColor : ShadowColor;
            rightZone.color = (left != blink) ? ShadowColor : LitColor;
            splitLine.color = LineColor;
        }

        void BuildZones()
        {
            if (pixel == null)
            {
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }
            leftZone = NewZone("Zone_Left");
            rightZone = NewZone("Zone_Right");
            splitLine = NewZone("Zone_Line");
            splitLine.sortingOrder = -31199;
        }

        SpriteRenderer NewZone(string name)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.sortingOrder = -31200; // 바닥(-32000~)보다 위, 예고 장판(-31000)보다 아래
            return sr;
        }

        static void Place(SpriteRenderer sr, Rect r)
        {
            sr.transform.position = new Vector3(r.center.x, r.center.y, 0f);
            sr.transform.localScale = new Vector3(Mathf.Max(0.01f, r.width), r.height, 1f);
        }

        void SetZonesVisible(bool on)
        {
            if (leftZone == null) return;
            leftZone.enabled = rightZone.enabled = splitLine.enabled = on;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (leftZone != null) Destroy(leftZone.gameObject);
            if (rightZone != null) Destroy(rightZone.gameObject);
            if (splitLine != null) Destroy(splitLine.gameObject);
        }
    }
}
