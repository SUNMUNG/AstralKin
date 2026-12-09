using System.Collections.Generic;
using UnityEngine;
using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 별자리 잇기 (12/9 NK 시험, 기획 페이지 "별자리 잇기 기획"). OrbitMode가 Constellation일 때만 켜진다.
    /// - 고리 칸 아이템마다 화살표가 하나 있다. 화살표는 늘 이웃 고리의 칸을 가리키고, 방향은 태그로 정한다:
    ///   별 = 바깥 고리 같은 줄기, 달 = 안쪽 고리 같은 줄기, 오로라 = 바깥 고리 시계 방향 다음 줄기,
    ///   성운 = 안쪽 고리 시계 방향 다음 줄기, 태양 = 바깥 고리 반시계 방향 다음 줄기, 공허 = 안쪽 고리 반시계 방향 다음 줄기.
    ///   가장 안쪽 고리에서 안쪽을 가리키면 핵을 가리킨다. 바깥 고리에서 바깥을 가리키면 아무것도 없다.
    ///   태그가 없는 아이템(인장 등)과 핵 아이템은 화살표가 없다 (가리킴은 받는다).
    /// - 가리킨 칸에 아이템이 있으면 선으로 이어진다. 화살표를 따라가며 이어진 줄이 "별자리 선"이다.
    ///   선은 아무도 가리키지 않는 아이템에서 시작해 끊기는 곳(빈 칸, 핵, 이미 지난 칸)까지 간다.
    /// - 선 위 아이템(핵 제외)의 수치가 오른다: 길이 2 +10%, 3 +20%, 4 +35%, 5 이상 +50%, 핵까지 닿으면 +15% 더 (OrbitConfig, TEMP).
    ///   두 아이템이 서로를 가리키면(쌍성) 둘 다 +25%. 한 아이템이 여러 선에 걸치면 가장 큰 값 하나만 받는다.
    /// - 같은 고리 안의 이웃은 돌려도 그대로지만, 화살표는 늘 다른 고리를 가리키므로 고리를 돌리면 선이 이어지고 끊긴다.
    /// - 12/9 NK: 별자리를 많이 이을수록 기본 스탯도 오른다. 이음 수 = 선마다 (아이템 수 - 1), 핵까지 닿은 선은 +1, 쌍성은 1.
    ///   이음 하나마다 최대 체력 +2%, 물리·마법 공격력 +1.5%, 방어 +1 (OrbitConfig, TEMP. 공격력은 12/9 밸런스로 2 → 1.5). PlayerInventory가 플레이어 보너스에 넣는다.
    /// TEMP: 방향 규칙, 수치 모두 기획서에 없는 시험값이다.
    /// </summary>
    public partial class OrbitInventory
    {
        /// <summary>별자리 선 하나. Cells는 화살표 순서대로 (고리 번호, 바퀴살). 핵은 (Rings, 0).</summary>
        public sealed class Constellation
        {
            public readonly List<Vector2Int> Cells = new List<Vector2Int>();
            /// <summary>마지막 칸이 핵인지.</summary>
            public bool ReachesCore;
            /// <summary>서로를 가리키는 두 아이템 (쌍성).</summary>
            public bool Pair;
            /// <summary>선 위 아이템이 받는 수치 보너스 (%).</summary>
            public float BonusPercent;
            /// <summary>선 위 아이템 수 (핵 포함).</summary>
            public int Length => Cells.Count;
        }

        readonly List<Constellation> constellations = new List<Constellation>();
        readonly float[][] constellationBonus =
        {
            new float[Spokes], new float[Spokes], new float[Spokes], new float[Spokes]
        };

        /// <summary>지금 이어진 별자리 이음 수 (선마다 아이템 수 - 1, 핵까지 닿으면 +1). 꺼져 있으면 0.</summary>
        public int ConstellationLinks { get; private set; }

        /// <summary>별자리 이음으로 오르는 최대 체력 % (TEMP).</summary>
        public float ConstellationHealthPercent => ConstellationLinks * (Config != null ? Config.constellationHealthPerLink : 2f);
        /// <summary>별자리 이음으로 오르는 물리·마법 공격력 % (TEMP).</summary>
        public float ConstellationAttackPercent => ConstellationLinks * (Config != null ? Config.constellationAttackPerLink : 1.5f);
        /// <summary>별자리 이음으로 오르는 방어력 (TEMP. 방어 1 = 받는 피해 -1%).</summary>
        public float ConstellationDefense => ConstellationLinks * (Config != null ? Config.constellationDefensePerLink : 1f);

        /// <summary>별자리 잇기를 쓰는지.</summary>
        public bool UsesConstellation => OrbitMode.IsConstellation;

        /// <summary>지금 이어진 별자리 선들 (긴 것부터). 별자리 잇기가 꺼져 있으면 비어 있다.</summary>
        public IReadOnlyList<Constellation> Constellations => constellations;

        /// <summary>그 칸 아이템이 별자리 선으로 받는 수치 보너스 (%). 꺼져 있거나 빈 칸, 핵이면 0.</summary>
        public float ConstellationPercent(OrbitRing ring, int spoke)
        {
            int r = (int)ring;
            if (r < 0 || r >= Rings || spoke < 0 || spoke >= Spokes) return 0f;
            return constellationBonus[r][spoke];
        }

        /// <summary>그 칸에서 가장 긴 별자리 선 (없으면 null). 툴팁에 쓴다.</summary>
        public Constellation ConstellationAt(OrbitRing ring, int spoke)
        {
            var cell = new Vector2Int((int)ring, spoke);
            foreach (var c in constellations)
                if (c.Cells.Contains(cell)) return c;
            return null;
        }

        /// <summary>
        /// 그 칸 아이템의 화살표가 가리키는 칸. 가리키는 칸이 없으면(화살표 없음, 바깥 밖) false.
        /// 가리킨 칸이 비어 있어도 true다 (화면에 화살표를 그릴 때 쓴다). 핵은 (Rings, 0).
        /// </summary>
        public bool ArrowTarget(int ring, int spoke, out Vector2Int target)
        {
            target = default;
            var item = ActiveAt(ring, spoke);
            if (item == null || item.tag == ItemTag.None) return false;
            ArrowDirection(item.tag, out int dr, out int ds);
            int nr = ring + dr;
            if (nr < 0) return false;
            if (nr >= Rings) { target = new Vector2Int(Rings, 0); return true; }
            target = new Vector2Int(nr, ((spoke + ds) % Spokes + Spokes) % Spokes);
            return true;
        }

        /// <summary>태그의 화살표 방향. dr -1 = 바깥 고리로, +1 = 안쪽 고리로. ds +1 = 시계 방향 다음 줄기.</summary>
        public static void ArrowDirection(ItemTag tag, out int dr, out int ds)
        {
            switch (tag)
            {
                case ItemTag.Star: dr = -1; ds = 0; break;
                case ItemTag.Moon: dr = 1; ds = 0; break;
                case ItemTag.Aurora: dr = -1; ds = 1; break;
                case ItemTag.Nebula: dr = 1; ds = 1; break;
                case ItemTag.Sun: dr = -1; ds = -1; break;
                case ItemTag.Void: dr = 1; ds = -1; break;
                default: dr = 0; ds = 0; break;
            }
        }

        /// <summary>그 칸에 효과가 있는 아이템이 있는지 (핵 포함).</summary>
        bool Occupied(Vector2Int cell)
        {
            if (cell.x == Rings) { var core = slots[Rings][0]; return IsUnlocked(OrbitRing.Core) && core != null && core.WorksFor(Character); }
            return ActiveAt(cell.x, cell.y) != null;
        }

        /// <summary>이 칸의 화살표가 아이템이 있는 칸을 가리키면 그 칸.</summary>
        bool Link(Vector2Int from, out Vector2Int to)
        {
            to = default;
            if (from.x >= Rings) return false; // 핵은 화살표가 없다
            return ArrowTarget(from.x, from.y, out to) && Occupied(to);
        }

        /// <summary>별자리 선과 칸별 보너스를 다시 계산한다 (내용이 바뀔 때마다).</summary>
        void RebuildConstellations()
        {
            constellations.Clear();
            ConstellationLinks = 0;
            foreach (var row in constellationBonus) System.Array.Clear(row, 0, row.Length);
            if (!UsesConstellation) return;

            // 가리킴을 받는 칸 세기
            var incoming = new HashSet<Vector2Int>();
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                    if (Link(new Vector2Int(r, s), out var to)) incoming.Add(to);

            // 아무도 가리키지 않는 아이템에서 시작하는 선
            var inLine = new HashSet<Vector2Int>();
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    var start = new Vector2Int(r, s);
                    if (ActiveAt(r, s) == null || incoming.Contains(start)) continue;
                    var c = new Constellation();
                    c.Cells.Add(start);
                    var seen = new HashSet<Vector2Int> { start };
                    var cur = start;
                    while (Link(cur, out var next) && seen.Add(next))
                    {
                        c.Cells.Add(next);
                        cur = next;
                    }
                    if (c.Length < 2) continue;
                    c.ReachesCore = c.Cells[c.Length - 1].x == Rings;
                    c.BonusPercent = LineBonus(c.Length) + (c.ReachesCore ? CoreBonus : 0f);
                    constellations.Add(c);
                    foreach (var cell in c.Cells) inLine.Add(cell);
                }

            // 쌍성: 서로를 가리키는 두 아이템 (다른 선에 들지 않은 것만)
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    var a = new Vector2Int(r, s);
                    if (inLine.Contains(a) || !Link(a, out var b) || b.x >= Rings || inLine.Contains(b)) continue;
                    if (!Link(b, out var back) || back != a) continue;
                    var c = new Constellation { Pair = true, BonusPercent = PairBonus };
                    c.Cells.Add(a);
                    c.Cells.Add(b);
                    constellations.Add(c);
                    inLine.Add(a);
                    inLine.Add(b);
                }

            constellations.Sort((x, y) => y.Length.CompareTo(x.Length));
            foreach (var c in constellations) ConstellationLinks += c.Length - 1 + (c.ReachesCore ? 1 : 0);
            foreach (var c in constellations)
                foreach (var cell in c.Cells)
                    if (cell.x < Rings) constellationBonus[cell.x][cell.y] = Mathf.Max(constellationBonus[cell.x][cell.y], c.BonusPercent);
        }

        float LineBonus(int length)
        {
            var table = Config != null && Config.constellationBonus != null && Config.constellationBonus.Length > 0
                ? Config.constellationBonus : new[] { 0f, 0f, 10f, 20f, 35f, 50f };
            return table[Mathf.Clamp(length, 0, table.Length - 1)];
        }

        float CoreBonus => Config != null ? Config.constellationCoreBonus : 15f;
        float PairBonus => Config != null ? Config.constellationPairBonus : 25f;
    }
}
