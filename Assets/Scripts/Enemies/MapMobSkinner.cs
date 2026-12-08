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
                if (e != null && seen.Add(e)) TrySkin(e);
        }

        void TrySkin(Enemy enemy)
        {
            if (enemy.IsBoss || enemy.Config == null || enemy.Config.moveSpeed <= 0f) return; // 보스·움직이지 않는 기믹 물체는 그대로
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) return;
            int floor = run.Floor;
            if (floor < 1) return; // 1맵 근접(별꽃 꼬마)은 목록에 없어서 원래 모션 그림이 그대로 나온다
            var skins = MapMobSkins.Load();
            if (skins == null) return;
            skins.Find(floor, MapMobSkins.RoleOf(enemy), picks);
            if (picks.Count == 0) return;
            // 블랙홀: 몹마다 다른 맵의 삼켜진 그림. 네트워크 번호로 골라 모든 PC에서 같다 (네트워크 없이 혼자면 나온 순서 번호).
            // (GetInstanceID는 Unity 6.6에서 막혀 컴파일 오류가 나서 쓰지 않는다)
            ulong id = enemy.IsSpawned ? enemy.NetworkObjectId : offlineCounter++;
            var sprite = picks[(int)(id % (ulong)picks.Count)];

            // 몸 그림: 자식 그림 가운데 가장 큰 것 (앞쪽 표시 같은 작은 그림이 아니라 몸을 고르려고)
            SpriteRenderer target = null;
            float tallest = 0f;
            foreach (var sr in enemy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr == null || sr.sprite == null || !sr.enabled) continue;
                float h = sr.sprite.bounds.size.y;
                if (h > tallest) { tallest = h; target = sr; }
            }
            if (target == null) return;
            var animator = enemy.GetComponent<EnemySpriteAnimator>();
            if (animator != null) animator.enabled = false;
            var still = enemy.gameObject.GetComponent<StillMobSprite>();
            if (still == null) still = enemy.gameObject.AddComponent<StillMobSprite>();
            still.Setup(enemy, target, sprite);
        }
    }
}
