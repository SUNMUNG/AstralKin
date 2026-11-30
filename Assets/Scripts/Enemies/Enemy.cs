using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 적 공통 기능: 체력, 피격(점멸·넉백·경직), 죽음, 재화 드랍.
    /// 움직임과 공격은 MeleeEnemy, RangedEnemy 같은 자식 클래스가 Think()에서 정한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public abstract class Enemy : MonoBehaviour, IDamageable
    {
        /// <summary>살아 있는 적 전부. 방 클리어 판정이 쓴다.</summary>
        public static readonly List<Enemy> Alive = new List<Enemy>();

        [SerializeField] protected EnemyConfig config;
        [SerializeField] protected SpriteRenderer visual;
        [SerializeField] HitFlash hitFlash;
        [Tooltip("죽을 때 떨어뜨리는 재화")]
        [SerializeField] CurrencyPickup currencyPrefab;

        protected Rigidbody2D body;
        float knockUntil;
        Vector2 knockVelocity;
        float stunUntil;

        public EnemyConfig Config => config;
        public float Health { get; private set; }
        public float MaxHealth => config.maxHealth;
        public bool IsDead => Health <= 0f;

        public Team Team => Team.Enemy;
        public bool CanBeHit => !IsDead;
        public virtual Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.4f;

        /// <summary>맞았을 때.</summary>
        public event Action<Enemy> Damaged;
        /// <summary>죽었을 때 (한 번만).</summary>
        public event Action<Enemy> Died;

        /// <summary>
        /// 쫓아갈 플레이어. 쓰러진 플레이어는 노리지 않는다 (없으면 null).
        /// TEMP: 멀티(3단계)에서는 쓰러지지 않은 플레이어 중 가장 가까운 사람으로 바꾼다.
        /// </summary>
        protected Transform Target
        {
            get
            {
                var motor = PlayerMotor.Local;
                if (motor == null) return null;
                var hp = motor.GetComponent<PlayerHealth>();
                return hp != null && hp.IsDown ? null : motor.transform;
            }
        }
        protected IDamageable TargetHealth => Target != null ? Target.GetComponent<IDamageable>() : null;
        protected bool Stunned => Time.time < stunUntil || Time.time < knockUntil;

        protected virtual void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            if (hitFlash == null) hitFlash = GetComponent<HitFlash>();
            if (TryGetComponent<CircleCollider2D>(out var bodyCollider)) bodyCollider.radius = config.bodyRadius;
            Health = config.maxHealth;
        }

        protected virtual void OnEnable() => Alive.Add(this);
        protected virtual void OnDisable() => Alive.Remove(this);

        void FixedUpdate()
        {
            if (IsDead) { body.linearVelocity = Vector2.zero; return; }
            if (Time.time < knockUntil) { body.linearVelocity = knockVelocity; return; }
            if (Target == null)
            {
                // 노릴 플레이어가 없으면(쓰러짐 등) 멈추고 하던 공격을 거둔다.
                body.linearVelocity = Vector2.zero;
                OnInterrupted();
                return;
            }
            if (Time.time < stunUntil) { body.linearVelocity = Vector2.zero; return; }
            Think();
        }

        /// <summary>매 물리 프레임마다 움직임과 공격을 정한다. 경직·넉백·사망 중에는 불리지 않는다.</summary>
        protected abstract void Think();

        /// <summary>공격 도중 맞으면 불린다. 예고 동작 취소 같은 처리를 한다.</summary>
        protected virtual void OnInterrupted() { }

        public void TakeDamage(in DamageInfo info)
        {
            if (!CanBeHit) return;
            Health = Mathf.Max(0f, Health - info.Amount);
            hitFlash?.Flash(0.15f);
            stunUntil = Time.time + config.hitStun;
            Vector2 kb = info.Knockback * config.knockbackTaken;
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

        protected Vector2 ToTarget(out float distance)
        {
            Vector2 to = (Vector2)Target.position - (Vector2)transform.position;
            distance = to.magnitude;
            return distance > 0.001f ? to / distance : Vector2.zero;
        }

        void Die()
        {
            body.linearVelocity = Vector2.zero;
            foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
            DropCurrency();
            Died?.Invoke(this);
            Destroy(gameObject, 0.05f);
        }

        void DropCurrency()
        {
            if (currencyPrefab == null) return;
            int count = UnityEngine.Random.Range(config.currencyMin, config.currencyMax + 1);
            for (int i = 0; i < count; i++)
            {
                Vector2 scatter = UnityEngine.Random.insideUnitCircle * 0.4f;
                var pickup = Instantiate(currencyPrefab, (Vector2)transform.position + scatter, Quaternion.identity);
                pickup.Amount = 1;
            }
        }

        protected virtual void OnDrawGizmosSelected()
        {
            if (config == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, config.attackRange);
        }
    }
}
