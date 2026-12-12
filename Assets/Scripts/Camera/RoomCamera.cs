using AstralKin.Combat;
using AstralKin.Enemies;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 카메라가 지금 방(Room.Current) 안에서 내 캐릭터를 따라간다. 방 밖은 보여 주지 않는다.
    /// (12/12: 화면이 16:9보다 넓거나 높으면 ScreenFit이 보이는 범위를 늘려서 방 밖이 조금 보인다. 그곳은 RoomOutsideShade로 어둡게 덮는다.)
    /// 방이 화면보다 작거나 같으면 그 방향으로는 방 가운데에 고정된다 (한 화면 방은 고정 카메라).
    /// 테스트 기획 Q19: 작은 방(한 화면)은 고정, 큰 방(가로 두 화면·가로세로 두 화면)은 방 안에서만 따라간다.
    /// 옆방으로 걸어서 넘어가면(층 배치) 새 방으로 짧게 미끄러지듯 옮겨 가고, 먼 방으로 옮겨지면 바로 옮긴다.
    /// (네임스페이스를 AstralKin.Camera로 하면 UnityEngine.Camera와 이름이 겹쳐서 Rooms에 둔다.)
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // 플레이어가 움직인 뒤에 따라간다
    public class RoomCamera : MonoBehaviour
    {
        [Tooltip("따라가는 빠르기 (클수록 바로 붙는다). TEMP: 기획서에 없음.")]
        [SerializeField] float followSharpness = 12f;
        [Tooltip("옆방으로 넘어갈 때 카메라가 미끄러지는 시간 (초). TEMP: 기획서에 없음.")]
        [SerializeField] float slideTime = 0.25f;

        Camera cam;
        PixelPerfectCamera pixel;
        Room target;
        Room slidePrev; // 옆방으로 미끄러지는 동안 함께 보이는 앞 방 (방 밖 덮개가 두 방을 합친 범위를 비운다)
        Vector2 focus;
        Vector2 slideFrom;
        float slideT = 1f;

        // ---- 조준 쪽을 조금 더 보여 준다 (GameFeel 10번, 12/10). 큰 방에서만 티가 난다 (한 화면 방은 원래 고정). TEMP ----
        const float LookGain = 0.15f;       // 캐릭터에서 조준점까지 거리의 이만큼
        const float LookMax = 1.1f;         // 가장 멀리 (유닛)
        const float LookSharpness = 4f;     // 따라가는 빠르기 (작을수록 천천히)
        Vector2 look;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pixel = GetComponent<PixelPerfectCamera>();
        }

        void OnEnable()
        {
            CameraShake.Clear();
            Enemy.AnyDeathShown += OnEnemyDeathShown;
        }

        void OnDisable()
        {
            Enemy.AnyDeathShown -= OnEnemyDeathShown;
            CameraShake.Clear();
            RoomOutsideShade.Hide();
        }

        // 보스가 쓰러지는 순간 크게 흔든다 (모든 PC).
        static void OnEnemyDeathShown(Enemy e)
        {
            if (e != null && e.IsBoss) CameraShake.Add(CameraShake.BossDeath);
        }

        void LateUpdate()
        {
            var room = Room.Current;
            if (room == null)
            {
                target = null;
                RoomOutsideShade.Hide();
                return;
            }
            ScreenFit.Apply(pixel); // 이번 프레임 화면 크기에 맞춘 보이는 범위 (ScreenFit 관리자보다 먼저 불려도 맞게)

            var motor = PlayerMotor.Local;
            Vector2 want = motor != null ? (Vector2)motor.transform.position : room.Center;
            // 조준점 쪽으로 조금 치우친다. 천천히 따라가서 마우스를 휙 돌려도 화면이 튀지 않는다.
            Vector2 lookWant = Vector2.zero;
            if (motor != null && motor.InputEnabled && AstralKin.Vfx.GameFeel.On(AstralKin.Vfx.GameFeel.LookAhead))
                lookWant = Vector2.ClampMagnitude((motor.Input.AimWorld - (Vector2)motor.transform.position) * LookGain, LookMax);
            look = Vector2.Lerp(look, lookWant, 1f - Mathf.Exp(-LookSharpness * Time.unscaledDeltaTime));
            want += look;
            if (room != target)
            {
                // 붙어 있는 옆방이면 미끄러지고, 아니면(판 시작, 끌려감) 바로 옮긴다
                bool neighbour = target != null && Vector2.Distance(transform.position, want) < 30f;
                slideFrom = transform.position;
                slideT = neighbour && slideTime > 0f ? 0f : 1f;
                slidePrev = slideT < 1f ? target : null;
                target = room;
                focus = want;
            }
            else focus = Vector2.Lerp(focus, want, 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime));

            // 보이는 범위의 절반 (기본 게임 화면 640×360 = 20×11.25 유닛. 넓은 화면이면 ScreenFit이 늘린다)
            float ppu = Room.PixelsPerUnit;
            float halfH = pixel != null ? pixel.refResolutionY / ppu / 2f : cam != null ? cam.orthographicSize : 5.625f;
            float halfW = pixel != null ? pixel.refResolutionX / ppu / 2f : halfH * (cam != null ? cam.aspect : 16f / 9f);
            Vector2 c = room.Center;
            Vector2 half = room.SizeUnits / 2f;
            float x = half.x <= halfW ? c.x : Mathf.Clamp(focus.x, c.x - half.x + halfW, c.x + half.x - halfW);
            float y = half.y <= halfH ? c.y : Mathf.Clamp(focus.y, c.y - half.y + halfH, c.y + half.y - halfH);

            if (slideT < 1f)
            {
                slideT = Mathf.Min(1f, slideT + Time.unscaledDeltaTime / slideTime);
                float k = slideT * slideT * (3f - 2f * slideT);
                x = Mathf.Lerp(slideFrom.x, x, k);
                y = Mathf.Lerp(slideFrom.y, y, k);
            }

            // 화면 흔들림 (CameraShake): 카메라만 몇 픽셀 옮긴다. 흔들리는 동안에는 방 가장자리 밖이 몇 픽셀 보일 수 있다.
            Vector2 shake = CameraShake.SamplePixels();
            x += Mathf.Round(shake.x) / ppu;
            y += Mathf.Round(shake.y) / ppu;

            // 픽셀 격자에 맞춰 흐림·떨림을 막는다.
            var p = new Vector3(Mathf.Round(x * ppu) / ppu, Mathf.Round(y * ppu) / ppu, transform.position.z);
            if (transform.position != p) transform.position = p;

            // 방 밖(옆방)을 어둡게 덮는다. 미끄러지는 동안은 앞 방과 새 방을 합친 범위를 비운다.
            Rect open = room.WorldRect;
            if (slideT < 1f && slidePrev != null)
            {
                Rect r = slidePrev.WorldRect;
                open = Rect.MinMaxRect(Mathf.Min(open.xMin, r.xMin), Mathf.Min(open.yMin, r.yMin), Mathf.Max(open.xMax, r.xMax), Mathf.Max(open.yMax, r.yMax));
            }
            RoomOutsideShade.Show(cam, open); // 방 밖이 화면에 없으면 덮개는 화면 밖으로 나가 안 보인다
        }
    }
}
