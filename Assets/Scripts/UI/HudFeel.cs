using AstralKin.Vfx;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// HUD 손맛 (GameFeel 9·11번, 12/10). Hud가 만들고 매 프레임 부른다. 값은 Hud가 읽은 것을 그대로 받는다 (보여 주기만 한다).
    /// - 체력바 흰 덩어리: 체력이 깎이면 깎인 만큼이 밝은 덩어리로 잠깐 남았다가 줄어든다. 깎이는 순간 막대가 좌우로 1px 떤다.
    /// - 체력이 30% 아래면 화면 가장자리가 붉게 천천히 뛴다 (PostFx.Danger, 후처리 비네트). 옵션 '번쩍임 줄이기'면 뛰지 않고 그대로 붉다.
    /// - 재화가 늘면 재화 판이 1px 톡 올라갔다 내려온다.
    /// 수치는 모두 TEMP(미정이라 임시값).
    /// </summary>
    public class HudFeel
    {
        const float ChunkHold = 0.35f;       // 흰 덩어리가 그대로 있는 시간
        const float ChunkShrink = 0.9f;      // 그 뒤 1초에 줄어드는 양 (막대 전체 = 1)
        const float ShakeTime = 0.16f;
        const float LowHealth = 0.3f;
        const float BumpTime = 0.09f;
        static readonly Color ChunkColor = new Color(1f, 0.965f, 0.784f); // #fff6c8

        readonly Image fill, chunk;
        readonly RectTransform frame;       // 금빛 막대의 틀 (떨릴 때 통째로 움직인다). 예전 막대면 null.
        readonly RectTransform chip;
        float shown = -1f, chunkValue, holdUntil, shakeUntil, shakeApplied;
        int lastAmount = int.MinValue;
        float bumpUntil, bumpApplied;
        float danger;

        public HudFeel(Image healthFill, RectTransform currencyChip)
        {
            fill = healthFill;
            chip = currencyChip;
            if (fill == null) return;
            // 흰 덩어리: 체력 채움과 같은 자리·같은 모양으로, 채움 바로 뒤(바탕 위)에 둔다
            var go = new GameObject("HealthChunk", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            var src = fill.rectTransform;
            rt.SetParent(src.parent, false);
            rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
            rt.anchoredPosition = src.anchoredPosition; rt.sizeDelta = src.sizeDelta;
            rt.SetSiblingIndex(src.GetSiblingIndex());
            chunk = go.AddComponent<Image>();
            chunk.sprite = fill.sprite;
            chunk.color = ChunkColor;
            chunk.raycastTarget = false;
            chunk.type = Image.Type.Filled;
            chunk.fillMethod = Image.FillMethod.Horizontal;
            chunk.fillOrigin = fill.fillOrigin;
            chunk.fillAmount = 0f;
            chunk.enabled = false;
            if (src.parent != null && src.parent.name == "Health") frame = (RectTransform)src.parent;
        }

        /// <summary>매 프레임. ratio = 체력 비율 (내 캐릭터가 없으면 음수), down = 쓰러져 있는지, amount = 지금 재화.</summary>
        public void Tick(float ratio, bool down, int amount)
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            bool on = GameFeel.On(GameFeel.HealthJuice);

            // 체력 낮을 때 화면 가장자리
            float wantDanger = 0f;
            if (on && ratio >= 0f && ratio < LowHealth && ratio > 0f && !down)
                wantDanger = ScreenJuice.ReduceFlashing ? 0.7f : 0.6f + 0.4f * Mathf.Sin(now * 4.2f);
            danger = Mathf.MoveTowards(danger, wantDanger, dt * 3f);
            PostFx.Danger = danger;

            // 재화 판
            if (chip != null)
            {
                if (lastAmount != int.MinValue && amount > lastAmount && GameFeel.On(GameFeel.CoinPop)) bumpUntil = now + BumpTime;
                lastAmount = amount;
                Offset(chip, ref bumpApplied, now < bumpUntil ? 1f : 0f, true);
            }

            if (chunk == null) return;
            if (ratio < 0f || !on)
            {
                shown = -1f;
                chunkValue = 0f;
                chunk.enabled = false;
                if (frame != null) Offset(frame, ref shakeApplied, 0f, false);
                return;
            }
            if (shown < 0f) { shown = ratio; chunkValue = ratio; }
            if (ratio < shown - 0.001f)
            {
                // 깎였다: 덩어리는 깎이기 전 자리에 남긴다 (이미 줄어드는 중이면 그 자리에서 이어서)
                chunkValue = Mathf.Max(chunkValue, shown);
                holdUntil = now + ChunkHold;
                shakeUntil = now + ShakeTime;
            }
            shown = ratio;
            if (chunkValue > ratio && now >= holdUntil) chunkValue = Mathf.Max(ratio, chunkValue - ChunkShrink * dt);
            if (chunkValue < ratio) chunkValue = ratio;
            bool show = chunkValue > ratio + 0.001f;
            if (chunk.enabled != show) chunk.enabled = show;
            if (show) chunk.fillAmount = chunkValue;

            if (frame != null)
            {
                float want = now < shakeUntil ? (Mathf.FloorToInt(now / 0.03f) % 2 == 0 ? 1f : -1f) : 0f;
                Offset(frame, ref shakeApplied, want, false);
            }
        }

        // 다른 코드가 자리를 다시 잡아도 어긋나지 않게, 더한 만큼만 기억했다가 뺀다.
        static void Offset(RectTransform rt, ref float applied, float want, bool vertical)
        {
            if (Mathf.Approximately(want, applied)) return;
            float d = want - applied;
            rt.anchoredPosition += vertical ? new Vector2(0f, d) : new Vector2(d, 0f);
            applied = want;
        }
    }
}
