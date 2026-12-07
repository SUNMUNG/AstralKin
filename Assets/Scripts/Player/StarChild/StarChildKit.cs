using AstralKin.GameUI;
using AstralKin.Vfx;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Player.StarChild
{
    /// <summary>
    /// 별의 아이 플레이어 프리팹(StarChild_Melee)에 붙어, 1단 확정 그림·이펙트 컴포넌트를 연결한다.
    /// - 별자리 검 기본 공격·강공격·E 회복(StarChildSwordFx), Q·R·E 이펙트(StarChildSkillFx), 쓰러짐 '별 남기기'(StarChildDownFx), 구르기 이펙트(RollFx).
    ///   모든 플레이어에 붙는다. 다른 사람의 플레이어는 받은 동작 신호로 같은 그림을 그리고 옵션 '다른 사람 이펙트'를 따른다.
    /// - 진화 형태의 이펙트 색: 형태(CharacterForm.effectRamp)가 바뀔 때마다 이펙트 색을 바꾼다. 비어 있으면 1단 색.
    /// - 내 플레이어: 구르기 그림을 대시 시간에 딱 맞춰 다시 틀고, HUD Q·E·R 칸에 스킬 아이콘을 넣는다.
    /// 네트워크 역할(내 것인지)이 정해진 뒤에 붙여야 해서, 스폰된 다음 첫 Update에서 한 번 연결한다.
    /// </summary>
    public class StarChildKit : MonoBehaviour
    {
        [SerializeField] StarChildArt art;

        PlayerNetwork player;
        PlayerMotor motor;
        PlayerForm form;
        DirectionalSpriteAnimator animator;
        StarChildSwordFx sword;
        StarChildSkillFx skill;
        RollFx roll;
        FxRecolor recolor;
        bool ready;
        Hud hud;
        float nextHudLook;

        public StarChildArt Art => art;

        void Awake()
        {
            player = GetComponent<PlayerNetwork>();
            motor = GetComponent<PlayerMotor>();
            form = GetComponent<PlayerForm>();
            animator = GetComponentInChildren<DirectionalSpriteAnimator>();
        }

        void Update()
        {
            if (!ready)
            {
                if (!CanSetUp()) return;
                SetUp();
            }
            if (ready && motor != null && !motor.IsRemote) ApplyHudIcons();
        }

        bool CanSetUp()
        {
            if (art == null || art.bodySet == null || motor == null || animator == null) return false;
            if (player != null && player.IsSpawned) return true;
            // 네트워크 없이 놓인 플레이어(에디터에서 프리팹만 끌어다 놓은 경우)도 그림은 보이게 한다.
            var nm = NetworkManager.Singleton;
            return nm == null || !nm.IsListening;
        }

        void SetUp()
        {
            ready = true;
            var combat = GetComponent<PlayerCombat>();
            var health = GetComponent<PlayerHealth>();
            if (combat != null)
            {
                sword = gameObject.AddComponent<StarChildSwordFx>();
                if (!sword.Init(motor, combat, animator, art)) { Destroy(sword); sword = null; }
                skill = gameObject.AddComponent<StarChildSkillFx>();
                skill.Init(motor, combat, animator, art, sword);
            }
            if (health != null) gameObject.AddComponent<StarChildDownFx>().Init(health, animator, art);
            roll = gameObject.AddComponent<RollFx>();
            roll.Init(motor, animator, art.rollFillShader);

            // 구르기 그림을 대시 시간에 딱 맞춰 다시 튼다. 원래 코드는 '대시 시간 + 0.1초'로 틀어서, 대시가 끝나 대기·달리기로 바뀔 때 마지막 장(일어서기)이 잘렸다.
            motor.ActionPlayed += OnActionPlayed;

            if (form != null) form.FormChanged += OnFormChanged;
            ApplyRecolor(form != null ? form.Current : null);
        }

        void OnDestroy()
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
            if (form != null) form.FormChanged -= OnFormChanged;
            recolor?.Release();
        }

        void OnActionPlayed(PlayerAction action, Vector2 dir, float length)
        {
            if (action == PlayerAction.Dash && !motor.IsRemote && motor.Config != null && motor.Animator != null)
                motor.Animator.Play(PlayerAction.Dash, dir, true, motor.Config.dashDuration);
        }

        void OnFormChanged(CharacterForm previous, CharacterForm next) => ApplyRecolor(next);

        void ApplyRecolor(CharacterForm f)
        {
            var ramp = f != null ? f.effectRamp : null;
            if (recolor != null && FxRecolor.Same(recolor, ramp)) return;
            if (recolor == null && (ramp == null || ramp.Length == 0)) return;
            var old = recolor;
            recolor = FxRecolor.From(ramp);
            if (sword != null) sword.SetRecolor(recolor);
            if (skill != null) skill.SetRecolor(recolor);
            if (roll != null) roll.SetRecolor(recolor);
            old?.Release();
        }

        // HUD Q·E·R 칸에 별의 아이 스킬 아이콘을 넣는다. HUD를 못 찾으면 1초마다 다시 찾는다 (씬이 바뀌면 HUD도 새로 생긴다).
        void ApplyHudIcons()
        {
            if (hud == null)
            {
                if (Time.unscaledTime < nextHudLook) return;
                nextHudLook = Time.unscaledTime + 1f;
                hud = FindAnyObjectByType<Hud>();
                if (hud == null) return;
            }
            hud.SetSkillIcons(art.iconQ, art.iconE, art.iconR);
        }
    }
}
