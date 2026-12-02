using AstralKin.GameUI;
using AstralKin.Net;
using AstralKin.Player;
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
    /// TEMP (NK 12/2): 출발 포털·해금·상점은 자리만 있다. 기능은 성현님 쪽(런 진행, 해금 화면, 영구 강화)이 생기면 HubSpot.Used에 연결한다.
    /// 조작 키 F는 기획에 없어서 임시로 정했다 (동료 일으키기와 같은 키지만 마을에서는 쓰러질 일이 없다).
    /// </summary>
    public class HubVillage : MonoBehaviour
    {
        public static HubVillage Instance { get; private set; }

        [Tooltip("플레이어가 처음 서는 자리 (들어온 순서대로)")]
        [SerializeField] Transform[] spawnPoints = new Transform[0];
        [Tooltip("카메라가 보여 줄 마을 범위 (월드 좌표)")]
        [SerializeField] Rect bounds = new Rect(-18, -10, 36, 20);

        public Rect Bounds => bounds;

        MenuKit kit;
        CanvasScaler scaler;
        Text prompt;
        Text message;
        Image messageBack;
        float messageUntil;
        HubSpot current;

        void Awake()
        {
            Instance = this;
            BuildUi();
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

        // ---- 안내 글 ----

        void BuildUi()
        {
            kit = new MenuKit();
            var go = new GameObject("HubUI");
            go.transform.SetParent(transform, false);
            var root = MenuKit.MakeCanvas(go, 90, out scaler);
            prompt = kit.Label(root, "Prompt", new Vector2(0, 40), new Vector2(MenuKit.RefWidth, 12), "", TextAnchor.MiddleCenter, 8, MenuKit.Gold);
            messageBack = kit.Skin(root, "MessageBack", new Vector2((MenuKit.RefWidth - 340) / 2f, 52), new Vector2(340, 44), kit.Art.window, MenuKit.Back);
            message = kit.Label(messageBack.transform, "Message", new Vector2(18, 0), new Vector2(304, 44), "", TextAnchor.MiddleCenter);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            messageBack.gameObject.SetActive(false);
        }

        /// <summary>화면 아래에 잠깐 글을 띄운다.</summary>
        public void Say(string text, float seconds = 3f)
        {
            message.text = text;
            messageBack.gameObject.SetActive(true);
            messageUntil = Time.unscaledTime + seconds;
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            if (messageBack.gameObject.activeSelf && Time.unscaledTime > messageUntil) messageBack.gameObject.SetActive(false);

            var motor = PlayerMotor.Local;
            current = motor != null ? HubSpot.Nearest(motor.transform.position) : null;
            bool canUse = current != null && motor.InputEnabled && !PauseMenu.IsOpen;
            prompt.text = canUse ? $"[F] {current.Title}" : "";

            var kb = Keyboard.current;
            if (canUse && kb != null && kb.fKey.wasPressedThisFrame) current.Use(this);
        }
    }
}
