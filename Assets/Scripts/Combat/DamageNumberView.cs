using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>떠오르는 숫자 하나 (풀에서 꺼내 쓴다).</summary>
    public class DamageNumberView : MonoBehaviour
    {
        const float PixelsPerUnit = 32f;
        const int SortingOrder = 32000; // 캐릭터·이펙트보다 위 (YSort는 -y*32 범위)
        const int MaxDigits = 6;

        // DamageDigits.png 안의 글자 위치 (왼쪽 아래 기준 x, y, 너비, 높이). gen 스크립트가 만든 값.
        static readonly RectInt[] NormalRects = Row(31, new[] { 0, 10, 18, 27, 36, 46, 55, 64, 73, 83 }, new[] { 9, 7, 8, 8, 9, 8, 8, 8, 9, 9 }, 10);
        static readonly RectInt[] HurtRects = Row(20, new[] { 0, 10, 18, 27, 36, 46, 55, 64, 73, 83 }, new[] { 9, 7, 8, 8, 9, 8, 8, 8, 9, 9 }, 10);
        static readonly RectInt[] CritRects = Row(1, new[] { 0, 17, 30, 45, 60, 77, 92, 107, 122, 139 }, new[] { 16, 12, 14, 14, 16, 14, 14, 14, 16, 16 }, 18);
        static readonly RectInt StarRect = new RectInt(156, 10, 9, 9);

        static RectInt[] Row(int y, int[] xs, int[] ws, int h)
        {
            var r = new RectInt[xs.Length];
            for (int i = 0; i < xs.Length; i++) r[i] = new RectInt(xs[i], y, ws[i], h);
            return r;
        }

        static Sprite[] normal, hurt, crit;
        static Sprite star;
        static bool loaded, missing;
        static readonly Stack<DamageNumberView> pool = new Stack<DamageNumberView>();
        static Transform poolRoot;

        // 같은 자리에 숫자가 겹치지 않게, 최근 숫자 자리 몇 개를 기억해 위로 쌓는다.
        struct Recent { public Vector2 At; public float Time; public int Count; }
        static readonly List<Recent> recent = new List<Recent>();

        readonly List<SpriteRenderer> parts = new List<SpriteRenderer>();
        Vector2 origin;
        float born, life, rise, alpha;
        bool isCrit;
        int used;

        // 에디터에서 도메인 다시 읽기를 끈 채 플레이를 다시 시작해도 지난 판의 풀·그림이 남지 않게 비운다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pool.Clear();
            recent.Clear();
            poolRoot = null;
            loaded = false;
            missing = false;
        }

        static bool Load()
        {
            if (loaded) return !missing;
            loaded = true;
            var tex = Resources.Load<Texture2D>("DamageDigits");
            if (tex == null)
            {
                missing = true;
                Debug.LogWarning("[DamageNumbers] DamageDigits 그림을 못 찾아 피해 숫자를 띄우지 않습니다");
                return false;
            }
            tex.filterMode = FilterMode.Point;
            normal = Make(tex, NormalRects, "Dmg");
            hurt = Make(tex, HurtRects, "DmgHurt");
            crit = Make(tex, CritRects, "DmgCrit");
            star = Sprite.Create(tex, ToRect(StarRect), Vector2.zero, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            star.name = "DmgStar";
            return true;
        }

        static Sprite[] Make(Texture2D tex, RectInt[] rects, string prefix)
        {
            var list = new Sprite[rects.Length];
            for (int i = 0; i < rects.Length; i++)
            {
                // 피벗은 왼쪽 아래: 글자 바닥을 한 줄에 맞추고 픽셀 격자에 딱 붙인다.
                list[i] = Sprite.Create(tex, ToRect(rects[i]), Vector2.zero, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                list[i].name = prefix + i;
            }
            return list;
        }

        static Rect ToRect(RectInt r) => new Rect(r.x, r.y, r.width, r.height);

        public static void Spawn(Vector2 at, int value, DamageNumbers.Kind kind, float alpha)
        {
            if (!Load()) return;
            DamageNumberView v = null;
            while (v == null && pool.Count > 0) v = pool.Pop(); // 씬과 함께 지워진 것은 건너뛴다
            if (v == null) v = Create();
            v.gameObject.SetActive(true);
            v.Setup(StackUp(at), value, kind, alpha);
        }

        static DamageNumberView Create()
        {
            if (poolRoot == null)
            {
                var root = new GameObject("DamageNumbers");
                DontDestroyOnLoad(root);
                poolRoot = root.transform;
            }
            var go = new GameObject("DamageNumber");
            go.transform.SetParent(poolRoot, false);
            return go.AddComponent<DamageNumberView>();
        }

        /// <summary>최근 0.4초 안에 가까운 자리(약 12px)에 숫자가 떴으면 그 위로 9px씩 쌓는다.</summary>
        static Vector2 StackUp(Vector2 at)
        {
            float now = Time.time;
            recent.RemoveAll(r => now - r.Time > 0.4f);
            for (int i = 0; i < recent.Count; i++)
            {
                var r = recent[i];
                if ((r.At - at).sqrMagnitude > 0.14f) continue;
                r.Count = (r.Count + 1) % 4;
                r.Time = now;
                recent[i] = r;
                float side = (r.Count % 2 == 0 ? 1f : -1f) * 4f / PixelsPerUnit;
                return r.At + new Vector2(side, r.Count * 9f / PixelsPerUnit);
            }
            recent.Add(new Recent { At = at, Time = now, Count = 0 });
            return at;
        }

        void Setup(Vector2 at, int value, DamageNumbers.Kind kind, float a)
        {
            origin = at;
            born = Time.time;
            alpha = a;
            isCrit = kind == DamageNumbers.Kind.Crit;
            life = isCrit ? 0.95f : 0.7f;
            rise = isCrit ? 14f : 10f;
            var set = kind == DamageNumbers.Kind.Crit ? crit : kind == DamageNumbers.Kind.Hurt ? hurt : normal;

            string digits = Mathf.Min(value, 999999).ToString();
            used = 0;
            int width = 0;
            foreach (char c in digits) width += (int)set[c - '0'].rect.width - 1;
            width += 1; // 글자끼리 테두리 1px를 겹쳐 붙이고, 마지막 글자 테두리만 남긴다
            int x = -width / 2;
            if (isCrit)
            {
                // 별: 숫자 왼쪽 위에 살짝 걸치게
                var s = Part();
                s.sprite = star;
                s.transform.localPosition = new Vector3((x - 6) / PixelsPerUnit, 11f / PixelsPerUnit, 0f);
            }
            foreach (char c in digits)
            {
                var sp = set[c - '0'];
                var r = Part();
                r.sprite = sp;
                r.transform.localPosition = new Vector3(x / PixelsPerUnit, 0f, 0f);
                x += (int)sp.rect.width - 1;
            }
            for (int i = used; i < parts.Count; i++) parts[i].enabled = false;
            Tick();
        }

        SpriteRenderer Part()
        {
            if (used >= parts.Count)
            {
                var go = new GameObject("Glyph");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = SortingOrder;
                parts.Add(sr);
            }
            var p = parts[used++];
            p.enabled = true;
            p.color = Color.white;
            return p;
        }

        void Update() => Tick();

        void Tick()
        {
            float t = (Time.time - born) / life;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                pool.Push(this);
                return;
            }
            // 처음 25%에 빠르게 솟고, 그 뒤 천천히. 치명타는 처음에 2px 튀었다가 내려앉는다.
            float up = t < 0.25f ? Mathf.Lerp(0f, rise * 0.75f, t / 0.25f) : Mathf.Lerp(rise * 0.75f, rise, (t - 0.25f) / 0.75f);
            if (isCrit && t < 0.12f) up += 2f;
            var p = origin + new Vector2(0f, up / PixelsPerUnit);
            // 픽셀 격자에 붙인다 (숫자가 흔들리거나 번지지 않게)
            p.x = Mathf.Round(p.x * PixelsPerUnit) / PixelsPerUnit;
            p.y = Mathf.Round(p.y * PixelsPerUnit) / PixelsPerUnit;
            transform.position = new Vector3(p.x, p.y, 0f);
            float fade = t > 0.7f ? 1f - (t - 0.7f) / 0.3f : 1f;
            var c = new Color(1f, 1f, 1f, alpha * fade);
            for (int i = 0; i < used; i++) parts[i].color = c;
        }
    }
}
