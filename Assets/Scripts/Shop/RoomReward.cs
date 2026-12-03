using AstralKin.Inventory;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 방을 깨면 보상 상자를 놓는다. 방(Room) 프리팹에 같이 붙인다.
    /// - 전투 방: 상자 조각을 준다. 조각이 다 모이면 상자가 확정으로 나온다 (테스트 기획 Q3, 16-3: 4조각, 깨면 +1, 맞지 않고 깨면 +1 더).
    ///   층 배치가 아닌 예전 방식의 방에서도 같은 규칙을 쓴다.
    /// - 보물의 방: 들어가자마자(적이 없어서 바로 클리어) 상자. 아이템 + 재화 (질답지 7-6 "보물 방에서 재화").
    /// - 엘리트 방: 아이템 3개 중 1개 고르기 (질답지 4-3) + 조각 2개 (16-3).
    /// - 보스 방: 고등급 아이템 3개 중 1개 고르기 (질답지 4-3 "보스 = 고등급 선택지 + 재화". 재화는 보스가 떨어뜨린다).
    /// 상자는 네트워크 오브젝트가 아니다. 모든 PC가 각자 자기 몫 상자를 같은 자리에 만들고, 열면 자기 플레이어만 받는다 (질답지 9-5 "각자 드랍").
    /// 조각도 PC마다 따로 세서, 전투 방 상자는 조각을 다 모은 사람의 PC에만 생긴다.
    /// TEMP: 재화 양·자리는 기획서에 없어서 임시값.
    /// </summary>
    [RequireComponent(typeof(Room))]
    public class RoomReward : MonoBehaviour
    {
        public enum Kind : byte { None, Combat, Treasure, Elite, Boss }

        [SerializeField] Kind kind = Kind.Combat;
        [Tooltip("전투 방을 깨면 받는 상자 조각 (16-3)")]
        [SerializeField] int combatPieces = 1;
        [Tooltip("맞지 않고 깨면 더 받는 조각 (16-3)")]
        [SerializeField] int noHitPieces = 1;
        [Tooltip("엘리트 방을 깨면 받는 조각 (16-3)")]
        [SerializeField] int elitePieces = 2;
        [Tooltip("보물 상자에서 나오는 재화 (최소·최대). TEMP")]
        [SerializeField] Vector2Int treasureCurrency = new Vector2Int(8, 14);
        [Tooltip("상자가 놓이는 자리 (방 가운데 기준 유닛)")]
        [SerializeField] Vector2 offset = Vector2.zero;
        [SerializeField] RewardChest chestPrefab;

        Room room;
        bool spawned;
        bool hitThisFight;
        PlayerHealth watched;

        void Awake() => room = GetComponent<Room>();

        void OnEnable()
        {
            if (room == null) return;
            room.Cleared += OnCleared;
            room.FightStarted += OnFightStarted;
        }

        void OnDisable()
        {
            if (room != null)
            {
                room.Cleared -= OnCleared;
                room.FightStarted -= OnFightStarted;
            }
            Unwatch();
        }

        /// <summary>싸움이 시작되면 이 PC의 플레이어가 맞는지 지켜본다 (맞지 않고 깨면 조각을 더 받는다).</summary>
        void OnFightStarted(Room r)
        {
            hitThisFight = false;
            Unwatch();
            var me = PlayerNetwork.LocalPlayer;
            watched = me != null ? me.Health : null;
            if (watched != null) watched.Hurt += OnHurt;
        }

        void OnHurt(float amount)
        {
            if (amount > 0f) hitThisFight = true;
        }

        void Unwatch()
        {
            if (watched != null) watched.Hurt -= OnHurt;
            watched = null;
        }

        void OnCleared(Room r)
        {
            if (spawned || kind == Kind.None || chestPrefab == null) return;
            if (room.Peaceful) return; // 시작 방 (층 배치): 적도 보상도 없다
            spawned = true;
            bool watching = watched != null;
            Unwatch();
            string label = string.IsNullOrEmpty(room.DisplayName) ? room.name : room.DisplayName;
            // 상자 조각 (Q3): 전투 방과 엘리트 방. 싸움이 있었던 방만 (시험용 치트로 깬 방도 싸움으로 친다)
            int pieceChests = 0;
            if (kind == Kind.Combat || kind == Kind.Elite)
            {
                bool noHit = kind == Kind.Combat && watching && !hitThisFight;
                int pieces = kind == Kind.Elite ? elitePieces : combatPieces + (noHit ? noHitPieces : 0);
                pieceChests = ChestPieces.Add(pieces, noHit);
                Debug.Log($"[RoomReward] {label} 상자 조각 +{ChestPieces.LastGain}{(noHit ? " (맞지 않음)" : "")} -> {ChestPieces.Amount}/{ChestPieces.Needed}, 상자 {pieceChests}개");
            }
            if (kind == Kind.Combat && pieceChests <= 0) return;
            if (kind == Kind.Elite && pieceChests > 0)
            {
                var extra = Instantiate(chestPrefab, FreeSpot(room.Center + offset + new Vector2(1.6f, 0f)), Quaternion.identity, transform);
                extra.Setup(RewardChest.Mode.Item, DropSource.Chest, 0, 0, "상자");
            }
            var chest = Instantiate(chestPrefab, FreeSpot(room.Center + offset), Quaternion.identity, transform);
            switch (kind)
            {
                case Kind.Combat: chest.Setup(RewardChest.Mode.Item, DropSource.Chest, 0, 0, "상자"); break;
                case Kind.Treasure: chest.Setup(RewardChest.Mode.Item, DropSource.Chest, treasureCurrency.x, treasureCurrency.y, "보물 상자"); break;
                case Kind.Elite: chest.Setup(RewardChest.Mode.Choice, DropSource.Chest, 0, 0, "엘리트 보상"); break;
                case Kind.Boss: chest.Setup(RewardChest.Mode.Choice, DropSource.Boss, 0, 0, "보스 보상"); break;
            }
            Debug.Log($"[RoomReward] {label} 상자 놓음 ({kind})");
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
