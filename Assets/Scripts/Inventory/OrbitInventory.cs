using System;
using System.Collections.Generic;
using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 과녁 모양 궤도 인벤토리의 규칙 (화면 없이 규칙만).
    /// - 동심원 4겹 (12/2 NK: 3겹 → 4겹, 궤도 칸 19 → 25): 바깥에서부터 Outer·Middle·Inner·Innermost. 겹마다 바퀴살 6칸.
    /// - 패시브 아이템(직업 전용 포함)은 등급과 상관없이 네 고리의 빈 칸 어디에나 넣을 수 있고, 네 고리는 처음(1단)부터 모두 쓸 수 있다.
    /// - 가운데 핵 1칸: 신화 등급만 들어가고, 히든 4단으로 진화해야 열린다.
    /// - 넣은 아이템은 뺄 수 없고(상점에서만), 위치는 고리를 돌려서만 바꾼다. 고리는 하나씩 따로 돈다.
    /// - 바퀴살 번호(0~5)가 곧 축이다: 0 공격, 1 치명, 2 속도, 3 방어, 4 흡혈, 5 행운.
    ///
    /// 빙고 (기획서 7단계, 처음부터 적용 — NK 12/1 결정):
    /// - 바퀴살 빙고: 같은 바퀴살의 네 고리 칸이 모두 같은 태그면 그 축 ×1.2. 핵 칸 태그까지 같으면 ×1.44.
    ///   TEMP: 고리가 4겹이 되면서 줄기 빙고에 필요한 칸도 3 → 4로 늘었다 (기획 확인 필요).
    /// - 궤도 빙고: 한 고리 6칸이 모두 같은 태그면 그 고리 아이템 수치 ×1.5.
    /// - 인장(그 캐릭터에게 효과가 있는 직업 전용 아이템)은 어느 태그로도 인정된다 (와일드).
    ///
    /// 줄기 고정:
    /// - 바퀴살 빙고가 완성되면 그 줄기(네 고리 칸)가 잠긴다. 잠긴 칸은 고리를 돌려도 움직이지 않고, 나머지 칸이 건너뛰며 돈다.
    /// - 잠긴 아이템은 뺄 수 없다 (상점에서도).
    /// - 잠금 해제는 무료다. 푼 줄기는 줄이 한 번 깨졌다가 다시 완성되면 자동으로 다시 잠기고, 바로 다시 잠글 수도 있다.
    /// </summary>
    public class OrbitInventory
    {
        public const int Spokes = 6;
        public const int Rings = 4; // 바깥·중간·안쪽·가장 안쪽 (핵 제외)

        // [고리][바퀴살]. 핵은 [Rings][0] 한 칸만 쓴다.
        readonly ItemData[][] slots =
        {
            new ItemData[Spokes], new ItemData[Spokes], new ItemData[Spokes], new ItemData[Spokes], new ItemData[1]
        };

        /// <summary>궤도에 넣을 수 있는 칸 수 (고리 칸 + 핵).</summary>
        public const int TotalSlots = Rings * Spokes + 1;

        readonly bool[] locked = new bool[Spokes];
        // 빙고가 그대로인데 사용자가 푼 줄기. 줄이 한 번 깨지면 지워져서 다시 완성될 때 자동으로 잠긴다.
        readonly bool[] unlockedByUser = new bool[Spokes];

        /// <summary>진화 단계가 알려 주는 값 (1단 바깥 … 히든 4단 핵). 지금은 핵이 열렸는지 볼 때만 쓴다.</summary>
        public OrbitRing Unlocked { get; private set; } = OrbitRing.Outer;

        /// <summary>이 궤도를 쓰는 캐릭터 (직업 전용 아이템 효과와 와일드 판정에 쓴다).</summary>
        public CharacterDefinition Character { get; set; }

        /// <summary>빙고 배율을 읽어 올 설정. 없으면 기획서 값(1.2, 1.44, 1.5)을 쓴다.</summary>
        public OrbitConfig Config { get; set; }

        /// <summary>내용이 바뀌었을 때 (넣기, 빼기, 회전, 고리 열림, 잠금).</summary>
        public event Action Changed;

        /// <summary>줄기가 잠겼을 때 (바퀴살 번호). 빙고가 새로 완성됐다는 뜻이다.</summary>
        public event Action<int> SpokeLocked;

        public static int SlotCount(OrbitRing ring) => ring == OrbitRing.Core ? 1 : Spokes;

        float SpokeMul => Config != null ? Config.spokeBingoMultiplier : 1.2f;
        float CoreMul => Config != null ? Config.coreBingoMultiplier : 1.44f;
        float RingMul => Config != null ? Config.ringBingoMultiplier : 1.5f;

        /// <summary>그 고리(또는 핵)를 쓸 수 있는지. 네 고리는 항상 쓸 수 있고, 핵만 진화로 열린다.</summary>
        public bool IsUnlocked(OrbitRing ring) => ring != OrbitRing.Core || Unlocked == OrbitRing.Core;

        public ItemData Get(OrbitRing ring, int spoke)
        {
            var row = slots[(int)ring];
            return spoke >= 0 && spoke < row.Length ? row[spoke] : null;
        }

        /// <summary>이 칸이 잠긴 줄기에 있는지 (핵은 잠기지 않는다).</summary>
        public bool IsCellLocked(OrbitRing ring, int spoke) => ring != OrbitRing.Core && spoke >= 0 && spoke < Spokes && locked[spoke];

        /// <summary>이 줄기가 잠겨 있는지.</summary>
        public bool IsSpokeLocked(int spoke) => spoke >= 0 && spoke < Spokes && locked[spoke];

        /// <summary>이 아이템을 이 칸에 넣을 수 있는지.</summary>
        public bool CanPlace(ItemData item, OrbitRing ring, int spoke)
        {
            if (item == null || !item.IsOrbitItem || !IsUnlocked(ring)) return false;
            if (spoke < 0 || spoke >= SlotCount(ring)) return false;
            if (slots[(int)ring][spoke] != null) return false;
            if (ring == OrbitRing.Core) return item.grade == ItemGrade.Mythic; // 핵은 신화 전용
            return true; // 네 고리는 등급과 상관없이 빈 칸이면 된다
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
            AfterChange();
            return true;
        }

        /// <summary>칸에서 아이템을 뺀다 (상점 전용 기능에서만 부른다). 잠긴 칸은 뺄 수 없다. 뺀 아이템을 돌려준다.</summary>
        public ItemData Remove(OrbitRing ring, int spoke)
        {
            if (IsCellLocked(ring, spoke)) return null;
            var item = Get(ring, spoke);
            if (item == null) return null;
            slots[(int)ring][spoke] = null;
            AfterChange();
            return item;
        }

        /// <summary>
        /// 고리 하나를 한 칸 돌린다. direction이 +1이면 시계 방향(바퀴살 번호가 커지는 쪽). 핵은 돌지 않는다.
        /// 잠긴 줄기의 칸은 그대로 있고, 나머지 칸끼리 잠긴 칸을 건너뛰며 돈다.
        /// 움직일 칸이 2개보다 적으면 false.
        /// </summary>
        public bool Rotate(OrbitRing ring, int direction)
        {
            if (ring == OrbitRing.Core || !IsUnlocked(ring) || direction == 0) return false;
            var free = FreeSpokes();
            if (free.Count < 2) return false;
            var row = slots[(int)ring];
            var moved = new ItemData[free.Count];
            int step = direction > 0 ? 1 : -1;
            for (int k = 0; k < free.Count; k++)
                moved[((k + step) % free.Count + free.Count) % free.Count] = row[free[k]];
            for (int k = 0; k < free.Count; k++) row[free[k]] = moved[k];
            AfterChange();
            return true;
        }

        /// <summary>잠기지 않은 바퀴살 번호 (작은 것부터). 회전할 때 이 칸들끼리 돈다.</summary>
        public List<int> FreeSpokes()
        {
            var list = new List<int>(Spokes);
            for (int s = 0; s < Spokes; s++) if (!locked[s]) list.Add(s);
            return list;
        }

        /// <summary>잠긴 줄기를 푼다 (무료). 푼 줄기는 줄이 한 번 깨졌다가 다시 완성되면 자동으로 다시 잠긴다.</summary>
        public bool UnlockSpoke(int spoke)
        {
            if (!IsSpokeLocked(spoke)) return false;
            locked[spoke] = false;
            unlockedByUser[spoke] = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>빙고가 완성된 줄기를 다시 잠근다.</summary>
        public bool LockSpoke(int spoke)
        {
            if (spoke < 0 || spoke >= Spokes || locked[spoke] || !IsSpokeBingo(spoke)) return false;
            locked[spoke] = true;
            unlockedByUser[spoke] = false;
            Changed?.Invoke();
            SpokeLocked?.Invoke(spoke);
            return true;
        }

        /// <summary>진화 단계가 바뀌었을 때 (핵이 열리는지 정한다).</summary>
        public void SetUnlocked(OrbitRing ring)
        {
            if (ring == Unlocked) return;
            Unlocked = ring;
            AfterChange();
        }

        // ---- 빙고 ----

        /// <summary>
        /// 여러 칸이 같은 태그로 줄을 이루는지. 빈 칸이 있거나, 효과가 없는 아이템이 있거나, 태그가 섞여 있으면 false.
        /// 와일드(인장)는 어느 태그로도 인정된다. 전부 와일드면 tag는 None이다.
        /// </summary>
        bool SameTag(IEnumerable<ItemData> items, out ItemTag tag)
        {
            tag = ItemTag.None;
            bool any = false;
            foreach (var item in items)
            {
                if (item == null || !item.WorksFor(Character)) return false;
                any = true;
                if (item.IsWildFor(Character)) continue;
                if (item.tag == ItemTag.None) return false;
                if (tag == ItemTag.None) tag = item.tag;
                else if (tag != item.tag) return false;
            }
            return any;
        }

        IEnumerable<ItemData> SpokeCells(int spoke)
        {
            for (int r = 0; r < Rings; r++) yield return slots[r][spoke];
        }

        /// <summary>바퀴살 빙고인지 (네 고리 칸이 같은 태그).</summary>
        public bool IsSpokeBingo(int spoke) => spoke >= 0 && spoke < Spokes && SameTag(SpokeCells(spoke), out _);

        /// <summary>바퀴살 빙고에 핵 칸까지 같은 태그인지 (핵이 열려 있어야 한다).</summary>
        public bool IsCoreBingo(int spoke)
        {
            if (!IsUnlocked(OrbitRing.Core)) return false;
            var core = slots[Rings][0];
            if (core == null || !SameTag(SpokeCells(spoke), out var tag)) return false;
            if (!core.WorksFor(Character)) return false;
            return core.IsWildFor(Character) || tag == ItemTag.None || core.tag == tag;
        }

        /// <summary>그 축에 곱하는 바퀴살 빙고 배율 (빙고가 아니면 1).</summary>
        public float SpokeMultiplier(int spoke)
        {
            if (!IsSpokeBingo(spoke)) return 1f;
            return IsCoreBingo(spoke) ? CoreMul : SpokeMul;
        }

        /// <summary>궤도 빙고인지 (한 고리 6칸이 같은 태그). 핵은 해당 없다.</summary>
        public bool IsRingBingo(OrbitRing ring)
        {
            if (ring == OrbitRing.Core) return false;
            return SameTag(slots[(int)ring], out _);
        }

        /// <summary>그 고리 아이템 수치에 곱하는 궤도 빙고 배율 (빙고가 아니면 1).</summary>
        public float RingMultiplier(OrbitRing ring) => IsRingBingo(ring) ? RingMul : 1f;

        /// <summary>
        /// 한 축에 들어간 아이템 수치의 합 (네 고리의 같은 바퀴살 칸), 빙고 배율까지 넣은 값.
        /// 이 캐릭터에게 효과가 없는 전용 아이템은 세지 않는다.
        /// TEMP: 핵 아이템의 수치는 기획 미정이라 어느 축에도 더하지 않는다 (핵은 빙고 배율에만 관여한다).
        /// </summary>
        public float AxisValueSum(OrbitAxis axis, CharacterDefinition character)
        {
            if (character != null) Character = character;
            int spoke = (int)axis;
            // 별자리 지도(SpokeBoost): 같은 바퀴살에 있는 다른 아이템 수치 +%
            float boost = 0f;
            for (int r = 0; r < Rings; r++)
            {
                var item = slots[r][spoke];
                if (item != null && item.special == ItemSpecial.SpokeBoost && item.WorksFor(Character)) boost += item.specialValue;
            }
            float sum = 0f;
            for (int r = 0; r < Rings; r++)
            {
                var item = slots[r][spoke];
                if (item == null || !item.WorksFor(Character)) continue;
                float own = item.special == ItemSpecial.SpokeBoost ? boost - item.specialValue : boost;
                sum += item.value * RingMultiplier((OrbitRing)r) * (1f + own / 100f);
            }
            sum *= SpokeMultiplier(spoke);

            // 모든 축이 오르는 아이템(예: 별의 힘): 다른 바퀴살에 넣어도 이 축에 specialValue만큼 더한다 (배율 없음)
            for (int s = 0; s < Spokes; s++)
            {
                if (s == spoke) continue;
                for (int r = 0; r < Rings; r++)
                {
                    var item = slots[r][s];
                    if (item != null && item.special == ItemSpecial.AllAxes && item.WorksFor(Character)) sum += item.specialValue;
                }
            }
            return sum;
        }

        /// <summary>궤도에 들어 있고 지금 캐릭터에게 효과가 있는 아이템 (특수 효과를 모을 때 쓴다).</summary>
        public IEnumerable<ItemData> ActiveItems()
        {
            for (int r = 0; r < slots.Length; r++)
                foreach (var item in slots[r])
                    if (item != null && item.WorksFor(Character)) yield return item;
        }

        /// <summary>모두 비운다 (새 판 시작).</summary>
        public void Clear()
        {
            foreach (var row in slots) Array.Clear(row, 0, row.Length);
            Array.Clear(locked, 0, Spokes);
            Array.Clear(unlockedByUser, 0, Spokes);
            Unlocked = OrbitRing.Outer;
            Changed?.Invoke();
        }

        /// <summary>내용이 바뀐 뒤: 빙고가 새로 완성된 줄기는 잠그고, 깨진 줄기는 다시 잠길 수 있게 한다.</summary>
        void AfterChange()
        {
            var newlyLocked = new List<int>();
            for (int s = 0; s < Spokes; s++)
            {
                bool bingo = IsSpokeBingo(s);
                if (!bingo)
                {
                    // 잠긴 줄기는 칸이 움직이지 않아서 보통 깨지지 않는다. 깨졌다면(예: 아이템 효과가 사라짐) 잠금도 푼다.
                    locked[s] = false;
                    unlockedByUser[s] = false;
                }
                else if (!locked[s] && !unlockedByUser[s])
                {
                    locked[s] = true;
                    newlyLocked.Add(s);
                }
            }
            Changed?.Invoke();
            foreach (var s in newlyLocked) SpokeLocked?.Invoke(s);
        }

        /// <summary>캐릭터·설정이 바뀌었을 때 빙고와 잠금을 다시 계산한다.</summary>
        public void Refresh() => AfterChange();
    }
}
