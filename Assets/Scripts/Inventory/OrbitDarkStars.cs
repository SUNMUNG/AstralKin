using System;
using System.Collections.Generic;
using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>암흑성의 종류 (승천 규칙).</summary>
    public enum DarkStarKind : byte
    {
        None = 0,
        /// <summary>판을 시작할 때 박히는 암흑성 (승천 1·5·9단계에 하나씩 는다).</summary>
        Base = 1,
        /// <summary>맵을 깰 때 옆 빈 칸으로 번진 작은 암흑성 (승천 9단계부터).</summary>
        Spread = 2,
        /// <summary>중력 암흑성: 가장 안쪽 고리에 박히고 같은 줄기 아이템을 약하게 한다 (승천 13단계부터).</summary>
        Gravity = 3,
        /// <summary>블랙홀 핵: 핵 칸을 막는다 (승천 17단계부터).</summary>
        Core = 4,
    }

    /// <summary>
    /// 암흑성 (12/9 NK, 기획 페이지 "승천 기획 예시" ①안). 승천 단계가 있으면 블랙홀이 궤도 칸에 암흑성을 박는다.
    /// - 암흑성이 있는 칸은 아이템을 넣을 수 없다. 뺄 수도 없고(상점에서도), 판이 끝날 때까지 남는다 (12/9 NK: 정화·보상 없음).
    /// - 박히는 칸은 판마다 무작위다 (12/9 NK). 궤도가 비어 있는 판 시작에 박는다.
    /// - 암흑성이 있는 줄기는 일반 시너지 단계가 하나 낮아진다. 칸이 비어 있어 별자리 선도 거기서 끊긴다.
    /// - 고리를 돌려도 암흑성은 제자리에 있다 (잠긴 줄기처럼 건너뛰며 돈다). 암흑성이 있는 줄기는 네 칸이 다 차지 않아 잠기지 않는다.
    /// - 입구 칸 방식에서는 그 고리의 입구 칸이 암흑성이면 시계 방향 다음 칸이 그 고리의 입구가 된다.
    /// - 승천 5단계부터: 맵이 바뀔 때마다 암흑성이 같은 고리에서 시계 방향으로 한 칸씩 옮겨 간다 (그 자리 아이템과 자리를 바꾼다, 잠긴 줄기는 건너뛴다).
    /// - 승천 9단계부터: 맵을 깰 때마다 암흑성 옆(같은 고리 양옆, 같은 줄기 위아래)의 빈 칸 하나로 작은 암흑성이 번진다. 옆 칸이 다 차 있으면 번지지 않는다.
    /// - 승천 13단계부터: 중력 암흑성이 가장 안쪽 고리에 하나 박힌다. 같은 줄기 아이템의 수치와 능력치가 줄어든다. 옮겨 가지 않는다.
    /// - 승천 17단계부터: 블랙홀 핵이 핵 칸을 막는다.
    /// 단계와 수치는 MetaRules의 Ascension에 있다 (모두 TEMP).
    /// </summary>
    public partial class OrbitInventory
    {
        // [고리][바퀴살]. 핵은 [Rings][0].
        readonly DarkStarKind[][] dark =
        {
            new DarkStarKind[Spokes], new DarkStarKind[Spokes], new DarkStarKind[Spokes], new DarkStarKind[Spokes], new DarkStarKind[1]
        };

        /// <summary>암흑성을 박을 때 쓴 승천 단계. 아직 박지 않았으면(새 판, 비운 뒤) -1.</summary>
        public int DarkStarLevel { get; private set; } = -1;

        /// <summary>그 칸의 암흑성 (없으면 None).</summary>
        public DarkStarKind DarkAt(OrbitRing ring, int spoke)
        {
            var row = dark[(int)ring];
            return spoke >= 0 && spoke < row.Length ? row[spoke] : DarkStarKind.None;
        }

        /// <summary>그 칸에 암흑성이 있는지.</summary>
        public bool IsDark(OrbitRing ring, int spoke) => DarkAt(ring, spoke) != DarkStarKind.None;

        /// <summary>궤도에 있는 암흑성 수 (핵 포함).</summary>
        public int DarkStarCount
        {
            get
            {
                int n = 0;
                foreach (var row in dark)
                    foreach (var k in row)
                        if (k != DarkStarKind.None) n++;
                return n;
            }
        }

        /// <summary>그 종류의 암흑성 수.</summary>
        public int DarkStarCountOf(DarkStarKind kind)
        {
            int n = 0;
            foreach (var row in dark)
                foreach (var k in row)
                    if (k == kind) n++;
            return n;
        }

        /// <summary>그 줄기의 네 고리 칸에 암흑성이 하나라도 있는지 (핵의 블랙홀 핵은 세지 않는다).</summary>
        public bool SpokeHasDarkStar(int spoke)
        {
            if (spoke < 0 || spoke >= Spokes) return false;
            for (int r = 0; r < Rings; r++) if (dark[r][spoke] != DarkStarKind.None) return true;
            return false;
        }

        /// <summary>그 줄기에 중력 암흑성이 있는지.</summary>
        public bool SpokeHasGravityStar(int spoke)
        {
            if (spoke < 0 || spoke >= Spokes) return false;
            for (int r = 0; r < Rings; r++) if (dark[r][spoke] == DarkStarKind.Gravity) return true;
            return false;
        }

        /// <summary>그 줄기 아이템의 수치·능력치에 곱하는 배율 (중력 암흑성이 있으면 줄어든다, 없으면 1).</summary>
        public float GravityMultiplier(int spoke) =>
            SpokeHasGravityStar(spoke) ? 1f - AstralKin.Meta.Ascension.DarkStarGravityPenalty : 1f;

        /// <summary>그 고리에서 돌릴 때 움직이는 바퀴살 번호 (작은 것부터): 잠기지 않았고 암흑성도 없는 칸.</summary>
        public List<int> FreeSpokes(OrbitRing ring)
        {
            var list = new List<int>(Spokes);
            int r = (int)ring;
            if (r < 0 || r >= Rings) return list;
            for (int s = 0; s < Spokes; s++) if (!locked[s] && dark[r][s] == DarkStarKind.None) list.Add(s);
            return list;
        }

        /// <summary>
        /// 그 고리의 입구가 있는 바퀴살 번호. 설정한 줄기부터 시계 방향으로, 잠기지 않았고 암흑성도 없는 첫 칸이다.
        /// 그런 칸이 없으면 -1. 입구 규칙을 끄면 -1.
        /// </summary>
        public int GateSpokeOf(OrbitRing ring)
        {
            int r = (int)ring;
            if (!UsesEntryGate || r < 0 || r >= Rings) return -1;
            int start = Config != null ? Config.entryGateSpoke : 0;
            start = ((start % Spokes) + Spokes) % Spokes;
            for (int k = 0; k < Spokes; k++)
            {
                int s = (start + k) % Spokes;
                if (!locked[s] && dark[r][s] == DarkStarKind.None) return s;
            }
            return -1;
        }

        /// <summary>암흑성 기록만 지운다 (알리지 않는다).</summary>
        void WipeDarkStars()
        {
            foreach (var row in dark) Array.Clear(row, 0, row.Length);
            DarkStarLevel = -1;
        }

        /// <summary>
        /// 그 승천 단계의 암흑성을 박는다. 전에 있던 암흑성은 지우고 다시 박는다. 빈 칸에만 박는다 (판 시작에는 궤도가 비어 있다).
        /// rng는 칸을 고르는 무작위 (판마다 다르게).
        /// </summary>
        public void PlantDarkStars(int level, Random rng)
        {
            WipeDarkStars();
            DarkStarLevel = Math.Max(0, level);
            if (rng == null) rng = new Random();

            var empty = new List<int>(); // 고리 * Spokes + 바퀴살
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                    if (slots[r][s] == null) empty.Add(r * Spokes + s);

            int count = AstralKin.Meta.Ascension.DarkStarCount(level);
            for (int i = 0; i < count && empty.Count > 0; i++)
            {
                int pick = rng.Next(empty.Count);
                int cell = empty[pick];
                empty.RemoveAt(pick);
                dark[cell / Spokes][cell % Spokes] = DarkStarKind.Base;
            }

            if (AstralKin.Meta.Ascension.DarkStarGravity(level))
            {
                int inner = Rings - 1; // 가장 안쪽 고리
                var spots = new List<int>();
                for (int s = 0; s < Spokes; s++)
                    if (slots[inner][s] == null && dark[inner][s] == DarkStarKind.None) spots.Add(s);
                if (spots.Count > 0) dark[inner][spots[rng.Next(spots.Count)]] = DarkStarKind.Gravity;
            }

            if (AstralKin.Meta.Ascension.DarkStarCore(level) && slots[Rings][0] == null)
                dark[Rings][0] = DarkStarKind.Core;

            AfterChange();
        }

        /// <summary>
        /// 암흑성(처음 박힌 것과 번진 것)이 같은 고리에서 시계 방향으로 한 칸씩 옮겨 간다. 옮겨 간 자리의 아이템은 암흑성이 있던 칸으로 온다.
        /// 잠긴 줄기와 중력 암흑성은 건너뛴다. 옮겨 간 암흑성 수를 돌려준다.
        /// </summary>
        public int DriftDarkStars()
        {
            int total = 0;
            for (int r = 0; r < Rings; r++)
            {
                var arrived = new bool[Spokes]; // 이번에 암흑성이 옮겨 온 칸 (다시 옮기지 않는다)
                bool progress = true;
                while (progress)
                {
                    progress = false;
                    for (int s = 0; s < Spokes; s++)
                    {
                        var kind = dark[r][s];
                        if ((kind != DarkStarKind.Base && kind != DarkStarKind.Spread) || arrived[s]) continue;
                        int to = DriftTarget(r, s, arrived);
                        if (to < 0) continue;
                        dark[r][to] = kind;
                        dark[r][s] = DarkStarKind.None;
                        slots[r][s] = slots[r][to];
                        slots[r][to] = null;
                        MoveArrow(r, to, s); // 화살표 방향도 아이템을 따라간다
                        arrived[to] = true;
                        total++;
                        progress = true;
                    }
                }
            }
            if (total > 0) AfterChange();
            return total;
        }

        /// <summary>암흑성이 옮겨 갈 칸. 아직 안 움직인 다른 암흑성에 막혀 있으면 -1 (그 암흑성이 먼저 움직인 뒤 다시 본다).</summary>
        int DriftTarget(int ring, int spoke, bool[] arrived)
        {
            for (int k = 1; k < Spokes; k++)
            {
                int t = (spoke + k) % Spokes;
                if (locked[t]) continue;
                var there = dark[ring][t];
                if (there == DarkStarKind.Gravity || arrived[t]) continue;
                if (there != DarkStarKind.None) return -1;
                return t;
            }
            return -1;
        }

        /// <summary>
        /// 암흑성 옆(같은 고리 양옆, 같은 줄기 위아래 고리)의 빈 칸 하나로 작은 암흑성이 번진다.
        /// 번진 암흑성이 이미 max개이거나 옆에 빈 칸이 없으면 false.
        /// </summary>
        public bool SpreadDarkStar(Random rng, int max, out OrbitRing ring, out int spoke)
        {
            ring = OrbitRing.Outer;
            spoke = 0;
            if (DarkStarCountOf(DarkStarKind.Spread) >= max) return false;
            if (rng == null) rng = new Random();
            var spots = new List<int>();
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    if (slots[r][s] != null || dark[r][s] != DarkStarKind.None) continue;
                    if (Spreads(r, (s + 1) % Spokes) || Spreads(r, (s + Spokes - 1) % Spokes) || Spreads(r - 1, s) || Spreads(r + 1, s))
                        spots.Add(r * Spokes + s);
                }
            if (spots.Count == 0) return false;
            int cell = spots[rng.Next(spots.Count)];
            ring = (OrbitRing)(cell / Spokes);
            spoke = cell % Spokes;
            dark[cell / Spokes][spoke] = DarkStarKind.Spread;
            AfterChange();
            return true;
        }

        /// <summary>그 칸에 번질 수 있는 암흑성(처음 박힌 것, 번진 것)이 있는지.</summary>
        bool Spreads(int ring, int spoke)
        {
            if (ring < 0 || ring >= Rings) return false;
            var k = dark[ring][spoke];
            return k == DarkStarKind.Base || k == DarkStarKind.Spread;
        }
    }
}
