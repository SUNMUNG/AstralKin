using AstralKin.Combat;
using AstralKin.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 고르기 카드의 아이템 등급 연출 (12/12 NK: "상자에서 3개가 떴을 때 전설 등이 나오면 거기서도 연출").
    /// 바닥에 떨어질 때의 등장 연출(ItemReveal)과 같은 PixelLab 그림을 카드의 그림 칸에서 한 번 재생한다.
    /// - 희귀 이상만: 일반은 카드가 많아 연출이 묻히고 화면만 어지러워서 뺐다. 그래서 등급 연출이 있으면 '좋은 것이 떴다'는 뜻이 된다.
    /// - 아이콘은 빛이 터지는 순간 칸 아래에서 튀어 오른다 (그 전에는 숨긴다). 카드가 여러 장이면 왼쪽부터 조금씩 늦게.
    /// - 전설·신화: 처음 터질 때 '좋은 아이템' 소리를 한 번 내고, 연출이 끝난 뒤에도 카드 바깥에 등급 색 테가 천천히 깜빡인다.
    /// - F1 치트 창의 '등장 연출 끄기'를 같이 따른다.
    /// 그림은 1픽셀 = 게임 1픽셀 (늘리지 않는다). 전설·신화 기둥은 카드 위로 조금 넘친다 (제목 리본 뒤로 들어간다).
    /// TEMP: 카드 사이 간격 시간, 테 깜빡임 속도는 임시값.
    /// </summary>
    public class ChoiceCardReveal : MonoBehaviour
    {
        /// <summary>이 등급부터 카드 연출을 넣는다.</summary>
        public const ItemGrade MinGrade = ItemGrade.Rare;
        const float Stagger = 0.18f;    // TEMP: 카드끼리 시작 간격 (초)
        const float PopTime = 0.22f;    // 아이콘이 튀어 올라 자리 잡는 시간 (초)
        const float AuraPeriod = 1.6f;  // TEMP: 등급 테가 한 번 깜빡이는 시간 (초)

        static float lastSoundTime = -10f;

        Image back, front, icon;
        Image[] aura;
        Color auraColor;
        Sprite[] backFrames, frontFrames;
        float fps, delay, popAt, lift, time;
        Vector2 iconHome;
        bool popped, loud, done, soundTried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lastSoundTime = -10f;

        /// <summary>
        /// 카드 하나에 연출을 붙인다. 카드 안을 다 그린 뒤에 부른다 (앞쪽 그림이 카드 맨 위에 오게).
        /// content = 카드 안 판(왼쪽 아래 기준), slot = 그림 칸, icon = 칸 안의 아이템 그림, order = 카드 번호(0부터).
        /// </summary>
        public static void Attach(RectTransform content, RectTransform slot, Image icon, ItemData item, int order, Vector2 cardSize)
        {
            if (content == null || slot == null || item == null || !ItemReveal.Enabled) return;
            int g = ItemReveal.GradeIndex(item);
            if (g < (int)MinGrade) return;
            var look = ItemReveal.LookOf(item);
            var backFrames = ItemFxArt.Frames(look.Back);
            var frontFrames = ItemFxArt.Frames(look.Front);
            if (backFrames == null || frontFrames == null) return;

            // 바닥 자리 = 아이콘 가운데에서 '아이콘 높이'만큼 아래 (바닥 연출과 같은 비율)
            Vector2 center = icon != null
                ? icon.rectTransform.anchoredPosition + icon.rectTransform.sizeDelta / 2f
                : slot.sizeDelta / 2f;
            Vector2 ground = new Vector2(Mathf.Floor(center.x), Mathf.Floor(center.y - look.IconLift));
            // 그림 왼쪽 아래 = 바닥 자리 - 기준점 (기준점은 왼쪽 위에서 잰 픽셀)
            Vector2 sheetOffset = new Vector2(-look.Back.Ax, -(look.Back.H - look.Back.Ay));
            var size = new Vector2(look.Back.W, look.Back.H);

            var back = NewImage(slot, "GradeRevealBack", ground + sheetOffset, size);
            if (icon != null) back.transform.SetSiblingIndex(icon.transform.GetSiblingIndex()); // 아이콘 뒤
            var front = NewImage(content, "GradeRevealFront", slot.anchoredPosition + ground + sheetOffset, size);

            var fx = front.gameObject.AddComponent<ChoiceCardReveal>();
            fx.back = back;
            fx.front = front;
            fx.icon = icon;
            fx.backFrames = backFrames;
            fx.frontFrames = frontFrames;
            fx.fps = Mathf.Max(1f, look.Back.Fps);
            fx.delay = order * Stagger;
            fx.popAt = fx.delay + look.Duration * look.PopAt;
            fx.lift = look.IconLift;
            fx.loud = g >= (int)ItemGrade.Legendary;

            if (icon != null)
            {
                // 가운데를 기준으로 커지게 (자리는 그대로)
                var rt = icon.rectTransform;
                fx.iconHome = rt.anchoredPosition + rt.sizeDelta / 2f;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = fx.iconHome;
                icon.enabled = false;
            }

            if (fx.loud)
            {
                // 전설·신화: 카드 바깥 1px 등급 색 테 (마우스를 올렸을 때의 노란 테 바로 안쪽)
                fx.auraColor = MenuKit.GradeColor(item);
                float w = cardSize.x, h = cardSize.y;
                fx.aura = new[]
                {
                    NewImage(content, "AuraT", new Vector2(-1, h), new Vector2(w + 2, 1)),
                    NewImage(content, "AuraB", new Vector2(-1, -1), new Vector2(w + 2, 1)),
                    NewImage(content, "AuraL", new Vector2(-1, 0), new Vector2(1, h)),
                    NewImage(content, "AuraR", new Vector2(w, 0), new Vector2(1, h)),
                };
                foreach (var a in fx.aura) a.enabled = false;
            }
            fx.Apply();
        }

        static Image NewImage(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        void Update()
        {
            // 고르는 동안 게임이 멈춰 있을 수도 있어서 실제 시간으로 센다
            time += Time.unscaledDeltaTime;
            Apply();
        }

        void Apply()
        {
            // 그림 칸 넘기기 (한 번만)
            if (!done)
            {
                float t = time - delay;
                int f = t < 0f ? -1 : Mathf.FloorToInt(t * fps);
                bool on = f >= 0 && f < backFrames.Length;
                SetFrame(back, backFrames, f, on);
                SetFrame(front, frontFrames, f, on && f < frontFrames.Length);
                if (f >= backFrames.Length) done = true;
            }

            // 아이콘: 빛이 터지는 순간 바닥 자리에서 튀어 올라 원래 자리에 앉는다
            if (icon != null && time >= popAt)
            {
                icon.enabled = true;
                float u = Mathf.Clamp01((time - popAt) / PopTime);
                if (!popped || u < 1f)
                {
                    float h = -lift + lift * EaseOutBack(u);
                    icon.rectTransform.anchoredPosition = new Vector2(iconHome.x, Mathf.Round(iconHome.y + h));
                    icon.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(u * 1.6f));
                }
                popped = true;
            }

            if (loud && !soundTried && time >= popAt)
            {
                soundTried = true;
                // 전설 카드가 여러 장이어도 한 번만
                if (Time.unscaledTime - lastSoundTime > 0.5f)
                {
                    lastSoundTime = Time.unscaledTime;
                    AstralKin.Sound.Sfx.Play("item_get_high");
                }
            }

            // 전설·신화 테: 터진 뒤부터 천천히 깜빡인다
            if (aura != null && time >= popAt)
            {
                float k = 0.55f + 0.45f * Mathf.Cos((time - popAt) * Mathf.PI * 2f / AuraPeriod);
                var c = new Color(auraColor.r, auraColor.g, auraColor.b, k);
                foreach (var a in aura)
                {
                    if (a == null) continue;
                    a.enabled = true;
                    a.color = c;
                }
            }
        }

        static void SetFrame(Image img, Sprite[] frames, int f, bool on)
        {
            if (img == null) return;
            img.enabled = on;
            if (on) img.sprite = frames[f];
        }

        static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
