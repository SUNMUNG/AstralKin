using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방의 문. 싸우는 동안 닫혀 있고, 방을 클리어하면 열린다.
    /// 열린 문에 이 PC의 플레이어가 닿으면 Entered가 불린다. 다음 방으로 넘어가는 것은 RunDirector(노드 지도)가 정한다.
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

        void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        public void SetOpen(bool open)
        {
            IsOpen = open;
            if (spriteRenderer != null) spriteRenderer.sprite = open ? openSprite : closedSprite;
        }

        void Update()
        {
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
