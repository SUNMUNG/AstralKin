using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>아이템이 어디서 나왔는지. 나오는 등급의 확률이 다르다.</summary>
    public enum DropSource
    {
        /// <summary>전투 방 상자 (상점 진열과 뽑기도 이 확률을 쓴다)</summary>
        Chest,
        /// <summary>보스</summary>
        Boss,
        /// <summary>보물상자 방의 상자: 전투 방 상자보다 좋고 보스보다 낮다 (12/3 최종 기획서 4장)</summary>
        Treasure
    }

    /// <summary>게임에 있는 모든 아이템 목록. 아이템은 id(에셋 파일 이름)로 찾는다.</summary>
    [CreateAssetMenu(menuName = "AstralKin/Item Database", fileName = "ItemDatabase")]
    public class ItemDatabase : ScriptableObject
    {
        public OrbitConfig config;
        public List<ItemData> items = new List<ItemData>();

        public int IndexOf(ItemData item) => item == null ? -1 : items.IndexOf(item);

        public ItemData ItemAt(int index) => index >= 0 && index < items.Count ? items[index] : null;

        /// <summary>id(에셋 파일 이름)로 아이템을 찾는다. 없으면 null.</summary>
        public ItemData Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var it in items) if (it != null && it.Id == id) return it;
            return null;
        }

        /// <summary>드랍할 아이템 하나를 뽑는다. 뽑을 아이템이 없으면 null.</summary>
        public ItemData Roll(DropSource source)
        {
            if (items.Count == 0) return null;
            // 상자는 맵이 오를수록 높은 등급이 잘 나온다 (테스트 기획 16-3). 보물상자 방 상자는 상자와 보스 사이
            float[] weights = config != null ? config.WeightsFor(source, ItemDrops.Map) : null;

            // 1) 등급을 가중치로 뽑는다 (그 등급 아이템이 없으면 가중치 0으로 본다)
            float total = 0f;
            var gradeWeight = new float[4];
            for (int g = 0; g < 4; g++)
            {
                bool any = false;
                foreach (var it in items) if (Droppable(it) && (int)it.grade == g) { any = true; break; }
                gradeWeight[g] = any ? (weights != null && g < weights.Length ? Mathf.Max(0f, weights[g]) : 1f) : 0f;
                total += gradeWeight[g];
            }
            int grade = 0;
            if (total > 0f)
            {
                float roll = Random.value * total;
                for (int g = 0; g < 4; g++)
                {
                    roll -= gradeWeight[g];
                    if (roll <= 0f && gradeWeight[g] > 0f) { grade = g; break; }
                    if (g == 3) grade = LastNonZero(gradeWeight);
                }
            }

            // 1-2) 행운(Q15)과 아이템(토끼 방울): 확률로 한 등급 위. 이 보상에서 나올 수 있는 등급(가중치 > 0)으로만 올린다
            float up = ItemDrops.GradeUpChance != null ? ItemDrops.GradeUpChance() : 0f;
            if (up > 0f && Random.value * 100f < up)
            {
                for (int g = grade + 1; g < 4; g++)
                    if (gradeWeight[g] > 0f)
                    {
                        Debug.Log($"[ItemDrops] 등급 상승 (확률 {up:0.#}%): {(ItemGrade)grade} → {(ItemGrade)g}");
                        grade = g;
                        break;
                    }
            }

            // 2) 그 등급 안에서 뽑는다. 와일드(직업 전용 인장)는 12/8 NK "드랍률 매우 낮게"로 WildcardWeight만큼만 나온다
            var pool = new List<ItemData>();
            // 목록에 같은 아이템이 두 번 들어 있어도(예: 검술교본·고드름) 한 번으로 센다
            foreach (var it in items) if (Droppable(it) && (int)it.grade == grade && !pool.Contains(it)) pool.Add(it);
            if (pool.Count == 0) foreach (var it in items) if (Droppable(it) && !pool.Contains(it)) pool.Add(it);
            return PickWeighted(pool);
        }

        /// <summary>TEMP (12/8 NK): 와일드(classOnly 인장) 아이템이 같은 등급의 다른 아이템보다 나오는 비율. 0.1 = 10분의 1.</summary>
        public const float WildcardWeight = 0.1f;

        static ItemData PickWeighted(List<ItemData> pool)
        {
            if (pool.Count == 0) return null;
            float total = 0f;
            foreach (var it in pool) total += it.classOnly ? WildcardWeight : 1f;
            float roll = Random.value * total;
            foreach (var it in pool)
            {
                roll -= it.classOnly ? WildcardWeight : 1f;
                if (roll <= 0f) return it;
            }
            return pool[pool.Count - 1];
        }

        /// <summary>
        /// 무작위 드랍(상자, 보스, 상점 진열)에 나올 수 있는 아이템인지.
        /// TEMP: 진화의 돌은 거점에서 히든 진화를 해금해야 나오기 시작한다 (기획서 9단계). 해금이 아직 없어서 무작위 드랍에서는 뺀다.
        /// 아직 사지 않은 아이템 묶음(영구 해금, Q26)에 든 아이템도 나오지 않는다.
        /// </summary>
        public static bool Droppable(ItemData it) =>
            it != null && it.kind != ItemKind.EvolutionStone && (ItemDrops.IsLocked == null || !ItemDrops.IsLocked(it));

        static int LastNonZero(float[] w)
        {
            for (int g = w.Length - 1; g >= 0; g--) if (w[g] > 0f) return g;
            return 0;
        }
    }

    /// <summary>
    /// 아이템을 주는 쪽(상자, 보스 — SH)이 부르는 입구.
    /// - 바닥에 떨어뜨리기 (각자 드랍): 방장이 `WorldItem.ServerSpawnForEachPlayer(ItemDrops.Roll(DropSource.Chest).Id, 위치)`.
    ///   주우면 인벤토리가 알아서 받는다 (WorldItem.LocalPickedUp).
    /// - 바로 주기 (예: 상점에서 산 아이템): `ItemDrops.GiveToLocalPlayer(DropSource.Chest)` 또는 `PlayerInventory.Local.Acquire(아이템)`.
    /// </summary>
    public static class ItemDrops
    {
        /// <summary>지금 쓰는 아이템 목록 (플레이어가 생길 때 들어온다).</summary>
        public static ItemDatabase Database;

        /// <summary>
        /// 뽑을 때 한 등급 위로 올릴 확률 (%)을 알려 주는 곳 (행운과 아이템 토끼 방울, ItemEffects가 채운다).
        /// TEMP: 이 PC 플레이어의 값을 쓴다. 방장이 뽑아 모두에게 주는 보상은 방장 값이 쓰인다.
        /// </summary>
        public static System.Func<float> GradeUpChance;

        /// <summary>
        /// 아직 해금하지 않아 무작위 드랍에 나오지 않는 아이템인지 알려 주는 곳 (영구 해금의 아이템 묶음, 메타 쪽이 채운다).
        /// TEMP: 이 PC의 세이브를 쓴다. 방장이 뽑아 모두에게 주는 보상은 방장의 해금을 따른다.
        /// </summary>
        public static System.Predicate<ItemData> IsLocked;

        /// <summary>지금 맵 번호 (1부터. 판 밖에서는 1). 상자 등급 확률이 맵마다 달라서 RunDirector가 알려 준다.</summary>
        public static int Map = 1;

        /// <summary>아이템 하나를 뽑는다 (주지는 않는다).</summary>
        public static ItemData Roll(DropSource source) => Database != null ? Database.Roll(source) : null;

        /// <summary>아이템 하나를 뽑아서 이 PC의 플레이어에게 준다. 준 아이템을 돌려준다 (없으면 null).</summary>
        public static ItemData GiveToLocalPlayer(DropSource source)
        {
            var inventory = PlayerInventory.Local;
            var item = Roll(source);
            if (inventory == null || item == null) return null;
            inventory.Acquire(item);
            return item;
        }
    }
}
