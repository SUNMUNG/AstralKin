using System;
using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 플레이어 한 명의 인벤토리: 궤도(효과가 적용됨), 보관함(효과 없음), 소모품 칸 4개.
    /// - 아이템을 얻으면(Acquire) 종류에 따라 들어간다:
    ///   패시브·직업 전용 → 보관함 (보관함에서 궤도의 칸으로 끌어다 넣는다),
    ///   소모품 → 소모품 칸 (같은 소모품이 있는 칸에 쌓고, 칸이 다 차면 보관함),
    ///   진화의 돌 → 보관함 (히든 진화를 열 때 보관함에서 하나 빠진다).
    /// - 소모품은 숫자 키 1·2·3·4로 그 칸을 쓴다 (NK 12/1 결정). 다른 화면이 열려 플레이어 입력이 꺼져 있으면 쓰지 않는다.
    /// - 보관함 아이템은 분해(재화)하거나, 발밑에 내려놓아 동료에게 줄 수 있다 (바닥 아이템은 SH의 WorldItem).
    ///   12/10 NK: 화면에서 마우스를 올리고 G를 누르면 보관함 아이템·소모품 하나를 같은 방식으로 버린다 (DropForTeammate / DropConsumable).
    /// - 바닥 아이템을 주우면(WorldItem.LocalPickedUp) 위와 같이 들어온다.
    /// - 궤도에서 빼는 것은 상점에서만: 상점(SH)이 TryRemoveToStash를 부른다 (값과 횟수 제한은 상점 쪽). 잠긴 줄기의 아이템은 뺄 수 없다.
    /// - 6축 효과(빙고 배율 포함)와 아이템 능력치(ItemStat)는 바뀔 때마다 PlayerMotor.Bonuses에 넣는다.
    /// - 특수 효과(ItemSpecial)는 ItemEffects가 낸다 (프리팹을 고치지 않으려고 여기서 붙인다).
    /// - 승천 단계가 있는 판에서는 암흑성이 궤도 칸을 막는다 (DarkStarCurse가 판 진행에 맞춰 박고 옮긴다, 12/9 NK).
    /// 인벤토리는 그 플레이어를 조종하는 PC에만 있다 (다른 사람의 인벤토리는 보이지 않는다).
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        /// <summary>소모품 칸 수 (숫자 키 1~4).</summary>
        public const int ConsumableSlots = 4;

        /// <summary>이 PC에서 조종하는 플레이어의 인벤토리.</summary>
        public static PlayerInventory Local => PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerInventory>() : null;

        [SerializeField] ItemDatabase database;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerForm form;
        [SerializeField] PlayerNetwork network;
        [SerializeField] PlayerHealth health;
        [SerializeField] PlayerCombat combat;
        [Tooltip("인벤토리 화면 프리팹. 씬에 화면이 없으면 내 플레이어가 생길 때 이것을 만든다 (마을·던전 등 실제 게임 씬용)")]
        [SerializeField] OrbitInventoryView viewPrefab;
        ItemEffects effects;
        SynergyEffects synergy;

        readonly List<ItemData> stash = new List<ItemData>();
        readonly ItemData[] consumables = new ItemData[ConsumableSlots];
        readonly int[] consumableCounts = new int[ConsumableSlots];
        /// <summary>진화할 때 고른 바퀴살의 축 강화 (%, 축 번호 순. 테스트 기획 Q12).</summary>
        readonly float[] axisBoost = new float[6];

        public ItemDatabase Database => database;
        public OrbitConfig Config => database != null ? database.config : null;
        public OrbitInventory Orbit { get; } = new OrbitInventory();
        public IReadOnlyList<ItemData> Stash => stash;

        /// <summary>가지고 있는 진화의 돌 수 (보관함에 있는 것).</summary>
        public int EvolutionStones
        {
            get
            {
                int count = 0;
                foreach (var it in stash) if (it != null && it.kind == ItemKind.EvolutionStone) count++;
                return count;
            }
        }

        /// <summary>소모품 칸 하나에 쌓을 수 있는 수.</summary>
        public int ConsumableStack => Config != null ? Mathf.Max(1, Config.consumableStack) : 5;

        /// <summary>궤도·보관함·소모품·진화의 돌이 바뀌었을 때.</summary>
        public event Action Changed;
        /// <summary>아이템을 얻었을 때.</summary>
        public event Action<ItemData> Acquired;
        /// <summary>소모품을 썼을 때 (아이템, 칸 번호).</summary>
        public event Action<ItemData, int> ConsumableUsed;
        /// <summary>소모품을 쓰려 했지만 쓰지 않았을 때 (아이템, 이유).</summary>
        public event Action<ItemData, string> ConsumableRefused;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (form == null) form = GetComponent<PlayerForm>();
            if (network == null) network = GetComponent<PlayerNetwork>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            effects = GetComponent<ItemEffects>();
            if (effects == null) effects = gameObject.AddComponent<ItemEffects>();
            synergy = GetComponent<SynergyEffects>();
            if (synergy == null) synergy = gameObject.AddComponent<SynergyEffects>();
            if (GetComponent<DarkStarCurse>() == null) gameObject.AddComponent<DarkStarCurse>(); // 승천 암흑성 (12/9 NK)
            if (database != null) ItemDrops.Database = database;
            Orbit.Config = Config;
            Orbit.Changed += OnOrbitChanged;
            if (form != null) form.FormChanged += OnFormChanged;
            if (network != null) network.RunReset += ResetRun;
            WorldItem.LocalPickedUp += OnWorldItemPickedUp;
            AstralKin.Shared.RunModifiers.Changed += OnModifiersChanged;

            // 진화의 돌을 진화 규칙(4단계에서 만든 연결 지점)에 연결한다.
            EvolutionRules.HasEvolutionStone = f => StonesOf(f) > 0;
            EvolutionRules.ConsumeEvolutionStone = f =>
            {
                var inv = f != null ? f.GetComponent<PlayerInventory>() : null;
                if (inv != null) inv.UseEvolutionStone();
            };
        }

        static int StonesOf(PlayerForm f)
        {
            var inv = f != null ? f.GetComponent<PlayerInventory>() : null;
            return inv != null ? inv.EvolutionStones : 0;
        }

        void Start()
        {
            if (form != null)
            {
                Orbit.Character = form.Character;
                Orbit.SetUnlocked(form.UnlockedOrbit);
            }
            Orbit.Refresh();
            Recalculate();
        }

        void OnDestroy()
        {
            if (form != null) form.FormChanged -= OnFormChanged;
            if (network != null) network.RunReset -= ResetRun;
            WorldItem.LocalPickedUp -= OnWorldItemPickedUp;
            AstralKin.Shared.RunModifiers.Changed -= OnModifiersChanged;
        }

        /// <summary>영구 강화나 승천 규칙이 바뀌었을 때 (이 PC가 조종하는 플레이어만 영구 강화를 받는다).</summary>
        void OnModifiersChanged()
        {
            if (Local != this || motor == null) return;
            float oldMax = health != null ? health.MaxHealth : 0f;
            Recalculate();
            // 판 밖(마을)에서 강화를 샀으면 늘어난 만큼 체력도 채운다
            if (health != null && !health.IsDown && health.MaxHealth > oldMax) health.Heal(health.MaxHealth - oldMax);
        }

        void Update()
        {
            EnsureView();
            DebugRandomItemKey();

            // 소모품 키 (이 PC가 조종하는 플레이어만, 다른 화면이 열려 입력이 꺼져 있으면 쓰지 않는다)
            if (motor == null || motor.IsRemote || !motor.InputEnabled || motor.IsDowned) return;
            if (Local != this) return;
            int slot = motor.Input.ConsumableSlotPressed;
            if (slot >= 0) UseConsumable(slot);
        }

        /// <summary>
        /// TEMP (시험용): F5를 누르면 아이템 목록에서 패시브 아이템 하나를 무작위로 골라 보관함에 넣는다.
        /// 에디터와 개발 빌드에서만, ESC 메뉴의 디버그 모드가 켜져 있을 때만 동작한다 (12/10). 정식 출시 전에 지운다.
        /// </summary>
        void DebugRandomItemKey()
        {
            if (!AstralKin.DevTools.DevMode.On) return;
            if (motor == null || motor.IsRemote || Local != this) return;
            var kb = Keyboard.current;
            if (kb == null || !kb.f5Key.wasPressedThisFrame) return;
            var db = database != null ? database : ItemDrops.Database;
            if (db == null) return;
            var pool = new List<ItemData>();
            foreach (var it in db.items) if (it != null && it.IsOrbitItem) pool.Add(it);
            if (pool.Count == 0) return;
            var item = pool[UnityEngine.Random.Range(0, pool.Count)];
            Acquire(item);
            Debug.Log($"[F5 시험] 보관함에 {item.displayName} 추가");
        }

        /// <summary>내 플레이어인데 씬에 인벤토리 화면이 없으면 만든다. 시험 씬처럼 이미 놓여 있으면 그것을 쓴다.</summary>
        void EnsureView()
        {
            if (viewPrefab == null || OrbitInventoryView.Instance != null) return;
            if (motor == null || motor.IsRemote || Local != this) return;
            if (FindAnyObjectByType<OrbitInventoryView>() != null) return;
            var view = Instantiate(viewPrefab);
            view.name = viewPrefab.name;
        }

        /// <summary>이 PC의 플레이어가 바닥 아이템을 주웠을 때 (SH의 WorldItem이 알려 준다).</summary>
        void OnWorldItemPickedUp(string itemId)
        {
            if (Local != this) return; // 이 PC가 조종하는 플레이어만 받는다
            var item = database != null ? database.Find(itemId) : null;
            if (item == null)
            {
                Debug.LogWarning($"[PlayerInventory] 아이템 목록에 없는 id라 받지 못했다: {itemId}");
                return;
            }
            Acquire(item);
        }

        void OnFormChanged(CharacterForm previous, CharacterForm current)
        {
            Orbit.SetUnlocked(EvolutionRules.OrbitFor(current));
            Recalculate();
        }

        void OnOrbitChanged()
        {
            Recalculate();
            Changed?.Invoke();
        }

        // ---- 얻기 ----

        /// <summary>아이템을 얻는다. 종류에 따라 보관함이나 소모품 칸으로 들어간다.</summary>
        public void Acquire(ItemData item)
        {
            if (item == null) return;
            switch (item.kind)
            {
                case ItemKind.Consumable:
                    if (!AddConsumable(item)) stash.Add(item); // 소모품 칸이 다 차면 보관함으로
                    break;
                default:
                    stash.Add(item);
                    break;
            }
            Acquired?.Invoke(item);
            Changed?.Invoke();
        }

        // ---- 소모품 ----

        public ItemData ConsumableAt(int slot) => slot >= 0 && slot < ConsumableSlots ? consumables[slot] : null;
        public int ConsumableCount(int slot) => slot >= 0 && slot < ConsumableSlots ? consumableCounts[slot] : 0;

        /// <summary>이 소모품을 이 칸에 넣을 수 있는지 (빈 칸이거나, 같은 소모품이 있고 덜 쌓였을 때).</summary>
        public bool CanPutConsumable(ItemData item, int slot)
        {
            if (item == null || item.kind != ItemKind.Consumable || slot < 0 || slot >= ConsumableSlots) return false;
            if (consumables[slot] == null) return true;
            return consumables[slot] == item && consumableCounts[slot] < ConsumableStack;
        }

        /// <summary>같은 소모품이 있는 칸에 먼저 쌓고, 없으면 빈 칸에 넣는다. 들어갈 칸이 없으면 false.</summary>
        bool AddConsumable(ItemData item)
        {
            for (int i = 0; i < ConsumableSlots; i++)
                if (consumables[i] == item && consumableCounts[i] < ConsumableStack) { consumableCounts[i]++; return true; }
            for (int i = 0; i < ConsumableSlots; i++)
                if (consumables[i] == null) { consumables[i] = item; consumableCounts[i] = 1; return true; }
            return false;
        }

        /// <summary>보관함의 소모품을 소모품 칸으로 옮긴다 (화면에서 끌어다 놓기).</summary>
        public bool MoveStashToConsumable(int stashIndex, int slot)
        {
            if (stashIndex < 0 || stashIndex >= stash.Count) return false;
            var item = stash[stashIndex];
            if (!CanPutConsumable(item, slot)) return false;
            stash.RemoveAt(stashIndex);
            if (consumables[slot] == null) { consumables[slot] = item; consumableCounts[slot] = 1; }
            else consumableCounts[slot]++;
            Changed?.Invoke();
            return true;
        }

        /// <summary>소모품 칸 하나를 쓴다 (숫자 키 1~4 = 칸 0~3). 쓰지 못하면 false.</summary>
        public bool UseConsumable(int slot)
        {
            var item = ConsumableAt(slot);
            if (item == null) return false;
            if (health == null || health.IsDown) return false;
            switch (item.consumableEffect)
            {
                case ConsumableEffect.HealPercent:
                    if (health.Health >= health.MaxHealth)
                    {
                        ConsumableRefused?.Invoke(item, "체력이 가득 차 있다");
                        return false;
                    }
                    health.Heal(health.MaxHealth * item.value / 100f);
                    break;
                case ConsumableEffect.UltGaugePercent:
                    if (combat == null || !combat.AddUltGaugePercent(item.value))
                    {
                        ConsumableRefused?.Invoke(item, "R 게이지가 가득 차 있다");
                        return false;
                    }
                    break;
                case ConsumableEffect.DamageGuard:
                    effects.StartGuard(item.value, item.consumableSeconds);
                    break;
                case ConsumableEffect.ScreenBlast:
                    if (!effects.ScreenBlast(item.value))
                    {
                        ConsumableRefused?.Invoke(item, "화면 안에 적이 없다");
                        return false;
                    }
                    break;
                case ConsumableEffect.Stealth:
                    effects.StartStealthConsumable(item.consumableSeconds, item.value);
                    break;
            }
            consumableCounts[slot]--;
            if (consumableCounts[slot] <= 0) { consumables[slot] = null; consumableCounts[slot] = 0; }
            ConsumableUsed?.Invoke(item, slot);
            Changed?.Invoke();
            return true;
        }

        // ---- 진화의 돌 ----

        /// <summary>보관함의 진화의 돌을 하나 쓴다 (히든 진화를 할 때 진화 규칙이 부른다).</summary>
        public bool UseEvolutionStone()
        {
            int index = stash.FindIndex(it => it != null && it.kind == ItemKind.EvolutionStone);
            if (index < 0) return false;
            stash.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        // ---- 보관함 ----

        /// <summary>보관함 아이템을 궤도의 고른 칸에 넣는다. 넣을 수 없는 칸이면 false.</summary>
        public bool PlaceFromStash(int stashIndex, OrbitRing ring, int spoke)
        {
            if (stashIndex < 0 || stashIndex >= stash.Count) return false;
            var item = stash[stashIndex];
            if (!Orbit.CanPlace(item, ring, spoke)) return false;
            stash.RemoveAt(stashIndex);
            Orbit.Place(item, ring, spoke);
            return true;
        }

        /// <summary>보관함 아이템을 분해해서 재화로 바꾼다. 받은 재화를 돌려준다.</summary>
        public int Dismantle(int stashIndex)
        {
            if (stashIndex < 0 || stashIndex >= stash.Count) return 0;
            var item = stash[stashIndex];
            stash.RemoveAt(stashIndex);
            int gain = Config != null ? Config.DismantleValue(item.grade) : 0;
            RunCurrency.Add(gain);
            Changed?.Invoke();
            return gain;
        }

        /// <summary>
        /// 보관함 아이템을 발밑에 내려놓는다 (동료에게 주기). 누구나 주울 수 있는 바닥 아이템이 된다.
        /// 내려놓은 사람은 한 번 멀어졌다 와야 다시 주울 수 있다 (SH의 WorldItem 규칙).
        /// 방에 접속해 있지 않으면 내려놓을 수 없다 (false).
        /// </summary>
        public bool DropForTeammate(int stashIndex)
        {
            if (stashIndex < 0 || stashIndex >= stash.Count) return false;
            if (!WorldItem.DropFromLocalPlayer(stash[stashIndex].Id)) return false;
            stash.RemoveAt(stashIndex);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 소모품 칸에서 하나를 발밑에 내려놓는다 (12/10 NK: 인벤토리에서 마우스를 올리고 G로 버리기).
        /// 바닥 아이템이 되므로 동료나 내가(한 번 멀어졌다 와서) 다시 주울 수 있다. 방에 접속해 있지 않으면 false.
        /// </summary>
        public bool DropConsumable(int slot)
        {
            var item = ConsumableAt(slot);
            if (item == null) return false;
            if (!WorldItem.DropFromLocalPlayer(item.Id)) return false;
            consumableCounts[slot]--;
            if (consumableCounts[slot] <= 0) { consumables[slot] = null; consumableCounts[slot] = 0; }
            Changed?.Invoke();
            return true;
        }

        // ---- 상점 전용 ----

        /// <summary>
        /// 상점 전용: 궤도의 아이템을 빼서 보관함으로 옮긴다. 값을 받는 것과 횟수 제한은 상점(SH)이 한다.
        /// 잠긴 줄기의 아이템은 뺄 수 없다 (false).
        /// </summary>
        public bool TryRemoveToStash(OrbitRing ring, int spoke)
        {
            var item = Orbit.Remove(ring, spoke);
            if (item == null) return false;
            stash.Add(item);
            Changed?.Invoke();
            return true;
        }

        // ---- 새 판 ----

        /// <summary>모두 비운다 (새 판 시작).</summary>
        public void ResetRun()
        {
            stash.Clear();
            Array.Clear(consumables, 0, ConsumableSlots);
            Array.Clear(consumableCounts, 0, ConsumableSlots);
            Orbit.Clear();
            Array.Clear(axisBoost, 0, axisBoost.Length);
            if (form != null) Orbit.SetUnlocked(form.UnlockedOrbit);
            if (effects != null) effects.ResetRun();
            if (synergy != null) synergy.ResetRun();
            Changed?.Invoke();
        }

        // ---- 능력치·시너지 ----

        /// <summary>줄기 끝 기본 스탯 하나의 지금 값 (%), 빙고 배율 포함.</summary>
        public float AxisPercent(OrbitAxis axis)
        {
            float sum = Orbit.AxisValueSum(axis, form != null ? form.Character : null);
            float percent = Config != null ? Config.AxisPercent(axis, sum) : sum;
            return percent * (1f + AxisBoost(axis) / 100f);
        }

        /// <summary>진화로 키운 그 축의 강화 (%).</summary>
        public float AxisBoost(OrbitAxis axis)
        {
            int i = (int)axis;
            return i >= 0 && i < axisBoost.Length ? axisBoost[i] : 0f;
        }

        /// <summary>그 바퀴살의 축 효과를 키운다. 12/8 NK: 진화 뒤 줄기 강화 고르기를 없애서 지금은 부르는 곳이 없다 (나중에 쓸 수 있게 남겨 둔다).</summary>
        public void AddAxisBoost(OrbitAxis axis, float percent)
        {
            int i = (int)axis;
            if (i < 0 || i >= axisBoost.Length) return;
            axisBoost[i] += percent;
            Recalculate();
            Changed?.Invoke();
        }

        /// <summary>특수 시너지의 지금 단계 (0 = 없음, 2~9). synergy는 시너지 번호 (0 별 … 5 공허).</summary>
        public int SynergyTier(int synergy) => Orbit.SynergyTier(synergy);

        void Recalculate()
        {
            if (motor == null) return;
            var b = motor.Bonuses;
            // 줄기 끝 기본 스탯은 아이템 능력치를 다 더한 뒤에 넣는다 (아래)
            b.DamagePercent = b.CritChancePercent = b.MoveSpeedPercent = b.DamageReductionPercent = b.LifestealPercent = b.Luck = 0f;
            b.CritMultiplier = Config != null ? Config.critMultiplier : 1.5f;

            // 아이템 능력치 (축과 상관없이 그대로 더한다)
            if (form != null) Orbit.Character = form.Character;
            b.PhysicalAttack = b.MagicAttack = PlayerBonuses.BaseAttack;
            b.CritDamagePercent = b.DamageAmpPercent = b.AttackSpeedPercent = b.HealthRegenPer5s = 0f;
            b.StardustMaxBonus = b.StardustRegenPercent = b.MaxHealthBonus = 0f;
            float defense = 0f;
            foreach (var cell in Orbit.ActiveCells())
            {
                var item = cell.Item;
                if (item.stats == null) continue;
                float mul = cell.StatMultiplier; // 자리 효과 (양옆·같은 줄기 능력치 +%)
                foreach (var st in item.stats)
                {
                    float amount = st.amount * mul;
                    switch (st.stat)
                    {
                        case ItemStat.MaxHealth: b.MaxHealthBonus += amount; break;
                        case ItemStat.Defense: defense += amount; break;
                        case ItemStat.PhysicalAttack: b.PhysicalAttack += amount; break;
                        case ItemStat.MagicAttack: b.MagicAttack += amount; break;
                        case ItemStat.CritChance: b.CritChancePercent += amount; break;
                        case ItemStat.CritDamage: b.CritDamagePercent += amount; break;
                        case ItemStat.DamageAmp: b.DamageAmpPercent += amount; break;
                        case ItemStat.Luck: b.Luck += amount; break;
                        case ItemStat.MoveSpeed: b.MoveSpeedPercent += amount; break;
                        case ItemStat.Stardust: b.StardustMaxBonus += amount; break;
                        case ItemStat.AttackSpeed: b.AttackSpeedPercent += amount; break;
                        case ItemStat.Lifesteal: b.LifestealPercent += amount; break;
                        case ItemStat.HealthRegen: b.HealthRegenPer5s += amount; break;
                        case ItemStat.StardustRegen: b.StardustRegenPercent += amount; break;
                    }
                }
            }
            // 영구 성장 (별빛 나무, 12/4 NK. 이 PC가 조종하는 플레이어만)
            var meta = Local == this;
            if (meta)
            {
                b.MaxHealthBonus += motor.Config.maxHealth * AstralKin.Shared.RunModifiers.MaxHealthPercent / 100f;
                b.PhysicalAttack *= 1f + AstralKin.Shared.RunModifiers.AttackPercent / 100f;
                b.MagicAttack *= 1f + AstralKin.Shared.RunModifiers.AttackPercent / 100f;
                b.StardustMaxBonus += AstralKin.Shared.RunModifiers.StardustMax;
                b.CritChancePercent += AstralKin.Shared.RunModifiers.CritChancePercent;
                b.CritDamagePercent += AstralKin.Shared.RunModifiers.CritDamagePercent;
                b.AttackSpeedPercent += AstralKin.Shared.RunModifiers.AttackSpeedPercent;
                b.MoveSpeedPercent += AstralKin.Shared.RunModifiers.MoveSpeedPercent;
                b.StardustRegenPercent += AstralKin.Shared.RunModifiers.StardustRegenPercent;
                b.Luck += AstralKin.Shared.RunModifiers.Luck;
                defense += AstralKin.Shared.RunModifiers.DefensePercent;
                // 2차 노드 (흡혈·재생·물공·마공)
                b.LifestealPercent += AstralKin.Shared.RunModifiers.LifestealPercent;
                b.HealthRegenPer5s += AstralKin.Shared.RunModifiers.HealthRegenPer5s;
                b.PhysicalAttack *= 1f + AstralKin.Shared.RunModifiers.PhysicalAttackPercent / 100f;
                b.MagicAttack *= 1f + AstralKin.Shared.RunModifiers.MagicAttackPercent / 100f;
            }
            b.MetaDashCooldownReductionPercent = meta ? AstralKin.Shared.RunModifiers.DashCooldownPercent : 0f;
            b.MetaDashDistancePercent = meta ? AstralKin.Shared.RunModifiers.DashDistancePercent : 0f;
            // 줄기 끝 기본 스탯 (12/2 NK: 공속·물공·마공·방어·치확·행운)
            // TEMP: 물리·마법 공격력은 아이템 능력치까지 더한 값에 +%로 곱한다 (미정이라 임시값)
            b.AttackSpeedPercent += AxisPercent(OrbitAxis.AttackSpeed);
            b.PhysicalAttack *= 1f + AxisPercent(OrbitAxis.PhysicalAttack) / 100f;
            b.MagicAttack *= 1f + AxisPercent(OrbitAxis.MagicAttack) / 100f;
            defense += AxisPercent(OrbitAxis.Defense);
            b.CritChancePercent += AxisPercent(OrbitAxis.CritChance);
            b.Luck += AxisPercent(OrbitAxis.Luck);
            // 별자리 잇기 (12/9 NK 시험): 이음이 많을수록 기본 스탯이 오른다 (TEMP: 이음 하나마다 체력 +2%, 공격력 +1.5%, 방어 +1)
            if (Orbit.UsesConstellation && Orbit.ConstellationLinks > 0)
            {
                b.MaxHealthBonus += (motor.Config != null ? motor.Config.maxHealth : 100f) * Orbit.ConstellationHealthPercent / 100f;
                b.PhysicalAttack *= 1f + Orbit.ConstellationAttackPercent / 100f;
                b.MagicAttack *= 1f + Orbit.ConstellationAttackPercent / 100f;
                defense += Orbit.ConstellationDefense;
            }

            // TEMP: 방어력 1 = 받는 피해 -1% (미정이라 임시값). 방어 줄기와 합쳐 상한을 넘지 않는다
            b.DamageReductionPercent = Mathf.Min(b.DamageReductionPercent + defense, Config != null ? Config.maxDefensePercent : 50f);

            // 궤도 아이템의 특수 효과 (같은 효과는 더한다)
            b.BasicAttackWavePercent = 0f;
            b.HeavyIceShardCount = 0;
            b.HeavyIceShardPercent = 0f;
            b.SkillCooldownReductionPercent = b.HeavyRangePercent = b.ExtraHurtInvulnerable = b.DashPiercePercent = 0f;
            b.ExtraDashCharges = 0;
            b.HeavyDamagePercent = b.HeavyChargeSpeedPercent = b.HeavyFullCritDamagePercent = b.HeavyShockwavePercent = b.HeavyShockwaveRadius = b.HeavyChargeGuardPercent = b.HeavyMirrorPercent = 0f;
            b.HeavyFullCrit = false;
            foreach (var item in Orbit.ActiveItems())
            {
                switch (item.special)
                {
                    case ItemSpecial.SkillCooldown:
                        b.SkillCooldownReductionPercent += item.specialValue;
                        break;
                    case ItemSpecial.HeavyRange:
                        b.HeavyRangePercent += item.specialValue;
                        break;
                    case ItemSpecial.HurtInvulnerable:
                        b.ExtraHurtInvulnerable += item.specialValue;
                        break;
                    case ItemSpecial.DashPierce:
                        b.ExtraDashCharges = Mathf.Max(b.ExtraDashCharges, Mathf.Max(1, item.specialCount));
                        b.DashPiercePercent += item.specialValue;
                        break;
                    case ItemSpecial.BasicAttackWave:
                        b.BasicAttackWavePercent += item.specialValue;
                        break;
                    case ItemSpecial.HeavyIceShards:
                        b.HeavyIceShardCount = Mathf.Max(b.HeavyIceShardCount, Mathf.Max(1, item.specialCount));
                        b.HeavyIceShardPercent += item.specialValue;
                        break;
                    // 12/8 강공격 강화 아이템
                    case ItemSpecial.HeavyDamage: b.HeavyDamagePercent += item.specialValue; break;
                    case ItemSpecial.HeavyChargeSpeed: b.HeavyChargeSpeedPercent += item.specialValue; break;
                    case ItemSpecial.HeavyFullCrit:
                        b.HeavyFullCrit = true;
                        b.HeavyFullCritDamagePercent += item.specialValue;
                        break;
                    case ItemSpecial.HeavyShockwave:
                        b.HeavyShockwavePercent += item.specialValue;
                        b.HeavyShockwaveRadius = Mathf.Max(b.HeavyShockwaveRadius, item.specialValue2);
                        break;
                    case ItemSpecial.HeavyChargeGuard: b.HeavyChargeGuardPercent += item.specialValue; break;
                    case ItemSpecial.HeavyMirror: b.HeavyMirrorPercent += item.specialValue; break;
                }
            }
            if (meta)
            {
                b.SkillCooldownReductionPercent += AstralKin.Shared.RunModifiers.SkillCooldownPercent;
                b.ExtraDashCharges += AstralKin.Shared.RunModifiers.ExtraDashCharges;
                b.ExtraHurtInvulnerable += AstralKin.Shared.RunModifiers.HurtInvulnerable;
            }
            // 줄기 일반 시너지 (12/8 NK): 줄기에 아이템이 2개 이상이면 그 줄기 시너지가 켜진다 (특수 시너지와 따로)
            SpokeSynergies.Apply(Orbit, b, motor.Config != null ? motor.Config.maxHealth : 100f);
            if (effects != null) effects.Rebuild(Orbit.ActiveItems());
            if (synergy != null) synergy.Rebuild(Orbit);
        }
    }
}
