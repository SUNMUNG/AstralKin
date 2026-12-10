using System.Collections.Generic;
using AstralKin.Map;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 모든 PC에서 새로 나온 몹을 보고 맵 그림을 입힌다 (네트워크로 보내는 것 없음: 맵 번호는 RunDirector가 이미 맞춰 준다).
    /// </summary>
    public class MapMobSkinner : MonoBehaviour
    {
        static MapMobSkinner instance;
        readonly HashSet<Enemy> seen = new HashSet<Enemy>();
        readonly List<Enemy> scratch = new List<Enemy>();
        readonly List<Sprite> picks = new List<Sprite>();
        ulong offlineCounter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || MapMobSkins.Load() == null) return;
            var go = new GameObject("[MapMobSkinner]");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MapMobSkinner>();
        }

        void Update()
        {
            if (Enemy.Alive.Count == 0)
            {
                if (seen.Count > 0) seen.Clear();
                return;
            }
            scratch.Clear();
            scratch.AddRange(Enemy.Alive);
            foreach (var e in scratch)
                if (e != null && seen.Add(e) && !TrySkin(e)) seen.Remove(e); // 몸 그림을 아직 못 찾았으면 다음 프레임에 다시 본다
        }

        // 입히거나 입힐 필요가 없다고 정했으면 true, 몸 그림을 아직 못 찾아서 다음에 다시 봐야 하면 false.
        bool TrySkin(Enemy enemy)
        {
            if (enemy.IsBoss || enemy.Config == null || enemy.Config.moveSpeed <= 0f) return true; // 보스·움직이지 않는 기믹 물체는 그대로
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) return true;
            int floor = run.Floor;
            if (floor < 1) return true; // 1맵 근접(별꽃 꼬마)은 목록에 없어서 원래 모션 그림이 그대로 나온다
            var skins = MapMobSkins.Load();
            if (skins == null) return true;
            string role = MapMobSkins.RoleOf(enemy);
            skins.Find(floor, role, picks);
            if (picks.Count == 0)
            {
                WarnNoSkin(floor, role);
                return true;
            }
            // 몸 그림: 자식 그림 가운데 가장 큰 것 (앞쪽 표시 같은 작은 그림이 아니라 몸을 고르려고)
            SpriteRenderer target = null;
            float tallest = 0f;
            foreach (var sr in enemy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr == null || sr.sprite == null || !sr.enabled) continue;
                float h = sr.sprite.bounds.size.y;
                if (h > tallest) { tallest = h; target = sr; }
            }
            // 적 등장 연출(EnemyFeel 8번)이 새 몹의 그림을 전부 잠깐 꺼 둔다. 그 사이에 처음 보면 켜진 그림이 하나도 없어서
            // 예전에는 여기서 그냥 끝나 버렸고, 다시 보지 않아 프리팹 기본 그림(옛 몹 외형)이 그대로 나왔다 (12/10).
            // 꺼져 있어도 몹의 몸 그림(Enemy.Visual)에 미리 입혀 두면, 나타나는 순간부터 맵 그림이다.
            if (target == null && enemy.Visual != null && enemy.Visual.sprite != null) target = enemy.Visual;
            if (target == null) return false;
            // 블랙홀: 몹마다 다른 맵의 삼켜진 그림. 네트워크 번호로 골라 모든 PC에서 같다 (네트워크 없이 혼자면 나온 순서 번호).
            // (GetInstanceID는 Unity 6.6에서 막혀 컴파일 오류가 나서 쓰지 않는다)
            ulong id = enemy.IsSpawned ? enemy.NetworkObjectId : offlineCounter++;
            var sprite = picks[(int)(id % (ulong)picks.Count)];
            var animator = enemy.GetComponent<EnemySpriteAnimator>();
            if (animator != null) animator.enabled = false;
            var still = enemy.gameObject.GetComponent<StillMobSprite>();
            if (still == null) still = enemy.gameObject.AddComponent<StillMobSprite>();
            still.Setup(enemy, target, sprite);
            return true;
        }

        // 확정 몹 그림 지키기: 맵 그림이 없는 몹이 나오면 (몹 설정 이름이 바뀌었거나 목록에서 빠졌거나) 옛 기본 외형이 그대로 보인다.
        // 조용히 넘어가지 않게 에디터·개발 빌드 콘솔에 맵·역할마다 한 번 경고를 남긴다. 1맵 근접(별꽃 꼬마)만 일부러 목록에 없다.
        readonly HashSet<string> warned = new HashSet<string>();

        void WarnNoSkin(int floor, string role)
        {
            if (!Debug.isDebugBuild) return; // 에디터·개발 빌드에서만 (DEVELOPMENT_BUILD 지시어는 Unity 6.6에서 곧 없어진다는 경고 UAC0009)
            if (floor == 1 && string.Equals(role, "Melee", System.StringComparison.OrdinalIgnoreCase)) return;
            if (!warned.Add(floor + "/" + role)) return;
            Debug.LogWarning($"[MapMobSkins] {floor}맵 '{role}' 몹의 맵 그림이 Resources/MapMobSkins.asset에 없어 프리팹 기본 외형이 나옵니다. 몹 설정 이름(EnemyConfig_)이나 목록을 확인하세요.");
        }
    }
}
