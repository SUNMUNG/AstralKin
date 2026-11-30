using System;
using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 공격: 기본 공격(좌클릭, 누르고 있으면 연속), 모아 베기(우클릭),
    /// Q 초승달 검기, E 별빛 돌진 베기, R 유성우(적을 때려 게이지를 채워 사용).
    /// 수치는 모두 PlayerConfig에서 읽는다. 형태(진화)마다 PlayerConfig가 달라서 이펙트 색, 검기 개수, 돌진 끝 폭발도 형태에 따라 달라진다.
    /// 아이템 보너스(PlayerMotor.Bonuses): 공격 %, 치명타 확률, 흡혈이 여기서 적용된다.
    /// 멀티: 피해 계산은 조종하는 사람 쪽에서만 한다. 다른 PC에서는 PlayCastVisual로 이펙트만 보여 준다.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        /// <summary>다른 PC에 보여 줄 이펙트 종류.</summary>
        public enum CastKind : byte
        {
            Slash,
            CrescentWave,
            DashSlash,
            Meteors,
            /// <summary>퍼지는 고리 (E 돌진 끝 폭발)</summary>
            Burst
        }

        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [Tooltip("공격 판정 중심이 몸에서 얼마나 앞에 있는지 (유닛)")]
        [SerializeField] float reachOffset = 0.5f;
        [Tooltip("몸 중심 높이 (발 기준, 유닛)")]
        [SerializeField] float bodyHeight = 0.6f;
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

        /// <summary>이펙트가 나올 때: 종류, 위치, 방향, 크기, 난수 씨앗. 멀티에서 다른 PC에 보내는 데 쓴다.</summary>
        public event Action<CastKind, Vector2, Vector2, float, int> CastStarted;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            if (motor.IsRemote) return;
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
            if (health != null && health.IsDown) yield break;
            Vector2 center = Body + aim * reachOffset;
            vfxScale *= Cfg.slashVfxScale;
            SlashVfx.Spawn(center, aim, vfxScale, Cfg.slashColor, 0.12f);
            CastStarted?.Invoke(CastKind.Slash, center, aim, vfxScale, 0);
            CombatQuery.FindTargets(center, range, aim, arc, Team.Player, targets);
            float dealt = 0f;
            foreach (var t in targets)
            {
                Vector2 dir = t.HitPoint - Body;
                float amount = Outgoing(damage);
                dealt += amount;
                t.TakeDamage(new DamageInfo
                {
                    Amount = amount,
                    Knockback = (dir.sqrMagnitude > 0.001f ? dir.normalized : aim) * knockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
            }
            if (targets.Count > 0)
            {
                GainUlt(targets.Count);
                Lifesteal(dealt);
                HitStop.Do(hitStop);
            }
        }

        // ---- Q: 초승달 검기 ----
        void TryQ()
        {
            if (Time.time < qReadyAt || motor.IsForcedMoving) return;
            qReadyAt = Time.time + Cfg.qCooldown;
            Vector2 aim = motor.Aim;
            Vector2 from = Body + aim * reachOffset;
            motor.PlayAction(PlayerAction.SkillQ, 0.3f, 0.3f);
            float qAmount = Outgoing(Cfg.qDamage);
            int count = Mathf.Max(1, Cfg.qWaveCount);
            for (int i = 0; i < count; i++)
            {
                CrescentWave.Spawn(from, WaveDirection(aim, i, count), Cfg.qSpeed, Cfg.qRange, Cfg.qRadius,
                    new DamageInfo { Amount = qAmount, SourceTeam = Team.Player, Source = gameObject },
                    Cfg.qKnockback, hits => { GainUlt(hits); Lifesteal(qAmount * hits); }, false, Cfg.skillColor);
            }
            CastStarted?.Invoke(CastKind.CrescentWave, from, aim, 1f, 0);
        }

        /// <summary>검기가 여러 개일 때 i번째 검기의 방향 (가운데를 기준으로 부채꼴).</summary>
        Vector2 WaveDirection(Vector2 aim, int index, int count)
        {
            float angle = (index - (count - 1) * 0.5f) * Cfg.qSpreadAngle;
            return Quaternion.Euler(0f, 0f, angle) * aim;
        }

        // ---- E: 별빛 돌진 베기 ----
        void TryE()
        {
            if (Time.time < eReadyAt || motor.IsForcedMoving) return;
            eReadyAt = Time.time + Cfg.eCooldown;
            Vector2 aim = motor.Aim;
            Vector2 mid = Body + aim * (Cfg.eDistance * 0.5f);
            eHitOnce.Clear();
            eActive = true;
            motor.StartForcedMove(aim, Cfg.eDistance, Cfg.eDuration, Cfg.eDuration + 0.1f, OnEDashEnded);
            motor.PlayAction(PlayerAction.SkillE, Cfg.eDuration + 0.15f, 0f);
            SlashVfx.Spawn(mid, aim, 2.2f, Cfg.skillColor, 0.2f);
            CastStarted?.Invoke(CastKind.DashSlash, mid, aim, 2.2f, 0);
        }

        /// <summary>돌진이 끝났을 때. 폭발이 있는 형태(eBurstRadius &gt; 0)는 멈춘 자리에서 주변을 한 번 더 때린다.</summary>
        void OnEDashEnded()
        {
            eActive = false;
            if (Cfg.eBurstRadius <= 0f || (health != null && health.IsDown)) return;
            Vector2 at = Body;
            float size = Cfg.eBurstRadius * 2f;
            RingBurstVfx.Spawn(at, size, Cfg.skillColor, 0.25f);
            CastStarted?.Invoke(CastKind.Burst, at, motor.Aim, size, 0);
            CombatQuery.FindTargets(at, Cfg.eBurstRadius, motor.Aim, 360f, Team.Player, targets);
            float dealt = 0f;
            foreach (var t in targets)
            {
                Vector2 away = t.HitPoint - at;
                float amount = Outgoing(Cfg.eBurstDamage);
                dealt += amount;
                t.TakeDamage(new DamageInfo
                {
                    Amount = amount,
                    Knockback = (away.sqrMagnitude > 0.001f ? away.normalized : motor.Aim) * Cfg.eBurstKnockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
            }
            if (targets.Count > 0)
            {
                GainUlt(targets.Count);
                Lifesteal(dealt);
                HitStop.Do(Cfg.heavyHitStop);
            }
        }

        void FixedUpdate()
        {
            if (!eActive) return;
            CombatQuery.FindTargets(Body, Cfg.eRadius, motor.Aim, 360f, Team.Player, targets);
            int hits = 0;
            float eDealt = 0f;
            foreach (var t in targets)
            {
                if (!eHitOnce.Add(t)) continue;
                Vector2 side = t.HitPoint - Body;
                float amount = Outgoing(Cfg.eDamage);
                eDealt += amount;
                t.TakeDamage(new DamageInfo
                {
                    Amount = amount,
                    Knockback = (side.sqrMagnitude > 0.001f ? side.normalized : motor.Aim) * Cfg.eKnockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
                hits++;
            }
            if (hits > 0)
            {
                GainUlt(hits);
                Lifesteal(eDealt);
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
            int seed = Random.Range(int.MinValue, int.MaxValue);
            Vector2 center = transform.position;
            SpawnMeteors(center, seed, false);
            CastStarted?.Invoke(CastKind.Meteors, center, motor.Aim, 1f, seed);
        }

        /// <summary>같은 씨앗이면 모든 PC에서 같은 자리에 유성이 떨어진다.</summary>
        void SpawnMeteors(Vector2 center, int seed, bool cosmetic)
        {
            var rng = new System.Random(seed);
            float amount = cosmetic ? 0f : Outgoing(Cfg.ultDamage);
            var dmg = new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject };
            System.Action<int> onHit = null;
            if (!cosmetic) onHit = hits => Lifesteal(amount * hits);
            for (int i = 0; i < Cfg.ultMeteorCount; i++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = Mathf.Sqrt((float)rng.NextDouble()) * Cfg.ultArea;
                Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                float delay = Cfg.ultDuration * i / Mathf.Max(1, Cfg.ultMeteorCount);
                MeteorStrike.Spawn(p, delay, Cfg.ultTelegraph, Cfg.ultMeteorRadius, dmg, Cfg.ultKnockback, Cfg.ultHitStop, cosmetic, onHit);
            }
        }

        /// <summary>다른 사람이 쓴 공격의 이펙트만 보여 준다 (피해 없음). PlayerNetwork가 부른다.</summary>
        public void PlayCastVisual(CastKind kind, Vector2 position, Vector2 aim, float scale, int seed)
        {
            switch (kind)
            {
                case CastKind.Slash:
                    SlashVfx.Spawn(position, aim, scale, Cfg.slashColor, 0.12f);
                    break;
                case CastKind.CrescentWave:
                    int count = Mathf.Max(1, Cfg.qWaveCount);
                    for (int i = 0; i < count; i++)
                    {
                        CrescentWave.Spawn(position, WaveDirection(aim, i, count), Cfg.qSpeed, Cfg.qRange, Cfg.qRadius,
                            new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, Cfg.skillColor);
                    }
                    break;
                case CastKind.DashSlash:
                    SlashVfx.Spawn(position, aim, scale, Cfg.skillColor, 0.2f);
                    break;
                case CastKind.Burst:
                    RingBurstVfx.Spawn(position, scale, Cfg.skillColor, 0.25f);
                    break;
                case CastKind.Meteors:
                    SpawnMeteors(position, seed, true);
                    break;
            }
        }

        /// <summary>아이템 보너스를 넣은 피해: 공격 %를 더하고, 치명타 확률로 치명타 배율을 곱한다.</summary>
        float Outgoing(float baseDamage)
        {
            var b = motor.Bonuses;
            float amount = baseDamage * (1f + b.DamagePercent / 100f);
            if (b.CritChancePercent > 0f && Random.value * 100f < b.CritChancePercent) amount *= b.CritMultiplier;
            return amount;
        }

        /// <summary>흡혈: 준 피해의 일부만큼 체력을 회복한다.</summary>
        void Lifesteal(float dealt)
        {
            float percent = motor.Bonuses.LifestealPercent;
            if (percent > 0f && health != null) health.Heal(dealt * percent / 100f);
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
