using System;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 체력(수치 HP)과 방어막. 맞으면 방어막이 먼저 깎이고, 남은 피해가 체력으로 간다.
    /// 체력이 0이 되면 쓰러지고, 동료가 일으켜 주면(Revive) 다시 일어난다.
    /// 멀티: 체력은 그 플레이어를 조종하는 사람 쪽에서 계산한다 (대시 무적이 자기 화면 기준으로 통하게).
    /// 다른 PC에 보이는 복사본에 TakeDamage를 부르면 주인에게 전달된다. 부르는 쪽은 신경 쓰지 않아도 된다.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] PlayerMotor motor;
        [SerializeField] HitFlash hitFlash;
        [SerializeField] float hurtHitStop = 0.06f;

        PlayerNetwork net;
        float hurtInvulnerableUntil;

        public float Health { get; private set; }
        public float Shield { get; private set; }
        /// <summary>최대 체력 (형태 수치 + 아이템).</summary>
        public float MaxHealth => motor.Config.maxHealth + motor.Bonuses.MaxHealthBonus;
        public float MaxShield => motor.Config.maxShield;
        public bool IsDown => Health <= 0f;

        /// <summary>다른 사람이 조종하는 플레이어의 복사본인지.</summary>
        bool IsReplica => net != null && net.IsSpawned && !net.IsOwner;

        public Team Team => Team.Player;
        public bool CanBeHit => IsReplica ? !IsDown : !IsDown && !motor.IsInvulnerable && Time.time >= hurtInvulnerableUntil;
        public Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.5f;

        /// <summary>체력이나 방어막이 바뀔 때 (HUD 연결용).</summary>
        public event Action Changed;
        /// <summary>체력이 0이 됐을 때.</summary>
        public event Action Downed;
        /// <summary>쓰러졌다가 다시 일어났을 때.</summary>
        public event Action Revived;
        /// <summary>피해를 받았을 때 (방어막을 빼고 체력에서 빠진 양 포함, 받은 전체 양). 아이템 효과(반사 등)가 듣는다.</summary>
        public event Action<float> Hurt;

        /// <summary>
        /// 맞기 직전에 물어보는 곳: true를 돌려주면 그 피해를 완전히 막는다 (아이템 보호막 등).
        /// 이 PC가 조종하는 플레이어에서만 불린다.
        /// </summary>
        public Func<bool> BlockHit;

        /// <summary>
        /// 받는 피해 감소를 넣은 뒤, 기본 방어막보다 먼저 피해를 흡수하는 곳 (시너지 태양 보호막). 남은 피해를 돌려준다.
        /// 이 PC가 조종하는 플레이어에서만 불린다.
        /// </summary>
        public Func<float, float> Absorb;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (hitFlash == null) hitFlash = GetComponentInChildren<HitFlash>();
            net = GetComponent<PlayerNetwork>();
            Health = MaxHealth;
            Shield = MaxShield;
        }

        /// <summary>체력·방어막을 가득 채우고, 쓰러져 있었다면 일으킨다.</summary>
        public void ResetFull()
        {
            bool wasDown = IsDown;
            Health = MaxHealth;
            Shield = MaxShield;
            motor.SetDowned(false);
            Changed?.Invoke();
            if (wasDown) Revived?.Invoke();
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (IsReplica)
            {
                if (!IsDown) net.ForwardDamageToOwner(info);
                return;
            }
            if (!CanBeHit) return;
            var bonus = motor.Bonuses;
            if (BlockHit != null && BlockHit())
            {
                // 아이템 보호막이 막았다: 피해 없이 맞은 뒤 무적만 준다
                hurtInvulnerableUntil = Time.time + motor.Config.hurtInvulnerable + bonus.ExtraHurtInvulnerable;
                hitFlash?.Flash(0.1f);
                return;
            }
            // 방어 보너스(아이템)만큼 받는 피해가 줄어든다. TEMP: 합쳐서 최대 80%까지 (미정이라 임시값)
            float reduction = Mathf.Clamp(bonus.DamageReductionPercent + bonus.TempDamageTakenReductionPercent + bonus.SynergyDamageTakenReductionPercent, 0f, MaxTotalReduction);
            // 테스트 기획 16-3: 맵이 오를수록 적의 피해가 는다 (RunScaling.EnemyDamage, RunDirector가 정한다)
            float scaled = info.SourceTeam == Team.Enemy ? info.Amount * RunScaling.EnemyDamage : info.Amount;
            float dmg = scaled * (1f - reduction / 100f);
            float beforeModifiers = dmg;
            if (DamageTakenModifier != null) dmg = Mathf.Max(0f, DamageTakenModifier(this, dmg));
            float taken = dmg;
            if (Absorb != null) dmg = Mathf.Max(0f, Absorb(dmg));
            float absorbed = Mathf.Min(Shield, dmg);
            Shield -= absorbed;
            dmg -= absorbed;
            Health = Mathf.Max(0f, Health - dmg);
            LocalHit?.Invoke(this, info, beforeModifiers, taken); // 쓰러짐(Downed)보다 먼저 알린다
            float invulnerable = motor.Config.hurtInvulnerable + bonus.ExtraHurtInvulnerable;
            hurtInvulnerableUntil = Time.time + invulnerable;

            hitFlash?.Flash(invulnerable);
            motor.ApplyKnockback(info.Knockback);
            // TEMP(시험): HitStop.LocalOnly_TEMP가 켜져 있으면 게임 전체 대신 맞은 내 캐릭터만 멈춘다 (아래에서, 피격 동작을 건 뒤에).
            if (!bonus.NoHurtStagger && !HitStop.LocalOnly_TEMP) HitStop.Do(hurtHitStop); // 시너지(오로라): 맞아도 히트스톱이 없다

            if (IsDown)
            {
                motor.SetDowned(true);
                Changed?.Invoke();
                Downed?.Invoke();
            }
            else
            {
                if (!bonus.NoHurtStagger) motor.PlayAction(PlayerAction.Hurt, 0.25f, 0.5f); // 시너지(오로라): 경직 없음
                if (!bonus.NoHurtStagger && HitStop.LocalOnly_TEMP && HitStop.Enabled)
                {
                    motor.HitPause_TEMP(hurtHitStop);
                    HitStop.Shake_TEMP(gameObject, hurtHitStop);
                }
                Changed?.Invoke();
            }
            DamageNumbers.Show(DamageNumbers.HeadOf(this), taken, DamageNumbers.Kind.Hurt, true); // 다른 PC에는 PlayerNetwork가 알린다
            Hurt?.Invoke(taken);
        }

        /// <summary>
        /// 이 PC가 조종하는 플레이어가 맞았을 때 (판별 기록기 RunLogger용). 인자: 맞은 쪽, 때린 정보, 영구 성장(DamageTakenModifier) 전 피해, 실제로 받은 피해.
        /// 방어막·흡수 전 값이라 체력이 실제로 준 양과는 다를 수 있다.
        /// </summary>
        public static event Action<PlayerHealth, DamageInfo, float, float> LocalHit;

        /// <summary>
        /// 이 PC가 조종하는 플레이어가 받는 피해를 바꾼다 (NK 12/4: 별빛 나무의 위기 감각·별빛 방패·불굴).
        /// 방어를 뺀 뒤, 아이템 흡수·방어막 전에 부른다. 받는 피해 계산은 주인 PC에서만 하므로 그 사람의 영구 성장만 들어간다.
        /// </summary>
        public static System.Func<PlayerHealth, float, float> DamageTakenModifier;

        /// <summary>TEMP: 받는 피해 감소의 합 상한 (%). 미정이라 임시값.</summary>
        const float MaxTotalReduction = 80f;

        /// <summary>쓰러진 상태에서 일어난다. healthRatio는 최대 체력 대비 비율 (0.5 = 절반). 방어막은 0에서 시작한다.</summary>
        public void Revive(float healthRatio)
        {
            if (!IsDown) return;
            Health = Mathf.Max(1f, MaxHealth * Mathf.Clamp01(healthRatio));
            Shield = 0f;
            // TEMP: 일어난 직후 바로 다시 쓰러지지 않게, 맞은 뒤 무적과 같은 시간만큼 무적 (기획 미정)
            hurtInvulnerableUntil = Time.time + motor.Config.hurtInvulnerable;
            motor.SetDowned(false);
            Changed?.Invoke();
            Revived?.Invoke();
        }

        /// <summary>
        /// 최대 체력·방어막이 바뀌었을 때 (진화) 지금 값을 맞춘다.
        /// TEMP 규칙: 남은 비율을 그대로 유지한다 (기획 미정). 예: 50/100이던 체력은 최대가 120이 되면 60/120.
        /// </summary>
        public void RescaleForNewMax(float oldMaxHealth, float oldMaxShield)
        {
            if (IsDown) return;
            if (oldMaxHealth > 0f) Health = Mathf.Max(1f, Health / oldMaxHealth * MaxHealth);
            Shield = oldMaxShield > 0f ? Shield / oldMaxShield * MaxShield : Mathf.Min(Shield, MaxShield);
            Changed?.Invoke();
        }

        /// <summary>체력을 회복한다 (흡혈 등). 쓰러져 있으면 회복하지 않는다.</summary>
        public void Heal(float amount)
        {
            if (IsDown || amount <= 0f || Health >= MaxHealth) return;
            amount *= AstralKin.Shared.RunModifiers.HealMultiplier; // 영구 강화(회복량 +)와 승천 규칙(회복량 -)
            Health = Mathf.Min(MaxHealth, Health + amount);
            Changed?.Invoke();
        }

        /// <summary>
        /// 체력을 대가로 쓴다 (시너지 공허). 맞은 것이 아니라서 경직·무적·피격 효과가 없고, 1 아래로는 내려가지 않는다.
        /// 실제로 쓴 양을 돌려준다.
        /// </summary>
        public float Spend(float amount)
        {
            if (IsDown || amount <= 0f) return 0f;
            float spent = Mathf.Min(amount, Mathf.Max(0f, Health - 1f));
            if (spent <= 0f) return 0f;
            Health -= spent;
            Changed?.Invoke();
            return spent;
        }

        public void AddShield(float amount)
        {
            Shield = Mathf.Min(MaxShield, Shield + amount);
            Changed?.Invoke();
        }

        /// <summary>복사본 쪽: 주인이 보낸 체력·방어막을 그대로 반영한다 (PlayerNetwork가 부른다).</summary>
        public void ApplyNetState(float newHealth, float newShield)
        {
            bool wasDown = IsDown;
            bool lost = newHealth < Health || newShield < Shield;
            Health = newHealth;
            Shield = newShield;
            if (IsDown != wasDown)
            {
                motor.SetDowned(IsDown);
                if (IsDown) Downed?.Invoke();
                else Revived?.Invoke();
            }
            if (lost) hitFlash?.Flash(0.15f);
            Changed?.Invoke();
        }
    }
}
