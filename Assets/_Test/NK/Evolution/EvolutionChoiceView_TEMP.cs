using System;
using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: 진화 갈래를 고르는 임시 화면 (글자와 버튼만). SH가 UI 방식을 정하면 정식 화면으로 교체한다.
    /// 정식 화면도 IEvolutionChoiceView만 구현해서 EvolutionChoiceUI.View에 넣으면 된다.
    /// 버튼을 누르거나 숫자 키 1, 2로 고른다.
    /// </summary>
    public class EvolutionChoiceView_TEMP : MonoBehaviour, IEvolutionChoiceView
    {
        /// <summary>자동 시험용: 켜면 화면이 뜨고 0.5초 뒤 AutoPickIndex번 갈래를 고른다.</summary>
        public static bool AutoPick;
        public static int AutoPickIndex;

        string header;
        IReadOnlyList<EvolutionOption> options;
        Action<int> onChosen;
        float shownAt;
        GUIStyle titleStyle;
        GUIStyle textStyle;

        public bool IsOpen => options != null;

        void OnEnable()
        {
            EvolutionChoiceUI.View = this;
        }

        void OnDisable()
        {
            if (ReferenceEquals(EvolutionChoiceUI.View, this)) EvolutionChoiceUI.View = null;
        }

        public void Show(string header, IReadOnlyList<EvolutionOption> options, Action<int> onChosen)
        {
            this.header = header;
            this.options = options;
            this.onChosen = onChosen;
            shownAt = Time.unscaledTime;
        }

        public void Hide()
        {
            options = null;
            onChosen = null;
        }

        /// <summary>갈래를 고른다 (버튼, 숫자 키, 자동 시험이 부른다).</summary>
        public void Choose(int index)
        {
            if (options == null || index < 0 || index >= options.Count) return;
            var callback = onChosen;
            Hide();
            callback?.Invoke(index);
        }

        void Update()
        {
            if (options == null) return;
            if (AutoPick && Time.unscaledTime - shownAt > 0.5f)
            {
                Choose(Mathf.Clamp(AutoPickIndex, 0, options.Count - 1));
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Choose(0);
            else if (kb.digit2Key.wasPressedThisFrame) Choose(1);
        }

        void OnGUI()
        {
            if (options == null) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = Color.white } };
            }
            float cardW = 260f, cardH = 300f, gap = 24f;
            float totalW = options.Count * cardW + (options.Count - 1) * gap;
            float x0 = (Screen.width - totalW) * 0.5f;
            float y0 = (Screen.height - cardH) * 0.5f;

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, y0 - 50f, Screen.width, 36f), header + " (TEMP screen)", titleStyle);

            for (int i = 0; i < options.Count; i++)
            {
                var o = options[i];
                var card = new Rect(x0 + i * (cardW + gap), y0, cardW, cardH);
                GUI.color = new Color(0.12f, 0.12f, 0.22f, 0.95f);
                GUI.DrawTexture(card, Texture2D.whiteTexture);
                GUI.color = Color.white;

                if (o.Preview != null)
                {
                    var tex = o.Preview.texture;
                    var r = o.Preview.textureRect;
                    var uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
                    GUI.color = o.Tint;
                    GUI.DrawTextureWithTexCoords(new Rect(card.x + (cardW - 128f) * 0.5f, card.y + 12f, 128f, 128f), tex, uv);
                    GUI.color = Color.white;
                }
                GUI.Label(new Rect(card.x, card.y + 144f, cardW, 30f), o.Title, titleStyle);
                GUI.Label(new Rect(card.x + 10f, card.y + 178f, cardW - 20f, 70f), o.Description, textStyle);
                if (GUI.Button(new Rect(card.x + 40f, card.y + cardH - 44f, cardW - 80f, 32f), $"Choose [{i + 1}]"))
                {
                    Choose(i); // 고르면 화면이 닫히고 options가 비워지므로 여기서 그리기를 멈춘다
                    return;
                }
            }
        }
    }
}
