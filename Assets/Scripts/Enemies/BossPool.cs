using System;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 맵마다 나올 수 있는 보스 후보 (12/7 확정: 맵마다 3마리, 맵에 들어갈 때 셋 중 하나가 랜덤으로 나온다. 블랙홀은 별을 삼킨 자 고정).
    /// 시안과 패턴: 보스 시안 페이지 (https://claude.ai/artifact/KpgcCaLgWnpi8LyC5C8r9Y), 기획서 7장.
    /// RunDirector가 보스 방을 놓을 때 여기서 하나 골라 방의 보스 자리를 바꾼다 (Room.SetBossOverride).
    /// 아직 만들지 않은 보스는 목록에 없다. 목록이 비어 있는 맵은 보스 방 프리팹에 들어 있는 보스(별빛 고목)가 그대로 나온다.
    /// 에셋 위치: Resources/BossPool.asset
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Boss Pool", fileName = "BossPool")]
    public class BossPool : ScriptableObject
    {
        [Serializable]
        public class MapBosses
        {
            [Tooltip("알아보기용 이름 (예: 2맵 달의 뒷면)")]
            public string label = "";
            public Enemy[] bosses = Array.Empty<Enemy>();
        }

        [Tooltip("0 = 1맵 … 4 = 5맵, 5 = 블랙홀")]
        public MapBosses[] maps = Array.Empty<MapBosses>();

        static BossPool cached;

        /// <summary>시험용 (치트 창): -1이면 랜덤, 0 이상이면 그 번째 후보를 고정으로 낸다.</summary>
        public static int ForcedIndex = -1;

        public static BossPool Load()
        {
            if (cached == null) cached = Resources.Load<BossPool>("BossPool");
            return cached;
        }

        /// <summary>floor 맵의 보스를 고른다. 같은 판(같은 seed)이면 늘 같은 보스. 후보가 없으면 null.</summary>
        public Enemy Pick(int floor, int seed, bool blackHole)
        {
            int index = blackHole ? 5 : floor - 1;
            if (maps == null || index < 0 || index >= maps.Length || maps[index] == null) return null;
            var list = maps[index].bosses;
            if (list == null) return null;
            int count = 0;
            foreach (var b in list) if (b != null) count++;
            if (count == 0) return null;
            int want = ForcedIndex >= 0 ? ForcedIndex % count : new System.Random(seed * 31 + floor * 7919).Next(count);
            foreach (var b in list)
            {
                if (b == null) continue;
                if (want == 0) return b;
                want--;
            }
            return null;
        }

        public static string ForcedLabel => ForcedIndex < 0 ? "랜덤" : (ForcedIndex + 1) + "번";

        /// <summary>치트 버튼: 랜덤 → 1번 → 2번 → 3번 → 랜덤.</summary>
        public static void CycleForced() => ForcedIndex = ForcedIndex >= 2 ? -1 : ForcedIndex + 1;
    }
}
