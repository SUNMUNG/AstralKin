using System;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 체력(수치 HP)과 방어막. 맞으면 방어막이 먼저 깎이고, 남은 피해가 체력으로 간다.
    /// 쓰러짐·일으키기는 3단계(멀티)에서 붙인다.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] PlayerMotor motor;
        [SerializeField] HitFlash hitFlash;
        [SerializeField] float hurtHitStop = 0.06f;

        float hurtInvulnerableUntil;

        public float Health { get; private set; }
        public float Shield { get; private set; }
        public float MaxHealth => motor.Config.maxHealth;
        public float MaxShield => motor.Config.maxShield;
        public bool IsDown => Health <= 0f;

        public Team Team => Team.Player;
        public bool CanBeHit => !IsDown && !motor.IsInvulnerable && Time.time >= hurtInvulnerableUntil;
        public Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.5f;

        /// <summary>체력이나 방어막이 바뀔 때 (HUD 연결용).</summary>
        public event Action Changed;
        /// <summary>체력이 0이 됐을 때.</summary>
        public event Action Downed;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (hitFlash == null) hitFlash = GetComponentInChildren<HitFlash>();
            ResetFull();
        }

        public void ResetFull()
        {
            Health = MaxHealth;
            Shield = MaxShield;
            Changed?.Invoke();
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!CanBeHit) return;
            float dmg = info.Amount;
            float absorbed = Mathf.Min(Shield, dmg);
            Shield -= absorbed;
            dmg -= absorbed;
            Health = Mathf.Max(0f, Health - dmg);
            hurtInvulnerableUntil = Time.time + motor.Config.hurtInvulnerable;

            hitFlash?.Flash(motor.Config.hurtInvulnerable);
            motor.ApplyKnockback(info.Knockback);
            HitStop.Do(hurtHitStop);
            Changed?.Invoke();

            if (IsDown)
            {
                motor.InputEnabled = false;
                motor.Animator.Play(PlayerAction.Down, motor.Aim, true);
                Downed?.Invoke();
            }
            else
            {
                motor.PlayAction(PlayerAction.Hurt, 0.25f, 0.5f);
            }
        }

        public void AddShield(float amount)
        {
            Shield = Mathf.Min(MaxShield, Shield + amount);
            Changed?.Invoke();
        }
    }
}
