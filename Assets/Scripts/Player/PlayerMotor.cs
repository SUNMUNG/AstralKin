using System;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 이동: WASD 8방향 이동, 마우스 쪽 바라보기, 대시(충전식), 스킬용 강제 이동, 넉백.
    /// 공격 중 이동 감속과 이동 애니메이션(대기·달리기·대시)도 여기서 맡는다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMotor : MonoBehaviour
    {
        /// <summary>이 PC에서 조작하는 플레이어 (멀티 단계에서 다시 정리).</summary>
        public static PlayerMotor Local { get; private set; }

        [SerializeField] PlayerConfig config;
        [SerializeField] DirectionalSpriteAnimator animator;

        Rigidbody2D body;
        Camera cam;

        int dashCharges;
        float dashRechargeTimer;

        Vector2 forcedVelocity;
        float forcedUntil;
        float invulnerableUntil;
        Action onForcedMoveEnd;

        Vector2 knockbackVelocity;
        float knockbackUntil;

        float actionUntil;
        float moveMultiplier = 1f;
        float moveMultiplierUntil;

        public PlayerConfig Config => config;
        public PlayerInputReader Input { get; } = new PlayerInputReader();
        public DirectionalSpriteAnimator Animator => animator;

        /// <summary>마우스 쪽 방향 (정규화).</summary>
        public Vector2 Aim { get; private set; } = Vector2.down;

        public int DashCharges => dashCharges;
        public float DashRechargeProgress => config.dashCooldown <= 0f ? 1f : 1f - dashRechargeTimer / config.dashCooldown;
        public bool IsForcedMoving => Time.time < forcedUntil;
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public bool IsBusy => Time.time < actionUntil || IsForcedMoving;
        public bool InputEnabled { get; set; } = true;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (animator == null) animator = GetComponentInChildren<DirectionalSpriteAnimator>();
            dashCharges = config.dashCharges;
            Local = this;
        }

        void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        void Update()
        {
            if (cam == null) cam = Camera.main;
            if (InputEnabled) Input.Read(cam);

            Vector2 toMouse = Input.AimWorld - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.01f) Aim = toMouse.normalized;

            RechargeDash();

            if (InputEnabled && Input.DashPressed) TryDash();

            UpdateLocomotionAnimation();
        }

        void FixedUpdate()
        {
            if (Time.time < knockbackUntil)
            {
                body.linearVelocity = knockbackVelocity;
                return;
            }
            if (IsForcedMoving)
            {
                body.linearVelocity = forcedVelocity;
                return;
            }
            if (onForcedMoveEnd != null)
            {
                var end = onForcedMoveEnd;
                onForcedMoveEnd = null;
                end();
            }
            float mul = Time.time < moveMultiplierUntil ? moveMultiplier : 1f;
            body.linearVelocity = (InputEnabled ? Input.Move : Vector2.zero) * config.moveSpeed * mul;
        }

        void RechargeDash()
        {
            if (dashCharges >= config.dashCharges) return;
            dashRechargeTimer -= Time.deltaTime;
            if (dashRechargeTimer <= 0f)
            {
                dashCharges++;
                dashRechargeTimer = dashCharges < config.dashCharges ? config.dashCooldown : 0f;
            }
        }

        void TryDash()
        {
            if (dashCharges <= 0 || IsForcedMoving) return;
            if (dashCharges == config.dashCharges) dashRechargeTimer = config.dashCooldown;
            dashCharges--;
            // 움직이는 방향으로, 서 있으면 마우스 쪽으로
            Vector2 dir = Input.Move.sqrMagnitude > 0.01f ? Input.Move.normalized : Aim;
            actionUntil = 0f; // 대시는 공격 동작을 끊는다
            StartForcedMove(dir, config.dashDistance, config.dashDuration, config.dashInvulnerable);
            animator.Play(PlayerAction.Dash, dir, true, config.dashDuration + 0.1f);
        }

        /// <summary>정해진 방향·거리·시간으로 밀어서 움직인다 (대시, 돌진 스킬).</summary>
        public void StartForcedMove(Vector2 dir, float distance, float duration, float invulnerable, Action onEnd = null)
        {
            duration = Mathf.Max(0.01f, duration);
            forcedVelocity = dir.normalized * (distance / duration);
            forcedUntil = Time.time + duration;
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + invulnerable);
            onForcedMoveEnd = onEnd;
        }

        public void AddInvulnerable(float seconds)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        }

        /// <summary>공격·스킬 동작을 재생하고, 그동안 이동 애니메이션이 덮어쓰지 않게 한다.</summary>
        public void PlayAction(PlayerAction action, float duration, float moveMul)
        {
            actionUntil = Time.time + duration;
            moveMultiplier = moveMul;
            moveMultiplierUntil = actionUntil;
            animator.Play(action, Aim, true, duration);
        }

        /// <summary>강공격을 모으는 동안처럼, 동작 없이 이동만 느리게 한다.</summary>
        public void SlowMove(float moveMul, float seconds)
        {
            moveMultiplier = moveMul;
            moveMultiplierUntil = Time.time + seconds;
        }

        public void ApplyKnockback(Vector2 offset, float duration = 0.12f)
        {
            if (offset.sqrMagnitude < 0.0001f) return;
            knockbackVelocity = offset / duration;
            knockbackUntil = Time.time + duration;
        }

        void UpdateLocomotionAnimation()
        {
            if (IsForcedMoving)
            {
                animator.SetFacing(forcedVelocity);
                return;
            }
            if (Time.time < actionUntil)
            {
                animator.SetFacing(Aim);
                return;
            }
            var action = Input.Move.sqrMagnitude > 0.01f ? PlayerAction.Run : PlayerAction.Idle;
            animator.Play(action, Aim);
        }
    }
}
