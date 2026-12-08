using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 옵션 '다른 사람 이펙트': 같은 판의 동료가 쓴 공격·스킬 이펙트를 내 화면에서 얼마나 보일지.
    /// 내 캐릭터의 이펙트와 적·피해 판정은 바뀌지 않는다. 동료의 몸 동작(공격 자세, 구르기)도 그대로 보인다.
    /// 값은 GameSettings가 저장·불러오기 한다.
    /// </summary>
    public static class OtherPlayerFx
    {
        public enum Level { All = 0, Reduced = 1, Off = 2 }

        public static Level Current = Level.All;

        /// <summary>TEMP(미정이라 임시값): '줄임'일 때 이펙트 불투명도.</summary>
        public const float ReducedAlpha = 0.35f;

        /// <summary>동료 이펙트에 곱할 불투명도 (전부 1, 줄임 0.35, 끔 0).</summary>
        public static float Alpha => Current == Level.Off ? 0f : Current == Level.Reduced ? ReducedAlpha : 1f;

        public static bool Hidden => Current == Level.Off;

        public static Color Dim(Color c)
        {
            c.a *= Alpha;
            return c;
        }
    }
}
