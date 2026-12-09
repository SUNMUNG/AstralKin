using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 핑: 마우스 휠 클릭(키 바꾸기 '핑 찍기')으로 마우스가 가리키는 땅에 표시를 찍어 동료에게 알린다.
    /// 찍은 사람의 자리 색(P1~P4)으로 칠하고, 모든 PC에서 같은 자리에 보인다 (보내기는 PlayerNetwork.PingRpc).
    /// 옵션 '다른 사람 이펙트'를 꺼도 핑은 보인다 (소통용이라서).
    /// 그림: Assets/Art/Effects/Ping/Resources/PingFx/ (PixelLab, TEMP). 그림이 없으면 코드로 그린 별과 고리로 대신한다.
    /// </summary>
    public static class PingMarkers
    {
        /// <summary>TEMP(미정이라 임시값): 핑이 떠 있는 시간 (초).</summary>
        public const float Lifetime_TEMP = 3f;
        /// <summary>TEMP(미정이라 임시값): 한 사람이 동시에 띄울 수 있는 핑 수. 넘으면 가장 오래된 것부터 지운다.</summary>
        public const int MaxPerPlayer_TEMP = 3;
        /// <summary>TEMP(미정이라 임시값): 핑을 다시 찍을 수 있을 때까지의 시간 (초). 도배를 막는다.</summary>
        public const float Cooldown_TEMP = 0.4f;

        const float PPU = 32f;
        const int Cell = 64;
        // 캐릭터·이펙트(5000)보다 위에 그린다.
        const int SortingOrder = 5200;

        static readonly Dictionary<int, List<PingMarker>> active = new Dictionary<int, List<PingMarker>>();
        static float nextLocalPing;
        static Sprite[] appearFrames, loopFrames;
        static bool loaded;

        /// <summary>내가 지금 핑을 찍을 수 있는지 (다시 찍기 대기 시간). 찍을 수 있으면 대기 시간을 새로 건다.</summary>
        public static bool TryConsumeLocalCooldown()
        {
            if (Time.unscaledTime < nextLocalPing) return false;
            nextLocalPing = Time.unscaledTime + Cooldown_TEMP;
            return true;
        }

        /// <summary>position(월드)에 slot번 플레이어의 핑을 띄운다.</summary>
        public static void Show(Vector2 position, int slot, Color color)
        {
            if (!active.TryGetValue(slot, out var list))
            {
                list = new List<PingMarker>();
                active[slot] = list;
            }
            list.RemoveAll(m => m == null);
            while (list.Count >= MaxPerPlayer_TEMP)
            {
                if (list[0] != null) Object.Destroy(list[0].gameObject);
                list.RemoveAt(0);
            }
            Load();
            list.Add(PingMarker.Create(position, color, appearFrames, loopFrames, SortingOrder));
            AstralKin.Sound.Sfx.Play("ping");
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            // PixelLab 이펙트 도구로 뽑은 시트 (64x64 칸, 왼쪽 위부터 가로로 줄줄이). 나타나기 그림은 없어도 된다.
            appearFrames = Slice("ping_appear", 9);
            loopFrames = Slice("ping_loop", 12);
            if (loopFrames == null)
            {
                Debug.LogWarning("[PingMarkers] 핑 그림을 못 찾았습니다: PingFx/ping_loop (임시 도형으로 대신합니다)");
                appearFrames = null;
            }
        }

        /// <summary>64x64 칸 시트를 칸마다 자른다. 기준점은 칸 위에서 48px (= 아래에서 1/4, 땅에 닿는 자리).</summary>
        static Sprite[] Slice(string file, int count)
        {
            var tex = Resources.Load<Texture2D>("PingFx/" + file);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            int cols = Mathf.Max(1, tex.width / Cell);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(i % cols * Cell, tex.height - (i / cols + 1) * Cell, Cell, Cell);
                frames[i] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.25f), PPU, 0, SpriteMeshType.FullRect);
                frames[i].name = file + "_" + i;
            }
            return frames;
        }
    }

    /// <summary>핑 하나. 나타나기 그림을 한 번 재생한 뒤 떠 있기 그림을 반복하고, 끝에서 흐려지며 사라진다.</summary>
    public class PingMarker : MonoBehaviour
    {
        const float AppearFps = 18f;
        const float LoopFps = 12f;
        const float FadeTime = 0.4f;

        Sprite[] appear, loop;
        SpriteRenderer sr;
        Color color;
        float time;
        // 그림이 없을 때 쓰는 임시 도형
        SpriteRenderer ring;
        Transform starT;

        public static PingMarker Create(Vector2 position, Color color, Sprite[] appear, Sprite[] loop, int sortingOrder)
        {
            var go = new GameObject("Ping");
            go.transform.position = new Vector3(Mathf.Round(position.x * 32f) / 32f, Mathf.Round(position.y * 32f) / 32f, 0f);
            var m = go.AddComponent<PingMarker>();
            m.color = color;
            m.appear = appear;
            m.loop = loop;
            m.sr = go.AddComponent<SpriteRenderer>();
            m.sr.sortingOrder = sortingOrder;
            if (loop == null) m.BuildFallback(sortingOrder);
            m.Apply();
            return m;
        }

        void BuildFallback(int sortingOrder)
        {
            // 코드로 그린 임시 표시: 바닥에서 퍼지는 고리 + 위아래로 떠 있는 별
            sr.sprite = null;
            var ringGo = new GameObject("Ring_TEMP");
            ringGo.transform.SetParent(transform, false);
            ring = ringGo.AddComponent<SpriteRenderer>();
            ring.sprite = AstralKin.Combat.ProceduralSprites.Circle(32);
            ring.sortingOrder = sortingOrder;
            var starGo = new GameObject("Star_TEMP");
            starGo.transform.SetParent(transform, false);
            starT = starGo.transform;
            var star = starGo.AddComponent<SpriteRenderer>();
            star.sprite = AstralKin.Combat.ProceduralSprites.Star(16);
            star.sortingOrder = sortingOrder + 1;
            star.color = color;
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time >= PingMarkers.Lifetime_TEMP)
            {
                Destroy(gameObject);
                return;
            }
            Apply();
        }

        void Apply()
        {
            float alpha = Mathf.Clamp01((PingMarkers.Lifetime_TEMP - time) / FadeTime);
            var c = color;
            c.a *= alpha;

            if (loop == null)
            {
                // 임시 도형: 고리는 0.8초마다 퍼지고, 별은 위아래로 흔들린다
                float t = time % 0.8f / 0.8f;
                ring.transform.localScale = new Vector3(0.6f + t * 1.2f, (0.6f + t * 1.2f) * 0.5f, 1f);
                var rc = color;
                rc.a = alpha * (1f - t);
                ring.color = rc;
                starT.localPosition = new Vector3(0f, 0.6f + Mathf.Sin(time * 6f) * 0.08f, 0f);
                starT.GetComponent<SpriteRenderer>().color = c;
                return;
            }

            sr.color = c;
            int appearCount = appear != null ? appear.Length : 0;
            int frame = Mathf.FloorToInt(time * AppearFps);
            if (frame < appearCount) sr.sprite = appear[frame];
            else
            {
                float loopTime = time - appearCount / AppearFps;
                sr.sprite = loop[Mathf.FloorToInt(loopTime * LoopFps) % loop.Length];
            }
        }
    }
}
