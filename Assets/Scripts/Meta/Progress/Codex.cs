using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Map;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 도감의 몹·보스 기록 (12/12 NK). 적이 죽은 모습이 되는 순간(Enemy.AnyDeathShown, 모든 PC)에 그 PC의 세이브에 남긴다.
    /// 협동에서는 같은 방에서 잡으면 모두의 도감에 들어간다 (각자 자기 세이브).
    /// - 보스: 몹 설정 이름(EnemyConfig_Boss_…)으로 남긴다. 목록과 그림은 BossPool(맵마다 후보 3마리, 블랙홀 1마리)에서 가져온다.
    /// - 일반 몹: "M맵_역할"로 남긴다 (CodexMobs 목록에 있는 것만). 판 밖(마을·시험 씬)과 블랙홀 몹은 남기지 않는다.
    /// </summary>
    public static class Codex
    {
        public class BossEntry
        {
            public int Map; // 1~5, 6 = 블랙홀
            public Enemy Prefab;
            public string Key;
        }

        static List<BossEntry> bosses;

        public static string MobKey(int floor, string role) => $"M{floor}_{role}";
        public static string BossKey(Enemy enemy) => enemy != null && enemy.Config != null ? enemy.Config.name : "";

        /// <summary>역할 이름을 화면 글로 (몹 칸 설명).</summary>
        public static string RoleName(string role) => role switch
        {
            "Melee" => "근접",
            "Ranged" => "원거리",
            "MossTurtle" => "방어",
            "SporeShroom" => "자폭",
            "StarDeer" => "돌진",
            "ShadowMoth" => "무리",
            "Elite" => "엘리트",
            _ => role,
        };

        public static bool KilledMob(string key) => MetaSave.Data.killedMobs.Contains(key);
        public static bool KilledBoss(string key) => MetaSave.Data.killedBosses.Contains(key);

        /// <summary>도감에 올릴 보스: BossPool 순서(1맵 후보 3 … 5맵 후보 3, 블랙홀). 같은 보스는 한 번만.</summary>
        public static List<BossEntry> Bosses()
        {
            if (bosses != null) return bosses;
            bosses = new List<BossEntry>();
            var pool = BossPool.Load();
            if (pool == null || pool.maps == null) return bosses;
            var seen = new HashSet<string>();
            for (int i = 0; i < pool.maps.Length; i++)
            {
                var m = pool.maps[i];
                if (m == null || m.bosses == null) continue;
                foreach (var b in m.bosses)
                {
                    string key = BossKey(b);
                    if (b == null || key == "" || !seen.Add(key)) continue;
                    bosses.Add(new BossEntry { Map = i + 1, Prefab = b, Key = key });
                }
            }
            return bosses;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            bosses = null;
            // 에디터에서 도메인 다시 불러오기를 끈 채로 플레이를 다시 누르면 static 구독이 남아 있어서 먼저 뺀다
            Enemy.AnyDeathShown -= OnDeathShown;
            Enemy.AnyDeathShown += OnDeathShown;
        }

        static void OnDeathShown(Enemy enemy)
        {
            if (enemy == null || enemy.Config == null) return;
            var data = MetaSave.Data;
            if (enemy.IsBoss)
            {
                string key = BossKey(enemy);
                if (data.killedBosses.Contains(key)) return;
                data.killedBosses.Add(key);
                MetaSave.Commit();
                return;
            }
            if (enemy.Config.moveSpeed <= 0f) return; // 빛 열매 같은 보스 기믹 물체
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle || run.IsBlackHole) return;
            string mob = MobKey(run.Floor, MapMobSkins.RoleOf(enemy));
            var book = CodexMobs.Load();
            if (book == null || !book.Has(mob) || data.killedMobs.Contains(mob)) return;
            data.killedMobs.Add(mob);
            MetaSave.Commit();
        }
    }
}
