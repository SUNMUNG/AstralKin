using System;
using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 플레이어 한 명의 인벤토리: 궤도(효과가 적용됨)와 보관함(효과 없음).
    /// - 아이템을 얻으면(Acquire) 넣을 칸이 있을 때는 "어디에 넣을지"를 기다리고(Pending), 없으면 바로 보관함으로 간다.
    /// - 보관함 아이템은 분해(재화)하거나, 발밑에 내려놓아 동료에게 줄 수 있다 (바닥 아이템은 SH의 WorldItem).
    /// - 바닥 아이템을 주우면(WorldItem.LocalPickedUp) 새로 얻은 아이템으로 들어온다.
    /// - 궤도에서 빼는 것은 상점에서만: 상점(SH)이 TryRemoveToStash를 부른다 (값과 횟수 제한은 상점 쪽).
    /// - 6축 효과는 바뀔 때마다 PlayerMotor.Bonuses에 넣는다.
    /// 인벤토리는 그 플레이어를 조종하는 PC에만 있다 (다른 사람의 인벤토리는 보이지 않는다).
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        /// <summary>이 PC에서 조종하는 플레이어의 인벤토리.</summary>
        public static PlayerInventory Local => PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerInventory>() : null;

        [SerializeField] ItemDatabase database;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerForm form;
        [SerializeField] PlayerNetwork network;

        readonly List<ItemData> stash = new List<ItemData>();
        readonly Queue<ItemData> pending = new Queue<ItemData>();

        public ItemDatabase Database => database;
        public OrbitConfig Config => database != null ? database.config : null;
        public OrbitInventory Orbit { get; } = new OrbitInventory();
        public IReadOnlyList<ItemData> Stash => stash;

        /// <summary>얻었지만 아직 어디에 넣을지 정하지 않은 아이템 (없으면 null). 화면이 이걸 보고 "칸 고르기"를 띄운다.</summary>
        public ItemData Pending => pending.Count > 0 ? pending.Peek() : null;
        public int PendingCount => pending.Count;

        /// <summary>궤도·보관함·대기 중 아이템이 바뀌었을 때.</summary>
        public event Action Changed;
        /// <summary>아이템을 얻었을 때 (아이템, 바로 보관함으로 갔는지).</summary>
        public event Action<ItemData, bool> Acquired;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (form == null) form = GetComponent<PlayerForm>();
            if (network == null) network = GetComponent<PlayerNetwork>();
            if (database != null) ItemDrops.Database = database;
            Orbit.Changed += OnOrbitChanged;
            if (form != null) form.FormChanged += OnFormChanged;
            if (network != null) network.RunReset += ResetRun;
            WorldItem.LocalPickedUp += OnWorldItemPickedUp;
        }

        void Start()
        {
            if (form != null) Orbit.SetUnlocked(form.UnlockedOrbit);
            Recalculate();
        }

        void OnDestroy()
        {
            if (form != null) form.FormChanged -= OnFormChanged;
            if (network != null) network.RunReset -= ResetRun;
            WorldItem.LocalPickedUp -= OnWorldItemPickedUp;
        }

        /// <summary>이 PC의 플레이어가 바닥 아이템을 주웠을 때 (SH의 WorldItem이 알려 준다).</summary>
        void OnWorldItemPickedUp(string itemId)
        {
            if (Local != this) return; // 이 PC가 조종하는 플레이어만 받는다
            var item = database != null ? database.Find(itemId) : null;
            if (item == null)
            {
                Debug.LogWarning($"[PlayerInventory] 아이템 목록에 없는 id라 받지 못했습니다: {itemId}");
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

        /// <summary>아이템을 얻는다. 넣을 칸이 없으면 바로 보관함으로 간다.</summary>
        public void Acquire(ItemData item)
        {
            if (item == null) return;
            bool toStash = !Orbit.HasRoomFor(item);
            if (toStash) stash.Add(item);
            else pending.Enqueue(item);
            Acquired?.Invoke(item, toStash);
            Changed?.Invoke();
        }

        /// <summary>대기 중인 아이템을 고른 칸에 넣는다.</summary>
        public bool PlacePending(OrbitRing ring, int spoke)
        {
            var item = Pending;
            if (item == null || !Orbit.CanPlace(item, ring, spoke)) return false;
            pending.Dequeue();
            Orbit.Place(item, ring, spoke);
            return true;
        }

        /// <summary>대기 중인 아이템을 궤도에 넣지 않고 보관함으로 보낸다.</summary>
        public void SendPendingToStash()
        {
            if (pending.Count == 0) return;
            stash.Add(pending.Dequeue());
            Changed?.Invoke();
        }

        // ---- 보관함 ----

        /// <summary>
        /// 보관함 아이템을 궤도의 고른 칸에 넣는다.
        /// TEMP: 기획서에는 보관함에서 궤도로 옮기는 규칙이 없다. 고리가 열린 뒤에 넣을 수 있게 임시로 허용했다.
        /// </summary>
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

        // ---- 상점 전용 ----

        /// <summary>
        /// 상점 전용: 궤도의 아이템을 빼서 보관함으로 옮긴다. 값을 받는 것과 횟수 제한은 상점(SH)이 한다.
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
            pending.Clear();
            Orbit.Clear();
            if (form != null) Orbit.SetUnlocked(form.UnlockedOrbit);
            Changed?.Invoke();
        }

        // ---- 6축 효과 ----

        /// <summary>한 축의 현재 효과 (%).</summary>
        public float AxisPercent(OrbitAxis axis)
        {
            float sum = Orbit.AxisValueSum(axis, form != null ? form.Character : null);
            return Config != null ? Config.AxisPercent(axis, sum) : sum;
        }

        void Recalculate()
        {
            if (motor == null) return;
            var b = motor.Bonuses;
            b.DamagePercent = AxisPercent(OrbitAxis.Attack);
            b.CritChancePercent = AxisPercent(OrbitAxis.Crit);
            b.MoveSpeedPercent = AxisPercent(OrbitAxis.Speed);
            b.DamageReductionPercent = Mathf.Min(AxisPercent(OrbitAxis.Defense), Config != null ? Config.maxDefensePercent : 60f);
            b.LifestealPercent = AxisPercent(OrbitAxis.Lifesteal);
            b.Luck = AxisPercent(OrbitAxis.Luck);
            b.CritMultiplier = Config != null ? Config.critMultiplier : 1.5f;
        }
    }
}
