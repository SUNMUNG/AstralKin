using System;
using AstralKin.Map;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>판 하나의 결과 (결과 화면이 보여 준다).</summary>
    public class RunResult
    {
        public enum End { Cleared, Wiped, Stopped }

        public End Reason;
        /// <summary>블랙홀까지 깼는지.</summary>
        public bool BlackHole;
        public int LastMap;
        public int Maps;
        public int Bosses;
        public int FirstKills;
        public int BaseStarlight;
        public int BonusStarlight;
        public int TotalStarlight;
        public float Seconds;
        public int Ascension;
        /// <summary>이번 클리어로 새 승천 단계가 열렸으면 그 단계 (아니면 0).</summary>
        public int AscensionOpened;
        public bool FirstEnding;
        public bool TrueEnding;
    }

    /// <summary>
    /// 판이 끝나면 진행도로 영구 화폐를 정산한다 (테스트 기획 Q28, 16-3).
    /// 맵 클리어 10, 보스 처치 10, 보스 첫 처치 +30, 블랙홀 클리어 +50. 협동에서는 모두 같은 기준으로 각자 자기 세이브에 받는다.
    /// (보스 첫 처치와 별빛 획득 강화는 각자의 세이브를 따르므로 그 몫은 사람마다 다를 수 있다.)
    /// 판이 끝나는 때: 열린 마지막 맵을 깸, 모두 쓰러짐, 방장이 판을 끝냄.
    /// </summary>
    public static class RunSummary
    {
        static bool active, settled;
        static int maps, bosses, firstKills;
        static bool blackHole;

        /// <summary>가장 최근 결과 (없으면 null).</summary>
        public static RunResult Last { get; private set; }

        /// <summary>정산이 끝났을 때 (결과 화면이 듣는다).</summary>
        public static event Action<RunResult> Settled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            active = settled = false;
            Last = null;
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.FloorCleared -= OnFloorCleared;
            RunDirector.RunCleared -= OnRunCleared;
            RunDirector.RunEnded -= OnRunEnded;
            PlayerNetwork.AllPlayersDown -= OnAllDown;
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.FloorCleared += OnFloorCleared;
            RunDirector.RunCleared += OnRunCleared;
            RunDirector.RunEnded += OnRunEnded;
            PlayerNetwork.AllPlayersDown += OnAllDown;
        }

        static void OnRunStarted(RunDirector run)
        {
            active = true;
            settled = false;
            maps = bosses = firstKills = 0;
            blackHole = false;
        }

        /// <summary>맵 보스를 잡았을 때 (블랙홀 보스는 OnRunCleared에서 센다).</summary>
        static void OnFloorCleared(RunDirector run)
        {
            if (!active || settled) return;
            CountBoss(run.Floor);
        }

        static void CountBoss(int map)
        {
            maps++;
            bosses++;
            if (MetaSave.Data.bossFirstKills.Contains(map)) return;
            MetaSave.Data.bossFirstKills.Add(map);
            firstKills++;
            MetaSave.Commit(); // 판 도중에 꺼져도 첫 처치 기록은 남는다
        }

        static void OnRunCleared(RunDirector run)
        {
            if (!active || settled) return;
            if (run.IsBlackHole)
            {
                CountBoss(run.Floor);
                blackHole = true;
            }
            Settle(run, RunResult.End.Cleared);
        }

        static void OnAllDown()
        {
            var run = RunDirector.Instance;
            if (!active || settled || run == null || run.CurrentPhase == RunDirector.Phase.Idle) return;
            Settle(run, RunResult.End.Wiped);
        }

        static void OnRunEnded(RunDirector run)
        {
            if (active && !settled) Settle(run, RunResult.End.Stopped);
            active = false;
        }

        static void Settle(RunDirector run, RunResult.End reason)
        {
            settled = true;
            var data = MetaSave.Data;
            var r = new RunResult
            {
                Reason = reason,
                BlackHole = blackHole,
                LastMap = run != null ? run.Floor : 1,
                Maps = maps,
                Bosses = bosses,
                FirstKills = firstKills,
                Seconds = run != null ? run.RunElapsed : 0f,
                Ascension = run != null ? run.Ascension : 0
            };
            r.BaseStarlight = maps * MetaRules.PerMapClear + bosses * MetaRules.PerBossKill + firstKills * MetaRules.FirstBossKill
                              + (blackHole ? MetaRules.BlackHoleClear : 0);
            r.BonusStarlight = Mathf.RoundToInt(r.BaseStarlight * MetaTree.Value(TreeEffect.StarlightGain) / 100f);
            r.TotalStarlight = r.BaseStarlight + r.BonusStarlight;

            data.starlight += r.TotalStarlight;
            data.runs++;
            if (blackHole)
            {
                data.clears++;
                r.FirstEnding = !data.sawEnding;
                data.sawEnding = true;
                // 열린 가장 높은 단계로 깨면 다음 승천 단계가 열린다 (질답지 10-2, 최대 20).
                // 시험용으로 더 높은 단계를 골라 깼으면 그 다음 단계까지 연다 (예전엔 늘 한 단계만 올라 승천 20을 깨도 "1단계 열림"이 떴다)
                // 시험용 '승천 모두 열기'로 고른 단계로 깼을 때는 세이브의 열린 단계를 올리지 않는다
                if (!MetaSave.AllAscensionOpenForTest && r.Ascension >= data.ascension && data.ascension < MetaRules.MaxAscension)
                {
                    data.ascension = Mathf.Min(MetaRules.MaxAscension, r.Ascension + 1);
                    r.AscensionOpened = data.ascension;
                }
                if (r.Ascension >= MetaRules.TrueEndingAscension && !data.sawTrueEnding)
                {
                    data.sawTrueEnding = true;
                    r.TrueEnding = true;
                }
            }
            MetaSave.Commit();
            Last = r;
            Debug.Log($"[결과] {(reason == RunResult.End.Cleared ? "클리어" : reason == RunResult.End.Wiped ? "전멸" : "판 끝")} " +
                      $"({MetaRules.MapName(r.LastMap)}, 승천 {r.Ascension}): 맵 {maps}, 보스 {bosses}, 첫 처치 {firstKills}, 블랙홀 {(blackHole ? "예" : "아니오")} → " +
                      $"{MetaRules.Currency} +{r.TotalStarlight} (기본 {r.BaseStarlight}, 강화 +{r.BonusStarlight}), 보유 {data.starlight}" +
                      (r.AscensionOpened > 0 ? $", 승천 {r.AscensionOpened}단계 열림" : "") + (r.FirstEnding ? ", 첫 엔딩" : "") + (r.TrueEnding ? ", 진짜 엔딩" : ""));
            Settled?.Invoke(r);
        }
    }
}
