using System;
using System.Collections.Generic;

namespace AstralKin.Map
{
    /// <summary>갈래 지도의 노드 하나: 어떤 방(던전)인지와 테마, 다음 칸에서 이어지는 노드들.</summary>
    public sealed class RouteNode
    {
        public readonly int Layer;
        public readonly int Index;
        public readonly NodeType Type;
        /// <summary>던전 테마 번호 (DungeonThemeSet 순서: 0 별가루 숲 … 5 블랙홀).</summary>
        public readonly int Theme;
        /// <summary>지도 위 세로 자리 (0 아래 ~ 1 위).</summary>
        public readonly float Position;
        public readonly List<int> Next = new List<int>();

        public RouteNode(int layer, int index, NodeType type, int theme, float position)
        {
            Layer = layer;
            Index = index;
            Type = type;
            Theme = theme;
            Position = position;
        }
    }

    /// <summary>
    /// 한 층의 갈래 지도 (슬레이 더 스파이어처럼 칸마다 노드가 2~3개 있고 선으로 이어진다).
    /// 칸 순서와 종류는 SH의 FloorMap 규칙을 그대로 따른다 (11칸: 전투 6, 특수 4, 보스 1. 1층 2번째 칸은 진화의 방).
    /// - 전투 칸: 전투 던전 2~3개 (테마만 다르다).
    /// - 특수 칸: FloorMap이 고른 두 종류 + (3개일 때) 전투 던전 하나.
    /// - 진화의 방·보스 칸: 노드 1개 (모든 길이 모인다).
    /// - 노드마다 던전 테마가 붙는다. 층 테마가 정해진 층은 모두 그 테마, 아니면 같은 칸의 노드끼리 테마가 겹치지 않게 섞는다.
    /// 같은 seed면 모든 PC에서 같은 지도가 나온다.
    /// TEMP (NK 12/2): 칸마다 노드 수(2~3), 선 잇는 규칙, 테마 고르는 규칙(층 테마가 없으면 6개 중 무작위)은 기획서에 없어서 임시로 정했다.
    /// </summary>
    public sealed class RouteMap
    {
        public const int ThemeCount = 6;

        public readonly int Floor;
        public readonly int Seed;
        /// <summary>칸 종류 뼈대 (SH FloorMap).</summary>
        public readonly FloorMap Steps;
        public readonly IReadOnlyList<IReadOnlyList<RouteNode>> Layers;

        public int LayerCount => Layers.Count;

        RouteMap(int floor, int seed, FloorMap steps, List<IReadOnlyList<RouteNode>> layers)
        {
            Floor = floor;
            Seed = seed;
            Steps = steps;
            Layers = layers;
        }

        /// <summary>
        /// 층마다 정해진 던전 테마 (테마 번호: 0 별가루 숲, 1 달의 뒷면, 2 성운 바다, 3 고리 잔해 지대, 4 스러지는 별, 5 블랙홀).
        /// 정해진 층은 모든 노드가 그 테마다. 표에 없는 층(-1)은 테마가 섞여 나온다.
        /// TEMP (NK 12/2): 1층 = 고리 잔해 지대 (임시). 2층부터는 아직 정하지 않았다.
        /// </summary>
        static readonly int[] FloorThemes = { 3 };

        public static int ThemeOfFloor(int floor) =>
            floor >= 1 && floor <= FloorThemes.Length ? FloorThemes[floor - 1] : -1;

        public RouteNode Node(int layer, int index) =>
            layer >= 0 && layer < Layers.Count && index >= 0 && index < Layers[layer].Count ? Layers[layer][index] : null;

        public static RouteMap Generate(int floor, int seed)
        {
            var steps = FloorMap.Generate(floor, seed);
            var rng = new Random(seed * 31 + floor * 977 + 13);
            var layers = new List<IReadOnlyList<RouteNode>>(steps.Steps.Count);

            for (int l = 0; l < steps.Steps.Count; l++)
            {
                var options = steps.Steps[l].Options;
                var types = new List<NodeType>();
                bool single = options[0] == NodeType.Boss || options[0] == NodeType.Evolution;
                if (single) types.Add(options[0]);
                else if (options[0] == NodeType.Combat)
                {
                    int n = rng.Next(2, 4);
                    for (int i = 0; i < n; i++) types.Add(NodeType.Combat);
                }
                else
                {
                    types.AddRange(options);
                    if (rng.Next(2) == 0) types.Add(NodeType.Combat);
                    Shuffle(types, rng);
                }

                var themes = new List<int>();
                int floorTheme = ThemeOfFloor(floor);
                if (floorTheme >= 0) themes.Add(floorTheme);
                else
                {
                    for (int t = 0; t < ThemeCount; t++) themes.Add(t);
                    Shuffle(themes, rng);
                }

                var layer = new List<RouteNode>(types.Count);
                for (int i = 0; i < types.Count; i++)
                    layer.Add(new RouteNode(l, i, types[i], themes[i % themes.Count], (i + 1f) / (types.Count + 1f)));
                layers.Add(layer);
            }

            // 선 잇기: 각 노드는 다음 칸에서 높이가 가장 가까운 노드와 잇고, 반쯤은 옆 노드와도 잇는다.
            // 그 뒤 들어오는 선이 없는 노드는 가장 가까운 앞 노드와 잇는다.
            for (int l = 0; l + 1 < layers.Count; l++)
            {
                var a = layers[l];
                var b = layers[l + 1];
                var incoming = new bool[b.Count];
                foreach (var node in a)
                {
                    int near = Nearest(b, node.Position);
                    Link(node, near, incoming);
                    if (b.Count > 1 && rng.Next(2) == 0)
                    {
                        int side = b[near].Position < node.Position ? near + 1 : near - 1;
                        if (side >= 0 && side < b.Count) Link(node, side, incoming);
                    }
                }
                for (int j = 0; j < b.Count; j++)
                {
                    if (incoming[j]) continue;
                    var from = a[Nearest(a, b[j].Position)];
                    Link(from, j, incoming);
                }
                foreach (var node in a) node.Next.Sort();
            }
            return new RouteMap(floor, seed, steps, layers);
        }

        static void Link(RouteNode from, int to, bool[] incoming)
        {
            if (!from.Next.Contains(to)) from.Next.Add(to);
            incoming[to] = true;
        }

        static int Nearest(IReadOnlyList<RouteNode> layer, float position)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < layer.Count; i++)
            {
                float d = Math.Abs(layer[i].Position - position);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
