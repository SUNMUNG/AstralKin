using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Enemies;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shared;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 판 밖 진행을 판 안에 적용한다 (테스트 기획 Q26, Q27, Q29).
    /// - 영구 수치 강화와 승천 규칙을 RunModifiers에 채운다 (세이브나 승천 단계가 바뀔 때마다).
    /// - 판을 시작할 때: 시작 재화, 시작 체력(승천 19), 시작 아이템 고르기, 진화 미리 보기.
    /// - 혼자일 때 부활 (판마다 한 번), 아이템 묶음 잠금, 도감 기록.
    /// - 별빛 나무(MetaTree, 12/4 NK)의 판 안 효과: 방을 깨면 회복, 두 번째 심장, 별똥별 소원, 적에게 주는 피해(보스·약한 적·싸움 시작·대시 뒤).
    /// - 2차 노드: 첫 일격·연타·엘리트·거리, 처치(초신성·황금 별비·별가루), 받는 피해(위기 감각·별빛 방패·불굴),
    ///   방·보스·맵 시작(이자·전리품·수확·여행 자금·가득 찬 하늘), 스킬 뒤 공격 속도(별의 메아리), 시작 아이템(물약·진화의 돌).
    /// 게임이 켜질 때 스스로 생기고 씬이 바뀌어도 남는다.
    /// </summary>
    public class MetaHooks : MonoBehaviour
    {
        static MetaHooks instance;

        PlayerInventory hookedInventory;
        PlayerForm hookedForm;
        PlayerHealth hookedHealth;
        PlayerMotor hookedMotor;
        PlayerCombat hookedCombat;
        ItemEffects hookedEffects;
        Room hookedRoom;
        bool soloReviveUsed;
        bool secondHeartUsed;
        float fightStartedAt = -100f;
        float dashedAt = -100f;
        bool codexDirty;
        float nextCodexSave;
        int appliedAscension = -1;
        bool appliedInRun;
        int previewFloor = -1;
        // 2차 노드 상태
        bool runStarting;
        int mapStartedFloor = -1;
        bool shieldReady;
        bool unyieldingUsed;
        Enemy comboTarget;
        float comboAt = -100f;
        int comboStacks;
        float echoUntil = -100f;
        float novaReadyAt;
        readonly List<IDamageable> novaTargets = new List<IDamageable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MetaHooks");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MetaHooks>();
        }

        void OnEnable()
        {
            MetaSave.Changed += Apply;
            RunDirector.RunStarted += OnRunStarted;
            ItemDrops.IsLocked = it => it != null && MetaSave.IsItemLocked(it.Id);
            Enemy.PlayerDamageModifier = ModifyPlayerDamage;
            PlayerHealth.DamageTakenModifier = ModifyDamageTaken;
            RunDirector.FloorCleared += OnBossCleared;
            RunDirector.RunCleared += OnBossCleared;
            Apply();
        }

        void OnDisable()
        {
            MetaSave.Changed -= Apply;
            RunDirector.RunStarted -= OnRunStarted;
            if (Enemy.PlayerDamageModifier == (System.Func<Enemy, float, float>)ModifyPlayerDamage) Enemy.PlayerDamageModifier = null;
            if (PlayerHealth.DamageTakenModifier == (System.Func<PlayerHealth, float, float>)ModifyDamageTaken) PlayerHealth.DamageTakenModifier = null;
            RunDirector.FloorCleared -= OnBossCleared;
            RunDirector.RunCleared -= OnBossCleared;
            Hook(null);
            HookRoom(null);
        }

        /// <summary>지금 판의 승천 단계 (판 밖이면 0).</summary>
        static int CurrentAscension
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentPhase != RunDirector.Phase.Idle ? run.Ascension : 0;
            }
        }

        /// <summary>세이브와 승천 단계로 판 규칙 값을 다시 채운다.</summary>
        void Apply()
        {
            int asc = CurrentAscension;
            appliedAscension = asc;
            // 별빛 나무 (같은 효과는 노드끼리 더한다)
            RunModifiers.MaxHealthPercent = MetaTree.Value(TreeEffect.MaxHealth);
            RunModifiers.AttackPercent = MetaTree.Value(TreeEffect.Attack);
            RunModifiers.StardustMax = MetaTree.Value(TreeEffect.StardustMax);
            RunModifiers.HealMultiplier = (1f + MetaTree.Value(TreeEffect.Heal) / 100f) * Ascension.Heal(asc);
            RunModifiers.FreeFirstReroll = MetaTree.Has(TreeEffect.FreeReroll);
            RunModifiers.ExtraShopSlots = Mathf.RoundToInt(MetaTree.Value(TreeEffect.ShopSlot));
            RunModifiers.CritChancePercent = MetaTree.Value(TreeEffect.CritChance);
            RunModifiers.CritDamagePercent = MetaTree.Value(TreeEffect.CritDamage);
            RunModifiers.AttackSpeedPercent = MetaTree.Value(TreeEffect.AttackSpeed);
            RunModifiers.MoveSpeedPercent = MetaTree.Value(TreeEffect.MoveSpeed);
            RunModifiers.DefensePercent = MetaTree.Value(TreeEffect.Defense);
            RunModifiers.StardustRegenPercent = MetaTree.Value(TreeEffect.StardustRegen);
            RunModifiers.SkillCooldownPercent = MetaTree.Value(TreeEffect.SkillCooldown);
            RunModifiers.ExtraDashCharges = Mathf.RoundToInt(MetaTree.Value(TreeEffect.DashCharge));
            RunModifiers.DashCooldownPercent = MetaTree.Value(TreeEffect.DashCooldown);
            RunModifiers.Luck = MetaTree.Value(TreeEffect.Luck);
            RunModifiers.HurtInvulnerable = MetaTree.Value(TreeEffect.HurtInvulnerable);
            RunModifiers.CoinFindPercent = MetaTree.Value(TreeEffect.CoinFind);
            RunModifiers.LifestealPercent = MetaTree.Value(TreeEffect.Lifesteal);
            RunModifiers.HealthRegenPer5s = MetaTree.Value(TreeEffect.Regen);
            RunModifiers.PhysicalAttackPercent = MetaTree.Value(TreeEffect.PhysicalAttack);
            RunModifiers.MagicAttackPercent = MetaTree.Value(TreeEffect.MagicAttack);
            RunModifiers.DashDistancePercent = MetaTree.Value(TreeEffect.DashDistance);
            // 상점 값: 승천 규칙(방장)과 상인의 친구(각자)를 곱한다
            RunModifiers.ShopPriceMultiplier = Ascension.ShopPrice(asc) * (1f - Mathf.Clamp(MetaTree.Value(TreeEffect.ShopDiscount), 0f, 90f) / 100f);
            RunModifiers.EnemyMoveSpeedMultiplier = Ascension.EnemyMoveSpeed(asc);
            RunModifiers.EnemyProjectileSpeedMultiplier = Ascension.ProjectileSpeed(asc);
            RunModifiers.GachaMultiplierMin = Ascension.GachaMultiplierMin(asc);
            RunModifiers.RerollBaseMin = Ascension.RerollBaseMin(asc);
            RunModifiers.NotifyChanged();
        }

        void Update()
        {
            Hook(PlayerInventory.Local);
            HookRoom(Room.Current);

            // 승천 단계는 방장이 판을 시작할 때 정해져 네트워크로 온다. 바뀌면 규칙 값을 다시 채운다.
            var run = RunDirector.Instance;
            bool inRun = run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            if (CurrentAscension != appliedAscension || inRun != appliedInRun)
            {
                appliedInRun = inRun;
                Apply();
            }

            // 진화 미리 보기: 맵을 시작할 때 다음 진화 선택지를 알려 준다
            if (inRun && run.Floor != previewFloor && run.CurrentPhase == RunDirector.Phase.InRoom)
            {
                previewFloor = run.Floor;
                if (MetaTree.Has(TreeEffect.EvoPreview)) ShowEvolutionPreview();
                if (!runStarting) OnMapStarted(run.Floor); // 판 첫 맵은 AfterRunStart에서 (재화·게이지가 처음 상태로 돌아간 뒤)
            }
            if (!inRun) previewFloor = -1;

            // 별의 메아리: Q·E·R 뒤 잠깐 공격 속도
            if (hookedMotor != null)
            {
                float echo = Time.time < echoUntil ? MetaTree.Value(TreeEffect.SkillEcho) : 0f;
                var bonuses = hookedMotor.Bonuses;
                if (bonuses != null && bonuses.MetaTempAttackSpeedPercent != echo) bonuses.MetaTempAttackSpeedPercent = echo;
            }

            if (codexDirty && Time.unscaledTime >= nextCodexSave)
            {
                codexDirty = false;
                MetaSave.Save();
            }
        }

        // ---- 내 플레이어에 연결 ----

        void Hook(PlayerInventory inventory)
        {
            if (inventory == hookedInventory) return;
            if (hookedInventory != null) hookedInventory.Acquired -= OnAcquired;
            if (hookedForm != null) hookedForm.FormChanged -= OnFormChanged;
            if (hookedHealth != null) hookedHealth.Downed -= OnDowned;
            if (hookedMotor != null)
            {
                hookedMotor.Dashed -= OnDashed;
                hookedMotor.ActionPlayed -= OnActionPlayed;
                if (hookedMotor.Bonuses != null) hookedMotor.Bonuses.MetaTempAttackSpeedPercent = 0f;
            }
            if (hookedEffects != null) hookedEffects.Killed -= OnKilled;
            hookedInventory = inventory;
            hookedMotor = inventory != null ? inventory.GetComponent<PlayerMotor>() : null;
            if (hookedMotor != null)
            {
                hookedMotor.Dashed += OnDashed;
                hookedMotor.ActionPlayed += OnActionPlayed;
            }
            hookedCombat = inventory != null ? inventory.GetComponent<PlayerCombat>() : null;
            hookedEffects = inventory != null ? inventory.GetComponentInChildren<ItemEffects>() : null;
            if (hookedEffects != null) hookedEffects.Killed += OnKilled;
            hookedForm = inventory != null ? inventory.GetComponent<PlayerForm>() : null;
            hookedHealth = inventory != null ? inventory.GetComponent<PlayerHealth>() : null;
            if (hookedInventory != null) hookedInventory.Acquired += OnAcquired;
            if (hookedForm != null)
            {
                hookedForm.FormChanged += OnFormChanged;
                if (hookedForm.Current != null) Seen(MetaSave.Data.seenForms, hookedForm.Current.name);
            }
            if (hookedHealth != null) hookedHealth.Downed += OnDowned;
            if (inventory != null) RunModifiers.NotifyChanged(); // 새로 생긴 내 캐릭터에 영구 강화를 넣는다
        }

        void OnDashed(Vector2 dir) => dashedAt = Time.time;

        // ---- 방: 싸움 시작 시각, 방을 깨면 회복 ----

        void HookRoom(Room room)
        {
            if (room == hookedRoom) return;
            if (hookedRoom != null)
            {
                hookedRoom.FightStarted -= OnFightStarted;
                hookedRoom.Cleared -= OnRoomCleared;
            }
            hookedRoom = room;
            if (hookedRoom != null)
            {
                hookedRoom.FightStarted += OnFightStarted;
                hookedRoom.Cleared += OnRoomCleared;
            }
        }

        void OnFightStarted(Room room)
        {
            fightStartedAt = Time.time;
            shieldReady = MetaTree.Has(TreeEffect.StarShield); // 별빛 방패: 싸움마다 첫 피해 한 번 (12/8: 막기 → 절반)
            // 불굴은 12/8 NK 너프로 "방마다" → "맵마다" 한 번 (OnMapStarted에서 되돌린다)
        }

        /// <summary>별빛 나무 "쉼표": 싸움이 있는 방을 깨면 최대 체력의 일부를 회복한다.</summary>
        void OnRoomCleared(Room room)
        {
            if (room == null || room.WaveCount <= 0) return;
            float percent = MetaTree.Value(TreeEffect.RoomClearHeal);
            var health = hookedHealth;
            if (percent > 0f && health != null && !health.IsDown) health.Heal(health.MaxHealth * percent / 100f);

            // 별빛 이자: 가진 재화의 몇 %를 더 받는다 (한 번에 최대 InterestCap)
            float interest = MetaTree.Value(TreeEffect.Interest);
            if (interest > 0f)
            {
                int gain = Mathf.Min(InterestCap, Mathf.FloorToInt(RunCurrency.Amount * interest / 100f));
                if (gain > 0)
                {
                    RunCurrency.Add(gain);
                    Notice.Show($"별빛 이자: 재화 +{gain}", 2f);
                }
            }
            // 가득 찬 하늘: 방을 깰 때마다 R 게이지
            float sky = MetaTree.Value(TreeEffect.FullSky);
            if (sky > 0f && hookedCombat != null) hookedCombat.AddUltGaugePercent(sky);
        }

        /// <summary>TEMP: 별빛 이자 한 번 최대치, 초신성 반지름, 연타 유지 시간·최대 겹침, 맞붙기·저격 거리, 별의 메아리 시간, 황금 별비 재화, 위기 감각 기준 체력.</summary>
        const int InterestCap = 6;           // 12/8 너프: 10 → 6
        const float NovaRadius = 1.5f;       // 12/8 너프: 1.8 → 1.5
        const float NovaCooldown = 0.5f;     // 12/8 너프: 연쇄 대신 0.5초에 한 번
        const float FullSkyStart = 50f;      // 12/8 너프: 맵 시작 R 게이지 100% → 50%
        const float StarShieldCut = 0.5f;    // 12/8 너프: 별빛 방패가 첫 피해를 막기 → 절반
        const float SoloReviveRatio = 0.3f;  // 12/8 너프: 혼자일 때 부활 50% → 30%
        const float ComboSeconds = 1.5f;
        const int ComboMaxStacks = 5;
        const float CloseRange = 2f, FarRange = 4f;
        const float EchoSeconds = 3f;
        const int GoldenRainCoins = 3;
        const float LastStandBelow = 0.3f;

        // ---- 맵 시작, 보스 처치 ----

        /// <summary>맵을 시작할 때 (판 첫 맵 포함, 맵마다 한 번): 여행 자금, 가득 찬 하늘.</summary>
        void OnMapStarted(int floor)
        {
            if (floor == mapStartedFloor) return;
            mapStartedFloor = floor;
            unyieldingUsed = false; // 불굴: 맵마다 한 번
            int funds = Mathf.RoundToInt(MetaTree.Value(TreeEffect.MapFunds));
            if (funds > 0)
            {
                RunCurrency.Add(funds);
                Notice.Show($"여행 자금: 재화 +{funds}", 3f);
            }
            if (MetaTree.Has(TreeEffect.FullSky) && hookedCombat != null && hookedCombat.AddUltGaugePercent(FullSkyStart))
                Notice.Show("가득 찬 하늘: R 게이지가 절반 찼다", 3f);
        }

        /// <summary>맵의 보스(또는 블랙홀)를 깼을 때 (모든 PC가 각자): 승리의 숨, 보스 전리품, 별빛 수확.</summary>
        void OnBossCleared(RunDirector run)
        {
            if (hookedInventory == null) return;
            var health = hookedHealth;
            float heal = MetaTree.Value(TreeEffect.BossHeal);
            if (heal > 0f && health != null && !health.IsDown) health.Heal(health.MaxHealth * heal / 100f);
            int loot = Mathf.RoundToInt(MetaTree.Value(TreeEffect.BossLoot));
            if (loot > 0) RunCurrency.Add(loot);
            int harvest = Mathf.RoundToInt(MetaTree.Value(TreeEffect.BossStarlight));
            if (harvest > 0)
            {
                MetaSave.Data.starlight += harvest;
                MetaSave.Save();
                Notice.Show($"별빛 수확: {MetaRules.Currency} +{harvest}", 3f);
            }
            Debug.Log($"[Meta] 보스 처치: 회복 {heal}%, 재화 +{loot}, 별빛 +{harvest}");
        }

        // ---- 처치 (내 공격으로 쓰러진 적) ----

        void OnKilled(Vector2 where)
        {
            float dust = MetaTree.Value(TreeEffect.StardustOnKill);
            if (dust > 0f && hookedCombat != null) hookedCombat.AddStardust(dust);
            float gold = MetaTree.Value(TreeEffect.GoldenRain);
            if (gold > 0f && Random.value * 100f < gold) RunCurrency.Add(GoldenRainCoins);
            float nova = MetaTree.Value(TreeEffect.Supernova);
            if (nova > 0f && Time.time >= novaReadyAt)
            {
                novaReadyAt = Time.time + NovaCooldown;
                Supernova(where, nova);
            }
        }

        /// <summary>초신성: 쓰러진 자리가 터진다. 이 폭발로 쓰러진 적도 다시 터진다 (처치 확인이 다음 프레임에 와서 한 번에 다 돌지 않는다).</summary>
        void Supernova(Vector2 at, float percent)
        {
            var combat = hookedCombat;
            if (combat == null) return;
            CombatQuery.FindTargets(at, NovaRadius, Vector2.right, 360f, Team.Player, novaTargets);
            var color = PlayerCombat.FxColorOf(PlayerCombat.FxColor.Sun);
            RingBurstVfx.SpawnItem(at, NovaRadius * 2f, color, 0.3f);
            combat.Broadcast(PlayerCombat.CastKind.ItemRing, at, Vector2.up, NovaRadius * 2f, (int)PlayerCombat.FxColor.Sun);
            var targets = novaTargets.ToArray();
            foreach (var t in targets)
            {
                if (t == null || !t.CanBeHit) continue;
                Vector2 away = t.HitPoint - at;
                combat.Deal(t, new DamageInfo
                {
                    Amount = combat.ProcAmount(percent, PlayerCombat.DamageKind.Physical),
                    Knockback = (away.sqrMagnitude > 0.001f ? away.normalized : Vector2.up) * 0.5f,
                    SourceTeam = Team.Player,
                    Source = combat.gameObject
                });
            }
        }

        // ---- 스킬 (별의 메아리) ----

        void OnActionPlayed(PlayerAction action, Vector2 dir, float length)
        {
            if (action != PlayerAction.SkillQ && action != PlayerAction.SkillE && action != PlayerAction.Ult) return;
            if (MetaTree.Has(TreeEffect.SkillEcho)) echoUntil = Time.time + EchoSeconds;
        }

        // ---- 받는 피해 (별빛 나무, 내 플레이어만) ----

        float ModifyDamageTaken(PlayerHealth health, float amount)
        {
            if (health == null || health != hookedHealth || amount <= 0f) return amount;
            if (shieldReady)
            {
                shieldReady = false;
                Vector2 c = (Vector2)health.transform.position + Vector2.up * 0.6f;
                RingBurstVfx.SpawnItem(c, 1.6f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star), 0.25f);
                if (hookedCombat != null) hookedCombat.Broadcast(PlayerCombat.CastKind.ItemRing, c, Vector2.up, 1.6f, (int)PlayerCombat.FxColor.Star);
                amount *= StarShieldCut;
            }
            float stand = MetaTree.Value(TreeEffect.LastStand);
            if (stand > 0f && health.Health <= health.MaxHealth * LastStandBelow) amount *= 1f - Mathf.Clamp(stand, 0f, 90f) / 100f;
            if (!unyieldingUsed && MetaTree.Has(TreeEffect.Unyielding) && health.Health > 1f && amount >= health.Health)
            {
                unyieldingUsed = true;
                amount = Mathf.Max(0f, health.Health - 1f);
                Notice.Show("불굴: 체력 1로 버텼다", 2.5f);
                Debug.Log("[Meta] 불굴을 씀");
            }
            return amount;
        }

        // ---- 적에게 주는 피해 (별빛 나무, 이 PC의 공격만) ----

        /// <summary>TEMP: 별의 분노 지속 6초, 별의 흐름 지속 1.5초, 끝장 내기 기준 체력 30% (노드 설명과 같다).</summary>
        const float FurySeconds = 6f, DashFurySeconds = 1.5f, ExecuteBelow = 0.3f;

        float ModifyPlayerDamage(Enemy enemy, float amount)
        {
            if (enemy == null || amount <= 0f) return amount;
            float bonus = 0f;
            if (enemy.IsBoss) bonus += MetaTree.Value(TreeEffect.BossDamage);
            else bonus += MetaTree.Value(TreeEffect.NonBossDamage);
            if (enemy.MaxHealth > 0f && enemy.Health <= enemy.MaxHealth * ExecuteBelow) bonus += MetaTree.Value(TreeEffect.LowHealthDamage);
            if (Time.time - fightStartedAt <= FurySeconds) bonus += MetaTree.Value(TreeEffect.FightStartFury);
            if (Time.time - dashedAt <= DashFurySeconds) bonus += MetaTree.Value(TreeEffect.DashFury);
            // 2차 노드
            if (enemy.MaxHealth > 0f && enemy.Health >= enemy.MaxHealth * 0.999f) bonus += MetaTree.Value(TreeEffect.FirstStrike);
            if (IsElite(enemy)) bonus += MetaTree.Value(TreeEffect.EliteDamage);
            if (hookedMotor != null)
            {
                float distance = Vector2.Distance(hookedMotor.transform.position, enemy.transform.position);
                if (distance <= CloseRange) bonus += MetaTree.Value(TreeEffect.CloseDamage);
                else if (distance >= FarRange) bonus += MetaTree.Value(TreeEffect.FarDamage);
            }
            float combo = MetaTree.Value(TreeEffect.Combo);
            if (combo > 0f)
            {
                if (enemy == comboTarget && Time.time - comboAt <= ComboSeconds) comboStacks = Mathf.Min(ComboMaxStacks, comboStacks + 1);
                else
                {
                    comboTarget = enemy;
                    comboStacks = 0;
                }
                comboAt = Time.time;
                bonus += combo * comboStacks;
            }
            return bonus > 0f ? amount * (1f + bonus / 100f) : amount;
        }

        /// <summary>엘리트인지: 엘리트 방의 적이거나 설정 이름에 Elite가 들어간 적 (따로 표시가 없어서).</summary>
        static bool IsElite(Enemy enemy)
        {
            if (enemy.IsBoss) return false;
            if (enemy.Config != null && enemy.Config.name.Contains("Elite")) return true;
            var run = RunDirector.Instance;
            return run != null && run.CurrentNode == NodeType.Elite;
        }

        void OnAcquired(ItemData item)
        {
            if (item != null) Seen(MetaSave.Data.seenItems, item.Id);
        }

        void OnFormChanged(CharacterForm previous, CharacterForm current)
        {
            if (current != null) Seen(MetaSave.Data.seenForms, current.name);
        }

        void Seen(List<string> list, string id)
        {
            if (!MetaSave.MarkSeen(list, id)) return;
            codexDirty = true;
            nextCodexSave = Time.unscaledTime + 5f; // 자주 쓰지 않게 모아서 저장한다
        }

        // ---- 판 시작 ----

        void OnRunStarted(RunDirector run)
        {
            soloReviveUsed = false;
            secondHeartUsed = false;
            previewFloor = -1;
            mapStartedFloor = -1;
            shieldReady = unyieldingUsed = false;
            novaReadyAt = 0f;
            comboTarget = null;
            echoUntil = -100f;
            runStarting = true;
            // 시작 아이템 카드가 뜰 때까지(0.6초 뒤) 첫 방 싸움이 시작되지 않게 미리 알린다 (12/8 SH). 카드가 뜨면 ChoiceView가 이어받는다.
            RunDirector.LocalPickPending = MetaTree.Has(TreeEffect.StartItem);
            Apply();
            StartCoroutine(AfterRunStart(run));
        }

        IEnumerator AfterRunStart(RunDirector run)
        {
            // 체력과 인벤토리가 처음 상태로 돌아간 뒤에 한다
            yield return new WaitForSeconds(0.6f);
            runStarting = false;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle)
            {
                RunDirector.LocalPickPending = false;
                yield break;
            }

            int startCurrency = Mathf.RoundToInt(MetaTree.Value(TreeEffect.StartCurrency));
            if (startCurrency > 0) RunCurrency.Add(startCurrency);

            int asc = run.Ascension;
            if (asc > 0) Notice.Show($"승천 {asc}단계: {MetaRules.AscensionRules[asc - 1]}", 5f);

            var health = hookedHealth;
            float ratio = Ascension.StartHealth(asc);
            if (health != null && ratio < 1f) health.Spend(health.MaxHealth * (1f - ratio)); // 승천 19: 시작 체력 -20%

            GiveStartItems("Item_P01_StarlightPotion", Mathf.RoundToInt(MetaTree.Value(TreeEffect.StartPotion)), "비상 물약");
            GiveStartItems("Item_E01_EvolutionStone", Mathf.RoundToInt(MetaTree.Value(TreeEffect.StartStone)), "진화의 씨앗");
            OnMapStarted(run.Floor);
            if (MetaTree.Has(TreeEffect.StarWish)) GrantStarWish();
            if (MetaTree.Has(TreeEffect.StartItem)) OfferStartItem();
            RunDirector.LocalPickPending = false; // 카드가 떴으면 이제 ChoiceView.IsOpen이 싸움을 미룬다
        }

        /// <summary>별빛 나무 "비상 물약"·"진화의 씨앗": 판을 시작할 때 정해진 아이템을 count개 받는다.</summary>
        void GiveStartItems(string id, int count, string nodeName)
        {
            var inventory = hookedInventory;
            if (count <= 0 || inventory == null || inventory.Database == null) return;
            var item = inventory.Database.Find(id);
            if (item == null)
            {
                Debug.LogWarning($"[Meta] {nodeName}: 아이템 {id}을(를) 찾지 못함");
                return;
            }
            for (int i = 0; i < count; i++) inventory.Acquire(item);
            Debug.Log($"[Meta] {nodeName}: {item.displayName} x{count}");
        }

        /// <summary>별빛 나무 큰 별 "별똥별 소원": 판을 시작할 때 희귀 이상 아이템 하나를 받는다.</summary>
        void GrantStarWish()
        {
            var inventory = hookedInventory;
            if (inventory == null || ItemDrops.Database == null) return;
            for (int tries = 0; tries < 40; tries++)
            {
                var it = ItemDrops.Roll(DropSource.Boss);
                if (it == null || !it.IsOrbitItem || it.grade < ItemGrade.Rare) continue;
                inventory.Acquire(it);
                Notice.Show($"별똥별 소원: {it.displayName}을(를) 받았다", 4f);
                Debug.Log($"[Meta] 별똥별 소원: {it.displayName} ({it.grade})");
                return;
            }
        }

        /// <summary>선택지 해금 "시작 아이템": 아이템 3개 중 1개를 고른다.</summary>
        void OfferStartItem()
        {
            var inventory = hookedInventory;
            var motor = PlayerMotor.Local;
            if (inventory == null || motor == null || ItemDrops.Database == null) return;
            var items = new List<ItemData>();
            for (int tries = 0; tries < 30 && items.Count < 3; tries++)
            {
                var it = ItemDrops.Roll(DropSource.Chest);
                if (it != null && it.IsOrbitItem && !items.Contains(it)) items.Add(it);
            }
            if (items.Count == 0) return;
            var view = ChoiceView.Instance;
            if (view == null)
            {
                inventory.Acquire(items[0]);
                Debug.Log($"[Meta] 시작 아이템: 고르기 화면이 없어서 첫 아이템을 줌: {items[0].displayName}");
                return;
            }
            var cards = new List<ChoiceView.Card>();
            foreach (var it in items) cards.Add(RewardChest.ToCard(it));
            motor.InputEnabled = false;
            view.ShowCards("시작 아이템: 하나를 고르세요", cards, index =>
            {
                if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
                if (index < 0 || index >= items.Count || inventory == null) return;
                inventory.Acquire(items[index]);
                Debug.Log($"[Meta] 시작 아이템 고름: {items[index].displayName}");
            });
        }

        void ShowEvolutionPreview()
        {
            var form = hookedForm != null ? hookedForm.Current : null;
            if (form == null || form.next == null || form.next.Count == 0) return;
            var names = new List<string>();
            foreach (var next in form.next)
            {
                if (next == null) continue;
                if (next.isHidden && !HiddenUnlocks.IsUnlocked(next)) continue;
                names.Add(next.displayName + (next.isHidden ? " (히든)" : ""));
            }
            if (names.Count > 0) Notice.Show("다음 진화: " + string.Join(" / ", names), 5f);
        }

        // ---- 혼자일 때 부활 ----

        void OnDowned()
        {
            var health = hookedHealth;
            if (health == null || !health.IsDown) return;
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) return;
            var motor = PlayerMotor.Local;
            if (!soloReviveUsed && MetaTree.Has(TreeEffect.SoloRevive) && PlayerNetwork.All.Count == 1)
            {
                soloReviveUsed = true;
                health.Revive(SoloReviveRatio);
                if (motor != null) motor.AddInvulnerable(2f);
                Notice.Show($"혼자일 때 부활: 체력 {SoloReviveRatio * 100f:0}%로 일어났다", 4f);
                Debug.Log("[Meta] 혼자일 때 부활을 씀");
                return;
            }
            // 별빛 나무 큰 별 "두 번째 심장": 판마다 한 번, 협동에서도
            float heart = MetaTree.Value(TreeEffect.SecondHeart);
            if (!secondHeartUsed && heart > 0f)
            {
                secondHeartUsed = true;
                health.Revive(heart / 100f);
                if (motor != null) motor.AddInvulnerable(2f);
                Notice.Show($"두 번째 심장: 체력 {heart:0}%로 일어났다", 4f);
                Debug.Log("[Meta] 두 번째 심장을 씀");
            }
        }
    }
}
