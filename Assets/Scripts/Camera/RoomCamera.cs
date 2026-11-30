using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 카메라를 지금 방(Room.Current)의 가운데에 고정한다 (질답지 11-3, 방 고정 아이작형).
    /// 옆 방으로 넘어가면 카메라가 새 방 가운데로 미끄러지듯 옮겨 간다. 멀리 떨어진 방이면 바로 옮긴다.
    /// (네임스페이스를 AstralKin.Camera로 하면 UnityEngine.Camera와 이름이 겹쳐서 Rooms에 둔다.)
    /// </summary>
    [DisallowMultipleComponent]
    public class RoomCamera : MonoBehaviour
    {
        [Tooltip("옆 방으로 넘어갈 때 카메라가 옮겨 가는 시간 (초). TEMP: 기획서에 없음.")]
        [SerializeField] float slideTime = 0.35f;
        [Tooltip("이 거리(유닛)보다 먼 방으로 바뀌면 미끄러지지 않고 바로 옮긴다.")]
        [SerializeField] float maxSlideDistance = 25f;

        Room target;
        Vector2 slideFrom;
        float slideStart = -1f;

        void LateUpdate()
        {
            var room = Room.Current;
            if (room == null) return;
            Vector2 goal = room.Center;
            if (room != target)
            {
                Vector2 now = transform.position;
                bool slide = target != null || Vector2.Distance(now, goal) > 0.01f;
                target = room;
                if (slide && Vector2.Distance(now, goal) <= maxSlideDistance && slideTime > 0f)
                {
                    slideFrom = now;
                    slideStart = Time.time;
                }
                else slideStart = -1f;
            }

            Vector2 c = goal;
            if (slideStart >= 0f)
            {
                float t = (Time.time - slideStart) / slideTime;
                if (t >= 1f) slideStart = -1f;
                else c = Vector2.Lerp(slideFrom, goal, Mathf.SmoothStep(0f, 1f, t));
            }
            // 픽셀 격자에 맞춰 흐림·떨림을 막는다.
            float ppu = Room.PixelsPerUnit;
            var p = new Vector3(Mathf.Round(c.x * ppu) / ppu, Mathf.Round(c.y * ppu) / ppu, transform.position.z);
            if (transform.position != p) transform.position = p;
        }
    }
}
