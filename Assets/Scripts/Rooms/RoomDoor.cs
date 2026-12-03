using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방의 문. 싸우는 동안 닫혀 있고, 방을 클리어하면 열린다.
    /// 열린 문에 이 PC의 플레이어가 닿으면 Entered가 불린다. 다음 방으로 넘어가는 것은 RunDirector(노드 지도)가 정한다.
    ///
    /// 층 배치(테스트 기획, 세피리아 방식)에서는 벽이 뚫린 자리에 놓인다. 닫혀 있으면 문이 길을 막고, 열리면 걸어서 옆방으로 건너간다.
    /// 보스 방으로 가는 문은 RunDirector가 크기와 색을 바꿔 눈에 띄게 한다 (Q20, SetLook).
    /// </summary>
    public class RoomDoor : MonoBehaviour
    {
        [SerializeField] SpriteRenderer spriteRenderer;
        [SerializeField] Sprite closedSprite;
        [SerializeField] Sprite openSprite;
        [Tooltip("플레이어가 이 거리 안에 오면 문에 들어간 것으로 본다 (유닛)")]
        [SerializeField] float enterRadius = 0.6f;
        [Tooltip("이 거리 안이면 '문 앞에 모였다'로 센다 (유닛). 여럿이 문 앞에 나란히 설 수 있게 enterRadius보다 넓다.")]
        [SerializeField] float gatherRadius = 2.5f;

        public Room Room { get; set; }
        /// <summary>방의 어느 벽에 난 문인지.</summary>
        public Room.Side Side { get; set; }
        public bool IsOpen { get; private set; }
        /// <summary>이 PC의 플레이어가 지금 열린 문 앞(gatherRadius 안)에 있는지. 노드 지도가 "모두 문 앞에 모였나"를 셀 때 쓴다.</summary>
        public bool LocalPlayerAtDoor { get; private set; }

        /// <summary>열린 문에 플레이어가 들어갔을 때.</summary>
        public event Action<RoomDoor> Entered;

        bool playerInside;
        BoxCollider2D blocker;
        Vector3 baseScale = Vector3.one;
        Vector2 blockBaseSize;
        Color lookA = Color.white, lookB = Color.white;
        bool hasLook;

        /// <summary>층 배치에서 이 방의 몇 번째 문인지 (층 배치 문이 아니면 -1).</summary>
        public int FloorDoorIndex { get; private set; } = -1;
        /// <summary>문 너머 방 종류 (Map.NodeType 값, 없으면 Room.NoTag).</summary>
        public byte Tag { get; private set; } = Room.NoTag;

        void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        public void SetOpen(bool open)
        {
            IsOpen = open;
            if (spriteRenderer != null) spriteRenderer.sprite = open ? openSprite : closedSprite;
            if (blocker != null) blocker.enabled = !open;
        }

        /// <summary>층 배치 문으로 쓴다: 닫혀 있을 때 길을 막는 충돌체를 붙인다 (blockSize는 문 기준 가로·세로 유닛).</summary>
        public void SetupFloorDoor(int index, byte tag, Vector2 blockSize)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            FloorDoorIndex = index;
            Tag = tag;
            baseScale = transform.localScale;
            if (blocker == null) blocker = gameObject.AddComponent<BoxCollider2D>();
            blockBaseSize = blockSize;
            blocker.size = blockSize;
            blocker.enabled = !IsOpen;
        }

        HiddenWall hiddenWall;
        /// <summary>히든 맵으로 가는 숨겨진 벽으로 길을 막고 있는지 (열리기 전).</summary>
        public bool IsHiddenWall => hiddenWall != null && hiddenWall.Active;

        /// <summary>히든 맵으로 가는 문을 숨겨진 벽으로 보이게 하거나(열리기 전) 보통 문으로 되돌린다. Room이 부른다.</summary>
        public void SetHiddenWall(bool on, int kind)
        {
            if (!on && hiddenWall == null) return;
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (hiddenWall == null) hiddenWall = gameObject.AddComponent<HiddenWall>();
            hiddenWall.Apply(spriteRenderer, on, kind);
        }

        /// <summary>문을 눈에 띄게 한다: 크기 배율과 두 색 사이를 천천히 오가는 색 (보스 방 입구용).</summary>
        public void SetLook(float scale, Color a, Color b)
        {
            transform.localScale = baseScale * scale;
            // 충돌체는 문과 같이 커지지 않게 되돌린다
            if (blocker != null && scale > 0f) blocker.size = blockBaseSize / scale;
            lookA = a;
            lookB = b;
            hasLook = true;
        }

        void Update()
        {
            if (hasLook && spriteRenderer != null)
                spriteRenderer.color = Color.Lerp(lookA, lookB, Mathf.PingPong(Time.unscaledTime * 1.5f, 1f));
            var player = PlayerMotor.Local;
            float dist = player != null && IsOpen ? DistanceTo(player) : float.MaxValue;
            bool inside = dist <= enterRadius;
            LocalPlayerAtDoor = dist <= gatherRadius;
            if (inside && !playerInside)
            {
                Entered?.Invoke(this);
            }
            playerInside = inside;
        }

        /// <summary>
        /// 플레이어 몸(충돌체)에서 문까지 가장 가까운 거리. 문은 벽 속에 있어서 발 위치로 재면 닿지 않는다.
        /// </summary>
        float DistanceTo(PlayerMotor player)
        {
            Vector2 door = transform.position;
            var col = player.GetComponent<Collider2D>();
            Vector2 nearest = col != null && col.enabled ? col.ClosestPoint(door) : (Vector2)player.transform.position;
            return Vector2.Distance(nearest, door);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, enterRadius);
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, gatherRadius);
        }
    }
}
