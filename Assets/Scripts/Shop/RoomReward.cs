using AstralKin.Inventory;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 방을 깨면 보상 상자를 놓는다. 방(Room) 프리팹에 같이 붙인다.
    /// - 전투 방: 일정 확률로 작은 상자 (질답지 5-7 "상자가 스테이지 통틀어서 꽤 많이 나오게").
    /// - 보물의 방: 들어가자마자(적이 없어서 바로 클리어) 상자. 아이템 + 재화 (질답지 7-6 "보물 방에서 재화").
    /// - 엘리트 방: 아이템 3개 중 1개 고르기 (질답지 4-3).
    /// - 보스 방: 고등급 아이템 3개 중 1개 고르기 (질답지 4-3 "보스 = 고등급 선택지 + 재화". 재화는 보스가 떨어뜨린다).
    /// 상자는 네트워크 오브젝트가 아니다. 모든 PC가 각자 자기 몫 상자를 같은 자리에 만들고, 열면 자기 플레이어만 받는다 (질답지 9-5 "각자 드랍").
    /// 전투 방에 상자가 나올지는 방의 네트워크 id로 정해서 모든 PC에서 같은 답이 나온다.
    /// TEMP: 확률·재화 양·자리는 기획서에 없어서 임시값.
    /// </summary>
    [RequireComponent(typeof(Room))]
    public class RoomReward : MonoBehaviour
    {
        public enum Kind : byte { None, Combat, Treasure, Elite, Boss }

        [SerializeField] Kind kind = Kind.Combat;
        [Tooltip("전투 방에서 상자가 나올 확률 (0~1). TEMP")]
        [Range(0f, 1f)] [SerializeField] float combatChestChance = 0.25f;
        [Tooltip("보물 상자에서 나오는 재화 (최소·최대). TEMP")]
        [SerializeField] Vector2Int treasureCurrency = new Vector2Int(8, 14);
        [Tooltip("상자가 놓이는 자리 (방 가운데 기준 유닛)")]
        [SerializeField] Vector2 offset = Vector2.zero;
        [SerializeField] RewardChest chestPrefab;

        Room room;
        bool spawned;

        void Awake() => room = GetComponent<Room>();
        void OnEnable() { if (room != null) room.Cleared += OnCleared; }
        void OnDisable() { if (room != null) room.Cleared -= OnCleared; }

        void OnCleared(Room r)
        {
            if (spawned || kind == Kind.None || chestPrefab == null) return;
            if (room.Peaceful) return; // 시작 방 (층 배치): 적도 보상도 없다
            spawned = true;
            if (kind == Kind.Combat)
            {
                // 모든 PC가 같은 답을 내도록 방의 네트워크 id(없으면 자리)로 정한다.
                ulong key = room.IsSpawned ? room.NetworkObjectId : (ulong)(Mathf.RoundToInt(room.Center.x * 31f + room.Center.y * 17f) & 0x7fffffff);
                if (Hash01(key) >= combatChestChance) return;
            }
            var chest = Instantiate(chestPrefab, FreeSpot(room.Center + offset), Quaternion.identity, transform);
            switch (kind)
            {
                case Kind.Combat: chest.Setup(RewardChest.Mode.Item, DropSource.Chest, 0, 0, "상자"); break;
                case Kind.Treasure: chest.Setup(RewardChest.Mode.Item, DropSource.Chest, treasureCurrency.x, treasureCurrency.y, "보물 상자"); break;
                case Kind.Elite: chest.Setup(RewardChest.Mode.Choice, DropSource.Chest, 0, 0, "엘리트 보상"); break;
                case Kind.Boss: chest.Setup(RewardChest.Mode.Choice, DropSource.Boss, 0, 0, "보스 보상"); break;
            }
            Debug.Log($"[RoomReward] {room.DisplayName} 상자 놓음 ({kind})");
        }

        /// <summary>정수 하나를 0~1 사이 값으로 고르게 섞는다 (모든 PC에서 같은 값).</summary>
        static double Hash01(ulong x)
        {
            unchecked
            {
                x += 0x9E3779B97F4A7C15UL;
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
                x ^= x >> 31;
            }
            return (x >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>장애물 위면 가까운 빈자리를 찾는다 (방 가운데에 장애물이 있는 배치).</summary>
        Vector2 FreeSpot(Vector2 at)
        {
            if (!room.InsideObstacle(at, 0.6f)) return at;
            for (int r = 1; r <= 8; r++)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (!room.InsideObstacle(p, 0.6f)) return p;
                }
            return at;
        }
    }
}
