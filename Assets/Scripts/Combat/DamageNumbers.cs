using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 맞을 때 머리 위로 떠오르는 피해 숫자.
    ///  - 적이 맞음: 흰 숫자. 치명타는 2배 크기 금색 숫자 + 별.
    ///  - 내 캐릭터가 맞음: 붉은 숫자.
    ///  - 동료가 낸 피해·동료가 받은 피해: 같은 모양을 옅게 (옵션 '피해 숫자'에서 '내 것만'이면 숨김).
    /// 숫자 그림은 Assets/Art/UI/DamageNumbers/Resources/DamageDigits.png (PixelLab 글꼴의 숫자 모양에 팔레트 색과 남색 1px 테두리).
    /// 화면 그림은 월드 좌표의 SpriteRenderer라 Pixel Perfect Camera와 같은 픽셀 격자에 맞춰 그린다.
    /// 판정·피해 계산에는 아무 영향이 없다 (보이기만 한다).
    /// </summary>
    public static class DamageNumbers
    {
        public enum Mode { All = 0, MineOnly = 1, Off = 2 }
        public enum Kind { Normal, Crit, Hurt }

        /// <summary>옵션 '피해 숫자': 전부 / 내 것만 / 끔. GameSettings가 저장·불러오기 한다.</summary>
        public static Mode Current = Mode.All;

        /// <summary>남(동료)의 숫자를 얼마나 옅게 그릴지.</summary>
        public const float OthersAlpha = 0.55f;

        // ---- 치명타 표시 ----
        // 치명타는 PlayerCombat.Outgoing에서 정해지지만, 피해는 여러 곳에서 DamageInfo로 만들어져 적에게 간다.
        // 공용 데이터(DamageInfo)를 바꾸지 않으려고, 치명타로 나온 피해값을 잠깐 적어 두었다가
        // 적이 같은 값으로 맞으면 치명타로 본다 (치명타 배율이 곱해진 값이라 우연히 겹칠 일이 거의 없다).
        // 한 번의 치명타 검기가 여러 적을 맞힐 수 있어서, 맞춰도 지우지 않고 시간이 지나면 지운다.
        struct CritMark { public float Amount; public float Until; }
        static readonly List<CritMark> critMarks = new List<CritMark>();
        const float CritMarkSeconds = 3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => critMarks.Clear();

        /// <summary>치명타로 나온 최종 피해값을 적어 둔다 (PlayerCombat.CritTag가 부른다).</summary>
        public static void MarkCrit(float amount)
        {
            float now = Time.time;
            critMarks.RemoveAll(m => m.Until < now);
            if (critMarks.Count >= 64) critMarks.RemoveAt(0);
            critMarks.Add(new CritMark { Amount = amount, Until = now + CritMarkSeconds });
        }

        /// <summary>이 피해값이 최근 치명타로 나온 값이면 true.</summary>
        public static bool IsCrit(float amount)
        {
            float now = Time.time;
            for (int i = 0; i < critMarks.Count; i++)
            {
                var m = critMarks[i];
                if (m.Until < now) continue;
                if (Mathf.Abs(m.Amount - amount) <= 0.001f * Mathf.Max(1f, amount)) return true;
            }
            return false;
        }

        /// <summary>
        /// 맞은 것의 머리 위: 몸 그림(자식 중 첫 SpriteRenderer, HitFlash·Enemy.visual과 같은 규칙)에서
        /// 실제로 칠해진 부분의 윗변 + 2px. 캔버스 위쪽 빈 여백(64px 캐릭터는 80px 캔버스)은 빼고 잰다.
        /// 그림이 없으면 위치 + 1유닛.
        /// </summary>
        public static Vector2 HeadOf(Component target)
        {
            Vector2 pos = target.transform.position;
            var body = target.GetComponentInChildren<SpriteRenderer>();
            if (body == null || body.sprite == null) return pos + Vector2.up;
            // Tight 메시면 꼭짓점이 그림 윤곽을 따라가서 머리 꼭대기에 가깝다 (FullRect면 캔버스 윗변과 같다).
            var verts = body.sprite.vertices;
            float top = float.MinValue;
            var t = body.transform;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = t.TransformPoint(verts[i]).y;
                if (y > top) top = y;
            }
            if (top == float.MinValue) top = body.bounds.max.y;
            return new Vector2(pos.x, top + HeadGap / 32f);
        }

        /// <summary>머리 꼭대기와 숫자 바닥 사이 (게임 픽셀).</summary>
        const float HeadGap = 2f;

        /// <summary>
        /// 숫자 하나를 띄운다. at = 맞은 것의 머리 위(월드 좌표). mine = 내가 낸 피해이거나 내가 받은 피해.
        /// 0.5 미만은 띄우지 않는다. 숫자는 올림한 정수.
        /// </summary>
        public static void Show(Vector2 at, float amount, Kind kind, bool mine)
        {
            if (Current == Mode.Off) return;
            if (!mine && Current == Mode.MineOnly) return;
            if (amount < 0.5f) return;
            DamageNumberView.Spawn(at, Mathf.Max(1, Mathf.RoundToInt(amount)), kind, mine ? 1f : OthersAlpha);
        }
    }
}
