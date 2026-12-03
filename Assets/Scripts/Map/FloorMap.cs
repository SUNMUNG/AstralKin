namespace AstralKin.Map
{
    /// <summary>방 종류. 전투, 특수 4종(상점·보물·진화·엘리트), 보스, 시작 방, 히든 맵(3·4맵의 숨겨진 방. 값 7 = Room.HiddenTag).</summary>
    public enum NodeType : byte { Combat, Shop, Treasure, Evolution, Elite, Boss, Start, Hidden }

    /// <summary>
    /// 방 종류의 이름.
    /// 테스트 기획(Q18): 노드 지도(칸 11개를 차례로 고르는 방식)를 빼고 FloorLayout(이어진 방들)을 쓴다.
    /// 예전 칸 생성기는 여기서 지웠다.
    /// </summary>
    public static class FloorMap
    {
        /// <summary>방 종류의 화면 이름.</summary>
        public static string NameOf(NodeType type) => type switch
        {
            NodeType.Combat => "전투",
            NodeType.Shop => "상점",
            NodeType.Treasure => "보물의 방",
            NodeType.Evolution => "진화의 방",
            NodeType.Elite => "엘리트",
            NodeType.Boss => "보스",
            NodeType.Start => "시작",
            NodeType.Hidden => "히든 맵",
            _ => type.ToString()
        };
    }
}
