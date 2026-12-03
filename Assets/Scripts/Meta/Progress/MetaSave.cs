using System;
using System.Collections.Generic;
using System.IO;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>저장 파일 내용 (테스트 기획 Q38, 16-3 "저장 파일에 넣는 것"). 판 중간 상태는 넣지 않는다 (Q1).</summary>
    [Serializable]
    public class MetaData
    {
        /// <summary>저장 형식 버전.</summary>
        public int version = 1;
        /// <summary>영구 화폐 (별빛).</summary>
        public int starlight;
        /// <summary>영구 수치 강화 단계 (MetaUpgrade 순서).</summary>
        public int[] upgrades = new int[6];
        /// <summary>산 선택지 해금 (MetaRules.Unlocks의 Id).</summary>
        public List<string> unlocks = new List<string>();
        /// <summary>열린 마지막 맵 (3 = 1~3맵, 6 = 블랙홀까지).</summary>
        public int openMaps = MetaRules.BaseOpenMaps;
        /// <summary>열린 히든 형태 (에셋 파일 이름).</summary>
        public List<string> hiddenForms = new List<string>();
        /// <summary>열린 가장 높은 승천 단계 (0 = 아직 블랙홀을 깨지 못함).</summary>
        public int ascension;
        /// <summary>다음 판에 쓸 승천 단계 (0 ~ ascension).</summary>
        public int ascensionSelected;
        /// <summary>보스를 처음 잡은 맵 번호 (1~6).</summary>
        public List<int> bossFirstKills = new List<int>();
        /// <summary>블랙홀을 깬 횟수 (마을 하늘이 밝아지는 단계, Q30).</summary>
        public int clears;
        public bool sawEnding;
        public bool sawTrueEnding;
        public int runs;
        // 도감 (Q27 힌트): 얻어 본 아이템, 해 본 형태 (에셋 파일 이름). TEMP: 만난 적은 아직 기록하지 않는다.
        public List<string> seenItems = new List<string>();
        public List<string> seenForms = new List<string>();

        /// <summary>파일이 낡았거나 값이 비어 있을 때 쓸 수 있는 모양으로 고친다.</summary>
        public void Fix()
        {
            if (upgrades == null || upgrades.Length != MetaRules.Upgrades.Length)
            {
                var old = upgrades ?? new int[0];
                upgrades = new int[MetaRules.Upgrades.Length];
                for (int i = 0; i < upgrades.Length && i < old.Length; i++) upgrades[i] = old[i];
            }
            for (int i = 0; i < upgrades.Length; i++) upgrades[i] = Mathf.Clamp(upgrades[i], 0, MetaRules.Upgrades[i].MaxLevel);
            unlocks ??= new List<string>();
            hiddenForms ??= new List<string>();
            bossFirstKills ??= new List<int>();
            seenItems ??= new List<string>();
            seenForms ??= new List<string>();
            starlight = Mathf.Max(0, starlight);
            openMaps = Mathf.Clamp(openMaps, MetaRules.BaseOpenMaps, MetaRules.LastMap);
            ascension = Mathf.Clamp(ascension, 0, MetaRules.MaxAscension);
            ascensionSelected = Mathf.Clamp(ascensionSelected, 0, ascension);
        }
    }

    /// <summary>
    /// 영구 진행 저장 (테스트 기획 Q38): 영구 화폐, 강화, 해금, 승천, 도감만 각자 컴퓨터에 JSON 한 파일로 둔다.
    /// 위치는 Application.persistentDataPath 아래. 스팀 자동 클라우드는 스팀웍스 설정에서 이 폴더를 지정하면 되고 코드는 필요 없다.
    /// 협동에서는 각자 자기 진행을 저장한다. 열린 맵과 승천 단계는 방을 연 사람의 것을 따른다.
    /// TEMP: 테스트 기획 구현이라 파일 이름을 testplan_save.json으로 둔다 (실행 인자 -savename 이름 으로 바꿀 수 있다. 한 PC에서 창 두 개를 띄울 때 쓴다).
    /// </summary>
    public static class MetaSave
    {
        public static MetaData Data { get; private set; } = new MetaData();

        /// <summary>내용이 바뀌었을 때 (화면과 판 규칙이 듣는다).</summary>
        public static event Action Changed;

        /// <summary>시험용: 켜면 맵이 모두 열린 것으로 본다 (저장하지 않는다).</summary>
        public static bool AllMapsOpenForTest;
        /// <summary>시험용: 0 이상이면 고른 승천 단계 대신 이 값을 쓴다 (저장하지 않는다).</summary>
        public static int AscensionForTest = -1;

        static string fileName = "testplan_save.json";

        public static string FilePath => Path.Combine(Application.persistentDataPath, fileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            AllMapsOpenForTest = false;
            AscensionForTest = -1;
            fileName = "testplan_save.json";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "-savename") continue;
                string name = args[i + 1];
                foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                if (!string.IsNullOrEmpty(name)) fileName = $"testplan_save_{name}.json";
            }
            Load();
            HiddenUnlocks.Changed -= OnHiddenChanged;
            HiddenUnlocks.Changed += OnHiddenChanged;
        }

        public static void Load()
        {
            MetaData loaded = null;
            try
            {
                if (File.Exists(FilePath)) loaded = JsonUtility.FromJson<MetaData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MetaSave] 저장 파일을 읽지 못해 새로 시작한다: {e.Message}");
            }
            Data = loaded ?? new MetaData();
            Data.Fix();
            HiddenUnlocks.Load(Data.hiddenForms);
            Debug.Log($"[MetaSave] 불러옴: {MetaRules.Currency} {Data.starlight}, 열린 맵 {Data.openMaps}, 승천 {Data.ascension}, 히든 {Data.hiddenForms.Count}개 ({FilePath})");
            Changed?.Invoke();
        }

        public static void Save()
        {
            try
            {
                Data.Fix();
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(Data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MetaSave] 저장하지 못했다: {e.Message}");
            }
        }

        /// <summary>바뀐 것을 저장하고 알린다.</summary>
        public static void Commit()
        {
            Save();
            Changed?.Invoke();
        }

        /// <summary>시험용: 진행을 모두 지운다.</summary>
        public static void Wipe()
        {
            Data = new MetaData();
            Data.Fix();
            HiddenUnlocks.Load(Data.hiddenForms);
            Commit();
        }

        static void OnHiddenChanged()
        {
            Data.hiddenForms = new List<string>(HiddenUnlocks.Names);
            Commit();
        }

        // ---- 영구 화폐 ----

        public static int Starlight => Data.starlight;

        public static void AddStarlight(int amount)
        {
            if (amount <= 0) return;
            Data.starlight += amount;
            Commit();
        }

        static bool TrySpend(int cost)
        {
            if (cost < 0 || Data.starlight < cost) return false;
            Data.starlight -= cost;
            return true;
        }

        // ---- 영구 수치 강화 ----

        public static int UpgradeLevel(MetaUpgrade upgrade) => Data.upgrades[(int)upgrade];

        /// <summary>그 강화의 지금 효과 (단계 × 단계당 값).</summary>
        public static float UpgradeValue(MetaUpgrade upgrade) => UpgradeLevel(upgrade) * MetaRules.Upgrades[(int)upgrade].PerLevel;

        public static bool TryBuyUpgrade(MetaUpgrade upgrade)
        {
            int i = (int)upgrade;
            int level = Data.upgrades[i];
            if (level >= MetaRules.Upgrades[i].MaxLevel || !TrySpend(MetaRules.UpgradeCost(level))) return false;
            Data.upgrades[i] = level + 1;
            Debug.Log($"[Meta] 영구 강화: {MetaRules.Upgrades[i].Name} {level + 1}단계, 남은 {MetaRules.Currency} {Data.starlight}");
            Commit();
            return true;
        }

        // ---- 선택지 해금 ----

        public static bool HasUnlock(string id) => Data.unlocks.Contains(id);

        public static bool TryBuyUnlock(string id)
        {
            foreach (var u in MetaRules.Unlocks)
            {
                if (u.Id != id) continue;
                if (HasUnlock(id) || !string.IsNullOrEmpty(u.NotReady) || !TrySpend(u.Cost)) return false;
                Data.unlocks.Add(id);
                Debug.Log($"[Meta] 해금: {u.Name}, 남은 {MetaRules.Currency} {Data.starlight}");
                Commit();
                return true;
            }
            return false;
        }

        /// <summary>그 아이템(에셋 파일 이름)이 아직 사지 않은 묶음에 들어 있는지.</summary>
        public static bool IsItemLocked(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (var u in MetaRules.Unlocks)
            {
                if (u.ItemPrefixes == null) continue;
                foreach (var prefix in u.ItemPrefixes)
                    if (itemId.StartsWith(prefix, StringComparison.Ordinal)) return !HasUnlock(u.Id);
            }
            return false;
        }

        // ---- 맵 해금 ----

        /// <summary>열린 마지막 맵 (시험용으로 모두 열었으면 6).</summary>
        public static int OpenMaps => AllMapsOpenForTest ? MetaRules.LastMap : Data.openMaps;

        public static bool BossKilledOnce(int map) => Data.bossFirstKills.Contains(map);

        /// <summary>다음 맵을 열 수 있는지. 못 열면 이유를 돌려준다.</summary>
        public static bool CanOpenNextMap(out string reason)
        {
            reason = "";
            int next = Data.openMaps + 1;
            if (next > MetaRules.LastMap) { reason = "모든 맵이 열려 있다"; return false; }
            if (!BossKilledOnce(next - 1)) { reason = $"{MetaRules.MapName(next - 1)} 보스를 먼저 잡아야 한다"; return false; }
            if (Data.starlight < MetaRules.MapCost(next)) { reason = $"{MetaRules.Currency}이 모자라다"; return false; }
            return true;
        }

        public static bool TryOpenNextMap()
        {
            if (!CanOpenNextMap(out _)) return false;
            int next = Data.openMaps + 1;
            if (!TrySpend(MetaRules.MapCost(next))) return false;
            Data.openMaps = next;
            Debug.Log($"[Meta] 맵 해금: {MetaRules.MapName(next)}, 남은 {MetaRules.Currency} {Data.starlight}");
            Commit();
            return true;
        }

        // ---- 승천 ----

        /// <summary>내가 방을 열었을 때 다음 판에 쓸 승천 단계.</summary>
        public static int RunAscension => AscensionForTest >= 0 ? Mathf.Min(AscensionForTest, MetaRules.MaxAscension) : Data.ascensionSelected;

        public static void SelectAscension(int level)
        {
            level = Mathf.Clamp(level, 0, Data.ascension);
            if (level == Data.ascensionSelected) return;
            Data.ascensionSelected = level;
            Commit();
        }

        // ---- 도감 ----

        /// <summary>처음 본 것이면 적어 두고 true (저장은 부르는 쪽이 모아서 한다).</summary>
        public static bool MarkSeen(List<string> list, string id)
        {
            if (string.IsNullOrEmpty(id) || list.Contains(id)) return false;
            list.Add(id);
            return true;
        }
    }
}
