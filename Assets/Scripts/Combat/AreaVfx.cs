using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// TEMP: 바닥에 잠깐 머무는 둥근 영역 이펙트 (불길, 블랙홀, 열기 등). 최종 이펙트 그림은 SH 담당이다.
    /// follow가 있으면 그 대상을 따라다닌다. life가 0 이하면 지울 때까지 남는다.
    /// </summary>
    public class AreaVfx : MonoBehaviour
    {
        float life;
        float time;
        float pulse;
        Color color;
        Transform follow;
        SpriteRenderer sr;

        public static AreaVfx Spawn(Vector2 position, float radius, Color color, float life, Transform follow = null)
        {
            var go = new GameObject("AreaVfx");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (radius * 2f);
            var v = go.AddComponent<AreaVfx>();
            v.sr = go.AddComponent<SpriteRenderer>();
            v.sr.sprite = ProceduralSprites.Disc(32);
            v.sr.color = color;
            v.sr.sortingOrder = -40; // 바닥 쪽 (캐릭터 아래)
            v.color = color;
            v.life = life;
            v.follow = follow;
            return v;
        }

        /// <summary>반지름을 바꾼다 (계속 남는 영역).</summary>
        public void SetRadius(float radius) => transform.localScale = Vector3.one * (radius * 2f);

        void LateUpdate()
        {
            time += Time.deltaTime;
            if (follow != null) transform.position = follow.position;
            pulse = 0.85f + 0.15f * Mathf.Sin(time * 8f);
            var c = color;
            if (life > 0f)
            {
                float t = Mathf.Clamp01(time / life);
                c.a = color.a * pulse * (t > 0.8f ? (1f - t) / 0.2f : 1f);
                if (t >= 1f) { Destroy(gameObject); return; }
            }
            else c.a = color.a * pulse;
            sr.color = c;
        }
    }
}
