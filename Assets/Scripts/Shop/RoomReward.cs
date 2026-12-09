using AstralKin.Inventory;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 방을 깨면 보상 상자를 놓는다. 방(Room) 프리팹에 같이 붙인다.
    /// 12/3 최종 기획서 4장 "방 보상 상자": 전투 형식의 방은 깨면 항상 상자가 나온다. 상점과 진화의 방에서는 나오지 않는다.
    /// - 전투 방 (시작 방 포함): 12/8 NK "일반 전투맵에서 전투 클리어 후 보물상자가 나오지 않게"로 상자를 놓지 않는다 (CombatChest = false).
    ///   아이템은 보물상자 방·엘리트·보스·상점에서 얻는다. 재화는 적이 떨어뜨린다.
    /// - 보물상자 방: 들어가자마자(적이 없어서 바로 클리어) 상자. 전투 방 상자보다 등급 확률이 좋고 보스보다 낮다. 재화도 나온다 (질답지 7-6).
    /// - 엘리트 방: 아이템 3개 중 1개 고르기 (질답지 4-3, Q23).
    /// - 보스 방: 고등급 확률이 높은 아이템 3개 중 1개 고르기 (질답지 4-3 "보스 = 고등급 선택지 + 재화". 재화는 보스가 떨어뜨린다).
    /// 상자는 네트워크 오브젝트가 아니다. 모든 PC가 각자 자기 몫 상자를 같은 자리에 만들고, 열면 자기 플레이어만 받는다 (질답지 9-5 "각자 드랍").
    /// 상자 조각(Q3: 조각을 모아야 상자가 나옴, 무피격 보너스)은 12/3 NK 결정 "방마다 항상 상자"로 없앴다.
    /// 엘리트·보스 보상은 3개 중 1개 고르기로 확정했다 (NK 12/3). TEMP: 재화 양·자리는 기획서에 없어서 임시값.
    /// 판을 끝내는 보스(블랙홀, 또는 열린 마지막 맵의 보스)를 깨면 보상 상자를 놓지 않고, 아직 열지 않은 상자도 치운다 (12/9 NK 버그:
    /// 최종 보스 보상 카드가 마을까지 남아서 마을에서 골라졌다). 판이 끝나면 마을에서 모든 것이 처음으로 돌아가서 그 보상은 쓸 데가 없다.
    /// 판의 보상은 결과 화면의 별빛이다.
    /// </summary>
    [RequireComponent(typeof(Room))]
    public class RoomReward : MonoBehaviour
    {
        public enum Kind : byte { None, Combat, Treasure, Elite, Boss }

        [SerializeField] Kind kind = Kind.Combat;
        [Tooltip("보물 상자에서 나오는 재화 (최소·최대). TEMP")]
        [SerializeField] Vector2Int treasureCurrency = new Vector2Int(8, 14);
        [Tooltip("상자가 놓이는 자리 (방 가운데 기준 유닛)")]
        [SerializeField] Vector2 offset = Vector2.zero;
        [SerializeField] RewardChest chestPrefab;

        Room room;
        bool spawned;
        RewardChest chest;

        void Awake() => room = GetComponent<Room>();

        void OnEnable()
        {
            if (room != null) room.Cleared += OnCleared;
            AstralKin.Map.RunDirector.RunCleared += OnRunOver;
            AstralKin.Map.RunDirector.RunEnded += OnRunOver;
        }

        void OnDisable()
        {
            if (room != null) room.Cleared -= OnCleared;
            AstralKin.Map.RunDirector.RunCleared -= OnRunOver;
            AstralKin.Map.RunDirector.RunEnded -= OnRunOver;
        }

        /// <summary>판이 끝났을 때 (모든 PC): 아직 열지 않은 상자를 치운다. 고르는 중이던 카드도 닫힌다.</summary>
        void OnRunOver(AstralKin.Map.RunDirector run)
        {
            if (chest != null) chest.Discard();
            chest = null;
        }

        /// <summary>판이 끝났는지 (최종 보스를 깬 뒤). 방장 PC에서는 보스 방의 Cleared가 RunDirector보다 먼저 와서 아직 false다 (그때는 OnRunOver가 치운다).</summary>
        static bool RunOver
        {
            get
            {
                var run = AstralKin.Map.RunDirector.Instance;
                return run != null && run.CurrentPhase == AstralKin.Map.RunDirector.Phase.RunCleared;
            }
        }

        /// <summary>일반 전투 방을 깨면 상자를 놓을지. 12/8 NK: 놓지 않는다. 다시 켜려면 true.</summary>
        public static bool CombatChest = false;

        void OnCleared(Room r)
        {
            if (spawned || kind == Kind.None || chestPrefab == null) return;
            if (kind == Kind.Combat && !CombatChest) return;
            if (room.Peaceful) return; // 싸움 없는 방 (FlagPeaceful): 적도 보상도 없다
            if (RunOver) return; // 판을 끝내는 보스를 깼다 (참가자 PC에서는 판 클리어 소식이 방 클리어보다 먼저 올 수 있다)
            spawned = true;
            string label = string.IsNullOrEmpty(room.DisplayName) ? room.name : room.DisplayName;
            chest = Instantiate(chestPrefab, FreeSpot(room.Center + offset), Quaternion.identity, transform);
            switch (kind)
            {
                case Kind.Combat: chest.Setup(RewardChest.Mode.Item, DropSource.Chest, 0, 0, "상자"); break;
                case Kind.Treasure: chest.Setup(RewardChest.Mode.Item, DropSource.Treasure, treasureCurrency.x, treasureCurrency.y, "보물 상자"); break;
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
