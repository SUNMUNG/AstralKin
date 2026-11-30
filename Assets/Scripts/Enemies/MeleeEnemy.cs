using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 근접 몹: 다가와서, 멈춰 예고 동작(느낌표 + 몸 늘어남)을 보인 뒤 주변을 때린다.
    /// 예고 중에 맞으면 공격이 취소된다.
    /// </summary>
    public class MeleeEnemy : Enemy
    {
        [Tooltip("예고 동작 때 머리 위에 띄우는 표시 (없어도 됨)")]
        [SerializeField] GameObject telegraphMark;

        float windupUntil = -1f;
        float nextAttack;
        Vector3 visualScale = Vector3.one;

        public bool IsWindingUp => windupUntil > 0f;

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) visualScale = visual.transform.localScale;
            nextAttack = Time.time + Random.Range(0.5f, 1.5f);
            ShowTelegraph(false);
        }

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);

            if (IsWindingUp)
            {
                body.linearVelocity = Vector2.zero;
                if (Time.time >= windupUntil) Strike(dir);
                return;
            }

            if (dist <= config.attackRange && Time.time >= nextAttack)
            {
                windupUntil = Time.time + config.windup;
                body.linearVelocity = Vector2.zero;
                ShowTelegraph(true);
                return;
            }

            body.linearVelocity = dist > config.attackRange * 0.8f ? dir * config.moveSpeed : Vector2.zero;
        }

        void Strike(Vector2 dir)
        {
            windupUntil = -1f;
            ShowTelegraph(false);
            nextAttack = Time.time + config.attackCooldown;
            var target = TargetHealth;
            if (target == null || !target.CanBeHit) return;
            // 예고 동작 동안 플레이어가 피했으면 맞지 않는다.
            if (Vector2.Distance(target.HitPoint, HitPoint) > config.attackRange + 0.3f) return;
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
            if (!IsWindingUp) return;
            windupUntil = -1f;
            ShowTelegraph(false);
            nextAttack = Time.time + config.attackCooldown * 0.5f;
        }

        void Update()
        {
            // TEMP: 몹 모션이 그려지기 전까지 예고 동작은 몸을 위아래로 늘려서 보여 준다.
            if (visual == null) return;
            if (IsWindingUp)
            {
                float t = 1f - Mathf.Clamp01((windupUntil - Time.time) / config.windup);
                visual.transform.localScale = new Vector3(visualScale.x * (1f - 0.15f * t), visualScale.y * (1f + 0.2f * t), visualScale.z);
            }
            else if (visual.transform.localScale != visualScale)
            {
                visual.transform.localScale = visualScale;
            }
        }

        void ShowTelegraph(bool on)
        {
            if (telegraphMark != null) telegraphMark.SetActive(on);
        }
    }
}
