using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AstralKin.Combat;
using AstralKin.Enemies;
using AstralKin.Inventory;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Shared;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AstralKin.TestTools
{
    /// <summary>
    /// TEMP 시험 도구 (12/9 NK "특수 시너지 없는 일반 아이템 30종, 효과가 적용되는지 확인"):
    /// 일반 아이템 C34~C63이 데이터대로 들어 있고, 궤도에 넣으면 능력치·특수 효과가 실제로 바뀌는지 확인한다.
    /// - 정식 흐름으로 들어간다: 타이틀에서 방 열기(SessionLaunch.RequestHost) → 마을(Hub)에서 내 플레이어가 생기면 시작.
    /// - 아이템마다: 빈 궤도에서 대조 → 보관함에 얻고(Acquire) 입구 칸에 넣기(PlaceFromStash) → 바뀐 값 확인 → 빼기(TryRemoveToStash) → 원래대로 돌아왔는지.
    /// - 사건으로 터지는 효과(방 클리어 회복, 처치 별가루, 치명타 이속, 싸움 시작 공속, 대시 강화, 맞힌 적 느리게)는
    ///   그 사건을 실제 코드 경로로 일으킨다. 적은 진짜 적 프리팹(Enemy_Melee)을 네트워크로 소환해 때리고 쓰러뜨린다.
    /// - 세이브(testplan_save.json)는 시작 전에 복사해 두고 끝나면 되돌린다.
    /// 쓰는 법: 메뉴 AstralKin > 시험 > 일반 아이템 30종 효과 확인 (TEMP). 결과는 콘솔과 Logs/GeneralItemsCheck.txt.
    /// 배치 모드: Unity.exe -batchmode -projectPath ... -executeMethod AstralKin.TestTools.GeneralItemsCheck_TEMP.RunBatch (-quit 없이)
    /// </summary>
    [InitializeOnLoad]
    public static class GeneralItemsCheck_TEMP
    {
        const string MenuPath = "AstralKin/시험/일반 아이템 30종 효과 확인 (TEMP)";
        const string DatabasePath = "Assets/Data/Items/ItemDatabase.asset";
        const string TitleScenePath = "Assets/Scenes/Title.unity";
        const string EnemyPrefabPath = "Assets/Prefabs/Enemies/Enemy_Melee.prefab";
        const float Tol = 0.01f;

        /// <summary>이번에 더한 아이템 id (에셋 파일 이름).</summary>
        static readonly string[] Ids =
        {
            "Item_C34_MeteorChip", "Item_C35_SpaceInkPot", "Item_C36_SpacesuitPatch", "Item_C37_CometIce", "Item_C38_AsteroidShell",
            "Item_C39_PlanetRing", "Item_C40_SharpMeteorite", "Item_C41_LuckyCoin", "Item_C42_OrbitSpring", "Item_C43_SpaceDew",
            "Item_C44_GlitterCup", "Item_C45_TinyTelescope", "Item_C46_OrbitGlove", "Item_C47_SilverQuill", "Item_C48_SatelliteShard",
            "Item_C49_RocketBoots", "Item_C50_RedNeedle", "Item_C51_CrimsonCup", "Item_C52_SpaceHandWarmer", "Item_C53_DustSpoon",
            "Item_C54_SparkleGlasses", "Item_C55_StartFlare", "Item_C56_CloudFeather", "Item_C57_SoftCushion", "Item_C58_PlanetCog",
            "Item_C59_MeteorMallet", "Item_C60_LightWristband", "Item_C61_WideFan", "Item_C62_StickyHoneyDrop", "Item_C63_CloverCharm",
        };

        static IEnumerator routine;
        static object waiting;
        static float waitUntil;
        static bool batch;
        static readonly StringBuilder report = new StringBuilder();
        static int passes, fails;
        static string savePath;
        static byte[] saveBackup;
        static readonly List<GameObject> spawned = new List<GameObject>();

        // 배치 모드로 켜면 처음에 스크립트 재로드가 한 번 더 일어날 수 있다. 그러면 static 값이 지워지므로
        // '해야 함' 표시를 SessionState에 두고, 재로드 뒤 에디터가 조용해지면 처음부터 다시 시작한다.
        const string PendingKey = "AstralKin.GeneralItemsCheck.Pending";
        const string BatchKey = "AstralKin.GeneralItemsCheck.Batch";
        static double quietSince;

        static GeneralItemsCheck_TEMP()
        {
            if (SessionState.GetBool(PendingKey, false)) Arm();
        }

        static void Arm()
        {
            quietSince = 0;
            EditorApplication.update -= WaitThenBegin;
            EditorApplication.update += WaitThenBegin;
        }

        static void WaitThenBegin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // 플레이 도중 재로드로 끊겼으면 멈추고 다시 시작한다
                if (EditorApplication.isPlaying && routine == null) EditorApplication.ExitPlaymode();
                quietSince = 0;
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { quietSince = 0; return; }
            if (quietSince == 0) { quietSince = EditorApplication.timeSinceStartup; return; }
            if (EditorApplication.timeSinceStartup - quietSince < 5.0) return;
            EditorApplication.update -= WaitThenBegin;
            Begin(SessionState.GetBool(BatchKey, false));
        }

        [MenuItem(MenuPath)]
        static void FromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GeneralItemsCheck] 플레이를 멈춘 뒤 다시 눌러 주세요.");
                return;
            }
            Begin(false);
        }

        /// <summary>배치 모드 입구 (-executeMethod). 끝나면 실패 수에 따라 0/1로 에디터를 닫는다.</summary>
        public static void RunBatch()
        {
            SessionState.SetBool(PendingKey, true);
            SessionState.SetBool(BatchKey, true);
            Arm();
        }

        static void Begin(bool isBatch)
        {
            batch = isBatch;
            report.Clear();
            passes = fails = 0;
            Line($"일반 아이템 30종 확인 시작 ({DateTime.Now:yyyy-MM-dd HH:mm:ss})");

            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
            CheckData(db);

            savePath = Path.Combine(Application.persistentDataPath, "testplan_save.json");
            saveBackup = File.Exists(savePath) ? File.ReadAllBytes(savePath) : null;
            // 끊겨도 되돌릴 수 있게 디스크에도 복사해 둔다 (Logs/는 git에 안 올라간다)
            if (saveBackup != null)
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllBytes(Path.Combine("Logs", "GeneralItemsCheck_save_backup.json"), saveBackup);
            }

            routine = PlayRoutine(db);
            waiting = null;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath);
            EditorApplication.EnterPlaymode();
        }

        // ---- 기록 ----

        static void Line(string text)
        {
            report.AppendLine(text);
            Debug.Log("[GeneralItemsCheck] " + text);
        }

        static void Check(bool ok, string what)
        {
            if (ok) passes++; else fails++;
            Line((ok ? "  OK   " : "  FAIL ") + what);
        }

        static bool Near(float a, float b, float tol = Tol) => Mathf.Abs(a - b) <= tol;

        // ---- 1) 데이터 (에디트 모드) ----

        static void CheckData(ItemDatabase db)
        {
            Line("[데이터]");
            Check(db != null, "ItemDatabase를 읽었다");
            if (db == null) return;
            int newCount = 0;
            foreach (var it in db.items)
                if (it != null && it.kind == ItemKind.Passive && it.grade == ItemGrade.Common && it.tag == ItemTag.None && !it.classOnly) newCount++;
            Check(newCount == Ids.Length, $"일반 등급·태그 없음 궤도 아이템 수 = {newCount} (기대 {Ids.Length})");
            foreach (var id in Ids)
            {
                var it = db.Find(id);
                if (it == null) { Check(false, id + " 가 목록에 없다"); continue; }
                int times = 0;
                foreach (var x in db.items) if (x == it) times++;
                bool ok = it.kind == ItemKind.Passive && it.grade == ItemGrade.Common && it.tag == ItemTag.None && !it.classOnly && times == 1
                          && it.icon != null && it.icon.rect.width == 32 && it.icon.rect.height == 32
                          && ItemDatabase.Droppable(it) && it.SynergyLabel == "" && !it.SummaryText.Contains("- 시너지")
                          && (it.special == ItemSpecial.None || it.SpecialText != "") && (it.stats.Length > 0 || it.special != ItemSpecial.None);
                Check(ok, $"{id} {it.displayName}: 일반·태그 없음·목록 1번·아이콘 32x32·드랍 가능·설명 \"{it.SummaryText.Replace("\n", " / ")}\"");
            }
        }

        // ---- 2) 플레이 ----

        static void Tick()
        {
            if (routine == null) return;
            try
            {
                if (waiting is Func<bool> cond)
                {
                    if (!cond() && Time.realtimeSinceStartup < waitUntil) return;
                }
                else if (waiting is float)
                {
                    if (Time.realtimeSinceStartup < waitUntil) return;
                }
                if (!routine.MoveNext()) { Finish(); return; }
                waiting = routine.Current;
                if (waiting is float sec) waitUntil = Time.realtimeSinceStartup + sec;
                else if (waiting is Func<bool>) waitUntil = Time.realtimeSinceStartup + 60f;
            }
            catch (Exception e)
            {
                Check(false, "예외: " + e);
                Finish();
            }
        }

        static void Finish()
        {
            routine = null;
            SessionState.SetBool(PendingKey, false);
            EditorApplication.update -= Tick;
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            Line($"끝: 통과 {passes}, 실패 {fails}");
            try
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllText(Path.Combine("Logs", "GeneralItemsCheck.txt"), report.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) { Debug.LogWarning("[GeneralItemsCheck] 결과 파일을 못 썼다: " + e.Message); }

            void Restore()
            {
                try
                {
                    if (saveBackup != null) File.WriteAllBytes(savePath, saveBackup);
                    else if (File.Exists(savePath)) File.Delete(savePath);
                }
                catch (Exception e) { Debug.LogWarning("[GeneralItemsCheck] 세이브를 되돌리지 못했다: " + e.Message); }
                if (batch) EditorApplication.Exit(fails == 0 ? 0 : 1);
            }

            if (EditorApplication.isPlaying)
            {
                void OnState(PlayModeStateChange s)
                {
                    if (s != PlayModeStateChange.EnteredEditMode) return;
                    EditorApplication.playModeStateChanged -= OnState;
                    Restore();
                }
                EditorApplication.playModeStateChanged += OnState;
                EditorApplication.ExitPlaymode();
            }
            else Restore();
        }

        static IEnumerator PlayRoutine(ItemDatabase db)
        {
            Line("[정식 흐름으로 들어가기]");
            yield return (Func<bool>)(() => EditorApplication.isPlaying && SceneManager.GetActiveScene().name == SessionLaunch.TitleScene);
            Check(SceneManager.GetActiveScene().name == SessionLaunch.TitleScene, "타이틀 씬에서 시작했다");
            yield return 1f;
            // 타이틀의 '시작하기 → 방 열기'와 같은 일 (TitleScreen.StartHost)
            SessionLaunch.RequestHost();
            SceneManager.LoadScene(SessionLaunch.HubScene);
            yield return (Func<bool>)(() => PlayerInventory.Local != null && ItemEffects.Local != null);
            Check(PlayerInventory.Local != null, $"마을({SceneManager.GetActiveScene().name})에서 내 플레이어가 생겼다");
            if (PlayerInventory.Local == null) yield break;
            yield return 1.5f;

            var inv = PlayerInventory.Local;
            var motor = PlayerMotor.Local;
            var fx = ItemEffects.Local;
            var health = motor.GetComponent<PlayerHealth>();
            var combat = motor.GetComponent<PlayerCombat>();
            Check(inv.Database == db, "플레이어가 같은 ItemDatabase를 쓴다");

            foreach (var id in Ids)
            {
                var item = db.Find(id);
                if (item == null) continue;
                Line($"[{id} {item.displayName}] " + item.SummaryText.Replace("\n", " / "));

                inv.ResetRun();
                yield return null;
                var b0 = Snap(motor.Bonuses);
                var axis0 = Axes(inv);
                float maxHp0 = health.MaxHealth;

                // 사건 효과는 넣기 전에 한 번 일으켜 '아이템 없이는 안 바뀐다'를 본다 (대조)
                IEnumerator control = EventCheck(item, inv, fx, motor, health, combat, false);
                while (control.MoveNext()) yield return control.Current;

                // 얻기 → 입구 칸에 넣기 (실제 손으로 넣는 것과 같은 함수)
                inv.Acquire(item);
                int stashIndex = -1;
                for (int i = 0; i < inv.Stash.Count; i++) if (inv.Stash[i] == item) stashIndex = i;
                int spoke = inv.Orbit.GateSpoke >= 0 ? inv.Orbit.GateSpoke : 0;
                Check(stashIndex >= 0 && inv.PlaceFromStash(stashIndex, OrbitRing.Outer, spoke), $"보관함으로 얻어 궤도 바깥 고리 {spoke}번 줄기에 넣었다");
                yield return null;
                var b1 = Snap(motor.Bonuses);
                var axis1 = Axes(inv);

                // 특수 시너지에 안 센다
                bool noSynergy = inv.Orbit.ActiveSynergy < 0;
                for (int s = 0; s < OrbitInventory.SynergyCount; s++) noSynergy &= inv.SynergyTier(s) == 0;
                Check(noSynergy, "특수 시너지 단계가 하나도 안 오른다");

                // 능력치
                foreach (var st in item.stats) CheckStat(st, b0, b1, axis0, axis1, maxHp0, health.MaxHealth);

                // 능력치로 들어가는 특수 효과
                CheckBonusSpecial(item, b0, b1);

                // 사건으로 터지는 특수 효과
                IEnumerator ev = EventCheck(item, inv, fx, motor, health, combat, true);
                while (ev.MoveNext()) yield return ev.Current;

                // 빼면 원래대로
                Check(inv.TryRemoveToStash(OrbitRing.Outer, spoke), "궤도에서 뺐다");
                yield return null;
                var b2 = Snap(motor.Bonuses);
                string diff = Diff(b0, b2, "Temp");
                Check(diff == "", "빼니 능력치가 넣기 전으로 돌아왔다" + (diff == "" ? "" : " (다른 값: " + diff + ")"));
                Check(!fx.Has(item.special) || item.special == ItemSpecial.None, "빼니 특수 효과가 꺼졌다");
            }

            // 줄기 일반 시너지: 같은 줄기에 2개면 켜지고, 특수 시너지는 그대로 0
            Line("[줄기 일반 시너지]");
            inv.ResetRun();
            yield return null;
            {
                var a = db.Find(Ids[0]);
                var c = db.Find(Ids[1]);
                int spoke = inv.Orbit.GateSpoke >= 0 ? inv.Orbit.GateSpoke : 0;
                inv.Acquire(a);
                inv.PlaceFromStash(inv.Stash.Count - 1, OrbitRing.Outer, spoke);
                inv.Acquire(c);
                bool placed = inv.PlaceFromStash(inv.Stash.Count - 1, OrbitRing.Middle, spoke);
                yield return null;
                Check(placed && inv.Orbit.SpokeItemCount(spoke) == 2 && inv.Orbit.SpokeSynergyTier(spoke) >= 2,
                    $"같은 줄기에 2개 → 줄기 일반 시너지 {inv.Orbit.SpokeSynergyTier(spoke)}단");
                bool noSyn = inv.Orbit.ActiveSynergy < 0;
                for (int s = 0; s < OrbitInventory.SynergyCount; s++) noSyn &= inv.SynergyTier(s) == 0;
                Check(noSyn, "그래도 특수 시너지는 켜지지 않는다");
            }
            inv.ResetRun();

            // 드랍: 상자에서 실제로 나오는지
            Line("[드랍]");
            var counts = new Dictionary<ItemData, int>();
            int commons = 0;
            const int Rolls = 6000;
            for (int i = 0; i < Rolls; i++)
            {
                var it = ItemDrops.Roll(DropSource.Chest);
                if (it == null) continue;
                if (it.grade == ItemGrade.Common) commons++;
                counts[it] = counts.TryGetValue(it, out var n) ? n + 1 : 1;
            }
            int seen = 0, newTotal = 0;
            foreach (var id in Ids)
            {
                var it = db.Find(id);
                if (it != null && counts.TryGetValue(it, out var n)) { seen++; newTotal += n; }
            }
            Check(seen == Ids.Length, $"상자 {Rolls}번 뽑기: 새 아이템 {seen}/{Ids.Length}종이 나왔다 (새 아이템 {newTotal}번, 일반 등급 전체 {commons}번)");
        }

        // ---- 능력치 ----

        static readonly Dictionary<ItemStat, string> StatField = new Dictionary<ItemStat, string>
        {
            { ItemStat.MaxHealth, nameof(PlayerBonuses.MaxHealthBonus) },
            { ItemStat.Defense, nameof(PlayerBonuses.DamageReductionPercent) },
            { ItemStat.PhysicalAttack, nameof(PlayerBonuses.PhysicalAttack) },
            { ItemStat.MagicAttack, nameof(PlayerBonuses.MagicAttack) },
            { ItemStat.CritChance, nameof(PlayerBonuses.CritChancePercent) },
            { ItemStat.CritDamage, nameof(PlayerBonuses.CritDamagePercent) },
            { ItemStat.DamageAmp, nameof(PlayerBonuses.DamageAmpPercent) },
            { ItemStat.Luck, nameof(PlayerBonuses.Luck) },
            { ItemStat.MoveSpeed, nameof(PlayerBonuses.MoveSpeedPercent) },
            { ItemStat.Stardust, nameof(PlayerBonuses.StardustMaxBonus) },
            { ItemStat.AttackSpeed, nameof(PlayerBonuses.AttackSpeedPercent) },
            { ItemStat.Lifesteal, nameof(PlayerBonuses.LifestealPercent) },
            { ItemStat.HealthRegen, nameof(PlayerBonuses.HealthRegenPer5s) },
            { ItemStat.StardustRegen, nameof(PlayerBonuses.StardustRegenPercent) },
        };

        /// <summary>그 능력치에 줄기 끝 기본 스탯도 같이 더해지는 축 (넣은 줄기의 수치가 섞이므로 빼고 본다).</summary>
        static int AxisOf(ItemStat s)
        {
            switch (s)
            {
                case ItemStat.AttackSpeed: return (int)OrbitAxis.AttackSpeed;
                case ItemStat.Defense: return (int)OrbitAxis.Defense;
                case ItemStat.CritChance: return (int)OrbitAxis.CritChance;
                case ItemStat.Luck: return (int)OrbitAxis.Luck;
                default: return -1;
            }
        }

        static void CheckStat(ItemStatBonus st, Dictionary<string, float> b0, Dictionary<string, float> b1, float[] axis0, float[] axis1, float maxHp0, float maxHp1)
        {
            string field = StatField[st.stat];
            float before = b0[field], after = b1[field];
            if (st.stat == ItemStat.PhysicalAttack || st.stat == ItemStat.MagicAttack)
            {
                // 공격력은 (기본 10 + 아이템) × 줄기·영구 성장 배율이라 비율로 본다
                int ax = st.stat == ItemStat.PhysicalAttack ? (int)OrbitAxis.PhysicalAttack : (int)OrbitAxis.MagicAttack;
                float want = (PlayerBonuses.BaseAttack + st.amount) / PlayerBonuses.BaseAttack * (1f + axis1[ax] / 100f) / (1f + axis0[ax] / 100f);
                float got = before > 0f ? after / before : 0f;
                Check(Near(got, want, 0.001f), $"{st.Text}: {field} {before:0.###} → {after:0.###} (×{got:0.####}, 기대 ×{want:0.####})");
                return;
            }
            int axis = AxisOf(st.stat);
            float axisDelta = axis >= 0 ? axis1[axis] - axis0[axis] : 0f;
            float delta = after - before - axisDelta;
            Check(Near(delta, st.amount), $"{st.Text}: {field} {before:0.###} → {after:0.###} (아이템 몫 +{delta:0.###}{(axis >= 0 ? $", 줄기 몫 +{axisDelta:0.###}" : "")})");
            if (st.stat == ItemStat.MaxHealth) Check(Near(maxHp1 - maxHp0, st.amount), $"최대 체력 {maxHp0:0.#} → {maxHp1:0.#}");
        }

        static void CheckBonusSpecial(ItemData item, Dictionary<string, float> b0, Dictionary<string, float> b1)
        {
            string field = null;
            switch (item.special)
            {
                case ItemSpecial.SkillCooldown: field = nameof(PlayerBonuses.SkillCooldownReductionPercent); break;
                case ItemSpecial.HurtInvulnerable: field = nameof(PlayerBonuses.ExtraHurtInvulnerable); break;
                case ItemSpecial.HeavyDamage: field = nameof(PlayerBonuses.HeavyDamagePercent); break;
                case ItemSpecial.HeavyChargeSpeed: field = nameof(PlayerBonuses.HeavyChargeSpeedPercent); break;
                case ItemSpecial.HeavyRange: field = nameof(PlayerBonuses.HeavyRangePercent); break;
            }
            if (field == null) return;
            Check(Near(b1[field] - b0[field], item.specialValue), $"{item.SpecialText}: {field} {b0[field]:0.###} → {b1[field]:0.###}");
        }

        // ---- 사건으로 터지는 효과 ----

        static IEnumerator EventCheck(ItemData item, PlayerInventory inv, ItemEffects fx, PlayerMotor motor, PlayerHealth health, PlayerCombat combat, bool withItem)
        {
            string tag = withItem ? "" : "대조(아이템 없음) ";
            switch (item.special)
            {
                case ItemSpecial.ClearHeal:
                {
                    health.ResetFull();
                    health.Spend(health.MaxHealth * 0.5f);
                    float h0 = health.Health;
                    ItemEffects.NotifyRoomCleared(); // 방(Room.Cleared)이 부르는 곳과 같은 입구
                    float healed = health.Health - h0;
                    float want = withItem ? health.MaxHealth * item.specialValue / 100f * RunModifiers.HealMultiplier : 0f;
                    Check(Near(healed, want, 0.05f), $"{tag}방 클리어 → 체력 {h0:0.#} → {health.Health:0.#} (+{healed:0.##}, 기대 +{want:0.##})");
                    health.ResetFull();
                    break;
                }
                case ItemSpecial.KillStardust:
                {
                    var enemy = SpawnEnemy(motor);
                    Check(enemy != null, $"{tag}적 프리팹을 소환했다");
                    if (enemy == null) break;
                    yield return 0.2f;
                    combat.AddStardust(-10000f);
                    float s0 = combat.Stardust;
                    // 기본 공격이 맞힌 뒤처럼 알리고, 그 적을 쓰러뜨린다
                    fx.OnDealtHit(enemy, 1f, true);
                    enemy.TakeDamage(new DamageInfo { Amount = 100000f, SourceTeam = Team.Player, Source = motor.gameObject });
                    yield return 0.3f;
                    float gained = combat.Stardust - s0;
                    bool ok = withItem ? gained >= item.specialValue - 0.05f && gained <= item.specialValue + 0.8f : gained < 0.8f;
                    Check(ok, $"{tag}적을 쓰러뜨림 → 별가루 {s0:0.##} → {combat.Stardust:0.##} (+{gained:0.##}, 자연 회복 포함. 기대 {(withItem ? "+" + item.specialValue.ToString("0.#") + " 이상" : "+0.8 미만")})");
                    combat.FillStardust();
                    break;
                }
                case ItemSpecial.CritHaste:
                {
                    fx.OnCrit(); // PlayerCombat이 치명타 때 부르는 곳
                    yield return null;
                    yield return null;
                    float v = motor.Bonuses.TempMoveSpeedPercent;
                    Check(Near(v, withItem ? item.specialValue : 0f), $"{tag}치명타 → 임시 이동속도 +{v:0.#}%");
                    if (withItem)
                    {
                        yield return item.specialValue2 + 0.3f;
                        Check(Near(motor.Bonuses.TempMoveSpeedPercent, 0f), $"{item.specialValue2:0.#}초 뒤 임시 이동속도가 꺼졌다 ({motor.Bonuses.TempMoveSpeedPercent:0.#}%)");
                    }
                    break;
                }
                case ItemSpecial.OpeningHaste:
                {
                    ItemEffects.NotifyFightStarted(); // 방(Room.FightStarted)이 부르는 곳과 같은 입구
                    yield return null;
                    yield return null;
                    float v = motor.Bonuses.TempAttackSpeedPercent;
                    Check(Near(v, withItem ? item.specialValue : 0f), $"{tag}싸움 시작 → 임시 공격속도 +{v:0.#}%");
                    if (withItem)
                    {
                        yield return item.specialValue2 + 0.3f;
                        Check(Near(motor.Bonuses.TempAttackSpeedPercent, 0f), $"{item.specialValue2:0.#}초 뒤 임시 공격속도가 꺼졌다 ({motor.Bonuses.TempAttackSpeedPercent:0.#}%)");
                    }
                    break;
                }
                case ItemSpecial.DashEmpower:
                {
                    RaiseDashed(motor, Vector2.right); // PlayerMotor가 대시할 때 내는 신호
                    float m1 = fx.BasicDamageMultiplier();
                    float m2 = fx.BasicDamageMultiplier();
                    float want = withItem ? 1f + item.specialValue / 100f : 1f;
                    Check(Near(m1, want) && Near(m2, 1f), $"{tag}대시 → 다음 기본 공격 피해 ×{m1:0.##} (기대 ×{want:0.##}), 그다음 공격 ×{m2:0.##}");
                    break;
                }
                case ItemSpecial.HitSlow:
                {
                    var enemy = SpawnEnemy(motor);
                    Check(enemy != null, $"{tag}적 프리팹을 소환했다");
                    if (enemy == null) break;
                    yield return 0.2f;
                    fx.OnDealtHit(enemy, 1f, true); // PlayerCombat이 적을 맞혔을 때 부르는 곳
                    var status = enemy.GetComponentInParent<Rigidbody2D>() != null ? enemy.GetComponentInParent<Rigidbody2D>().GetComponent<EnemyStatus>() : null;
                    float factor = status != null ? Field<float>(status, "slowFactor") : 1f;
                    float until = status != null ? Field<float>(status, "slowUntil") : 0f;
                    float wantFactor = withItem ? 1f - item.specialValue / 100f : 1f;
                    bool slowed = until > Time.time;
                    Check(withItem ? slowed && Near(factor, wantFactor) : !slowed,
                        $"{tag}적을 맞힘 → 적 속도 ×{(slowed ? factor : 1f):0.##} (남은 {(slowed ? until - Time.time : 0f):0.##}초, 기대 ×{wantFactor:0.##})");
                    Despawn(enemy);
                    yield return 0.1f;
                    break;
                }
                case ItemSpecial.GradeUp:
                {
                    float total = ItemDrops.GradeUpChance != null ? ItemDrops.GradeUpChance() : 0f;
                    float fromItem = total - fx.LuckGradeUpPercent;
                    Check(Near(fromItem, withItem ? item.specialValue : 0f), $"{tag}보상 등급 상승 확률 {total:0.#}% (행운 몫 {fx.LuckGradeUpPercent:0.#}%, 아이템 몫 {fromItem:0.#}%)");
                    break;
                }
                case ItemSpecial.HurtInvulnerable:
                {
                    if (!withItem) break;
                    // 실제로 맞아 본다: 맞은 뒤 무적이 기본 + 아이템 만큼 길어졌는지
                    health.ResetFull();
                    yield return 1.5f; // 앞선 무적이 끝날 때까지
                    health.TakeDamage(new DamageInfo { Amount = 1f, SourceTeam = Team.Enemy });
                    float baseInv = motor.Config.hurtInvulnerable;
                    yield return baseInv + 0.05f;
                    bool stillInv = !health.CanBeHit;
                    yield return item.specialValue + 0.1f;
                    bool endedAfter = health.CanBeHit;
                    Check(stillInv && endedAfter, $"맞은 뒤 무적: 기본 {baseInv:0.##}초가 지나도 무적({stillInv}), +{item.specialValue:0.##}초 더 지나면 풀림({endedAfter})");
                    health.ResetFull();
                    break;
                }
            }
            if (withItem && item.special != ItemSpecial.None)
                Check(fx.Has(item.special) && Near(fx.V(item.special), item.specialValue), $"효과 목록(ItemEffects)에 {item.special} = {fx.V(item.special):0.##} 이 들어 있다");
        }

        // ---- 도우미 ----

        static Dictionary<string, float> Snap(PlayerBonuses b)
        {
            var d = new Dictionary<string, float>();
            foreach (var f in typeof(PlayerBonuses).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(float)) d[f.Name] = (float)f.GetValue(b);
                else if (f.FieldType == typeof(int)) d[f.Name] = (int)f.GetValue(b);
                else if (f.FieldType == typeof(bool)) d[f.Name] = (bool)f.GetValue(b) ? 1f : 0f;
            }
            return d;
        }

        static string Diff(Dictionary<string, float> a, Dictionary<string, float> b, string skipPrefix)
        {
            var parts = new List<string>();
            foreach (var kv in a)
                if (!kv.Key.StartsWith(skipPrefix) && b.TryGetValue(kv.Key, out var v) && !Near(kv.Value, v, 0.001f)) parts.Add($"{kv.Key} {kv.Value:0.###}→{v:0.###}");
            return string.Join(", ", parts);
        }

        static float[] Axes(PlayerInventory inv)
        {
            var a = new float[6];
            for (int i = 0; i < 6; i++) a[i] = inv.AxisPercent((OrbitAxis)i);
            return a;
        }

        static T Field<T>(object o, string name)
        {
            var f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            return f != null ? (T)f.GetValue(o) : default;
        }

        static void RaiseDashed(PlayerMotor motor, Vector2 dir)
        {
            var f = typeof(PlayerMotor).GetField("Dashed", BindingFlags.NonPublic | BindingFlags.Instance);
            (f?.GetValue(motor) as Action<Vector2>)?.Invoke(dir);
        }

        static Enemy SpawnEnemy(PlayerMotor motor)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, (Vector2)motor.transform.position + new Vector2(3f, 0f), Quaternion.identity);
            spawned.Add(go);
            var no = go.GetComponent<NetworkObject>();
            if (no != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer) no.Spawn(true);
            return go.GetComponent<Enemy>();
        }

        static void Despawn(Enemy enemy)
        {
            if (enemy == null) return;
            var no = enemy.GetComponent<NetworkObject>();
            if (no != null && no.IsSpawned) no.Despawn(true);
            else Object.Destroy(enemy.gameObject);
        }
    }
}
