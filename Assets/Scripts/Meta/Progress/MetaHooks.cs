using System.Collections;
using System.Collections.Generic;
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
    /// 게임이 켜질 때 스스로 생기고 씬이 바뀌어도 남는다.
    /// </summary>
    public class MetaHooks : MonoBehaviour
    {
        static MetaHooks instance;

        PlayerInventory hookedInventory;
        PlayerForm hookedForm;
        PlayerHealth hookedHealth;
        PlayerMotor hookedMotor;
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
            Apply();
        }

        void OnDisable()
        {
            MetaSave.Changed -= Apply;
            RunDirector.RunStarted -= OnRunStarted;
            if (Enemy.PlayerDamageModifier == (System.Func<Enemy, float, float>)ModifyPlayerDamage) Enemy.PlayerDamageModifier = null;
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
            }
            if (!inRun) previewFloor = -1;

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
            if (hookedMotor != null) hookedMotor.Dashed -= OnDashed;
            hookedInventory = inventory;
            hookedMotor = inventory != null ? inventory.GetComponent<PlayerMotor>() : null;
            if (hookedMotor != null) hookedMotor.Dashed += OnDashed;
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

        void OnFightStarted(Room room) => fightStartedAt = Time.time;

        /// <summary>별빛 나무 "쉼표": 싸움이 있는 방을 깨면 최대 체력의 일부를 회복한다.</summary>
        void OnRoomCleared(Room room)
        {
            float percent = MetaTree.Value(TreeEffect.RoomClearHeal);
            var health = hookedHealth;
            if (percent <= 0f || room == null || room.WaveCount <= 0 || health == null || health.IsDown) return;
            health.Heal(health.MaxHealth * percent / 100f);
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
            return bonus > 0f ? amount * (1f + bonus / 100f) : amount;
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
            Apply();
            StartCoroutine(AfterRunStart(run));
        }

        IEnumerator AfterRunStart(RunDirector run)
        {
            // 체력과 인벤토리가 처음 상태로 돌아간 뒤에 한다
            yield return new WaitForSeconds(0.6f);
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) yield break;

            int startCurrency = Mathf.RoundToInt(MetaTree.Value(TreeEffect.StartCurrency));
            if (startCurrency > 0) RunCurrency.Add(startCurrency);

            int asc = run.Ascension;
            if (asc > 0) Notice.Show($"승천 {asc}단계: {MetaRules.AscensionRules[asc - 1]}", 5f);

            var health = hookedHealth;
            float ratio = Ascension.StartHealth(asc);
            if (health != null && ratio < 1f) health.Spend(health.MaxHealth * (1f - ratio)); // 승천 19: 시작 체력 -20%

            if (MetaTree.Has(TreeEffect.StarWish)) GrantStarWish();
            if (MetaTree.Has(TreeEffect.StartItem)) OfferStartItem();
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
                health.Revive(0.5f);
                if (motor != null) motor.AddInvulnerable(2f);
                Notice.Show("혼자일 때 부활: 체력 50%로 일어났다", 4f);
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
