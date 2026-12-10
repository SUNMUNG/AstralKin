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
        [Tooltip("죽은 뒤 사라질 때까지 (초). 죽는 모션이 있으면 그 길이만큼.")]
        [SerializeField] float removeDelay = 0.05f;
        [Tooltip("화면에 보여 줄 이름 (보스 체력 막대 등). TEMP: 이름은 아트 에셋 목록의 임시 컨셉")]
        [SerializeField] string displayName = "";

        // 방장이 쓰고 모두가 읽는 값. -1은 "아직 받은 적 없음".
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(-1f);
        readonly NetworkVariable<float> netMaxHealth = new NetworkVariable<float>(-1f);
        // 몸에 닿으면 아픈 상태 (돌진 중 등). 방장이 켜고 끄고, 맞았는지는 맞는 사람 PC에서 판정한다.
        readonly NetworkVariable<bool> netHarmful = new NetworkVariable<bool>(false);

        protected Rigidbody2D body;
        float health;
        float maxHealth;
        float knockUntil;

        /// <summary>
        /// TEMP(시험, 미정이라 임시값): 적이 받는 넉백 전체에 곱하는 값. 기본 1(지금 수치 그대로)이고, 시험 씬(RunTest_TEMP)과
        /// 실제 플레이 흐름 시험(PlayKit_TEMP)만 K 키로 1 → 0.35(아주 살짝) → 0(없음)을 돌려 가며 느낌을 본다. 방장 PC의 값이 쓰인다.
        /// </summary>
        public static float KnockbackScale_TEMP = 1f;
        Vector2 knockVelocity;
        float stunUntil;
        float holdUntil;
        float localFlashAt = -1f;
        bool deathShown;
        Transform target;
        bool harmful;
        float nextContactHit;
        float nextAscPattern;
        bool finalPhaseUsed;
        int bossAddsDone;
        readonly List<EnemyHazard> collapseZones = new List<EnemyHazard>();

        public EnemyConfig Config => config;
        /// <summary>몸 그림 (모든 PC, 보여 주기 전용 효과가 읽는다).</summary>
        public SpriteRenderer Visual => visual;
        public float Health => health;
        /// <summary>인원 배율이 들어간 최대 체력.</summary>
        public float MaxHealth => maxHealth;
        public bool IsDead => health <= 0f;
        public string DisplayName => displayName;
        /// <summary>보스면 HUD에 큰 체력 막대가 뜬다.</summary>
        public virtual bool IsBoss => false;
        /// <summary>엘리트인지 (설정의 elite). 승천 규칙 2(별똥)가 쓴다.</summary>
        public bool IsElite => config != null && config.elite;
        /// <summary>지금 피해를 받지 않는 상태인지 (보스 보호막 등). 맞아도 체력이 줄지 않는다.</summary>
        public virtual bool IsInvulnerable => false;
        /// <summary>마지막으로 맞은 시각 (모든 PC, 피격 모션용).</summary>
        public float LastHurtTime { get; private set; } = -10f;
        /// <summary>몸에 닿으면 아픈 상태인지 (모든 PC).</summary>
        public bool Harmful => IsSpawned && !IsServer ? netHarmful.Value : harmful;

        public Team Team => Team.Enemy;
        public bool CanBeHit => !IsDead;
        public virtual Vector2 HitPoint => (Vector2)transform.position + Vector2.up * 0.4f;

        /// <summary>
        /// 이 PC의 플레이어 편 공격이 적을 때릴 때 피해를 바꾼다 (NK 12/4: 별빛 나무의 보스 사냥꾼·끝장 내기 등).
        /// 공격 판정은 때린 사람 PC에서 하므로, 여기서 바꾸면 그 사람의 영구 성장만 들어간다. 없으면 그대로.
        /// </summary>
        public static Func<Enemy, float, float> PlayerDamageModifier;

        /// <summary>맞았을 때 (방장·혼자일 때는 피해를 계산한 순간, 참가자 PC에서는 체력을 받은 순간).</summary>
        public event Action<Enemy> Damaged;
        /// <summary>죽었을 때 (한 번만). 방 클리어 판정용이라 방장·혼자일 때만 불린다.</summary>
        public event Action<Enemy> Died;
        /// <summary>어느 적이든 맞았을 때 (Damaged와 같은 때, 모든 PC). 맞는 이펙트(EnemyHitFx)용.</summary>
        public static event Action<Enemy> AnyDamaged;
        /// <summary>어느 적이든 죽은 모습이 된 순간 (한 번만, 모든 PC). 죽는 이펙트(EnemyHitFx)용.</summary>
        public static event Action<Enemy> AnyDeathShown;

        /// <summary>
        /// seconds 동안 가만히 있고 몸에 닿아도 아프지 않다 (등장 연출용, GameFeel 8번). 맞는 것은 그대로 맞는다.
        /// 움직임을 멈추는 것은 방장·혼자일 때만 뜻이 있고, 몸 닿는 피해는 각 PC가 자기 화면에서 쉰다.
        /// </summary>
        public void HoldFor(float seconds)
        {
            if (seconds <= 0f || IsDead) return;
            holdUntil = Mathf.Max(holdUntil, Time.time + seconds);
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
        }

        /// <summary>등장 연출을 중간에 끝낸다 (연출 중에 맞았을 때). 맞은 경직은 그대로 남는다.</summary>
        public void EndHold() => holdUntil = 0f;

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
            if (hitFlash != null) hitFlash.WhiteOnHit = true; // 적은 흰 실루엣으로 번쩍 (ScreenJuice 1번)
            if (TryGetComponent<CircleCollider2D>(out bodyCollider)) bodyCollider.radius = config.bodyRadius;
            maxHealth = config.maxHealth;
            health = maxHealth;
            nextAscPattern = Time.time + 2f;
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
            AscensionTick();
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
                    if (p == null || p.IsDown || p.HiddenFromEnemies) continue; // 은신(NK 시너지 달)은 노리지 않는다
                    float d = ((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude;
                    if (d < best) { best = d; target = p.transform; }
                }
                return;
            }
            // 네트워크 없이 씬에 놓인 플레이어 (혼자 테스트)
            var motor = PlayerMotor.Local;
            if (motor == null || motor.HiddenFromEnemies) return;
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
            float amount = info.Amount;
            bool crit = info.SourceTeam == Team.Player && DamageNumbers.IsCrit(info.Amount);
            if (info.SourceTeam == Team.Player && PlayerDamageModifier != null) amount = Mathf.Max(0f, PlayerDamageModifier(this, amount));
            if (!RunsLogic)
            {
                if (!IsSpawned) return;
                // 때린 사람 화면에서는 바로 반짝이고, 실제 피해는 방장이 계산한다.
                hitFlash?.Flash(0.15f);
                localFlashAt = Time.time;
                LastHurtTime = Time.time;
                DamageServerRpc(amount, info.Knockback, SourcePosition(info), crit);
                return;
            }
            ulong attacker = info.SourceTeam == Team.Player ? LocalAttackerId : NoAttacker;
            ApplyDamage(amount, info.Knockback, SourcePosition(info), crit, attacker);
        }

        /// <summary>피해 숫자의 '누가 때렸나': 플레이어가 아닌 것이 때리면 이 값 (아무의 것도 아님).</summary>
        const ulong NoAttacker = ulong.MaxValue;

        /// <summary>이 PC 플레이어의 번호 (네트워크 없이 혼자면 0).</summary>
        ulong LocalAttackerId => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.LocalClientId : 0UL;

        /// <summary>때린 쪽 위치. 때린 오브젝트가 없으면 넉백 반대쪽으로 친다.</summary>
        Vector2 SourcePosition(in DamageInfo info)
        {
            if (info.Source != null) return info.Source.transform.position;
            Vector2 kb = info.Knockback;
            return kb.sqrMagnitude > 0.0001f ? (Vector2)transform.position - kb.normalized : (Vector2)transform.position;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void DamageServerRpc(float amount, Vector2 knockback, Vector2 from, bool crit, RpcParams rpcParams = default)
        {
            if (!CanBeHit || amount <= 0f) return;
            ApplyDamage(amount, knockback, from, crit, rpcParams.Receive.SenderClientId);
        }

        /// <summary>모든 PC: 방장이 계산한 실제 피해를 숫자로 띄운다. 내가 때린 것이면 진하게, 동료 것이면 옅게.</summary>
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void DamageNumberRpc(float amount, bool crit, ulong attacker)
        {
            bool mine = NetworkManager != null && attacker == NetworkManager.LocalClientId;
            DamageNumbers.Show(DamageNumbers.HeadOf(this), amount, crit ? DamageNumbers.Kind.Crit : DamageNumbers.Kind.Normal, mine);
        }

        /// <summary>방장·혼자일 때: 받는 피해를 바꾼다 (등껍질로 앞을 막기, 보호막 등). 기본은 그대로.</summary>
        protected virtual float ModifyIncomingDamage(float amount, Vector2 from) => IsInvulnerable ? 0f : amount;

        /// <summary>방장·혼자일 때: 스스로 죽는다 (자폭 등). 재화는 그대로 떨어진다.</summary>
        protected void Kill()
        {
            if (IsDead) return;
            health = 0f;
            if (IsSpawned) netHealth.Value = 0f;
            Die();
        }

        /// <summary>방장·혼자일 때: 바로 죽인다 (시험용 치트 "방 깨기"). 재화는 그대로 떨어진다.</summary>
        public void ForceKill()
        {
            if (RunsLogic) Kill();
        }

        /// <summary>방장·혼자일 때: ModifyIncomingDamage 뒤에 한 번 더 피해를 줄인다 (보스 페이즈 선을 한 번에 넘지 않게 등).</summary>
        protected virtual float LimitIncomingDamage(float amount) => amount;

        /// <summary>방장·혼자일 때: 플레이어에게 맞은 뒤 (attacker = 때린 사람 번호, 혼자면 0). 보스가 누구를 노릴지 정하는 데 쓴다.</summary>
        protected virtual void OnHurtBy(ulong attacker, float amount) { }

        void ApplyDamage(float amount, Vector2 knockback, Vector2 from, bool crit = false, ulong attacker = NoAttacker)
        {
            amount = LimitIncomingDamage(ModifyIncomingDamage(amount, from));
            if (attacker != NoAttacker && amount > 0f) OnHurtBy(attacker, amount);
            if (amount > 0f)
            {
                // 피해 숫자: 네트워크 판이면 모두에게 알리고, 혼자면 바로 띄운다.
                if (IsSpawned) DamageNumberRpc(amount, crit, attacker);
                else DamageNumbers.Show(DamageNumbers.HeadOf(this), amount, crit ? DamageNumbers.Kind.Crit : DamageNumbers.Kind.Normal, attacker != NoAttacker);
            }
            LastHurtTime = Time.time;
            health = Mathf.Max(0f, health - amount);
            if (IsSpawned) netHealth.Value = health;
            hitFlash?.Flash(0.15f);
            stunUntil = Time.time + config.hitStun;
            Vector2 kb = knockback * config.knockbackTaken * KnockbackScale_TEMP;
            if (kb.sqrMagnitude > 0.0001f)
            {
                const float knockTime = 0.12f;
                knockVelocity = kb / knockTime;
                knockUntil = Time.time + knockTime;
            }
            OnInterrupted();
            if (IsDead && TryFinalPhase()) { RaiseDamaged(); return; }
            RaiseDamaged();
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
            if (current < previous && Time.time - localFlashAt > 0.2f)
            {
                hitFlash?.Flash(0.15f);
                LastHurtTime = Time.time;
            }
            RaiseDamaged();
            if (IsDead) ShowDeath();
        }

        void RaiseDamaged()
        {
            Damaged?.Invoke(this);
            AnyDamaged?.Invoke(this);
        }

        // ---- 죽음 ----

        void Die()
        {
            ShowDeath();
            DeathBurst();
            if (IsSpawned) DropCurrencyRpc(transform.position, UnityEngine.Random.Range(0, int.MaxValue));
            else DropCurrency(transform.position, UnityEngine.Random.Range(0, int.MaxValue));
            SetHarmful(false);
            Died?.Invoke(this);
            Invoke(nameof(Remove), Mathf.Max(0.05f, removeDelay));
        }

        /// <summary>죽은 모습: 멈추고 더 이상 맞지 않게 한다 (모든 PC).</summary>
        void ShowDeath()
        {
            if (deathShown) return;
            deathShown = true;
            AnyDeathShown?.Invoke(this);
            ClearCollapse();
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
            // 승천 규칙 5: 재화 -20%. 한 개씩 80% 확률로 남긴다 (방장이 보낸 seed라 모든 PC에서 같은 개수).
            if (count > 0 && AstralKin.Meta.Ascension.Now(5))
            {
                int kept = 0;
                for (int i = 0; i < count; i++) if (rng.NextDouble() < AstralKin.Meta.Ascension.CurrencyDropRule5) kept++;
                count = kept;
            }
            for (int i = 0; i < count; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = (float)rng.NextDouble() * 0.4f;
                Vector2 scatter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                var pickup = Instantiate(currencyPrefab, position + scatter, Quaternion.identity);
                pickup.Amount = 1;
                // 몹 재화는 플레이어가 어디에 있든 저절로 날아와 먹힌다 (NK 12/9). 상자 재화는 그대로 가까이 가서 줍는다.
                pickup.AutoCollect = true;
            }
        }

        // ---- 승천 패턴 (12/7 시안, 수치는 MetaRules의 Ascension 상수, TEMP) ----
        // 규칙 2: 엘리트가 4초마다 살아 있는 플레이어 발밑에 별똥(예고 원 → 떨어짐).
        // 규칙 10: 보스가 체력 66%, 33%에서 그 맵의 몹 3마리를 부른다.
        // 규칙 17: 일반 몹이 죽은 자리가 잠시 뒤 작게 터진다.
        // 규칙 20: 블랙홀 보스는 쓰러지면 한 번 체력 30%로 일어나고, 방 가장자리부터 바닥이 무너진다.
        // 패턴과 위치는 방장이 정해 모두에게 보내고, 맞았는지는 맞는 사람 PC에서 정한다 (EnemyHazard). 밀어내기(넉백)는 없다.

        /// <summary>방장·혼자일 때 매 물리 프레임: 승천 패턴의 차례를 본다.</summary>
        void AscensionTick()
        {
            if (AstralKin.Meta.Ascension.Current <= 0 || Time.time < nextAscPattern || IsDead) return;
            if (IsElite && AstralKin.Meta.Ascension.Now(2))
            {
                nextAscPattern = Time.time + AstralKin.Meta.Ascension.EliteMeteorInterval;
                var points = new List<Vector2>();
                foreach (var p in PlayerNetwork.All)
                    if (p != null && !p.IsDown) points.Add(p.transform.position);
                if (points.Count == 0 && target != null) points.Add(target.position);
                if (points.Count > 0)
                    SendHazards(points.ToArray(), AstralKin.Meta.Ascension.EliteMeteorRadius, AstralKin.Meta.Ascension.EliteMeteorWarn, config.attackDamage);
            }
            else if (IsBoss && AstralKin.Meta.Ascension.Now(10) && bossAddsDone < AstralKin.Meta.Ascension.BossAddsAt.Length
                     && health <= maxHealth * AstralKin.Meta.Ascension.BossAddsAt[bossAddsDone])
            {
                bossAddsDone++;
                nextAscPattern = Time.time + 1f;
                var room = RoomAround(transform.position);
                var run = AstralKin.Map.RunDirector.Instance;
                if (room != null && run != null) room.SpawnAdds(run.PickMobPrefab(), AstralKin.Meta.Ascension.BossAddsCount);
            }
            else nextAscPattern = Time.time + 0.5f;
        }

        /// <summary>방장·혼자일 때 죽는 순간: 규칙 17이면 그 자리에 작은 폭발을 예고한다 (보스와 움직이지 않는 것은 빼고).</summary>
        void DeathBurst()
        {
            if (!RunsLogic || IsBoss || config.moveSpeed <= 0f || !AstralKin.Meta.Ascension.Now(17)) return;
            float dmg = Mathf.Max(AstralKin.Meta.Ascension.DeathBurstMin, config.attackDamage * AstralKin.Meta.Ascension.DeathBurstScale);
            SendHazards(new[] { (Vector2)transform.position }, AstralKin.Meta.Ascension.DeathBurstRadius, AstralKin.Meta.Ascension.DeathBurstWarn, dmg);
        }

        void SendHazards(Vector2[] points, float radius, float warn, float damage)
        {
            if (IsSpawned) AscHazardRpc(points, radius, warn, damage);
            else ShowHazards(points, radius, warn, damage);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void AscHazardRpc(Vector2[] points, float radius, float warn, float damage) => ShowHazards(points, radius, warn, damage);

        void ShowHazards(Vector2[] points, float radius, float warn, float damage)
        {
            foreach (var p in points)
                EnemyHazard.Spawn(EnemyHazard.Shape.Circle, p, new Vector2(radius, 0f), 0f, warn, 0.2f, damage, 0f, 0f, gameObject);
        }

        /// <summary>그 점이 들어 있는 층 방 (없으면 null).</summary>
        static AstralKin.Rooms.Room RoomAround(Vector2 at)
        {
            foreach (var r in AstralKin.Rooms.Room.FloorRooms)
                if (r != null && r.WorldRect.Contains(at)) return r;
            return null;
        }

        /// <summary>그 점이 들어 있는 층 방의 바닥 (없으면 그 점 둘레 16×9).</summary>
        static Rect RoomRectAround(Vector2 at)
        {
            foreach (var r in AstralKin.Rooms.Room.FloorRooms)
                if (r != null && r.WorldRect.Contains(at)) return r.WorldRect;
            return new Rect(at.x - 8f, at.y - 4.5f, 16f, 9f);
        }

        /// <summary>
        /// 방장·혼자일 때 체력이 0이 된 순간: 규칙 20이고 블랙홀 보스면 한 번 체력 30%로 일어나 3번째 페이즈를 시작한다.
        /// TEMP: 블랙홀 보스가 아직 없어서(1맵 보스 재사용) 보스 공통으로 붙였다. 최종 보스가 생기면 그쪽 패턴으로 옮긴다.
        /// </summary>
        bool TryFinalPhase()
        {
            if (finalPhaseUsed || !IsBoss || !AstralKin.Meta.Ascension.Now(20)) return false;
            var run = AstralKin.Map.RunDirector.Instance;
            if (run == null || !run.IsBlackHole) return false;
            finalPhaseUsed = true;
            health = maxHealth * AstralKin.Meta.Ascension.FinalReviveRatio;
            if (IsSpawned) netHealth.Value = health;
            StartCoroutine(Collapse(RoomRectAround(transform.position)));
            return true;
        }

        /// <summary>규칙 20: 방 가장자리부터 안쪽으로 바닥이 무너진다 (그 띠 위에 서 있으면 계속 아프다). 보스가 죽으면 멈춘다.</summary>
        System.Collections.IEnumerator Collapse(Rect room)
        {
            float step = AstralKin.Meta.Ascension.CollapseStep;
            for (int i = 0; i < AstralKin.Meta.Ascension.CollapseSteps && !IsDead; i++)
            {
                float inset = step * i;
                Rect r = new Rect(room.xMin + inset, room.yMin + inset, room.width - inset * 2f, room.height - inset * 2f);
                if (r.width < step * 3f || r.height < step * 3f) yield break;
                if (IsSpawned) CollapseRpc(r.position, r.size, step);
                else ShowCollapse(r, step);
                yield return new WaitForSeconds(AstralKin.Meta.Ascension.CollapseInterval);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void CollapseRpc(Vector2 min, Vector2 size, float band) => ShowCollapse(new Rect(min, size), band);

        /// <summary>사각형 r의 안쪽 가장자리를 band 두께로 무너뜨린다 (예고 1초 뒤, 보스가 살아 있는 동안 남는다: 최대 60초).</summary>
        void ShowCollapse(Rect r, float band)
        {
            float dps = AstralKin.Meta.Ascension.CollapseDps;
            const float tick = 0.5f, life = 60f;
            var c = r.center;
            if (IsDead) return;
            collapseZones.Add(EnemyHazard.Spawn(EnemyHazard.Shape.Box, new Vector2(c.x, r.yMax - band / 2f), new Vector2(r.width, band), 0f, 1f, life, dps * tick, 0f, tick, gameObject));
            collapseZones.Add(EnemyHazard.Spawn(EnemyHazard.Shape.Box, new Vector2(c.x, r.yMin + band / 2f), new Vector2(r.width, band), 0f, 1f, life, dps * tick, 0f, tick, gameObject));
            collapseZones.Add(EnemyHazard.Spawn(EnemyHazard.Shape.Box, new Vector2(r.xMin + band / 2f, c.y), new Vector2(band, r.height - band * 2f), 0f, 1f, life, dps * tick, 0f, tick, gameObject));
            collapseZones.Add(EnemyHazard.Spawn(EnemyHazard.Shape.Box, new Vector2(r.xMax - band / 2f, c.y), new Vector2(band, r.height - band * 2f), 0f, 1f, life, dps * tick, 0f, tick, gameObject));
        }

        /// <summary>보스가 죽으면 무너진 바닥을 걷는다 (모든 PC).</summary>
        void ClearCollapse()
        {
            foreach (var z in collapseZones)
                if (z != null) Destroy(z.gameObject);
            collapseZones.Clear();
        }

        // ---- 몸에 닿으면 아픈 상태 (모든 PC에서 판정) ----

        /// <summary>방장·혼자일 때: 몸에 닿으면 아픈 상태를 켜고 끈다 (돌진 중 등).</summary>
        protected void SetHarmful(bool on)
        {
            harmful = on;
            if (IsSpawned && IsServer && netHarmful.Value != on) netHarmful.Value = on;
        }

        protected virtual void Update()
        {
            if (IsDead || config == null || config.contactDamage <= 0f) return;
            if (Time.time < holdUntil) return; // 등장 연출 중에는 닿아도 아프지 않다
            if (!Harmful && !config.alwaysHarmful) return;
            if (Time.time < nextContactHit) return;
            var hp = LocalPlayerHealth();
            if (hp == null || !hp.CanBeHit) return;
            Vector2 to = hp.HitPoint - (Vector2)transform.position;
            if (to.magnitude > config.bodyRadius + config.contactRange) return;
            nextContactHit = Time.time + 0.6f;
            hp.TakeDamage(new DamageInfo
            {
                Amount = config.contactDamage,
                Knockback = (to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.down) * config.contactKnockback,
                SourceTeam = Team.Enemy,
                Source = gameObject
            });
        }

        // ---- 자식 클래스용 ----

        /// <summary>몸 색을 바꾼다 (예고·보호막 표시). 피격 점멸이 끝나면 이 색으로 돌아간다.</summary>
        protected void SetTint(Color color)
        {
            if (hitFlash != null) hitFlash.SetBaseColor(color);
            else if (visual != null) visual.color = color;
        }

        /// <summary>쓰러지지 않은 플레이어 중 가장 가까운 사람 (모든 PC에서 같은 답이 나오도록 위치만 본다).</summary>
        protected Transform NearestPlayer()
        {
            Transform best = null;
            float bestD = float.MaxValue;
            if (PlayerNetwork.All.Count > 0)
            {
                foreach (var p in PlayerNetwork.All)
                {
                    if (p == null || p.IsDown) continue;
                    float d = ((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = p.transform; }
                }
                return best;
            }
            return PlayerMotor.Local != null ? PlayerMotor.Local.transform : null;
        }

        /// <summary>가장 가까운 (쓰러지지 않은) 플레이어 쪽 방향 (모든 PC, 모션 방향용). 없으면 아래쪽.</summary>
        public Vector2 DirectionToNearestPlayer()
        {
            var p = NearestPlayer();
            if (p == null) return Vector2.down;
            Vector2 to = (Vector2)p.position - (Vector2)transform.position;
            return to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.down;
        }

        protected Vector2 ToTarget(out float distance)
        {
            Vector2 to = (Vector2)target.position - (Vector2)transform.position;
            distance = to.magnitude;
            return distance > 0.001f ? to / distance : Vector2.zero;
        }

        // ---- 길찾기 (NK 12/9: 벽이 사이에 있으면 몹이 오지 못했다. 몹 전용, 보스는 쓰지 않는다) ----

        // 12/9 2차 (NK "아직도 벽에 비빈다"): 몸 충돌체는 발밑(transform)이 아니라 위로 0.25~0.55 올라가 있다 (프리팹의 CircleCollider2D offset).
        // 1차는 발밑 기준으로 길을 찾아서, 실제 몸은 장애물 아래쪽 모서리를 긁고 비볐다. 이제 몸 충돌체 가운데·실제 반지름으로 길을 찾는다.

        EnemyNav.Agent nav;
        CircleCollider2D bodyCollider;
        Transform targetBodyOf;
        Collider2D targetBody;

        /// <summary>몸 충돌체 가운데 (월드). 충돌체가 없으면 발밑.</summary>
        protected Vector2 BodyCenter => bodyCollider != null ? (Vector2)transform.TransformPoint(bodyCollider.offset) : (Vector2)transform.position;

        /// <summary>길찾기에 쓰는 몸 반지름: 충돌체 실제 반지름(크기 배율 포함)에 벽과 살짝 띄울 여유를 더한다.</summary>
        float NavRadius
        {
            get
            {
                float r = config.bodyRadius;
                if (bodyCollider != null)
                {
                    Vector3 s = transform.lossyScale;
                    r = bodyCollider.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
                }
                return EnemyNav.AgentRadius(r + EnemyNav.Skin);
            }
        }

        /// <summary>노리는 플레이어의 몸 충돌체 가운데 (없으면 발밑).</summary>
        protected Vector2 TargetCenter
        {
            get
            {
                if (target == null) return BodyCenter;
                if (targetBodyOf != target)
                {
                    targetBodyOf = target;
                    targetBody = null;
                    foreach (var c in target.GetComponents<Collider2D>())
                        if (!c.isTrigger) { targetBody = c; break; }
                }
                return targetBody != null && targetBody.enabled ? (Vector2)targetBody.bounds.center : (Vector2)target.position;
            }
        }

        /// <summary>
        /// 방장·혼자일 때: 노리는 플레이어 쪽으로 걸어갈 방향 (길이 1). 곧게 갈 수 있으면 곧장, 벽·장애물이 막으면 돌아가는 길로.
        /// </summary>
        protected Vector2 ChaseDirection() => target != null ? NavDirection(TargetCenter) : Vector2.zero;

        /// <summary>
        /// 방장·혼자일 때: 발밑 기준 goal 쪽으로 걸어갈 방향 (길이 1). 벽·장애물이 막으면 돌아가는 길로.
        /// goal은 발밑 좌표로 받아서 몸 가운데 기준으로 옮겨 찾는다.
        /// </summary>
        protected Vector2 PathDirectionTo(Vector2 goal) => NavDirection(goal + (BodyCenter - (Vector2)transform.position));

        Vector2 NavDirection(Vector2 bodyGoal)
        {
            nav ??= new EnemyNav.Agent();
            return nav.DirectionTo(BodyCenter, bodyGoal, NavRadius);
        }

        /// <summary>
        /// 방장·혼자일 때: 가고 싶은 방향 desired로 조금 가 봤을 때 벽에 부딪히면, 가까운 각도 중 벽에 안 부딪히는 쪽으로 바꾼다.
        /// 다 막혔으면 0. 뒤로 물러나기(원거리 몹)처럼 길찾기를 쓰지 않는 움직임이 벽에 비비지 않게 한다.
        /// </summary>
        protected Vector2 SteerClear(Vector2 desired, float probe = 0.6f)
        {
            if (desired.sqrMagnitude < 0.0001f) return Vector2.zero;
            Vector2 from = BodyCenter;
            var grid = EnemyNav.GridAt(from);
            if (grid == null) return desired.normalized;
            Vector2 d = desired.normalized;
            float r = NavRadius;
            if (EnemyNav.LineClear(grid, from, from + d * probe, r)) return d;
            foreach (float a in SteerAngles)
            {
                Vector2 t = Rotate(d, a);
                if (EnemyNav.LineClear(grid, from, from + t * probe, r)) return t;
            }
            return Vector2.zero;
        }

        static readonly float[] SteerAngles = { 30f, -30f, 60f, -60f, 90f, -90f };

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>
        /// 노리는 플레이어까지 벽·장애물 없이 곧게 보이는지 (두께 thickness의 선, 몸 가운데끼리). 벽 너머로 공격을 시작하지 않는 데 쓴다.
        /// 방 밖이라 칸 지도가 없으면 보인다고 본다 (예전 그대로).
        /// </summary>
        protected bool TargetInSight(float thickness = 0.1f)
        {
            if (target == null) return false;
            Vector2 from = BodyCenter;
            var grid = EnemyNav.GridAt(from);
            return grid == null || EnemyNav.LineClear(grid, from, TargetCenter, thickness);
        }

        /// <summary>몸 가운데가 from에 있다면 노리는 플레이어가 곧게 보일지 (두께 thickness의 선).</summary>
        protected bool TargetInSightFrom(Vector2 from, float thickness = 0.1f)
        {
            if (target == null) return false;
            var grid = EnemyNav.GridAt(from);
            return grid == null || EnemyNav.LineClear(grid, from, TargetCenter, thickness);
        }

        /// <summary>디버그: 지금 따라가는 길 (Scene 창에서 몹을 고르면 보인다).</summary>
        void DrawNavGizmos()
        {
            if (nav == null) return;
            Gizmos.color = new Color(0.3f, 1f, 0.9f, 0.9f);
            Vector2 prev = BodyCenter;
            foreach (var p in nav.Path)
            {
                Gizmos.DrawLine(prev, p);
                Gizmos.DrawWireSphere(p, 0.08f);
                prev = p;
            }
            Gizmos.DrawWireSphere(BodyCenter, NavRadius);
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
            DrawNavGizmos();
        }
    }
}
