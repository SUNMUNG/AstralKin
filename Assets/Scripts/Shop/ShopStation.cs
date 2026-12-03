using System;
using System.Collections.Generic;
using AstralKin.Inventory;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 상점 주인 (상점 방에 놓이는 소품. 방 프리팹의 features로 모든 PC에 하나씩 생긴다. 네트워크 오브젝트가 아니다).
    /// 이 PC의 플레이어가 다가가면 상점 화면(ShopView)이 열린다. 닫은 뒤에는 한 번 멀어졌다 와야 다시 열린다.
    /// 상점은 사람마다 따로다: 놓인 아이템, 리롤·회복·빼기 횟수를 PC마다 따로 센다 (질답지 9-5 "각자"에 맞춤. TEMP: 기획서에 명시 없음).
    /// 파는 것 (질답지 7-3, 7-4, 7-5, 5-13): 아이템, 회복, 궤도에 박힌 아이템 빼기, 리롤, 팔기.
    /// 테스트 기획: 뽑기(Q24: 재화를 내면 등급이 랜덤인 아이템, 값이 뽑을 때마다 오름), 진화의 돌(Q11: 가끔 놓임),
    /// 떠돌이 상인(Q25: 깬 전투 방에 가끔 나타남. 물건 3개만 팔고, 일반 상점에 없는 신화 등급과 진화의 돌이 나올 수 있음).
    /// 아이템은 NK의 ItemDrops로 뽑고, 빼기는 NK의 PlayerInventory.TryRemoveToStash를 부른다.
    /// </summary>
    public class ShopStation : MonoBehaviour
    {
        [SerializeField] ShopConfig config;
        [Tooltip("이 거리(유닛) 안으로 들어오면 상점이 열린다")]
        [SerializeField] float openRadius = 1.1f;

        /// <summary>상점 화면 (UI 쪽이 켜질 때 넣는다). 열고 닫기만 한다.</summary>
        public static Action<ShopStation> OpenView;
        /// <summary>이 PC에 있는 상점 전부 (테스트 봇용).</summary>
        public static readonly List<ShopStation> All = new List<ShopStation>();

        readonly List<ItemData> stock = new List<ItemData>();
        bool stocked;
        bool waitLeave;

        public ShopConfig Config => config;
        public IReadOnlyList<ItemData> Stock => stock;
        public int Rerolls { get; private set; }
        public int HealsUsed { get; private set; }
        public int RemovesUsed { get; private set; }
        public bool Visited { get; private set; }
        /// <summary>떠돌이 상인인지 (물건만 판다: 리롤·회복·빼기·뽑기 없음).</summary>
        public bool IsMerchant { get; private set; }
        public int RerollCost => config != null ? config.RerollCost(Rerolls) : 0;
        public int GachaCost => config != null ? config.GachaCost(GachaState.Pulls) : 0;
        public bool CanHeal => config != null && !IsMerchant && HealsUsed < config.healLimit;
        public bool CanRemove => config != null && !IsMerchant && RemovesUsed < config.removeLimit;

        /// <summary>떠돌이 상인으로 바꾼다 (만든 직후, 물건을 놓기 전에 부른다).</summary>
        public void SetupMerchant()
        {
            IsMerchant = true;
            // TEMP: 상점 주인 그림을 보라색으로 물들여 구분한다. 떠돌이 상인 그림이 나오면 바꾼다.
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true)) sr.color = new Color32(0xC6, 0x83, 0xED, 255);
        }

        /// <summary>뭔가 바뀌었을 때 (화면 다시 그리기).</summary>
        public event Action Changed;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            bool near = Vector2.Distance(motor.transform.position, transform.position) <= openRadius;
            if (!near) { waitLeave = false; return; }
            if (waitLeave || motor.IsDowned || OpenView == null) return;
            waitLeave = true;
            EnsureStock();
            Visited = true;
            OpenView(this);
        }

        /// <summary>화면을 닫을 때 (화면이 부른다). 멀어졌다 와야 다시 열린다.</summary>
        public void Closed() => waitLeave = true;

        void EnsureStock()
        {
            if (stocked) return;
            stocked = true;
            Restock();
        }

        void Restock()
        {
            stock.Clear();
            if (config == null) return;
            // 선택지 해금 "상점 칸 +1"은 보통 상점에만 든다
            int count = IsMerchant ? config.merchantStock : config.stockCount + AstralKin.Shared.RunModifiers.ExtraShopSlots;
            // 특별한 칸: 떠돌이 상인은 칸마다 신화·진화의 돌을 굴리고, 일반 상점은 진화의 돌이 가끔 한 칸에 놓인다
            if (IsMerchant)
            {
                for (int i = 0; i < count; i++)
                {
                    float roll = UnityEngine.Random.value;
                    ItemData special = roll < config.merchantMythicChance ? RandomOf(it => it.grade == ItemGrade.Mythic && ItemDatabase.Droppable(it))
                        : roll < config.merchantMythicChance + config.merchantStoneChance ? Stone() : null;
                    if (special != null && !stock.Contains(special)) stock.Add(special);
                }
            }
            else if (UnityEngine.Random.value < config.stoneChance)
            {
                var stone = Stone();
                if (stone != null) stock.Add(stone);
            }
            for (int tries = 0; tries < count * 20 && stock.Count < count; tries++)
            {
                var it = ItemDrops.Roll(DropSource.Chest);
                if (it == null) break;
                if (it.grade > config.maxGradeForSale || stock.Contains(it)) continue;
                stock.Add(it);
            }
            Changed?.Invoke();
        }

        static ItemData Stone() => RandomOf(it => it.kind == ItemKind.EvolutionStone);

        static ItemData RandomOf(Predicate<ItemData> match)
        {
            var db = ItemDrops.Database;
            if (db == null) return null;
            var pool = new List<ItemData>();
            foreach (var it in db.items) if (it != null && match(it)) pool.Add(it);
            return pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : null;
        }

        // ---- 사고팔기. 성공하면 true ----

        public bool Buy(int index)
        {
            if (config == null || index < 0 || index >= stock.Count || stock[index] == null) return false;
            var inventory = PlayerInventory.Local;
            var item = stock[index];
            if (inventory == null || !RunCurrency.TrySpend(config.PriceOf(item))) return false;
            inventory.Acquire(item);
            stock[index] = null; // 팔린 자리
            Debug.Log($"[Shop] 샀음: {item.displayName} ({config.PriceOf(item)})");
            Changed?.Invoke();
            return true;
        }

        /// <summary>뽑기 (Q24): 재화를 내고 등급이 랜덤인 아이템 하나를 받는다. 나온 아이템을 돌려준다 (못 뽑으면 null).</summary>
        public ItemData Gacha()
        {
            var inventory = PlayerInventory.Local;
            if (config == null || IsMerchant || inventory == null || ItemDrops.Database == null) return null;
            int cost = GachaCost;
            if (!RunCurrency.TrySpend(cost)) return null;
            var item = ItemDrops.Roll(DropSource.Chest);
            if (item == null)
            {
                RunCurrency.Add(cost); // 나올 아이템이 없으면 돌려준다
                return null;
            }
            GachaState.CountPull();
            inventory.Acquire(item);
            Debug.Log($"[Shop] 뽑기 {GachaState.Pulls}번째 ({cost}): {item.displayName} ({item.grade}), 다음 값 {GachaCost}");
            Changed?.Invoke();
            return item;
        }

        public bool Reroll()
        {
            if (config == null || IsMerchant || !RunCurrency.TrySpend(RerollCost)) return false;
            Rerolls++;
            Restock();
            Debug.Log($"[Shop] 리롤 {Rerolls}번째, 다음 비용 {RerollCost}");
            return true;
        }

        public bool Heal()
        {
            if (!CanHeal) return false;
            var motor = PlayerMotor.Local;
            var hp = motor != null ? motor.GetComponent<PlayerHealth>() : null;
            if (hp == null || hp.IsDown || hp.Health >= hp.MaxHealth) return false;
            if (!RunCurrency.TrySpend(config.healPrice)) return false;
            HealsUsed++;
            hp.Heal(hp.MaxHealth * config.healFraction);
            Debug.Log($"[Shop] 회복 ({HealsUsed}/{config.healLimit})");
            Changed?.Invoke();
            return true;
        }

        public bool RemoveFromOrbit(OrbitRing ring, int spoke)
        {
            if (!CanRemove) return false;
            var inventory = PlayerInventory.Local;
            if (inventory == null || inventory.Orbit.Get(ring, spoke) == null) return false;
            if (!RunCurrency.TrySpend(config.removePrice)) return false;
            var item = inventory.Orbit.Get(ring, spoke);
            if (!inventory.TryRemoveToStash(ring, spoke))
            {
                RunCurrency.Add(config.removePrice); // 못 뺐으면 돌려준다
                return false;
            }
            RemovesUsed++;
            Debug.Log($"[Shop] 궤도에서 뺌: {item.displayName} ({RemovesUsed}/{config.removeLimit})");
            Changed?.Invoke();
            return true;
        }

        public int SellPrice(ItemData item) => config != null ? config.SellPriceOf(item) : 0;

        /// <summary>보관함 아이템을 판다. NK의 분해로 보관함에서 빼고(분해 값을 받음), 파는 값과의 차이를 더 준다.</summary>
        public bool Sell(int stashIndex)
        {
            var inventory = PlayerInventory.Local;
            if (inventory == null || stashIndex < 0 || stashIndex >= inventory.Stash.Count) return false;
            var item = inventory.Stash[stashIndex];
            int price = SellPrice(item);
            int got = inventory.Dismantle(stashIndex); // 보관함에서 빼고 분해 값을 준다
            if (price > got) RunCurrency.Add(price - got);
            Debug.Log($"[Shop] 팔았음: {item.displayName} ({Mathf.Max(price, got)})");
            Changed?.Invoke();
            return true;
        }
    }
}
