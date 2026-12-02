using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>던전 테마 목록 (순서가 테마 번호다). Resources/DungeonThemes에서 읽는다.</summary>
    [CreateAssetMenu(menuName = "AstralKin/Dungeon Theme Set", fileName = "DungeonThemes")]
    public class DungeonThemeSet : ScriptableObject
    {
        public DungeonTheme[] themes = new DungeonTheme[0];

        static DungeonThemeSet cached;

        public static DungeonThemeSet Load()
        {
            if (cached == null) cached = Resources.Load<DungeonThemeSet>("DungeonThemes");
            return cached;
        }

        public static DungeonTheme Get(int index)
        {
            var set = Load();
            if (set == null || set.themes == null || index < 0 || index >= set.themes.Length) return null;
            return set.themes[index];
        }
    }
}
