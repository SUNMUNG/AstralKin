using AstralKin.Combat;
using AstralKin.Inventory;
using AstralKin.Net;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 방·방 클리어 판정이 나오면 교체.
    /// 방이 열리면(호스트 시작) 적을 두 차례 소환하고, 모두 쓰러뜨리면 "방 클리어"와 걸린 시간을 보여 준다.
    /// 적 소환과 판정은 방장 쪽에서만 한다.
    /// Backspace(방장만): 처음부터 다시 (형태도 1단으로). F2: 피격 점멸 켜기/끄기. F3: 히트스톱 켜기/끄기. F5: 무작위 패시브 아이템 받기 (PlayerInventory). F6: 보스 아이템 받기. F4: 인장·소모품·진화의 돌 하나씩 받기.
    /// TEMP 규칙: 모두 쓰러지면 2초 뒤 전원이 체력 가득으로 일어난다 (전멸 뒤 흐름은 기획 미정).
    /// TEMP: 시작할 때마다 검술교본·고드름·에너지드링크·별의 힘·진화의 돌을 하나씩 넣어 둔다.
    /// F9: 실루엣 시험용 기둥 보이기/숨기기. F10: 림라이트 켜기/끄기.
    /// F7/F8: SH 1차 맵 타일셋 테마 바꾸기 (TestMapTheme_TEMP, 방을 연 뒤부터). 그래서 아이템 받기 키는 F7에서 F4로 옮겼다.
    /// </summary>
    public class StubRoom : MonoBehaviour
    {
        [System.Serializable]
        public class Wave
        {
            public int melee = 3;
            public int ranged = 1;
        }

        public Wave[] waves = { new Wave { melee = 3, ranged = 1 }, new Wave { melee = 2, ranged = 2 } };
        public Vector2 spawnArea = new Vector2(8f, 3.5f);
        public float minDistanceFromPlayer = 4f;
        [Tooltip("TEMP 가짜 적 프리팹 (NetworkObject 포함)")]
        public GameObject enemyPrefab;
        public Vector2[] playerSpawns = { new Vector2(-1.5f, 0f), new Vector2(1.5f, 0f), new Vector2(-1.5f, -2f), new Vector2(1.5f, -2f) };
        [Tooltip("자동 시험용: 꺼 두면 적을 소환하지 않는다")]
        public bool spawnEnemies = true;

        [Tooltip("TEMP: 실루엣(가려질 때) 시험용 기둥 자리. 기둥 아래 가운데 기준이다.")]
        public Vector2[] pillarSpots = { new Vector2(-1.5f, -0.6f), new Vector2(3.5f, 1.2f) };

        int waveIndex = -1;
        GameObject pillarRoot;
        float startTime;
        float clearTime = -1f;
        float nextWaveAt;
        float allDownAt = -1f;
        bool running;
        NetworkManager manager;

        public bool Running => running;
        public bool Cleared => clearTime >= 0f;
        public float Elapsed => (Cleared ? clearTime : Time.time) - startTime;
        public int WaveNumber => Mathf.Clamp(waveIndex + 1, 0, waves.Length);
        public int WaveCount => waves.Length;

        void Start()
        {
            manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.OnServerStarted += BeginRun;
                manager.OnServerStopped += OnServerStopped;
            }
            if (NetSession.Instance != null)
                NetSession.Instance.SpawnPoint = i => playerSpawns[i % playerSpawns.Length];
            PlayerNetwork.AllPlayersDown += OnAllPlayersDown;
            BuildPillars();
            if (GetComponent<TestMapTheme_TEMP>() == null) gameObject.AddComponent<TestMapTheme_TEMP>();
        }

        /// <summary>TEMP: 캐릭터를 가리는 큰 물체 대신 쓰는 기둥 (임시 도트, 충돌 없음). 뒤로 걸어 들어가면 실루엣이 보인다.</summary>
        void BuildPillars()
        {
            pillarRoot = new GameObject("_실루엣 시험 기둥 (TEMP)");
            const int w = 32, h = 80; // 64px 캐릭터(키 약 54px)를 다 가릴 수 있는 크기다
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "pillar_TEMP" };
            var wall = new Color32(0x52, 0x59, 0x94, 255);
            var edge = new Color32(0x15, 0x13, 0x42, 255);
            var cap = new Color32(0xC0, 0xC1, 0xDB, 255);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                tex.SetPixel(x, y, border ? edge : y >= h - 12 ? cap : wall);
            }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 32f);
            foreach (var spot in pillarSpots)
            {
                var go = new GameObject("기둥 (TEMP)");
                go.transform.SetParent(pillarRoot.transform, false);
                go.transform.position = spot;
                go.AddComponent<SpriteRenderer>().sprite = sprite;
                go.AddComponent<YSort>();
                go.AddComponent<SilhouetteOccluder>();
            }
        }

        void OnDestroy()
        {
            if (kitHooked != null) kitHooked.RunReset -= GiveStartKit;
            if (manager != null)
            {
                manager.OnServerStarted -= BeginRun;
                manager.OnServerStopped -= OnServerStopped;
            }
            PlayerNetwork.AllPlayersDown -= OnAllPlayersDown;
        }

        bool IsServer => manager != null && manager.IsServer && manager.IsListening;

        void BeginRun()
        {
            running = true;
            waveIndex = -1;
            clearTime = -1f;
            allDownAt = -1f;
            startTime = Time.time;
            nextWaveAt = Time.time + 1f;
            ItemEffects.NotifyFightStarted(); // TEMP: 아이템 효과(싸움 시작)를 시험 방에서도 보게
        }

        void OnServerStopped(bool wasHost) => running = false;

        void OnAllPlayersDown()
        {
            if (IsServer) allDownAt = Time.time;
        }

        void Update()
        {
            GiveStartKitOnce();
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.backspaceKey.wasPressedThisFrame && IsServer) RestartRun();
                if (kb.f2Key.wasPressedThisFrame) HitFlash.Enabled = !HitFlash.Enabled;
                if (kb.f3Key.wasPressedThisFrame) HitStop.Enabled = !HitStop.Enabled;
                if (kb.f9Key.wasPressedThisFrame && pillarRoot != null) pillarRoot.SetActive(!pillarRoot.activeSelf);
                if (kb.f10Key.wasPressedThisFrame) PlayerVisibility.RimLightOption = !PlayerVisibility.RimLightOption;
                // TEMP: 상자·보스 보상이 나오기 전까지 쓰는 시험용 아이템 받기
                // F5는 12/2부터 PlayerInventory가 모든 씬에서 맡는다 (무작위 패시브 아이템을 보관함에)
                if (kb.f6Key.wasPressedThisFrame) ItemDrops.GiveToLocalPlayer(DropSource.Boss);
                if (kb.f4Key.wasPressedThisFrame) GiveTestKinds();
            }
            if (!IsServer || !running) return;

            if (allDownAt > 0f && Time.time - allDownAt > 2f)
            {
                allDownAt = -1f;
                foreach (var p in PlayerNetwork.All) p.ServerResetFull();
            }
            if (Cleared || !spawnEnemies) return;
            if (StubEnemy.Alive.Count == 0 && Time.time >= nextWaveAt) NextWave();
        }

        /// <summary>
        /// TEMP 시험용 (F4): 새 아이템 종류를 하나씩 받는다 — 직업 전용(인장), 소모품, 진화의 돌.
        /// 패시브는 F5(무작위)·F6(보스 확률)으로 받는다.
        /// </summary>
        static void GiveTestKinds()
        {
            var inventory = PlayerInventory.Local;
            var db = ItemDrops.Database;
            if (inventory == null || db == null) return;
            foreach (var id in new[] { "Item_S01_StarChildSeal", "Item_P01_StarlightPotion", "Item_E01_EvolutionStone" })
            {
                var item = db.Find(id);
                if (item != null) inventory.Acquire(item);
            }
        }

        // TEMP 시험용: 시작할 때(그리고 처음부터 다시 할 때마다) 이 PC의 플레이어에게 넣어 두는 아이템 (NK 12/1 요청)
        static readonly string[] StartKit =
        {
            "Item_R09_SwordManual", "Item_R10_Icicle", "Item_P02_EnergyDrink", "Item_S02_PowerOfStars", "Item_E01_EvolutionStone"
        };
        PlayerNetwork kitHooked;

        /// <summary>이 PC의 플레이어가 생기면 시작 아이템을 한 번 넣고, 새 판(RunReset)마다 다시 넣는다.</summary>
        void GiveStartKitOnce()
        {
            var me = PlayerNetwork.LocalPlayer;
            if (me == null || me == kitHooked || PlayerInventory.Local == null) return;
            if (kitHooked != null) kitHooked.RunReset -= GiveStartKit;
            kitHooked = me;
            me.RunReset += GiveStartKit; // 인벤토리가 먼저 비운 뒤에 불린다 (인벤토리는 Awake에서 먼저 등록함)
            GiveStartKit();
        }

        static void GiveStartKit()
        {
            var inventory = PlayerInventory.Local;
            var db = ItemDrops.Database;
            if (inventory == null || db == null) return;
            foreach (var id in StartKit)
            {
                var item = db.Find(id);
                if (item != null) inventory.Acquire(item);
            }
        }

        /// <summary>방장 전용: 적을 지우고 전원을 일으킨 뒤 처음부터 다시.</summary>
        public void RestartRun()
        {
            if (!IsServer) return;
            foreach (var e in StubEnemy.Alive.ToArray())
                if (e.IsSpawned) e.NetworkObject.Despawn(true);
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true); // 형태도 1단으로
            BeginRun();
        }

        void NextWave()
        {
            waveIndex++;
            if (waveIndex >= waves.Length)
            {
                clearTime = Time.time;
                ItemEffects.NotifyRoomCleared(); // TEMP: 아이템 효과(방 클리어)를 시험 방에서도 보게
                return;
            }
            var w = waves[waveIndex];
            for (int i = 0; i < w.melee; i++) Spawn(StubEnemy.Kind.Melee);
            for (int i = 0; i < w.ranged; i++) Spawn(StubEnemy.Kind.Ranged);
            nextWaveAt = Time.time + 0.5f;
        }

        /// <summary>방장 전용: 가짜 적 하나를 소환한다.</summary>
        public StubEnemy Spawn(StubEnemy.Kind kind, Vector2? at = null)
        {
            if (!IsServer || enemyPrefab == null) return null;
            Vector2 p = at ?? Vector2.zero;
            if (at == null)
            {
                for (int tries = 0; tries < 20; tries++)
                {
                    p = new Vector2(Random.Range(-spawnArea.x, spawnArea.x), Random.Range(-spawnArea.y, spawnArea.y));
                    bool far = true;
                    foreach (var player in PlayerNetwork.All)
                        if (Vector2.Distance(p, player.transform.position) < minDistanceFromPlayer) { far = false; break; }
                    if (far) break;
                }
            }
            var go = Instantiate(enemyPrefab, p, Quaternion.identity);
            go.name = kind == StubEnemy.Kind.Melee ? "StubEnemy_Melee (TEMP)" : "StubEnemy_Ranged (TEMP)";
            var e = go.GetComponent<StubEnemy>();
            e.Setup(kind);
            go.GetComponent<NetworkObject>().Spawn(true);
            return e;
        }
    }
}
