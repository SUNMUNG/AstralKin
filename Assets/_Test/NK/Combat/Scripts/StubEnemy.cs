using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 적이 나오면 교체. 플레이어 전투와 멀티 접속을 시험하려고 만든 가짜 적 2종.
    /// Melee: 다가와서 잠깐 멈췄다가(예고) 근처를 때린다. Ranged: 거리를 두고 탄을 쏜다.
    /// 멀티: 움직임과 체력은 방장 쪽에서만 계산하고, 나머지 PC는 받아서 보여 준다.
    /// 참가자가 때리면 TakeDamage가 방장에게 "이만큼 때렸다"를 보낸다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class StubEnemy : NetworkBehaviour, IDamageable
    {
        public enum Kind : byte { Melee, Ranged }

        public static readonly List<StubEnemy> Alive = new List<StubEnemy>();

        public float maxHealth = 40f;
        public float moveSpeed = 2.2f;
        public float contactRange = 1.0f;
        public float windup = 0.45f;
        public float damage = 10f;
        public float attackCooldown = 1.2f;
        public float keepDistance = 5f;
        public float fireInterval = 1.6f;
        public float bulletSpeed = 6f;

        readonly NetworkVariable<Kind> netKind = new NetworkVariable<Kind>(Kind.Melee);
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(1f);
        readonly NetworkVariable<bool> netWindup = new NetworkVariable<bool>(false);

        Kind pendingKind;
        Rigidbody2D body;
        SpriteRenderer sr;
        HitFlash flash;
        float stunUntil;
        Vector2 knockVelocity;
        float knockUntil;
        float windupUntil = -1f;
        float nextAttack;
        Color baseColor = Color.white;
        Color shownColor = Color.clear;

        public Kind EnemyKind => netKind.Value;
        public Team Team => Team.Enemy;
        public bool CanBeHit => netHealth.Value > 0f;
        public Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.4f;
        public float Health01 => netHealth.Value / maxHealth;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            sr = GetComponentInChildren<SpriteRenderer>();
            if (sr.sprite == null) sr.sprite = ProceduralSprites.Circle(32); // TEMP 도형
            flash = GetComponent<HitFlash>();
        }

        /// <summary>방장이 스폰하기 전에 종류를 정한다.</summary>
        public void Setup(Kind kind)
        {
            pendingKind = kind;
            if (kind == Kind.Ranged)
            {
                maxHealth = 30f;
                moveSpeed = 1.6f;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                netKind.Value = pendingKind;
                netHealth.Value = maxHealth;
                nextAttack = Time.time + Random.Range(0.5f, 1.5f);
            }
            else
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                netHealth.OnValueChanged += OnHealthChanged;
            }
            netKind.OnValueChanged += OnKindChanged;
            ApplyKind();
        }

        public override void OnNetworkDespawn()
        {
            netHealth.OnValueChanged -= OnHealthChanged;
            netKind.OnValueChanged -= OnKindChanged;
        }

        void OnKindChanged(Kind previous, Kind current) => ApplyKind();

        void ApplyKind()
        {
            baseColor = netKind.Value == Kind.Melee ? new Color(0.9f, 0.35f, 0.45f) : new Color(1f, 0.6f, 0.25f);
            if (netKind.Value == Kind.Ranged) maxHealth = 30f;
        }

        void OnHealthChanged(float previous, float current)
        {
            if (current < previous) flash?.Flash(0.15f);
        }

        void OnEnable() => Alive.Add(this);
        void OnDisable() => Alive.Remove(this);

        void Update()
        {
            if (!IsSpawned) return;
            // 공격 예고: 잠깐 밝아진다 (모든 PC에서 보인다)
            var want = netWindup.Value ? Color.Lerp(baseColor, Color.white, 0.6f) : baseColor;
            if (want != shownColor)
            {
                shownColor = want;
                if (flash != null) flash.SetBaseColor(want);
                else sr.color = want;
            }
        }

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            if (Time.time < knockUntil) { body.linearVelocity = knockVelocity; return; }
            var player = NearestStandingPlayer();
            if (player == null || Time.time < stunUntil)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }
            Vector2 to = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = to.magnitude;
            Vector2 dir = dist > 0.001f ? to / dist : Vector2.zero;

            if (netKind.Value == Kind.Melee) MeleeTick(player, dist, dir);
            else RangedTick(dist, dir);
        }

        PlayerNetwork NearestStandingPlayer()
        {
            PlayerNetwork best = null;
            float bestDist = float.MaxValue;
            foreach (var p in PlayerNetwork.All)
            {
                if (p.IsDown) continue;
                float d = Vector2.Distance(p.transform.position, transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        void MeleeTick(PlayerNetwork player, float dist, Vector2 dir)
        {
            if (windupUntil > 0f)
            {
                body.linearVelocity = Vector2.zero;
                if (Time.time >= windupUntil)
                {
                    windupUntil = -1f;
                    netWindup.Value = false;
                    nextAttack = Time.time + attackCooldown;
                    IDamageable hp = player.Health;
                    if (hp.CanBeHit && Vector2.Distance(hp.HitPoint, HitPoint) <= contactRange + 0.3f)
                        hp.TakeDamage(new DamageInfo { Amount = damage, Knockback = dir * 0.6f, SourceTeam = Team.Enemy, Source = gameObject });
                }
                return;
            }
            if (dist <= contactRange && Time.time >= nextAttack)
            {
                windupUntil = Time.time + windup;
                netWindup.Value = true;
                body.linearVelocity = Vector2.zero;
                return;
            }
            body.linearVelocity = dist > contactRange * 0.8f ? dir * moveSpeed : Vector2.zero;
        }

        void RangedTick(float dist, Vector2 dir)
        {
            Vector2 move = Vector2.zero;
            if (dist < keepDistance - 1f) move = -dir;
            else if (dist > keepDistance + 1f) move = dir;
            body.linearVelocity = move * moveSpeed;
            if (Time.time >= nextAttack)
            {
                nextAttack = Time.time + fireInterval;
                FireRpc(HitPoint, dir, bulletSpeed, damage * 0.8f);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FireRpc(Vector2 from, Vector2 dir, float speed, float bulletDamage)
        {
            // 탄은 모든 PC에서 보이지만, 맞았는지는 방장의 탄만 판정한다.
            StubBullet.Spawn(from, dir, speed, bulletDamage, IsServer);
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!CanBeHit) return;
            if (IsSpawned && !IsServer)
            {
                flash?.Flash(0.15f); // 때린 사람 화면에서는 바로 반응
                DamageServerRpc(info.Amount, info.Knockback);
                return;
            }
            ApplyDamage(info.Amount, info.Knockback);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void DamageServerRpc(float amount, Vector2 knockback)
        {
            if (CanBeHit) ApplyDamage(amount, knockback);
        }

        void ApplyDamage(float amount, Vector2 knockback)
        {
            netHealth.Value -= amount;
            flash?.Flash(0.15f);
            windupUntil = -1f;
            netWindup.Value = false;
            stunUntil = Time.time + 0.2f;
            if (knockback.sqrMagnitude > 0.0001f)
            {
                knockVelocity = knockback / 0.12f;
                knockUntil = Time.time + 0.12f;
            }
            if (netHealth.Value <= 0f) Invoke(nameof(Die), 0.05f);
        }

        void Die()
        {
            if (IsSpawned) NetworkObject.Despawn(true);
        }
    }
}
