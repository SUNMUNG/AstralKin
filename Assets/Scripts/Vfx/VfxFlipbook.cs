using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>프레임 그림을 한 번 재생하고 꺼진다. DashAfterimage가 모아 두고 다시 쓴다.</summary>
    public class VfxFlipbook : MonoBehaviour
    {
        SpriteRenderer sr;
        Sprite[] frames;
        float fps;
        float time;
        Vector3 velocity;

        public bool Playing => frames != null && gameObject.activeSelf;
        /// <summary>그리는 렌더러 (Play 뒤에 상하 뒤집기·색을 더 바꿀 때).</summary>
        public SpriteRenderer Renderer => sr;

        public static VfxFlipbook Create(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<VfxFlipbook>();
            f.sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            go.SetActive(false);
            return f;
        }

        public void Play(Sprite[] frames, float fps, Vector3 position, int sortingLayerId, int sortingOrder, bool flipX, Vector3 velocity)
        {
            if (frames == null || frames.Length == 0) return;
            this.frames = frames;
            this.fps = Mathf.Max(1f, fps);
            this.velocity = velocity;
            time = 0f;
            transform.position = position;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = sortingOrder;
            sr.flipX = flipX;
            sr.sprite = frames[0];
            gameObject.SetActive(true);
        }

        void Update()
        {
            time += Time.deltaTime;
            int i = Mathf.FloorToInt(time * fps);
            if (i >= frames.Length)
            {
                frames = null;
                gameObject.SetActive(false);
                return;
            }
            sr.sprite = frames[i];
            if (velocity != Vector3.zero) transform.position += velocity * Time.deltaTime;
        }
    }
}
