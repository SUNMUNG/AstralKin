using AstralKin.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 카메라가 지금 방(Room.Current) 안에서 내 캐릭터를 따라간다. 방 밖은 보여 주지 않는다.
    /// 방이 화면보다 작거나 같으면 그 방향으로는 방 가운데에 고정된다 (한 화면 방은 예전처럼 고정).
    /// 방이 바뀌면 새 자리로 바로 옮긴다.
    /// NK 12/2: SH의 방 고정 카메라(질답지 11-3)를 넓은 던전용으로 "캐릭터 따라가기"로 바꿨다.
    /// (네임스페이스를 AstralKin.Camera로 하면 UnityEngine.Camera와 이름이 겹쳐서 Rooms에 둔다.)
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // 플레이어가 움직인 뒤에 따라간다
    public class RoomCamera : MonoBehaviour
    {
        [Tooltip("따라가는 빠르기 (클수록 바로 붙는다). TEMP: 기획서에 없음.")]
        [SerializeField] float followSharpness = 12f;

        Camera cam;
        PixelPerfectCamera pixel;
        Room target;
        Vector2 focus;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pixel = GetComponent<PixelPerfectCamera>();
        }

        void LateUpdate()
        {
            var room = Room.Current;
            if (room == null) return;

            var motor = PlayerMotor.Local;
            Vector2 want = motor != null ? (Vector2)motor.transform.position : room.Center;
            if (room != target)
            {
                target = room;
                focus = want;
            }
            else focus = Vector2.Lerp(focus, want, 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime));

            // 보이는 범위의 절반 (게임 화면 640×360 = 20×11.25 유닛)
            float ppu = Room.PixelsPerUnit;
            float halfH = pixel != null ? pixel.refResolutionY / ppu / 2f : cam != null ? cam.orthographicSize : 5.625f;
            float halfW = pixel != null ? pixel.refResolutionX / ppu / 2f : halfH * (cam != null ? cam.aspect : 16f / 9f);
            Vector2 c = room.Center;
            Vector2 half = room.SizeUnits / 2f;
            float x = half.x <= halfW ? c.x : Mathf.Clamp(focus.x, c.x - half.x + halfW, c.x + half.x - halfW);
            float y = half.y <= halfH ? c.y : Mathf.Clamp(focus.y, c.y - half.y + halfH, c.y + half.y - halfH);

            // 픽셀 격자에 맞춰 흐림·떨림을 막는다.
            var p = new Vector3(Mathf.Round(x * ppu) / ppu, Mathf.Round(y * ppu) / ppu, transform.position.z);
            if (transform.position != p) transform.position = p;
        }
    }
}
