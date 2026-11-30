namespace AstralKin.Player
{
    /// <summary>
    /// 아이템(궤도 인벤토리의 6축)으로 받는 보너스. 단위는 %.
    /// 인벤토리가 값을 넣고, 이동·전투·체력 코드가 읽는다.
    /// </summary>
    public class PlayerBonuses
    {
        /// <summary>공격: 주는 피해 +%</summary>
        public float DamagePercent;
        /// <summary>치명: 치명타 확률 %</summary>
        public float CritChancePercent;
        /// <summary>치명타가 났을 때 피해 배율</summary>
        public float CritMultiplier = 1.5f;
        /// <summary>속도: 이동 속도 +%</summary>
        public float MoveSpeedPercent;
        /// <summary>방어: 받는 피해 -%</summary>
        public float DamageReductionPercent;
        /// <summary>흡혈: 준 피해의 %만큼 체력 회복</summary>
        public float LifestealPercent;
        /// <summary>행운: 값만 저장 (효과는 나중에)</summary>
        public float Luck;

        public void Clear()
        {
            DamagePercent = CritChancePercent = MoveSpeedPercent = DamageReductionPercent = LifestealPercent = Luck = 0f;
            CritMultiplier = 1.5f;
        }
    }
}
