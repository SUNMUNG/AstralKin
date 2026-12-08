using System;
using System.Collections;
using AstralKin.Combat;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어의 현재 형태. 진화하면 형태를 바꾸고, 그 형태의 수치(PlayerConfig)·그림(AnimSet)을 플레이어에 적용한다.
    /// 캐릭터 크기와 조작은 그대로다.
    /// 멀티: 조종하는 사람이 진화하면 PlayerNetwork가 형태 번호를 보내고, 다른 PC에서는 ApplyFromNetwork로 같은 형태가 된다.
    /// </summary>
    public class PlayerForm : MonoBehaviour
    {
        [SerializeField] CharacterDefinition character;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [SerializeField] DirectionalSpriteAnimator animator;
        [SerializeField] HitFlash hitFlash;
        [SerializeField] SpriteRenderer sprite;
        [Tooltip("진화 연출 길이 (초). 기획: 2초 이내. 연출 그림이 있으면 그림 길이(1.25초)를 쓴다.")]
        [SerializeField] float evolveEffectTime = 0.8f;
        [Header("진화 연출 (후보 C 별자리 상승)")]
        [Tooltip("몸 뒤 그림 (Assets/Art/Effects/Evolve/fx_evolve_back). 비어 있으면 예전 임시 연출(깜빡임 + 고리)")]
        [SerializeField] Texture2D evolveBackSheet;
        [Tooltip("몸 앞 그림 (Assets/Art/Effects/Evolve/fx_evolve_front)")]
        [SerializeField] Texture2D evolveFrontSheet;
        [Tooltip("흰 실루엣용 셰이더 (AstralKin/RollFxFill). 빌드에 들어가도록 여기서 잡는다")]
        [SerializeField] Shader evolveFillShader;

        EvolveMomentFx evolveFx;
        Coroutine pendingLook;

        public CharacterDefinition Character => character;
        public CharacterForm Current { get; private set; }
        public int Tier => Current != null ? Current.tier : 1;
        public float EvolveEffectTime => HasEvolveArt ? EvolveMomentFx.Duration : evolveEffectTime;
        bool HasEvolveArt => evolveBackSheet != null && evolveFrontSheet != null && sprite != null;

        /// <summary>지금 열려 있는 가장 안쪽 궤도 (궤도 인벤토리가 5단계에서 이 값을 쓴다).</summary>
        public OrbitRing UnlockedOrbit => EvolutionRules.OrbitFor(Current);

        /// <summary>형태가 바뀌었을 때: (이전 형태, 새 형태).</summary>
        public event Action<CharacterForm, CharacterForm> FormChanged;
        /// <summary>진화로 새 궤도가 열렸을 때.</summary>
        public event Action<OrbitRing> OrbitUnlocked;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (animator == null) animator = GetComponentInChildren<DirectionalSpriteAnimator>();
            if (hitFlash == null) hitFlash = GetComponentInChildren<HitFlash>();
            if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
            Current = character != null ? character.baseForm : null;
        }

        void Start()
        {
            // 플레이어가 생길 때 지금 형태의 그림과 색을 입힌다.
            // 프리팹의 그림 묶음이 형태의 그림 묶음과 달라도(예: 형태 그림만 64px로 바뀐 경우) 시작부터 형태의 그림이 보인다.
            // 수치(PlayerConfig)는 프리팹이 1단 형태와 같은 것을 쓰므로 여기서는 바꾸지 않는다.
            if (Current != null) ApplyLook(Current);
        }

        /// <summary>다음 갈래 중 하나로 진화한다. 지금 형태의 next에 없는 형태면 false.</summary>
        public bool Evolve(CharacterForm next)
        {
            if (next == null || Current == null || !Current.next.Contains(next)) return false;
            Apply(next, true);
            return true;
        }

        /// <summary>1단 형태로 되돌린다 (새 판 시작).</summary>
        public void ResetToBase()
        {
            if (character != null && character.baseForm != null && character.baseForm != Current) Apply(character.baseForm, false);
        }

        /// <summary>다른 사람의 플레이어: 받은 형태 번호대로 바꾼다 (PlayerNetwork가 부른다).</summary>
        public void ApplyFromNetwork(int formIndex, bool showEffect)
        {
            if (character == null) return;
            var form = character.FormAt(formIndex);
            if (form != null && form != Current) Apply(form, showEffect);
        }

        void Apply(CharacterForm form, bool showEffect)
        {
            var previous = Current;
            var previousOrbit = UnlockedOrbit;
            float oldMaxHealth = health.MaxHealth;
            Current = form;

            if (form.config != null) motor.SetConfig(form.config);
            if (!motor.IsRemote) health.RescaleForNewMax(oldMaxHealth);
            if (pendingLook != null) { StopCoroutine(pendingLook); pendingLook = null; }

            if (showEffect && HasEvolveArt)
            {
                // 별자리 상승: 수치는 바로 바뀌고, 겉모습은 몸이 가장 하얀 때(SwapTime) 새 형태로 바뀐다.
                if (evolveFx == null)
                {
                    evolveFx = gameObject.AddComponent<EvolveMomentFx>();
                    evolveFx.Init(sprite, motor, evolveBackSheet, evolveFrontSheet, evolveFillShader);
                }
                evolveFx.Play(form.effectRamp);
                pendingLook = StartCoroutine(LookAfter(form, EvolveMomentFx.SwapTime));
            }
            else
            {
                ApplyLook(form);
                if (showEffect)
                {
                    // TEMP 연출(연출 그림이 없는 캐릭터용): 깜빡임 + 퍼지는 고리.
                    if (hitFlash != null) hitFlash.Flash(evolveEffectTime * 0.5f);
                    RingBurstVfx.Spawn((Vector2)transform.position + Vector2.up * 0.6f, 2.5f, new Color(1f, 0.92f, 0.55f, 0.9f), evolveEffectTime);
                }
            }

            FormChanged?.Invoke(previous, form);
            if (UnlockedOrbit > previousOrbit) OrbitUnlocked?.Invoke(UnlockedOrbit);
        }

        void OnDisable()
        {
            // 바뀌기 전에 꺼지면(씬 이동 등) 코루틴이 멈추므로 새 형태 모습을 바로 입힌다.
            if (pendingLook != null) { pendingLook = null; if (Current != null) ApplyLook(Current); }
        }

        IEnumerator LookAfter(CharacterForm form, float delay)
        {
            yield return new WaitForSeconds(delay);
            pendingLook = null;
            if (form == Current) ApplyLook(form);
        }

        /// <summary>형태의 겉모습(그림 묶음, 색)을 입힌다.</summary>
        void ApplyLook(CharacterForm form)
        {
            if (form.animSet != null && animator != null && animator.AnimSet != form.animSet) animator.AnimSet = form.animSet;
            if (hitFlash != null) hitFlash.SetBaseColor(form.tint);
            if (sprite != null) sprite.color = form.tint;
        }
    }
}
