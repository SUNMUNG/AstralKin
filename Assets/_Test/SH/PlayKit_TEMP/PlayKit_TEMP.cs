using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 실제 플레이 흐름(타이틀 → 마을 → 던전, 멀티 시험용)에서 시험 씬(RunTest_TEMP)과 같은 조작감과 공격·구르기 시간을 쓴다.
    /// - 시험 씬에서 확인한 조작감 옵션(입력 기억, 뒷동작 끊기, 구르기 0.3초, 내 쪽만 멈추는 히트스톱, 이동 반응)을 켠다.
    /// - 내 플레이어의 수치 복사본에서 공격 간격·대시 시간을 바꾼다 (원본 수치 에셋은 그대로).
    /// - L: 화면 생동감 1~4번(ScreenJuice: 하얀 피격 번쩍, 발광 부분만 블룸, 타격 빛, 픽셀 입자)을 켜고 끈다. 비교용.
    /// - O: 손맛 묶음(GameFeel, 12/10)을 켜고 끈다. 비교용.
    /// - P: 공격 가시성 1~3번(AttackReadability: 판정 크기 휘두르기 그림, 작은 베기 불꽃, 조준 바늘 + 별 커서)을 켜고 끈다. 비교용.
    /// 별의 아이 그림과 이펙트는 이제 플레이어 프리팹(StarChildKit)이 붙인다. 이 파일은 조작감이 정식으로 정해지면 지운다.
    /// 수치는 Resources/PlayKitRefs_TEMP.asset에서 읽는다. RunTest_TEMP가 있는 씬에서는 그쪽이 같은 일을 하므로 쉰다.
    /// </summary>
    public class PlayKit_TEMP : MonoBehaviour
    {
        static PlayKit_TEMP instance;

        PlayKitRefs_TEMP refs;
        bool sceneHasRunTest;
        readonly HashSet<PlayerNetwork> applied = new HashSet<PlayerNetwork>();
        PlayerConfig feelCfg;
        float baseDash, baseInvulnerable, baseSpeed;
        float baseFixedStep = -1f;
        bool settingsApplied;
        float knockbackScale = -1f;
        float knockbackLabelUntil;
        float juiceLabelUntil;
        float feelLabelUntil;
        float readLabelUntil;
        GUIStyle labelStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var refs = Resources.Load<PlayKitRefs_TEMP>("PlayKitRefs_TEMP");
            if (refs == null) return;
            var go = new GameObject("PlayKit_TEMP");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlayKit_TEMP>();
            instance.refs = refs;
        }

        void OnEnable()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
            CheckScene();
        }

        void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            RestoreSettings();
        }

        void OnSceneChanged(Scene from, Scene to) => CheckScene();

        void CheckScene()
        {
            applied.Clear();
            feelCfg = null;
            // 시험 씬은 RunTest_TEMP가 같은 일을 한다. 겹치지 않게 쉰다 (그 씬이 씬 전체 설정을 직접 바꾸고 되돌린다).
            sceneHasRunTest = FindAnyObjectByType<RunTest_TEMP>() != null;
            if (sceneHasRunTest) RestoreSettings();
        }

        void Update()
        {
            if (refs == null || sceneHasRunTest) return;
            if (PlayerNetwork.All.Count == 0)
            {
                // 타이틀처럼 플레이어가 없는 곳에서는 씬 전체 설정을 원래대로 둔다.
                RestoreSettings();
                return;
            }
            ApplyConfig();
            ApplyControlFeel();
            ApplyKnockback();
            ApplyJuiceToggle();
            ApplyFeelToggle();
            ApplyReadabilityToggle();
        }

        // TEMP: O로 손맛 묶음(GameFeel: 몹 피격 반응, 마무리 연출, 3타·치명타, 찌그러짐·기울기, 발 먼지, 공격 예고, 화면 밀림, 등장 연출, 재화 튀어나오기, 조준 카메라, 체력바)을 켜고 끈다. 비교용.
        void ApplyFeelToggle()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.oKey.wasPressedThisFrame) return;
            AstralKin.Vfx.GameFeel.Enabled = !AstralKin.Vfx.GameFeel.Enabled;
            feelLabelUntil = Time.unscaledTime + 2f;
        }

        // TEMP: P로 공격 가시성 1~3번을 켜고 끈다 (예전 얇은 궤적·큰 별·OS 커서와 비교용).
        void ApplyReadabilityToggle()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.pKey.wasPressedThisFrame) return;
            AstralKin.Vfx.AttackReadability.Enabled = !AstralKin.Vfx.AttackReadability.Enabled;
            readLabelUntil = Time.unscaledTime + 2f;
        }

        // TEMP: L로 화면 생동감 1~4번을 켜고 끈다 (이 PR 전 화면과 비교용).
        void ApplyJuiceToggle()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.lKey.wasPressedThisFrame) return;
            AstralKin.Vfx.ScreenJuice.Enabled = !AstralKin.Vfx.ScreenJuice.Enabled;
            juiceLabelUntil = Time.unscaledTime + 2f;
        }

        // TEMP: 적 넉백 배율. K로 1 → 0.35(아주 살짝) → 0(없음)을 돌리고, 바꾸면 화면 위에 잠깐 글자로 알린다.
        void ApplyKnockback()
        {
            if (knockbackScale < 0f) knockbackScale = refs.knockbackScale;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.kKey.wasPressedThisFrame)
            {
                knockbackScale = RunTest_TEMP.NextKnockbackStep_TEMP(knockbackScale);
                knockbackLabelUntil = Time.unscaledTime + 2f;
            }
            AstralKin.Enemies.Enemy.KnockbackScale_TEMP = knockbackScale;
        }

        void OnGUI()
        {
            if (sceneHasRunTest) return;
            bool kb = Time.unscaledTime < knockbackLabelUntil, juice = Time.unscaledTime < juiceLabelUntil, feel = Time.unscaledTime < feelLabelUntil, read = Time.unscaledTime < readLabelUntil;
            if (!kb && !juice && !feel && !read) return;
            labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            if (kb) GUI.Label(new Rect(0f, 40f, Screen.width, 24f), "[K] 적 넉백 (TEMP): " + RunTest_TEMP.KnockbackName_TEMP(knockbackScale), labelStyle);
            if (juice) GUI.Label(new Rect(0f, 64f, Screen.width, 24f), "[L] 화면 생동감 1~4번 (TEMP): " + (AstralKin.Vfx.ScreenJuice.Enabled ? "켬" : "끔 (예전 화면)"), labelStyle);
            if (feel) GUI.Label(new Rect(0f, 88f, Screen.width, 24f), "[O] 손맛 묶음 (TEMP): " + (AstralKin.Vfx.GameFeel.Enabled ? "켬" : "끔 (예전 화면)"), labelStyle);
            if (read) GUI.Label(new Rect(0f, 112f, Screen.width, 24f), "[P] 공격 가시성 1~3번 (TEMP): " + (AstralKin.Vfx.AttackReadability.Enabled ? "켬" : "끔 (예전 궤적)"), labelStyle);
        }

        // 공격 간격과 구르기 시간은 NK 설정 에셋을 건드리지 않고 복사본만 바꾼다 (진화하면 원래 수치로 돌아간다).
        void ApplyConfig()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || applied.Contains(p) || !p.IsSpawned) continue;
                applied.Add(p);
                if (p.IsOwner && (refs.attackInterval > 0f || refs.dashDuration > 0f) && p.Motor != null && p.Motor.Config != null)
                {
                    var cfg = Instantiate(p.Motor.Config);
                    if (refs.attackInterval > 0f) cfg.attackInterval = refs.attackInterval;
                    if (refs.dashDuration > 0f) cfg.dashDuration = refs.dashDuration;
                    p.Motor.SetConfig(cfg);
                }
            }
            applied.RemoveWhere(x => x == null);
        }

        void ApplyControlFeel()
        {
            if (!settingsApplied)
            {
                settingsApplied = true;
                AstralKin.Combat.HitStop.LocalOnly_TEMP = refs.localHitStop;
                AstralKin.Combat.HitStop.ShakeMin_TEMP = refs.hitShakeMin;
                if (baseFixedStep < 0f) baseFixedStep = Time.fixedDeltaTime;
                if (refs.moveResponse && refs.responseFixedStep > 0f) Time.fixedDeltaTime = refs.responseFixedStep;
            }

            var motor = PlayerMotor.Local;
            if (motor == null) return;
            motor.MoveAttackFix_TEMP = refs.moveAttackFix;
            motor.ControlFeel_TEMP = refs.controlFeel;
            motor.SkillMoveMul_TEMP = refs.moveResponse ? refs.responseSkillMoveMul : 0f;
            var cfg = motor.Config;
            if (cfg == null || !cfg.name.EndsWith("(Clone)")) return; // 원본 수치 에셋은 건드리지 않는다
            if (cfg == feelCfg) return;
            feelCfg = cfg;
            baseDash = cfg.dashDuration;
            baseInvulnerable = cfg.dashInvulnerable;
            baseSpeed = cfg.moveSpeed;
            cfg.moveSpeed = refs.moveResponse ? baseSpeed * refs.responseSpeedMul : baseSpeed;
            cfg.dashDuration = refs.controlFeel ? refs.feelDashDuration : baseDash;
            cfg.dashInvulnerable = refs.controlFeel ? refs.feelDashInvulnerable : baseInvulnerable;
        }

        void RestoreSettings()
        {
            if (!settingsApplied) return;
            settingsApplied = false;
            AstralKin.Combat.HitStop.LocalOnly_TEMP = false;
            AstralKin.Combat.HitStop.ShakeMin_TEMP = 0f;
            AstralKin.Enemies.Enemy.KnockbackScale_TEMP = 1f;
            if (baseFixedStep > 0f) Time.fixedDeltaTime = baseFixedStep;
        }
    }
}
