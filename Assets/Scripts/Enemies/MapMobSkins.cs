using System;
using System.Collections.Generic;
using AstralKin.Map;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 1~5맵과 블랙홀에서 일반 몹·엘리트의 겉모습을 그 맵 그림으로 바꾼다 (12/8 SH 확정: 맵마다 몹 6종 + 엘리트 1종, 정면 정지 그림, 애니메이션 없음).
    /// 몹의 행동(프리팹·설정)은 모든 맵이 같고 그림만 다르다. 1맵 근접 '별꽃 꼬마'만 목록에 없어서 원래 모션 그림을 쓴다.
    /// 기획·그림: 보스·몹 시안 페이지 (https://claude.ai/artifact/KpgcCaLgWnpi8LyC5C8r9Y) 맨 위 '일반 몹'.
    /// - 역할은 몹 설정(EnemyConfig) 이름으로 고른다: EnemyConfig_Melee → "Melee". 엘리트(설정의 elite)는 "Elite".
    /// - 블랙홀은 1~5맵 몹을 '삼켜진' 색으로 바꾼 그림을 쓰고, 몹마다 어느 맵 그림을 쓸지는 네트워크 번호로 정한다 (모든 PC가 같은 그림).
    /// - 보스와 보스 기믹 물체(빛 열매 등)는 건드리지 않는다.
    /// 에셋 위치: Resources/MapMobSkins.asset, 그림: Assets/Art/Enemies/Maps/
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Map Mob Skins", fileName = "MapMobSkins")]
    public class MapMobSkins : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("몹 설정 이름 끝부분 (Melee, Ranged, MossTurtle, SporeShroom, StarDeer, ShadowMoth) 또는 Elite")]
            public string role = "";
            public Sprite sprite;
        }

        [Serializable]
        public class MapSkins
        {
            [Tooltip("알아보기용 이름 (예: 2맵 달의 뒷면)")]
            public string label = "";
            [Tooltip("1~5 = 그 맵, 6 = 블랙홀")]
            public int floor;
            public Entry[] entries = Array.Empty<Entry>();
        }

        public MapSkins[] maps = Array.Empty<MapSkins>();

        static MapMobSkins cached;
        static bool loaded;

        public static MapMobSkins Load()
        {
            if (!loaded)
            {
                loaded = true;
                cached = Resources.Load<MapMobSkins>("MapMobSkins");
            }
            return cached;
        }

        /// <summary>그 맵에서 이 역할에 쓸 그림들 (블랙홀은 여러 장). 없으면 빈 목록.</summary>
        public void Find(int floor, string role, List<Sprite> into)
        {
            into.Clear();
            foreach (var m in maps)
            {
                if (m == null || m.floor != floor) continue;
                foreach (var e in m.entries)
                    if (e != null && e.sprite != null && string.Equals(e.role, role, StringComparison.OrdinalIgnoreCase)) into.Add(e.sprite);
            }
        }

        /// <summary>몹의 역할 이름 (엘리트는 Elite, 아니면 설정 이름에서 "EnemyConfig_"를 뺀 것).</summary>
        public static string RoleOf(Enemy enemy)
        {
            if (enemy == null || enemy.Config == null) return "";
            if (enemy.IsElite) return "Elite";
            string n = enemy.Config.name;
            const string Prefix = "EnemyConfig_";
            return n.StartsWith(Prefix, StringComparison.Ordinal) ? n.Substring(Prefix.Length) : n;
        }
    }
}
