using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 카메라를 지금 방(Room.Current)의 가운데에 고정한다. 방은 한 화면 크기라 카메라는 움직이지 않는다.
    /// 방을 옮길 때의 화면 전환은 노드 지도(4단계)에서 붙인다.
    /// (네임스페이스를 AstralKin.Camera로 하면 UnityEngine.Camera와 이름이 겹쳐서 Rooms에 둔다.)
    /// </summary>
    [DisallowMultipleComponent]
    public class RoomCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var room = Room.Current;
            if (room == null) return;
            Vector2 c = room.Center;
            // 픽셀 격자에 맞춰 흐림·떨림을 막는다.
            float ppu = Room.PixelsPerUnit;
            var p = new Vector3(Mathf.Round(c.x * ppu) / ppu, Mathf.Round(c.y * ppu) / ppu, transform.position.z);
            if (transform.position != p) transform.position = p;
        }
    }
}
