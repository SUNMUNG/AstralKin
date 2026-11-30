using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 적이 나오면 교체. 플레이어 전투를 시험하려고 만든 가짜 적 2종.
    /// Melee: 다가와서 잠깐 멈췄다가(예고) 근처를 때린다. Ranged: 거리를 두고 탄을 쏜다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class StubEnemy : MonoBehaviour, IDamageable
    {
        public enum Kind { Melee, Ranged }

        public static readonly List<StubEnemy> Alive = new List<StubEnemy>();

        public Kind kind = Kind.Melee;
        public float maxHealth = 40f;
        public float moveSpeed = 2.2f;
        public float contactRange = 1.0f;
        public float windup = 0.45f;
        public float damage = 10f;
        public float attackCooldown = 1.2f;
        public float keepDistance = 5f;
        public float fireInterval = 1.6f;
        public float bulletSpeed = 6f;

        Rigidbody2D body;
        SpriteRenderer sr;
        HitFlash flash;
        float health;
        float stunUntil;
        Vector2 knockVelocity;
        float knockUntil;
        float windupUntil = -1f;
        float nextAttack;
        Color baseColor;

        public Team Team => Team.Enemy;
        public bool CanBeHit => health > 0f;
        public Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.4f;
        public float Health01 => health / maxHealth;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            sr = GetComponentInChildren<SpriteRenderer>();
            flash = GetComponent<HitFlash>();
            baseColor = sr.color;
            health = maxHealth;
            nextAttack = Time.time + Random.Range(0.5f, 1.5f);
        }

        void Start()
        {
            health = maxHealth;
            baseColor = sr.color;
        }

        void OnEnable() => Alive.Add(this);
        void OnDisable() => Alive.Remove(this);

        void FixedUpdate()
        {
            if (Time.time < knockUntil) { body.linearVelocity = knockVelocity; return; }
            var player = PlayerMotor.Local;
            if (player == null || Time.time < stunUntil) { body.linearVelocity = Vector2.zero; return; }
            Vector2 to = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = to.magnitude;
            Vector2 dir = dist > 0.001f ? to / dist : Vector2.zero;

            if (kind == Kind.Melee) MeleeTick(dist, dir);
            else RangedTick(dist, dir);
        }

        void MeleeTick(float dist, Vector2 dir)
        {
            if (windupUntil > 0f)
            {
                body.linearVelocity = Vector2.zero;
                sr.color = Color.Lerp(baseColor, Color.white, 0.6f);
                if (Time.time >= windupUntil)
                {
                    windupUntil = -1f;
                    sr.color = baseColor;
                    nextAttack = Time.time + attackCooldown;
                    var hp = PlayerMotor.Local.GetComponent<IDamageable>();
                    if (hp != null && hp.CanBeHit && Vector2.Distance(hp.HitPoint, HitPoint) <= contactRange + 0.3f)
                        hp.TakeDamage(new DamageInfo { Amount = damage, Knockback = dir * 0.6f, SourceTeam = Team.Enemy, Source = gameObject });
                }
                return;
            }
            if (dist <= contactRange && Time.time >= nextAttack)
            {
                windupUntil = Time.time + windup;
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
                StubBullet.Spawn(HitPoint, dir, bulletSpeed, damage * 0.8f);
            }
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!CanBeHit) return;
            health -= info.Amount;
            flash?.Flash(0.15f);
            windupUntil = -1f;
            sr.color = baseColor;
            stunUntil = Time.time + 0.2f;
            if (info.Knockback.sqrMagnitude > 0.0001f)
            {
                knockVelocity = info.Knockback / 0.12f;
                knockUntil = Time.time + 0.12f;
            }
            if (health <= 0f) Destroy(gameObject, 0.05f);
        }
    }
}
