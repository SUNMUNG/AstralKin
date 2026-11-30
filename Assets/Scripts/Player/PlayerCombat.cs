using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 공격: 기본 공격(좌클릭, 누르고 있으면 연속), 모아 베기(우클릭),
    /// Q 초승달 검기, E 별빛 돌진 베기, R 유성우(적을 때려 게이지를 채워 사용).
    /// 수치는 모두 PlayerConfig에서 읽는다.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [Tooltip("공격 판정 중심이 몸에서 얼마나 앞에 있는지 (유닛)")]
        [SerializeField] float reachOffset = 0.5f;
        [Tooltip("몸 중심 높이 (발 기준, 유닛)")]
        [SerializeField] float bodyHeight = 0.6f;
        [SerializeField] Color slashColor = new Color(1f, 0.95f, 0.7f, 0.9f);

        readonly List<IDamageable> targets = new List<IDamageable>();
        readonly HashSet<IDamageable> eHitOnce = new HashSet<IDamageable>();

        float nextAttack;
        float qReadyAt;
        float eReadyAt;
        bool charging;
        float chargeStart;
        bool eActive;

        PlayerConfig Cfg => motor.Config;
        Vector2 Body => (Vector2)transform.position + Vector2.up * bodyHeight;

        public float UltGauge { get; private set; }
        public float UltGaugeMax => Cfg.ultGaugeMax;
        public bool UltReady => UltGauge >= Cfg.ultGaugeMax;
        public float QCooldownLeft => Mathf.Max(0f, qReadyAt - Time.time);
        public float ECooldownLeft => Mathf.Max(0f, eReadyAt - Time.time);
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / Cfg.heavyChargeTime) : 0f;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            if (!motor.InputEnabled || (health != null && health.IsDown))
            {
                charging = false;
                return;
            }
            var input = motor.Input;

            if (input.UltPressed) TryUlt();
            if (input.SkillEPressed) TryE();
            if (input.SkillQPressed) TryQ();

            UpdateHeavy(input);
            if (!charging && input.AttackHeld) TryAttack();
        }

        // ---- 기본 공격 ----
        void TryAttack()
        {
            if (Time.time < nextAttack || motor.IsForcedMoving) return;
            nextAttack = Time.time + Cfg.attackInterval;
            Vector2 aim = motor.Aim;
            motor.PlayAction(PlayerAction.Attack, Cfg.attackInterval * 0.9f, Cfg.attackMoveMultiplier);
            StartCoroutine(HitAfter(Cfg.attackHitDelay, aim, Cfg.attackRange, Cfg.attackArc, Cfg.attackDamage, Cfg.attackKnockback, Cfg.attackHitStop, 1f));
        }

        // ---- 강공격: 모아 베기 ----
        void UpdateHeavy(PlayerInputReader input)
        {
            if (input.HeavyPressed && !motor.IsForcedMoving && Time.time >= nextAttack)
            {
                charging = true;
                chargeStart = Time.time;
            }
            if (!charging) return;
            motor.SlowMove(Cfg.heavyChargeMoveMultiplier, 0.1f);
            motor.Animator.SetFacing(motor.Aim);
            if (input.HeavyReleased || !input.HeavyHeld)
            {
                float c = Charge01;
                charging = false;
                nextAttack = Time.time + Cfg.heavyRecovery;
                Vector2 aim = motor.Aim;
                float dmg = Mathf.Lerp(Cfg.heavyMinDamage, Cfg.heavyMaxDamage, c);
                float range = Mathf.Lerp(Cfg.attackRange, Cfg.heavyRange, c);
                motor.PlayAction(PlayerAction.Heavy, Cfg.heavyRecovery, Cfg.attackMoveMultiplier);
                StartCoroutine(HitAfter(0.06f, aim, range, Cfg.heavyArc, dmg, Cfg.heavyKnockback * Mathf.Lerp(0.5f, 1f, c), Cfg.heavyHitStop, Mathf.Lerp(1.1f, 1.6f, c)));
            }
        }

        IEnumerator HitAfter(float delay, Vector2 aim, float range, float arc, float damage, float knockback, float hitStop, float vfxScale)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Vector2 center = Body + aim * reachOffset;
            SlashVfx.Spawn(center, aim, vfxScale, slashColor, 0.12f);
            CombatQuery.FindTargets(center, range, aim, arc, Team.Player, targets);
            foreach (var t in targets)
            {
                Vector2 dir = t.HitPoint - Body;
                t.TakeDamage(new DamageInfo
                {
                    Amount = damage,
                    Knockback = (dir.sqrMagnitude > 0.001f ? dir.normalized : aim) * knockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
            }
            if (targets.Count > 0)
            {
                GainUlt(targets.Count);
                HitStop.Do(hitStop);
            }
        }

        // ---- Q: 초승달 검기 ----
        void TryQ()
        {
            if (Time.time < qReadyAt || motor.IsForcedMoving) return;
            qReadyAt = Time.time + Cfg.qCooldown;
            Vector2 aim = motor.Aim;
            motor.PlayAction(PlayerAction.SkillQ, 0.3f, 0.3f);
            CrescentWave.Spawn(Body + aim * reachOffset, aim, Cfg.qSpeed, Cfg.qRange, Cfg.qRadius,
                new DamageInfo { Amount = Cfg.qDamage, SourceTeam = Team.Player, Source = gameObject },
                Cfg.qKnockback, GainUlt);
        }

        // ---- E: 별빛 돌진 베기 ----
        void TryE()
        {
            if (Time.time < eReadyAt || motor.IsForcedMoving) return;
            eReadyAt = Time.time + Cfg.eCooldown;
            Vector2 aim = motor.Aim;
            eHitOnce.Clear();
            eActive = true;
            motor.StartForcedMove(aim, Cfg.eDistance, Cfg.eDuration, Cfg.eDuration + 0.1f, () => eActive = false);
            motor.PlayAction(PlayerAction.SkillE, Cfg.eDuration + 0.15f, 0f);
            SlashVfx.Spawn(Body + aim * (Cfg.eDistance * 0.5f), aim, 2.2f, new Color(0.6f, 0.9f, 1f, 0.8f), 0.2f);
        }

        void FixedUpdate()
        {
            if (!eActive) return;
            CombatQuery.FindTargets(Body, Cfg.eRadius, motor.Aim, 360f, Team.Player, targets);
            int hits = 0;
            foreach (var t in targets)
            {
                if (!eHitOnce.Add(t)) continue;
                Vector2 side = t.HitPoint - Body;
                t.TakeDamage(new DamageInfo
                {
                    Amount = Cfg.eDamage,
                    Knockback = (side.sqrMagnitude > 0.001f ? side.normalized : motor.Aim) * Cfg.eKnockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
                hits++;
            }
            if (hits > 0)
            {
                GainUlt(hits);
                HitStop.Do(Cfg.attackHitStop);
            }
        }

        // ---- R: 유성우 ----
        void TryUlt()
        {
            if (!UltReady || motor.IsForcedMoving) return;
            UltGauge = 0f;
            motor.PlayAction(PlayerAction.Ult, 0.5f, 0f);
            motor.AddInvulnerable(0.5f);
            var dmg = new DamageInfo { Amount = Cfg.ultDamage, SourceTeam = Team.Player, Source = gameObject };
            for (int i = 0; i < Cfg.ultMeteorCount; i++)
            {
                Vector2 p = (Vector2)transform.position + Random.insideUnitCircle * Cfg.ultArea;
                float delay = Cfg.ultDuration * i / Mathf.Max(1, Cfg.ultMeteorCount);
                MeteorStrike.Spawn(p, delay, Cfg.ultTelegraph, Cfg.ultMeteorRadius, dmg, Cfg.ultKnockback, Cfg.ultHitStop);
            }
        }

        void GainUlt(int hits)
        {
            UltGauge = Mathf.Min(Cfg.ultGaugeMax, UltGauge + hits * Cfg.ultGainPerHit);
        }

        void OnDrawGizmosSelected()
        {
            if (motor == null || motor.Config == null) return;
            Gizmos.color = Color.red;
            Vector2 aim = Application.isPlaying ? motor.Aim : Vector2.right;
            Gizmos.DrawWireSphere(Body + aim * reachOffset, motor.Config.attackRange);
        }
    }
}
