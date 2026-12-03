using System;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 상자 조각 (테스트 기획 Q3, 16-3): 전투 방을 깰 때마다 조각이 쌓이고, 다 모이면 상자가 확정으로 나온다.
    /// 4조각에 상자 1개. 전투 방을 깨면 +1, 맞지 않고 깨면 +1 더, 엘리트 방은 +2.
    /// 상자가 사람마다 따로라서(질답지 9-5 "각자 드랍") 조각도 PC마다 따로 센다. 네트워크로 보내지 않는다.
    /// </summary>
    public static class ChestPieces
    {
        /// <summary>상자 하나에 필요한 조각 수 (16-3). 승천 규칙 5가 5로 바꾼다.</summary>
        public static int Needed = 4;

        public static int Amount { get; private set; }
        /// <summary>마지막으로 받은 조각 수와 그때 (HUD가 잠깐 보여 준다).</summary>
        public static int LastGain { get; private set; }
        public static bool LastGainNoHit { get; private set; }
        public static float LastGainAt { get; private set; } = -100f;

        /// <summary>조각을 하나 더 받을 확률 (0~1)을 알려 주는 곳 (행운, Q15). 비어 있으면 0.</summary>
        public static Func<float> BonusChance;

        public static event Action Changed;

        public static void ResetRun()
        {
            Amount = 0;
            LastGain = 0;
            LastGainAt = -100f;
            Changed?.Invoke();
        }

        /// <summary>조각을 더하고, 다 모여서 나온 상자 수를 돌려준다.</summary>
        public static int Add(int pieces, bool noHit = false)
        {
            if (pieces <= 0) return 0;
            float bonus = BonusChance != null ? BonusChance() : 0f;
            if (bonus > 0f && UnityEngine.Random.value < bonus)
            {
                pieces++;
                Debug.Log($"[ChestPieces] 행운으로 조각 +1 (확률 {bonus * 100f:0.#}%)");
            }
            int needed = Mathf.Max(1, Needed);
            Amount += pieces;
            int chests = Amount / needed;
            Amount %= needed;
            LastGain = pieces;
            LastGainNoHit = noHit;
            LastGainAt = Time.unscaledTime;
            Changed?.Invoke();
            return chests;
        }
    }

    /// <summary>
    /// 뽑기 (테스트 기획 Q24, 16-3): 상점에서 재화를 내면 등급이 랜덤인 아이템이 나온다.
    /// 값은 뽑을 때마다 오르고, 맵이 바뀌면 첫 값으로 돌아간다. 사람마다 따로 센다.
    /// </summary>
    public static class GachaState
    {
        /// <summary>이번 맵에서 뽑은 횟수.</summary>
        public static int Pulls { get; private set; }
        public static void ResetMap() => Pulls = 0;
        public static void CountPull() => Pulls++;
    }
}
