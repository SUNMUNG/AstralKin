using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 실제 플레이 흐름(타이틀 → 마을 → 던전, 멀티 시험용)에서도 시험 씬(RunTest_TEMP)과 같은 별의 아이를 쓴다.
    /// - 별의 아이 1단 플레이어는 맨손 그림 묶음을 쓴다 (모든 플레이어).
    /// - 모든 플레이어에 별자리 검 기본 공격·강공격, Q 몸동작, Q·R·E 이펙트, 구르기 이펙트, 쓰러짐 '별 남기기'를 붙인다.
    ///   다른 사람의 플레이어는 받은 동작 신호(PlayRemoteAction, PlayCastVisual)로 같은 그림을 그리고, 옵션 '다른 사람 이펙트'를 따른다.
    /// - 시험 씬에서 확인한 조작감 옵션(입력 기억, 뒷동작 끊기, 구르기 0.3초, 내 쪽만 멈추는 히트스톱, 이동 반응)을 켠다.
    /// RunTest_TEMP.ApplyFormArt_TEMP / ApplyControlFeel_TEMP와 같은 일을 한다 (그 씬에서는 RunTest_TEMP가 하므로 이 코드는 쉰다).
    /// 그림 묶음은 Resources/PlayKitRefs_TEMP.asset에서 읽는다. 최종 그림·코드가 플레이어 프리팹에 들어가면 이 폴더째 지운다.
    /// 알려진 한계 (TEMP): 다른 PC에서는 강공격 모으는 빛, 기본 공격·강공격 명중 그림, 1·2타가 적에게 남기는 별이 안 보인다 (그 신호를 보내지 않는다).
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
        Hud hud;
        float nextHudLook;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var refs = Resources.Load<PlayKitRefs_TEMP>("PlayKitRefs_TEMP");
            if (refs == null || refs.emptyHandSet == null) return;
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
            hud = null;
            nextHudLook = 0f;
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
            ApplyFormArt();
            ApplyControlFeel();
            ApplyHudIcons();
        }

        // HUD Q·E·R 칸에 별의 아이 스킬 아이콘을 넣는다. HUD를 못 찾으면 1초마다 다시 찾는다.
        void ApplyHudIcons()
        {
            if (hud == null)
            {
                if (Time.unscaledTime < nextHudLook) return;
                nextHudLook = Time.unscaledTime + 1f;
                hud = FindAnyObjectByType<Hud>();
                if (hud == null) return;
            }
            hud.SetSkillIcons(refs.iconQ, refs.iconE, refs.iconR);
        }

        void ApplyFormArt()
        {
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                var form = p.Form != null ? p.Form.Current : null;
                var animator = p.GetComponentInChildren<DirectionalSpriteAnimator>();
                if (form == null || form.animSet == null || animator == null) continue;
                var baseSet = refs.emptyHandSet != null && form.animSet == refs.emptyHandFrom ? refs.emptyHandSet : form.animSet;
                // 새 판 시작이나 형태 시작이 그림 묶음을 원래 묶음으로 되돌리면 다시 맨손 묶음으로 바꾼다.
                if (baseSet != form.animSet && animator.AnimSet == form.animSet) animator.AnimSet = baseSet;
                if (applied.Contains(p)) continue;
                if (animator.AnimSet != baseSet) animator.AnimSet = baseSet;

                bool emptyHand = refs.emptyHandSet != null && baseSet == refs.emptyHandSet;
                bool swordFx = p.GetComponent<StarChildSwordFx_TEMP>() != null;
                // 별자리 검·스킬 이펙트·Q 몸동작·구르기 이펙트는 다른 사람의 플레이어에도 붙인다 (받은 동작 신호로 같은 그림을 그린다).
                // 다른 사람 것은 옵션 '다른 사람 이펙트'(전부/줄임/끔)를 따른다.
                if (!swordFx && emptyHand && p.Motor != null && p.Combat != null)
                {
                    var fx = p.gameObject.AddComponent<StarChildSwordFx_TEMP>();
                    swordFx = fx.Init(p.Motor, p.Combat, animator, baseSet);
                    if (!swordFx) Destroy(fx);
                    else if (p.GetComponent<StarChildSkillFx_TEMP>() == null)
                        p.gameObject.AddComponent<StarChildSkillFx_TEMP>().Init(p.Motor, p.Combat, animator, baseSet, fx);
                }
                if (emptyHand && p.Health != null && p.GetComponent<StarChildDownFx_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildDownFx_TEMP>().Init(p.Health, animator, baseSet);
                if (!swordFx && p.IsOwner && refs.comboHit2 != null && p.GetComponent<StarChildCombo_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildCombo_TEMP>().Init(p.Motor, animator, baseSet, refs.comboHit2, refs.comboHit3);
                if (refs.skillQSets != null && refs.skillQSets.Length > 0 && p.GetComponent<StarChildSkillQ_TEMP>() == null)
                    p.gameObject.AddComponent<StarChildSkillQ_TEMP>().Init(p.Motor, animator, refs.skillQSets, baseSet, refs.comboHit2, refs.comboHit3);
                // 공격 간격과 구르기 시간은 NK 설정 에셋을 건드리지 않고 복사본만 바꾼다 (진화하면 원래 수치로 돌아간다).
                if (p.IsOwner && (refs.attackInterval > 0f || refs.dashDuration > 0f) && p.Motor != null && p.Motor.Config != null)
                {
                    var cfg = Instantiate(p.Motor.Config);
                    if (refs.attackInterval > 0f) cfg.attackInterval = refs.attackInterval;
                    if (refs.dashDuration > 0f) cfg.dashDuration = refs.dashDuration;
                    p.Motor.SetConfig(cfg);
                }
                if (p.IsOwner && p.Motor != null)
                {
                    var motor = p.Motor;
                    // 구르기 그림을 대시 시간에 딱 맞춰 다시 튼다 (마지막 장이 잘리지 않게).
                    motor.ActionPlayed += (action, dir, length) =>
                    {
                        if (action == PlayerAction.Dash && motor.Config != null && motor.Animator != null)
                            motor.Animator.Play(PlayerAction.Dash, dir, true, motor.Config.dashDuration);
                    };
                }
                if (p.Motor != null && p.GetComponent<RollFx_TEMP>() == null) p.gameObject.AddComponent<RollFx_TEMP>().Init(p.Motor, animator);
                applied.Add(p);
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
            if (baseFixedStep > 0f) Time.fixedDeltaTime = baseFixedStep;
        }
    }
}
