using System;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 도감 '몹' 탭에 올릴 일반 몹 목록 (12/12 NK: 도감은 게임에 있는 것을 거의 다 보여 준다).
    /// 1~5맵마다 일반 몹 6종 + 엘리트 1종 (MapMobSkins와 같은 역할 이름). 블랙홀 몹은 1~5맵 몹의 색만 바꾼 것이라 따로 올리지 않는다.
    /// 칸 하나 = 맵 번호 + 역할. 잡은 몹 기록은 MetaData.killedMobs에 "M맵_역할"로 남는다 (CodexRecorder).
    /// TEMP: 2~5맵 몹 이름은 그림 파일 이름으로 붙인 임시 이름이다. 최종 이름은 SH가 정한다. 인스펙터에서 바꾸면 그대로 들어간다.
    /// 에셋 위치: Resources/CodexMobs.asset
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Codex Mobs", fileName = "CodexMobs")]
    public class CodexMobs : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("1~5 = 그 맵")]
            public int floor = 1;
            [Tooltip("몹 설정 이름 끝부분 (Melee, Ranged, MossTurtle, SporeShroom, StarDeer, ShadowMoth) 또는 Elite")]
            public string role = "";
            public string displayName = "";
            [Tooltip("도감 칸에 보일 그림 (맵 정지 그림)")]
            public Sprite sprite;

            public string Key => Codex.MobKey(floor, role);
        }

        public Entry[] mobs = Array.Empty<Entry>();

        static CodexMobs cached;

        public static CodexMobs Load()
        {
            if (cached == null) cached = Resources.Load<CodexMobs>("CodexMobs");
            return cached;
        }

        public bool Has(string key)
        {
            foreach (var m in mobs)
                if (m != null && m.Key == key) return true;
            return false;
        }
    }
}
