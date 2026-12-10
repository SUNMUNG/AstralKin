using AstralKin.Shared;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 근접 몹: 다가와서, 멈춰 예고 동작(느낌표 + 몸 늘어남)을 보인 뒤 주변을 때린다.
    /// 예고 중에 맞으면 공격이 취소된다.
    /// 멀티: 언제 예고하고 언제 때릴지는 방장이 정한다. 예고 동작은 모든 화면에 보이고,
    /// 때리는 순간 "여기를 때렸다"를 모두에게 보내면 각자 자기 플레이어가 맞았는지 자기 화면에서 판정한다.
    /// </summary>
    public class MeleeEnemy : Enemy
    {
        [Tooltip("예고 동작 때 머리 위에 띄우는 표시 (없어도 됨)")]
        [SerializeField] GameObject telegraphMark;
        [Tooltip("TEMP: 몹 모션이 없을 때 예고 동작을 몸을 늘려서 보여 준다. 모션(EnemySpriteAnimator)이 있으면 끈다.")]
        [SerializeField] bool scaleTelegraph = true;

        readonly NetworkVariable<bool> netWindup = new NetworkVariable<bool>(false);

        // 방장·혼자일 때만 쓰는 값
        float windupUntil = -1f;
        float nextAttack;

        // 모든 PC에서 쓰는 값 (보여 주기)
        bool showingWindup;
        float windupShownAt;
        Vector3 visualScale = Vector3.one;

        public bool IsWindingUp => showingWindup;
        /// <summary>예고 동작 때 몸을 늘려서 보여 주는 몹인지 (모션이 없는 몹). 보여 주기 전용 효과(GameFeel 6번)가 겹치지 않게 읽는다.</summary>
        public bool ScalesTelegraph => scaleTelegraph;
        /// <summary>머리 위 예고 표시 (없으면 null).</summary>
        public GameObject TelegraphMark => telegraphMark;
        /// <summary>마지막으로 때린 시각 (모든 PC, 공격 모션용).</summary>
        public float LastStrikeTime { get; private set; } = -10f;

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) visualScale = visual.transform.localScale;
            nextAttack = Time.time + Random.Range(0.5f, 1.5f);
            ShowWindup(false);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) return;
            netWindup.OnValueChanged += OnNetWindupChanged;
            ShowWindup(netWindup.Value);
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            netWindup.OnValueChanged -= OnNetWindupChanged;
        }

        void OnNetWindupChanged(bool previous, bool current) => ShowWindup(current);

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);

            if (windupUntil > 0f)
            {
                body.linearVelocity = Vector2.zero;
                if (Time.time >= windupUntil) Strike(dir);
                return;
            }

            // 벽 너머에 있으면 때리지 않고 돌아서 다가간다 (NK 12/9).
            bool inSight = TargetInSight();
            if (dist <= config.attackRange && Time.time >= nextAttack && inSight)
            {
                windupUntil = Time.time + config.windup;
                body.linearVelocity = Vector2.zero;
                SetWindup(true);
                return;
            }

            body.linearVelocity = dist > config.attackRange * 0.8f || !inSight ? ChaseDirection() * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier) : Vector2.zero;
        }

        void Strike(Vector2 dir)
        {
            windupUntil = -1f;
            SetWindup(false);
            nextAttack = Time.time + config.attackCooldown;
            if (IsSpawned) StrikeRpc(HitPoint, dir);
            else ResolveStrike(HitPoint, dir);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void StrikeRpc(Vector2 origin, Vector2 dir) => ResolveStrike(origin, dir);

        /// <summary>이 PC의 플레이어가 공격 범위 안에 있으면 맞는다. 예고 동작 동안 피했으면 맞지 않는다.</summary>
        void ResolveStrike(Vector2 origin, Vector2 dir)
        {
            LastStrikeTime = Time.time;
            var target = LocalPlayerHealth();
            if (target == null || !target.CanBeHit) return;
            if (Vector2.Distance(target.HitPoint, origin) > config.attackRange + 0.3f) return;
            target.TakeDamage(new DamageInfo
            {
                Amount = config.attackDamage,
                Knockback = dir * config.attackKnockback,
                SourceTeam = Team.Enemy,
                Source = gameObject
            });
        }

        protected override void OnInterrupted()
        {
            if (windupUntil <= 0f) return;
            windupUntil = -1f;
            SetWindup(false);
            nextAttack = Time.time + config.attackCooldown * 0.5f;
        }

        /// <summary>방장·혼자일 때: 예고 동작을 켜고 끈다. 네트워크면 모두에게 알린다.</summary>
        void SetWindup(bool on)
        {
            if (IsSpawned && IsServer) netWindup.Value = on;
            ShowWindup(on);
        }

        void ShowWindup(bool on)
        {
            showingWindup = on;
            windupShownAt = Time.time;
            if (telegraphMark != null) telegraphMark.SetActive(on);
        }

        protected override void Update()
        {
            base.Update();
            // TEMP: 몹 모션이 그려지기 전까지 예고 동작은 몸을 위아래로 늘려서 보여 준다.
            if (visual == null || !scaleTelegraph) return;
            if (showingWindup)
            {
                float t = Mathf.Clamp01((Time.time - windupShownAt) / Mathf.Max(0.01f, config.windup));
                visual.transform.localScale = new Vector3(visualScale.x * (1f - 0.15f * t), visualScale.y * (1f + 0.2f * t), visualScale.z);
            }
            else if (visual.transform.localScale != visualScale)
            {
                visual.transform.localScale = visualScale;
            }
        }
    }
}
