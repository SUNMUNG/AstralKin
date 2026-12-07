using System.Collections.Generic;
using AstralKin.Rooms;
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
    ///   체력 절반 아래면 수정 파편(부채꼴 탄 3번).
    /// - 넉백 없음 (12/2 규칙): 장판·탄의 밀어내기는 모두 0.
    /// 멀티: 패턴·구역은 방장이 정해서 보내고, 맞았는지는 각자 화면에서 정한다 (EnemyHazard, EnemyProjectile).
    /// 그림: 보스 시안 128px을 그대로 쓴 임시 그림 (boss_eclipse_golem_TEMP.png). 최종 그림과 동작은 따로 만든다.
    /// </summary>
    public class EclipseGolemBoss : Enemy
    {
        [SerializeField] EnemyProjectile projectilePrefab;
        [Tooltip("패턴 사이 쉬는 시간 (초)")]
        [SerializeField] float patternGap = 1.2f;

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

        [Header("수정 파편 (체력 절반 아래)")]
        [SerializeField] int shardBullets = 5;
        [SerializeField] float shardSpread = 50f;

        static readonly Color LitColor = new Color(0.78f, 0.9f, 1f, 0.10f);
        static readonly Color ShadowColor = new Color(0.02f, 0.02f, 0.12f, 0.28f);
        static readonly Color LineColor = new Color(0.85f, 0.93f, 1f, 0.35f);

        readonly NetworkVariable<bool> netLitLeft = new NetworkVariable<bool>(true);
        readonly NetworkVariable<bool> netWarn = new NetworkVariable<bool>(false);

        bool litLeft = true, warn;
        float nextPattern, nextSwap;
        int patternIndex;
        int shardVolleysLeft;
        float nextShard;
        readonly List<(Vector2 at, float time)> pendingRings = new List<(Vector2, float)>();

        SpriteRenderer leftZone, rightZone, splitLine;
        static Sprite pixel;

        public override bool IsBoss => true;
        public override Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 1.6f;

        bool LitLeft => IsSpawned && !IsServer ? netLitLeft.Value : litLeft;
        bool Warn => IsSpawned && !IsServer ? netWarn.Value : warn;

        protected override void Awake()
        {
            base.Awake();
            body.bodyType = RigidbodyType2D.Kinematic; // 밀리지 않는다
            nextPattern = Time.time + 1.8f;
            nextSwap = Time.time + zoneSwapInterval;
        }

        // ---- 판단 (방장) ----

        protected override void Think()
        {
            body.linearVelocity = Vector2.zero;
            if (Time.time < nextPattern) return;

            int kind = patternIndex % 3;
            if (kind == 0) Slam(Target.position);
            else if (kind == 1) MoonPillars();
            else if (Health <= MaxHealth * 0.5f) StartShards();
            else Slam(Target.position);
            patternIndex++;
            nextPattern = Time.time + patternGap + (Health <= MaxHealth * 0.5f ? 0.5f : 0.9f);
        }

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

        // ---- 패턴 ----

        void Slam(Vector2 at)
        {
            if (IsSpawned) SlamRpc(at);
            else ShowSlam(at);
            pendingRings.Add((at, Time.time + slamWarn));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SlamRpc(Vector2 at) => ShowSlam(at);

        void ShowSlam(Vector2 at) =>
            EnemyHazard.Spawn(EnemyHazard.Shape.Circle, at, new Vector2(slamRadius, 0f), 0f, slamWarn, 0.2f, slamDamage, 0f, 0f, gameObject);

        void MoonPillars()
        {
            Rect r = Area();
            float split = transform.position.x;
            float x0 = litLeft ? r.xMin + 1f : split + 1f;
            float x1 = litLeft ? split - 1f : r.xMax - 1f;
            var points = new List<Vector2>();
            // 달빛 구역에 선 사람 발밑에 하나씩
            foreach (var p in AstralKin.Player.PlayerNetwork.All)
            {
                if (p == null || p.IsDown) continue;
                Vector2 pos = p.transform.position;
                if ((pos.x < split) == litLeft) points.Add(pos);
            }
            for (int i = 0; i < pillarCount; i++)
                points.Add(new Vector2(Random.Range(x0, x1), Random.Range(r.yMin + 1f, r.yMax - 2.5f)));
            var arr = points.ToArray();
            if (IsSpawned) PillarRpc(arr);
            else ShowPillars(arr);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PillarRpc(Vector2[] points) => ShowPillars(points);

        void ShowPillars(Vector2[] points)
        {
            foreach (var p in points)
                EnemyHazard.Spawn(EnemyHazard.Shape.Circle, p, new Vector2(pillarRadius, 0f), 0f, 1.1f, 0.25f, pillarDamage, 0f, 0f, gameObject);
        }

        void StartShards()
        {
            shardVolleysLeft = 3;
            nextShard = Time.time + 0.3f;
        }

        void FireShards()
        {
            shardVolleysLeft--;
            nextShard = Time.time + 0.5f;
            if (Target == null) return;
            Vector2 from = HitPoint;
            Vector2 to = (Vector2)Target.position - from;
            float baseAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg + (shardVolleysLeft % 2 == 0 ? 0f : shardSpread / Mathf.Max(1, shardBullets - 1) / 2f);
            if (IsSpawned) FanRpc(from, baseAngle);
            else ShowFan(from, baseAngle, true);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FanRpc(Vector2 from, float baseAngle) => ShowFan(from, baseAngle, IsServer);

        void ShowFan(Vector2 from, float baseAngle, bool authoritative)
        {
            if (projectilePrefab == null) return;
            for (int i = 0; i < shardBullets; i++)
            {
                float k = shardBullets <= 1 ? 0f : i / (float)(shardBullets - 1) - 0.5f;
                Shoot(from, baseAngle + k * shardSpread, authoritative);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RingRpc(Vector2 from, float startAngle) => ShowRing(from, startAngle, IsServer);

        void ShowRing(Vector2 from, float startAngle, bool authoritative)
        {
            if (projectilePrefab == null) return;
            for (int i = 0; i < slamBullets; i++) Shoot(from, startAngle + 360f * i / slamBullets, authoritative);
        }

        void Shoot(Vector2 from, float angle, bool authoritative)
        {
            float a = angle * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var p = Instantiate(projectilePrefab, from + dir * 0.3f, Quaternion.identity);
            p.Launch(dir, config.projectileSpeed * AstralKin.Shared.RunModifiers.EnemyProjectileSpeedMultiplier, config.projectileDamage, 0f, gameObject, authoritative);
        }

        // ---- 매 프레임 ----

        protected override void Update()
        {
            base.Update();
            if (RunsLogic && !IsDead)
            {
                // 구역과 예약된 탄은 Think()와 따로 돈다 (노릴 사람이 없어도 구역은 바뀐다).
                UpdateZones();
                for (int i = pendingRings.Count - 1; i >= 0; i--)
                {
                    if (Time.time < pendingRings[i].time) continue;
                    float start = Random.Range(0f, 360f);
                    if (IsSpawned) RingRpc(pendingRings[i].at, start);
                    else ShowRing(pendingRings[i].at, start, true);
                    pendingRings.RemoveAt(i);
                }
                if (shardVolleysLeft > 0 && Time.time >= nextShard) FireShards();
            }
            DrawZones();
        }

        // ---- 구역 그림 (TEMP: 단색 반투명 판) ----

        Rect Area()
        {
            Vector2 pos = transform.position;
            foreach (var room in Room.FloorRooms)
                if (room != null && room.WorldRect.Contains(pos)) return room.InnerRect;
            if (Room.Current != null) return Room.Current.InnerRect;
            return new Rect(pos.x - 10f, pos.y - 9f, 20f, 11f);
        }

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
