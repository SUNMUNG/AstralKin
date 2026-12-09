using AstralKin.Inventory;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 상점 수치. 밸런스는 코드를 열지 않고 이 에셋에서 고친다.
    /// 리롤 비용(처음 10, 그다음 20, 40… 2배씩)은 질답지 7-4에서 정해졌다. 나머지는 모두 TEMP (기획서에 수치 없음).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Shop Config", fileName = "ShopConfig")]
    public class ShopConfig : ScriptableObject
    {
        [Header("아이템")]
        [Tooltip("상점에 놓이는 아이템 수. TEMP")]
        public int stockCount = 4;
        [Tooltip("등급별 값 (일반, 희귀, 전설, 신화). TEMP")]
        public int[] itemPrice = { 20, 45, 90, 180 };
        [Tooltip("이 등급까지만 판다 (신화는 핵에만 들어가서 상점에서는 안 판다). TEMP")]
        public ItemGrade maxGradeForSale = ItemGrade.Legendary;

        [Header("리롤 (질답지 7-4)")]
        public int rerollBaseCost = 10;
        [Tooltip("리롤할 때마다 비용에 곱하는 수")]
        public int rerollMultiplier = 2;

        [Header("회복")]
        public int healPrice = 30;
        [Tooltip("최대 체력의 몇 %를 회복하는지 (0~1). TEMP")]
        [Range(0f, 1f)] public float healFraction = 0.3f;
        [Tooltip("상점 하나에서 회복할 수 있는 횟수. TEMP")]
        public int healLimit = 2;

        [Header("궤도에서 빼기 (질답지 5-13: 상점에서 재화를 내고, 상점마다 횟수 제한)")]
        [Tooltip("TEMP (12/9 밸런스): 25 → 15. 궤도 25칸이 2~3맵에 다 차서 그 뒤로는 빼야만 바꿔 넣을 수 있는데, 값과 횟수가 빡빡해 빌드를 고치기 어려웠다")]
        public int removePrice = 15;
        [Tooltip("상점 하나에서 뺄 수 있는 횟수. TEMP (12/9 밸런스: 1 → 2)")]
        public int removeLimit = 2;

        [Header("팔기 (질답지 7-5)")]
        [Tooltip("등급별 파는 값 (일반, 희귀, 전설, 신화). TEMP (12/7 밸런스 봇: 예전 8·22·60·150은 전설 67%·신화 83%라 4맵부터 팔기만으로 재화가 700~870 남았다 → 8·20·40·80). 12/9 밸런스: 사는 값의 50%로 맞췄다 (10·22·45·90). 어디서나 되는 분해(5·12·25·50)보다 상점에서 파는 쪽이 늘 이득이다")]
        public int[] sellPrice = { 10, 22, 45, 90 };

        [Header("뽑기: 상점의 슬롯머신 (테스트 기획 Q24, 16-3)")]
        [Tooltip("첫 값")]
        public int gachaBaseCost = 30;
        [Tooltip("뽑을 때마다 값에 곱하는 수. 맵이 바뀌면 첫 값으로 돌아간다")]
        public float gachaMultiplier = 1.5f;

        [Header("진화의 돌 (테스트 기획 Q11, 16-3)")]
        [Tooltip("상점에 진화의 돌이 놓일 확률 (0~1)")]
        [Range(0f, 1f)] public float stoneChance = 0.15f;
        [Tooltip("진화의 돌 값 = 전설 아이템 값 × 이 수")]
        public float stonePriceMultiplier = 2f;

        public int PriceOf(ItemData item)
        {
            if (item == null || itemPrice == null || itemPrice.Length == 0) return 0;
            if (item.kind == ItemKind.EvolutionStone)
                return Scaled(itemPrice[Mathf.Clamp((int)ItemGrade.Legendary, 0, itemPrice.Length - 1)] * stonePriceMultiplier);
            return Scaled(itemPrice[Mathf.Clamp((int)item.grade, 0, itemPrice.Length - 1)]);
        }

        /// <summary>승천 규칙 3(상점 값 +20%)을 넣은 값.</summary>
        static int Scaled(float price) => Mathf.RoundToInt(price * AstralKin.Shared.RunModifiers.ShopPriceMultiplier);

        public int SellPriceOf(ItemData item)
        {
            if (item == null || sellPrice == null || sellPrice.Length == 0) return 0;
            return sellPrice[Mathf.Clamp((int)item.grade, 0, sellPrice.Length - 1)];
        }

        /// <summary>이번 맵에서 pullsDone번 뽑은 뒤의 뽑기 값 (30, 45, 68, 101…).</summary>
        public int GachaCost(int pullsDone)
        {
            double cost = gachaBaseCost;
            // 승천 규칙 9: 뽑기 값이 2배씩 오른다
            float mul = Mathf.Max(1f, gachaMultiplier, AstralKin.Shared.RunModifiers.GachaMultiplierMin);
            for (int i = 0; i < pullsDone; i++) cost *= mul;
            return (int)System.Math.Min(System.Math.Round(cost), 99999);
        }

        public int RerollCost(int rerollsDone)
        {
            // 선택지 해금 "첫 리롤 무료": 첫 번째는 0, 그다음부터 원래 값으로 오른다
            if (AstralKin.Shared.RunModifiers.FreeFirstReroll)
            {
                if (rerollsDone <= 0) return 0;
                rerollsDone--;
            }
            long cost = Mathf.Max(rerollBaseCost, AstralKin.Shared.RunModifiers.RerollBaseMin); // 승천 규칙 13: 20부터
            for (int i = 0; i < rerollsDone; i++) cost *= Mathf.Max(1, rerollMultiplier);
            return (int)Mathf.Min(cost, 99999);
        }
    }
}
