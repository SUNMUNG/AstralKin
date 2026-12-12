using System.Collections.Generic;
using AstralKin.Inventory;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 아이템 등장 연출 (12/10 NK 요청, PixelLab 이펙트 도구로 만든 TEMP 그림).
    /// 이 PC의 플레이어가 아이템을 얻으면(PlayerInventory.Acquired) 그 자리에 등급별 이펙트가 터지고,
    /// 아이템 아이콘이 떠올라 잠깐 머문 뒤 플레이어에게 날아간다.
    /// - 일반: 은빛 별가루 / 희귀: 하늘빛 기둥과 육각별 / 전설: 하늘에서 내리꽂는 금빛 기둥과 8각 별 / 신화: 보라 성운 소용돌이, 룬 고리, 보라·금 기둥.
    /// - 어디서 나타날지: 상자·상점이 얻기 직전에 <see cref="SetSource"/>로 자리를 알려 준다. 알려 준 자리가 없으면 플레이어 옆에서 나타난다.
    /// - 그림: Assets/Art/Effects/Items/Resources/ItemFx/reveal_&lt;등급&gt;_b.png(아이콘 뒤) / _f.png(아이콘 앞), README_REVEAL_TEMP.md.
    /// - 한꺼번에 여러 개를 얻으면 조금씩 사이를 두고 차례로 보여 준다 (아이템은 이미 인벤토리에 들어가 있다).
    /// - F1 치트 창에서 끄고 켤 수 있다 (이 PC에 저장).
    /// TEMP: 머무는 시간·날아가는 시간·플레이어 옆 자리는 임시값. 동료 화면에는 보이지 않는다 (이 PC의 플레이어 것만).
    /// </summary>
    public class ItemReveal : MonoBehaviour
    {
        const string PrefKey = "AstralKin.ItemReveal.Enabled";
        const int GroundOrder = -30990; // 바닥 이펙트 (캐릭터 아래)
        const int IconOrder = 4990;
        const int FrontOrder = 5000;
        const float PPU = 32f;
        const float Stagger = 0.22f;   // TEMP: 여러 개를 얻을 때 사이 간격 (초)
        const int MaxQueue = 6;        // 이보다 많이 밀리면 나머지는 연출 없이 넘긴다 (치트로 한꺼번에 줄 때)
        const float FlyTime = 0.28f;   // TEMP: 플레이어에게 날아가는 시간 (초)
        const float SourceLife = 0.6f; // SetSource가 이 시간 안의 얻기에만 쓰인다

        /// <summary>등급 하나의 그림 정보. 기준점(Ax, Ay) = 바닥 자리, 칸 왼쪽 위에서 잰 픽셀. 고르기 카드 연출(ChoiceCardReveal)도 같은 그림을 쓴다.</summary>
        public struct Grade
        {
            public ItemFxArt.Sheet Back, Front;
            /// <summary>아이콘 가운데가 바닥에서 떠 있는 높이 (픽셀).</summary>
            public float IconLift;
            /// <summary>아이콘이 떠오르기 시작하는 순간 (그림 길이의 비율, 빛이 터지는 칸).</summary>
            public float PopAt;
            /// <summary>아이콘이 날아가기 시작하는 순간 (그림 길이의 비율).</summary>
            public float FlyAt;

            public Grade(string name, int w, int h, int frames, float ax, float ay, float iconLift, float popAt, float flyAt)
            {
                Back = new ItemFxArt.Sheet("reveal_" + name + "_b", w, h, frames, 6, 20f, ax, ay, w);
                Front = new ItemFxArt.Sheet("reveal_" + name + "_f", w, h, frames, 6, 20f, ax, ay, w);
                IconLift = iconLift; PopAt = popAt; FlyAt = flyAt;
            }

            public float Duration => Back.Frames / Back.Fps;
        }

        // ItemGrade 순서 (일반, 희귀, 전설, 신화). 칸 크기·기준점은 README_REVEAL_TEMP.md와 같다.
        static readonly Grade[] Grades =
        {
            new Grade("common",     46,  56, 12, 22,  44, 22f, 0.08f, 0.85f),
            new Grade("rare",       68,  82, 18, 34,  61, 24f, 0.15f, 0.85f),
            new Grade("legendary",  84, 116, 24, 42,  94, 24f, 0.14f, 0.85f),
            new Grade("mythic",    111, 155, 30, 55, 107, 24f, 0.20f, 0.88f),
        };

        static ItemReveal instance;
        static Vector2 pendingSource;
        static float pendingSourceTime = -100f;
        static bool? enabledCache;

        readonly Queue<(ItemData item, Vector2 ground)> queue = new Queue<(ItemData, Vector2)>();
        float nextPlay;
        PlayerInventory hooked;

        /// <summary>등장 연출을 보여 줄지 (F1 치트, 이 PC에 저장. 기본 켜짐).</summary>
        public static bool Enabled
        {
            get
            {
                if (enabledCache == null) enabledCache = PlayerPrefs.GetInt(PrefKey, 1) == 1;
                return enabledCache.Value;
            }
            set
            {
                enabledCache = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// 다음에 얻는 아이템이 이 자리(바닥)에서 나타나게 한다. 상자·상점이 Acquire 직전에 부른다.
        /// 잠깐(0.6초)만 유효하고, 한 번 얻으면 다음 얻기까지 그대로 남는다 (상자 하나에서 여러 개 나와도 같은 자리).
        /// </summary>
        public static void SetSource(Vector2 groundPosition)
        {
            pendingSource = groundPosition;
            pendingSourceTime = Time.unscaledTime;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            pendingSourceTime = -100f;
            enabledCache = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("ItemReveal");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ItemReveal>();
        }

        void OnDisable() => Hook(null);

        void Update()
        {
            Hook(PlayerInventory.Local);
            if (queue.Count == 0 || Time.unscaledTime < nextPlay) return;
            var (item, ground) = queue.Dequeue();
            Play(item, ground);
            nextPlay = Time.unscaledTime + Stagger;
        }

        void Hook(PlayerInventory inventory)
        {
            if (inventory == hooked) return;
            if (hooked != null) hooked.Acquired -= OnAcquired;
            hooked = inventory;
            queue.Clear();
            if (hooked != null) hooked.Acquired += OnAcquired;
        }

        void OnAcquired(ItemData item)
        {
            if (item == null || !Enabled || queue.Count >= MaxQueue) return;
            Vector2 ground;
            if (Time.unscaledTime - pendingSourceTime <= SourceLife) ground = pendingSource;
            else
            {
                var motor = PlayerMotor.Local;
                if (motor == null) return;
                // TEMP: 알려 준 자리가 없으면 플레이어 오른쪽 옆 바닥에서 나타난다 (여러 개면 좌우로 번갈아)
                float side = queue.Count % 2 == 0 ? 1f : -1f;
                ground = (Vector2)motor.transform.position + new Vector2(0.9f * side, -0.1f);
            }
            queue.Enqueue((item, ground));
        }

        /// <summary>이 아이템이 쓰는 연출 등급 (0 일반 ~ 3 신화). 진화의 돌은 전설처럼.</summary>
        public static int GradeIndex(ItemData item)
        {
            if (item == null) return 0;
            int g = Mathf.Clamp((int)item.grade, 0, Grades.Length - 1);
            if (item.kind == ItemKind.EvolutionStone) g = Mathf.Max(g, (int)ItemGrade.Legendary);
            return g;
        }

        /// <summary>이 아이템 등급의 그림 정보.</summary>
        public static Grade LookOf(ItemData item) => Grades[GradeIndex(item)];

        /// <summary>등급에 맞는 이펙트와 떠오르는 아이콘을 ground(바닥 자리)에 만든다.</summary>
        public static void Play(ItemData item, Vector2 ground)
        {
            if (item == null) return;
            var grade = LookOf(item);
            ItemFxArt.Play(grade.Back, ground, 1f, Color.white, GroundOrder);
            ItemFxArt.Play(grade.Front, ground, 1f, Color.white, FrontOrder);
            if (item.icon == null) return;
            var go = new GameObject("ItemReveal icon");
            go.AddComponent<RevealIcon>().Init(item.icon, ground, grade.IconLift / PPU, grade.Duration * grade.PopAt, grade.Duration * grade.FlyAt);
        }

        /// <summary>떠올라 머물다가 이 PC의 플레이어에게 날아가는 아이콘.</summary>
        class RevealIcon : MonoBehaviour
        {
            SpriteRenderer sr;
            Vector2 ground;
            float lift, popAt, flyAt, time;
            Vector3 flyFrom;
            bool flying;

            public void Init(Sprite icon, Vector2 ground, float lift, float popAt, float flyAt)
            {
                this.ground = ground;
                this.lift = lift;
                this.popAt = popAt;
                this.flyAt = Mathf.Max(popAt + 0.35f, flyAt);
                sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = icon;
                sr.sortingOrder = IconOrder;
                sr.enabled = false;
                transform.position = ground;
            }

            void Update()
            {
                time += Time.deltaTime;
                if (time < popAt) return;
                sr.enabled = true;
                if (time < flyAt)
                {
                    // 바닥에서 튀어 올라 살짝 넘쳤다가 자리 잡고, 그 뒤로는 1px 정도 둥실거린다
                    float u = (time - popAt) / 0.22f;
                    float h = u < 1f ? lift * EaseOutBack(u) : lift + Mathf.Sin((time - popAt - 0.22f) * 5f) * (1f / PPU);
                    transform.position = Snap(ground + new Vector2(0f, h));
                    transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(u * 1.6f));
                    return;
                }
                if (!flying)
                {
                    flying = true;
                    flyFrom = transform.position;
                }
                float k = Mathf.Clamp01((time - flyAt) / FlyTime);
                var motor = PlayerMotor.Local;
                Vector3 to = motor != null ? motor.transform.position + new Vector3(0f, 0.5f, 0f) : flyFrom;
                float e = k * k; // 처음엔 천천히, 끝에 빨려 들어간다
                var p = Vector3.Lerp(flyFrom, to, e) + new Vector3(0f, Mathf.Sin(k * Mathf.PI) * 0.35f, 0f);
                transform.position = p;
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, e);
                if (k >= 1f)
                {
                    ItemFxArt.PlayStarFlash(to, 0.85f);
                    Destroy(gameObject);
                }
            }

            static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU);

            static float EaseOutBack(float x)
            {
                x = Mathf.Clamp01(x);
                const float c1 = 1.70158f, c3 = c1 + 1f;
                return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
            }
        }
    }
}
