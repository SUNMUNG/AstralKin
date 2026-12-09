using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 자폭 몹 (1층 ④ 홀씨 버섯, TEMP: 아트 에셋 목록의 임시 컨셉): 다가와 멈춰서 부풀어 오른 뒤(예고) 터진다.
    /// 터지면 둘레에 피해를 주고 잠깐 홀씨 장판을 남긴다. 부푸는 동안 죽이면 터지지 않는다.
    /// 멀티: 언제 부풀고 터질지는 방장이 정하고, 터진 자리를 모두에게 보낸다. 맞았는지는 각자 자기 화면에서 정한다.
    /// </summary>
    public class BomberEnemy : Enemy
    {
        readonly NetworkVariable<bool> netFuse = new NetworkVariable<bool>(false);

        float fuseUntil = -1f;
        bool fuseShown;
        float fuseShownAt;
        Vector3 visualScale = Vector3.one;

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) visualScale = visual.transform.localScale;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) return;
            netFuse.OnValueChanged += OnNetFuseChanged;
            ShowFuse(netFuse.Value);
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            netFuse.OnValueChanged -= OnNetFuseChanged;
        }

        void OnNetFuseChanged(bool previous, bool current) => ShowFuse(current);

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);
            if (fuseUntil > 0f)
            {
                body.linearVelocity = Vector2.zero;
                if (Time.time >= fuseUntil) Explode();
                return;
            }
            // 벽 너머에서는 부풀지 않고 돌아서 다가간다 (NK 12/9).
            if (dist <= config.attackRange && TargetInSight())
            {
                fuseUntil = Time.time + config.windup;
                body.linearVelocity = Vector2.zero;
                SetFuse(true);
                return;
            }
            body.linearVelocity = ChaseDirection() * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier);
        }

        // 부푸는 동안 맞아도 멈추지 않는다 (터지기 전에 죽여야 한다).
        protected override void OnInterrupted() { }

        void Explode()
        {
            fuseUntil = -1f;
            SetFuse(false);
            Vector2 at = transform.position;
            if (IsSpawned) ExplodeRpc(at);
            else ShowExplosion(at);
            Kill();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ExplodeRpc(Vector2 at) => ShowExplosion(at);

        void ShowExplosion(Vector2 at)
        {
            EnemyHazard.Spawn(EnemyHazard.Shape.Circle, at, new Vector2(config.explodeRadius, 0f), 0f, 0f, 0.15f,
                config.explodeDamage, config.attackKnockback, 0f, gameObject);
            if (config.sporeDuration > 0f)
                EnemyHazard.Spawn(EnemyHazard.Shape.Circle, at, new Vector2(config.sporeRadius, 0f), 0f, 0f, config.sporeDuration,
                    config.sporeTickDamage, 0f, 0.5f, null, true);
        }

        void SetFuse(bool on)
        {
            if (IsSpawned && IsServer) netFuse.Value = on;
            ShowFuse(on);
        }

        void ShowFuse(bool on)
        {
            fuseShown = on;
            fuseShownAt = Time.time;
        }

        protected override void Update()
        {
            base.Update();
            if (visual == null) return;
            // TEMP: 모션 대신 부풀어 오르고 깜빡여서 예고한다.
            if (fuseShown && !IsDead)
            {
                float t = Mathf.Clamp01((Time.time - fuseShownAt) / Mathf.Max(0.01f, config.windup));
                visual.transform.localScale = visualScale * (1f + 0.45f * t);
                float blink = Mathf.PingPong(Time.time * (4f + 10f * t), 1f);
                SetTint(Color.Lerp(Color.white, new Color(1f, 0.6f, 0.6f, 1f), blink));
            }
            else if (visual.transform.localScale != visualScale)
            {
                visual.transform.localScale = visualScale;
                SetTint(Color.white);
            }
        }
    }
}
