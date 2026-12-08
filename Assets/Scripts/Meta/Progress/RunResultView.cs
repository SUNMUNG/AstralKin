using System;
using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Map;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 판 결과 화면 (12/8 SH, 금빛 장식). 예전에는 MetaView가 IMGUI로 그렸다. 내용·문구·별빛 계산은 그대로다.
    /// 금테 창 + 금빛 큰 제목, 맵·시간·승천 한 줄, 점선, 별빛 줄(깬 맵·보스·첫 처치·블랙홀·강화), 점선, 받은 별빛·보유, 엔딩·승천·다음 맵 안내, 확인 버튼.
    /// 언제 뜨고 닫히는지는 MetaView가 정한다 (Show / Hide).
    /// </summary>
    public class RunResultView : MonoBehaviour
    {
        const int WinW = 300;
        const int Pad = 26;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        GameObject holder;
        RunResult shown;
        Action onClose;

        public static RunResultView Create(Transform parent, Action onClose)
        {
            var go = new GameObject("RunResultView (판 결과)");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RunResultView>();
            view.onClose = onClose;
            return view;
        }

        void Awake()
        {
            kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 220, out scaler); // HUD·인벤토리·정보창 위
        }

        void Update() => MenuKit.UpdateScale(scaler);

        /// <summary>결과를 보여 준다 (같은 결과면 다시 만들지 않는다). null이면 닫는다.</summary>
        public void Sync(RunResult r)
        {
            if (r == shown) return;
            shown = r;
            if (holder != null) Destroy(holder);
            holder = null;
            if (r != null) Build(r);
        }

        void Build(RunResult r)
        {
            MenuKit.EnsureEventSystem();
            holder = kit.Rect(root, "Result", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight)).gameObject;
            var page = (RectTransform)holder.transform;
            kit.Dim(page, 0.72f);

            // 줄을 먼저 모아 창 높이를 정한다 (아래에서 위로 쌓지 않고, 위에서부터 y를 내려가며 놓는다)
            var rows = new List<(string what, int amount)>
            {
                ($"깬 맵 {r.Maps}", r.Maps * MetaRules.PerMapClear),
                ($"잡은 보스 {r.Bosses}", r.Bosses * MetaRules.PerBossKill),
            };
            if (r.FirstKills > 0) rows.Add(($"보스 첫 처치 {r.FirstKills}", r.FirstKills * MetaRules.FirstBossKill));
            if (r.BlackHole) rows.Add(("블랙홀 클리어", MetaRules.BlackHoleClear));
            if (r.BonusStarlight > 0) rows.Add(("별빛 획득 강화", r.BonusStarlight));

            var notes = new List<(string text, Color color)>();
            if (r.FirstEnding) notes.Add(("엔딩: 블랙홀이 걷히고 마을 하늘이 조금 밝아졌다. 승천이 열렸다.", MenuKit.LabelText));
            if (r.TrueEnding) notes.Add(("진짜 엔딩: 마을 하늘에 별이 모두 돌아왔다.", MenuKit.LabelText));
            if (r.AscensionOpened > 0) notes.Add(($"승천 {r.AscensionOpened}단계가 열렸다: {MetaRules.AscensionRules[r.AscensionOpened - 1]}", MenuKit.Yellow));
            if (r.Reason == RunResult.End.Cleared && !r.BlackHole && r.LastMap < MetaRules.LastMap)
                notes.Add(($"다음 맵({MetaRules.MapName(r.LastMap + 1)})은 별빛 제단의 '맵과 승천'에서 연다.", MenuKit.LabelText));

            // 글 줄 수를 대강 잰다 (10px 글, 안쪽 너비에서 감긴다)
            const float inner = WinW - Pad * 2;
            var probe = kit.Para(page, "Probe", Vector2.zero, new Vector2(inner, 12), "");
            float notesH = 0;
            foreach (var n in notes)
            {
                probe.text = n.text;
                notesH += Mathf.Ceil(probe.preferredHeight) + 4;
            }
            Destroy(probe.gameObject);

            float h = 22 + 26 + 14 + 10 + rows.Count * 20 + 10 + 40 + notesH + 50;
            h = Mathf.Clamp(Mathf.Round(h), 200, MenuKit.RefHeight - 20);
            var pos = new Vector2((MenuKit.RefWidth - WinW) / 2, Mathf.Round((MenuKit.RefHeight - h) / 2f));
            var win = kit.Window(page, "Window", pos, new Vector2(WinW, h), "");

            float y = h - 22;
            // 제목: 금빛 큰 글자 (24px = 12px의 2배라 번지지 않는다)
            string head = r.Reason == RunResult.End.Cleared ? (r.BlackHole ? "블랙홀 클리어!" : $"{MetaRules.MapName(r.LastMap)}까지 클리어!")
                : r.Reason == RunResult.End.Wiped ? "모두 쓰러졌다" : "판이 끝났다";
            y -= 26;
            var title = kit.OutlinedLabel(win, "Head", new Vector2(0, y), new Vector2(WinW, 26), head, TextAnchor.MiddleCenter, MenuKit.FontSize,
                r.Reason == RunResult.End.Wiped ? MenuKit.Coral : MenuKit.Yellow, true);
            title.fontSize = UiFont.Body * 2;
            y -= 14;
            kit.Label(win, "Sub", new Vector2(0, y), new Vector2(WinW, 12),
                $"{MetaRules.MapName(r.LastMap)}  ·  {RunDirector.FormatTime(r.Seconds)}" + (r.Ascension > 0 ? $"  ·  승천 {r.Ascension}단계" : ""),
                TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
            y -= 8;
            kit.DotLine(win, "Line1", new Vector2(Pad - 4, y), inner + 8);

            y -= 2;
            foreach (var (what, amount) in rows)
            {
                y -= 20;
                kit.Label(win, "Row", new Vector2(Pad, y), new Vector2(inner, 14), what, TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.LabelText);
                kit.Label(win, "Amount", new Vector2(Pad, y), new Vector2(inner, 14), $"+{amount}", TextAnchor.MiddleRight, MenuKit.FontSize, MenuKit.Cyan);
            }
            y -= 8;
            kit.DotLine(win, "Line2", new Vector2(Pad - 4, y), inner + 8);

            y -= 20;
            kit.Label(win, "Total", new Vector2(Pad, y), new Vector2(inner, 14), $"받은 {MetaRules.Currency}", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            kit.Label(win, "TotalAmount", new Vector2(Pad, y), new Vector2(inner, 14), $"+{r.TotalStarlight}", TextAnchor.MiddleRight, MenuKit.FontSize, MenuKit.Cyan, true);
            y -= 14;
            kit.Label(win, "Owned", new Vector2(Pad, y), new Vector2(inner, 12), $"보유 {MetaSave.Starlight}", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);

            y -= 6;
            foreach (var (text, color) in notes)
            {
                var t = kit.Para(win, "Note", new Vector2(Pad, y), new Vector2(inner, 12), text, MenuKit.SmallSize, color);
                t.rectTransform.pivot = new Vector2(0, 1);
                t.rectTransform.anchoredPosition = new Vector2(Pad, y);
                y -= Mathf.Ceil(t.preferredHeight) + 4;
            }

            kit.Button(win, "Ok", new Vector2((WinW - 96) / 2, 14), new Vector2(96, 21), "확인", () => onClose?.Invoke());
        }
    }
}
