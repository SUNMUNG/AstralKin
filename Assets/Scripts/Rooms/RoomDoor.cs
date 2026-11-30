using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 방의 문. 싸우는 동안 닫혀 있고, 방을 클리어하면 열린다.
    /// 열린 문에 플레이어가 닿으면 Entered가 불린다. 다음 방으로 가는 연결은 노드 지도(4단계)에서 붙인다.
    /// </summary>
    public class RoomDoor : MonoBehaviour
    {
        [SerializeField] SpriteRenderer spriteRenderer;
        [SerializeField] Sprite closedSprite;
        [SerializeField] Sprite openSprite;
        [Tooltip("플레이어가 이 거리 안에 오면 문에 들어간 것으로 본다 (유닛)")]
        [SerializeField] float enterRadius = 0.6f;

        public Room Room { get; set; }
        public bool IsOpen { get; private set; }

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
            bool inside = player != null && IsOpen && DistanceTo(player) <= enterRadius;
            if (inside && !playerInside)
            {
                Debug.Log($"[RoomDoor] {name}에 들어갔습니다. 다음 방 연결은 노드 지도(4단계)에서 붙입니다.");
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
        }
    }
}
