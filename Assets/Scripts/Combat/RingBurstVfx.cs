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
            v.sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            v.sr.sprite = ProceduralSprites.Circle(32);
            v.sr.color = color;
            v.sr.sortingOrder = 5000;
            v.maxScale = maxScale;
            v.color = color;
            v.life = Mathf.Max(0.05f, life);
            return v;
        }

        /// <summary>
        /// 아이템 효과의 퍼지는 폭발 (12/9 그림: ItemFxSheets.Ring, 색마다 다른 모양 = 불꽃 고리·붕괴 소용돌이·별빛 파편·태양 플레어·성운 개화·월광 파편).
        /// 바닥 장(범위 경계, 캐릭터 아래 -30990)과 위 장(불티·파편, 캐릭터 위 5000) 두 장을 같이 재생한다. 경계 지름 = diameter.
        /// 그림이 없으면 예전 임시 고리. life는 임시 고리일 때만 쓴다 (그림은 0.6~0.8초).
        /// </summary>
        public static void SpawnItem(Vector2 position, float diameter, Color color, float life)
        {
            var pair = ItemFxSheets.Ring(color);
            float a = color.a > 0f ? Mathf.Min(1f, color.a / 0.85f) : 0f;
            var tint = new Color(1f, 1f, 1f, a);
            // 바닥 장(범위 경계·그을음)은 캐릭터 아래, 위 장(불티·파편)은 캐릭터 위. 같은 배율로 같이 시작한다.
            float scale = pair.Ground.ScaleFor(diameter);
            if (ItemFxArt.Play(pair.Ground, position, scale, tint, -30990) == null)
            {
                Spawn(position, diameter, color, life);
                return;
            }
            ItemFxArt.Play(pair.Air, position, scale, tint, 5000);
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
