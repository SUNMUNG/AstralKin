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
    /// - 기록: 로그의 "[BAL]" 줄 + persistentDataPath의 balance_rooms.csv, balance_floors.csv (판마다 이어 쓴다).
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
            public int Floor;
            public string Type;
            public float EnterTime, FightStart = -1f, FightEnd = -1f;
            public int Enemies, Elites, Bosses;
            public float EnemyHp, Dealt, Taken, HpStart, MaxHp;
            public int Coins, Downs;
        }

        class FloorRec
        {
            public int Floor;
            public float Start, FightTime, Dealt, Taken;
            public int CoinsIn, CoinsOut, Downs, Rooms;
            public readonly int[] Items = new int[4];
            public float BossTime = -1f, BossHp;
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
        System.Func<PlayerHealth, float, float> inner;
        string dir;
        // 봇이 멈췄는지 보는 값 (가 본 방 수·포털·맵·깬 방 수가 40초 동안 그대로면 치트로 다음 방에 옮긴다)
        int progressKey = -1;
        float progressAt;
        int roomsCleared;
        int nudges;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] GradeShort = { "C", "R", "L", "M" };

        void Start()
        {
            dir = Application.persistentDataPath;
            runId = (int)(System.DateTime.Now.Ticks / 10000000 % 1000000);
            RunDirector.RunStarted += OnRunStarted;
            RunDirector.RunEnded += OnRunEnded;
            RunDirector.RunCleared += OnRunEnded;
            AstralKin.GameUI.ShopView.AutoBotOverride = Shop;
            RunBot_TEMP.UseAllSkills = true;
            Debug.Log($"[BAL] 기록기 켜짐. 저장 위치 {dir} (undying {Undying})");
        }

        void OnDestroy()
        {
            RunDirector.RunStarted -= OnRunStarted;
            RunDirector.RunEnded -= OnRunEnded;
            RunDirector.RunCleared -= OnRunEnded;
            AstralKin.GameUI.ShopView.AutoBotOverride = null;
            if (PlayerHealth.DamageTakenModifier == Modify) PlayerHealth.DamageTakenModifier = inner;
        }

        void OnRunStarted(RunDirector run)
        {
            runStart = Time.time;
            ended = false;
            totalDowns = 0;
            nudges = 0;
            roomsCleared = 0;
            progressKey = -1;
            floor = null;
            room = null;
            roomObj = null;
            lastHp.Clear();
            lastCoins = RunCurrency.Amount;
            Debug.Log($"[BAL] 판 시작: 승천 {run.Ascension}, 인원 {Room.PlayerCount}, 시작 재화 {RunCurrency.Amount}");
        }

        void OnRunEnded(RunDirector run)
        {
            if (ended) return;
            ended = true;
            // 싸우는 중에 판이 끝났다 (블랙홀 보스 처치, 모두 쓰러짐): 그 방도 남긴다
            var me = PlayerNetwork.LocalPlayer;
            if (room != null && room.FightStart >= 0f && room.FightEnd < 0f && me != null)
            {
                TrackEnemies();
                room.FightEnd = Time.time;
                LogRoom(room, me);
            }
            CloseRoom();
            CloseFloor();
            Debug.Log($"[BAL] 판 끝: {run.Floor}맵까지, 걸린 시간 {RunDirector.FormatTime(Time.time - runStart)}, 쓰러짐(가상) {totalDowns}, 남은 재화 {RunCurrency.Amount}, 봇 멈춤 치트 {nudges}번");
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

            if (floor == null || floor.Floor != run.Floor)
            {
                CloseRoom();
                CloseFloor();
                floor = new FloorRec { Floor = run.Floor, Start = Time.time };
            }

            var current = Room.Current;
            if (current != roomObj)
            {
                CloseRoom();
                roomObj = current;
                room = new RoomRec
                {
                    Floor = run.Floor,
                    Type = run.CurrentNode.HasValue ? run.CurrentNode.Value.ToString() : "?",
                    EnterTime = Time.time,
                    HpStart = me.Health.Health,
                    MaxHp = me.Health.MaxHealth
                };
            }

            TrackEnemies();
            TrackCoins();

            if (room != null && roomObj != null)
            {
                if (room.FightStart < 0f && roomObj.CurrentState == Room.State.Fighting) room.FightStart = Time.time;
                if (room.FightStart >= 0f && room.FightEnd < 0f && roomObj.CurrentState == Room.State.Cleared)
                {
                    room.FightEnd = Time.time;
                    roomsCleared++;
                    LogRoom(room, me);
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
            if (run.PortalOpen)
            {
                Debug.Log($"[BAL] 봇 멈춤 {nudges}번째 → 다음 맵으로 (치트)");
                run.CheatNextFloor();
                return;
            }
            foreach (var r in layout.Rooms)
            {
                if (run.IsVisited(r.Index) || r.Type == NodeType.Boss || r.Type == NodeType.Hidden) continue;
                Debug.Log($"[BAL] 봇 멈춤 {nudges}번째 → 안 가 본 {r.Type} 방으로 (치트)");
                run.CheatJump(r.Type);
                return;
            }
            Debug.Log($"[BAL] 봇 멈춤 {nudges}번째 → 보스 방으로 (치트)");
            run.CheatJump(NodeType.Boss);
        }

        // ---- 피해 ----

        void HookDamage()
        {
            if (PlayerHealth.DamageTakenModifier == Modify) return;
            inner = PlayerHealth.DamageTakenModifier;
            PlayerHealth.DamageTakenModifier = Modify;
        }

        float Modify(PlayerHealth hp, float dmg)
        {
            if (inner != null) dmg = inner(hp, dmg);
            if (hp != (PlayerNetwork.LocalPlayer != null ? PlayerNetwork.LocalPlayer.Health : null)) return dmg;
            if (room != null) room.Taken += dmg;
            if (floor != null) floor.Taken += dmg;
            if (Undying && dmg >= hp.Health) // 12/8 NK: 기본 방어막이 없어져서 체력만 본다 (#69)
            {
                if (room != null) room.Downs++;
                if (floor != null) floor.Downs++;
                totalDowns++;
                Debug.Log($"[BAL] 쓰러짐(가상) {totalDowns}번째: {floor?.Floor}맵 {room?.Type}, 맞은 피해 {dmg:0.#}");
                hp.Heal(hp.MaxHealth);
                return 0f;
            }
            return dmg;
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
                        else if (e.Config != null && e.Config.name.Contains("Elite")) room.Elites++;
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
                if (room != null) room.Coins += diff;
            }
            else floor.CoinsOut -= diff;
        }

        // ---- 기록 ----

        void LogRoom(RoomRec r, PlayerNetwork me)
        {
            float fight = r.FightEnd - r.FightStart;
            if (floor != null)
            {
                floor.FightTime += fight;
                floor.Rooms++;
                if (r.Bosses > 0) { floor.BossTime = fight; floor.BossHp = r.EnemyHp; }
            }
            string line = string.Format(Inv, "{0},{1},{2},{3},{4},{5},{6},{7:0},{8:0.0},{9:0},{10:0.0},{11:0},{12:0},{13:0},{14:0},{15},{16}",
                runId, Room.PlayerCount, r.Floor, r.Type, r.Enemies, r.Elites, r.Bosses, r.EnemyHp, fight, r.Dealt,
                fight > 0f ? r.Dealt / fight : 0f, r.Taken, r.HpStart, me.Health.Health, r.MaxHp, r.Downs, r.Coins);
            Append("balance_rooms.csv", "run,players,floor,type,enemies,elites,bosses,enemy_hp,fight_s,dealt,dps,taken,hp_start,hp_end,max_hp,downs,coins", line);
            Debug.Log($"[BAL] 방 {r.Floor}맵 {r.Type}: 적 {r.Enemies}(엘리트 {r.Elites}, 보스 {r.Bosses}) 체력합 {r.EnemyHp:0}, 싸움 {fight:0.0}초, " +
                      $"DPS {(fight > 0f ? r.Dealt / fight : 0f):0.0}, 받은 피해 {r.Taken:0} (체력 {r.HpStart:0}→{me.Health.Health:0}/{r.MaxHp:0}), 쓰러짐 {r.Downs}, 재화 +{r.Coins}");
        }

        void CloseRoom()
        {
            room = null;
            roomObj = null;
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
            string syn = "";
            if (inv != null)
                for (int s = 0; s < OrbitInventory.SynergyCount; s++)
                {
                    int t = inv.SynergyTier(s);
                    // ItemTag + int는 enum 덧셈이 되어 다른 이름(또는 "7")이 찍혔다: 이름을 먼저 글자로 바꾼다
                    if (t >= OrbitInventory.MinSynergyTier) syn += OrbitInventory.SynergyOf(s).ToString() + t + " ";
                }
            float time = Time.time - f.Start;
            string line = string.Format(Inv,
                "{0},{1},{2},{3:0},{4:0},{5:0.0},{6:0},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16:0},{17:0.00},{18:0.00},{19:0},{20:0.00},{21:0},{22:0},{23},{24},{25:0},{26:0}",
                runId, Room.PlayerCount, f.Floor, time, f.FightTime, f.FightTime > 0f ? f.Dealt / f.FightTime : 0f, f.Taken, f.Downs, f.CoinsIn, f.CoinsOut,
                f.Items[0], f.Items[1], f.Items[2], f.Items[3], orbitCount, form, me.Health.MaxHealth, b.PhysicalMultiplier, b.MagicMultiplier,
                b.CritChancePercent, b.TotalCritMultiplier, b.AttackSpeedPercent, b.DamageReductionPercent, axes, syn.Trim(), f.BossTime, f.BossHp);
            Append("balance_floors.csv",
                "run,players,floor,time_s,fight_s,avg_dps,taken,downs,coins_in,coins_out,items_c,items_r,items_l,items_m,orbit_items,form,max_hp,phys_mul,magic_mul,crit_pct,crit_mul,atkspd_pct,dmg_red_pct,axes,synergy,boss_s,boss_hp",
                line);
            Debug.Log($"[BAL] 맵 {f.Floor} 요약: {time:0}초(싸움 {f.FightTime:0}초), 평균 DPS {(f.FightTime > 0f ? f.Dealt / f.FightTime : 0f):0.0}, 받은 피해 {f.Taken:0}, 쓰러짐 {f.Downs}, " +
                      $"재화 +{f.CoinsIn}/-{f.CoinsOut}(남음 {RunCurrency.Amount}), 아이템 C{f.Items[0]} R{f.Items[1]} L{f.Items[2]} M{f.Items[3]}, 궤도 {orbitCount}칸, 형태 {form}, " +
                      $"최대 체력 {me.Health.MaxHealth:0}, 물공 x{b.PhysicalMultiplier:0.00}, 마공 x{b.MagicMultiplier:0.00}, 치명 {b.CritChancePercent:0}% x{b.TotalCritMultiplier:0.00}, " +
                      $"공속 +{b.AttackSpeedPercent:0}%, 방어 {b.DamageReductionPercent:0}%, 줄기 {axes}, 시너지 {syn}, 보스 {f.BossTime:0.0}초(체력 {f.BossHp:0}), 상점 [{string.Join("; ", f.Shop)}]");
        }

        void Append(string file, string header, string line)
        {
            try
            {
                string path = Path.Combine(dir, file);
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
                if (item == null || floor == null) return;
                if (item.kind == ItemKind.Passive) floor.Items[Mathf.Clamp((int)item.grade, 0, 3)]++;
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
                        if (!RunTest_TEMP.CanPlaceThroughGate_TEMP(inv.Orbit, item, ring, s)) continue; // 입구 칸 규칙(#86): 고리를 돌려 넣을 수 있는 칸
                        if (score > best) { best = score; bestRing = ring; bestSpoke = s; }
                        break;
                    }
                }
                if (bestSpoke < 0 && inv.Orbit.CanPlace(item, OrbitRing.Core, 0)) { inv.PlaceFromStash(i, OrbitRing.Core, 0); continue; }
                if (bestSpoke >= 0) RunTest_TEMP.PlaceThroughGate_TEMP(inv, i, bestRing, bestSpoke);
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
                    Debug.Log($"[BAL] 물약 사용: {it.displayName}");
                    return;
                }
            }
        }

        // ---- 상점: 남는 것 팔기 → 체력 낮으면 회복 → 넣을 칸이 있으면 비싼 것부터 사기 → 뽑기 한 번 ----

        bool Shop(ShopStation station, PlayerInventory inv)
        {
            var log = new List<string>();
            var me = PlayerNetwork.LocalPlayer;
            if (inv != null)
            {
                PlaceItems();
                for (int i = inv.Stash.Count - 1; i >= 0; i--)
                {
                    var it = inv.Stash[i];
                    if (it == null || it.kind != ItemKind.Passive) continue;
                    int price = station.SellPrice(it);
                    if (station.Sell(i)) log.Add($"팔기 {GradeShort[(int)it.grade]} +{price}");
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
                    if (station.Buy(best)) { log.Add($"사기 {GradeShort[(int)it.grade]} -{bestPrice}"); bought = true; PlaceItems(); }
                }
            }
            if (inv != null && FreeSlots(inv) > 0 && RunCurrency.Amount >= station.GachaCost)
            {
                int cost = station.GachaCost;
                var got = station.Gacha();
                if (got != null) { log.Add($"뽑기 -{cost} → {GradeShort[(int)got.grade]}"); PlaceItems(); }
            }
            string text = log.Count > 0 ? string.Join(", ", log) : "아무것도 안 함";
            floor?.Shop.Add(text);
            Debug.Log($"[BAL] 상점: {text} (남은 재화 {RunCurrency.Amount}, 빈 칸 {(inv != null ? FreeSlots(inv) : 0)})");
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
