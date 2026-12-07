using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Net;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 테스트 기획(이어진 방을 걸어서 도는 맵) 시험용. 메뉴·거점이 나오면 지운다.
    /// - 접속 전: 방 열기(혼자 하기 포함) / IP로 참가 버튼.
    /// - 방장이 방을 열면 RunDirector를 소환한다. 방장이 Enter를 누르면 1맵 시작 방부터 판을 시작한다 (진행 중이면 처음부터 다시).
    /// - 방을 깨면 문이 열리고, 문을 걸어서 지나 옆방으로 간다. 누가 새 방에 들어가면 3초 뒤 나머지도 옮겨진다.
    ///   보스 문은 모두 모여야 열린다. M을 누르고 있으면 큰 지도, F1은 치트 패널 (DevCheats).
    /// - 모두 쓰러지면 2초 뒤 판이 끝난다 (Q31: 방을 깨면 쓰러진 동료가 일어나고, 모두 쓰러지면 끝. 정산 화면은 아직 없음).
    /// 실행 인자(빌드 시험용): -shhost 방 열기, -shjoin 주소 참가, -shbot 자동 조종,
    /// -shstart N 방장이 N명이 모이면 자동으로 판 시작, -shfloor N 그 맵부터 시작 (6 = 블랙홀),
    /// -shopen 맵을 모두 연 것으로 보고 블랙홀까지 이어 감 (없으면 세이브에 열린 맵까지만), -shasc N 승천 N단계로 시작, -savename 이름 세이브 파일을 따로 씀,
    /// -shorbit 자리 효과·신화 아이템을 주고 보관함 아이템을 궤도에 알아서 넣으며 궤도 상태를 로그로 남김 (4단계 시험),
    /// -shgod 내 캐릭터 무적 (봇이 끝까지 가는지 볼 때), -shstart로 시작한 판은 모두 쓰러지면 3초 뒤 다시 시작,
    /// -shform N 판이 시작되면 첫 갈래로 N번 바로 진화, -shhidden 히든 모두 해금 + 진화의 돌 1개 (히든 진화 시험),
    /// -shlog 2초마다 상태와 방이 바뀔 때마다 로그, -shshot N N초마다 화면을 실행 파일 옆 Shots 폴더에 PNG로 저장.
    /// -shdashtest 8방향 대시를 하며 잔상 프레임을 PNG로 저장 (DashFxTest_TEMP), -shquit 다 찍으면 끄기.
    /// </summary>
    public class RunTest_TEMP : MonoBehaviour
    {
        [SerializeField] RunDirector directorPrefab;
        [Tooltip("TEMP: 별의 아이 기본 공격 2타·3타 그림 묶음 (StarChildCombo_TEMP가 쓴다).")]
        [SerializeField] CharacterAnimSet comboHit2_TEMP;
        [SerializeField] CharacterAnimSet comboHit3_TEMP;
        [Tooltip("TEMP: 별의 아이 Q 초승달 검기 그림 묶음 12장·8장·17장 (StarChildSkillQ_TEMP가 쓴다, 0 키로 바꾸기).")]
        [SerializeField] CharacterAnimSet[] skillQSets_TEMP;
        [Tooltip("TEMP: 이 그림 묶음(별의 아이 1단 기본)을 쓰는 플레이어는 대기 그림을 검 없는 맨손으로 바꾼 아래 묶음을 대신 쓴다.")]
        [SerializeField] CharacterAnimSet emptyHandFrom_TEMP;
        [SerializeField] CharacterAnimSet emptyHandSet_TEMP;
        [Tooltip("TEMP: 이 테스트 씬에서만 쓰는 기본 공격 간격(초). 0이면 NK 설정 그대로. 모션을 보기 쉽게 늦춘 임시값.")]
        [SerializeField] float attackIntervalOverride_TEMP = 0.5f;
        [Tooltip("TEMP: 이 테스트 씬에서만 쓰는 대시 시간(초). 0이면 NK 설정 그대로. 구르기 그림은 대시가 끝날 때 마지막 장에 닿게 맞춘다 (0.4면 구르기 0.4초). 미정이라 임시값.")]
        [SerializeField] float dashDurationOverride_TEMP = 0.4f;
        [Tooltip("TEMP: 대시 잔상(DashAfterimage)을 붙일지. 구르기와 안 어울려서 지금은 끔. 나중에 구르기용 이펙트를 만들거나 잔상을 다른 이펙트에 쓴다.")]
        [SerializeField] bool dashAfterimage_TEMP = false;
        [Tooltip("TEMP: 움직이며 공격할 때의 어색함 고침(PlayerMotor.MoveAttackFix_TEMP)을 이 테스트 씬에서만 켠다. 플레이 중 F6으로 켜고 끈다. 미정이라 임시.")]
        [SerializeField] bool moveAttackFix_TEMP = true;
        [Tooltip("TEMP: 조작감 옵션(PlayerMotor.ControlFeel_TEMP: 입력 기억, 뒷동작 끊기, 구르기 0.3초)을 이 테스트 씬에서만 켠다. 플레이 중 F3으로 켜고 끈다. 미정이라 임시.")]
        [SerializeField] bool controlFeel_TEMP = true;
        [Tooltip("TEMP(미정이라 임시값): 조작감 옵션이 켜져 있을 때의 구르기 시간과 무적 시간 (초).")]
        [SerializeField] float feelDashDuration_TEMP = 0.3f;
        [SerializeField] float feelDashInvulnerable_TEMP = 0.25f;
        PlayerConfig feelCfg_TEMP;
        float feelBaseDash_TEMP, feelBaseInvulnerable_TEMP, feelBaseSpeed_TEMP;
        [Tooltip("TEMP: 히트스톱이 게임 전체 대신 때린 쪽·맞은 쪽만 멈추게 한다 (HitStop.LocalOnly_TEMP). 이 테스트 씬에서만. 플레이 중 H로 켜고 끈다. 미정이라 임시.")]
        [SerializeField] bool localHitStop_TEMP = true;
        [Tooltip("TEMP: 근접 공격이 맞으면 맞은 대상의 그림이 적어도 이 시간(초) 동안 1px 떤다 (HitStop.ShakeMin_TEMP). 0이면 끔. 이 테스트 씬에서만. 미정이라 임시값.")]
        [SerializeField] float hitShakeMin_TEMP = 0.14f;
        [Tooltip("TEMP: 이동 반응 옵션 (물리 간격 0.01초, 스킬 중 이동 0.6배, 이동 속도 1.1배). 이 테스트 씬에서만. 플레이 중 J로 켜고 끈다. 미정이라 임시.")]
        [SerializeField] bool moveResponse_TEMP = true;
        [SerializeField] float responseFixedStep_TEMP = 0.01f;
        [SerializeField] float responseSkillMoveMul_TEMP = 0.6f;
        [SerializeField] float responseSpeedMul_TEMP = 1.1f;
        float baseFixedStep_TEMP = -1f;

        string joinAddress = "127.0.0.1";
        int autoStartPlayers;
        int startFloor = 1;
        float autoStartAt = -1f;
        bool god;
        int formSteps;
        bool hiddenTest;
        bool orbitTest;
        float orbitSeedAt = -1f;
        float nextOrbit;
        string lastOrbitLine = "";
        float shotEvery;
        float nextShot;
        int shotCount;
        bool autoStarted;
        bool logStatus;
        float nextLog;
        float allDownAt = -1f;
        int loggedFloor = -1, loggedRoom = -2;
        GUIStyle style;

        void Start()
        {
            var session = NetSession.Instance;
            var nm = NetworkManager.Singleton;
            if (nm != null) nm.OnServerStarted += SpawnDirector;
            // 방장 자신의 플레이어가 방이 생기기 전에 놓일 자리 (방은 (0,0)에 놓인다).
            if (session != null) session.SpawnPoint = i => new Vector3((i - 1.5f) * 1.5f, -2f, 0f);
            PlayerNetwork.AllPlayersDown += OnAllPlayersDown;
            RunDirector.RunStarted += OnRunStarted;

            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-shbot":
                        if (GetComponent<RunBot_TEMP>() == null) gameObject.AddComponent<RunBot_TEMP>();
                        AstralKin.GameUI.ChoiceView.AutoPick = true; // 진화·보상 고르기를 자동으로
                        AstralKin.GameUI.ShopView.AutoBot = true; // 상점에서 하나 사고 닫기
                        break;
                    case "-shbalance":
                        // TEMP: 수치 밸런스 시험 기록기 (12/7). -shbot과 같이 쓴다.
                        if (GetComponent<BalanceProbe_TEMP>() == null) gameObject.AddComponent<BalanceProbe_TEMP>();
                        break;
                    case "-shundying":
                        BalanceProbe_TEMP.Undying = true;
                        break;
                    case "-shbalquit":
                        BalanceProbe_TEMP.QuitOnEnd = true;
                        break;
                    case "-shform":
                        if (i + 1 < args.Length) int.TryParse(args[i + 1], out formSteps);
                        break;
                    case "-shhidden":
                        hiddenTest = true;
                        break;
                    case "-shgod":
                        god = true;
                        break;
                    case "-shorbit":
                        orbitTest = true;
                        break;
                    case "-shopen":
                        AstralKin.Meta.MetaSave.AllMapsOpenForTest = true;
                        break;
                    case "-shasc":
                        if (i + 1 < args.Length && int.TryParse(args[i + 1], out int asc)) AstralKin.Meta.MetaSave.AscensionForTest = asc;
                        break;
                    case "-shlog":
                        logStatus = true;
                        break;
                    case "-shstart":
                        if (i + 1 < args.Length) int.TryParse(args[i + 1], out autoStartPlayers);
                        break;
                    case "-shshot":
                        if (i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out shotEvery);
                        break;
                    case "-shfloor":
                        if (i + 1 < args.Length) int.TryParse(args[i + 1], out startFloor);
                        break;
                    case "-shhost":
                        session?.StartHost();
                        break;
                    case "-shdashtest":
                        if (GetComponent<DashFxTest_TEMP>() == null) gameObject.AddComponent<DashFxTest_TEMP>();
                        break;
                    case "-shquit":
                        var dashTest = GetComponent<DashFxTest_TEMP>();
                        if (dashTest == null) dashTest = gameObject.AddComponent<DashFxTest_TEMP>();
                        dashTest.QuitWhenDone = true;
                        break;
                    case "-shjoin":
                        if (i + 1 < args.Length) joinAddress = args[i + 1];
                        session?.StartClient(joinAddress);
                        break;
                }
            }
        }

        void OnDestroy()
        {
            // TEMP: 씬 전체에 걸어 둔 시험 설정을 되돌린다 (히트스톱 방식, 물리 간격).
            AstralKin.Combat.HitStop.LocalOnly_TEMP = false;
            AstralKin.Combat.HitStop.ShakeMin_TEMP = 0f;
            if (baseFixedStep_TEMP > 0f) Time.fixedDeltaTime = baseFixedStep_TEMP;
            var nm = NetworkManager.Singleton;
            if (nm != null) nm.OnServerStarted -= SpawnDirector;
            PlayerNetwork.AllPlayersDown -= OnAllPlayersDown;
            RunDirector.RunStarted -= OnRunStarted;
        }

        void OnRunStarted(RunDirector run)
        {
            if (formSteps > 0 || hiddenTest) StartCoroutine(SetupFormTest());
            if (orbitTest) orbitSeedAt = Time.time + 2f; // 인벤토리가 비워진 뒤에 준다
        }

        /// <summary>TEMP 시험: 판이 시작되면 내 캐릭터를 바로 진화시키고(-shform), 히든 해금과 진화의 돌을 준다(-shhidden).</summary>
        System.Collections.IEnumerator SetupFormTest()
        {
            yield return new WaitForSeconds(1.5f);
            var me = PlayerNetwork.LocalPlayer;
            var form = me != null ? me.Form : null;
            if (form == null || form.Current == null) yield break;
            for (int i = 0; i < formSteps && form.Current.next.Count > 0; i++)
            {
                form.Evolve(form.Current.next[0]);
                yield return new WaitForSeconds(0.2f);
            }
            Debug.Log($"[RunTest] 시험 진화: {form.Current.displayName} ({form.Current.tier}단)");
            if (!hiddenTest) yield break;
            HiddenUnlocks.UnlockAll(form.Character);
            var inv = PlayerInventory.Local;
            if (inv != null && inv.Database != null)
                foreach (var it in inv.Database.items)
                    if (it != null && it.kind == AstralKin.Inventory.ItemKind.EvolutionStone) { inv.Acquire(it); break; }
            Debug.Log($"[RunTest] 히든 시험: 모두 해금, 진화의 돌 {(inv != null ? inv.EvolutionStones : 0)}개");
        }

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void SpawnDirector()
        {
            if (directorPrefab == null) return;
            var director = Instantiate(directorPrefab);
            director.NetworkObject.Spawn(true);
            autoStarted = false;
        }

        // TEMP: 플레이어 프리팹은 시작할 때 NK의 48px TEMP 그림 묶음을 쓰고, 형태의 그림은 진화할 때만 적용된다.
        // 이 테스트 씬에서만 새로 생긴 플레이어에 현재 형태(1단)의 그림 묶음을 한 번 적용해 64px 그림을 바로 본다.
        // NK가 시작 시 형태 그림을 적용하게 바꾸면 지운다.
        readonly System.Collections.Generic.HashSet<PlayerNetwork> formArtApplied = new System.Collections.Generic.HashSet<PlayerNetwork>();

        void ApplyFormArt_TEMP()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                var form = p.Form != null ? p.Form.Current : null;
                var animator = p.GetComponentInChildren<DirectionalSpriteAnimator>();
                if (form == null || form.animSet == null || animator == null) continue;
                // TEMP: 별의 아이 1단이면 대기 그림이 맨손인 묶음을 쓴다 (EmptyHand_TEMP 폴더 참고).
                var baseSet = emptyHandSet_TEMP != null && form.animSet == emptyHandFrom_TEMP ? emptyHandSet_TEMP : form.animSet;
                // PlayerForm.Start()나 새 판 시작(ResetToBase)이 그림 묶음을 형태의 원래 묶음으로 되돌리면 다시 맨손 묶음으로 바꾼다.
                // 이게 없으면 플레이어가 생긴 프레임의 순서에 따라 맨손 묶음이 한 번 덮어씌워진 뒤 돌아오지 않아, 예전 검 든 그림만 보인다.
                if (baseSet != form.animSet && animator.AnimSet == form.animSet) animator.AnimSet = baseSet;
                if (formArtApplied.Contains(p)) continue;
                if (animator.AnimSet != baseSet) animator.AnimSet = baseSet;
                // TEMP: 맨손 별의 아이면 내 플레이어에 별자리 검 기본 공격 1~3타와 강공격을 연결한다 (StarSword_TEMP 폴더 참고).
                // 이게 붙으면 예전 콤보 그림(검을 든 몸) 연결은 쓰지 않는다.
                bool swordFx = p.GetComponent<StarChildSwordFx_TEMP>() != null;
                if (p.IsOwner && !swordFx && emptyHandSet_TEMP != null && baseSet == emptyHandSet_TEMP && p.Motor != null && p.Combat != null)
                {
                    var fx = p.gameObject.AddComponent<StarChildSwordFx_TEMP>();
                    swordFx = fx.Init(p.Motor, p.Combat, animator, baseSet);
                    if (!swordFx) Destroy(fx);
                    // TEMP: Q 초승달 검기와 R 검기 강화의 이펙트 그림 (SkillFx_TEMP 폴더 참고).
                    else if (p.GetComponent<StarChildSkillFx_TEMP>() == null)
                        p.gameObject.AddComponent<StarChildSkillFx_TEMP>().Init(p.Motor, p.Combat, animator, baseSet, fx);
                }
                // TEMP: 맨손 별의 아이면 쓰러짐 '별 남기기'와 부활 연출을 붙인다 (모든 플레이어, SkillFx_TEMP 폴더 참고).
                if (emptyHandSet_TEMP != null && baseSet == emptyHandSet_TEMP && p.Health != null && p.GetComponent<StarChildDownFx_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildDownFx_TEMP>().Init(p.Health, animator, baseSet);
                // TEMP: 내 플레이어에 1~3타 콤보 그림 연결 (Combo_TEMP 폴더 참고).
                if (!swordFx && p.IsOwner && comboHit2_TEMP != null && p.GetComponent<StarChildCombo_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildCombo_TEMP>().Init(p.Motor, animator, baseSet, comboHit2_TEMP, comboHit3_TEMP);
                // TEMP: 내 플레이어에 Q 초승달 검기 그림 연결 (SkillQ_TEMP 폴더 참고).
                if (p.IsOwner && skillQSets_TEMP != null && skillQSets_TEMP.Length > 0 && p.GetComponent<StarChildSkillQ_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildSkillQ_TEMP>().Init(p.Motor, animator, skillQSets_TEMP, baseSet, comboHit2_TEMP, comboHit3_TEMP);
                // TEMP: 공격 간격을 늦춰 모션을 보기 쉽게 하고, 대시 시간을 구르기 그림 길이에 맞춘다.
                // NK 설정 에셋은 건드리지 않고 복사본만 바꾼다 (진화하면 원래 수치로 돌아간다).
                if (p.IsOwner && (attackIntervalOverride_TEMP > 0f || dashDurationOverride_TEMP > 0f) && p.Motor != null && p.Motor.Config != null)
                {
                    var cfg = Instantiate(p.Motor.Config);
                    if (attackIntervalOverride_TEMP > 0f) cfg.attackInterval = attackIntervalOverride_TEMP;
                    if (dashDurationOverride_TEMP > 0f) cfg.dashDuration = dashDurationOverride_TEMP;
                    p.Motor.SetConfig(cfg);
                }
                // TEMP: NK 코드는 대시 그림을 '대시 시간+0.1초'로 늘리지만, 대시(밀려 움직이기)가 끝나면 바로 대기·달리기로 바뀌어
                // 구르기 마지막 장(일어서기)이 잘린다. 이 테스트 씬에서만 대시 그림을 대시 시간에 딱 맞춰 다시 튼다.
                if (p.IsOwner && p.Motor != null)
                {
                    var motor = p.Motor;
                    motor.ActionPlayed += (action, dir, length) =>
                    {
                        if (action == PlayerAction.Dash && motor.Config != null && motor.Animator != null)
                            motor.Animator.Play(PlayerAction.Dash, dir, true, motor.Config.dashDuration);
                    };
                    // TEMP: 구르기 시험 이펙트, 별가루 + 무적 테두리 (RollFx_TEMP 폴더 참고, F4로 끔/켬).
                    if (p.GetComponent<RollFx_TEMP>() == null) p.gameObject.AddComponent<RollFx_TEMP>().Init(motor, animator);
                }
                formArtApplied.Add(p);
            }
            formArtApplied.RemoveWhere(x => x == null);
        }

        // TEMP: 대시 잔상(SH 이펙트)을 플레이어에 붙인다. NK가 플레이어 프리팹에 DashAfterimage를 붙이면 지운다.
        // 대시가 맨손 구르기가 되면서 잔상이 구르는 공을 그대로 찍어 지저분해서, 지금은 끈다 (잔상 코드는 남겨 둠).
        void AttachDashAfterimage_TEMP()
        {
            if (!dashAfterimage_TEMP) return;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                var motor = p.GetComponent<PlayerMotor>();
                if (motor != null && motor.GetComponent<AstralKin.Vfx.DashAfterimage>() == null)
                    motor.gameObject.AddComponent<AstralKin.Vfx.DashAfterimage>();
            }
        }

        // TEMP: 조작감 옵션을 내 캐릭터에 적용한다. 켜면 입력 기억·뒷동작 끊기·구르기 속도 곡선(PlayerMotor, PlayerCombat)이 켜지고,
        // 구르기가 0.3초·무적 0.25초가 된다 (수치 복사본만 바꾼다. 끄면 이 씬의 원래 값 0.4초·원래 무적으로 돌아간다).
        void ApplyControlFeel_TEMP()
        {
            // 히트스톱 방식과 물리 간격은 씬 전체 설정이다. 이 씬을 나갈 때 OnDestroy에서 되돌린다.
            AstralKin.Combat.HitStop.LocalOnly_TEMP = localHitStop_TEMP;
            // TEMP(시험, 미정이라 임시값): 근접 공격이 맞으면 맞은 대상의 그림이 적어도 0.14초 떤다 (기본 공격의 타격감 보강).
            AstralKin.Combat.HitStop.ShakeMin_TEMP = hitShakeMin_TEMP;
            if (baseFixedStep_TEMP < 0f) baseFixedStep_TEMP = Time.fixedDeltaTime;
            float step = moveResponse_TEMP && responseFixedStep_TEMP > 0f ? responseFixedStep_TEMP : baseFixedStep_TEMP;
            if (!Mathf.Approximately(Time.fixedDeltaTime, step)) Time.fixedDeltaTime = step;

            var motor = PlayerMotor.Local;
            if (motor == null) return;
            motor.ControlFeel_TEMP = controlFeel_TEMP;
            motor.SkillMoveMul_TEMP = moveResponse_TEMP ? responseSkillMoveMul_TEMP : 0f;
            var cfg = motor.Config;
            if (cfg == null || !cfg.name.EndsWith("(Clone)")) return; // 원본 수치 에셋은 건드리지 않는다
            if (cfg != feelCfg_TEMP)
            {
                feelCfg_TEMP = cfg;
                feelBaseDash_TEMP = cfg.dashDuration;
                feelBaseInvulnerable_TEMP = cfg.dashInvulnerable;
                feelBaseSpeed_TEMP = cfg.moveSpeed;
            }
            cfg.moveSpeed = moveResponse_TEMP ? feelBaseSpeed_TEMP * responseSpeedMul_TEMP : feelBaseSpeed_TEMP;
            cfg.dashDuration = controlFeel_TEMP ? feelDashDuration_TEMP : feelBaseDash_TEMP;
            cfg.dashInvulnerable = controlFeel_TEMP ? feelDashInvulnerable_TEMP : feelBaseInvulnerable_TEMP;
        }

        // TEMP: NK 인벤토리를 바로 시험하려고 F7로 상자 아이템 3개를 내 플레이어에게 준다 (NK의 공개 API만 쓴다).
        void GiveTestItems_TEMP()
        {
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;
            for (int i = 0; i < 3; i++)
            {
                var item = inv.Database.Roll(DropSource.Chest);
                if (item != null) inv.Acquire(item);
            }
        }

        void Update()
        {
            ApplyFormArt_TEMP();
            AttachDashAfterimage_TEMP();
            var run = RunDirector.Instance;
            var kb = Keyboard.current;
            if (IsServer && run != null && kb != null && kb.enterKey.wasPressedThisFrame) run.StartRunAt(startFloor);
            if (kb != null && kb.f7Key.wasPressedThisFrame) GiveTestItems_TEMP();
            // TEMP: 움직이며 공격 고침을 내 캐릭터에만 켠다 (F6으로 켜고 끄며 느낌을 비교한다).
            if (kb != null && kb.f6Key.wasPressedThisFrame) moveAttackFix_TEMP = !moveAttackFix_TEMP;
            if (PlayerMotor.Local != null) PlayerMotor.Local.MoveAttackFix_TEMP = moveAttackFix_TEMP;
            // TEMP: 조작감 옵션을 내 캐릭터에만 켠다 (F3으로 켜고 끄며 느낌을 비교한다).
            if (kb != null && kb.f3Key.wasPressedThisFrame) controlFeel_TEMP = !controlFeel_TEMP;
            if (kb != null && kb.hKey.wasPressedThisFrame) localHitStop_TEMP = !localHitStop_TEMP;
            if (kb != null && kb.jKey.wasPressedThisFrame) moveResponse_TEMP = !moveResponse_TEMP;
            ApplyControlFeel_TEMP();
            if (god && PlayerMotor.Local != null) PlayerMotor.Local.AddInvulnerable(0.5f);

            if (IsServer && run != null && autoStartPlayers > 0 && !autoStarted && PlayerNetwork.All.Count >= autoStartPlayers)
            {
                autoStarted = true;
                autoStartAt = Time.time + 2f;
            }
            if (IsServer && run != null && autoStartAt > 0f && Time.time >= autoStartAt)
            {
                autoStartAt = -1f;
                run.StartRunAt(startFloor);
            }

            if (IsServer && allDownAt > 0f && Time.time - allDownAt > 2f)
            {
                allDownAt = -1f;
                if (run != null && run.CurrentPhase != RunDirector.Phase.Idle)
                {
                    Debug.Log($"[RunTest] 모두 쓰러짐: 판 끝 ({(run.IsBlackHole ? "블랙홀" : run.Floor + "맵")}, 가 본 방 {run.VisitedCount}, {RunDirector.FormatTime(run.RunElapsed)})");
                    run.EndRun();
                    if (autoStartPlayers > 0) autoStartAt = Time.time + 3f; // 자동 시험: 다시 시작
                }
                foreach (var p in PlayerNetwork.All) p.ServerResetFull();
            }

            OrbitTest_TEMP(run);

            if (logStatus && run != null && run.Layout != null && (run.Floor != loggedFloor || run.LocalRoomIndex != loggedRoom))
            {
                loggedFloor = run.Floor;
                loggedRoom = run.LocalRoomIndex;
                if (loggedRoom >= 0) LogRoom(run);
            }

            if (shotEvery > 0f && run != null && run.CurrentPhase != RunDirector.Phase.Idle && Time.time >= nextShot)
            {
                nextShot = Time.time + shotEvery;
                string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? ".", "Shots");
                System.IO.Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"shot_{shotCount++:000}.png"));
            }

            if (logStatus && Time.time >= nextLog)
            {
                nextLog = Time.time + 2f;
                Debug.Log("[RunTest] " + StatusLine());
            }
        }

        /// <summary>
        /// TEMP 시험(-shorbit): 판이 시작되면 자리 효과 아이템 4개와 신화 아이템 1개를 주고,
        /// 보관함의 궤도 아이템을 빈 칸에 알아서 넣는다 (신화는 핵에). 궤도가 바뀔 때마다 한 줄 남긴다.
        /// </summary>
        void OrbitTest_TEMP(RunDirector run)
        {
            if (!orbitTest || run == null || run.CurrentPhase == RunDirector.Phase.Idle || Time.time < nextOrbit) return;
            nextOrbit = Time.time + 1f;
            var inv = PlayerInventory.Local;
            if (inv == null || inv.Database == null) return;

            if (orbitSeedAt > 0f && Time.time >= orbitSeedAt)
            {
                orbitSeedAt = -1f;
                var position = new System.Collections.Generic.List<ItemData>();
                ItemData mythic = null;
                foreach (var it in inv.Database.items)
                {
                    if (it == null || !it.IsOrbitItem) continue;
                    if (it.IsPositionEffect) position.Add(it);
                    else if (it.CanAwaken && mythic == null) mythic = it;
                }
                for (int i = 0; i < 4 && position.Count > 0; i++)
                {
                    int pick = Random.Range(0, position.Count);
                    inv.Acquire(position[pick]);
                    position.RemoveAt(pick);
                }
                if (mythic != null) inv.Acquire(mythic);
                Debug.Log($"[RunTest] 궤도 시험: 자리 효과 아이템과 신화 아이템을 줌 (보관함 {inv.Stash.Count}개)");
            }

            for (int i = inv.Stash.Count - 1; i >= 0; i--)
            {
                var item = inv.Stash[i];
                if (item == null || !item.IsOrbitItem) continue;
                if (item.CanAwaken && inv.PlaceFromStash(i, OrbitRing.Core, 0)) continue;
                for (int tries = 0; tries < 40; tries++)
                    if (inv.PlaceFromStash(i, (OrbitRing)Random.Range(0, OrbitInventory.Rings), Random.Range(0, OrbitInventory.Spokes))) break;
            }

            int count = 0;
            foreach (var _ in inv.Orbit.ActiveItems()) count++;
            var fx = inv.GetComponent<ItemEffects>();
            string axes = "";
            for (int a = 0; a < OrbitInventory.Spokes; a++) axes += (a > 0 ? "/" : "") + inv.AxisPercent((OrbitAxis)a).ToString("0.#");
            string line = $"아이템 {count}개, 자리 효과 받는 칸 {inv.Orbit.BoostedCellCount}, 핵 깨어남 {(inv.Orbit.CoreAwakened ? "예" : "아니오")}, " +
                          $"행운 등급 +{(fx != null ? fx.LuckGradeUpPercent : 0f):0.#}%, 줄기 {axes}";
            if (line == lastOrbitLine) return;
            lastOrbitLine = line;
            Debug.Log("[RunTest] 궤도: " + line);
        }

        /// <summary>내가 있는 방이 바뀌면 한 줄 남긴다.</summary>
        static void LogRoom(RunDirector run)
        {
            var room = Room.Current;
            string node = run.CurrentNode != null ? FloorMap.NameOf(run.CurrentNode.Value) : "?";
            string roomName = room != null ? room.name.Replace("(Clone)", "").Trim() : "없음";
            int obstacles = room != null ? room.ObstaclesPx.Count : 0;
            int waves = room != null ? room.WaveCount : 0;
            var cell = run.LocalRoomIndex >= 0 && run.LocalRoomIndex < run.Layout.Rooms.Count ? run.Layout.Rooms[run.LocalRoomIndex] : null;
            string where = cell != null ? $" 격자 {cell.X},{cell.Y} 크기 {cell.W}x{cell.H}" : "";
            Debug.Log($"[RunTest] 방 이동: {roomName} ({FloorName(run)} {run.LocalRoomIndex}번 {node}{where}) 가 본 방 {run.VisitedCount}/{run.Layout.Rooms.Count}, 판 시간 {RunDirector.FormatTime(run.RunElapsed)}, 장애물 {obstacles}개, 웨이브 {waves}개");
        }

        static string FloorName(RunDirector run) => run.IsBlackHole ? "블랙홀" : run.Floor + "맵";

        void OnAllPlayersDown()
        {
            if (IsServer) allDownAt = Time.time;
        }

        static string StatusLine()
        {
            var nm = NetworkManager.Singleton;
            string role = nm == null || !nm.IsListening ? "OFFLINE" : nm.IsHost ? "HOST" : "CLIENT";
            string s = $"{role} 인원 {PlayerNetwork.All.Count}/{NetSession.MaxPlayers}  재화 {RunCurrency.Amount}";
            var run = RunDirector.Instance;
            if (run == null || run.Layout == null || run.CurrentPhase == RunDirector.Phase.Idle) return s + "  판 시작 전";
            string node = run.CurrentNode != null ? FloorMap.NameOf(run.CurrentNode.Value) : "?";
            s += $"  {FloorName(run)} {run.LocalRoomIndex}번 방({node}) 가 본 방 {run.VisitedCount}/{run.Layout.Rooms.Count}  {run.CurrentPhase}  {RunDirector.FormatTime(run.RunElapsed)}";
            var room = Room.Current;
            if (room != null)
            {
                s += room.CurrentState switch
                {
                    Room.State.Idle => "  준비",
                    Room.State.Fighting => $"  웨이브 {room.WaveIndex + 1}/{room.WaveCount} 남은 적 {room.AliveCount}",
                    _ => "  클리어"
                };
            }
            if (run.GatherKind != RunDirector.Gather.None)
                s += $"  {(run.GatherKind == RunDirector.Gather.BossDoor ? "보스 문" : "포털")} {run.AtDoorCount}/{run.NeededAtDoor}";
            return s;
        }

        /// <summary>TEMP: 시험 안내 글을 왼쪽 아래 Q·E·R 칸(게임 픽셀 기준 높이 약 46) 위로 올리는 화면 픽셀 값.
        /// 정수 배율로 그리고 남는 아래 검은 테두리 높이도 더한다 (1366×768은 2배 + 아래 24px).</summary>
        public static float GuiLift_TEMP
        {
            get
            {
                int scale = Mathf.Max(1, Mathf.Min(Screen.width / 640, Screen.height / 360));
                return 48f * scale + (Screen.height - 360 * scale) / 2f;
            }
        }

        void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            float y = 8f;
            var session = NetSession.Instance;
            if (session != null && !session.IsRunning)
            {
                Line(ref y, "접속 안 됨 (테스트 기획 맵 시험)");
                if (GUI.Button(new Rect(12f, y, 220f, 28f), "방 열기 (혼자 하기도 여기)")) session.StartHost();
                y += 34f;
                joinAddress = GUI.TextField(new Rect(12f, y, 140f, 24f), joinAddress);
                if (GUI.Button(new Rect(158f, y, 74f, 24f), "참가")) session.StartClient(joinAddress);
                y += 30f;
                if (!string.IsNullOrEmpty(session.LastDisconnectReason)) Line(ref y, "끊김: " + session.LastDisconnectReason);
                return;
            }
            y = Screen.height - 120f - GuiLift_TEMP;
            Line(ref y, "[H] 히트스톱 (TEMP): " + (localHitStop_TEMP ? "때린 쪽·맞은 쪽만 멈춤" : "게임 전체 멈춤 (예전 동작)"));
            Line(ref y, "[J] 이동 반응 (TEMP: 물리 0.01초, 스킬 중 이동 0.6배, 속도 1.1배): " + (moveResponse_TEMP ? "켬" : "끔 (예전 동작)"));
            Line(ref y, "[F3] 조작감 옵션 (TEMP: 입력 기억, 뒷동작 끊기, 구르기 0.3초): " + (controlFeel_TEMP ? "켬" : "끔 (예전 동작)"));
            Line(ref y, "[F6] 움직이며 공격 고침 (TEMP): " + (moveAttackFix_TEMP ? "켬" : "끔 (예전 동작)"));
            Line(ref y, StatusLine());
            Line(ref y, IsServer ? "[Enter] 판 시작 / 처음부터   [M] 큰 지도   [F1] 치트   [F7] 아이템 3개 (TEMP)" : "[M] 큰 지도   [F1] 치트   [F7] 아이템 3개 (TEMP)   판 시작은 방장이 합니다");
            // 12/7 HUD 시안 D: 오른쪽 아래는 Q·E·R 자리라 위 가운데로 옮겼다
            if (session != null && GUI.Button(new Rect(Screen.width / 2f - 40f, 4f, 80f, 24f), "나가기")) session.Leave();
        }

        void Line(ref float y, string text)
        {
            GUI.Label(new Rect(12f, y, 1200f, 22f), text, style);
            y += 18f;
        }
    }
}
