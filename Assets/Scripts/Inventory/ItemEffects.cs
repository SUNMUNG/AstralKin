using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도에 넣은 아이템의 특수 효과(ItemSpecial)와 시간이 있는 소모품 효과를 실제로 낸다 (12/1 아이템 50종).
    /// - 인벤토리가 궤도가 바뀔 때마다 Rebuild로 효과 목록을 넣는다. 같은 효과가 여러 개면 크기(specialValue)는 더하고,
    ///   시간·반지름(specialValue2)과 개수(specialCount)는 큰 쪽을 쓴다 (TEMP).
    /// - 전투(PlayerCombat.Hooks), 체력(PlayerHealth.BlockHit·Hurt·Downed), 이동(PlayerMotor.Dashed), 방(Room.FightStarted·Cleared)에 끼어든다.
    /// - 아이템 발동 피해는 마법공격력, 별·별빛 베기는 물리공격력에 비례한다 (NK 12/1).
    /// 이 PC가 조종하는 플레이어에서만 돈다. 다른 PC에는 PlayerCombat.Broadcast로 이펙트만 보낸다.
    /// TEMP: 모든 수치는 미정이라 임시값이다 (아이템 에셋에서 고친다). 그림은 코드로 그린 도형이다 (최종 이펙트 그림은 SH).
    /// </summary>
    public class ItemEffects : MonoBehaviour, PlayerCombat.ICombatHooks
    {
        /// <summary>이 PC가 조종하는 플레이어의 효과.</summary>
        public static ItemEffects Local => PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<ItemEffects>() : null;

        /// <summary>
        /// 방 싸움 시작·클리어를 알려 주는 곳. SH의 방(Room)은 알아서 듣고, 다른 시험용 방은 이것을 부른다.
        /// </summary>
        public static void NotifyFightStarted() { var e = Local; if (e != null) e.OnFightStarted(); }
        public static void NotifyRoomCleared() { var e = Local; if (e != null) e.OnRoomCleared(); }

        // TEMP: 기획에 값이 없는 거리·크기 (미정이라 임시값)
        const float KillCreditSeconds = 2f;     // 맞힌 뒤 이 시간 안에 죽으면 내가 처치한 것으로 친다
        const float NearbyEnemyRange = 6f;      // 작은 유성·반사가 찾는 거리
        const float SmallMeteorRadius = 1f;
        const float GiantMeteorRadius = 2.6f;
        const float NovaRadius = 3.5f;
        const float OrbRadius = 1.3f;           // 성운 구슬이 도는 반지름
        const float OrbSize = 0.35f;
        const float OrbDegreesPerSecond = 220f;
        const float OrbHitCooldown = 0.5f;
        const float AuraTick = 0.5f;
        const float FirePatchRadius = 0.6f;
        const float BlackHoleRadius = 2.6f;
        const float BlackHolePullSpeed = 4f;
        const float StarSlashRadius = 1.8f;
        const float RepelSpeed = 14f;
        const float StealthAlpha = 0.35f;

        PlayerMotor motor;
        PlayerCombat combat;
        PlayerHealth health;
        PlayerInventory inventory;
        SynergyEffects synergy;
        SpriteRenderer bodySprite;

        // 효과별 크기: [효과 번호]
        readonly float[] v1 = new float[64];
        readonly float[] v2 = new float[64];
        readonly int[] count = new int[64];
        readonly bool[] has = new bool[64];

        // 상태
        int basicSwings;
        bool dashEmpowerReady;
        float critHasteUntil;
        float stealthUntil;
        float stealthSpeed;
        bool stealthCritReady;
        float openingHasteUntil;
        bool roomShieldReady;
        bool novaUsed;
        bool reviveUsed;
        int kills;
        float killLifesteal;
        float blackHoleTimer;
        float guardUntil;
        float guardPercent;
        float regenTimer;
        float auraTimer;
        float orbAngle;
        Transform orb;
        AreaVfx auraVfx;
        Room hookedRoom;
        readonly Dictionary<IDamageable, float> recentHits = new Dictionary<IDamageable, float>();
        readonly List<IDamageable> scratchTargets = new List<IDamageable>();
        readonly List<IDamageable> scratchKeys = new List<IDamageable>();
        readonly Dictionary<IDamageable, float> orbHitAt = new Dictionary<IDamageable, float>();

        bool Active => motor != null && !motor.IsRemote && PlayerMotor.Local == motor;

        public bool Has(ItemSpecial s) => has[(int)s];
        public float V(ItemSpecial s) => v1[(int)s];
        public float V2(ItemSpecial s) => v2[(int)s];
        public int Count(ItemSpecial s) => Mathf.Max(1, count[(int)s]);

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            combat = GetComponent<PlayerCombat>();
            health = GetComponent<PlayerHealth>();
            inventory = GetComponent<PlayerInventory>();
            synergy = GetComponent<SynergyEffects>();
            if (motor != null && motor.Animator != null) bodySprite = motor.Animator.GetComponent<SpriteRenderer>();
            if (combat != null) combat.Hooks = this;
            if (health != null)
            {
                health.BlockHit = TryBlockHit;
                health.Hurt += OnHurt;
                health.Downed += OnDowned;
            }
            if (motor != null) motor.Dashed += OnDashed;
            ItemDrops.GradeUpChance = () => Local != null ? Local.GradeUpPercent : 0f;
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Hurt -= OnHurt;
                health.Downed -= OnDowned;
            }
            if (motor != null) motor.Dashed -= OnDashed;
            HookRoom(null);
            if (orb != null) Destroy(orb.gameObject);
            if (auraVfx != null) Destroy(auraVfx.gameObject);
        }

        // ---- 효과 목록 ----

        /// <summary>궤도의 아이템이 바뀌었을 때 인벤토리가 부른다.</summary>
        public void Rebuild(IEnumerable<ItemData> items)
        {
            bool hadShield = Has(ItemSpecial.RoomShield);
            System.Array.Clear(v1, 0, v1.Length);
            System.Array.Clear(v2, 0, v2.Length);
            System.Array.Clear(count, 0, count.Length);
            System.Array.Clear(has, 0, has.Length);
            foreach (var item in items)
            {
                int s = (int)item.special;
                if (s <= 0 || s >= has.Length) continue;
                has[s] = true;
                v1[s] += item.specialValue;
                v2[s] = Mathf.Max(v2[s], item.specialValue2);
                count[s] = Mathf.Max(count[s], item.specialCount);
            }
            if (!hadShield && Has(ItemSpecial.RoomShield)) roomShieldReady = true; // 새로 넣으면 바로 한 번
        }

        /// <summary>새 판: 판마다 한 번인 효과와 처치 수를 처음으로 돌린다.</summary>
        public void ResetRun()
        {
            reviveUsed = false;
            kills = 0;
            killLifesteal = 0f;
            basicSwings = 0;
            dashEmpowerReady = false;
            stealthUntil = guardUntil = critHasteUntil = openingHasteUntil = 0f;
            roomShieldReady = Has(ItemSpecial.RoomShield);
            novaUsed = false;
            blackHoleTimer = 0f;
            recentHits.Clear();
            if (combat != null) combat.FillStardust();
        }

        /// <summary>보상이 한 등급 위로 나올 확률 (%): 행운(Q15, 상한 있음) + 아이템(토끼 방울).</summary>
        public float GradeUpPercent => LuckGradeUpPercent + (Has(ItemSpecial.GradeUp) ? V(ItemSpecial.GradeUp) : 0f);

        float Luck => motor != null ? Mathf.Max(0f, motor.Bonuses.Luck) : 0f;

        /// <summary>행운으로 보상이 한 등급 위로 나올 확률 (%). 행운 1당 +1%, 상한 30% (16-3).</summary>
        public float LuckGradeUpPercent
        {
            get
            {
                var config = inventory != null ? inventory.Config : null;
                return Mathf.Min(config != null ? config.luckGradeUpCap : 30f, Luck * (config != null ? config.luckGradeUpPerPoint : 1f));
            }
        }

        // ---- 매 프레임 ----

        void Update()
        {
            if (!Active) return;
            float now = Time.time;
            HookRoom(Room.Current);

            var b = motor.Bonuses;
            b.TempMoveSpeedPercent = (now < critHasteUntil ? V(ItemSpecial.CritHaste) : 0f) + (now < stealthUntil ? stealthSpeed : 0f);
            b.TempAttackSpeedPercent = now < openingHasteUntil ? V(ItemSpecial.OpeningHaste) : 0f;
            b.TempDamageTakenReductionPercent = now < guardUntil ? guardPercent : 0f;
            b.TempLifestealPercent = killLifesteal;
            b.TempDamageAmpPercent = Has(ItemSpecial.LowHealthAmp) && health != null && !health.IsDown &&
                                     health.Health <= health.MaxHealth * V2(ItemSpecial.LowHealthAmp) / 100f
                ? V(ItemSpecial.LowHealthAmp) : 0f;

            // 체력 재생 (5초마다)
            if (b.HealthRegenPer5s > 0f && health != null && !health.IsDown)
            {
                regenTimer += Time.deltaTime;
                if (regenTimer >= 5f)
                {
                    regenTimer -= 5f;
                    health.Heal(b.HealthRegenPer5s);
                }
            }
            else regenTimer = 0f;

            CheckKills(now);
            UpdateStealthLook(now);
            UpdateAura();
            UpdateOrb();
            UpdateBlackHole();
        }

        // ---- 방 ----

        void HookRoom(Room room)
        {
            if (room == hookedRoom) return;
            if (hookedRoom != null)
            {
                hookedRoom.FightStarted -= OnRoomFightStarted;
                hookedRoom.Cleared -= OnRoomClearedEvent;
            }
            hookedRoom = room;
            if (hookedRoom != null)
            {
                hookedRoom.FightStarted += OnRoomFightStarted;
                hookedRoom.Cleared += OnRoomClearedEvent;
            }
        }

        void OnRoomFightStarted(Room room) => OnFightStarted();
        void OnRoomClearedEvent(Room room) => OnRoomCleared();

        void OnFightStarted()
        {
            if (!Active) return;
            roomShieldReady = Has(ItemSpecial.RoomShield);
            novaUsed = false;
            blackHoleTimer = 0f;
            if (Has(ItemSpecial.OpeningHaste)) openingHasteUntil = Time.time + V2(ItemSpecial.OpeningHaste);
            if (Has(ItemSpecial.RoomStealth)) StartStealth(V(ItemSpecial.RoomStealth), 0f, true);
        }

        void OnRoomCleared()
        {
            if (!Active) return;
            if (Has(ItemSpecial.ClearHeal) && health != null) health.Heal(health.MaxHealth * V(ItemSpecial.ClearHeal) / 100f);
            if (Has(ItemSpecial.ClearItem) && Random.value * 100f < V(ItemSpecial.ClearItem)) GiveRandomCommonItem();
        }

        void GiveRandomCommonItem()
        {
            var db = inventory != null ? inventory.Database : null;
            if (db == null) return;
            var pool = new List<ItemData>();
            foreach (var it in db.items)
                if (ItemDatabase.Droppable(it) && it.kind == ItemKind.Passive && it.grade == ItemGrade.Common) pool.Add(it);
            if (pool.Count > 0) inventory.Acquire(pool[Random.Range(0, pool.Count)]);
        }

        // ---- 전투 끼어들기 (PlayerCombat.ICombatHooks) ----

        public bool ConsumeForcedCrit()
        {
            if (Syn != null && Syn.ForcedCrit()) return true; // 시너지(달): 은신 공격
            if (!stealthCritReady || Time.time >= stealthUntil) return false;
            stealthCritReady = false;
            return true;
        }

        public void OnCrit()
        {
            if (Has(ItemSpecial.CritHaste)) critHasteUntil = Time.time + Mathf.Max(0.1f, V2(ItemSpecial.CritHaste));
        }

        public float BasicDamageMultiplier()
        {
            float m = 1f;
            if (dashEmpowerReady && Has(ItemSpecial.DashEmpower))
            {
                m += V(ItemSpecial.DashEmpower) / 100f;
                dashEmpowerReady = false;
            }
            if (Has(ItemSpecial.BeamAttack)) m *= Mathf.Max(0.1f, 1f - V(ItemSpecial.BeamAttack) / 100f);
            return m;
        }

        public bool RollBasicRepeat() => Has(ItemSpecial.BasicRepeat) && Random.value * 100f < V(ItemSpecial.BasicRepeat);

        public bool BeamActive => Has(ItemSpecial.BeamAttack);
        public float BeamRangeMultiplier => Has(ItemSpecial.BeamAttack) ? Mathf.Max(1f, V2(ItemSpecial.BeamAttack)) : 1f;
        public float Homing => Has(ItemSpecial.Homing) ? V(ItemSpecial.Homing) : 0f;

        public void OnBasicAttack(Vector2 center, Vector2 aim)
        {
            if (!Has(ItemSpecial.SeventhStars)) return;
            basicSwings++;
            int every = Count(ItemSpecial.SeventhStars);
            if (basicSwings < every) return;
            basicSwings = 0;
            // 북두칠성 검집: 별이 사방으로 퍼진다
            float amount = combat.ProcAmount(V(ItemSpecial.SeventhStars), PlayerCombat.DamageKind.Physical);
            Vector2 from = (Vector2)transform.position + Vector2.up * 0.6f;
            combat.SpawnStarBurst(from, every, amount, (t, a) => OnDealtHit(t, a, false));
            combat.Broadcast(PlayerCombat.CastKind.StarBurst, from, aim, every, 0);
        }

        public void OnHeavyHit(IReadOnlyList<IDamageable> hit, Vector2 from)
        {
            Syn?.OnHeavyHit();
            // 12/8 강공격 강화: 맞힌 적 기절, 맞힌 적 하나당 별가루
            if (Has(ItemSpecial.HeavyStun))
                foreach (var t in hit) EnemyStatus.Apply(t, EnemyStatus.Kind.Stun, V(ItemSpecial.HeavyStun), 0f, Vector2.zero);
            if (Has(ItemSpecial.HeavyStardust)) combat.AddStardust(V(ItemSpecial.HeavyStardust) * hit.Count);
            if (!Has(ItemSpecial.HeavyPull)) return;
            foreach (var t in hit) EnemyStatus.Apply(t, EnemyStatus.Kind.Pull, 0.3f, V(ItemSpecial.HeavyPull), from);
        }

        // ---- 시너지로 넘겨주는 끼어들기 (12/2) ----

        /// <summary>시너지 효과 (같은 플레이어에 PlayerInventory가 붙인다).</summary>
        SynergyEffects Syn => synergy != null ? synergy : (synergy = GetComponent<SynergyEffects>());

        public void OnAttackUsed(bool skill) => Syn?.OnAttackUsed(skill);

        public PlayerCombat.SkillPower BeginSkill(PlayerCombat.SkillSlot slot) => Syn != null ? Syn.BeginSkill(slot) : PlayerCombat.SkillPower.None;

        public void OnSkillUsed(PlayerCombat.SkillSlot slot, Vector2 at, PlayerCombat.SkillPower power) => Syn?.OnSkillUsed(slot, at, power);

        public float MeleeTargetMultiplier(IDamageable target) => Syn != null ? Syn.MeleeTargetMultiplier(target) : 1f;

        public void OnDealtHit(IDamageable target, float amount, bool basic)
        {
            if (!Active || target == null || target.Team != Team.Enemy) return;
            recentHits[target] = Time.time;
            Syn?.OnDealtHit(target, amount, basic);
            if (Has(ItemSpecial.HitSlow))
                EnemyStatus.Apply(target, EnemyStatus.Kind.Slow, V2(ItemSpecial.HitSlow), V(ItemSpecial.HitSlow) / 100f, Vector2.zero);
            if (basic && Has(ItemSpecial.Burn) && Random.value * 100f < V(ItemSpecial.Burn))
                StartCoroutine(BurnRoutine(target, Count(ItemSpecial.Burn), V2(ItemSpecial.Burn)));
        }

        public void OnUlt(Vector2 center, Vector2 aim)
        {
            if (!Has(ItemSpecial.UltGiantMeteor)) return;
            // 대충돌의 파편: 조준한 쪽에 거대 유성 하나 (맞은 적은 기절)
            Vector2 at = center + aim * 2.5f;
            float amount = combat.ProcAmount(V(ItemSpecial.UltGiantMeteor), PlayerCombat.DamageKind.Magic);
            var m = MeteorStrike.Spawn(at, 0.35f, 0.6f, GiantMeteorRadius,
                new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject }, 1.6f, 0.08f);
            float stun = Mathf.Max(0.1f, V2(ItemSpecial.UltGiantMeteor));
            m.TargetHit = (t, a) =>
            {
                OnDealtHit(t, a, false);
                EnemyStatus.Apply(t, EnemyStatus.Kind.Stun, stun, 0f, Vector2.zero);
            };
            combat.Broadcast(PlayerCombat.CastKind.ItemMeteor, at, aim, GiantMeteorRadius, 950);
        }

        // ---- 처치 확인 ----

        /// <summary>내가 최근에 맞힌 대상이 쓰러졌는지 본다 (멀티에서도 체력은 모든 PC에 오므로 여기서 볼 수 있다).</summary>
        void CheckKills(float now)
        {
            if (recentHits.Count == 0) return;
            scratchKeys.Clear();
            scratchKeys.AddRange(recentHits.Keys);
            foreach (var t in scratchKeys)
            {
                float at = recentHits[t];
                bool gone = t is Object o && o == null;
                if (gone || !t.CanBeHit)
                {
                    recentHits.Remove(t);
                    Vector2 where = gone ? (Vector2)transform.position : t.HitPoint;
                    if (now - at <= KillCreditSeconds) OnKill(where);
                }
                else if (now - at > KillCreditSeconds) recentHits.Remove(t);
            }
        }

        /// <summary>내 공격으로 적이 쓰러졌을 때 (쓰러진 자리). 별빛 나무(MetaHooks)가 듣는다.</summary>
        public event System.Action<Vector2> Killed;

        void OnKill(Vector2 where)
        {
            kills++;
            Killed?.Invoke(where);
            Syn?.OnKill(where);
            if (Has(ItemSpecial.KillStardust)) combat.AddStardust(V(ItemSpecial.KillStardust));
            if (Has(ItemSpecial.KillStardustFull) && Random.value * 100f < V(ItemSpecial.KillStardustFull))
            {
                combat.FillStardust();
                RingBurstVfx.SpawnItem((Vector2)transform.position + Vector2.up * 0.6f, 1.6f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star), 0.3f);
            }
            if (Has(ItemSpecial.KillMeteor) && Random.value * 100f < V(ItemSpecial.KillMeteor))
            {
                var near = NearestEnemy(where, NearbyEnemyRange);
                if (near != null)
                {
                    Vector2 at = near.HitPoint;
                    float amount = combat.ProcAmount(V2(ItemSpecial.KillMeteor), PlayerCombat.DamageKind.Magic);
                    var m = MeteorStrike.Spawn(at, 0f, 0.35f, SmallMeteorRadius,
                        new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject }, 0.6f, 0.03f);
                    m.TargetHit = (t, a) => OnDealtHit(t, a, false);
                    combat.Broadcast(PlayerCombat.CastKind.ItemMeteor, at, Vector2.down, SmallMeteorRadius, 350);
                }
            }
            if (Has(ItemSpecial.KillLifesteal) && kills % Count(ItemSpecial.KillLifesteal) == 0)
                killLifesteal = Mathf.Min(V2(ItemSpecial.KillLifesteal), killLifesteal + V(ItemSpecial.KillLifesteal));
        }

        IDamageable NearestEnemy(Vector2 from, float range)
        {
            CombatQuery.FindTargets(from, range, Vector2.right, 360f, Team.Player, scratchTargets);
            IDamageable best = null;
            float bestD = float.MaxValue;
            foreach (var t in scratchTargets)
            {
                float d = (t.HitPoint - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        // ---- 시간이 지나며 들어가는 피해 ----

        IEnumerator BurnRoutine(IDamageable target, int seconds, float percentPerSecond)
        {
            var c = target as Component;
            for (int i = 0; i < seconds; i++)
            {
                if (c != null) AreaVfx.Spawn(target.HitPoint, 0.35f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Fire), 0.5f);
                yield return new WaitForSeconds(1f);
                if (c == null || !target.CanBeHit) yield break;
                float amount = combat.ProcAmount(percentPerSecond, PlayerCombat.DamageKind.Magic);
                combat.Deal(target, new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject });
            }
        }

        /// <summary>center 반지름 radius 안의 적을 마법공격력 percent%로 한 번 때린다. 맞힌 수를 돌려준다.</summary>
        int AreaHit(Vector2 center, float radius, float percent, PlayerCombat.DamageKind kind, float knockback = 0f)
        {
            CombatQuery.FindTargets(center, radius, Vector2.right, 360f, Team.Player, scratchTargets);
            foreach (var t in scratchTargets)
            {
                Vector2 away = t.HitPoint - center;
                combat.Deal(t, new DamageInfo
                {
                    Amount = combat.ProcAmount(percent, kind),
                    Knockback = knockback > 0f ? (away.sqrMagnitude > 0.001f ? away.normalized : Vector2.up) * knockback : Vector2.zero,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
            }
            return scratchTargets.Count;
        }

        // ---- 대시 ----

        void OnDashed(Vector2 dir)
        {
            if (!Active) return;
            if (Has(ItemSpecial.DashEmpower)) dashEmpowerReady = true;
            Vector2 from = transform.position;
            if (Has(ItemSpecial.DashRepel))
            {
                // 태양풍 망토: 주변 적을 밀치고 적 탄환을 지운다
                float r = Mathf.Max(1f, V2(ItemSpecial.DashRepel));
                Vector2 c = from + Vector2.up * 0.5f;
                CombatQuery.FindTargets(c, r, dir, 360f, Team.Player, scratchTargets);
                foreach (var t in scratchTargets) EnemyStatus.Apply(t, EnemyStatus.Kind.Pull, 0.18f, -RepelSpeed, c);
                ClearableBullets.ClearAround(c, r);
                RingBurstVfx.SpawnItem(c, r * 2f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Sun), 0.25f);
                combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, dir, r * 2f, (int)PlayerCombat.FxColor.Sun);
            }
            if (Has(ItemSpecial.FireTrail) || Has(ItemSpecial.DashStarSlash)) StartCoroutine(AfterDash(from, dir));
        }

        IEnumerator AfterDash(Vector2 from, Vector2 dir)
        {
            yield return new WaitForSeconds(motor.Config.dashDuration);
            Vector2 to = transform.position;
            if (Has(ItemSpecial.FireTrail))
            {
                // 혜성 꼬리 실: 지나간 자리에 불길
                float seconds = Mathf.Max(0.2f, V2(ItemSpecial.FireTrail));
                float length = Vector2.Distance(from, to);
                int patches = Mathf.Clamp(Mathf.CeilToInt(length / (FirePatchRadius * 1.5f)) + 1, 2, 6);
                var spots = new List<Vector2>();
                for (int i = 0; i < patches; i++)
                {
                    Vector2 p = Vector2.Lerp(from, to, patches == 1 ? 0f : i / (float)(patches - 1)) + Vector2.up * 0.3f;
                    spots.Add(p);
                    AreaVfx.Spawn(p, FirePatchRadius, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Fire), seconds);
                    combat.Broadcast(PlayerCombat.CastKind.Area, p, dir, FirePatchRadius, (int)PlayerCombat.FxColor.Fire * 100000 + Mathf.RoundToInt(seconds * 1000f));
                }
                StartCoroutine(FireTrailRoutine(spots, seconds, V(ItemSpecial.FireTrail)));
            }
            if (Has(ItemSpecial.DashStarSlash))
            {
                // 작은 별 망토: 대시가 끝난 자리에서 주위를 벤다
                Vector2 c = to + Vector2.up * 0.6f;
                RingBurstVfx.SpawnItem(c, StarSlashRadius * 2f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star), 0.2f);
                combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, dir, StarSlashRadius * 2f, (int)PlayerCombat.FxColor.Star);
                AreaHit(c, StarSlashRadius, V(ItemSpecial.DashStarSlash), PlayerCombat.DamageKind.Physical, 0.5f);
            }
        }

        IEnumerator FireTrailRoutine(List<Vector2> spots, float seconds, float percentPerSecond)
        {
            const float tick = 0.5f;
            var hitThisTick = new HashSet<IDamageable>();
            for (float t = 0f; t < seconds; t += tick)
            {
                yield return new WaitForSeconds(tick);
                hitThisTick.Clear();
                foreach (var p in spots)
                {
                    CombatQuery.FindTargets(p, FirePatchRadius, Vector2.right, 360f, Team.Player, scratchTargets);
                    foreach (var e in scratchTargets)
                    {
                        if (!hitThisTick.Add(e)) continue; // 한 틱에 같은 적은 한 번만
                        combat.Deal(e, new DamageInfo { Amount = combat.ProcAmount(percentPerSecond * tick, PlayerCombat.DamageKind.Magic), SourceTeam = Team.Player, Source = gameObject });
                    }
                }
            }
        }

        // ---- 맞을 때 ----

        bool TryBlockHit()
        {
            if (!Active || !roomShieldReady || !Has(ItemSpecial.RoomShield)) return false;
            roomShieldReady = false;
            Vector2 c = (Vector2)transform.position + Vector2.up * 0.6f;
            RingBurstVfx.SpawnItem(c, 1.8f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Nebula), 0.3f);
            combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, Vector2.up, 1.8f, (int)PlayerCombat.FxColor.Nebula);
            return true;
        }

        void OnHurt(float amount)
        {
            if (!Active) return;
            if (Has(ItemSpecial.Reflect) && amount > 0f)
            {
                // 만월의 거울: 받은 피해 일부를 가장 가까운 적에게
                var near = NearestEnemy((Vector2)transform.position + Vector2.up * 0.5f, NearbyEnemyRange);
                if (near != null)
                {
                    combat.Deal(near, new DamageInfo { Amount = amount * V(ItemSpecial.Reflect) / 100f, SourceTeam = Team.Player, Source = gameObject });
                    LineVfx.Spawn((Vector2)transform.position + Vector2.up * 0.5f, (near.HitPoint - ((Vector2)transform.position + Vector2.up * 0.5f)).normalized,
                        Vector2.Distance(transform.position, near.HitPoint), 0.15f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Moon), 0.15f);
                }
            }
            if (Has(ItemSpecial.LowHealthNova) && !novaUsed && health != null && !health.IsDown &&
                health.Health < health.MaxHealth * Count(ItemSpecial.LowHealthNova) / 100f)
            {
                // 검은 모래시계: 주변 적을 느리게 (방마다 한 번)
                novaUsed = true;
                Vector2 c = (Vector2)transform.position + Vector2.up * 0.5f;
                CombatQuery.FindTargets(c, NovaRadius, Vector2.right, 360f, Team.Player, scratchTargets);
                foreach (var t in scratchTargets)
                    EnemyStatus.Apply(t, EnemyStatus.Kind.Slow, V2(ItemSpecial.LowHealthNova), V(ItemSpecial.LowHealthNova) / 100f, Vector2.zero);
                RingBurstVfx.SpawnItem(c, NovaRadius * 2f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Void), 0.4f);
                combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, Vector2.up, NovaRadius * 2f, (int)PlayerCombat.FxColor.Void);
            }
        }

        void OnDowned()
        {
            if (!Active || reviveUsed || !Has(ItemSpecial.ReviveOnce) || health == null) return;
            // 첫 번째 별의 심장: 판마다 한 번 스스로 일어난다
            reviveUsed = true;
            health.Revive(Mathf.Clamp01(V(ItemSpecial.ReviveOnce) / 100f));
            motor.AddInvulnerable(V2(ItemSpecial.ReviveOnce));
            Vector2 c = (Vector2)transform.position + Vector2.up * 0.6f;
            RingBurstVfx.SpawnItem(c, 3f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star), 0.5f);
            combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, Vector2.up, 3f, (int)PlayerCombat.FxColor.Star);
        }

        // ---- 투명 ----

        /// <summary>seconds초 동안 투명해진다. TEMP: 적이 못 보게 하려면 SH의 적 코드를 고쳐야 해서, 지금은 무적 + 반투명으로 대신한다.</summary>
        void StartStealth(float seconds, float speedPercent, bool critReady)
        {
            if (seconds <= 0f) return;
            stealthUntil = Mathf.Max(stealthUntil, Time.time + seconds);
            stealthSpeed = speedPercent;
            if (critReady) stealthCritReady = true;
            motor.AddInvulnerable(seconds);
        }

        /// <summary>아이템(달의 뒷면 열쇠, 성운 안개병)으로 투명한지.</summary>
        public bool IsStealthed => Time.time < stealthUntil;

        void UpdateStealthLook(float now)
        {
            if (bodySprite == null) return;
            if (Syn != null && Syn.IsStealthed) return; // 시너지(달) 은신이 반투명을 맡는다
            var c = bodySprite.color;
            float want = now < stealthUntil ? StealthAlpha : 1f;
            if (!Mathf.Approximately(c.a, want))
            {
                c.a = want;
                bodySprite.color = c;
                // HitFlash가 매 프레임 원래 색으로 되돌리므로 그쪽 기준색도 같이 바꾼다
                var flash = GetComponent<AstralKin.Combat.HitFlash>();
                if (flash != null) flash.SetBaseColor(c);
            }
        }

        // ---- 계속 도는 효과: 열기, 구슬, 블랙홀 ----

        void UpdateAura()
        {
            bool on = Has(ItemSpecial.HeatAura) && health != null && !health.IsDown;
            float radius = Mathf.Max(0.5f, V2(ItemSpecial.HeatAura));
            if (!on)
            {
                if (auraVfx != null) { Destroy(auraVfx.gameObject); auraVfx = null; }
                return;
            }
            if (auraVfx == null)
            {
                var col = PlayerCombat.FxColorOf(PlayerCombat.FxColor.Sun);
                col.a = 0.25f;
                auraVfx = AreaVfx.Spawn(transform.position, radius, col, 0f, transform);
            }
            auraVfx.SetRadius(radius);
            auraTimer += Time.deltaTime;
            if (auraTimer < AuraTick) return;
            auraTimer -= AuraTick;
            AreaHit((Vector2)transform.position + Vector2.up * 0.3f, radius, V(ItemSpecial.HeatAura) * AuraTick, PlayerCombat.DamageKind.Magic);
        }

        void UpdateOrb()
        {
            bool on = Has(ItemSpecial.NebulaOrb) && health != null && !health.IsDown;
            if (!on)
            {
                if (orb != null) { Destroy(orb.gameObject); orb = null; }
                return;
            }
            if (orb == null)
            {
                var go = new GameObject("NebulaOrb");
                var sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
                sr.sprite = ProceduralSprites.Disc(16);
                sr.color = PlayerCombat.FxColorOf(PlayerCombat.FxColor.Nebula);
                sr.sortingOrder = 5000;
                go.transform.localScale = Vector3.one * (OrbSize * 2f);
                orb = go.transform;
            }
            orbAngle = (orbAngle + OrbDegreesPerSecond * Time.deltaTime) % 360f;
            Vector2 center = (Vector2)transform.position + Vector2.up * 0.5f;
            Vector2 p = center + new Vector2(Mathf.Cos(orbAngle * Mathf.Deg2Rad), Mathf.Sin(orbAngle * Mathf.Deg2Rad)) * OrbRadius;
            orb.position = p;

            CombatQuery.FindTargets(p, OrbSize, Vector2.right, 360f, Team.Player, scratchTargets);
            float now = Time.time;
            foreach (var t in scratchTargets)
            {
                if (orbHitAt.TryGetValue(t, out var last) && now - last < OrbHitCooldown) continue;
                orbHitAt[t] = now;
                combat.Deal(t, new DamageInfo { Amount = combat.ProcAmount(V(ItemSpecial.NebulaOrb), PlayerCombat.DamageKind.Magic), SourceTeam = Team.Player, Source = gameObject });
            }
            if (orbHitAt.Count > 32) orbHitAt.Clear();
            ClearableBullets.ClearAround(p, OrbSize + 0.1f);
        }

        void UpdateBlackHole()
        {
            if (!Has(ItemSpecial.BlackHole)) { blackHoleTimer = 0f; return; }
            blackHoleTimer += Time.deltaTime;
            if (blackHoleTimer < Count(ItemSpecial.BlackHole)) return;
            var target = NearestEnemy(transform.position, 12f);
            if (target == null) { blackHoleTimer = Count(ItemSpecial.BlackHole); return; } // 적이 나오면 바로
            blackHoleTimer = 0f;
            StartCoroutine(BlackHoleRoutine(target.HitPoint, Mathf.Max(0.5f, V2(ItemSpecial.BlackHole)), V(ItemSpecial.BlackHole)));
        }

        IEnumerator BlackHoleRoutine(Vector2 at, float seconds, float percentPerSecond)
        {
            AreaVfx.Spawn(at, BlackHoleRadius, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Void), seconds);
            combat.Broadcast(PlayerCombat.CastKind.Area, at, Vector2.up, BlackHoleRadius, (int)PlayerCombat.FxColor.Void * 100000 + Mathf.RoundToInt(seconds * 1000f));
            const float tick = 0.25f;
            for (float t = 0f; t < seconds; t += tick)
            {
                CombatQuery.FindTargets(at, BlackHoleRadius, Vector2.right, 360f, Team.Player, scratchTargets);
                foreach (var e in scratchTargets)
                {
                    EnemyStatus.Apply(e, EnemyStatus.Kind.Pull, tick + 0.05f, BlackHolePullSpeed, at);
                    combat.Deal(e, new DamageInfo { Amount = combat.ProcAmount(percentPerSecond * tick, PlayerCombat.DamageKind.Magic), SourceTeam = Team.Player, Source = gameObject });
                }
                yield return new WaitForSeconds(tick);
            }
        }

        // ---- 소모품 (PlayerInventory가 부른다) ----

        /// <summary>달빛 연고: seconds초 동안 받는 피해 -percent%.</summary>
        public void StartGuard(float percent, float seconds)
        {
            guardPercent = percent;
            guardUntil = Time.time + Mathf.Max(0.1f, seconds);
            Vector2 c = (Vector2)transform.position + Vector2.up * 0.6f;
            RingBurstVfx.SpawnItem(c, 1.8f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Moon), 0.4f);
            combat.Broadcast(PlayerCombat.CastKind.ItemRing, c, Vector2.up, 1.8f, (int)PlayerCombat.FxColor.Moon);
        }

        /// <summary>성운 안개병: seconds초 동안 투명 + 이동속도 +speedPercent%.</summary>
        public void StartStealthConsumable(float seconds, float speedPercent) => StartStealth(seconds, speedPercent, false);

        /// <summary>유성 폭죽: 화면 안의 모든 적에게 물리공격력 percent%. 화면 안에 적이 없으면 false.</summary>
        public bool ScreenBlast(float percent)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            float h = cam.orthographicSize, w = h * cam.aspect;
            Vector2 c = cam.transform.position;
            CombatQuery.FindTargets(c, Mathf.Sqrt(w * w + h * h), Vector2.right, 360f, Team.Player, scratchTargets);
            int hits = 0;
            foreach (var t in scratchTargets)
            {
                Vector2 d = t.HitPoint - c;
                if (Mathf.Abs(d.x) > w || Mathf.Abs(d.y) > h) continue;
                Vector2 at = t.HitPoint;
                combat.Deal(t, new DamageInfo { Amount = combat.ProcAmount(percent, PlayerCombat.DamageKind.Physical), SourceTeam = Team.Player, Source = gameObject });
                MeteorStrike.Spawn(at, 0f, 0.05f, 0.6f, new DamageInfo { SourceTeam = Team.Player }, 0f, 0f, true);
                combat.Broadcast(PlayerCombat.CastKind.ItemMeteor, at, Vector2.down, 0.6f, 50);
                hits++;
            }
            return hits > 0;
        }
    }
}
