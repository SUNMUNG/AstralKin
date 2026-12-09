using AstralKin.Map;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 암흑성을 판 진행에 맞춰 움직인다 (12/9 NK, 승천). 규칙은 OrbitDarkStars.cs, 단계와 수치는 MetaRules의 Ascension.
    /// 인벤토리는 그 플레이어를 조종하는 PC에만 있어서, 이 PC가 조종하는 플레이어의 궤도만 다룬다 (암흑성 칸은 사람마다 다르다).
    /// - 판이 시작되면 (승천 단계는 방장의 것) 빈 궤도에 암흑성을 무작위 칸에 박는다. 판이 끝날 때까지 남는다.
    /// - 맵이 바뀌면 (승천 5단계부터) 암흑성이 한 칸씩 옮겨 간다.
    /// - 맵을 깨면 (승천 9단계부터) 옆 빈 칸 하나로 번진다.
    /// PlayerInventory가 붙인다 (프리팹을 고치지 않으려고).
    /// </summary>
    public class DarkStarCurse : MonoBehaviour
    {
        PlayerInventory inventory;
        readonly System.Random rng = new System.Random();
        int lastFloor = -1;

        void Awake() => inventory = GetComponent<PlayerInventory>();

        void OnEnable() => RunDirector.FloorCleared += OnFloorCleared;
        void OnDisable() => RunDirector.FloorCleared -= OnFloorCleared;

        bool IsMine => inventory != null && PlayerInventory.Local == inventory;

        static bool InRun(out RunDirector run)
        {
            run = RunDirector.Instance;
            return run != null && run.CurrentPhase != RunDirector.Phase.Idle;
        }

        void Update()
        {
            if (!IsMine || !InRun(out var run)) return;
            var orbit = inventory.Orbit;
            int level = run.Ascension;

            // 새 판 (궤도를 비우면 DarkStarLevel이 -1로 돌아온다) 또는 승천 단계가 늦게 도착했을 때: 다시 박는다
            if (orbit.DarkStarLevel != level)
            {
                orbit.PlantDarkStars(level, rng);
                lastFloor = run.Floor;
                int count = orbit.DarkStarCount;
                if (count > 0) Notice.Show($"승천 {level}: 암흑성 {count}개가 궤도에 박혔다", 4f);
                return;
            }

            if (run.Floor == lastFloor) return;
            bool forward = run.Floor > lastFloor;
            lastFloor = run.Floor;
            if (forward && Meta.Ascension.DarkStarDrift(level) && orbit.DriftDarkStars() > 0)
                Notice.Show("암흑성이 한 칸씩 옮겨 갔다", 3f);
        }

        /// <summary>맵의 보스를 깼을 때 (모든 PC가 각자): 암흑성이 옆 빈 칸으로 번진다.</summary>
        void OnFloorCleared(RunDirector run)
        {
            if (!IsMine || run == null) return;
            var orbit = inventory.Orbit;
            if (orbit.DarkStarLevel < 0 || !Meta.Ascension.DarkStarSpread(orbit.DarkStarLevel)) return;
            if (orbit.SpreadDarkStar(rng, Meta.Ascension.DarkStarSpreadMax, out _, out _))
                Notice.Show("암흑성이 옆 빈 칸으로 번졌다", 3f);
        }
    }
}
