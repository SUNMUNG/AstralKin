using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Net;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 런 사이 거점 마을. 판을 시작하기 전에 모이는 곳이다.
    /// - 타이틀에서 고른 접속(방 열기 / 참가)을 여기서 시작한다 (SessionLaunch).
    ///   에디터에서 이 씬을 바로 재생하면 혼자 방을 연다.
    /// - 플레이어는 분수 광장 둘레에서 시작한다.
    /// - 가까이 간 장소(HubSpot)의 안내를 화면 아래에 띄우고, F를 누르면 그 장소의 일을 한다.
    /// - 출발 포털: 방장이 F를 누르면 판(RunDirector)을 시작한다. 갈래 지도가 뜨고, 고른 던전은 마을에서 떨어진 자리(dungeonOrigin)에 생긴다.
    ///   블랙홀까지 깨거나 모두 쓰러지면 잠시 뒤 판을 끝내고 모두 마을로 돌아온다 (체력은 가득 찬다).
    ///   (테스트 기획: 갈래 지도 대신 이어진 방들을 걸어서 탐험하고, 맵 1~5와 블랙홀이 한 판으로 이어진다.)
    /// TEMP (NK 12/2): 해금·상점은 자리만 있다. 출발은 방장만 정한다, 돌아오는 시간 5초·2초, 전멸하면 마을로 돌아오는 규칙,
    /// 조작 키 F는 기획에 없어서 임시로 정했다 (동료 일으키기와 같은 키지만 마을에서는 쓰러질 일이 없다).
    /// </summary>
    public class HubVillage : MonoBehaviour
    {
        public static HubVillage Instance { get; private set; }

        [Tooltip("플레이어가 처음 서는 자리 (들어온 순서대로)")]
        [SerializeField] Transform[] spawnPoints = new Transform[0];
        [Tooltip("카메라가 보여 줄 마을 범위 (월드 좌표)")]
        [SerializeField] Rect bounds = new Rect(-26, -16, 52, 32); // HubVillageBuilder.MapW×MapH와 같게

        [Header("던전")]
        [Tooltip("판 진행 (네트워크 프리팹)")]
        [SerializeField] RunDirector runDirectorPrefab;
        [Tooltip("던전이 생기는 자리 (마을과 겹치지 않게 멀리)")]
        [SerializeField] Vector2 dungeonOrigin = new Vector2(0f, 200f);
        [Tooltip("층을 깬 뒤 마을로 돌아올 때까지 (초). TEMP")]
        [SerializeField] float returnAfterClear = 5f;
        [Tooltip("모두 쓰러진 뒤 마을로 돌아올 때까지 (초). TEMP")]
        [SerializeField] float returnAfterWipe = 2f;

        public Rect Bounds => bounds;

        MenuKit kit;
        CanvasScaler scaler;
        Text prompt;
        RectTransform promptRoot;
        Image promptKey;
        HubSpot promptFor;
        Text message;
        Image messageBack;
        float messageUntil;
        HubSpot current;
        CharacterSelectView characterSelect;

        void Awake()
        {
            Instance = this;
            BuildUi();
            gameObject.AddComponent<HubVillagers>(); // 길을 걷는 마을 주민 (꾸밈)
            gameObject.AddComponent<HubMoodLighting>(); // 밤 조명 (등불·모닥불·창문 빛, 소품 그림자)
        }

        void OnEnable()
        {
            HubSpot.Used += OnSpotUsed;
            RunDirector.RunCleared += OnRunCleared;
            RunDirector.RunEnded += OnRunEnded;
            PlayerNetwork.AllPlayersDown += OnAllDown;
        }

        void OnDisable()
        {
            HubSpot.Used -= OnSpotUsed;
            RunDirector.RunCleared -= OnRunCleared;
            RunDirector.RunEnded -= OnRunEnded;
            PlayerNetwork.AllPlayersDown -= OnAllDown;
        }

        void Start()
        {
            // NetSession.Instance는 그쪽 Awake에서 정해지므로 Start에서 잡는다.
            var session = NetSession.Instance;
            if (session == null) return;
            session.SpawnPoint = SpawnPoint;
            if (session.IsRunning) return;
            if (!SessionLaunch.Consume(session) && Application.isEditor)
                session.StartHost(); // 에디터에서 마을 씬을 바로 재생할 때
        }

        void OnDestroy()
        {
            if (characterSelect != null) characterSelect.Dispose();
            if (Instance == this) Instance = null;
            var session = NetSession.Instance;
            if (session != null && session.SpawnPoint == (System.Func<int, Vector3>)SpawnPoint) session.SpawnPoint = null;
        }

        Vector3 SpawnPoint(int index)
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return transform.position;
            var t = spawnPoints[Mathf.Abs(index) % spawnPoints.Length];
            return t != null ? t.position : transform.position;
        }

        public Vector3 FirstSpawn => SpawnPoint(0);

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        // ---- 던전 ----

        void OnSpotUsed(HubSpot spot)
        {
            // 테스트 기획 9장: 해금 장소는 영구 강화, 상점 장소는 선택지 해금, 게시판은 맵·승천과 도감 (임시 화면)
            // 12/8 SH ⑨: 포털은 먼저 캐릭터 선택 창을 열고, "이 캐릭터로"를 누르면 출발한다.
            if (spot.SpotKind == HubSpot.Kind.Portal) OpenCharacterSelect();
            else if (spot.SpotKind == HubSpot.Kind.Unlock) MetaView.Open(MetaView.Tab.Upgrades);
            else if (spot.SpotKind == HubSpot.Kind.Shop) MetaView.Open(MetaView.Tab.Unlocks);
            else if (spot.SpotKind == HubSpot.Kind.Board) MetaView.Open(MetaView.Tab.Maps);
            else if (!string.IsNullOrEmpty(spot.NotReadyMessage)) Say(spot.NotReadyMessage);
        }

        void OpenCharacterSelect()
        {
            if (!IsServer)
            {
                Say("출발은 방장이 정한다.");
                return;
            }
            var run = RunDirector.Instance;
            if (run != null && run.CurrentPhase != RunDirector.Phase.Idle) return;
            characterSelect.Open();
        }

        void StartDungeons()
        {
            if (!IsServer)
            {
                Say("출발은 방장이 정한다.");
                return;
            }
            var run = RunDirector.Instance;
            if (run == null)
            {
                if (runDirectorPrefab == null)
                {
                    Say("판 진행 프리팹이 연결되지 않았다.");
                    return;
                }
                run = Instantiate(runDirectorPrefab);
                run.NetworkObject.Spawn(true);
            }
            if (run.CurrentPhase != RunDirector.Phase.Idle) return;
            run.SetOrigin(dungeonOrigin);
            run.StartRun();
        }

        /// <summary>테스트 기획: 맵 하나를 깨면 다음 맵으로 이어지고, 블랙홀까지 깨야 마을로 돌아온다.</summary>
        void OnRunCleared(RunDirector run)
        {
            if (IsServer) Invoke(nameof(EndRun), returnAfterClear);
        }

        void OnAllDown()
        {
            var run = RunDirector.Instance;
            if (IsServer && run != null && run.CurrentPhase != RunDirector.Phase.Idle) Invoke(nameof(EndRun), returnAfterWipe);
        }

        void EndRun()
        {
            var run = RunDirector.Instance;
            if (run != null && run.CurrentPhase != RunDirector.Phase.Idle) run.EndRun();
        }

        /// <summary>
        /// 판이 끝나면 (모든 PC) 내 캐릭터를 마을 시작 자리로 옮긴다. 방장은 모두를 처음 상태로 되돌린다.
        /// 12/8 NK: "클리어하고 나오면 인벤토리 아이템·아이템 효과·진화 단계가 그대로 남아 있다 → 마을에 오면 기본 상태로 초기화".
        /// 예전에는 체력만 채웠다. 이제 1단 형태, 인벤토리(궤도·보관함·소모품·진화로 키운 축), 아이템·시너지 효과, 판 재화까지 비운다.
        /// </summary>
        void OnRunEnded(RunDirector run)
        {
            AstralKin.Shop.RunCurrency.ResetRun();
            var me = PlayerNetwork.LocalPlayer;
            if (me != null)
            {
                int index = 0;
                foreach (var p in PlayerNetwork.All)
                    if (p != me && p.OwnerClientId < me.OwnerClientId) index++;
                RunDirector.TeleportLocal(SpawnPoint(index));
            }
            if (!IsServer) return;
            var session = NetSession.Instance;
            if (session != null) session.SpawnPoint = SpawnPoint;
            foreach (var p in PlayerNetwork.All) p.ServerResetFull(true);
            Say("마을로 돌아왔다.");
        }

        /// <summary>
        /// 마을에서는 내 체력을 늘 가득 채운다. 별빛 나무의 최대 체력 강화가 캐릭터가 생긴 뒤에 붙어서,
        /// 처음 들어오면 100/105처럼 덜 찬 채로 보이던 것을 고친다 (마을에서는 다칠 일이 없다).
        /// </summary>
        static void KeepFullHealthInVillage(PlayerMotor motor)
        {
            if (motor == null) return;
            var run = RunDirector.Instance;
            if (run != null && run.CurrentPhase != RunDirector.Phase.Idle) return;
            var health = motor.GetComponent<PlayerHealth>();
            if (health == null || health.IsDown || health.Health >= health.MaxHealth) return;
            health.Heal(health.MaxHealth - health.Health);
        }

        // ---- 안내 글 ----

        void BuildUi()
        {
            kit = new MenuKit();
            var go = new GameObject("HubUI");
            go.transform.SetParent(transform, false);
            var root = MenuKit.MakeCanvas(go, 90, out scaler);
            // 12/8 SH 금빛 장식: [F] = 금빛 키 + 테두리 글자, 알림 = 금테 알림판 (HUD 알림과 같은 판)
            promptRoot = kit.Rect(root, "Prompt", new Vector2(0, 40), new Vector2(0, 12));
            promptKey = kit.Key(promptRoot, "Key", Vector2.zero, "F");
            prompt = kit.OutlinedLabel(promptRoot, "Text", new Vector2(17, 0), new Vector2(0, 12), "", TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Yellow);
            promptRoot.gameObject.SetActive(false);
            messageBack = kit.Toast(root, "MessageBack", new Vector2((MenuKit.RefWidth - 200) / 2f, 56), new Vector2(200, 22));
            message = kit.Label(messageBack.transform, "Message", new Vector2(14, 5), new Vector2(172, 12), "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.Yellow);
            messageBack.gameObject.SetActive(false);
            characterSelect = new CharacterSelectView(kit, root, StartDungeons);
        }

        /// <summary>화면 아래에 잠깐 글을 띄운다.</summary>
        public void Say(string text, float seconds = 3f)
        {
            message.text = text;
            // 글 길이에 맞춰 판 크기를 정한다. 너무 길면 340px에서 줄을 바꾼다
            const float maxInner = 312f;
            message.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = Mathf.Min(MenuKit.TextWidth(message), maxInner);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            message.rectTransform.sizeDelta = new Vector2(w + 2, 12);
            float h = Mathf.Max(12f, Mathf.Ceil(message.preferredHeight));
            message.rectTransform.sizeDelta = new Vector2(w + 2, h);
            var back = messageBack.rectTransform;
            back.sizeDelta = new Vector2(Mathf.Round(w + 30), h + 10);
            back.anchoredPosition = new Vector2(Mathf.Round((MenuKit.RefWidth - back.sizeDelta.x) / 2f), 56);
            message.rectTransform.anchoredPosition = new Vector2(14, 5);
            messageBack.gameObject.SetActive(true);
            messageUntil = Time.unscaledTime + seconds;
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            characterSelect.Tick();
            if (messageBack.gameObject.activeSelf && Time.unscaledTime > messageUntil) messageBack.gameObject.SetActive(false);

            var motor = PlayerMotor.Local;
            current = motor != null && Rooms.Room.Current == null ? HubSpot.Nearest(motor.transform.position) : null;
            KeepFullHealthInVillage(motor);
            bool canUse = current != null && motor.InputEnabled && !PauseMenu.IsOpen;
            var show = canUse ? current : null;
            if (show != promptFor)
            {
                promptFor = show;
                promptRoot.gameObject.SetActive(show != null);
                if (show != null)
                {
                    prompt.text = show.Title;
                    // 12/9: 상호작용 키는 옵션에서 바꿀 수 있어서 보일 때마다 키 글자를 다시 쓴다
                    float keyW = MenuKit.SetKeyText(promptKey, KeyBindings.ShortName(KeyBindings.GameAction.Interact));
                    prompt.rectTransform.anchoredPosition = new Vector2(keyW + 4, 0);
                    float w = keyW + 4 + MenuKit.TextWidth(prompt);
                    promptRoot.anchoredPosition = new Vector2(Mathf.Round((MenuKit.RefWidth - w) / 2f), 40);
                }
            }

            if (canUse && KeyBindings.Pressed(KeyBindings.GameAction.Interact)) current.Use(this);
        }
    }
}
