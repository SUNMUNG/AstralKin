using System;
using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 과녁 모양 궤도 인벤토리의 규칙 (화면 없이 규칙만).
    /// - 동심원 3겹: 바깥(일반), 중간(희귀), 안쪽(전설). 겹마다 바퀴살 6칸.
    /// - 가운데 핵 1칸 (신화 전용).
    /// - 아이템 등급이 그 고리의 등급 이하일 때만 넣을 수 있다. 예: 희귀 아이템은 중간·안쪽에만.
    /// - 넣은 아이템은 뺄 수 없고(상점에서만), 위치는 고리를 돌려서만 바꾼다. 고리는 하나씩 따로 돈다.
    /// - 바퀴살 번호(0~5)가 곧 축이다: 0 공격, 1 치명, 2 속도, 3 방어, 4 흡혈, 5 행운.
    /// - 진화 단계에 따라 고리가 열린다: 1단 바깥, 2단 중간, 3단 안쪽, 히든 4단 핵.
    /// </summary>
    public class OrbitInventory
    {
        public const int Spokes = 6;

        // [고리][바퀴살]. 핵은 [3][0] 한 칸만 쓴다.
        readonly ItemData[][] slots =
        {
            new ItemData[Spokes], new ItemData[Spokes], new ItemData[Spokes], new ItemData[1]
        };

        /// <summary>지금 열려 있는 가장 안쪽 고리.</summary>
        public OrbitRing Unlocked { get; private set; } = OrbitRing.Outer;

        /// <summary>내용이 바뀌었을 때 (넣기, 빼기, 회전, 고리 열림).</summary>
        public event Action Changed;

        public static int SlotCount(OrbitRing ring) => ring == OrbitRing.Core ? 1 : Spokes;

        /// <summary>그 고리에 넣을 수 있는 가장 높은 등급.</summary>
        public static ItemGrade GradeOf(OrbitRing ring)
        {
            switch (ring)
            {
                case OrbitRing.Outer: return ItemGrade.Common;
                case OrbitRing.Middle: return ItemGrade.Rare;
                case OrbitRing.Inner: return ItemGrade.Legendary;
                default: return ItemGrade.Mythic;
            }
        }

        public bool IsUnlocked(OrbitRing ring) => ring <= Unlocked;

        public ItemData Get(OrbitRing ring, int spoke)
        {
            var row = slots[(int)ring];
            return spoke >= 0 && spoke < row.Length ? row[spoke] : null;
        }

        /// <summary>이 아이템을 이 칸에 넣을 수 있는지.</summary>
        public bool CanPlace(ItemData item, OrbitRing ring, int spoke)
        {
            if (item == null || !IsUnlocked(ring)) return false;
            if (spoke < 0 || spoke >= SlotCount(ring)) return false;
            if (slots[(int)ring][spoke] != null) return false;
            if (ring == OrbitRing.Core) return item.grade == ItemGrade.Mythic; // 핵은 신화 전용
            return item.grade <= GradeOf(ring);
        }

        /// <summary>이 아이템을 넣을 수 있는 칸이 하나라도 있는지.</summary>
        public bool HasRoomFor(ItemData item)
        {
            for (int r = 0; r < slots.Length; r++)
                for (int s = 0; s < slots[r].Length; s++)
                    if (CanPlace(item, (OrbitRing)r, s)) return true;
            return false;
        }

        public bool Place(ItemData item, OrbitRing ring, int spoke)
        {
            if (!CanPlace(item, ring, spoke)) return false;
            slots[(int)ring][spoke] = item;
            Changed?.Invoke();
            return true;
        }

        /// <summary>칸에서 아이템을 뺀다 (상점 전용 기능에서만 부른다). 뺀 아이템을 돌려준다.</summary>
        public ItemData Remove(OrbitRing ring, int spoke)
        {
            var item = Get(ring, spoke);
            if (item == null) return null;
            slots[(int)ring][spoke] = null;
            Changed?.Invoke();
            return item;
        }

        /// <summary>고리 하나를 한 칸 돌린다. direction이 +1이면 시계 방향(바퀴살 번호가 커지는 쪽). 핵은 돌지 않는다.</summary>
        public bool Rotate(OrbitRing ring, int direction)
        {
            if (ring == OrbitRing.Core || !IsUnlocked(ring) || direction == 0) return false;
            var row = slots[(int)ring];
            var moved = new ItemData[Spokes];
            int step = direction > 0 ? 1 : -1;
            for (int s = 0; s < Spokes; s++)
                moved[((s + step) % Spokes + Spokes) % Spokes] = row[s];
            Array.Copy(moved, row, Spokes);
            Changed?.Invoke();
            return true;
        }

        /// <summary>진화로 고리가 열렸을 때.</summary>
        public void SetUnlocked(OrbitRing ring)
        {
            if (ring == Unlocked) return;
            Unlocked = ring;
            Changed?.Invoke();
        }

        /// <summary>
        /// 한 축에 들어간 아이템 수치의 합 (바깥·중간·안쪽 고리의 같은 바퀴살 칸).
        /// 닫힌 고리의 아이템과, 이 캐릭터에게 효과가 없는 전용 아이템은 세지 않는다.
        /// TEMP: 핵 아이템의 효과는 기획 미정이라 어느 축에도 더하지 않는다.
        /// </summary>
        public float AxisValueSum(OrbitAxis axis, CharacterDefinition character)
        {
            float sum = 0f;
            for (int r = 0; r < 3; r++)
            {
                if (!IsUnlocked((OrbitRing)r)) continue;
                var item = slots[r][(int)axis];
                if (item != null && item.WorksFor(character)) sum += item.value;
            }
            return sum;
        }

        /// <summary>모두 비운다 (새 판 시작).</summary>
        public void Clear()
        {
            foreach (var row in slots) Array.Clear(row, 0, row.Length);
            Unlocked = OrbitRing.Outer;
            Changed?.Invoke();
        }
    }
}
