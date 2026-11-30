using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using AstralKin.Shop;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 적 공통 기능: 체력, 피격(점멸·넉백·경직), 죽음, 재화 드랍.
    /// 움직임과 공격은 MeleeEnemy, RangedEnemy 같은 자식 클래스가 Think()에서 정한다.
    ///
    /// 멀티(SH 3단계): 움직임·체력·공격 시점은 방장이 정한다. 나머지 PC는 위치(NetworkTransform)와 체력을 받아서 보여 준다.
    /// - 참가자가 적을 때리면 TakeDamage가 방장에게 "이만큼 때렸다"를 보내고, 방장이 체력을 깎아 모두에게 알린다.
    ///   그래서 2명이 같은 적을 때려도 모든 화면의 체력이 같다.
    /// - 적의 공격이 플레이어에게 맞았는지는 맞는 사람 화면에서 정한다 (플레이어 체력이 그 사람 PC에서 계산되기 때문, NK 3단계).
    /// - 재화는 사람마다 따로 떨어진다 (질답지 9-5 "각자 드랍").
    /// 네트워크 없이(NetworkManager가 안 돌 때) 씬에 놓아도 혼자서 그대로 돈다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(NetworkObject))]
    public abstract class Enemy : NetworkBehaviour, IDamageable
    {
        /// <summary>살아 있는 적 전부 (모든 PC에서). 방 클리어 판정은 방장 쪽에서만 한다.</summary>
        public static readonly List<Enemy> Alive = new List<Enemy>();

        [SerializeField] protected EnemyConfig config;
        [SerializeField] protected SpriteRenderer visual;
        [SerializeField] HitFlash hitFlash;
        [Tooltip("죽을 때 떨어뜨리는 재화 (네트워크 오브젝트가 아니다. PC마다 자기 몫을 따로 만든다)")]
        [SerializeField] CurrencyPickup currencyPrefab;

        // 방장이 쓰고 모두가 읽는 값. -1은 "아직 받은 적 없음".
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(-1f);
        readonly NetworkVariable<float> netMaxHealth = new NetworkVariable<float>(-1f);

        protected Rigidbody2D body;
        float health;
        float maxHealth;
        float knockUntil;
        Vector2 knockVelocity;
        float stunUntil;
        float localFlashAt = -1f;
        bool deathShown;
        Transform target;

        public EnemyConfig Config => config;
        public float Health => health;
        /// <summary>인원 배율이 들어간 최대 체력.</summary>
        public float MaxHealth => maxHealth;
        public bool IsDead => health <= 0f;

        public Team Team => Team.Enemy;
        public bool CanBeHit => !IsDead;
        public virtual Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.4f;

        /// <summary>맞았을 때 (방장·혼자일 때는 피해를 계산한 순간, 참가자 PC에서는 체력을 받은 순간).</summary>
        public event Action<Enemy> Damaged;
        /// <summary>죽었을 때 (한 번만). 방 클리어 판정용이라 방장·혼자일 때만 불린다.</summary>
        public event Action<Enemy> Died;

        /// <summary>네트워크가 돌고 있는지 (방 열기·참가 뒤).</summary>
        protected static bool NetActive
        {
            get
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        /// <summary>이 PC가 움직임·체력·공격을 정하는지. 방장이거나, 네트워크 없이 혼자 돌 때 true.</summary>
        protected bool RunsLogic => IsSpawned ? IsServer : !NetActive;

        /// <summary>
        /// 쫓아갈 플레이어: 쓰러지지 않은 플레이어 중 가장 가까운 사람 (없으면 null). 방장 쪽에서만 의미가 있다.
        /// </summary>
        protected Transform Target => target;
        protected bool Stunned => Time.time < stunUntil || Time.time < knockUntil;

        protected virtual void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            if (hitFlash == null) hitFlash = GetComponent<HitFlash>();
            if (TryGetComponent<CircleCollider2D>(out var bodyCollider)) bodyCollider.radius = config.bodyRadius;
            maxHealth = config.maxHealth;
            health = maxHealth;
        }

        protected virtual void OnEnable() => Alive.Add(this);
        protected virtual void OnDisable() => Alive.Remove(this);

        /// <summary>
        /// 인원에 따른 체력 배율을 넣는다. 방(Room)이 소환 직후, 네트워크에 내보내기(Spawn) 전에 부른다.
        /// </summary>
        public void ApplyHealthMultiplier(float multiplier)
        {
            maxHealth = config.maxHealth * Mathf.Max(0.01f, multiplier);
            health = maxHealth;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                netMaxHealth.Value = maxHealth;
                netHealth.Value = health;
                return;
            }
            // 참가자 PC: 위치는 NetworkTransform이 옮겨 주므로 물리로 움직이지 않는다.
            body.bodyType = RigidbodyType2D.Kinematic;
            body.linearVelocity = Vector2.zero;
            netHealth.OnValueChanged += OnNetHealthChanged;
            netMaxHealth.OnValueChanged += OnNetMaxHealthChanged;
            if (netMaxHealth.Value > 0f) maxHealth = netMaxHealth.Value;
            if (netHealth.Value >= 0f) health = netHealth.Value;
            if (IsDead) ShowDeath();
        }

        public override void OnNetworkDespawn()
        {
            netHealth.OnValueChanged -= OnNetHealthChanged;
            netMaxHealth.OnValueChanged -= OnNetMaxHealthChanged;
        }

        void FixedUpdate()
        {
            if (!RunsLogic) return;
            if (IsDead) { body.linearVelocity = Vector2.zero; return; }
            if (Time.time < knockUntil) { body.linearVelocity = knockVelocity; return; }
            FindTarget();
            if (target == null)
            {
                // 노릴 플레이어가 없으면(모두 쓰러짐 등) 멈추고 하던 공격을 거둔다.
                body.linearVelocity = Vector2.zero;
                OnInterrupted();
                return;
            }
            if (Time.time < stunUntil) { body.linearVelocity = Vector2.zero; return; }
            Think();
        }

        void FindTarget()
        {
            target = null;
            float best = float.MaxValue;
            if (PlayerNetwork.All.Count > 0)
            {
                foreach (var p in PlayerNetwork.All)
                {
                    if (p == null || p.IsDown) continue;
                    float d = ((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude;
                    if (d < best) { best = d; target = p.transform; }
                }
                return;
            }
            // 네트워크 없이 씬에 놓인 플레이어 (혼자 테스트)
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            var hp = motor.GetComponent<PlayerHealth>();
            if (hp != null && hp.IsDown) return;
            target = motor.transform;
        }

        /// <summary>매 물리 프레임마다 움직임과 공격을 정한다. 방장·혼자일 때만, 경직·넉백·사망 중이 아닐 때 불린다.</summary>
        protected abstract void Think();

        /// <summary>공격 도중 맞으면 불린다 (방장·혼자일 때). 예고 동작 취소 같은 처리를 한다.</summary>
        protected virtual void OnInterrupted() { }

        public void TakeDamage(in DamageInfo info)
        {
            if (!CanBeHit) return;
            if (!RunsLogic)
            {
                if (!IsSpawned) return;
                // 때린 사람 화면에서는 바로 반짝이고, 실제 피해는 방장이 계산한다.
                hitFlash?.Flash(0.15f);
                localFlashAt = Time.time;
                DamageServerRpc(info.Amount, info.Knockback);
                return;
            }
            ApplyDamage(info.Amount, info.Knockback);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void DamageServerRpc(float amount, Vector2 knockback)
        {
            if (!CanBeHit || amount <= 0f) return;
            ApplyDamage(amount, knockback);
        }

        void ApplyDamage(float amount, Vector2 knockback)
        {
            health = Mathf.Max(0f, health - amount);
            if (IsSpawned) netHealth.Value = health;
            hitFlash?.Flash(0.15f);
            stunUntil = Time.time + config.hitStun;
            Vector2 kb = knockback * config.knockbackTaken;
            if (kb.sqrMagnitude > 0.0001f)
            {
                const float knockTime = 0.12f;
                knockVelocity = kb / knockTime;
                knockUntil = Time.time + knockTime;
            }
            OnInterrupted();
            Damaged?.Invoke(this);
            if (IsDead) Die();
        }

        // ---- 참가자 PC: 방장이 보낸 체력 ----

        void OnNetMaxHealthChanged(float previous, float current)
        {
            if (current > 0f) maxHealth = current;
        }

        void OnNetHealthChanged(float previous, float current)
        {
            health = current;
            // 내가 방금 때려서 이미 반짝였으면 한 번 더 반짝이지 않는다.
            if (current < previous && Time.time - localFlashAt > 0.2f) hitFlash?.Flash(0.15f);
            Damaged?.Invoke(this);
            if (IsDead) ShowDeath();
        }

        // ---- 죽음 ----

        void Die()
        {
            ShowDeath();
            if (IsSpawned) DropCurrencyRpc(transform.position, UnityEngine.Random.Range(0, int.MaxValue));
            else DropCurrency(transform.position, UnityEngine.Random.Range(0, int.MaxValue));
            Died?.Invoke(this);
            Invoke(nameof(Remove), 0.05f);
        }

        /// <summary>죽은 모습: 멈추고 더 이상 맞지 않게 한다 (모든 PC).</summary>
        void ShowDeath()
        {
            if (deathShown) return;
            deathShown = true;
            body.linearVelocity = Vector2.zero;
            foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        }

        void Remove()
        {
            if (IsSpawned) NetworkObject.Despawn(true);
            else if (!NetActive) Destroy(gameObject);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void DropCurrencyRpc(Vector2 position, int seed) => DropCurrency(position, seed);

        /// <summary>
        /// 재화를 이 PC의 플레이어 몫으로 떨어뜨린다. 모든 PC가 각자 부르므로 사람마다 따로 생긴다 (질답지 9-5).
        /// 떨어지는 개수는 방장이 보낸 seed로 정해서 모든 사람이 같은 개수를 받는다.
        /// </summary>
        void DropCurrency(Vector2 position, int seed)
        {
            if (currencyPrefab == null) return;
            var rng = new System.Random(seed);
            int count = rng.Next(config.currencyMin, config.currencyMax + 1);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = (float)rng.NextDouble() * 0.4f;
                Vector2 scatter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                var pickup = Instantiate(currencyPrefab, position + scatter, Quaternion.identity);
                pickup.Amount = 1;
            }
        }

        // ---- 자식 클래스용 ----

        protected Vector2 ToTarget(out float distance)
        {
            Vector2 to = (Vector2)target.position - (Vector2)transform.position;
            distance = to.magnitude;
            return distance > 0.001f ? to / distance : Vector2.zero;
        }

        /// <summary>이 PC에서 조종하는 플레이어의 체력 (없으면 null). 적의 공격은 맞는 사람 PC에서 판정한다.</summary>
        protected static PlayerHealth LocalPlayerHealth()
        {
            var motor = PlayerMotor.Local;
            return motor != null ? motor.GetComponent<PlayerHealth>() : null;
        }

        protected virtual void OnDrawGizmosSelected()
        {
            if (config == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, config.attackRange);
        }
    }
}
