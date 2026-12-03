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
        public int removePrice = 25;
        [Tooltip("상점 하나에서 뺄 수 있는 횟수. TEMP")]
        public int removeLimit = 1;

        [Header("팔기 (질답지 7-5)")]
        [Tooltip("등급별 파는 값 (일반, 희귀, 전설, 신화). NK의 분해 값(5·15·40·100)보다 조금 더 받는다. TEMP")]
        public int[] sellPrice = { 8, 22, 60, 150 };

        [Header("뽑기 (테스트 기획 Q24, 16-3)")]
        [Tooltip("첫 값")]
        public int gachaBaseCost = 30;
        [Tooltip("뽑을 때마다 값에 곱하는 수. 맵이 바뀌면 첫 값으로 돌아간다")]
        public float gachaMultiplier = 1.5f;

        [Header("진화의 돌 (테스트 기획 Q11, 16-3)")]
        [Tooltip("상점에 진화의 돌이 놓일 확률 (0~1)")]
        [Range(0f, 1f)] public float stoneChance = 0.15f;
        [Tooltip("진화의 돌 값 = 전설 아이템 값 × 이 수")]
        public float stonePriceMultiplier = 2f;

        [Header("떠돌이 상인 (테스트 기획 Q25, 16-3)")]
        [Tooltip("물건 수")]
        public int merchantStock = 3;
        [Tooltip("물건 칸마다 신화 등급이 놓일 확률 (0~1)")]
        [Range(0f, 1f)] public float merchantMythicChance = 0.15f;
        [Tooltip("물건 칸마다 진화의 돌이 놓일 확률 (0~1)")]
        [Range(0f, 1f)] public float merchantStoneChance = 0.10f;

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
