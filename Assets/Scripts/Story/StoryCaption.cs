using System.Collections.Generic;
using AstralKin.GameUI;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.Story
{
    /// <summary>
    /// 플레이를 멈추지 않고 화면에 잠깐 뜨는 이야기 글 (12/12 NK: 스토리 3안). 이 PC에만 보인다.
    /// - 자막: 화면 아래 가운데 한두 줄 (보스가 나타날 때의 한마디, 최종 보스의 말). 여러 개가 오면 차례로 보여 준다.
    /// - 맵 이름 카드: 화면 위쪽 가운데에 맵 이름과 한 줄 (맵에 들어설 때).
    /// TEMP: 자리·보이는 시간은 임시 값이다.
    /// </summary>
    public class StoryCaption : MonoBehaviour
    {
        const float CaptionY = 92f;
        const float CardY = 250f;
        const float FadeIn = 0.35f, FadeOut = 0.6f;

        struct Line
        {
            public string Speaker, Text;
            public float Seconds;
        }

        static StoryCaption instance;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        readonly Queue<Line> queue = new Queue<Line>();

        CanvasGroup captionGroup;
        Image captionBack;
        Text captionSpeaker, captionText;
        float captionStart, captionEnd;

        CanvasGroup cardGroup;
        Text cardTitle, cardLine;
        Image cardRule;
        float cardStart = -1f, cardEnd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => instance = null;

        static StoryCaption Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("StoryCaption (이야기 자막)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StoryCaption>();
            return instance;
        }

        /// <summary>자막 한 줄을 줄 세운다. speaker가 비어 있으면 해설. seconds가 0이면 글 길이에 맞춘다.</summary>
        public static void Say(string speaker, string text, float seconds = 0f)
        {
            if (string.IsNullOrEmpty(text) || StoryView.Muted) return;
            if (seconds <= 0f) seconds = Mathf.Clamp(1.6f + text.Length * 0.09f, 2.6f, 6f);
            Ensure().queue.Enqueue(new Line { Speaker = speaker ?? "", Text = text, Seconds = seconds });
        }

        /// <summary>맵 이름 카드를 띄운다 (이미 떠 있으면 바꾼다).</summary>
        public static void Card(string title, string line, float seconds = 4.2f)
        {
            if (StoryView.Muted) return;
            var c = Ensure();
            c.cardTitle.text = title ?? "";
            c.cardLine.text = line ?? "";
            float w = Mathf.Max(96f, Mathf.Max(MenuKit.TextWidth(c.cardTitle), MenuKit.TextWidth(c.cardLine)) + 28f);
            c.cardRule.rectTransform.sizeDelta = new Vector2(w, 1);
            c.cardRule.rectTransform.anchoredPosition = new Vector2(Mathf.Round((MenuKit.RefWidth - w) / 2f), CardY - 3);
            c.cardStart = Time.unscaledTime;
            c.cardEnd = c.cardStart + seconds;
        }

        /// <summary>떠 있는 자막·카드와 기다리는 자막을 모두 지운다 (판이 끝났을 때).</summary>
        public static void Clear()
        {
            if (instance == null) return;
            instance.queue.Clear();
            instance.captionEnd = 0f;
            instance.cardStart = -1f;
            instance.captionGroup.alpha = 0f;
            instance.cardGroup.alpha = 0f;
        }

        void Awake()
        {
            kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 96, out scaler); // 마을 안내(90)·HUD 위, 큰 지도(110)·창들 아래
            var raycaster = GetComponent<GraphicRaycaster>();
            if (raycaster != null) raycaster.enabled = false; // 클릭을 받지 않는다

            var cap = kit.Rect(root, "Caption", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight));
            captionGroup = cap.gameObject.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0f;
            captionGroup.blocksRaycasts = false;
            captionBack = kit.Box(cap, "Back", Vector2.zero, new Vector2(10, 10), MenuKit.Shade);
            captionSpeaker = kit.OutlinedLabel(cap, "Speaker", new Vector2(0, CaptionY + 15), new Vector2(MenuKit.RefWidth, 12), "", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.Gold);
            captionText = kit.OutlinedLabel(cap, "Text", new Vector2(0, CaptionY), new Vector2(MenuKit.RefWidth, 14), "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor);

            var card = kit.Rect(root, "Card", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight));
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;
            cardTitle = kit.OutlinedLabel(card, "Title", new Vector2(0, CardY), new Vector2(MenuKit.RefWidth, 14), "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.Gold, true);
            cardRule = kit.Box(card, "Rule", new Vector2(0, CardY - 3), new Vector2(96, 1), MenuKit.Gold);
            cardLine = kit.OutlinedLabel(card, "Line", new Vector2(0, CardY - 20), new Vector2(MenuKit.RefWidth, 12), "", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.LabelText);
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            float now = Time.unscaledTime;
            bool hidden = StoryView.InCutscene; // 컷신이 화면을 덮는 동안은 숨긴다

            if (now >= captionEnd && queue.Count > 0 && !hidden)
            {
                var line = queue.Dequeue();
                captionSpeaker.text = line.Speaker;
                captionText.text = line.Text;
                float w = Mathf.Max(MenuKit.TextWidth(captionText), MenuKit.TextWidth(captionSpeaker)) + 24f;
                bool named = !string.IsNullOrEmpty(line.Speaker);
                float h = named ? 34f : 20f;
                captionBack.rectTransform.sizeDelta = new Vector2(w, h);
                captionBack.rectTransform.anchoredPosition = new Vector2(Mathf.Round((MenuKit.RefWidth - w) / 2f), CaptionY - 3);
                captionStart = now;
                captionEnd = now + line.Seconds;
            }
            captionGroup.alpha = hidden ? 0f : Envelope(now, captionStart, captionEnd);
            cardGroup.alpha = hidden || cardStart < 0f ? 0f : Envelope(now, cardStart, cardEnd);
        }

        static float Envelope(float now, float start, float end)
        {
            if (now >= end || now < start) return 0f;
            return Mathf.Min(Mathf.Clamp01((now - start) / FadeIn), Mathf.Clamp01((end - now) / FadeOut));
        }
    }
}
