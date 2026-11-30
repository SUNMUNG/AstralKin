using System;
using System.Collections.Generic;

namespace AstralKin.Map
{
    /// <summary>노드 종류. 전투, 특수 4종(상점·보물·진화·엘리트), 보스.</summary>
    public enum NodeType : byte { Combat, Shop, Treasure, Evolution, Elite, Boss }

    /// <summary>지도 한 칸: 고를 수 있는 노드 1~2개.</summary>
    public sealed class MapStep
    {
        public readonly NodeType[] Options;
        public MapStep(params NodeType[] options) => Options = options;
        public bool IsFork => Options.Length > 1;
    }

    /// <summary>
    /// 한 층의 노드 지도 (SH 개발 기획서 4단계, 질답지 3-1·3-2·3-5·3-6).
    /// - 한 판에 지나가는 칸이 11개: 전투 6, 특수 4, 보스 1 (보스는 맨 끝).
    /// - 첫 칸은 전투로 고정. 1층은 2번째 칸이 진화의 방, 2층부터는 특수 칸 중 랜덤 위치.
    /// - 진화의 방 칸은 갈림길 없이 하나. 나머지 특수 칸은 상점·보물·엘리트 중 2개를 보여 주고 하나를 고른다 (방 종류만 보여 줌).
    /// 같은 seed면 모든 PC에서 같은 지도가 나온다 (방장이 seed만 보내면 된다).
    /// </summary>
    public sealed class FloorMap
    {
        public const int CombatSteps = 6;
        public const int SpecialSteps = 4;
        public const int StepCount = CombatSteps + SpecialSteps + 1;

        static readonly NodeType[] ForkPool = { NodeType.Shop, NodeType.Treasure, NodeType.Elite };

        public readonly int Floor;
        public readonly int Seed;
        public readonly IReadOnlyList<MapStep> Steps;

        FloorMap(int floor, int seed, List<MapStep> steps)
        {
            Floor = floor;
            Seed = seed;
            Steps = steps;
        }

        public static FloorMap Generate(int floor, int seed)
        {
            var rng = new Random(seed ^ (floor * 7919));
            // 1~9번째 칸(0부터 셈, 0번은 전투, 10번은 보스) 중 4칸을 특수 칸으로.
            var middle = new List<int>();
            for (int i = 1; i < StepCount - 1; i++) middle.Add(i);
            var special = new List<int>();
            int evolutionStep;
            if (floor == 1)
            {
                evolutionStep = 1;
                special.Add(1);
                middle.Remove(1);
            }
            else evolutionStep = -1;
            while (special.Count < SpecialSteps)
            {
                int pick = middle[rng.Next(middle.Count)];
                middle.Remove(pick);
                special.Add(pick);
            }
            if (evolutionStep < 0) evolutionStep = special[rng.Next(special.Count)];

            var steps = new List<MapStep>(StepCount);
            for (int i = 0; i < StepCount; i++)
            {
                if (i == StepCount - 1) steps.Add(new MapStep(NodeType.Boss));
                else if (i == evolutionStep) steps.Add(new MapStep(NodeType.Evolution));
                else if (special.Contains(i))
                {
                    int a = rng.Next(ForkPool.Length);
                    int b = (a + 1 + rng.Next(ForkPool.Length - 1)) % ForkPool.Length;
                    steps.Add(new MapStep(ForkPool[a], ForkPool[b]));
                }
                else steps.Add(new MapStep(NodeType.Combat));
            }
            return new FloorMap(floor, seed, steps);
        }

        /// <summary>노드 종류의 화면 이름.</summary>
        public static string NameOf(NodeType type) => type switch
        {
            NodeType.Combat => "전투",
            NodeType.Shop => "상점",
            NodeType.Treasure => "보물의 방",
            NodeType.Evolution => "진화의 방",
            NodeType.Elite => "엘리트",
            NodeType.Boss => "보스",
            _ => type.ToString()
        };

        /// <summary>이 노드에서 지나가는 방 수 (전투 노드는 방 2개, 나머지는 1개).</summary>
        public static int RoomsIn(NodeType type) => type == NodeType.Combat ? 2 : 1;
    }
}
