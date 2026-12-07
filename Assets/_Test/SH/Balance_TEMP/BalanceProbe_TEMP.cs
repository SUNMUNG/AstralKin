using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AstralKin.Enemies;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 수치 밸런스 시험 기록기 (실행 인자 -shbalance, RunTest_TEMP 씬). 12/7 "수치 밸런스 한 바퀴 점검".
    /// 봇(RunBot_TEMP)이 한 판을 도는 동안 방마다 싸움 시간·준 피해·받은 피해·재화, 맵마다 아이템·형태·능력치를 남긴다.
    /// 기록 (persistentDataPath, 판마다 이어 쓴다. 열 이름이 바뀌면 옛 파일은 *_old_시각.csv로 옮기고 새로 쓴다):
    /// - balance_runs.csv: 판마다 한 줄 (설정·결과·맵 클리어 시각·마지막 능력치·어디서 쓰러졌는지)
    /// - balance_floors.csv: 맵마다 한 줄 / balance_rooms.csv: 싸움 방마다 한 줄 (쓰러진 방, 판이 끝난 블랙홀 보스 방도 남긴다)
    /// - balance_events.csv: 판 안의 사건 시간순 (방 들어감·싸움 시작/끝·맞음·쓰러짐·아이템·진화·상점·물약·봇 멈춤·맵 클리어)
    /// - balance_logs/run_판번호_세이브.txt: 그 판의 "[BAL]" 줄을 시각과 함께 따로 모은 글
    /// - 로그의 "[BAL]" 줄 (판 번호가 붙는다)
    /// "맞음"의 적 이름은 맞는 순간 가장 가까운 적이라 추정이다 (멀리서 쏜 탄은 틀릴 수 있다).
    /// - -shundying: 쓰러질 만큼 맞으면 쓰러지지 않고 "쓰러짐 횟수"만 세고 체력을 채운다 (끝까지 돌며 어디가 아픈지 보려고).
    /// - -shbalquit: 판이 끝나면 5초 뒤 게임을 끈다.
    /// 궤도 넣기와 상점은 사람처럼 단순한 규칙으로 대신한다: 같은 시너지끼리 한 줄기에, 남는 아이템은 팔고, 체력이 낮으면 회복을 산다.
    /// 출시 코드가 아니다. 밸런스를 다 맞추면 지운다.
    /// </summary>
    public class BalanceProbe_TEMP : MonoBehaviour
    {
        public static bool Undying;
        public static bool QuitOnEnd;

        class RoomRec
        {
            public int Floor, Index = -1;
            public string Type;
            public float EnterTime, FightStart = -1f, FightEnd = -1f;
            public int Enemies, Elites, Bosses;
            public float EnemyHp, Dealt, Taken, HpStart, MaxHp, MaxHit;
            public int Coins, Downs, Hits;
            public bool Logged;
            public readonly Dictionary<string, int> Kinds = new Dictionary<string, int>();
            public readonly Dictionary<string, float> TakenBy = new Dictionary<string, float>();
        }

        class FloorRec
        {
            public int Floor;
            public float Start, FightTime, Dealt, Taken, MaxHit;
            public int CoinsIn, CoinsOut, Downs, Rooms, Hits, Nudges;
            public readonly int[] Items = new int[4];
            public float BossTime = -1f, BossHp, ClearAt = -1f;
            public readonly List<string> Elites = new List<string>();
            public readonly List<string> Shop = new List<string>();
        }

        readonly Dictionary<Enemy, float> lastHp = new Dictionary<Enemy, float>();
        readonly List<Enemy> gone = new List<Enemy>();
        RoomRec room;
        Room roomObj;
        FloorRec floor;
        int lastCoins;
        float runStart = -1f;
        int runId;
        int totalDowns;
        bool ended;
        float nextOrbit;
        PlayerInventory hookedInventory;
        PlayerHealth hookedHealth;
        System.Func<PlayerHealth, float, float> inner;
        string dir;
        string runLogPath;
        string saveName = "";
        string argText = "";
        string lastForm;
        // 판 전체 값 (balance_runs.csv)
        int runCoinsIn, runCoinsOut, runItems, runHits, realDowns;
        float runTaken, runMaxHit;
        string deathAt = "";
        readonly List<string> floorClears = new List<string>();
        readonly Dictionary<string, float> runTakenBy = new Dictionary<string, float>();
        // 봇이 멈췄는지 보는 값 (가 본 방 수·포털·맵·깬 방 수가 40초 동안 그대로면 치트로 다음 방에 옮긴다)
        int progressKey = -1;
        float progressAt;
        int roomsCleared;
        int nudges;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] GradeShort = { "C", "R", "L", "M" };

        const string RoomsHeader = "run,players,floor,type,enemies,elites,bosses,enemy_hp,fight_s,dealt,dps,taken,hp_start,hp_end,max_hp,downs,coins,room_index,room_s,hits,max_hit,result,enemy_kinds,taken_by";
        const string FloorsHeader = "run,players,floor,time_s,fight_s,avg_dps,taken,downs,coins_in,coins_out,items_c,items_r,items_l,items_m,orbit_items,form,max_hp,phys_mul,magic_mul,crit_pct,crit_mul,atkspd_pct,dmg_red_pct,axes,synergy,boss_s,boss_hp,clear_at_s,rooms,hits,max_hit,nudges,elite_s,shop";
        const string RunsHeader = "run,started,save,undying,ascension,players,result,floor,time_s,rooms_cleared,downs_virtual,downs_real,nudges,coins_in,coins_out,coins_left,items,hits,taken,max_hit,form,max_hp,phys_mul,magic_mul,crit_pct,crit_mul,atkspd_pct,dmg_red_pct,synergy,floor_clears,death_at,taken_by_top,args";
        const string EventsHeader = "run,t,floor,room,event,detail,value,hp";

        void Start()
        {
            dir = Application.persistentDataPath;
            var args = System.Environment.GetCommandLineArgs();
            var sb = new StringBuilder();
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-savename" && i + 1 < args.Length) saveName = args[i + 1];
                if (a == "-logFile" && i + 1 < args.Length) { i++; continue; } // 경로는 빼고
                if (a.StartsWith("-screen")) { if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) i++; continue; }
                sb.Append(sb.Length > 0 ? " " : "").Append(a);
            }
            argText = sb.ToString();
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.RunEnded += OnRunEnded;
            RunDirector.RunCleared += OnRunCleared;
            RunDirector.FloorCleared += OnFloorCleared;
            AstralKin.GameUI.ShopView.AutoBotOverride = Shop;
            RunBot_TEMP.UseAllSkills = true;
            Debug.Log($"[BAL] 기록기 켜짐. 저장 위치 {dir} (undying {Undying}, 세이브 {saveName}, 인자 {argText})");
        }

        void OnDestroy()
        {
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.RunEnded -= OnRunEnded;
            RunDirector.RunCleared -= OnRunCleared;
            RunDirector.FloorCleared -= OnFloorCleared;
            AstralKin.GameUI.ShopView.AutoBotOverride = null;
            if (PlayerHealth.DamageTakenModifier == Modify) PlayerHealth.DamageTakenModifier = inner;
            if (hookedHealth != null) hookedHealth.Downed -= OnRealDown;
        }

        void OnRunStarted(RunDirector run)
        {
            // 판마다 새 번호 (한 창에서 판을 여러 번 돌아도 CSV에서 나뉘게)
            runId = (int)(System.DateTime.Now.Ticks / 10000000 % 1000000);
            runStart = Time.time;
            ended = false;
            totalDowns = 0;
            realDowns = 0;
            nudges = 0;
            roomsCleared = 0;
            progressKey = -1;
            floor = null;
            room = null;
            roomObj = null;
            lastForm = null;
            lastHp.Clear();
            runCoinsIn = runCoinsOut = runItems = runHits = 0;
            runTaken = runMaxHit = 0f;
            deathAt = "";
            floorClears.Clear();
            runTakenBy.Clear();
            lastCoins = RunCurrency.Amount;
            try
            {
                string logDir = Path.Combine(dir, "balance_logs");
                Directory.CreateDirectory(logDir);
                string safeSave = string.IsNullOrEmpty(saveName) ? "nosave" : saveName;
                foreach (char c in Path.GetInvalidFileNameChars()) safeSave = safeSave.Replace(c, '_');
                runLogPath = Path.Combine(logDir, $"run_{runId}_{safeSave}.txt");
            }
            catch (System.Exception e)
            {
                runLogPath = null;
                Debug.LogWarning("[BAL] 판 기록 파일을 못 만듦: " + e.Message);
            }
            Bal($"판 시작: 판 {runId}, 승천 {run.Ascension}, 인원 {Room.PlayerCount}, 시작 재화 {RunCurrency.Amount}, undying {Undying}, 세이브 {saveName}, 시각 {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}, 인자 {argText}");
            Event("run_start", $"asc {run.Ascension} players {Room.PlayerCount} undying {Undying} save {saveName}", RunCurrency.Amount);
        }

        void OnFloorCleared(RunDirector run)
        {
            if (runStart < 0f || ended) return;
            float t = Time.time - runStart;
            if (floor != null && floor.Floor == run.Floor) floor.ClearAt = t;
            floorClears.Add($"{run.Floor}:{t:0}");
            Bal($"맵 {run.Floor} 클리어 ({RunDirector.FormatTime(t)})");
            Event("floor_clear", run.Floor.ToString(Inv), t);
        }

        void OnRunCleared(RunDirector run) => Finish(run, "clear");
        void OnRunEnded(RunDirector run) => Finish(run, "ended");

        void Finish(RunDirector run, string result)
        {
            if (ended || runStart < 0f) return;
            var me = PlayerNetwork.LocalPlayer;
            // 판이 끝나도 시작된 싸움 방은 남긴다: 모두 쓰러진 방, 블랙홀처럼 보스를 깨는 순간 판이 끝나는 방
            if (room != null && !room.Logged && room.FightStart >= 0f && me != null)
            {
                room.FightEnd = Time.time;
                LogRoom(room, me, result == "clear" ? "run_clear" : "died");
            }
            if (result == "ended" && me != null && me.Health.IsDown) result = "dead";
            if (result == "clear" && run.IsBlackHole) result = "clear_blackhole";
            if (result == "dead" && string.IsNullOrEmpty(deathAt)) deathAt = $"{run.Floor}맵 {room?.Type ?? "?"}";
            ended = true;
            if (floor != null && floor.ClearAt < 0f && result.StartsWith("clear")) floor.ClearAt = Time.time - runStart;
            CloseRoom();
            CloseFloor();
            float time = Time.time - runStart;
            LogRun(run, result, time);
            Event("run_end", result, time);
            Bal($"판 끝: {run.Floor}맵까지, 결과 {result}, 걸린 시간 {RunDirector.FormatTime(time)}, 쓰러짐(가상) {totalDowns}, 실제 쓰러짐 {realDowns}, 남은 재화 {RunCurrency.Amount}, 봇 멈춤 치트 {nudges}번, 판 {runId}");
            if (QuitOnEnd) Invoke(nameof(Quit), 5f);
        }

        void Quit() => Application.Quit();

        void Update()
        {
            var run = RunDirector.Instance;
            if (run == null || runStart < 0f || ended || run.CurrentPhase == RunDirector.Phase.Idle) return;
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return;

            HookDamage();
            HookInventory();
            HookHealth(me);
            TrackForm(me);

            if (floor == null || floor.Floor != run.Floor)
            {
                CloseRoom();
                CloseFloor();
                floor = new FloorRec { Floor = run.Floor, Start = Time.time };
                Event("floor_start", run.Floor.ToString(Inv), RunCurrency.Amount);
            }

            var current = Room.Current;
            if (current != roomObj)
            {
                CloseRoom();
                roomObj = current;
                room = new RoomRec
                {
                    Floor = run.Floor,
                    Index = current != null ? current.FloorIndex : -1,
                    Type = run.CurrentNode.HasValue ? run.CurrentNode.Value.ToString() : "?",
                    EnterTime = Time.time,
                    HpStart = me.Health.Health,
                    MaxHp = me.Health.MaxHealth
                };
                Event("room_enter", room.Type, room.Index);
            }

            TrackEnemies();
            TrackCoins();

            if (room != null && roomObj != null)
            {
                if (room.FightStart < 0f && roomObj.CurrentState == Room.State.Fighting)
                {
                    room.FightStart = Time.time;
                    Event("fight_start", room.Type, room.Index);
                }
                if (room.FightStart >= 0f && room.FightEnd < 0f && roomObj.CurrentState == Room.State.Cleared)
                {
                    room.FightEnd = Time.time;
                    roomsCleared++;
                    LogRoom(room, me, "clear");
                }
            }

            Watchdog(run);

            if (Time.time >= nextOrbit)
            {
                nextOrbit = Time.time + 0.5f;
                PlaceItems();
                UsePotion(me);
            }
        }

        // ---- 봇 멈춤 감시 ----

        /// <summary>
        /// 봇(RunBot_TEMP)이 길을 못 찾고 멈추면 시험이 끝나지 않는다 (12/7: 두 번째 엘리트 방에서 돌아온 뒤 0번 방 문틀에서 멈춤).
        /// 40초 동안 진행이 없고 싸우는 중이 아니면 치트로 옮긴다: 포털이 열렸으면 다음 맵, 안 가 본 방이 있으면 그 종류의 방, 아니면 보스.
        /// 옮긴 횟수는 판 끝 줄에 남긴다 (방 이동 시간만 빠지고 싸움 기록은 그대로다).
        /// </summary>
        void Watchdog(RunDirector run)
        {
            var layout = run.Layout;
            if (layout == null) return;
            int visited = 0;
            foreach (var r in layout.Rooms) if (run.IsVisited(r.Index)) visited++;
            int key = run.Floor * 100000 + roomsCleared * 100 + visited * 2 + (run.PortalOpen ? 1 : 0);
            if (key != progressKey) { progressKey = key; progressAt = Time.time; return; }
            if (Time.time - progressAt < 40f) return;
            if (roomObj != null && roomObj.CurrentState == Room.State.Fighting) { progressAt = Time.time - 20f; return; }
            progressAt = Time.time;
            nudges++;
            if (floor != null) floor.Nudges++;
            string where = roomObj != null ? $"{room?.Type}({roomObj.FloorIndex}) 위치 {(Vector2)PlayerNetwork.LocalPlayer.transform.position}" : "방 없음";
            if (run.PortalOpen)
            {
                Bal($"봇 멈춤 {nudges}번째 → 다음 맵으로 (치트), 멈춘 곳 {where}");
                Event("nudge", "next_floor", nudges);
                run.CheatNextFloor();
                return;
            }
            foreach (var r in layout.Rooms)
            {
                if (run.IsVisited(r.Index) || r.Type == NodeType.Boss || r.Type == NodeType.Hidden) continue;
                Bal($"봇 멈춤 {nudges}번째 → 안 가 본 {r.Type} 방으로 (치트), 멈춘 곳 {where}");
                Event("nudge", r.Type.ToString(), nudges);
                run.CheatJump(r.Type);
                return;
            }
            Bal($"봇 멈춤 {nudges}번째 → 보스 방으로 (치트), 멈춘 곳 {where}");
            Event("nudge", "Boss", nudges);
            run.CheatJump(NodeType.Boss);
        }

        // ---- 피해 ----

        void HookDamage()
        {
            if (PlayerHealth.DamageTakenModifier == Modify) return;
            inner = PlayerHealth.DamageTakenModifier;
            PlayerHealth.DamageTakenModifier = Modify;
        }

        void HookHealth(PlayerNetwork me)
        {
            if (me.Health == hookedHealth) return;
            if (hookedHealth != null) hookedHealth.Downed -= OnRealDown;
            hookedHealth = me.Health;
            hookedHealth.Downed += OnRealDown;
        }

        /// <summary>실제로 쓰러졌을 때 (undying가 아닌 판). 마지막으로 맞은 적(추정)을 남긴다.</summary>
        void OnRealDown()
        {
            if (ended || runStart < 0f) return;
            realDowns++;
            string by = NearestEnemyName();
            deathAt = $"{floor?.Floor}맵 {room?.Type} ({by})";
            Bal($"실제 쓰러짐 {realDowns}번째: {floor?.Floor}맵 {room?.Type}, 가까운 적 {by}");
            Event("down_real", by, realDowns);
        }

        float Modify(PlayerHealth hp, float dmg)
        {
            if (inner != null) dmg = inner(hp, dmg);
            if (hp != (PlayerNetwork.LocalPlayer != null ? PlayerNetwork.LocalPlayer.Health : null)) return dmg;
            if (dmg <= 0f) return dmg;
            string by = NearestEnemyName();
            runHits++;
            runTaken += dmg;
            runMaxHit = Mathf.Max(runMaxHit, dmg);
            Add(runTakenBy, by, dmg);
            if (room != null)
            {
                room.Taken += dmg;
                room.Hits++;
                room.MaxHit = Mathf.Max(room.MaxHit, dmg);
                Add(room.TakenBy, by, dmg);
            }
            if (floor != null)
            {
                floor.Taken += dmg;
                floor.Hits++;
                floor.MaxHit = Mathf.Max(floor.MaxHit, dmg);
            }
            Event("hit", by, dmg, hp.Health + hp.Shield);
            if (Undying && dmg >= hp.Health + hp.Shield)
            {
                if (room != null) room.Downs++;
                if (floor != null) floor.Downs++;
                totalDowns++;
                Bal($"쓰러짐(가상) {totalDowns}번째: {floor?.Floor}맵 {room?.Type}, 맞은 피해 {dmg:0.#}, 가까운 적 {by}");
                Event("down_virtual", by, dmg, hp.Health + hp.Shield);
                hp.Heal(hp.MaxHealth);
                return 0f;
            }
            return dmg;
        }

        static void Add(Dictionary<string, float> d, string k, float v) => d[k] = (d.TryGetValue(k, out float o) ? o : 0f) + v;

        static string EnemyName(Enemy e)
        {
            if (e == null) return "?";
            if (!string.IsNullOrEmpty(e.DisplayName)) return e.DisplayName;
            return e.Config != null ? e.Config.name : e.name;
        }

        /// <summary>내 캐릭터에서 가장 가까운 살아 있는 적 (맞은 적 추정).</summary>
        string NearestEnemyName()
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null) return "?";
            Vector2 p = me.transform.position;
            Enemy best = null;
            float bd = float.MaxValue;
            foreach (var e in Enemy.Alive)
            {
                if (e == null || e.IsDead) continue;
                float d = (e.HitPoint - p).sqrMagnitude;
                if (d < bd) { bd = d; best = e; }
            }
            return best != null ? EnemyName(best) : "없음";
        }

        void TrackEnemies()
        {
            foreach (var e in Enemy.Alive)
            {
                if (e == null) continue;
                if (!lastHp.TryGetValue(e, out float before))
                {
                    lastHp[e] = e.Health;
                    if (room != null)
                    {
                        room.Enemies++;
                        room.EnemyHp += e.MaxHealth;
                        if (e.IsBoss) room.Bosses++;
                        else if (e.IsElite || (e.Config != null && e.Config.name.Contains("Elite"))) room.Elites++;
                        string n = EnemyName(e);
                        room.Kinds[n] = (room.Kinds.TryGetValue(n, out int c) ? c : 0) + 1;
                    }
                    continue;
                }
                if (e.Health < before) AddDealt(before - e.Health);
                lastHp[e] = e.Health;
            }
            gone.Clear();
            foreach (var kv in lastHp)
                if (kv.Key == null || !Enemy.Alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var e in gone)
            {
                // 목록에서 빠진 적은 남은 체력을 마지막 타격으로 본다 (죽는 프레임을 놓쳐도 합이 맞게)
                AddDealt(Mathf.Max(0f, lastHp[e]));
                lastHp.Remove(e);
            }
        }

        void AddDealt(float amount)
        {
            if (room != null) room.Dealt += amount;
            if (floor != null) floor.Dealt += amount;
        }

        void TrackCoins()
        {
            int now = RunCurrency.Amount;
            int diff = now - lastCoins;
            lastCoins = now;
            if (diff == 0 || floor == null) return;
            if (diff > 0)
            {
                floor.CoinsIn += diff;
                runCoinsIn += diff;
                if (room != null) room.Coins += diff;
            }
            else
            {
                floor.CoinsOut -= diff;
                runCoinsOut -= diff;
            }
        }

        void TrackForm(PlayerNetwork me)
        {
            string form = me.Form != null && me.Form.Current != null ? me.Form.Current.displayName : "?";
            if (form == lastForm) return;
            if (lastForm != null)
            {
                Bal($"진화: {lastForm} → {form} ({floor?.Floor}맵)");
                Event("evolve", $"{lastForm}>{form}", floor != null ? floor.Floor : 0);
            }
            lastForm = form;
        }

        // ---- 기록 ----

        void LogRoom(RoomRec r, PlayerNetwork me, string result)
        {
            r.Logged = true;
            float fight = r.FightEnd - r.FightStart;
            float roomTime = r.FightEnd - r.EnterTime;
            if (floor != null)
            {
                floor.FightTime += fight;
                floor.Rooms++;
                if (r.Bosses > 0) { floor.BossTime = fight; floor.BossHp = r.EnemyHp; }
                else if (r.Elites > 0 && r.Type == NodeType.Elite.ToString()) floor.Elites.Add(string.Format(Inv, "{0:0.0}/{1:0}", fight, r.EnemyHp));
            }
            string kinds = Join(r.Kinds);
            string takenBy = JoinTop(r.TakenBy, 5);
            string line = string.Format(Inv, "{0},{1},{2},{3},{4},{5},{6},{7:0},{8:0.0},{9:0},{10:0.0},{11:0},{12:0},{13:0},{14:0},{15},{16},{17},{18:0.0},{19},{20:0.0},{21},{22},{23}",
                runId, Room.PlayerCount, r.Floor, r.Type, r.Enemies, r.Elites, r.Bosses, r.EnemyHp, fight, r.Dealt,
                fight > 0f ? r.Dealt / fight : 0f, r.Taken, r.HpStart, me.Health.Health, r.MaxHp, r.Downs, r.Coins,
                r.Index, roomTime, r.Hits, r.MaxHit, result, Csv(kinds), Csv(takenBy));
            Append("balance_rooms.csv", RoomsHeader, line);
            Event("fight_end", $"{r.Type} {result}", fight, me.Health.Health);
            Bal($"방 {r.Floor}맵 {r.Type}({r.Index}): 적 {r.Enemies}(엘리트 {r.Elites}, 보스 {r.Bosses}) 체력합 {r.EnemyHp:0}, 싸움 {fight:0.0}초(방 {roomTime:0.0}초), " +
                $"DPS {(fight > 0f ? r.Dealt / fight : 0f):0.0}, 받은 피해 {r.Taken:0}({r.Hits}번, 최대 {r.MaxHit:0.#}) (체력 {r.HpStart:0}→{me.Health.Health:0}/{r.MaxHp:0}), 쓰러짐 {r.Downs}, 재화 +{r.Coins}, " +
                $"결과 {result}, 적 [{kinds}], 피해 준 적(추정) [{takenBy}]");
        }

        void CloseRoom()
        {
            room = null;
            roomObj = null;
        }

        string SynergyText(PlayerInventory inv)
        {
            string syn = "";
            if (inv == null) return syn;
            for (int s = 0; s < OrbitInventory.SynergyCount; s++)
            {
                int t = inv.SynergyTier(s);
                // 주의: 예전에는 OrbitInventory.SynergyOf(s) + t 로 써서 enum에 숫자가 더해져 이름이 틀렸다 ("7" 등). 이름과 단계를 따로 쓴다.
                if (t >= OrbitInventory.MinSynergyTier) syn += OrbitInventory.SynergyOf(s).ToString() + t.ToString(Inv) + " ";
            }
            return syn.Trim();
        }

        void CloseFloor()
        {
            if (floor == null) return;
            var f = floor;
            floor = null;
            var me = PlayerNetwork.LocalPlayer;
            var inv = PlayerInventory.Local;
            if (me == null) return;
            var b = me.Motor.Bonuses;
            string form = me.Form != null && me.Form.Current != null ? me.Form.Current.displayName : "?";
            int orbitCount = 0;
            if (inv != null) foreach (var _ in inv.Orbit.ActiveItems()) orbitCount++;
            string axes = "";
            if (inv != null)
                for (int a = 0; a < OrbitInventory.Spokes; a++) axes += (a > 0 ? "/" : "") + inv.AxisPercent((OrbitAxis)a).ToString("0", Inv);
            string syn = SynergyText(inv);
            float time = Time.time - f.Start;
            string elites = string.Join(" ", f.Elites);
            string shop = string.Join(" | ", f.Shop);
            string line = string.Format(Inv,
                "{0},{1},{2},{3:0},{4:0},{5:0.0},{6:0},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16:0},{17:0.00},{18:0.00},{19:0},{20:0.00},{21:0},{22:0},{23},{24},{25:0.0},{26:0},{27:0},{28},{29},{30:0.0},{31},{32},{33}",
                runId, Room.PlayerCount, f.Floor, time, f.FightTime, f.FightTime > 0f ? f.Dealt / f.FightTime : 0f, f.Taken, f.Downs, f.CoinsIn, f.CoinsOut,
                f.Items[0], f.Items[1], f.Items[2], f.Items[3], orbitCount, Csv(form), me.Health.MaxHealth, b.PhysicalMultiplier, b.MagicMultiplier,
                b.CritChancePercent, b.TotalCritMultiplier, b.AttackSpeedPercent, b.DamageReductionPercent, axes, Csv(syn), f.BossTime, f.BossHp,
                f.ClearAt, f.Rooms, f.Hits, f.MaxHit, f.Nudges, Csv(elites), Csv(shop));
            Append("balance_floors.csv", FloorsHeader, line);
            Bal($"맵 {f.Floor} 요약: {time:0}초(싸움 {f.FightTime:0}초), 클리어 {(f.ClearAt >= 0f ? RunDirector.FormatTime(f.ClearAt) : "-")}, 평균 DPS {(f.FightTime > 0f ? f.Dealt / f.FightTime : 0f):0.0}, " +
                $"받은 피해 {f.Taken:0}({f.Hits}번, 최대 {f.MaxHit:0.#}), 쓰러짐 {f.Downs}, " +
                $"재화 +{f.CoinsIn}/-{f.CoinsOut}(남음 {RunCurrency.Amount}), 아이템 C{f.Items[0]} R{f.Items[1]} L{f.Items[2]} M{f.Items[3]}, 궤도 {orbitCount}칸, 형태 {form}, " +
                $"최대 체력 {me.Health.MaxHealth:0}, 물공 x{b.PhysicalMultiplier:0.00}, 마공 x{b.MagicMultiplier:0.00}, 치명 {b.CritChancePercent:0}% x{b.TotalCritMultiplier:0.00}, " +
                $"공속 +{b.AttackSpeedPercent:0}%, 방어 {b.DamageReductionPercent:0}%, 줄기 {axes}, 시너지 {syn}, 보스 {f.BossTime:0.0}초(체력 {f.BossHp:0}), 엘리트 [{elites}], " +
                $"방 {f.Rooms}개, 봇 멈춤 {f.Nudges}, 상점 [{shop}]");
        }

        void LogRun(RunDirector run, string result, float time)
        {
            var me = PlayerNetwork.LocalPlayer;
            var inv = PlayerInventory.Local;
            string form = "?", syn = "";
            float maxHp = 0f;
            PlayerBonuses b = null;
            if (me != null)
            {
                form = me.Form != null && me.Form.Current != null ? me.Form.Current.displayName : "?";
                maxHp = me.Health.MaxHealth;
                b = me.Motor.Bonuses;
            }
            syn = SynergyText(inv);
            string line = string.Format(Inv,
                "{0},{1},{2},{3},{4},{5},{6},{7},{8:0},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18:0},{19:0.0},{20},{21:0},{22:0.00},{23:0.00},{24:0},{25:0.00},{26:0},{27:0},{28},{29},{30},{31},{32}",
                runId, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv), Csv(saveName), Undying ? 1 : 0, run.Ascension, Room.PlayerCount, result, run.Floor, time,
                roomsCleared, totalDowns, realDowns, nudges, runCoinsIn, runCoinsOut, RunCurrency.Amount, runItems, runHits, runTaken, runMaxHit, Csv(form), maxHp,
                b != null ? b.PhysicalMultiplier : 0f, b != null ? b.MagicMultiplier : 0f, b != null ? b.CritChancePercent : 0f, b != null ? b.TotalCritMultiplier : 0f,
                b != null ? b.AttackSpeedPercent : 0f, b != null ? b.DamageReductionPercent : 0f, Csv(syn), Csv(string.Join(" ", floorClears)), Csv(deathAt),
                Csv(JoinTop(runTakenBy, 5)), Csv(argText));
            Append("balance_runs.csv", RunsHeader, line);
            Bal($"판 요약: 결과 {result}, 깬 방 {roomsCleared}, 받은 피해 {runTaken:0}({runHits}번, 최대 {runMaxHit:0.#}), 재화 +{runCoinsIn}/-{runCoinsOut}, 아이템 {runItems}개, " +
                $"맵 클리어 [{string.Join(" ", floorClears)}], 쓰러진 곳 [{deathAt}], 피해 준 적(추정) [{JoinTop(runTakenBy, 5)}]");
        }

        static string Join(Dictionary<string, int> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) sb.Append(sb.Length > 0 ? " " : "").Append(kv.Key).Append('x').Append(kv.Value.ToString(Inv));
            return sb.ToString();
        }

        static string JoinTop(Dictionary<string, float> d, int n)
        {
            var list = new List<KeyValuePair<string, float>>(d);
            list.Sort((a, c) => c.Value.CompareTo(a.Value));
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count && i < n; i++)
                sb.Append(i > 0 ? " " : "").Append(list[i].Key).Append(':').Append(list[i].Value.ToString("0", Inv));
            return sb.ToString();
        }

        /// <summary>CSV 칸 하나: 쉼표·따옴표가 있으면 따옴표로 감싼다.</summary>
        static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOf(',') < 0 && s.IndexOf('"') < 0 && s.IndexOf('\n') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>"[BAL]" 로그 + 판별 글 파일에 시각과 함께 남긴다.</summary>
        void Bal(string msg)
        {
            Debug.Log("[BAL] " + msg);
            if (string.IsNullOrEmpty(runLogPath)) return;
            try
            {
                float t = runStart >= 0f ? Time.time - runStart : 0f;
                File.AppendAllText(runLogPath, $"[{RunDirector.FormatTime(t)}] {msg}\n", new UTF8Encoding(false));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[BAL] 판 기록 실패: " + e.Message);
                runLogPath = null;
            }
        }

        void Event(string kind, string detail, float value, float hp = -1f)
        {
            if (runStart < 0f) return;
            if (hp < 0f && PlayerNetwork.LocalPlayer != null) hp = PlayerNetwork.LocalPlayer.Health.Health;
            string line = string.Format(Inv, "{0},{1:0.0},{2},{3},{4},{5},{6:0.#},{7:0}",
                runId, Time.time - runStart, floor != null ? floor.Floor : 0, Csv(room != null ? $"{room.Type}({room.Index})" : ""), kind, Csv(detail), value, hp);
            Append("balance_events.csv", EventsHeader, line);
        }

        readonly HashSet<string> checkedHeaders = new HashSet<string>();

        void Append(string file, string header, string line)
        {
            try
            {
                string path = Path.Combine(dir, file);
                if (!checkedHeaders.Contains(file))
                {
                    checkedHeaders.Add(file);
                    // 열이 바뀐 옛 파일은 옆으로 옮긴다 (한 파일에 열이 다른 줄이 섞이지 않게)
                    if (File.Exists(path))
                    {
                        string first;
                        using (var r = new StreamReader(path)) first = r.ReadLine();
                        if (first != header)
                        {
                            string old = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + "_old_" + System.DateTime.Now.ToString("MMdd_HHmmss", Inv) + ".csv");
                            File.Move(path, old);
                            Debug.Log($"[BAL] 열이 바뀌어서 옛 {file}을(를) {Path.GetFileName(old)}(으)로 옮김");
                        }
                    }
                }
                bool fresh = !File.Exists(path);
                using var w = new StreamWriter(path, true, new UTF8Encoding(false));
                if (fresh) w.WriteLine(header);
                w.WriteLine(line);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[BAL] 기록 실패: " + e.Message);
            }
        }

        // ---- 아이템: 사람처럼 넣기 ----

        void HookInventory()
        {
            var inv = PlayerInventory.Local;
            if (inv == null || inv == hookedInventory) return;
            hookedInventory = inv;
            inv.Acquired += item =>
            {
                if (item == null || floor == null || ended) return;
                if (item.kind == ItemKind.Passive)
                {
                    floor.Items[Mathf.Clamp((int)item.grade, 0, 3)]++;
                    runItems++;
                }
                Event("item", $"{item.displayName} {item.kind} {GradeShort[Mathf.Clamp((int)item.grade, 0, 3)]} {item.tag}", (int)item.grade);
            };
        }

        // 줄기(축) 선호: 물공 > 치명 > 공속 > 방어 > 마공 > 행운
        static readonly float[] AxisPref = { 0.8f, 1f, 0.5f, 0.6f, 0.9f, 0.3f };

        void PlaceItems()
        {
            var inv = PlayerInventory.Local;
            if (inv == null) return;
            for (int i = inv.Stash.Count - 1; i >= 0; i--)
            {
                var item = inv.Stash[i];
                if (item == null || !item.IsOrbitItem) continue;
                if (item.CanAwaken && inv.Orbit.CanPlace(item, OrbitRing.Core, 0) && inv.PlaceFromStash(i, OrbitRing.Core, 0)) continue;
                float best = float.MinValue;
                OrbitRing bestRing = OrbitRing.Outer;
                int bestSpoke = -1;
                for (int s = 0; s < OrbitInventory.Spokes; s++)
                {
                    float score = AxisPref[s] + (item.tag != ItemTag.None ? 3f * inv.Orbit.SynergyCountInSpoke(s, item.tag) : 0f);
                    for (int r = 0; r < OrbitInventory.Rings; r++)
                    {
                        var ring = (OrbitRing)r;
                        if (!inv.Orbit.CanPlace(item, ring, s)) continue;
                        if (score > best) { best = score; bestRing = ring; bestSpoke = s; }
                        break;
                    }
                }
                if (bestSpoke < 0 && inv.Orbit.CanPlace(item, OrbitRing.Core, 0)) { inv.PlaceFromStash(i, OrbitRing.Core, 0); continue; }
                if (bestSpoke >= 0) inv.PlaceFromStash(i, bestRing, bestSpoke);
            }
        }

        void UsePotion(PlayerNetwork me)
        {
            var inv = PlayerInventory.Local;
            if (inv == null || me.Health.IsDown || me.Health.Health > me.Health.MaxHealth * 0.35f) return;
            for (int s = 0; s < PlayerInventory.ConsumableSlots; s++)
            {
                var it = inv.ConsumableAt(s);
                if (it != null && it.consumableEffect == ConsumableEffect.HealPercent && inv.UseConsumable(s))
                {
                    Bal($"물약 사용: {it.displayName} ({floor?.Floor}맵 {room?.Type})");
                    Event("potion", it.displayName, me.Health.Health);
                    return;
                }
            }
        }

        // ---- 상점: 남는 것 팔기 → 체력 낮으면 회복 → 넣을 칸이 있으면 비싼 것부터 사기 → 뽑기 한 번 ----

        bool Shop(ShopStation station, PlayerInventory inv)
        {
            var log = new List<string>();
            var me = PlayerNetwork.LocalPlayer;
            int coinsBefore = RunCurrency.Amount;
            if (inv != null)
            {
                PlaceItems();
                for (int i = inv.Stash.Count - 1; i >= 0; i--)
                {
                    var it = inv.Stash[i];
                    if (it == null || it.kind != ItemKind.Passive) continue;
                    int price = station.SellPrice(it);
                    if (station.Sell(i)) log.Add($"팔기 {GradeShort[(int)it.grade]} {it.displayName} +{price}");
                }
            }
            if (me != null)
                while (station.CanHeal && me.Health.Health < me.Health.MaxHealth * 0.7f && RunCurrency.Amount >= station.Config.healPrice && station.Heal())
                    log.Add($"회복 -{station.Config.healPrice}");
            bool bought = true;
            while (bought && inv != null && FreeSlots(inv) > 0)
            {
                bought = false;
                int best = -1, bestPrice = -1;
                for (int i = 0; i < station.Stock.Count; i++)
                {
                    var it = station.Stock[i];
                    if (it == null || it.kind == ItemKind.EvolutionStone) continue;
                    int p = station.Config.PriceOf(it);
                    if (p <= RunCurrency.Amount && p > bestPrice) { best = i; bestPrice = p; }
                }
                if (best >= 0)
                {
                    var it = station.Stock[best];
                    if (station.Buy(best)) { log.Add($"사기 {GradeShort[(int)it.grade]} {it.displayName} -{bestPrice}"); bought = true; PlaceItems(); }
                }
            }
            if (inv != null && FreeSlots(inv) > 0 && RunCurrency.Amount >= station.GachaCost)
            {
                int cost = station.GachaCost;
                var got = station.Gacha();
                if (got != null) { log.Add($"뽑기 -{cost} → {GradeShort[(int)got.grade]} {got.displayName}"); PlaceItems(); }
            }
            // 사지 못한 물건도 남긴다 (재화가 남는 까닭을 보려고)
            var stock = new List<string>();
            for (int i = 0; i < station.Stock.Count; i++)
            {
                var it = station.Stock[i];
                if (it == null) continue;
                stock.Add($"{GradeShort[Mathf.Clamp((int)it.grade, 0, 3)]} {it.displayName} {station.Config.PriceOf(it)}");
            }
            string text = log.Count > 0 ? string.Join(", ", log) : "아무것도 안 함";
            floor?.Shop.Add(text);
            Bal($"상점: {text} (재화 {coinsBefore}→{RunCurrency.Amount}, 빈 칸 {(inv != null ? FreeSlots(inv) : 0)}, 남은 진열 [{string.Join("; ", stock)}])");
            Event("shop", text, RunCurrency.Amount - coinsBefore);
            return true;
        }

        static int FreeSlots(PlayerInventory inv)
        {
            int free = 0;
            for (int r = 0; r <= OrbitInventory.Rings; r++)
            {
                var ring = (OrbitRing)r;
                for (int s = 0; s < OrbitInventory.SlotCount(ring); s++)
                    if (inv.Orbit.Get(ring, s) == null) free++;
            }
            return free;
        }
    }
}
