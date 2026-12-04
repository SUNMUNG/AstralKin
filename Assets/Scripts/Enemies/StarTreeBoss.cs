using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 1층 보스 (별빛 고목, TEMP: 아트 에셋 목록의 임시 컨셉 "패턴 암기"). 방 가운데 위쪽에 서서 움직이지 않는다.
    /// 기획서 4단계 "보스 패턴은 탄막·패턴 암기·기믹을 섞는다"에 맞춰 패턴을 섞었다. 수치는 모두 TEMP.
    /// - 패턴 암기: 뿌리 찌르기(바닥에 줄 3개 예고 → 찌르기), 열매 떨구기(플레이어 발밑과 둘레에 원 예고 → 떨어짐),
    ///   가지 휘두르기(가까이 오면 둘레 원 예고 → 휘두름).
    /// - 탄막: 체력이 절반 아래면 둥글게 빛 탄을 3번 퍼뜨린다.
    /// - 기믹: 체력이 2/3, 1/3이 되면 보호막을 두르고 방에 빛 열매 3개를 맺는다. 열매를 다 부숴야 보호막이 풀린다.
    /// 멀티: 패턴과 위치는 방장이 정해서 모두에게 보내고, 맞았는지는 각자 자기 화면에서 정한다 (EnemyHazard, EnemyProjectile).
    /// </summary>
    public class StarTreeBoss : Enemy
    {
        [SerializeField] EnemyProjectile projectilePrefab;
        [Tooltip("보호막 기믹 때 맺는 열매 (네트워크 프리팹 목록에 있어야 한다)")]
        [SerializeField] Enemy fruitPrefab;
        [SerializeField] int fruitCount = 3;
        [Tooltip("패턴 사이 쉬는 시간 (초)")]
        [SerializeField] float patternGap = 1.1f;
        [SerializeField] float rootLength = 9f;
        [SerializeField] float rootWidth = 1.2f;
        [SerializeField] float rootDamage = 16f;
        [SerializeField] float fruitDropRadius = 0.9f;
        [SerializeField] float fruitDropDamage = 12f;
        [SerializeField] float swingRadius = 3.2f;
        [SerializeField] float swingDamage = 14f;
        [SerializeField] int ringBullets = 14;

        readonly NetworkVariable<bool> netShielded = new NetworkVariable<bool>(false);

        bool shielded;
        float nextPattern;
        int patternIndex;
        int ringVolleysLeft;
        float nextVolley;
        float ringAngle;
        readonly List<Enemy> fruits = new List<Enemy>();
        readonly bool[] shieldDone = new bool[2];

        public override bool IsBoss => true;
        /// <summary>몸이 커서 맞는 자리(가운데)가 높다.</summary>
        public override Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 1.0f;
        public override bool IsInvulnerable => IsSpawned && !IsServer ? netShielded.Value : shielded;

        protected override void Awake()
        {
            base.Awake();
            body.bodyType = RigidbodyType2D.Kinematic; // 밀리지 않는다
            nextPattern = Time.time + 1.5f;
        }

        protected override void Think()
        {
            body.linearVelocity = Vector2.zero;
            if (ringVolleysLeft > 0 && Time.time >= nextVolley) FireRing();
            if (Time.time < nextPattern) return;

            Transform t = Target;
            float dist = Vector2.Distance(t.position, transform.position);
            if (dist <= swingRadius + 0.5f && patternIndex % 2 == 0)
            {
                Swing();
            }
            else
            {
                int kind = patternIndex % 3;
                if (kind == 0) RootStab(t.position);
                else if (kind == 1) FruitDrop();
                else if (Health <= MaxHealth * 0.5f) StartRing();
                else RootStab(t.position);
            }
            patternIndex++;
            nextPattern = Time.time + patternGap + (shielded ? 0.4f : 1.0f);
        }

        // ---- 패턴 ----

        void RootStab(Vector2 at)
        {
            Vector2 origin = transform.position;
            Vector2 to = at - origin;
            float baseAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            float spread = Random.Range(25f, 40f);
            var angles = new[] { baseAngle - spread, baseAngle, baseAngle + spread };
            if (IsSpawned) RootRpc(origin, angles);
            else ShowRoots(origin, angles);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RootRpc(Vector2 origin, float[] angles) => ShowRoots(origin, angles);

        void ShowRoots(Vector2 origin, float[] angles)
        {
            foreach (var a in angles)
            {
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                Vector2 center = origin + dir * (config.bodyRadius + rootLength / 2f);
                EnemyHazard.Spawn(EnemyHazard.Shape.Box, center, new Vector2(rootLength, rootWidth), a, 0.9f, 0.25f, rootDamage, 0.8f, 0f, gameObject);
            }
        }

        void FruitDrop()
        {
            var points = new List<Vector2>();
            foreach (var p in AstralKin.Player.PlayerNetwork.All)
                if (p != null && !p.IsDown) points.Add(p.transform.position);
            if (points.Count == 0 && Target != null) points.Add(Target.position);
            int extra = shielded ? 6 : 4;
            Vector2 c = transform.position + Vector3.down * 4f;
            for (int i = 0; i < extra; i++) points.Add(c + new Vector2(Random.Range(-7.5f, 7.5f), Random.Range(-3.5f, 3.5f)));
            var arr = points.ToArray();
            if (IsSpawned) FruitRpc(arr);
            else ShowFruitDrop(arr);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FruitRpc(Vector2[] points) => ShowFruitDrop(points);

        void ShowFruitDrop(Vector2[] points)
        {
            foreach (var p in points)
                EnemyHazard.Spawn(EnemyHazard.Shape.Circle, p, new Vector2(fruitDropRadius, 0f), 0f, 1.0f, 0.2f, fruitDropDamage, 0.4f, 0f, gameObject);
        }

        void Swing()
        {
            Vector2 at = transform.position;
            if (IsSpawned) SwingRpc(at);
            else ShowSwing(at);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SwingRpc(Vector2 at) => ShowSwing(at);

        void ShowSwing(Vector2 at) =>
            EnemyHazard.Spawn(EnemyHazard.Shape.Circle, at, new Vector2(swingRadius, 0f), 0f, 0.7f, 0.2f, swingDamage, 1.6f, 0f, gameObject);

        void StartRing()
        {
            ringVolleysLeft = 3;
            nextVolley = Time.time + 0.3f;
            ringAngle = Random.Range(0f, 360f);
        }

        void FireRing()
        {
            ringVolleysLeft--;
            nextVolley = Time.time + 0.45f;
            ringAngle += 180f / Mathf.Max(1, ringBullets);
            if (IsSpawned) RingRpc(HitPoint, ringAngle);
            else ShowRing(HitPoint, ringAngle, true);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RingRpc(Vector2 from, float startAngle) => ShowRing(from, startAngle, IsServer);

        void ShowRing(Vector2 from, float startAngle, bool authoritative)
        {
            if (projectilePrefab == null) return;
            for (int i = 0; i < ringBullets; i++)
            {
                float a = (startAngle + 360f * i / ringBullets) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = Instantiate(projectilePrefab, from + dir * (config.bodyRadius * 0.6f), Quaternion.identity);
                p.Launch(dir, config.projectileSpeed * AstralKin.Shared.RunModifiers.EnemyProjectileSpeedMultiplier, config.projectileDamage, config.projectileKnockback, gameObject, authoritative);
            }
        }

        // ---- 기믹: 보호막과 빛 열매 ----

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (shielded) return 0f;
            float after = Health - amount;
            // 2/3, 1/3을 넘어서는 피해는 그 선에서 멈추고 보호막을 두른다.
            for (int i = 0; i < 2; i++)
            {
                float line = MaxHealth * (i == 0 ? 2f / 3f : 1f / 3f);
                if (!shieldDone[i] && Health > line && after <= line)
                {
                    shieldDone[i] = true;
                    BeginShield();
                    return Health - line;
                }
            }
            return amount;
        }

        void BeginShield()
        {
            SetShield(true);
            if (fruitPrefab == null) { SetShield(false); return; }
            Vector2 c = (Vector2)transform.position + Vector2.down * 4f;
            for (int i = 0; i < fruitCount; i++)
            {
                float a = (90f + 360f * i / fruitCount + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
                Vector2 at = c + new Vector2(Mathf.Cos(a) * 6f, Mathf.Sin(a) * 2.5f);
                Enemy fruit;
                if (IsSpawned)
                {
                    fruit = Instantiate(fruitPrefab, at, Quaternion.identity);
                    fruit.NetworkObject.Spawn(true);
                }
                else fruit = Instantiate(fruitPrefab, at, Quaternion.identity, transform.parent);
                fruits.Add(fruit);
            }
        }

        void UpdateFruits()
        {
            if (!shielded) return;
            fruits.RemoveAll(f => f == null || f.IsDead);
            if (fruits.Count == 0) SetShield(false);
        }

        void SetShield(bool on)
        {
            if (on != shielded) Debug.Log(on ? $"[Boss] {DisplayName} 보호막 (체력 {Health:0}/{MaxHealth:0}), 열매 {fruitCount}개" : $"[Boss] {DisplayName} 보호막 풀림");
            shielded = on;
            if (IsSpawned && IsServer) netShielded.Value = on;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            if (!IsServer) return;
            foreach (var f in fruits)
                if (f != null && f.IsSpawned) f.NetworkObject.Despawn(true);
            fruits.Clear();
        }

        protected override void Update()
        {
            base.Update();
            // 열매를 다 부쉈는지는 매 프레임 본다. Think()는 노릴 플레이어가 없으면(은신·모두 쓰러짐) 불리지 않아서,
            // 거기서만 보면 그동안 보호막이 풀리지 않았다.
            if (RunsLogic && !IsDead) UpdateFruits();
            // TEMP: 보호막은 몸을 하늘색으로 물들여서 보여 준다.
            if (visual != null && !IsDead) SetTint(IsInvulnerable ? new Color(0.57f, 0.91f, 0.98f, 1f) : Color.white);
        }
    }
}
