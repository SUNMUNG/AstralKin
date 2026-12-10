using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 피격 점멸: 맞으면 스프라이트가 잠깐 깜빡인다.
    /// Enabled는 옵션에서 끌 수 있게 열어 둔 값 (옵션 화면은 SH가 연결).
    /// WhiteOnHit(적이 켠다): 반투명 깜빡임 대신 몸 위에 흰 실루엣을 덮어 번쩍인다 (SH 12/9 "화면 생동감" 1번).
    /// 꽉 찬 흰색으로 0.07초만 보이고 바로 꺼진다 (옅어지는 단계를 두면 회색 반투명 유령처럼 보였다, 12/9 PC 확인). 플레이어는 무적 시간을 깜빡임으로 보여 주므로 예전 방식 그대로.
    /// ScreenJuice.Enabled가 꺼져 있으면 적도 예전 방식으로 깜빡인다.
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        public static bool Enabled = true;

        [SerializeField] SpriteRenderer target;
        [SerializeField] float blinkInterval = 0.05f;
        const float WhiteTime = 0.07f; // TEMP: 60fps에서 4프레임

        /// <summary>흰 실루엣으로 번쩍일지 (적만 켠다).</summary>
        public bool WhiteOnHit { get; set; }

        float until;
        float whiteUntil;
        Color baseColor = Color.white;
        Color flashTint = Color.white;
        SpriteRenderer white;

        void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            if (target != null) baseColor = target.color;
        }

        /// <summary>깜빡임이 끝나면 돌아갈 원래 색을 바꾼다 (색으로 상태를 보여 주는 대상용).</summary>
        public void SetBaseColor(Color color)
        {
            baseColor = color;
        }

        /// <summary>흰색 대신 다른 색으로 몸을 덮어 번쩍인다 (몹 공격 예고의 경고색 등). 피격 번쩍임과 구분하려는 용도.</summary>
        public void Flash(float seconds, Color tint)
        {
            Flash(seconds);
            flashTint = tint;
        }

        public void Flash(float seconds)
        {
            if (!Enabled || target == null) return;
            flashTint = Color.white;
            // 옵션 '번쩍임 줄이기'면 흰 번쩍 대신 반투명 깜빡임 (12/9)
            if (WhiteOnHit && ScreenJuice.Enabled && !ScreenJuice.ReduceFlashing && FxGlow.FlashMaterial != null)
            {
                whiteUntil = Time.unscaledTime + WhiteTime;
                return;
            }
            until = Mathf.Max(until, Time.unscaledTime + seconds);
        }

        void LateUpdate()
        {
            if (target == null) return;
            UpdateWhite();
            if (Time.unscaledTime < until)
            {
                bool dim = Mathf.FloorToInt(Time.unscaledTime / blinkInterval) % 2 == 0;
                var c = baseColor;
                c.a = dim ? 0.25f : 1f;
                target.color = c;
            }
            else if (target.color != baseColor)
            {
                target.color = baseColor;
            }
        }

        void UpdateWhite()
        {
            float now = Time.unscaledTime;
            bool on = now < whiteUntil && target.enabled && target.sprite != null && ScreenJuice.Enabled;
            if (!on)
            {
                if (white != null && white.enabled) white.enabled = false;
                return;
            }
            if (white == null)
            {
                var go = new GameObject("HitFlash white");
                go.transform.SetParent(target.transform, false);
                white = go.AddComponent<SpriteRenderer>();
                white.sharedMaterial = FxGlow.FlashMaterial;
            }
            white.sprite = target.sprite;
            white.flipX = target.flipX;
            white.flipY = target.flipY;
            white.sortingLayerID = target.sortingLayerID;
            white.sortingOrder = target.sortingOrder + 1;
            // 몸이 반투명(소환 중 페이드, 은신 등)이면 흰 실루엣도 그만큼만 (원래 색 기준, 깜빡임 알파 말고)
            white.color = new Color(flashTint.r, flashTint.g, flashTint.b, baseColor.a);
            white.enabled = true;
        }

        void OnDisable()
        {
            if (white != null) white.enabled = false;
        }
    }
}
