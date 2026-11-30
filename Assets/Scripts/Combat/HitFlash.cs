using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 피격 점멸: 맞으면 스프라이트가 잠깐 깜빡인다.
    /// Enabled는 옵션에서 끌 수 있게 열어 둔 값 (옵션 화면은 SH가 연결).
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        public static bool Enabled = true;

        [SerializeField] SpriteRenderer target;
        [SerializeField] float blinkInterval = 0.05f;

        float until;
        Color baseColor = Color.white;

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

        public void Flash(float seconds)
        {
            if (!Enabled || target == null) return;
            until = Mathf.Max(until, Time.unscaledTime + seconds);
        }

        void LateUpdate()
        {
            if (target == null) return;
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
    }
}
