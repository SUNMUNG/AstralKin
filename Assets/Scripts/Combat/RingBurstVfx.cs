using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// TEMP: 퍼지면서 사라지는 고리 모양 이펙트 (진화 연출 자리 채우기). 최종 이펙트 그림이 오면 교체.
    /// </summary>
    public class RingBurstVfx : MonoBehaviour
    {
        float life;
        float time;
        float maxScale;
        Color color;
        SpriteRenderer sr;

        public static RingBurstVfx Spawn(Vector2 position, float maxScale, Color color, float life)
        {
            var go = new GameObject("RingBurstVfx");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.2f;
            var v = go.AddComponent<RingBurstVfx>();
            v.sr = go.AddComponent<SpriteRenderer>();
            v.sr.sprite = ProceduralSprites.Circle(32);
            v.sr.color = color;
            v.sr.sortingOrder = 5000;
            v.maxScale = maxScale;
            v.color = color;
            v.life = Mathf.Max(0.05f, life);
            return v;
        }

        /// <summary>
        /// 아이템 효과의 퍼지는 고리 (12/8 그림: ItemFxArt 고리 A '이중 고리', 색은 아이템 색에 가장 가까운 벌).
        /// 그림이 없으면 예전 임시 고리. life는 임시 고리일 때만 쓴다 (그림은 0.375초).
        /// </summary>
        public static void SpawnItem(Vector2 position, float diameter, Color color, float life)
        {
            var sheet = ItemFxArt.Ring(color);
            float a = color.a > 0f ? Mathf.Min(1f, color.a / 0.85f) : 0f;
            if (ItemFxArt.Play(sheet, position, sheet.ScaleFor(diameter), new Color(1f, 1f, 1f, a), 5000) == null)
                Spawn(position, diameter, color, life);
        }

        void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / life);
            transform.localScale = Vector3.one * Mathf.Lerp(0.2f, maxScale, 1f - (1f - t) * (1f - t));
            var c = color;
            c.a = color.a * (1f - t);
            sr.color = c;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
