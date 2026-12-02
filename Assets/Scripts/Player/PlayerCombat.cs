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
    /// 수치는 모두 PlayerConfig에서 읽는다. 형태(진화)마다 PlayerConfig가 달라서 아래 변화도 형태에 따라 달라진다:
    /// 이펙트 색, 검기 개수, 돌진 끝 폭발, 한 바퀴 회전 베기, 기본 공격 검기, E 연속 사용, 대시 피해.
    /// 아이템 보너스(PlayerMotor.Bonuses): 공격 %, 치명타 확률, 흡혈이 여기서 적용된다.
    /// 아이템 특수 효과도 여기서 낸다: 검술교본(기본 공격 때 검기 하나 더), 고드름(강공격 때 얼음 부채꼴).
    /// 소모품(에너지드링크)은 AddUltGaugePercent로 R 게이지를 채운다.
    /// 멀티: 피해 계산은 조종하는 사람 쪽에서만 한다. 다른 PC에서는 PlayCastVisual로 이펙트만 보여 준다.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        /// <summary>다른 PC에 보여 줄 이펙트 종류. 네트워크로 번호를 보내므로 새 종류는 끝에 더한다.</summary>
        public enum CastKind : byte
        {
            Slash,
            CrescentWave,
            DashSlash,
            Meteors,
            /// <summary>퍼지는 고리 (E 돌진 끝 폭발)</summary>
            Burst,
            /// <summary>한 바퀴 회전 베기 (고리 모양)</summary>
            SpinSlash,
            /// <summary>기본 공격에서 나가는 작은 검기</summary>
            AttackWave,
            /// <summary>아이템(검술교본)으로 기본 공격 때 더 나가는 검기</summary>
            ItemWave,
            /// <summary>아이템(고드름)으로 강공격 때 쏘는 얼음 (scale = 개수)</summary>
            IceShards
        }

        /// <summary>모아 베기 각도가 이 값 이상이면 "한 바퀴 회전 베기"로 본다 (몸 중심에서 둥글게 때리고 이펙트가 고리).</summary>
        const float SpinArc = 300f;

        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [Tooltip("공격 판정 중심이 몸에서 얼마나 앞에 있는지 (유닛)")]
        [SerializeField] float reachOffset = 0.5f;
        [Tooltip("몸 중심 높이 (발 기준, 유닛)")]
        [SerializeField] float bodyHeight = 0.6f;

        readonly List<IDamageable> targets = new List<IDamageable>();
        readonly HashSet<IDamageable> eHitOnce = new HashSet<IDamageable>();
        readonly HashSet<IDamageable> dashHitOnce = new HashSet<IDamageable>();

        float nextAttack;
        float qReadyAt;
        int eUsed;            // 지금 쓰고 없는 E 횟수
        float eRechargeLeft;  // 다음 E 하나가 다시 찰 때까지 남은 시간
        bool charging;
        float chargeStart;
        bool eActive;

        PlayerConfig Cfg => motor.Config;
        Vector2 Body => (Vector2)transform.position + Vector2.up * bodyHeight;

        public float UltGauge { get; private set; }
        public float UltGaugeMax => Cfg.ultGaugeMax;
        public bool UltReady => UltGauge >= Cfg.ultGaugeMax;
        public float QCooldownLeft => Mathf.Max(0f, qReadyAt - Time.time);
        /// <summary>E를 쓸 수 있을 때까지 남은 시간. 남은 횟수가 있으면 0.</summary>
        public float ECooldownLeft => EChargesLeft > 0 ? 0f : Mathf.Max(0f, eRechargeLeft);
        /// <summary>E를 연속으로 쓸 수 있는 최대 횟수 (형태마다 다름).</summary>
        public int EChargesMax => Mathf.Max(1, Cfg.eCharges);
        /// <summary>지금 남은 E 횟수.</summary>
        public int EChargesLeft => Mathf.Max(0, EChargesMax - eUsed);
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / Cfg.heavyChargeTime) : 0f;

        /// <summary>이펙트가 나올 때: 종류, 위치, 방향, 크기, 난수 씨앗. 멀티에서 다른 PC에 보내는 데 쓴다.</summary>
        public event Action<CastKind, Vector2, Vector2, float, int> CastStarted;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
            motor.Dashed += OnDashed;
        }

        void OnDestroy()
        {
            if (motor != null) motor.Dashed -= OnDashed;
        }

        void Update()
        {
            if (motor.IsRemote) return;
            RechargeE();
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
            StartCoroutine(HitAfter(Cfg.attackHitDelay, aim, Cfg.attackRange, Cfg.attackArc, Cfg.attackDamage, Cfg.attackKnockback, Cfg.attackHitStop, 1f, true));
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
                StartCoroutine(HitAfter(0.06f, aim, range, Cfg.heavyArc, dmg, Cfg.heavyKnockback * Mathf.Lerp(0.5f, 1f, c), Cfg.heavyHitStop, Mathf.Lerp(1.1f, 1.6f, c), false));
            }
        }

        /// <summary>
        /// 베기 한 번: 이펙트를 보여 주고 범위 안의 적을 때린다.
        /// basic이면 기본 공격이다 (기본 공격 검기가 있는 형태는 여기서 검기도 나간다).
        /// </summary>
        IEnumerator HitAfter(float delay, Vector2 aim, float range, float arc, float damage, float knockback, float hitStop, float vfxScale, bool basic)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;

            bool spin = arc >= SpinArc;
            Vector2 center = spin ? Body : Body + aim * reachOffset;
            if (spin)
            {
                // 한 바퀴 회전 베기: 몸 중심에서 둥글게. 이펙트는 고리.
                float size = range * 2f;
                RingBurstVfx.Spawn(center, size, Cfg.slashColor, 0.18f);
                CastStarted?.Invoke(CastKind.SpinSlash, center, aim, size, 0);
            }
            else
            {
                vfxScale *= Cfg.slashVfxScale;
                SlashVfx.Spawn(center, aim, vfxScale, Cfg.slashColor, 0.12f);
                CastStarted?.Invoke(CastKind.Slash, center, aim, vfxScale, 0);
            }

            if (basic && Cfg.attackWaveDamage > 0f)
            {
                // 기본 공격 검기: 작은 검기 하나가 앞으로 나간다
                float waveAmount = Outgoing(Cfg.attackWaveDamage);
                CrescentWave.Spawn(center, aim, Cfg.qSpeed, Cfg.attackWaveRange, Cfg.attackWaveRadius,
                    new DamageInfo { Amount = waveAmount, SourceTeam = Team.Player, Source = gameObject },
                    0.2f, hits => Lifesteal(waveAmount * hits), false, Cfg.slashColor, AttackWaveScale);
                CastStarted?.Invoke(CastKind.AttackWave, center, aim, AttackWaveScale, 0);
            }

            if (basic && motor.Bonuses.BasicAttackWavePercent > 0f)
            {
                // 아이템(검술교본): 기본 공격 피해의 %만큼 검기가 하나 더 나간다
                float itemWave = Outgoing(Cfg.attackDamage * motor.Bonuses.BasicAttackWavePercent / 100f);
                CrescentWave.Spawn(center, aim, Cfg.qSpeed, ItemWaveRange, ItemWaveRadius,
                    new DamageInfo { Amount = itemWave, SourceTeam = Team.Player, Source = gameObject },
                    0.2f, hits => Lifesteal(itemWave * hits), false, Cfg.slashColor, ItemWaveScale);
                CastStarted?.Invoke(CastKind.ItemWave, center, aim, ItemWaveScale, 0);
            }

            if (!basic && motor.Bonuses.HeavyIceShardCount > 0)
            {
                // 아이템(고드름): 강공격 피해의 %만큼 얼음을 부채꼴로 쏜다
                int shards = motor.Bonuses.HeavyIceShardCount;
                float iceAmount = damage * motor.Bonuses.HeavyIceShardPercent / 100f;
                for (int i = 0; i < shards; i++)
                {
                    float amount = Outgoing(iceAmount);
                    IceShard.Spawn(Body, FanDirection(aim, i, shards, IceFanAngle), IceSpeed, IceRange, IceRadius,
                        new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject },
                        0.5f, hits => { GainUlt(hits); Lifesteal(amount * hits); });
                }
                CastStarted?.Invoke(CastKind.IceShards, Body, aim, shards, 0);
            }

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

        /// <summary>기본 공격 검기의 그림 크기 (Q 검기 대비).</summary>
        const float AttackWaveScale = 0.6f;

        // TEMP: 아이템 특수 효과의 날아가는 거리·속도·크기 (기획에 값 없음)
        const float ItemWaveRange = 5f;
        const float ItemWaveRadius = 0.45f;
        const float ItemWaveScale = 0.6f;
        const float IceFanAngle = 30f;
        const float IceSpeed = 9f;
        const float IceRange = 6f;
        const float IceRadius = 0.35f;

        /// <summary>count개를 aim을 가운데로 전체 angle도 안에 고르게 펼친 i번째 방향.</summary>
        static Vector2 FanDirection(Vector2 aim, int i, int count, float angle)
        {
            if (count <= 1) return aim;
            float a = -angle * 0.5f + angle * i / (count - 1);
            return (Vector2)(Quaternion.Euler(0, 0, a) * aim);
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
            if (EChargesLeft <= 0 || motor.IsForcedMoving) return;
            if (eUsed == 0) eRechargeLeft = Cfg.eCooldown;
            eUsed++;
            Vector2 aim = motor.Aim;
            Vector2 mid = Body + aim * (Cfg.eDistance * 0.5f);
            eHitOnce.Clear();
            eActive = true;
            motor.StartForcedMove(aim, Cfg.eDistance, Cfg.eDuration, Cfg.eDuration + 0.1f, OnEDashEnded);
            motor.PlayAction(PlayerAction.SkillE, Cfg.eDuration + 0.15f, 0f);
            SlashVfx.Spawn(mid, aim, 2.2f, Cfg.skillColor, 0.2f);
            CastStarted?.Invoke(CastKind.DashSlash, mid, aim, 2.2f, 0);
        }

        /// <summary>쓴 E 횟수를 eCooldown마다 하나씩 되돌린다.</summary>
        void RechargeE()
        {
            if (eUsed <= 0) return;
            eRechargeLeft -= Time.deltaTime;
            if (eRechargeLeft > 0f) return;
            eUsed--;
            eRechargeLeft = eUsed > 0 ? Cfg.eCooldown : 0f;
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

        // ---- 대시(Space) 피해: 대시로 지나간 적을 때리는 형태 ----
        void OnDashed(Vector2 dir)
        {
            if (motor.IsRemote || Cfg.dashDamage <= 0f) return;
            dashHitOnce.Clear();
            Vector2 mid = Body + dir * (Cfg.dashDistance * 0.5f);
            SlashVfx.Spawn(mid, dir, DashSlashScale, Cfg.skillColor, 0.18f);
            CastStarted?.Invoke(CastKind.DashSlash, mid, dir, DashSlashScale, 0);
        }

        /// <summary>대시 피해 이펙트의 크기.</summary>
        const float DashSlashScale = 1.6f;

        void FixedUpdate()
        {
            if (motor.IsRemote) return;
            if (eActive) Sweep(Cfg.eRadius, Cfg.eDamage, Cfg.eKnockback, eHitOnce);
            else if (Cfg.dashDamage > 0f && motor.IsDashing) Sweep(Cfg.dashHitRadius, Cfg.dashDamage, Cfg.dashKnockback, dashHitOnce);
        }

        /// <summary>움직이는 동안 몸 주변의 적을 때린다. 한 번 움직일 때 같은 적은 한 번만 맞는다.</summary>
        void Sweep(float radius, float damage, float knockback, HashSet<IDamageable> hitOnce)
        {
            CombatQuery.FindTargets(Body, radius, motor.Aim, 360f, Team.Player, targets);
            int hits = 0;
            float dealt = 0f;
            foreach (var t in targets)
            {
                if (!hitOnce.Add(t)) continue;
                Vector2 side = t.HitPoint - Body;
                float amount = Outgoing(damage);
                dealt += amount;
                t.TakeDamage(new DamageInfo
                {
                    Amount = amount,
                    Knockback = (side.sqrMagnitude > 0.001f ? side.normalized : motor.Aim) * knockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
                hits++;
            }
            if (hits > 0)
            {
                GainUlt(hits);
                Lifesteal(dealt);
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
                case CastKind.Meteors:
                    SpawnMeteors(position, seed, true);
                    break;
                case CastKind.Burst:
                    RingBurstVfx.Spawn(position, scale, Cfg.skillColor, 0.25f);
                    break;
                case CastKind.SpinSlash:
                    RingBurstVfx.Spawn(position, scale, Cfg.slashColor, 0.18f);
                    break;
                case CastKind.AttackWave:
                    CrescentWave.Spawn(position, aim, Cfg.qSpeed, Cfg.attackWaveRange, Cfg.attackWaveRadius,
                        new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, Cfg.slashColor, scale);
                    break;
                case CastKind.ItemWave:
                    CrescentWave.Spawn(position, aim, Cfg.qSpeed, ItemWaveRange, ItemWaveRadius,
                        new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, Cfg.slashColor, scale);
                    break;
                case CastKind.IceShards:
                    int shards = Mathf.Max(1, Mathf.RoundToInt(scale));
                    for (int i = 0; i < shards; i++)
                        IceShard.Spawn(position, FanDirection(aim, i, shards, IceFanAngle), IceSpeed, IceRange, IceRadius,
                            new DamageInfo { SourceTeam = Team.Player }, 0f, null, true);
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

        /// <summary>R 게이지를 최대치의 percent%만큼 채운다 (소모품). 이미 가득 차 있으면 false.</summary>
        public bool AddUltGaugePercent(float percent)
        {
            if (UltGauge >= Cfg.ultGaugeMax) return false;
            UltGauge = Mathf.Min(Cfg.ultGaugeMax, UltGauge + Cfg.ultGaugeMax * percent / 100f);
            return true;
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
