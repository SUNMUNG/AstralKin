using System;

namespace AstralKin.Shop
{
    /// <summary>
    /// 판 안 재화 (한 판이 끝나면 사라지는 돈). 상점(4단계)에서 쓴다.
    /// TEMP: 재화 이름은 기획서에 없어서 코드에서는 RunCurrency, 화면에서는 '재화'로 부른다.
    /// 멀티(3단계)에서 각자 갖는지 같이 쓰는지 정해지면 바꾼다.
    /// </summary>
    public static class RunCurrency
    {
        public static int Amount { get; private set; }

        /// <summary>값이 바뀔 때 (HUD 연결용).</summary>
        public static event Action Changed;

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            Amount += amount;
            Changed?.Invoke();
        }

        /// <summary>낼 수 있으면 내고 true. 모자라면 아무것도 하지 않고 false.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0 || Amount < amount) return false;
            Amount -= amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>새 판을 시작할 때.</summary>
        public static void ResetRun()
        {
            Amount = 0;
            Changed?.Invoke();
        }
    }
}
