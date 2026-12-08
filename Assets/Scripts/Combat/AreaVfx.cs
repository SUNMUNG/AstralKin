using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 바닥에 잠깐 머무는 둥근 영역 이펙트 (불길, 블랙홀, 열기 등).
    /// 12/8: 그림은 ItemFxArt의 장판 A '밤하늘 웅덩이'를 색(불·공허·성운·태양·달·별)에 맞춰 쓴다. 그림이 없으면 예전 임시 원판.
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
        Sprite[] frames;      // 장판 그림 (없으면 null = 예전 원판)
        float frameFps;
        float unitScale = 1f; // 지름 1칸일 때 배율

        public static AreaVfx Spawn(Vector2 position, float radius, Color color, float life, Transform follow = null)
        {
            var go = new GameObject("AreaVfx");
            go.transform.position = position;
            var v = go.AddComponent<AreaVfx>();
            v.sr = go.AddComponent<SpriteRenderer>();
            var sheet = ItemFxArt.Area(color);
            v.frames = ItemFxArt.Frames(sheet);
            if (v.frames != null)
            {
                v.frameFps = sheet.Fps;
                v.unitScale = sheet.ScaleFor(1f);
                v.sr.sprite = v.frames[0];
            }
            else
            {
                v.sr.sprite = ProceduralSprites.Disc(32); // TEMP: 그림이 없을 때
                v.sr.color = color;
            }
            v.sr.sortingOrder = -30990; // 바닥(-32000~)과 적 예고 장판(-31000) 바로 위, 캐릭터(y 정렬, 약 -6000대)보다 아래
            v.color = color;
            v.life = life;
            v.follow = follow;
            v.SetRadius(radius);
            return v;
        }

        /// <summary>반지름을 바꾼다 (계속 남는 영역).</summary>
        public void SetRadius(float radius) => transform.localScale = Vector3.one * (radius * 2f * unitScale);

        void LateUpdate()
        {
            time += Time.deltaTime;
            if (follow != null) transform.position = follow.position;
            float fade = 1f;
            if (life > 0f)
            {
                float t = Mathf.Clamp01(time / life);
                fade = t > 0.8f ? (1f - t) / 0.2f : 1f;
                if (t >= 1f) { Destroy(gameObject); return; }
            }
            if (frames != null)
            {
                // 그림이 스스로 반짝이므로 깜빡임(pulse) 없이 칸만 넘긴다. 색은 불투명도만 쓴다.
                sr.sprite = frames[Mathf.FloorToInt(time * frameFps) % frames.Length];
                float a = color.a > 0f ? Mathf.Min(1f, color.a / 0.85f) : 0f;
                sr.color = new Color(1f, 1f, 1f, a * fade);
                return;
            }
            pulse = 0.85f + 0.15f * Mathf.Sin(time * 8f);
            var c = color;
            c.a = color.a * pulse * fade;
            sr.color = c;
        }
    }
}
