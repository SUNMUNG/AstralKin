using AstralKin.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 카메라: 내 캐릭터를 따라가되 마을 범위 밖은 보여 주지 않는다. 픽셀 격자에 맞춰 떨림을 막는다.
    /// 마을에는 방(Room)이 없어서 방 카메라(RoomCamera)는 아무것도 하지 않는다. 이 컴포넌트를 같은 카메라에 붙여 쓴다.
    /// 던전(Room.Current가 있을 때)에서는 아무것도 하지 않는다.
    /// TEMP: 따라가는 속도는 기획서에 없어서 임시로 정했다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class HubCamera : MonoBehaviour
    {
        const float PixelsPerUnit = 32f;

        [Tooltip("따라가는 빠르기 (클수록 바로 붙는다). TEMP")]
        [SerializeField] float followSharpness = 10f;

        Camera cam;
        PixelPerfectCamera pixel;
        Vector2 focus;
        bool placed;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pixel = GetComponent<PixelPerfectCamera>();
        }

        void LateUpdate()
        {
            var village = HubVillage.Instance;
            if (village == null) return;
            // 던전 안에서는 방 카메라(RoomCamera)가 따라간다. 마을로 돌아오면 다시 바로 붙는다.
            if (Rooms.Room.Current != null)
            {
                placed = false;
                return;
            }

            var motor = PlayerMotor.Local;
            Vector2 target = motor != null ? (Vector2)motor.transform.position : (Vector2)village.FirstSpawn;
            if (!placed) { focus = target; placed = true; }
            else focus = Vector2.Lerp(focus, target, 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime));

            // 보이는 범위 (게임 화면 640×360 = 20×11.25 유닛)
            float halfH = pixel != null ? pixel.refResolutionY / PixelsPerUnit / 2f : cam.orthographicSize;
            float halfW = pixel != null ? pixel.refResolutionX / PixelsPerUnit / 2f : halfH * cam.aspect;
            var b = village.Bounds;
            float x = b.width <= halfW * 2f ? b.center.x : Mathf.Clamp(focus.x, b.xMin + halfW, b.xMax - halfW);
            float y = b.height <= halfH * 2f ? b.center.y : Mathf.Clamp(focus.y, b.yMin + halfH, b.yMax - halfH);

            var p = new Vector3(Mathf.Round(x * PixelsPerUnit) / PixelsPerUnit, Mathf.Round(y * PixelsPerUnit) / PixelsPerUnit, transform.position.z);
            if (transform.position != p) transform.position = p;
        }
    }
}
