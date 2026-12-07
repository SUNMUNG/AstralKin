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
        [Tooltip("위쪽(North) 벽 문 그림. 아래·옆 그림이 없으면 이 그림을 문 방향대로 돌려서 쓴다.")]
        [SerializeField] Sprite closedSprite;
        [SerializeField] Sprite openSprite;
        [Tooltip("아래쪽(South) 벽 문 그림 (벽 윗면 + 바깥 아치). 비우면 위쪽 그림을 돌려서 쓴다.")]
        [SerializeField] Sprite southClosedSprite;
        [SerializeField] Sprite southOpenSprite;
        [Tooltip("오른쪽(East) 벽 문 그림. 왼쪽(West)은 이 그림을 좌우로 뒤집어 쓴다. 비우면 위쪽 그림을 돌려서 쓴다.")]
        [SerializeField] Sprite sideClosedSprite;
        [SerializeField] Sprite sideOpenSprite;
        [Tooltip("플레이어가 이 거리 안에 오면 문에 들어간 것으로 본다 (유닛)")]
        [SerializeField] float enterRadius = 0.6f;
        [Tooltip("이 거리 안이면 '문 앞에 모였다'로 센다 (유닛). 여럿이 문 앞에 나란히 설 수 있게 enterRadius보다 넓다.")]
        [SerializeField] float gatherRadius = 2.5f;

        public Room Room { get; set; }
        Room.Side side;
        /// <summary>방의 어느 벽에 난 문인지. Room이 문을 돌려 놓은 뒤 정한다. 정하면 그 방향의 그림으로 바꾼다.</summary>
        public Room.Side Side
        {
            get => side;
            set { side = value; ApplySideArt(); }
        }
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
            if (spriteRenderer != null) spriteRenderer.sprite = SpriteFor(open);
            if (blocker != null) blocker.enabled = !open;
        }

        SpriteRenderer sideArt;      // 방향별 그림을 그리는 자식 (돌리지 않음)
        SpriteRenderer rootRenderer; // 프리팹의 원래 그림 (문과 같이 돌아감)

        bool HasSideArt(Room.Side s) =>
            s == Room.Side.South ? southClosedSprite != null && southOpenSprite != null
            : s == Room.Side.East || s == Room.Side.West ? sideClosedSprite != null && sideOpenSprite != null
            : false;

        Sprite SpriteFor(bool open)
        {
            if (HasSideArt(side))
            {
                if (side == Room.Side.South) return open ? southOpenSprite : southClosedSprite;
                return open ? sideOpenSprite : sideClosedSprite;
            }
            return open ? openSprite : closedSprite;
        }

        /// <summary>
        /// 문은 벽 방향대로 돌려 놓인다 (충돌체가 벽을 따라 눕도록). 3/4 시점이라 그림은 돌리면 안 되므로,
        /// 아래·옆 그림이 있으면 돌리지 않은 자식에 그 그림을 그리고 원래 그림은 끈다. 서쪽은 동쪽 그림을 뒤집는다.
        /// 기준점(피벗)은 각 그림 가져오기 설정에 있고, 문 자리(벽 띠 가운데)에 맞춰져 있다.
        /// </summary>
        void ApplySideArt()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (!HasSideArt(side))
            {
                // 위쪽 문이거나 방향별 그림이 없다: 원래(돌아가는) 그림으로 되돌린다
                if (sideArt != null && rootRenderer != null)
                {
                    sideArt.enabled = false;
                    rootRenderer.enabled = true;
                    spriteRenderer = rootRenderer;
                    spriteRenderer.sprite = SpriteFor(IsOpen);
                }
                return;
            }
            if (sideArt == null)
            {
                var root = rootRenderer = spriteRenderer;
                var go = new GameObject("Art");
                go.transform.SetParent(transform, false);
                sideArt = go.AddComponent<SpriteRenderer>();
                if (root != null)
                {
                    sideArt.sortingLayerID = root.sortingLayerID;
                    sideArt.sortingOrder = root.sortingOrder;
                    sideArt.sharedMaterial = root.sharedMaterial;
                    sideArt.color = root.color;
                    root.enabled = false;
                }
                spriteRenderer = sideArt; // 열고 닫기, 숨겨진 벽, 보스 문 색(SetLook)이 이 그림에 적용된다
            }
            if (rootRenderer != null) rootRenderer.enabled = false;
            spriteRenderer = sideArt;
            sideArt.enabled = true;
            sideArt.transform.rotation = Quaternion.identity;
            sideArt.flipX = side == Room.Side.West;
            sideArt.sprite = SpriteFor(IsOpen);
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
