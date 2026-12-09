using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 베기 궤적 이펙트. 프레임이 있으면 재생하고, 없으면 TEMP 초승달 도형을 잠깐 보여 준다.
    /// </summary>
    public class SlashVfx : MonoBehaviour
    {
        Sprite[] frames;
        float fps;
        float life;
        float time;
        SpriteRenderer sr;
        Color color;

        public static SlashVfx Spawn(Vector2 position, Vector2 facing, float scale, Color color, float life, Sprite[] frames = null, float fps = 16f)
        {
            var go = new GameObject("SlashVfx");
            go.transform.position = position;
            float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0, 0, angle);
            go.transform.localScale = Vector3.one * scale;
            var v = go.AddComponent<SlashVfx>();
            v.sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            v.sr.sortingOrder = 5000;
            v.frames = frames;
            v.fps = fps;
            v.color = color;
            v.life = frames != null && frames.Length > 0 ? frames.Length / fps : life;
            v.sr.sprite = frames != null && frames.Length > 0 ? frames[0] : ProceduralSprites.Crescent(48, 64);
            v.sr.color = color;
            return v;
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time >= life)
            {
                Destroy(gameObject);
                return;
            }
            if (frames != null && frames.Length > 0)
            {
                sr.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(time * fps))];
            }
            else
            {
                var c = color;
                c.a = color.a * (1f - time / life);
                sr.color = c;
            }
        }
    }
}
