using System;
using System.Collections.Generic;
using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 과녁 모양 궤도 인벤토리의 규칙 (화면 없이 규칙만).
    /// - 동심원 4겹 (12/2 NK: 3겹 → 4겹, 궤도 칸 19 → 25): 바깥에서부터 Outer·Middle·Inner·Innermost. 겹마다 바퀴살 6칸.
    /// - 패시브 아이템(직업 전용 포함)은 등급과 상관없이 네 고리의 빈 칸 어디에나 넣을 수 있고, 네 고리는 처음(1단)부터 모두 쓸 수 있다.
    /// - 가운데 핵 1칸: 처음부터 열려 있고 등급과 상관없이 패시브 아이템을 넣을 수 있다 (12/2 NK. 예전: 신화 전용, 히든 4단에 열림).
    /// - 넣은 아이템은 뺄 수 없고(상점에서만), 위치는 고리를 돌려서만 바꾼다. 고리는 하나씩 따로 돈다.
    /// - 입구 칸 (12/8 NK A안): 새 아이템은 각 고리의 입구 칸(기본 맨 위 줄기)으로만 넣는다. 핵은 바로 넣는다.
    ///   원하는 줄기에 놓으려면 넣기 전후로 고리를 돌린다. 입구 줄기가 잠기면 시계 방향 다음 잠기지 않은 줄기가 입구다.
    ///   OrbitConfig.useEntryGate를 끄면 예전처럼 아무 빈 칸에나 넣는다.
    ///
    /// 줄기 끝 기본 스탯 (12/2 NK 두 번째 결정, 예전 6축 방식을 되살렸다):
    /// - 바퀴살 번호(0~5)가 곧 축이다: 0 공격 속도, 1 물리 공격력, 2 마법 공격력, 3 방어력, 4 치명타 확률, 5 행운.
    ///   (화면에서 예전 별·달·오로라·성운·태양·공허 시너지 이름이 있던 자리)
    /// - 그 줄기 네 고리 칸 아이템 수치(value)의 합 × 빙고 배율이 그 스탯 %가 된다 (OrbitConfig.axisScale).
    /// - 바퀴살 빙고: 네 고리 칸이 같은 태그면 ×1.2, 핵 칸 태그까지 같으면 ×1.44. 궤도 빙고(한 고리 6칸)는 그 고리 수치 ×1.5.
    ///
    /// 특수 시너지 (별·달·오로라·성운·태양·공허):
    /// - 12/8 NK: 궤도를 지름 한 줄(마주 보는 두 줄기 4칸 + 4칸 + 핵 = 9칸)로 센다. 한 줄에 같은 시너지 아이템이 몇 개 모였는지가 단계다.
    ///   2개 2단 … 9개 9단 (한 줄 9칸을 빙고처럼 다 채우면 9단). 1개 이하는 없음. 줄은 셋 (0-3, 1-4, 2-5 줄기).
    /// - 여러 줄에 나뉘어 있으면 가장 많이 모인 줄 하나로 센다 (줄끼리 더하지 않는다).
    /// - 효과는 9단이 예전 5단 정도가 되게 너프했다 (SynergyEffects.StageOf).
    /// - 인장(그 캐릭터에게 효과가 있는 직업 전용 아이템)은 어느 시너지로도 센다 (와일드).
    /// - 시너지는 한 번에 하나만 켜진다 (12/4 NK): 처음 2단이 된 시너지가 켜지고, 그 시너지가 꺼질 때까지 나머지는 잠긴다 (ActiveSynergy).
    ///
    /// 줄기 일반 시너지 (12/8 NK, SpokeSynergies): 줄기마다 하나씩 정해져 있고, 그 줄기 네 고리 칸 + 핵에 아이템이 2개 이상이면 켜진다 (2~5단).
    /// 특수 시너지와 따로 센다 (여섯 줄기 모두 동시에 켜질 수 있다).
    ///
    /// 줄기 잠금 (돌리기 잠금):
    /// - 잠긴 줄기의 칸은 고리를 돌려도 움직이지 않고, 나머지 칸이 건너뛰며 돈다. 잠긴 아이템은 뺄 수 없다 (상점에서도).
    /// - 12/9 NK: 줄기 한 줄(네 고리 칸)이 다 차면 자동으로 잠긴다. 잠금 버튼은 다 찬 줄기에서만 쓸 수 있다 (예전: 언제든 잠금).
    ///   푸는 것은 언제든 된다 (무료). 푼 줄기는 줄이 한 번 비었다가 다시 다 찰 때 다시 자동으로 잠긴다. 바퀴살 빙고도 다 찬 줄이라 같이 잠긴다.
    ///
    /// 암흑성 (12/9 NK, 승천 규칙): 승천 단계가 있으면 칸 몇 개를 암흑성이 막는다. 규칙은 OrbitDarkStars.cs.
    /// </summary>
    public partial class OrbitInventory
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
        // 버튼으로 직접 잠근 줄기. 빙고가 아니어도 풀 때까지 잠겨 있다.
        readonly bool[] lockedByUser = new bool[Spokes];

        /// <summary>진화 단계가 알려 주는 값 (1단 바깥 … 히든 4단 핵). 12/2부터 핵이 처음부터 열려서 칸을 여는 데는 쓰지 않는다.</summary>
        public OrbitRing Unlocked { get; private set; } = OrbitRing.Outer;

        /// <summary>이 궤도를 쓰는 캐릭터 (직업 전용 아이템 효과와 와일드 판정에 쓴다).</summary>
        public CharacterDefinition Character { get; set; }

        /// <summary>빙고 배율을 읽어 올 설정. 없으면 기획서 값(1.2, 1.44, 1.5)을 쓴다.</summary>
        public OrbitConfig Config { get; set; }

        /// <summary>내용이 바뀌었을 때 (넣기, 빼기, 회전, 고리 열림, 잠금).</summary>
        public event Action Changed;

        /// <summary>줄기가 잠겼을 때 (바퀴살 번호). 빙고가 새로 완성됐다는 뜻이다.</summary>
        public event Action<int> SpokeLocked;

        float SpokeMul => Config != null ? Config.spokeBingoMultiplier : 1.2f;
        float CoreMul => Config != null ? Config.coreBingoMultiplier : 1.44f;
        float RingMul => Config != null ? Config.ringBingoMultiplier : 1.5f;

        public static int SlotCount(OrbitRing ring) => ring == OrbitRing.Core ? 1 : Spokes;


        /// <summary>그 고리(또는 핵)를 쓸 수 있는지. 12/2 NK: 네 고리와 핵 모두 처음부터 쓸 수 있다.</summary>
        public bool IsUnlocked(OrbitRing ring) => true;

        public ItemData Get(OrbitRing ring, int spoke)
        {
            var row = slots[(int)ring];
            return spoke >= 0 && spoke < row.Length ? row[spoke] : null;
        }

        /// <summary>이 칸이 잠긴 줄기에 있는지 (핵은 잠기지 않는다).</summary>
        public bool IsCellLocked(OrbitRing ring, int spoke) => ring != OrbitRing.Core && spoke >= 0 && spoke < Spokes && locked[spoke];

        /// <summary>이 줄기가 잠겨 있는지.</summary>
        public bool IsSpokeLocked(int spoke) => spoke >= 0 && spoke < Spokes && locked[spoke];

        // ---- 입구 칸 (12/8 NK A안) ----

        /// <summary>입구 칸 규칙을 쓰는지 (설정이 없으면 켠다).</summary>
        public bool UsesEntryGate => !OrbitMode.IsConstellation && (Config == null || Config.useEntryGate); // 별자리 잇기 시험(12/9)에서는 입구 칸이 없다

        /// <summary>
        /// 지금 입구가 있는 바퀴살 번호. 설정한 줄기(기본 0, 맨 위)가 잠겨 있으면 시계 방향 다음 잠기지 않은 줄기다.
        /// 모든 줄기가 잠겨 있으면 -1 (고리 칸에는 넣을 수 없다). 입구 규칙을 끄면 -1.
        /// </summary>
        public int GateSpoke
        {
            get
            {
                if (!UsesEntryGate) return -1;
                int start = Config != null ? Config.entryGateSpoke : 0;
                start = ((start % Spokes) + Spokes) % Spokes;
                for (int k = 0; k < Spokes; k++)
                {
                    int s = (start + k) % Spokes;
                    if (!locked[s]) return s;
                }
                return -1;
            }
        }

        /// <summary>이 칸이 새 아이템을 넣을 수 있는 입구인지. 입구 규칙을 끄면 모든 칸, 핵은 언제나 입구다.</summary>
        public bool IsGate(OrbitRing ring, int spoke)
        {
            if (ring == OrbitRing.Core || !UsesEntryGate) return true;
            return spoke == GateSpokeOf(ring); // 그 고리의 입구 칸이 암흑성이면 다음 칸이 입구다
        }

        /// <summary>이 아이템을 이 칸에 넣을 수 있는지.</summary>
        public bool CanPlace(ItemData item, OrbitRing ring, int spoke)
        {
            if (item == null || !item.IsOrbitItem || !IsUnlocked(ring)) return false;
            if (spoke < 0 || spoke >= SlotCount(ring)) return false;
            if (slots[(int)ring][spoke] != null) return false;
            if (IsDark(ring, spoke)) return false; // 암흑성이 막은 칸 (승천)
            if (!IsGate(ring, spoke)) return false; // 새 아이템은 입구 칸으로만 (12/8 NK A안)
            return true; // 네 고리와 핵 모두 등급과 상관없이 빈 칸이면 된다 (12/2 NK: 핵 신화 전용을 없앴다)
        }

        /// <summary>이 아이템을 지금 바로 넣을 수 있는 칸(입구)이 하나라도 있는지.</summary>
        public bool HasRoomFor(ItemData item)
        {
            for (int r = 0; r < slots.Length; r++)
                for (int s = 0; s < slots[r].Length; s++)
                    if (CanPlace(item, (OrbitRing)r, s)) return true;
            return false;
        }

        /// <summary>
        /// 고리를 돌리면 이 아이템을 넣을 수 있는지 (입구 칸이 차 있어도 그 고리에 잠기지 않은 빈 칸이 있으면 된다).
        /// 안내 글에 쓴다.
        /// </summary>
        public bool HasRoomAfterRotate(ItemData item)
        {
            if (item == null || !item.IsOrbitItem) return false;
            if (HasRoomFor(item)) return true;
            for (int r = 0; r < Rings; r++)
            {
                if (GateSpokeOf((OrbitRing)r) < 0 || FreeSpokes((OrbitRing)r).Count < 2) continue;
                for (int s = 0; s < Spokes; s++)
                    if (!locked[s] && slots[r][s] == null && dark[r][s] == DarkStarKind.None) return true;
            }
            return false;
        }

        public bool Place(ItemData item, OrbitRing ring, int spoke)
        {
            if (!CanPlace(item, ring, spoke)) return false;
            slots[(int)ring][spoke] = item;
            RollArrow((int)ring, spoke); // 별자리 잇기 화살표 방향은 넣을 때마다 무작위 (12/10 NK)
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
            ClearArrow((int)ring, spoke);
            AfterChange();
            return item;
        }

        /// <summary>
        /// 고리 하나를 한 칸 돌린다. direction이 +1이면 시계 방향(바퀴살 번호가 커지는 쪽). 핵은 돌지 않는다.
        /// 잠긴 줄기의 칸과 암흑성이 있는 칸은 그대로 있고, 나머지 칸끼리 그 칸을 건너뛰며 돈다.
        /// 움직일 칸이 2개보다 적으면 false.
        /// </summary>
        public bool Rotate(OrbitRing ring, int direction)
        {
            if (ring == OrbitRing.Core || !IsUnlocked(ring) || direction == 0) return false;
            var free = FreeSpokes(ring);
            if (free.Count < 2) return false;
            var row = slots[(int)ring];
            var arrows = arrowDir[(int)ring];
            var moved = new ItemData[free.Count];
            var movedArrows = new int[free.Count];
            int step = direction > 0 ? 1 : -1;
            for (int k = 0; k < free.Count; k++)
            {
                int to = ((k + step) % free.Count + free.Count) % free.Count;
                moved[to] = row[free[k]];
                movedArrows[to] = arrows[free[k]]; // 화살표 방향은 아이템을 따라간다
            }
            for (int k = 0; k < free.Count; k++) { row[free[k]] = moved[k]; arrows[free[k]] = movedArrows[k]; }
            AfterChange();
            return true;
        }

        /// <summary>잠기지 않은 바퀴살 번호 (작은 것부터). 암흑성은 보지 않는다. 회전에는 FreeSpokes(ring)을 쓴다.</summary>
        public List<int> FreeSpokes()
        {
            var list = new List<int>(Spokes);
            for (int s = 0; s < Spokes; s++) if (!locked[s]) list.Add(s);
            return list;
        }

        /// <summary>그 줄기 네 고리 칸이 모두 차 있는지 (12/9 NK: 다 찬 줄기만 잠긴다).</summary>
        public bool IsSpokeFull(int spoke)
        {
            if (spoke < 0 || spoke >= Spokes) return false;
            for (int r = 0; r < Rings; r++) if (slots[r][spoke] == null) return false;
            return true;
        }

        /// <summary>잠금 버튼으로 잠글 수 있는지 (다 찼고 아직 안 잠긴 줄기).</summary>
        public bool CanLockSpoke(int spoke) => IsSpokeFull(spoke) && !IsSpokeLocked(spoke);

        /// <summary>잠긴 줄기를 푼다 (무료). 다 찬 줄기는 줄이 한 번 비었다가 다시 다 차면 자동으로 다시 잠긴다.</summary>
        public bool UnlockSpoke(int spoke)
        {
            if (!IsSpokeLocked(spoke)) return false;
            locked[spoke] = false;
            lockedByUser[spoke] = false;
            unlockedByUser[spoke] = IsSpokeFull(spoke);
            Changed?.Invoke();
            return true;
        }

        /// <summary>줄기를 잠근다 (돌리기 잠금 버튼, 무료). 네 고리 칸이 다 찬 줄기만 잠글 수 있다 (12/9 NK).</summary>
        public bool LockSpoke(int spoke)
        {
            if (!CanLockSpoke(spoke)) return false;
            locked[spoke] = true;
            lockedByUser[spoke] = true;
            unlockedByUser[spoke] = false;
            Changed?.Invoke();
            SpokeLocked?.Invoke(spoke);
            return true;
        }

        /// <summary>진화 단계가 바뀌었을 때 (값만 기억한다. 12/2부터 핵은 처음부터 열려 있다).</summary>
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

        // ---- 자리 효과 (테스트 기획 Q13) ----

        /// <summary>그 칸에 있고 지금 캐릭터에게 효과가 있는 아이템 (없으면 null). 핵은 다루지 않는다.</summary>
        ItemData ActiveAt(int ring, int spoke)
        {
            if (ring < 0 || ring >= Rings || spoke < 0 || spoke >= Spokes) return null;
            var item = slots[ring][spoke];
            return item != null && item.WorksFor(Character) ? item : null;
        }

        static bool Side(int fromRing, int fromSpoke, int toRing, int toSpoke) =>
            fromRing == toRing && fromSpoke != toSpoke && ((fromSpoke + 1) % Spokes == toSpoke || (toSpoke + 1) % Spokes == fromSpoke);

        static bool Radial(int fromRing, int fromSpoke, int toRing, int toSpoke) => fromSpoke == toSpoke && Math.Abs(fromRing - toRing) == 1;

        /// <summary>
        /// 자리 효과의 모양: (fromRing, fromSpoke)에 있는 그 효과가 (toRing, toSpoke) 칸까지 닿는지.
        /// 화면에서 닿는 칸을 보여 줄 때도 쓴다. 핵은 자리 효과를 주지도 받지도 않는다.
        /// </summary>
        public static bool Reaches(ItemSpecial special, OrbitRing fromRing, int fromSpoke, OrbitRing toRing, int toSpoke)
        {
            int fr = (int)fromRing, tr = (int)toRing;
            if (fr >= Rings || tr >= Rings || (fr == tr && fromSpoke == toSpoke)) return false;
            switch (special)
            {
                case ItemSpecial.SpokeBoost:
                case ItemSpecial.SpokeStats:
                    return fromSpoke == toSpoke;
                case ItemSpecial.NeighborBoost:
                case ItemSpecial.NeighborStats:
                case ItemSpecial.LonelySelf:
                    return Side(fr, fromSpoke, tr, toSpoke);
                case ItemSpecial.RingBoost:
                    return fr == tr;
                case ItemSpecial.RadialBoost:
                    return Radial(fr, fromSpoke, tr, toSpoke);
                case ItemSpecial.SameTagBoost:
                case ItemSpecial.CommonBoost:
                case ItemSpecial.CrowdSelf:
                    return Side(fr, fromSpoke, tr, toSpoke) || Radial(fr, fromSpoke, tr, toSpoke);
                case ItemSpecial.MirrorAxis:
                    return fr == tr && toSpoke == (fromSpoke + Spokes / 2) % Spokes;
                default:
                    return false;
            }
        }

        /// <summary>source가 target의 수치에 주는 자리 효과 (%). 닿지 않거나 조건이 안 맞으면 0.</summary>
        float GivenValueBoost(ItemData source, int sr, int ss, ItemData target, int tr, int ts)
        {
            if (!Reaches(source.special, (OrbitRing)sr, ss, (OrbitRing)tr, ts)) return 0f;
            switch (source.special)
            {
                case ItemSpecial.SpokeBoost:
                case ItemSpecial.NeighborBoost:
                case ItemSpecial.RingBoost:
                case ItemSpecial.RadialBoost:
                    return source.specialValue;
                case ItemSpecial.SameTagBoost:
                    // 인장(와일드)은 어느 시너지로도 센다
                    return target.IsWildFor(Character) || (source.tag != ItemTag.None && target.tag == source.tag) ? source.specialValue : 0f;
                case ItemSpecial.CommonBoost:
                    return target.grade == ItemGrade.Common ? source.specialValue : 0f;
                default:
                    return 0f;
            }
        }

        /// <summary>둘레 칸에 따라 자기 수치가 커지는 자리 효과 (%).</summary>
        float SelfValueBoost(ItemData item, int ring, int spoke)
        {
            if (item.special != ItemSpecial.LonelySelf && item.special != ItemSpecial.CrowdSelf) return 0f;
            int filled = 0, empty = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    if (!Reaches(item.special, (OrbitRing)ring, spoke, (OrbitRing)r, s)) continue;
                    if (dark[r][s] != DarkStarKind.None) continue; // 암흑성 칸은 빈 칸도 찬 칸도 아니다
                    if (slots[r][s] != null) filled++; else empty++;
                }
            return item.specialValue * (item.special == ItemSpecial.LonelySelf ? empty : filled);
        }

        /// <summary>그 칸 아이템의 수치에 붙는 자리 효과의 합 (%). 빈 칸과 핵은 0.</summary>
        public float ValueBoostPercent(OrbitRing ring, int spoke)
        {
            int tr = (int)ring;
            var target = ActiveAt(tr, spoke);
            if (target == null) return 0f;
            float boost = SelfValueBoost(target, tr, spoke);
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    var source = ActiveAt(r, s);
                    if (source != null && source.IsPositionEffect) boost += GivenValueBoost(source, r, s, target, tr, spoke);
                }
            return boost;
        }

        /// <summary>그 칸 아이템의 능력치(stats)에 붙는 자리 효과의 합 (%). 빈 칸과 핵은 0.</summary>
        public float StatBoostPercent(OrbitRing ring, int spoke)
        {
            int tr = (int)ring;
            if (ActiveAt(tr, spoke) == null) return 0f;
            float boost = 0f;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    var source = ActiveAt(r, s);
                    if (source == null) continue;
                    if (source.special != ItemSpecial.NeighborStats && source.special != ItemSpecial.SpokeStats) continue;
                    if (Reaches(source.special, (OrbitRing)r, s, ring, spoke)) boost += source.specialValue;
                }
            return boost;
        }

        /// <summary>그 칸 아이템의 수치 (자리 효과와 별자리 선 보너스, 중력 암흑성 포함, 빙고 배율은 빼고). 빈 칸과 핵은 0.</summary>
        public float CellValue(OrbitRing ring, int spoke)
        {
            var item = ActiveAt((int)ring, spoke);
            return item != null ? item.value * (1f + (ValueBoostPercent(ring, spoke) + ConstellationPercent(ring, spoke)) / 100f) * GravityMultiplier(spoke) : 0f;
        }

        /// <summary>자리 효과를 받고 있는 칸 수 (시험 로그용).</summary>
        public int BoostedCellCount
        {
            get
            {
                int n = 0;
                for (int r = 0; r < Rings; r++)
                    for (int s = 0; s < Spokes; s++)
                        if (ValueBoostPercent((OrbitRing)r, s) > 0f || StatBoostPercent((OrbitRing)r, s) > 0f) n++;
                return n;
            }
        }

        /// <summary>
        /// 한 축에 들어간 아이템 수치의 합 (네 고리의 같은 바퀴살 칸), 자리 효과와 빙고 배율까지 넣은 값.
        /// 이 캐릭터에게 효과가 없는 전용 아이템은 세지 않는다.
        /// TEMP: 핵 아이템의 수치는 기획 미정이라 어느 축에도 더하지 않는다 (핵은 빙고 배율과 신화 깨어남에만 관여한다).
        /// </summary>
        public float AxisValueSum(OrbitAxis axis, CharacterDefinition character)
        {
            if (character != null) Character = character;
            int spoke = (int)axis;
            float sum = 0f;
            for (int r = 0; r < Rings; r++)
            {
                var item = ActiveAt(r, spoke);
                if (item == null) continue;
                sum += CellValue((OrbitRing)r, spoke) * RingMultiplier((OrbitRing)r);
                // 맞은편 칸 아이템 수치의 일부를 이 줄기에도 더한다 (빙고 배율은 이 줄기 것을 따른다)
                if (item.special == ItemSpecial.MirrorAxis)
                    sum += CellValue((OrbitRing)r, (spoke + Spokes / 2) % Spokes) * item.specialValue / 100f;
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

        // ---- 시너지 ----

        /// <summary>특수 시너지 종류 수 (별·달·오로라·성운·태양·공허).</summary>
        public const int SynergyCount = 6;
        /// <summary>시너지가 몇 개부터 생기는지 (2개 = 2단).</summary>
        public const int MinSynergyTier = 2;
        /// <summary>가장 높은 단계 (지름 한 줄 9칸 = 두 줄기 네 고리씩 + 핵, 12/8 NK).</summary>
        public const int MaxSynergyTier = Rings * 2 + 1;
        /// <summary>특수 시너지를 세는 지름 줄 수 (줄 i = i번 줄기와 맞은편 i+3번 줄기).</summary>
        public const int SynergyLines = Spokes / 2;

        /// <summary>시너지 번호(0 별, 1 달, 2 오로라, 3 성운, 4 태양, 5 공허)의 태그.</summary>
        public static ItemTag SynergyOf(int synergy) => (ItemTag)(synergy + 1);

        /// <summary>태그의 시너지 번호 (태그가 없으면 -1).</summary>
        public static int SynergyIndex(ItemTag tag) => tag == ItemTag.None ? -1 : (int)tag - 1;

        /// <summary>
        /// 지름 한 줄(line번 줄기 네 칸 + 맞은편 줄기 네 칸 + 핵 = 9칸)에 그 시너지로 세는 아이템 수. 효과가 없는 전용 아이템은 세지 않는다.
        /// line은 0~2 (그 이상이면 맞은편 줄기와 같은 줄로 본다).
        /// </summary>
        public int SynergyCountInLine(int line, ItemTag tag)
        {
            if (line < 0 || tag == ItemTag.None) return 0;
            line %= SynergyLines;
            int opposite = line + SynergyLines;
            int n = 0;
            for (int r = 0; r < Rings; r++) n += CountsAs(slots[r][line], tag) + CountsAs(slots[r][opposite], tag);
            if (IsUnlocked(OrbitRing.Core)) n += CountsAs(slots[Rings][0], tag);
            return n;
        }

        int CountsAs(ItemData item, ItemTag tag)
        {
            if (item == null || !item.WorksFor(Character)) return 0;
            return item.IsWildFor(Character) || item.tag == tag ? 1 : 0;
        }

        /// <summary>그 줄기가 들어 있는 지름 줄에서 그 시너지로 세는 아이템 수 (예전 이름, SH 밸런스 봇이 쓴다).</summary>
        public int SynergyCountInSpoke(int spoke, ItemTag tag) => spoke < 0 || spoke >= Spokes ? 0 : SynergyCountInLine(spoke % SynergyLines, tag);

        /// <summary>그 시너지 아이템이 가장 많이 모인 지름 줄의 개수 (줄끼리 더하지 않는다).</summary>
        public int SynergyItemCount(int synergy) => SynergyItemCount(synergy, out _);

        /// <summary>그 시너지 아이템이 가장 많이 모인 지름 줄의 개수와 그 줄 번호 (0~2, 없으면 -1). 줄 i = i번 줄기와 i+3번 줄기.</summary>
        public int SynergyItemCount(int synergy, out int bestLine)
        {
            var tag = SynergyOf(synergy);
            int best = 0;
            bestLine = -1;
            if (synergy < 0 || synergy >= SynergyCount) return 0;
            for (int l = 0; l < SynergyLines; l++)
            {
                int n = SynergyCountInLine(l, tag);
                if (n > best) { best = n; bestLine = l; }
            }
            return best;
        }

        /// <summary>
        /// 그 시너지의 실제 단계 (0 = 없음, 2~9). 켜져 있는 시너지만 효과가 나므로, 효과에는 SynergyTier를 쓴다.
        /// 아이템 수만 보고 잠금은 보지 않는다.
        /// </summary>
        public int RawSynergyTier(int synergy)
        {
            int n = SynergyItemCount(synergy);
            return n >= MinSynergyTier ? Math.Min(n, MaxSynergyTier) : 0;
        }

        /// <summary>
        /// 그 시너지의 단계 (0 = 없음 또는 잠김, 2~9). synergy는 시너지 번호 (0 별 … 5 공허).
        /// 시너지는 한 번에 하나만 켜진다 (ActiveSynergy). 나머지는 단계가 차 있어도 0이다.
        /// </summary>
        public int SynergyTier(int synergy)
        {
            if (synergy < 0 || synergy >= SynergyCount) return 0;
            return synergy == ActiveSynergy ? RawSynergyTier(synergy) : 0;
        }

        // ---- 시너지는 하나만 (12/4 NK 결정, 규칙 세부는 TEMP) ----
        // - 처음 2단이 된 시너지가 켜지고, 그 시너지가 2단 아래로 내려갈 때까지 나머지 시너지는 잠긴다.
        // - 켜진 시너지가 꺼지면 그때 단계가 가장 높은 시너지가 켜진다 (같으면 번호가 앞선 쪽: 별 → 공허 순).
        // - 인장(와일드)처럼 한 번에 여러 시너지가 2단이 되면 같은 규칙으로 하나만 고른다.
        int activeSynergy = -1;

        /// <summary>지금 켜져 있는 시너지 번호 (-1 = 없음). 처음 켜진 시너지가 꺼질 때까지 그대로 간다.</summary>
        public int ActiveSynergy
        {
            get
            {
                if (activeSynergy >= 0 && RawSynergyTier(activeSynergy) > 0) return activeSynergy;
                activeSynergy = -1;
                int best = 0;
                for (int s = 0; s < SynergyCount; s++)
                {
                    int tier = RawSynergyTier(s);
                    if (tier > best) { best = tier; activeSynergy = s; }
                }
                return activeSynergy;
            }
        }

        /// <summary>다른 시너지가 켜져 있어서 이 시너지가 잠겼는지.</summary>
        public bool IsSynergyLocked(int synergy)
        {
            int active = ActiveSynergy;
            return active >= 0 && synergy != active;
        }

        /// <summary>그 태그 시너지의 단계 (0 = 없음, 2~9).</summary>
        public int SynergyTier(ItemTag tag) => SynergyTier(SynergyIndex(tag));

        // ---- 줄기 일반 시너지 (12/8 NK, SpokeSynergies) ----

        /// <summary>
        /// 그 줄기 네 고리 칸 + 핵에 들어 있고 지금 캐릭터에게 효과가 있는 아이템 수 (0~5).
        /// 12/8 NK "일반 시너지 5단": 핵은 모든 줄기의 다섯째 칸으로 센다.
        /// </summary>
        public int SpokeItemCount(int spoke)
        {
            if (spoke < 0 || spoke >= Spokes) return 0;
            int n = 0;
            for (int r = 0; r < Rings; r++) if (ActiveAt(r, spoke) != null) n++;
            var core = slots[Rings][0];
            if (IsUnlocked(OrbitRing.Core) && core != null && core.WorksFor(Character)) n++;
            return n;
        }

        /// <summary>
        /// 그 줄기 일반 시너지의 단계 (0 = 꺼짐, 2~5 = 아이템 수). 특수 시너지의 "하나만" 규칙과 상관없다.
        /// 그 줄기에 암흑성이 있으면 한 단계 낮다 (승천, 12/9 NK).
        /// </summary>
        public int SpokeSynergyTier(int spoke)
        {
            int n = SpokeItemCount(spoke);
            if (SpokeHasDarkStar(spoke)) n--;
            return n >= SpokeSynergies.MinTier ? Math.Min(n, SpokeSynergies.MaxTier) : 0;
        }

        // ---- 신화: 핵에서 깨어남 (테스트 기획 Q14) ----

        /// <summary>핵에 넣은 신화 아이템이 깨어나 있는지.</summary>
        public bool CoreAwakened
        {
            get
            {
                var core = slots[Rings][0];
                return core != null && core.CanAwaken && core.WorksFor(Character);
            }
        }

        /// <summary>효과가 나는 아이템 하나와 그 능력치에 곱할 배율 (자리 효과).</summary>
        public struct ActiveCell
        {
            public ItemData Item;
            public float StatMultiplier;
        }

        /// <summary>
        /// 궤도에 들어 있고 지금 캐릭터에게 효과가 있는 아이템과 능력치 배율.
        /// 핵에 넣은 신화 아이템은 깨어난 모습(ItemData.awakened)으로 나온다.
        /// </summary>
        public IEnumerable<ActiveCell> ActiveCells()
        {
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    var item = ActiveAt(r, s);
                    if (item != null) yield return new ActiveCell { Item = item, StatMultiplier = (1f + StatBoostPercent((OrbitRing)r, s) / 100f) * GravityMultiplier(s) };
                }
            var core = slots[Rings][0];
            if (core != null && core.WorksFor(Character))
                yield return new ActiveCell { Item = core.CanAwaken ? core.awakened : core, StatMultiplier = 1f };
        }

        /// <summary>궤도에 들어 있고 지금 캐릭터에게 효과가 있는 아이템 (특수 효과를 모을 때 쓴다). 핵의 신화 아이템은 깨어난 모습으로 나온다.</summary>
        public IEnumerable<ItemData> ActiveItems()
        {
            foreach (var cell in ActiveCells()) yield return cell.Item;
        }

        /// <summary>모두 비운다 (새 판 시작).</summary>
        public void Clear()
        {
            foreach (var row in slots) Array.Clear(row, 0, row.Length);
            ClearArrows();
            Array.Clear(locked, 0, Spokes);
            Array.Clear(unlockedByUser, 0, Spokes);
            Array.Clear(lockedByUser, 0, Spokes);
            WipeDarkStars(); // 암흑성도 지운다 (새 판에 다시 박는다)
            Unlocked = OrbitRing.Outer;
            RebuildConstellations();
            Changed?.Invoke();
        }

        /// <summary>내용이 바뀐 뒤: 새로 다 찬 줄기는 잠그고, 빈 칸이 생긴 줄기는 풀고 다시 잠길 수 있게 한다 (12/9 NK: 다 찬 줄기만 잠긴다).</summary>
        void AfterChange()
        {
            var newlyLocked = new List<int>();
            for (int s = 0; s < Spokes; s++)
            {
                bool full = IsSpokeFull(s);
                if (!full)
                {
                    // 잠긴 줄기는 칸이 움직이지 않아서 보통 비지 않는다. 비었다면 잠금을 푼다 (다 찬 줄기만 잠긴다)
                    locked[s] = false;
                    lockedByUser[s] = false;
                    unlockedByUser[s] = false;
                }
                else if (!locked[s] && !unlockedByUser[s])
                {
                    locked[s] = true;
                    newlyLocked.Add(s);
                }
            }
            RebuildConstellations();
            Changed?.Invoke();
            foreach (var s in newlyLocked) SpokeLocked?.Invoke(s);
        }

        /// <summary>캐릭터·설정이 바뀌었을 때 빙고와 잠금을 다시 계산한다.</summary>
        public void Refresh() => AfterChange();
    }
}
