using System;
using System.Collections.Generic;
using System.IO;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>별빛 나무 노드 하나의 단계 (저장용).</summary>
    [Serializable]
    public class TreeLevel
    {
        public string id;
        public int level;
    }

    /// <summary>저장 파일 내용 (테스트 기획 Q38, 16-3 "저장 파일에 넣는 것"). 판 중간 상태는 넣지 않는다 (Q1).</summary>
    [Serializable]
    public class MetaData
    {
        /// <summary>저장 형식 버전. 2부터 별빛 나무 (12/4 NK).</summary>
        public int version = 2;
        /// <summary>영구 화폐 (별빛).</summary>
        public int starlight;
        /// <summary>별빛 나무 노드 단계 (MetaTree 노드 id). 뿌리는 적지 않는다 (늘 1단계).</summary>
        public List<TreeLevel> tree = new List<TreeLevel>();
        /// <summary>고르기 노드에서 켠 쪽 ("짝:노드 id").</summary>
        public List<string> treeChoices = new List<string>();
        /// <summary>예전(버전 1) 영구 수치 강화 단계. 버전 2로 옮길 때만 읽고, 지우지 않고 남겨 둔다.</summary>
        public int[] upgrades = new int[6];
        /// <summary>예전(버전 1) 선택지 해금 id. 버전 2로 옮길 때만 읽고, 지우지 않고 남겨 둔다.</summary>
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
        // 도감 (Q27 힌트): 얻어 본 아이템, 해 본 형태 (에셋 파일 이름).
        public List<string> seenItems = new List<string>();
        public List<string> seenForms = new List<string>();
        /// <summary>도감 (12/12 NK): 잡아 본 보스 (몹 설정 이름, 예: EnemyConfig_Boss_StarTree). Codex가 남긴다.</summary>
        public List<string> killedBosses = new List<string>();
        /// <summary>도감 (12/12 NK): 잡아 본 일반 몹 ("M맵_역할", 예: M2_Elite). Codex가 남긴다.</summary>
        public List<string> killedMobs = new List<string>();

        const string BlackHoleBossKey = "EnemyConfig_Boss_StarSwallower";

        /// <summary>파일이 낡았거나 값이 비어 있을 때 쓸 수 있는 모양으로 고친다.</summary>
        public void Fix()
        {
            upgrades ??= new int[0];
            unlocks ??= new List<string>();
            tree ??= new List<TreeLevel>();
            treeChoices ??= new List<string>();
            if (version < 2) MigrateToTree();
            // 나무: 모르는 노드는 두고(다음 버전용), 아는 노드는 단계를 0~최대로 맞춘다
            tree.RemoveAll(e => e == null || string.IsNullOrEmpty(e.id) || e.level <= 0);
            foreach (var e in tree)
            {
                var node = MetaTree.Find(e.id);
                if (node != null) e.level = Mathf.Clamp(e.level, 0, node.MaxLevel);
            }
            treeChoices.RemoveAll(c => string.IsNullOrEmpty(c) || c.IndexOf(':') < 0);
            hiddenForms ??= new List<string>();
            bossFirstKills ??= new List<int>();
            seenItems ??= new List<string>();
            seenForms ??= new List<string>();
            killedBosses ??= new List<string>();
            killedMobs ??= new List<string>();
            // 보스별 기록은 12/12에 생겼다. 그 전 세이브는 맵마다 첫 처치만 남아서 어느 후보를 잡았는지 모른다.
            // 블랙홀은 보스가 하나뿐이라 그것만 옮긴다.
            if (bossFirstKills.Contains(MetaRules.LastMap) && !killedBosses.Contains(BlackHoleBossKey)) killedBosses.Add(BlackHoleBossKey);
            starlight = Mathf.Max(0, starlight);
            openMaps = Mathf.Clamp(openMaps, MetaRules.BaseOpenMaps, MetaRules.LastMap);
            ascension = Mathf.Clamp(ascension, 0, MetaRules.MaxAscension);
            ascensionSelected = Mathf.Clamp(ascensionSelected, 0, ascension);
        }

        /// <summary>
        /// 버전 1 → 2: 예전 영구 강화 6종과 선택지 해금을 같은 노드로 옮긴다 (산 단계·해금은 그대로 이어진다).
        /// 자리 효과 묶음 4개는 한 노드(4단계)가 되어서, 산 묶음 수만큼 단계를 준다 (앞 묶음부터 열린다).
        /// </summary>
        void MigrateToTree()
        {
            string[] oldUpgradeIds = { "hp", "atk", "start_currency", "stardust", "heal", "starlight" };
            for (int i = 0; i < oldUpgradeIds.Length && i < upgrades.Length; i++)
                if (upgrades[i] > 0) SetTree(oldUpgradeIds[i], upgrades[i]);
            int positionBundles = 0;
            foreach (var id in unlocks)
            {
                if (id != null && id.StartsWith("bundle_pos")) positionBundles++;
                else if (MetaTree.Find(id) != null) SetTree(id, 1);
            }
            if (positionBundles > 0) SetTree("bundle_pos", positionBundles);
            version = 2;
            Debug.Log($"[MetaSave] 예전 영구 강화·해금을 별빛 나무로 옮겼다: 노드 {tree.Count}개");
        }

        void SetTree(string id, int level)
        {
            foreach (var e in tree)
                if (e.id == id) { e.level = Mathf.Max(e.level, level); return; }
            tree.Add(new TreeLevel { id = id, level = level });
        }
    }

    /// <summary>
    /// 영구 진행 저장 (테스트 기획 Q38): 영구 화폐, 강화, 해금, 승천, 도감만 각자 컴퓨터에 JSON 한 파일로 둔다.
    /// 영구 성장은 별빛 나무 노드 단계로 둔다 (MetaTree, 버전 2). 위치는 Application.persistentDataPath 아래. 스팀 자동 클라우드는 스팀웍스 설정에서 이 폴더를 지정하면 되고 코드는 필요 없다.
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
        /// <summary>시험용: 켜면 승천 단계가 모두 열린 것으로 본다 (저장하지 않는다). 엔딩 전 세이브에서도 마을 승천 오브젝트에서 0~20단계를 고를 수 있고, 고른 단계는 AscensionForTest에 둔다. F1 치트로 켠다.</summary>
        public static bool AllAscensionOpenForTest { get; private set; }

        static string fileName = "testplan_save.json";

        public static string FilePath => Path.Combine(Application.persistentDataPath, fileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            AllMapsOpenForTest = false;
            AscensionForTest = -1;
            AllAscensionOpenForTest = false;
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

        // ---- 별빛 나무 ----

        /// <summary>노드의 산 단계 (뿌리는 늘 1).</summary>
        public static int NodeLevel(string id)
        {
            if (id == MetaTree.RootId) return 1;
            foreach (var e in Data.tree)
                if (e.id == id) return e.level;
            return 0;
        }

        /// <summary>효과가 켜져 있는 단계: 준비 중인 노드는 0, 고르기 노드는 고른 쪽만.</summary>
        public static int ActiveLevel(TreeNode node)
        {
            if (node == null || !string.IsNullOrEmpty(node.NotReady)) return 0;
            int level = NodeLevel(node.Id);
            if (level <= 0) return 0;
            if (node.Kind == TreeNodeKind.Choice && Chosen(node.Pair) != node.Id) return 0;
            return level;
        }

        /// <summary>그 짝(고르기)을 연 적이 있는지 (둘 중 하나라도 샀는지).</summary>
        public static bool PairOwned(string pair)
        {
            foreach (var n in MetaTree.PairNodes(pair)) if (NodeLevel(n.Id) > 0) return true;
            return false;
        }

        /// <summary>그 짝에서 지금 켠 노드 id (없으면 null).</summary>
        public static string Chosen(string pair)
        {
            if (string.IsNullOrEmpty(pair)) return null;
            string prefix = pair + ":";
            foreach (var c in Data.treeChoices)
                if (c.StartsWith(prefix, StringComparison.Ordinal)) return c.Substring(prefix.Length);
            return null;
        }

        static void SetChosen(string pair, string id)
        {
            Data.treeChoices.RemoveAll(c => c.StartsWith(pair + ":", StringComparison.Ordinal));
            Data.treeChoices.Add(pair + ":" + id);
        }

        /// <summary>앞 노드를 샀는지 (앞이 짝 이름이면 그 짝을 열었는지).</summary>
        public static bool ParentOwned(TreeNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.Parent)) return true;
            return MetaTree.Find(node.Parent) != null ? NodeLevel(node.Parent) > 0 : PairOwned(node.Parent);
        }

        /// <summary>지금 한 단계 살 수 있는지. 못 사면 이유를 돌려준다 (별빛 부족도 이유).</summary>
        public static bool CanBuyNode(TreeNode node, out string reason)
        {
            reason = "";
            if (node == null || node.Kind == TreeNodeKind.Root) { reason = "뿌리는 처음부터 있다"; return false; }
            if (!string.IsNullOrEmpty(node.NotReady)) { reason = "준비 중: " + node.NotReady; return false; }
            int level = NodeLevel(node.Id);
            if (level >= node.MaxLevel) { reason = "최대 단계"; return false; }
            if (!ParentOwned(node))
            {
                var parent = MetaTree.Find(node.Parent);
                reason = parent != null ? $"'{parent.Name}'을(를) 먼저 열어야 한다" : "앞 노드를 먼저 열어야 한다";
                return false;
            }
            if (node.Kind == TreeNodeKind.Choice && PairOwned(node.Pair)) { reason = "이미 열었다. 마을에서 무료로 바꾼다"; return false; }
            if (Data.starlight < node.Cost(level)) { reason = $"{MetaRules.Currency}이 모자라다"; return false; }
            return true;
        }

        public static bool TryBuyNode(string id)
        {
            var node = MetaTree.Find(id);
            if (!CanBuyNode(node, out _)) return false;
            int level = NodeLevel(id);
            if (!TrySpend(node.Cost(level))) return false;
            bool found = false;
            foreach (var e in Data.tree)
                if (e.id == id) { e.level = level + 1; found = true; break; }
            if (!found) Data.tree.Add(new TreeLevel { id = id, level = level + 1 });
            if (node.Kind == TreeNodeKind.Choice) SetChosen(node.Pair, id);
            Debug.Log($"[Meta] 별빛 나무: {node.Name} {level + 1}/{node.MaxLevel}단계, 남은 {MetaRules.Currency} {Data.starlight}");
            Commit();
            return true;
        }

        /// <summary>고르기 노드: 연 짝에서 다른 쪽으로 바꾼다 (무료). 판 밖에서만 부른다.</summary>
        public static bool TrySwitchChoice(string id)
        {
            var node = MetaTree.Find(id);
            if (node == null || node.Kind != TreeNodeKind.Choice || !PairOwned(node.Pair) || Chosen(node.Pair) == id) return false;
            // 바꾼 쪽도 산 것으로 둔다 (단계 1)
            if (NodeLevel(id) <= 0) Data.tree.Add(new TreeLevel { id = id, level = 1 });
            SetChosen(node.Pair, id);
            Debug.Log($"[Meta] 별빛 나무 고르기 바꿈: {node.Name}");
            Commit();
            return true;
        }

        /// <summary>예전 해금 id로 켜져 있는지 (해금은 같은 id의 노드다).</summary>
        public static bool HasUnlock(string id) => ActiveLevel(MetaTree.Find(id)) > 0;

        /// <summary>그 아이템(에셋 파일 이름)이 아직 열지 않은 도감 묶음에 들어 있는지.</summary>
        public static bool IsItemLocked(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (var node in MetaTree.Nodes)
            {
                if (node.Bundles == null) continue;
                for (int k = 0; k < node.Bundles.Length; k++)
                    foreach (var prefix in node.Bundles[k])
                        if (itemId.StartsWith(prefix, StringComparison.Ordinal)) return NodeLevel(node.Id) <= k;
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

        /// <summary>고를 수 있는 가장 높은 승천 단계 (시험용 '모두 열기'가 켜져 있으면 최대).</summary>
        public static int OpenAscension => AllAscensionOpenForTest ? MetaRules.MaxAscension : Data.ascension;

        /// <summary>시험용: 승천 단계를 모두 연다 / 되돌린다. 세이브는 바꾸지 않는다.</summary>
        public static void SetAllAscensionOpenForTest(bool on)
        {
            AllAscensionOpenForTest = on;
            AscensionForTest = on ? Data.ascensionSelected : -1;
            Changed?.Invoke();
        }

        public static void SelectAscension(int level)
        {
            if (AllAscensionOpenForTest)
            {
                // 시험용: 저장하지 않고 이번 실행에서만 쓴다
                level = Mathf.Clamp(level, 0, MetaRules.MaxAscension);
                if (level == AscensionForTest) return;
                AscensionForTest = level;
                Changed?.Invoke();
                return;
            }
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
