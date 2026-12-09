using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// TEMP: 곧게 뻗었다가 가늘어지며 사라지는 광선 이펙트 (아이템 백색왜성 등잔). 최종 이펙트 그림은 SH 담당이다.
    /// </summary>
    public class LineVfx : MonoBehaviour
    {
        float life;
        float time;
        float width;
        Color color;
        SpriteRenderer sr;

        public static LineVfx Spawn(Vector2 from, Vector2 dir, float length, float width, Color color, float life)
        {
            var go = new GameObject("LineVfx");
            go.transform.position = from;
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(length, width, 1f);
            var v = go.AddComponent<LineVfx>();
            v.sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            v.sr.sprite = ProceduralSprites.Bar();
            v.sr.color = color;
            v.sr.sortingOrder = 5000;
            v.width = width;
            v.color = color;
            v.life = Mathf.Max(0.05f, life);
            return v;
        }

        void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / life);
            var s = transform.localScale;
            s.y = Mathf.Lerp(width, width * 0.2f, t);
            transform.localScale = s;
            var c = color;
            c.a = color.a * (1f - t);
            sr.color = c;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
