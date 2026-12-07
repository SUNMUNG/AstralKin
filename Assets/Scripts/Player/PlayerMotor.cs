using System;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 이동: WASD 8방향 이동, 마우스 쪽 바라보기, 대시(충전식), 스킬용 강제 이동, 넉백.
    /// 공격 중 이동 감속과 이동 애니메이션(대기·달리기·대시)도 여기서 맡는다.
    /// 멀티에서는 자기 플레이어만 직접 움직이고, 다른 사람의 플레이어(IsRemote)는 PlayerNetwork가 받은 값으로 보여 주기만 한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMotor : MonoBehaviour
    {
        /// <summary>이 PC에서 조작하는 플레이어.</summary>
        public static PlayerMotor Local { get; private set; }

        [SerializeField] PlayerConfig config;
        [SerializeField] DirectionalSpriteAnimator animator;

        Rigidbody2D body;
        Camera cam;

        int dashCharges;
        float dashRechargeTimer;
        float dashUntil;
        float dashStart;
        float dashFirstStep_TEMP = -1f; // TEMP(시험): 이번 구르기의 첫 물리 한 칸 시각 (속도 곡선을 한 칸 단위로 맞추려고)
        float dashWantUntil; // TEMP(시험): 기억해 둔 구르기 입력이 살아 있는 시각
        float hitPauseUntil; // TEMP(시험): 내 캐릭터만 멈추는 히트스톱이 끝나는 시각

        Vector2 forcedVelocity;
        float forcedUntil;
        float invulnerableUntil;
        Action onForcedMoveEnd;

        Vector2 knockbackVelocity;
        float knockbackUntil;

        float actionUntil;
        float moveMultiplier = 1f;
        float moveMultiplierUntil;

        bool networkControlled;
        bool remoteMoving;

        public PlayerConfig Config => config;
        public PlayerInputReader Input { get; private set; } = new PlayerInputReader();
        public DirectionalSpriteAnimator Animator => animator;
        /// <summary>아이템으로 받는 보너스 (궤도 인벤토리가 채운다).</summary>
        public PlayerBonuses Bonuses { get; } = new PlayerBonuses();

        /// <summary>마우스 쪽 방향 (정규화).</summary>
        public Vector2 Aim { get; private set; } = Vector2.down;

        public int DashCharges => dashCharges;
        /// <summary>대시 최대 횟수 (형태 수치 + 아이템).</summary>
        public int MaxDashCharges => Mathf.Max(1, Mathf.Max(config.dashCharges + Bonuses.ExtraDashCharges, Bonuses.MinDashCharges));
        /// <summary>대시 재사용 대기시간 (시너지 오로라로 줄어든다).</summary>
        float DashCooldown => config.dashCooldown * (1f - Mathf.Clamp(Bonuses.DashCooldownReductionPercent + Bonuses.MetaDashCooldownReductionPercent, 0f, 80f) / 100f);
        /// <summary>대시 거리 (시너지 오로라로 늘어난다).</summary>
        float DashDistance => config.dashDistance * (1f + Mathf.Max(-50f, Bonuses.DashDistancePercent + Bonuses.MetaDashDistancePercent) / 100f);
        /// <summary>적이 이 플레이어를 노리지 않는다 (시너지 달 은신). 멀티에서는 PlayerNetwork가 다른 PC에 보낸다.</summary>
        public bool HiddenFromEnemies { get; set; }
        public float DashRechargeProgress => DashCooldown <= 0f ? 1f : 1f - dashRechargeTimer / DashCooldown;
        public bool IsForcedMoving => Time.time < forcedUntil;
        /// <summary>대시(Space)로 움직이는 중.</summary>
        public bool IsDashing => Time.time < dashUntil;
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public bool IsBusy => Time.time < actionUntil || IsForcedMoving;

        /// <summary>
        /// TEMP(시험): 움직이며 공격할 때의 어색함을 고쳐 보는 옵션. 기본은 꺼짐(예전 동작 그대로)이고, 지금은 SH 시험 씬(RunTest_TEMP)만 켠다.
        /// 켜면 달리기 그림이 조준이 아니라 이동 방향을 보고(뒷걸음질 없음), 기본 공격 동작이 다음 타가 나갈 때까지 이어져 타 사이에 달리기 그림이 끼지 않는다.
        /// PlayerCombat도 이 값을 보고 구르는 중의 강공격 모으기·발동과 숨은 판정을 막는다. 미정이라 임시.
        /// </summary>
        public bool MoveAttackFix_TEMP { get; set; }

        /// <summary>
        /// TEMP(시험): 조작감 옵션. 기본은 꺼짐(예전 동작 그대로)이고, 지금은 SH 시험 씬(RunTest_TEMP)만 켠다 (F3).
        /// 켜면 (1) 못 쓰는 순간에 누른 구르기·스킬·강공격을 잠깐 기억했다가 쓸 수 있게 되면 바로 쓰고,
        /// (2) 공격이 맞은 뒤에는 이동으로 뒷동작을 끊을 수 있고, 구르기의 끝부분에는 공격·스킬로 넘어갈 수 있고,
        /// (3) 구르기가 처음에 빠르고 끝에 느려진다. PlayerCombat도 이 값을 본다. 수치는 모두 미정이라 임시.
        /// </summary>
        public bool ControlFeel_TEMP { get; set; }
        /// <summary>TEMP(시험, 미정이라 임시값): 0보다 크면 스킬 Q·E·R 동작 중 이동 배율이 적어도 이 값이 된다 (지금 코드는 0.3배). 기본 0 = 그대로.</summary>
        public float SkillMoveMul_TEMP { get; set; }
        /// <summary>TEMP(시험): 내 캐릭터만 멈추는 히트스톱이 걸렸을 때 (늘어난 시간, 초). 시간표를 따로 가진 쪽(PlayerCombat, 별자리 검)이 같이 미룬다.</summary>
        public event Action<float> HitPaused_TEMP;
        /// <summary>TEMP(시험, 미정이라 임시값): 누른 입력을 기억해 두는 시간 (초).</summary>
        public const float InputBuffer_TEMP = 0.15f;
        /// <summary>TEMP(시험, 미정이라 임시값): 구르기의 마지막 이만큼(초)은 공격·스킬로 끊고 넘어갈 수 있다.</summary>
        public const float DashCancelWindow_TEMP = 0.1f;
        /// <summary>TEMP(시험): 지금 구르기를 공격·스킬로 끊을 수 있는가 (옵션이 켜져 있고 구르기의 끝부분일 때).</summary>
        public bool CanCancelDash_TEMP => ControlFeel_TEMP && IsDashing && Time.time >= dashUntil - DashCancelWindow_TEMP;
        public bool InputEnabled { get; set; } = true;

        /// <summary>다른 사람이 조종하는 플레이어 (이 PC에서는 보여 주기만 한다).</summary>
        public bool IsRemote { get; private set; }
        /// <summary>쓰러져 있는 중.</summary>
        public bool IsDowned { get; private set; }
        public bool IsMoving => IsRemote ? remoteMoving : InputEnabled && Input.Move.sqrMagnitude > 0.01f;

        /// <summary>
        /// 동작(공격·대시·피격 등)을 재생했을 때: 동작, 방향, 길이. 멀티에서 다른 사람에게 보내는 데 쓴다.
        /// 다른 사람의 플레이어(IsRemote)에서도 받은 동작을 재생할 때 부른다 (PlayRemoteAction). 게임 판정에 쓰는 쪽은 IsRemote를 확인할 것.
        /// </summary>
        public event Action<PlayerAction, Vector2, float> ActionPlayed;
        /// <summary>대시(Space)를 시작했을 때 (방향). 대시 피해가 있는 형태에서 PlayerCombat이 듣는다.</summary>
        public event Action<Vector2> Dashed;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (animator == null) animator = GetComponentInChildren<DirectionalSpriteAnimator>();
            dashCharges = config.dashCharges;
        }

        void Start()
        {
            // 네트워크 없이 씬에 놓인 플레이어는 그대로 이 PC의 플레이어가 된다.
            if (!networkControlled && Local == null) Local = this;
        }

        void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        /// <summary>PlayerNetwork가 스폰될 때 부른다. 주인이면 이 PC의 플레이어, 아니면 보여 주기 전용이 된다.</summary>
        public void SetNetworkRole(bool isOwner)
        {
            networkControlled = true;
            IsRemote = !isOwner;
            if (isOwner)
            {
                Local = this;
                return;
            }
            if (Local == this) Local = null;
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.None;
            body.linearVelocity = Vector2.zero;
        }

        /// <summary>수치 묶음을 바꾼다 (진화로 형태가 바뀔 때 PlayerForm이 부른다).</summary>
        public void SetConfig(PlayerConfig newConfig)
        {
            if (newConfig == null) return;
            config = newConfig;
            dashCharges = Mathf.Min(dashCharges, MaxDashCharges);
        }

        /// <summary>입력을 다른 것으로 바꾼다 (패드, 테스트용 자동 조종).</summary>
        public void OverrideInput(PlayerInputReader custom)
        {
            if (custom != null) Input = custom;
        }

        void Update()
        {
            if (IsRemote)
            {
                UpdateLocomotionAnimation();
                return;
            }
            if (cam == null) cam = Camera.main;
            if (InputEnabled) Input.Read(cam);

            RechargeDash();
            if (IsDowned) return;

            Vector2 toMouse = Input.AimWorld - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.01f) Aim = toMouse.normalized;

            if (InputEnabled && Input.DashPressed)
            {
                // TEMP(시험): 켜져 있으면, 지금 못 구를 때 누른 구르기를 잠깐 기억했다가 구를 수 있게 되면 바로 구른다.
                if (!TryDash() && ControlFeel_TEMP) dashWantUntil = Time.time + InputBuffer_TEMP;
            }
            else if (dashWantUntil > 0f)
            {
                if (!ControlFeel_TEMP || !InputEnabled || Time.time >= dashWantUntil || TryDash()) dashWantUntil = 0f;
            }

            UpdateLocomotionAnimation();
        }

        void FixedUpdate()
        {
            if (IsRemote) return;
            if (Time.time < hitPauseUntil)
            {
                body.linearVelocity = Vector2.zero; // TEMP(시험): 내 캐릭터만 멈추는 히트스톱
                return;
            }
            if (Time.time < knockbackUntil)
            {
                body.linearVelocity = knockbackVelocity;
                return;
            }
            if (IsForcedMoving)
            {
                // TEMP(시험): 켜져 있으면 구르기가 처음에 빠르고(1.6배) 끝에 느려진다(0.4배). 거리와 시간은 그대로다.
                body.linearVelocity = ControlFeel_TEMP && IsDashing ? forcedVelocity * DashCurve_TEMP() : forcedVelocity;
                return;
            }
            if (onForcedMoveEnd != null)
            {
                var end = onForcedMoveEnd;
                onForcedMoveEnd = null;
                end();
            }
            float mul = Time.time < moveMultiplierUntil ? moveMultiplier : 1f;
            float speed = config.moveSpeed * Mathf.Max(0.2f, 1f + (Bonuses.MoveSpeedPercent + Bonuses.TempMoveSpeedPercent + Bonuses.SynergyMoveSpeedPercent) / 100f);
            body.linearVelocity = (InputEnabled ? Input.Move : Vector2.zero) * speed * mul;
        }

        void RechargeDash()
        {
            if (dashCharges >= MaxDashCharges)
            {
                dashCharges = MaxDashCharges; // 아이템이 빠져 최대치가 줄었을 때
                return;
            }
            if (dashRechargeTimer <= 0f) dashRechargeTimer = DashCooldown; // 아이템으로 최대치가 늘었을 때
            dashRechargeTimer -= Time.deltaTime;
            if (dashRechargeTimer <= 0f)
            {
                dashCharges++;
                dashRechargeTimer = dashCharges < MaxDashCharges ? DashCooldown : 0f;
            }
        }

        /// <summary>TEMP(시험): 구르기 속도 배율. 처음 1.6배에서 끝 0.4배로 고르게 줄고, 평균은 1이라 거리가 그대로다.</summary>
        float DashCurve_TEMP()
        {
            float length = Mathf.Max(0.01f, dashUntil - dashStart);
            // 구르기를 누른 시각(Update)과 물리 한 칸의 시각이 어긋난 정도가 매번 달라서, 누른 시각으로 재면
            // 거리가 2.79~3.18로 흔들렸다 (Unity에서 잼). 첫 물리 한 칸부터 한 칸씩 세고 각 칸의 가운데 값을 쓰면 항상 3.0이다.
            if (dashFirstStep_TEMP < dashStart) dashFirstStep_TEMP = Time.time;
            float t = Mathf.Clamp01((Time.time - dashFirstStep_TEMP + Time.fixedDeltaTime * 0.5f) / length);
            return 1.6f - 1.2f * t;
        }

        /// <summary>TEMP(시험): 기억해 둔 구르기 입력을 지운다 (그 뒤에 다른 것을 새로 눌렀을 때 PlayerCombat이 부른다).</summary>
        public void ClearDashBuffer_TEMP() => dashWantUntil = 0f;

        /// <summary>TEMP(시험): 구르기의 끝부분이면 구르기를 여기서 끝낸다 (공격·스킬이 이어서 나가게). 아니면 아무것도 하지 않는다.</summary>
        public void EndDash_TEMP()
        {
            if (!CanCancelDash_TEMP) return;
            forcedUntil = 0f;
            dashUntil = 0f;
        }

        /// <summary>
        /// TEMP(시험): 내 캐릭터만 seconds 동안 멈춘다 (HitStop.LocalOnly_TEMP일 때 게임 전체를 멈추는 대신 쓴다).
        /// 몸이 멈추고 그림이 그 장에서 멈추며, 진행 중이던 동작·이동 느려짐·밀림의 끝나는 시각을 그만큼 미룬다.
        /// 구르기나 돌진 중에는 멈추지 않는다 (흐름이 끊기지 않게). 이미 멈춰 있으면 모자란 만큼만 늘린다.
        /// </summary>
        public void HitPause_TEMP(float seconds)
        {
            if (IsRemote || IsDowned || IsForcedMoving || seconds <= 0f) return;
            float now = Time.time;
            float from = Mathf.Max(hitPauseUntil, now);
            float add = now + seconds - from;
            if (add <= 0f) return;
            hitPauseUntil = from + add;
            if (actionUntil > now) actionUntil += add;
            if (moveMultiplierUntil > now) moveMultiplierUntil += add;
            if (knockbackUntil > now) knockbackUntil += add;
            animator.Pause(add);
            HitPaused_TEMP?.Invoke(add);
        }

        /// <summary>
        /// TEMP(시험): 멈춘 동안 새 동작(구르기, 공격·스킬, 피격)이 시작되면 남은 멈춤을 푼다.
        /// 안 풀면 구르기 앞부분이 제자리에서 첫 장으로 멈춰 있다가 끝이 잘리고, 스킬 그림도 멈춘 만큼 끝이 잘렸다 (Unity에서 잼).
        /// </summary>
        void CancelHitPause_TEMP()
        {
            if (hitPauseUntil <= Time.time) return;
            hitPauseUntil = 0f;
            animator.Resume_TEMP();
        }

        /// <summary>지금 재생 중인 동작이 only일 때만 그 동작 상태를 끝낸다 (이동이 바로 풀리고 대기·달리기 그림으로 돌아간다).</summary>
        public void CancelAction(PlayerAction only)
        {
            if (Time.time >= actionUntil || animator.Current != only) return;
            actionUntil = 0f;
            moveMultiplierUntil = 0f;
        }

        bool TryDash()
        {
            if (dashCharges <= 0 || IsForcedMoving) return false;
            if (dashCharges >= MaxDashCharges) dashRechargeTimer = DashCooldown;
            dashCharges--;
            // 움직이는 방향으로, 서 있으면 마우스 쪽으로
            Vector2 dir = Input.Move.sqrMagnitude > 0.01f ? Input.Move.normalized : Aim;
            actionUntil = 0f; // 대시는 공격 동작을 끊는다
            if (MoveAttackFix_TEMP) knockbackUntil = 0f; // TEMP(시험): 공격의 한 걸음(밀림)도 끊는다. 안 끊으면 그 시간만큼 구르기 거리가 짧아진다.
            StartForcedMove(dir, DashDistance, config.dashDuration, config.dashInvulnerable);
            dashStart = Time.time;
            dashUntil = Time.time + config.dashDuration;
            dashWantUntil = 0f;
            Dashed?.Invoke(dir);
            float length = config.dashDuration + 0.1f;
            animator.Play(PlayerAction.Dash, dir, true, length);
            ActionPlayed?.Invoke(PlayerAction.Dash, dir, length);
            return true;
        }

        /// <summary>정해진 방향·거리·시간으로 밀어서 움직인다 (대시, 돌진 스킬).</summary>
        public void StartForcedMove(Vector2 dir, float distance, float duration, float invulnerable, Action onEnd = null)
        {
            CancelHitPause_TEMP();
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
        /// <param name="hold">동작 그림이 끝난 뒤에도 이만큼 더 동작 상태(이동 느려짐, 마지막 장 유지)로 둔다. 기본 0.</param>
        public void PlayAction(PlayerAction action, float duration, float moveMul, float hold = 0f)
        {
            CancelHitPause_TEMP();
            actionUntil = Time.time + duration + Mathf.Max(0f, hold);
            // TEMP(시험): 스킬 동작 중 이동 배율을 올려 본다 (SkillMoveMul_TEMP가 0이면 그대로).
            if (SkillMoveMul_TEMP > 0f && (action == PlayerAction.SkillQ || action == PlayerAction.SkillE || action == PlayerAction.Ult))
                moveMul = Mathf.Max(moveMul, SkillMoveMul_TEMP);
            moveMultiplier = moveMul;
            moveMultiplierUntil = actionUntil;
            animator.Play(action, Aim, true, duration);
            ActionPlayed?.Invoke(action, Aim, duration);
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

        /// <summary>쓰러짐 상태를 켜고 끈다. 쓰러지면 입력과 진행 중인 동작이 멈춘다.</summary>
        public void SetDowned(bool downed)
        {
            if (IsDowned == downed) return;
            IsDowned = downed;
            actionUntil = 0f;
            if (downed)
            {
                InputEnabled = false;
                forcedUntil = 0f;
                dashUntil = 0f;
                onForcedMoveEnd = null;
                animator.Play(PlayerAction.Down, Aim, true);
            }
            else
            {
                InputEnabled = true;
                animator.Play(PlayerAction.Idle, Aim, true);
            }
        }

        // ---- 다른 사람의 플레이어를 보여 줄 때 (PlayerNetwork가 부른다) ----

        public void SetRemoteState(Vector2 aim, bool moving)
        {
            if (aim.sqrMagnitude > 0.0001f) Aim = aim.normalized;
            remoteMoving = moving;
        }

        public void PlayRemoteAction(PlayerAction action, Vector2 facing, float duration)
        {
            if (IsDowned) return;
            actionUntil = Time.time + duration;
            animator.Play(action, facing, true, duration);
            // 그림·이펙트를 따로 그리는 쪽(별자리 검, 스킬 이펙트 등)이 다른 사람의 플레이어에서도 같은 신호를 받게 한다.
            // 네트워크로 다시 보내지는 않는다: PlayerNetwork는 자기 플레이어(IsOwner)에서만 이 이벤트를 듣는다.
            ActionPlayed?.Invoke(action, facing, duration);
        }

        void UpdateLocomotionAnimation()
        {
            if (IsDowned) return;
            if (!IsRemote && IsForcedMoving)
            {
                animator.SetFacing(forcedVelocity);
                return;
            }
            if (Time.time < actionUntil)
            {
                if (!IsRemote) animator.SetFacing(Aim);
                return;
            }
            // TEMP(시험): 켜져 있으면 내 캐릭터의 달리기 그림은 이동 방향을 본다 (조준 쪽을 보며 뒷걸음질·게걸음 하지 않게).
            bool faceMove = MoveAttackFix_TEMP && !IsRemote && IsMoving;
            animator.Play(IsMoving ? PlayerAction.Run : PlayerAction.Idle, faceMove ? Input.Move : Aim);
        }
    }
}
