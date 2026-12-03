namespace AstralKin.Shop
{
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
