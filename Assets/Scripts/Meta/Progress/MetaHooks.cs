using System.Collections;
using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Player;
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
    /// 게임이 켜질 때 스스로 생기고 씬이 바뀌어도 남는다.
    /// </summary>
    public class MetaHooks : MonoBehaviour
    {
        static MetaHooks instance;

        PlayerInventory hookedInventory;
        PlayerForm hookedForm;
        PlayerHealth hookedHealth;
        bool soloReviveUsed;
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
            Apply();
        }

        void OnDisable()
        {
            MetaSave.Changed -= Apply;
            RunDirector.RunStarted -= OnRunStarted;
            Hook(null);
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
            RunModifiers.MaxHealthPercent = MetaSave.UpgradeValue(MetaUpgrade.MaxHealth);
            RunModifiers.AttackPercent = MetaSave.UpgradeValue(MetaUpgrade.Attack);
            RunModifiers.StardustMax = MetaSave.UpgradeValue(MetaUpgrade.StardustMax);
            RunModifiers.HealMultiplier = (1f + MetaSave.UpgradeValue(MetaUpgrade.Heal) / 100f) * Ascension.Heal(asc);
            RunModifiers.FreeFirstReroll = MetaSave.HasUnlock(MetaRules.FreeReroll);
            RunModifiers.ExtraShopSlots = MetaSave.HasUnlock(MetaRules.ShopSlot) ? 1 : 0;
            RunModifiers.ShopPriceMultiplier = Ascension.ShopPrice(asc);
            RunModifiers.EnemyMoveSpeedMultiplier = Ascension.EnemyMoveSpeed(asc);
            RunModifiers.EnemyProjectileSpeedMultiplier = Ascension.ProjectileSpeed(asc);
            RunModifiers.GachaMultiplierMin = Ascension.GachaMultiplierMin(asc);
            RunModifiers.RerollBaseMin = Ascension.RerollBaseMin(asc);
            ChestPieces.Needed = Ascension.ChestPieces(asc);
            RunModifiers.NotifyChanged();
        }

        void Update()
        {
            Hook(PlayerInventory.Local);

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
                if (MetaSave.HasUnlock(MetaRules.EvoPreview)) ShowEvolutionPreview();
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
            hookedInventory = inventory;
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
            previewFloor = -1;
            Apply();
            StartCoroutine(AfterRunStart(run));
        }

        IEnumerator AfterRunStart(RunDirector run)
        {
            // 체력과 인벤토리가 처음 상태로 돌아간 뒤에 한다
            yield return new WaitForSeconds(0.6f);
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) yield break;

            int startCurrency = Mathf.RoundToInt(MetaSave.UpgradeValue(MetaUpgrade.StartCurrency));
            if (startCurrency > 0) RunCurrency.Add(startCurrency);

            int asc = run.Ascension;
            if (asc > 0) Notice.Show($"승천 {asc}단계: {MetaRules.AscensionRules[asc - 1]}", 5f);

            var health = hookedHealth;
            float ratio = Ascension.StartHealth(asc);
            if (health != null && ratio < 1f) health.Spend(health.MaxHealth * (1f - ratio)); // 승천 19: 시작 체력 -20%

            if (MetaSave.HasUnlock(MetaRules.StartItem)) OfferStartItem();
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
            if (health == null || !health.IsDown || soloReviveUsed) return;
            if (!MetaSave.HasUnlock(MetaRules.SoloRevive) || PlayerNetwork.All.Count != 1) return;
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) return;
            soloReviveUsed = true;
            health.Revive(0.5f);
            var motor = PlayerMotor.Local;
            if (motor != null) motor.AddInvulnerable(2f);
            Notice.Show("혼자일 때 부활: 체력 50%로 일어났다", 4f);
            Debug.Log("[Meta] 혼자일 때 부활을 씀");
        }
    }
}
