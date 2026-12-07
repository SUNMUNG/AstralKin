using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AstralKin.Enemies;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shared;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 판별 기록기 (12/7 "데이터를 정확하게 보기 위해 판마다 로그를 자세히 남기기").
    /// 사람이 하는 판이든 봇 판이든 모든 빌드에서 자동으로 켜지고, 판 하나마다 폴더 하나를 남긴다.
    ///   persistentDataPath/RunLogs/<날짜_시각>_<시드>/
    ///     run.txt     판 정보(버전·시드·승천·인원·별빛 나무)와 결과 요약
    ///     events.csv  모든 사건: 방 들어감·싸움 시작·웨이브·방 깸, 맞음(때린 적·피해·남은 체력), 쓰러짐·일어남,
    ///                 적 처치(이름·살아 있던 시간), 아이템 얻음, 재화 변화, 진화, 보스 체력 75·50·25%, 맵 깸, 판 끝
    ///     rooms.csv   방마다 한 줄 (싸움 시간, 팀이 준 피해, 받은 피해·맞은 횟수·가장 큰 한 방·가장 아프게 때린 적, 행동 횟수 등)
    ///     floors.csv  맵마다 한 줄 (형태, 능력치, 궤도 축, 시너지, 얻은 아이템, 보스전)
    ///   RunLogs/all_runs.csv, all_rooms.csv, all_floors.csv: 모든 판을 한 파일에 이어 쓴 것 (스프레드시트로 한 번에 보기)
    /// 각 PC는 자기 캐릭터 기준으로 남긴다 (받은 피해·행동·아이템은 내 것, 준 피해와 적 처치는 팀 전체).
    /// 끄려면 실행 인자 -norunlog. 오래된 판 폴더는 최근 200개만 남긴다.
    /// </summary>
    public class RunLogger : MonoBehaviour
    {
        public const string FolderName = "RunLogs";
        const int KeepRuns = 200;
        const float FlushInterval = 2f;

        public static RunLogger Instance { get; private set; }
        /// <summary>지금 판의 기록 폴더 (판 중이 아니면 마지막 판의 폴더, 없으면 null).</summary>
        public static string CurrentFolder { get; private set; }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] GradeShort = { "C", "R", "L", "M" };

        const string RoomHeader = "run,players,ascension,floor,room,type,enter_s,walk_s,fight_s,result,enemies,elites,bosses,enemy_hp,team_dealt,team_dps," +
                                  "taken,hits,biggest_hit,top_source,top_source_dmg,hp_start,hp_end,max_hp,downs,revives,coins_in,coins_out,items," +
                                  "attacks,heavies,skill_q,skill_e,ult,dashes";
        const string FloorHeader = "run,players,ascension,floor,time_s,fight_s,rooms,team_dps,taken,hits,downs,revives,coins_in,coins_out,coins_end," +
                                   "items_c,items_r,items_l,items_m,orbit_items,form,max_hp,phys_mul,magic_mul,crit_pct,crit_mul,atkspd_pct,dmg_red_pct," +
                                   "axes,synergy,boss_s,boss_hp,boss_taken,items_got";
        const string RunHeader = "run,date,version,seed,players,ascension,result,last_floor,time_s,downs,taken,team_dealt,kills,coins_end,starlight,form,synergy,tree_levels";

        class RoomRec
        {
            public int Floor, Index;
            public string Type;
            public float Enter, FightStart = -1f, FightEnd = -1f;
            public int Enemies, Elites, Bosses, Hits, Downs, Revives, CoinsIn, CoinsOut, Items;
            public float EnemyHp, Dealt, Taken, Biggest, HpStart, MaxHp;
            public readonly Dictionary<string, float> BySource = new Dictionary<string, float>();
            public readonly int[] Actions = new int[6]; // 공격, 강공격, Q, E, R, 대시
            public bool Logged, Cleared;
        }

        class FloorRec
        {
            public int Floor;
            public float Start, FightTime, Dealt, Taken;
            public int Hits, Downs, Revives, CoinsIn, CoinsOut, Rooms;
            public readonly int[] Items = new int[4];
            public readonly List<string> Got = new List<string>();
            public float BossTime = -1f, BossHp, BossTaken;
        }

        class EnemyRec
        {
            public float Hp, Born;
            public string Name;
            public bool Elite, Boss;
            public int BossMark; // 보스 체력 75·50·25%를 몇 개 지났는지
        }

        readonly Dictionary<Enemy, EnemyRec> enemies = new Dictionary<Enemy, EnemyRec>();
        readonly List<Enemy> gone = new List<Enemy>();
        readonly StringBuilder events = new StringBuilder();
        readonly StringBuilder rooms = new StringBuilder();
        readonly StringBuilder floors = new StringBuilder();
        readonly StringBuilder allRooms = new StringBuilder();
        readonly StringBuilder allFloors = new StringBuilder();

        string root, folder, runId;
        bool active;
        float runStart, nextFlush;
        RoomRec room;
        Room roomObj;
        FloorRec floor;
        int lastCoins, totalDowns, kills;
        float totalTaken, totalDealt;
        string lastForm;
        PlayerHealth hookedHealth;
        PlayerMotor hookedMotor;
        PlayerInventory hookedInventory;
        int players, ascension, seed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == "-norunlog") return;
            var go = new GameObject("RunLogger");
            DontDestroyOnLoad(go);
            go.AddComponent<RunLogger>();
        }

        void Awake()
        {
            Instance = this;
            root = Path.Combine(Application.persistentDataPath, FolderName);
        }

        void OnEnable()
        {
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.FloorCleared += OnFloorCleared;
            RunDirector.RunCleared += OnRunCleared;
            RunDirector.RunEnded += OnRunEnded;
            RunSummary.Settled += OnSettled;
            PlayerHealth.LocalHit += OnLocalHit;
        }

        void OnDisable()
        {
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.FloorCleared -= OnFloorCleared;
            RunDirector.RunCleared -= OnRunCleared;
            RunDirector.RunEnded -= OnRunEnded;
            RunSummary.Settled -= OnSettled;
            PlayerHealth.LocalHit -= OnLocalHit;
            Unhook();
            Flush();
        }

        void OnApplicationQuit()
        {
            if (active) EndRun("게임 종료", RunDirector.Instance);
            Flush();
        }

        // ---- 판 시작·끝 ----

        void OnRunStarted(RunDirector run)
        {
            if (active) EndRun("새 판 시작", run);
            active = true;
            runStart = Time.time;
            seed = run.Seed;
            ascension = run.Ascension;
            players = Room.PlayerCount;
            runId = DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv);
            folder = Path.Combine(root, $"{runId}_{(uint)seed:x8}");
            CurrentFolder = folder;
            try { Directory.CreateDirectory(folder); }
            catch (Exception e) { Debug.LogWarning($"[RUNLOG] 기록 폴더를 만들지 못했어요: {e.Message}"); active = false; return; }
            Prune();

            room = null; roomObj = null; floor = null;
            enemies.Clear();
            totalDowns = 0; kills = 0; totalTaken = 0f; totalDealt = 0f;
            lastCoins = RunCurrency.Amount;
            lastForm = null;
            Unhook();

            var sb = new StringBuilder();
            sb.AppendLine("AstralKin 판 기록");
            sb.AppendLine($"날짜: {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv)}");
            sb.AppendLine($"버전: {Application.version} (Unity {Application.unityVersion}){(Debug.isDebugBuild ? ", 개발 빌드" : "")}");
            sb.AppendLine($"시드: {seed}, 승천: {ascension}, 인원: {players}, 시작 재화: {RunCurrency.Amount}");
            sb.AppendLine($"별빛 나무: {TreeSummary()}");
            sb.AppendLine($"영구 진행: 별빛 {MetaSave.Starlight}, 판 수 {MetaSave.Data.runs}, 클리어 {MetaSave.Data.clears}, 열린 승천 {MetaSave.Data.ascension}");
            File.WriteAllText(Path.Combine(folder, "run.txt"), sb.ToString(), Encoding.UTF8);

            events.Append("t_s,floor,room,type,event,what,value,hp,detail\n");
            rooms.Append(RoomHeader).Append('\n');
            floors.Append(FloorHeader).Append('\n');
            LogEvent("run_start", $"승천 {ascension}", players, null, $"시드 {seed}");
            Debug.Log($"[RUNLOG] 판 기록 시작: {folder}");
        }

        void OnFloorCleared(RunDirector run)
        {
            if (!active) return;
            LogEvent("floor_clear", $"{run.Floor}맵", 0, null, RunDirector.FormatTime(Time.time - runStart));
        }

        void OnRunCleared(RunDirector run) => EndRun("클리어", run);
        void OnRunEnded(RunDirector run) => EndRun(run != null && run.CurrentPhase == RunDirector.Phase.RunCleared ? "클리어" : "끝 (쓰러짐 또는 중단)", run);

        RunResult settled;
        void OnSettled(RunResult r)
        {
            settled = r;
            if (folder == null) return;
            // 정산은 판 끝 직후에 온다: run.txt에 덧붙인다
            try
            {
                File.AppendAllText(Path.Combine(folder, "run.txt"),
                    $"정산: {r.Reason}, 마지막 맵 {r.LastMap}, 깬 맵 {r.Maps}, 보스 {r.Bosses} (첫 처치 {r.FirstKills}), 블랙홀 {(r.BlackHole ? "예" : "아니오")}, " +
                    $"별빛 +{r.TotalStarlight} (기본 {r.BaseStarlight}, 강화 +{r.BonusStarlight})" +
                    (r.AscensionOpened > 0 ? $", 승천 {r.AscensionOpened}단계 열림" : "") + "\n", Encoding.UTF8);
            }
            catch (Exception) { }
        }

        void EndRun(string reason, RunDirector run)
        {
            if (!active) return;
            // 적은 여기서 다시 세지 않는다: 판 끝 정리로 사라지는 적이 처치로 잡히지 않게
            TrackCoins();
            CloseRoom(reason);
            CloseFloor();
            active = false;
            float time = Time.time - runStart;
            if (time < 10f && kills == 0 && totalTaken <= 0f)
            {
                // 시작하자마자 끝난 판 (예: 게임을 끄기 직전에 새 판이 열림): 기록을 남기지 않는다
                events.Clear(); rooms.Clear(); floors.Clear(); allRooms.Clear(); allFloors.Clear();
                try { Directory.Delete(folder, true); } catch (Exception) { }
                folder = null;
                CurrentFolder = null;
                settled = null;
                return;
            }
            var me = PlayerNetwork.LocalPlayer;
            string form = FormName(me);
            string syn = SynergyText(PlayerInventory.Local);
            int lastFloor = run != null ? run.Floor : 0;
            LogEvent("run_end", reason, lastFloor, me, RunDirector.FormatTime(time));

            string line = string.Join(",", runId, DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv), Csv(Application.version), seed, players, ascension, Csv(reason),
                lastFloor, F0(time), totalDowns, F0(totalTaken), F0(totalDealt), kills, RunCurrency.Amount,
                settled != null ? settled.TotalStarlight : 0, Csv(form), Csv(syn), Csv(TreeSummary()));
            AppendRoot("all_runs.csv", RunHeader, line + "\n");
            try
            {
                File.AppendAllText(Path.Combine(folder, "run.txt"),
                    $"결과: {reason}, {lastFloor}맵까지, 걸린 시간 {RunDirector.FormatTime(time)}, 쓰러짐 {totalDowns}, 받은 피해 {time:0}초 동안 {totalTaken:0}, " +
                    $"팀이 준 피해 {totalDealt:0}, 처치 {kills}, 남은 재화 {RunCurrency.Amount}, 형태 {form}, 시너지 {syn}\n", Encoding.UTF8);
            }
            catch (Exception) { }
            Flush();
            settled = null;
            Debug.Log($"[RUNLOG] 판 기록 끝: {reason}, {lastFloor}맵, {RunDirector.FormatTime(time)} → {folder}");
        }

        // ---- 매 프레임 ----

        void Update()
        {
            if (Time.unscaledTime >= nextFlush) { nextFlush = Time.unscaledTime + FlushInterval; Flush(); }
            var run = RunDirector.Instance;
            if (!active || run == null || run.CurrentPhase == RunDirector.Phase.Idle) return;
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
            Hook(me);

            if (floor == null || floor.Floor != run.Floor)
            {
                CloseRoom("left");
                CloseFloor();
                floor = new FloorRec { Floor = run.Floor, Start = Time.time };
                LogEvent("floor_start", $"{run.Floor}맵", 0, me, null);
            }

            var current = Room.Current;
            if (current != roomObj)
            {
                CloseRoom("left");
                roomObj = current;
                if (current != null)
                {
                    room = new RoomRec
                    {
                        Floor = run.Floor,
                        Index = current.FloorIndex,
                        Type = run.CurrentNode.HasValue ? run.CurrentNode.Value.ToString() : "?",
                        Enter = Time.time,
                        HpStart = me.Health.Health,
                        MaxHp = me.Health.MaxHealth
                    };
                    current.WaveStarted += OnWave;
                    LogEvent("room_enter", room.Type, room.Index, me, null);
                }
            }

            TrackEnemies();
            TrackCoins();
            TrackForm(me);

            if (room != null && roomObj != null)
            {
                if (room.FightStart < 0f && roomObj.CurrentState == Room.State.Fighting)
                {
                    room.FightStart = Time.time;
                    LogEvent("fight_start", room.Type, room.Index, me, null);
                }
                if (room.FightStart >= 0f && room.FightEnd < 0f && roomObj.CurrentState == Room.State.Cleared)
                {
                    room.FightEnd = Time.time;
                    room.Cleared = true;
                    // 줄은 방을 떠날 때 쓴다 (깬 뒤에 줍는 재화·상자 아이템까지 이 방에 넣으려고)
                    LogEvent("room_clear", room.Type, room.Index, me, $"{room.FightEnd - room.FightStart:0.0}초");
                }
            }
        }

        void OnWave(Room r, int wave)
        {
            if (active && r == roomObj) LogEvent("wave", room != null ? room.Type : "?", wave + 1, PlayerNetwork.LocalPlayer, null);
        }

        // ---- 구독 ----

        void Hook(PlayerNetwork me)
        {
            if (me.Health != hookedHealth)
            {
                if (hookedHealth != null) { hookedHealth.Downed -= OnDowned; hookedHealth.Revived -= OnRevived; }
                hookedHealth = me.Health;
                if (hookedHealth != null) { hookedHealth.Downed += OnDowned; hookedHealth.Revived += OnRevived; }
            }
            if (me.Motor != hookedMotor)
            {
                if (hookedMotor != null) hookedMotor.ActionPlayed -= OnAction;
                hookedMotor = me.Motor;
                if (hookedMotor != null) hookedMotor.ActionPlayed += OnAction;
            }
            var inv = PlayerInventory.Local;
            if (inv != hookedInventory)
            {
                if (hookedInventory != null) hookedInventory.Acquired -= OnAcquired;
                hookedInventory = inv;
                if (hookedInventory != null) hookedInventory.Acquired += OnAcquired;
            }
        }

        void Unhook()
        {
            if (hookedHealth != null) { hookedHealth.Downed -= OnDowned; hookedHealth.Revived -= OnRevived; }
            if (hookedMotor != null) hookedMotor.ActionPlayed -= OnAction;
            if (hookedInventory != null) hookedInventory.Acquired -= OnAcquired;
            hookedHealth = null; hookedMotor = null; hookedInventory = null;
        }

        void OnLocalHit(PlayerHealth hp, DamageInfo info, float beforeModifiers, float taken)
        {
            if (!active || hp == null || PlayerNetwork.LocalPlayer == null || hp != PlayerNetwork.LocalPlayer.Health) return;
            string src = SourceName(info.Source);
            totalTaken += taken;
            if (room != null)
            {
                room.Taken += taken;
                room.Hits++;
                if (taken > room.Biggest) room.Biggest = taken;
                room.BySource.TryGetValue(src, out float s);
                room.BySource[src] = s + taken;
            }
            if (floor != null) { floor.Taken += taken; floor.Hits++; }
            LogEvent("hit", src, taken, PlayerNetwork.LocalPlayer, Mathf.Abs(beforeModifiers - taken) > 0.05f ? $"영구 성장 전 {beforeModifiers:0.#}" : null);
        }

        void OnDowned()
        {
            if (!active) return;
            totalDowns++;
            if (room != null) room.Downs++;
            if (floor != null) floor.Downs++;
            LogEvent("down", room != null ? room.Type : "?", totalDowns, PlayerNetwork.LocalPlayer, null);
        }

        void OnRevived()
        {
            if (!active) return;
            if (room != null) room.Revives++;
            if (floor != null) floor.Revives++;
            LogEvent("revive", room != null ? room.Type : "?", 0, PlayerNetwork.LocalPlayer, null);
        }

        void OnAction(PlayerAction action, Vector2 dir, float duration)
        {
            if (!active || room == null) return;
            int i = action switch
            {
                PlayerAction.Attack => 0,
                PlayerAction.Heavy => 1,
                PlayerAction.SkillQ => 2,
                PlayerAction.SkillE => 3,
                PlayerAction.Ult => 4,
                PlayerAction.Dash => 5,
                _ => -1
            };
            if (i >= 0) room.Actions[i]++;
        }

        void OnAcquired(ItemData item)
        {
            if (!active || item == null) return;
            string context = room != null ? room.Type : "?";
            if (room != null) room.Items++;
            if (floor != null)
            {
                if (item.kind == ItemKind.Passive) floor.Items[Mathf.Clamp((int)item.grade, 0, 3)]++;
                floor.Got.Add($"{item.displayName}({GradeShort[Mathf.Clamp((int)item.grade, 0, 3)]})");
            }
            LogEvent("item", item.displayName, (int)item.grade, PlayerNetwork.LocalPlayer, $"{item.kind}, {GradeShort[Mathf.Clamp((int)item.grade, 0, 3)]}, {context} 방");
        }

        // ---- 추적 ----

        void TrackEnemies()
        {
            foreach (var e in Enemy.Alive)
            {
                if (e == null) continue;
                if (!enemies.TryGetValue(e, out var rec))
                {
                    rec = new EnemyRec { Hp = e.Health, Born = Time.time, Name = EnemyName(e), Elite = e.IsElite, Boss = e.IsBoss };
                    enemies[e] = rec;
                    if (room != null)
                    {
                        room.Enemies++;
                        room.EnemyHp += e.MaxHealth;
                        if (rec.Boss) room.Bosses++;
                        else if (rec.Elite) room.Elites++;
                    }
                    continue;
                }
                if (e.Health < rec.Hp) AddDealt(rec.Hp - e.Health);
                rec.Hp = e.Health;
                if (rec.Boss && e.MaxHealth > 0f)
                {
                    float ratio = e.Health / e.MaxHealth;
                    while (rec.BossMark < 3 && ratio <= 0.75f - rec.BossMark * 0.25f)
                    {
                        rec.BossMark++;
                        LogEvent("boss_hp", rec.Name, 100 - rec.BossMark * 25, PlayerNetwork.LocalPlayer, $"{Time.time - rec.Born:0.0}초");
                    }
                }
            }
            gone.Clear();
            foreach (var kv in enemies)
                if (kv.Key == null || !Enemy.Alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var e in gone)
            {
                var rec = enemies[e];
                // 목록에서 빠진 적은 남은 체력을 마지막 타격으로 본다 (죽는 프레임을 놓쳐도 합이 맞게)
                AddDealt(Mathf.Max(0f, rec.Hp));
                kills++;
                LogEvent("kill", rec.Name, Time.time - rec.Born, PlayerNetwork.LocalPlayer, rec.Boss ? "보스" : rec.Elite ? "엘리트" : null);
                enemies.Remove(e);
            }
        }

        void AddDealt(float amount)
        {
            totalDealt += amount;
            if (room != null) room.Dealt += amount;
            if (floor != null) floor.Dealt += amount;
        }

        void TrackCoins()
        {
            int now = RunCurrency.Amount;
            int diff = now - lastCoins;
            lastCoins = now;
            if (diff == 0) return;
            if (diff > 0)
            {
                if (floor != null) floor.CoinsIn += diff;
                if (room != null) room.CoinsIn += diff;
            }
            else
            {
                if (floor != null) floor.CoinsOut -= diff;
                if (room != null) room.CoinsOut -= diff;
            }
            LogEvent("coins", room != null ? room.Type : "?", diff, PlayerNetwork.LocalPlayer, $"보유 {now}");
        }

        void TrackForm(PlayerNetwork me)
        {
            string form = FormName(me);
            if (form == lastForm) return;
            if (lastForm != null) LogEvent("form", form, me.Form != null ? me.Form.Tier : 0, me, $"{lastForm} → {form}");
            lastForm = form;
        }

        // ---- 줄 쓰기 ----

        void CloseRoom(string result)
        {
            if (room != null && !room.Logged && room.FightStart >= 0f)
            {
                // 싸우다 판이 끝나거나(보스 처치로 클리어, 모두 쓰러짐) 방을 떠났다: 그때까지를 남긴다
                if (room.FightEnd < 0f) room.FightEnd = Time.time;
                var me = PlayerNetwork.LocalPlayer;
                if (me != null) LogRoom(room, me, room.Cleared ? "cleared" : result);
            }
            else if (room != null && !room.Logged && (room.CoinsIn + room.CoinsOut + room.Items > 0 || room.Type == "Shop" || room.Type == "Treasure"))
            {
                // 싸움이 없는 방(상점·보물·진화)도 재화나 아이템이 오갔으면 한 줄 남긴다 (싸움 시간 0)
                room.FightStart = room.FightEnd = Time.time;
                var me = PlayerNetwork.LocalPlayer;
                if (me != null) LogRoom(room, me, "visit");
            }
            if (roomObj != null) roomObj.WaveStarted -= OnWave;
            room = null;
            roomObj = null;
        }

        void LogRoom(RoomRec r, PlayerNetwork me, string result)
        {
            r.Logged = true;
            float fight = Mathf.Max(0f, r.FightEnd - r.FightStart);
            if (floor != null)
            {
                floor.FightTime += fight;
                floor.Rooms++;
                if (r.Bosses > 0) { floor.BossTime = fight; floor.BossHp = r.EnemyHp; floor.BossTaken = r.Taken; }
            }
            string top = "";
            float topDmg = 0f;
            foreach (var kv in r.BySource) if (kv.Value > topDmg) { topDmg = kv.Value; top = kv.Key; }
            string line = string.Join(",", runId, players, ascension, r.Floor, r.Index, r.Type, F1(r.Enter - runStart), F1(Mathf.Max(0f, r.FightStart - r.Enter)),
                F1(fight), Csv(result), r.Enemies, r.Elites, r.Bosses, F0(r.EnemyHp), F0(r.Dealt), F1(fight > 0f ? r.Dealt / fight : 0f),
                F0(r.Taken), r.Hits, F0(r.Biggest), Csv(top), F0(topDmg), F0(r.HpStart), F0(me.Health.Health), F0(r.MaxHp), r.Downs, r.Revives,
                r.CoinsIn, r.CoinsOut, r.Items, r.Actions[0], r.Actions[1], r.Actions[2], r.Actions[3], r.Actions[4], r.Actions[5]) + "\n";
            rooms.Append(line);
            allRooms.Append(line);
        }

        void CloseFloor()
        {
            if (floor == null) return;
            var f = floor;
            floor = null;
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;
            var inv = PlayerInventory.Local;
            var b = me.Motor.Bonuses;
            int orbitCount = 0;
            string axes = "";
            if (inv != null)
            {
                foreach (var _ in inv.Orbit.ActiveItems()) orbitCount++;
                for (int a = 0; a < OrbitInventory.Spokes; a++) axes += (a > 0 ? "/" : "") + inv.AxisPercent((OrbitAxis)a).ToString("0", Inv);
            }
            float time = Time.time - f.Start;
            string line = string.Join(",", runId, players, ascension, f.Floor, F0(time), F0(f.FightTime), f.Rooms, F1(f.FightTime > 0f ? f.Dealt / f.FightTime : 0f),
                F0(f.Taken), f.Hits, f.Downs, f.Revives, f.CoinsIn, f.CoinsOut, RunCurrency.Amount,
                f.Items[0], f.Items[1], f.Items[2], f.Items[3], orbitCount, Csv(FormName(me)), F0(me.Health.MaxHealth),
                b.PhysicalMultiplier.ToString("0.00", Inv), b.MagicMultiplier.ToString("0.00", Inv), F0(b.CritChancePercent),
                b.TotalCritMultiplier.ToString("0.00", Inv), F0(b.AttackSpeedPercent), F0(b.DamageReductionPercent),
                axes, Csv(SynergyText(inv)), F1(f.BossTime), F0(f.BossHp), F0(f.BossTaken), Csv(string.Join(" ", f.Got))) + "\n";
            floors.Append(line);
            allFloors.Append(line);
        }

        void LogEvent(string kind, string what, float value, PlayerNetwork me, string detail)
        {
            if (folder == null) return;
            events.Append(F1(Time.time - runStart)).Append(',')
                .Append(floor != null ? floor.Floor : (RunDirector.Instance != null ? RunDirector.Instance.Floor : 0)).Append(',')
                .Append(room != null ? room.Index : -1).Append(',')
                .Append(room != null ? room.Type : "").Append(',')
                .Append(kind).Append(',')
                .Append(Csv(what)).Append(',')
                .Append(value.ToString("0.#", Inv)).Append(',')
                .Append(me != null && me.Health != null ? F0(me.Health.Health) : "").Append(',')
                .Append(Csv(detail)).Append('\n');
        }

        void Flush()
        {
            if (folder != null)
            {
                Write(Path.Combine(folder, "events.csv"), events);
                Write(Path.Combine(folder, "rooms.csv"), rooms);
                Write(Path.Combine(folder, "floors.csv"), floors);
            }
            if (allRooms.Length > 0) { AppendRoot("all_rooms.csv", RoomHeader, allRooms.ToString()); allRooms.Clear(); }
            if (allFloors.Length > 0) { AppendRoot("all_floors.csv", FloorHeader, allFloors.ToString()); allFloors.Clear(); }
        }

        static void Write(string path, StringBuilder sb)
        {
            if (sb.Length == 0) return;
            try { File.AppendAllText(path, sb.ToString(), Encoding.UTF8); }
            catch (Exception e) { Debug.LogWarning($"[RUNLOG] 쓰기 실패 {path}: {e.Message}"); }
            sb.Clear();
        }

        void AppendRoot(string file, string header, string lines)
        {
            try
            {
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, file);
                if (!File.Exists(path)) File.WriteAllText(path, header + "\n", Encoding.UTF8);
                File.AppendAllText(path, lines, Encoding.UTF8);
            }
            catch (Exception e) { Debug.LogWarning($"[RUNLOG] 쓰기 실패 {file}: {e.Message}"); }
        }

        void Prune()
        {
            try
            {
                var dirs = Directory.GetDirectories(root);
                if (dirs.Length <= KeepRuns) return;
                Array.Sort(dirs, StringComparer.Ordinal); // 이름이 날짜_시각이라 이름순 = 오래된 순
                for (int i = 0; i < dirs.Length - KeepRuns; i++) Directory.Delete(dirs[i], true);
            }
            catch (Exception) { }
        }

        // ---- 이름 ----

        static string FormName(PlayerNetwork me) =>
            me != null && me.Form != null && me.Form.Current != null ? me.Form.Current.displayName : "?";

        /// <summary>켜진 시너지를 "이름단계" 꼴로 (예: "Sun3 Void2"). 없으면 빈칸.</summary>
        public static string SynergyText(PlayerInventory inv)
        {
            if (inv == null) return "";
            var sb = new StringBuilder();
            for (int s = 0; s < OrbitInventory.SynergyCount; s++)
            {
                int t = inv.SynergyTier(s);
                if (t < OrbitInventory.MinSynergyTier) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(OrbitInventory.SynergyOf(s).ToString()).Append(t);
            }
            return sb.ToString();
        }

        static string TreeSummary()
        {
            var data = MetaSave.Data;
            if (data == null || data.tree == null || data.tree.Count == 0) return "없음";
            int levels = 0;
            foreach (var t in data.tree) if (t != null) levels += t.level;
            return $"{data.tree.Count}칸 {levels}단계";
        }

        static string EnemyName(Enemy e)
        {
            string n = e.Config != null ? e.Config.name : e.name;
            return n.Replace("EnemyConfig_", "").Replace("(Clone)", "").Trim();
        }

        static string SourceName(GameObject source)
        {
            if (source == null) return "환경";
            var e = source.GetComponentInParent<Enemy>();
            if (e != null) return EnemyName(e);
            return source.name.Replace("(Clone)", "").Trim();
        }

        static string F0(float v) => v.ToString("0", Inv);
        static string F1(float v) => v.ToString("0.0", Inv);

        static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
