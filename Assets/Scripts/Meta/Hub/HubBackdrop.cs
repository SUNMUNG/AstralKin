using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 섬 바깥의 우주 배경 그림. 카메라를 거의 따라가되 조금 늦게 움직여(시차) 멀리 있는 것처럼 보이게 한다.
    /// 그림은 HubVillageBuilder가 씬을 만들 때 붙인다 (Art/Tiles/Hub/Hub_Backdrop.png, 픽셀 3배).
    /// 던전(Room.Current가 있을 때)에서는 숨긴다.
    /// TEMP: 시차 비율은 기획서에 없어서 임시로 정했다.
    /// </summary>
    [DefaultExecutionOrder(110)] // HubCamera(100)가 자리를 잡은 뒤에 따라간다
    [RequireComponent(typeof(SpriteRenderer))]
    public class HubBackdrop : MonoBehaviour
    {
        const float PixelsPerUnit = 32f;

        [Tooltip("배경이 마을보다 얼마나 느리게 움직이는지 (0 = 화면에 붙음, 1 = 땅과 같이 움직임). TEMP")]
        [Range(0f, 1f)]
        [SerializeField] float parallax = 0.06f;

        SpriteRenderer sr;

        void Awake() => sr = GetComponent<SpriteRenderer>();

        void LateUpdate()
        {
            var cam = Camera.main;
            var village = HubVillage.Instance;
            bool show = cam != null && village != null && Rooms.Room.Current == null;
            if (sr.enabled != show) sr.enabled = show;
            if (!show) return;

            Vector2 centre = village.Bounds.center;
            Vector2 c = cam.transform.position;
            // 카메라가 마을 가운데서 멀어진 만큼의 (1 - parallax)만 따라간다 → 땅에 비해 parallax 배로 흘러간다
            Vector2 p = centre + (c - centre) * (1f - parallax);
            var snapped = new Vector3(Mathf.Round(p.x * PixelsPerUnit) / PixelsPerUnit, Mathf.Round(p.y * PixelsPerUnit) / PixelsPerUnit, transform.position.z);
            if (transform.position != snapped) transform.position = snapped;
        }
    }
}
