using System;
using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 공격: 기본 공격(좌클릭, 누르고 있으면 연속), 모아 베기(우클릭),
    /// Q 초승달 검기, E 회복(최대 체력의 eHealPercent%, 지금 TEMP 10%), R 검기 강화(10초 동안 기본 공격마다 검기. 적을 때려 게이지를 채워 사용).
    /// 기획서 12/3 Q9 구성이다. 예전 구성(E 별빛 돌진 베기, R 유성우)은 PlayerConfig의 eKind·ultKind로 남겨 두었고 지금은 꺼져 있다.
    /// 수치는 모두 PlayerConfig에서 읽는다. 형태(진화)마다 PlayerConfig가 달라서 아래 변화도 형태에 따라 달라진다:
    /// 이펙트 색, 검기 개수, 돌진 끝 폭발, 한 바퀴 회전 베기, 기본 공격 검기, E 연속 사용, 대시 피해.
    /// 아이템 보너스(PlayerMotor.Bonuses): 공격 %, 치명타 확률, 흡혈이 여기서 적용된다.
    /// 아이템 특수 효과도 여기서 낸다: 검술교본(기본 공격 때 검기 하나 더), 고드름(강공격 때 얼음 부채꼴).
    /// 소모품(에너지드링크)은 AddUltGaugePercent로 R 게이지를 채운다.
    /// 피해 종류 (NK 12/1): 기본 공격·강공격·대시는 물리공격력, Q·E·R과 아이템 발동 피해는 마법공격력에 비례한다.
    /// 스타더스트 (NK 12/1): Q·E가 쓰는 자원. 시간이 지나면 차고, 모자라면 Q·E가 나가지 않는다.
    /// 나머지 아이템 효과(50종)는 Hooks(ItemEffects)가 끼어들어 낸다.
    /// 멀티: 피해 계산은 조종하는 사람 쪽에서만 한다. 다른 PC에서는 PlayCastVisual로 이펙트만 보여 준다.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        /// <summary>피해 종류. 어느 공격력에 비례하는지 정한다.</summary>
        public enum DamageKind
        {
            /// <summary>물리공격력 (기본 공격, 강공격, 대시)</summary>
            Physical,
            /// <summary>마법공격력 (Q, E, R, 아이템 발동)</summary>
            Magic
        }

        /// <summary>다른 PC에 보여 줄 이펙트 종류. 네트워크로 번호를 보내므로 새 종류는 끝에 더한다.</summary>
        public enum CastKind : byte
        {
            Slash,
            CrescentWave,
            DashSlash,
            Meteors,
            /// <summary>퍼지는 고리 (E 돌진 끝 폭발)</summary>
            Burst,
            /// <summary>한 바퀴 회전 베기 (고리 모양)</summary>
            SpinSlash,
            /// <summary>기본 공격에서 나가는 작은 검기</summary>
            AttackWave,
            /// <summary>아이템(검술교본)으로 기본 공격 때 더 나가는 검기</summary>
            ItemWave,
            /// <summary>아이템(고드름)으로 강공격 때 쏘는 얼음 (scale = 개수)</summary>
            IceShards,
            // ---- 12/1 아이템 50종 효과 (보여 주기만) ----
            /// <summary>사방으로 퍼지는 별 (scale = 개수)</summary>
            StarBurst,
            /// <summary>꿰뚫는 광선 (scale = 길이)</summary>
            Beam,
            /// <summary>유성 하나 (scale = 반지름, seed = 예고 시간 ms)</summary>
            ItemMeteor,
            /// <summary>잠깐 머무는 둥근 영역 (scale = 반지름, seed = 색 번호 * 100000 + 지속 ms)</summary>
            Area,
            /// <summary>퍼지는 고리 (scale = 지름, seed = 색 번호)</summary>
            ItemRing,
            // ---- 12/3 기획서 Q9: E 회복, R 검기 강화 ----
            /// <summary>E 회복 (퍼지는 고리, scale = 지름)</summary>
            Heal,
            /// <summary>R 검기 강화 시작 (scale = 이어지는 시간 초)</summary>
            UltBuff,
            /// <summary>R 검기 강화 중 기본 공격에서 나가는 검기 (scale = 크기)</summary>
            UltWave,
            // ---- 12/9 효과가 안 보이던 아이템 ----
            /// <summary>아이템이 더 내는 베기 (쌍성 대검 반대쪽 베기, 쌍둥이별 펜던트 한 번 더, 홍염 성냥 늘어난 범위). 숨기는 캐릭터에서도 그린다 (scale = 크기, seed = 색 번호)</summary>
            ItemSlash
        }

        /// <summary>아이템 이펙트 색 번호 (네트워크로 번호만 보낸다).</summary>
        public enum FxColor { Star, Fire, Void, Nebula, Sun, Moon }

        public static Color FxColorOf(FxColor c)
        {
            switch (c)
            {
                case FxColor.Fire: return new Color(1f, 0.55f, 0.2f, 0.85f);
                case FxColor.Void: return new Color(0.45f, 0.2f, 0.75f, 0.85f);
                case FxColor.Nebula: return new Color(0.95f, 0.5f, 0.9f, 0.85f);
                case FxColor.Sun: return new Color(1f, 0.85f, 0.35f, 0.85f);
                case FxColor.Moon: return new Color(0.75f, 0.9f, 1f, 0.85f);
                default: return new Color(1f, 0.95f, 0.6f, 0.95f);
            }
        }

        /// <summary>
        /// 아이템 효과가 전투에 끼어드는 곳 (ItemEffects가 채운다). 이 PC가 조종하는 플레이어에서만 불린다.
        /// </summary>
        public interface ICombatHooks
        {
            /// <summary>이번 공격이 반드시 치명타인지 (투명 중 첫 공격). 물어보면 소모된다.</summary>
            bool ConsumeForcedCrit();
            /// <summary>치명타가 났을 때.</summary>
            void OnCrit();
            /// <summary>기본 공격 피해 배율 (대시 뒤 강화는 물어보면 소모된다).</summary>
            float BasicDamageMultiplier();
            /// <summary>기본 공격이 한 번 더 나갈지.</summary>
            bool RollBasicRepeat();
            /// <summary>기본 공격이 광선인지와 사거리 배율.</summary>
            bool BeamActive { get; }
            float BeamRangeMultiplier { get; }
            /// <summary>기본 공격을 휘둘렀을 때 (별 퍼지기 세기 등).</summary>
            void OnBasicAttack(Vector2 center, Vector2 aim);
            /// <summary>강공격이 적을 맞혔을 때 (끌어당기기).</summary>
            void OnHeavyHit(IReadOnlyList<IDamageable> hit, Vector2 from);
            /// <summary>내 공격이 대상을 맞혔을 때 (처치 확인, 화상, 느리게). basic이면 기본 공격.</summary>
            void OnDealtHit(IDamageable target, float amount, bool basic);
            /// <summary>R을 썼을 때.</summary>
            void OnUlt(Vector2 center, Vector2 aim);
            /// <summary>검기·투사체가 적을 따라가는 세기 (초당 도). 0이면 곧게 간다.</summary>
            float Homing { get; }

            // ---- 12/2 시너지 ----
            /// <summary>공격(기본·강공격)이나 스킬(Q·E·R)을 썼을 때 (공허 체력 소모, 달 은신 공격).</summary>
            void OnAttackUsed(bool skill);
            /// <summary>스킬을 쓰기 직전: 이번 스킬의 강화 (성운 강화, 공허 2배). 물어보면 소모된다.</summary>
            SkillPower BeginSkill(SkillSlot slot);
            /// <summary>스킬이 효과를 낸 자리 (Q 날아간 쪽, E 끝난 곳, R 가운데).</summary>
            void OnSkillUsed(SkillSlot slot, Vector2 at, SkillPower power);
            /// <summary>근접 공격(기본·강공격)이 이 대상에게 주는 피해 배율 (별 표식).</summary>
            float MeleeTargetMultiplier(IDamageable target);
        }

        /// <summary>스킬 칸.</summary>
        public enum SkillSlot : byte { Q, E, R }

        /// <summary>스킬 한 번의 강화 (시너지). 범위 배율, 더하는 피해(마법공격력 %), 곱하는 피해.</summary>
        public struct SkillPower
        {
            public bool Empowered;
            public float RangeMul;
            public float BonusMagicPercent;
            public float DamageMul;

            public static SkillPower None => new SkillPower { RangeMul = 1f, DamageMul = 1f };

            /// <summary>스킬의 기본 피해에 더하는 피해 (공격력 기본값 기준).</summary>
            public float AddDamage => PlayerBonuses.BaseAttack * BonusMagicPercent / 100f;
        }

        /// <summary>아이템 효과 (없으면 null).</summary>
        public ICombatHooks Hooks { get; set; }

        /// <summary>모아 베기 각도가 이 값 이상이면 "한 바퀴 회전 베기"로 본다 (몸 중심에서 둥글게 때리고 이펙트가 고리).</summary>
        const float SpinArc = 300f;

        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [Tooltip("공격 판정 중심이 몸에서 얼마나 앞에 있는지 (유닛)")]
        [SerializeField] float reachOffset = 0.5f;
        [Tooltip("몸 중심 높이 (발 기준, 유닛)")]
        [SerializeField] float bodyHeight = 0.6f;

        readonly List<IDamageable> targets = new List<IDamageable>();
        readonly HashSet<IDamageable> eHitOnce = new HashSet<IDamageable>();
        readonly HashSet<IDamageable> dashHitOnce = new HashSet<IDamageable>();

        float nextAttack;
        float qReadyAt;
        float stardust = -1f; // -1: 아직 채우지 않음 (처음 Update에서 가득 채운다)
        int eUsed;            // 지금 쓰고 없는 E 횟수
        float eRechargeLeft;  // 다음 E 하나가 다시 찰 때까지 남은 시간
        bool charging;
        float chargeStart;
        bool eActive;
        SkillPower ePower = SkillPower.None; // 지금 돌진 중인 E의 강화 (시너지)
        float ultBuffUntil;   // R 검기 강화가 끝나는 시각. 다른 PC의 복사본도 표시용으로 가진다
        float nextUltAuraAt;  // 강화 중 몸 주변 고리를 다음에 그릴 시각
        SkillPower ultPower = SkillPower.None; // 지금 검기 강화에 걸린 강화 (시너지)

        // TEMP(시험): 조작감 옵션(PlayerMotor.ControlFeel_TEMP)이 켜져 있을 때만 쓴다.
        float qWantUntil, eWantUntil, ultWantUntil; // 기억해 둔 스킬 입력이 살아 있는 시각
        bool heavyWant;                             // 강공격을 못 모으는 순간에 눌러서 기억해 둔 상태
        bool attackWasHeld;                         // 지난 프레임에 공격 버튼이 눌려 있었는지 (누른 순간을 알려고)
        float attackWantUntil;                      // 기억해 둔 공격 클릭이 살아 있는 시각
        float heavyWantUntil;
        float moveCancelFrom;                       // 이 시각부터 이동으로 공격 뒷동작을 끊을 수 있다 (0이면 없음)
        PlayerAction moveCancelAction;
        /// <summary>TEMP(시험, 미정이라 임시값): 기본 공격·강공격이 맞는 순간부터 이만큼(초) 지나면 이동으로 뒷동작을 끊을 수 있다.</summary>
        const float MoveCancelAfterHit_TEMP = 0.1f, MoveCancelAfterHeavy_TEMP = 0.18f;
        /// <summary>밀려 움직이는 중이라 행동을 못 하는가. TEMP(시험): 조작감 옵션이 켜져 있으면 구르기의 끝부분은 막지 않는다 (행동하는 쪽이 motor.EndDash_TEMP()로 구르기를 끝낸다).</summary>
        bool ForcedBlock => motor.IsForcedMoving && !motor.CanCancelDash_TEMP;

        PlayerConfig Cfg => motor.Config;
        Vector2 Body => (Vector2)transform.position + Vector2.up * bodyHeight;

        // ---- 키워드 규칙 (테스트 기획 Q6~Q8): 지금 형태의 규칙 하나가 모든 공격에 적용된다 ----
        PlayerForm formHolder;
        Vector2 eStartedAt;
        CharacterForm Form => formHolder != null ? formHolder.Current : null;
        /// <summary>연성: 모든 공격이 몇 번 더 이어지는지 (0이면 없음).</summary>
        int Echoes => Form != null && Form.keyword == FormKeyword.Chain ? Mathf.Clamp(Form.chainEchoes, 0, 4) : 0;
        float EchoDamage => Form != null ? Form.chainDamage : 0f;
        bool EchoMirror => Form != null && Form.chainMirror;
        bool IsGiant => Form != null && Form.keyword == FormKeyword.Giant;
        /// <summary>거성: 피해·범위·느려짐 배율 (거성이 아니면 1).</summary>
        float GiantDamage => IsGiant ? Mathf.Max(0.1f, Form.giantDamage) : 1f;
        float GiantArea => IsGiant ? Mathf.Max(0.1f, Form.giantArea) : 1f;
        float GiantSlow => IsGiant ? Mathf.Max(0.1f, Form.giantSlow) : 1f;
        /// <summary>TEMP: 이어지는 공격 사이의 간격 (초).</summary>
        const float EchoDelay = 0.14f;

        public float UltGauge { get; private set; }
        public float UltGaugeMax => Cfg.ultGaugeMax;
        public bool UltReady => UltGauge >= Cfg.ultGaugeMax;
        /// <summary>R 검기 강화가 남은 시간 (초). 꺼져 있으면 0. HUD에서 쓸 수 있다.</summary>
        public float UltBuffLeft => Mathf.Max(0f, ultBuffUntil - Time.time);
        /// <summary>R 검기 강화 중인지.</summary>
        public bool UltBuffActive => Time.time < ultBuffUntil;
        public float QCooldownLeft => Mathf.Max(0f, qReadyAt - Time.time);

        /// <summary>지금 스타더스트.</summary>
        public float Stardust => Mathf.Max(0f, stardust);
        /// <summary>스타더스트 최대치 (형태 수치 + 아이템).</summary>
        public float StardustMax => Mathf.Max(1f, Cfg.stardustMax + motor.Bonuses.StardustMaxBonus);
        /// <summary>Q·E 재사용 대기시간 배율 (아이템).</summary>
        float CooldownMultiplier => 1f - Mathf.Clamp(motor.Bonuses.SkillCooldownReductionPercent, 0f, 60f) / 100f;
        /// <summary>E를 쓸 수 있을 때까지 남은 시간. 남은 횟수가 있으면 0.</summary>
        public float ECooldownLeft => EChargesLeft > 0 ? 0f : Mathf.Max(0f, eRechargeLeft);
        /// <summary>E를 연속으로 쓸 수 있는 최대 횟수. 회복은 늘 1번이고, 예전 구성(돌진 베기)만 형태마다 다르다.</summary>
        public int EChargesMax => Cfg.eKind == SkillEKind.DashSlash ? Mathf.Max(1, Cfg.eCharges) : 1;
        /// <summary>지금 남은 E 횟수.</summary>
        public int EChargesLeft => Mathf.Max(0, EChargesMax - eUsed);
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / HeavyChargeTime) : 0f;
        /// <summary>강공격을 가득 모으는 데 걸리는 시간 (아이템으로 줄어든다, 12/8. 최대 70%).</summary>
        float HeavyChargeTime => Mathf.Max(0.05f, Cfg.heavyChargeTime * (1f - Mathf.Clamp(motor.Bonuses.HeavyChargeSpeedPercent, 0f, 70f) / 100f));
        /// <summary>강공격을 모으는 중인지 (버튼을 누르고 있는 동안).</summary>
        public bool IsCharging => charging;
        /// <summary>
        /// true면 내 화면에서 기본 베기 이펙트(SlashVfx)를 그리지 않는다. 다른 이펙트가 대신 그릴 때 켠다.
        /// 다른 PC로 보내는 신호(CastStarted)는 그대로 나간다.
        /// </summary>
        public bool HideLocalSlashVfx { get; set; }
        /// <summary>TEMP: 켜면 내 화면에서 E 회복의 기본 고리 이펙트를 그리지 않는다 (다른 그림으로 대신 그릴 때). 네트워크로 보내는 것은 그대로다.</summary>
        public bool HideLocalHealVfx { get; set; }
        /// <summary>TEMP(시험): 켜면 이 PC에서 R 검기 강화의 도형 이펙트(시작 고리, 몸 주변 고리)를 그리지 않는다. 강화 자체와 네트워크는 그대로다.</summary>
        public bool HideLocalUltVfx { get; set; }
        /// <summary>TEMP(시험): 0보다 크면 Q 검기가 누른 순간이 아니라 이만큼(초) 뒤에 나간다 (몸동작에서 검을 휘두르는 순간에 맞추려고). 쿨타임·스타더스트는 누른 순간에 쓴다.</summary>
        public float QFireDelay_TEMP { get; set; }
        /// <summary>
        /// 검기가 하나 나갈 때마다: 검기, 종류(CrescentWave = Q, UltWave = R 강화 중 기본 공격). 그림을 따로 그리는 쪽이 듣는다.
        /// 다른 사람의 플레이어(복사본)에서는 보여 주기용 검기(피해 없음)가 나갈 때 부른다 (PlayCastVisual).
        /// </summary>
        public event Action<CrescentWave, CastKind> WaveSpawned;
        /// <summary>근접 타격(기본 공격, 강공격)이 대상에 맞았을 때: 맞은 위치, 기본 공격인지.</summary>
        public event Action<Vector2, bool> MeleeHitLanded;

        /// <summary>이펙트가 나올 때: 종류, 위치, 방향, 크기, 난수 씨앗. 멀티에서 다른 PC에 보내는 데 쓴다.</summary>
        public event Action<CastKind, Vector2, Vector2, float, int> CastStarted;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
            formHolder = GetComponent<PlayerForm>();
            motor.Dashed += OnDashed;
            motor.HitPaused_TEMP += OnHitPaused_TEMP;
        }

        /// <summary>TEMP(시험): 내 캐릭터만 멈추는 히트스톱이 걸리면, 다음 공격이 나갈 수 있는 시각과 뒷동작을 끊을 수 있는 시각도 그만큼 미룬다.</summary>
        void OnHitPaused_TEMP(float seconds)
        {
            if (nextAttack > Time.time) nextAttack += seconds;
            if (moveCancelFrom > 0f) moveCancelFrom += seconds;
        }

        /// <summary>
        /// 역경직. 혼자 할 때는 게임 전체를 잠깐 멈춘다 (HitStop.Do).
        /// 같이 할 때, 또는 TEMP(시험) HitStop.LocalOnly_TEMP가 켜져 있으면 게임은 멈추지 않고, 내 캐릭터의 동작만 멈추고 맞은 대상의 그림이 떤다 (HitStop.LocalMode).
        /// 강한 타격(강공격처럼 멈춤이 0.09초 이상)이면 화면도 흔든다 (내 PC에서만).
        /// </summary>
        void DoHitStop(float seconds, List<IDamageable> hit)
        {
            bool local = HitStop.LocalMode;
            if (!local) HitStop.Do(seconds);
            if (seconds >= StrongHitStop && hit != null && hit.Count > 0) CameraShake.Add(CameraShake.HeavyHit);
            if (!HitStop.Enabled || seconds <= 0f) return;
            if (local) motor.HitPause_TEMP(seconds);
            // 맞은 대상의 그림 떨림: 내 캐릭터만 멈추는 방식일 때, 또는 TEMP(시험) HitStop.ShakeMin_TEMP가 켜져 있을 때.
            float shake = HitStop.ShakeMin_TEMP > 0f ? Mathf.Max(seconds, HitStop.ShakeMin_TEMP) : local ? seconds : 0f;
            if (hit == null || shake <= 0f) return;
            foreach (var t in hit)
                if (t is Component c && c != null) HitStop.Shake_TEMP(c.gameObject, shake);
        }

        /// <summary>마지막으로 낸 기본 공격이 몇 타인지 (1~3, 아직 없으면 0). 보여 주기 전용.</summary>
        public int BasicStep { get; private set; }
        float lastBasicAt = -10f;
        const float BasicStepReset = 0.8f; // TEMP: StarChildSwordFx.resetAfter와 같은 값

        /// <summary>TEMP(미정이라 임시값): 이 시간(초) 이상 멈추는 타격은 화면도 흔든다 (강공격 0.1초. 기본 공격 0.05초·궁극기 0.04초는 안 흔든다).</summary>
        const float StrongHitStop = 0.09f;

        /// <summary>TEMP(시험): 조작감 옵션이 켜져 있을 때, 다음 기본 공격이 나갈 수 있는 시각을 seconds만큼 당긴다 (3타의 마무리 장을 다음 공격으로 끊을 수 있게, 별자리 검 컴포넌트가 부른다).</summary>
        public void ShortenAttackLock_TEMP(float seconds)
        {
            if (motor.ControlFeel_TEMP && seconds > 0f) nextAttack -= seconds;
        }

        /// <summary>
        /// TEMP(시험, 미정이라 임시값): 조작감 옵션이 켜져 있으면 Q·R 시전 동작이 끝나기 직전(마지막 0.02초)까지는
        /// 기본 공격과 강공격 모으기가 그 동작을 끊고 나가지 않는다 (공격을 꾹 누른 채 스킬을 쓰면 시전 동작이 중간에 잘리던 것).
        /// 옵션이 꺼져 있으면 원래대로 공격이 시전 동작을 끊는다.
        /// </summary>
        void HoldAttackForCast_TEMP(float castTime)
        {
            if (motor.ControlFeel_TEMP) nextAttack = Mathf.Max(nextAttack, Time.time + castTime - 0.02f);
        }

        void OnDestroy()
        {
            if (motor != null) { motor.Dashed -= OnDashed; motor.HitPaused_TEMP -= OnHitPaused_TEMP; }
        }

        void Update()
        {
            TickUltBuff();
            if (motor.IsRemote) return;
            RechargeE();
            RegenStardust();
            if (!motor.InputEnabled || (health != null && health.IsDown))
            {
                charging = false;
                return;
            }
            var input = motor.Input;

            if (motor.ControlFeel_TEMP) UpdateBufferedSkills_TEMP(input);
            else
            {
                qWantUntil = eWantUntil = ultWantUntil = 0f;
                heavyWant = false;
                moveCancelFrom = 0f;
                if (input.UltPressed) TryUlt();
                if (input.SkillEPressed) TryE();
                if (input.SkillQPressed) TryQ();
            }

            UpdateHeavy(input);
            bool wantAttack = input.AttackHeld;
            if (motor.ControlFeel_TEMP)
            {
                // TEMP(시험): 못 치는 순간에 한 번 클릭한 공격도 0.15초 기억했다가 칠 수 있게 되면 바로 친다 (누르고 있을 때는 원래도 이어진다).
                if (input.AttackHeld && !attackWasHeld) attackWantUntil = Time.time + PlayerMotor.InputBuffer_TEMP;
                if (Time.time < attackWantUntil) wantAttack = true;
            }
            else attackWantUntil = 0f;
            attackWasHeld = input.AttackHeld;
            if (!charging && wantAttack)
            {
                float before = nextAttack;
                TryAttack();
                if (nextAttack != before) attackWantUntil = 0f;
            }
        }

        /// <summary>
        /// TEMP(시험): 조작감 옵션이 켜져 있을 때의 스킬 입력과 뒷동작 끊기.
        /// - Q·E·R을 못 쓰는 순간(구르는 중, 쿨타임이 조금 남음)에 눌러도 0.15초 동안 기억했다가 쓸 수 있게 되면 바로 쓴다.
        ///   새로 누른 것이 먼저다: 다른 스킬이나 구르기를 새로 누르면 앞서 기억한 것은 지운다.
        /// - 기본 공격·강공격이 맞은 뒤, 공격 버튼을 떼고 이동 키를 누르고 있으면 남은 뒷동작을 끊고 바로 걷는다 (맞기 전에는 구르기로만 끊는다).
        /// </summary>
        void UpdateBufferedSkills_TEMP(PlayerInputReader input)
        {
            float until = Time.time + PlayerMotor.InputBuffer_TEMP;
            if (input.DashPressed) qWantUntil = eWantUntil = ultWantUntil = 0f;
            if (input.UltPressed) { ultWantUntil = until; qWantUntil = eWantUntil = 0f; motor.ClearDashBuffer_TEMP(); }
            if (input.SkillEPressed) { eWantUntil = until; qWantUntil = ultWantUntil = 0f; motor.ClearDashBuffer_TEMP(); }
            if (input.SkillQPressed) { qWantUntil = until; eWantUntil = ultWantUntil = 0f; motor.ClearDashBuffer_TEMP(); }

            if (Time.time < ultWantUntil)
            {
                bool ready = UltReady;
                TryUlt();
                if (ready && !UltReady) ultWantUntil = 0f;
            }
            if (Time.time < eWantUntil)
            {
                int used = eUsed;
                TryE();
                if (eUsed != used) eWantUntil = 0f;
            }
            if (Time.time < qWantUntil)
            {
                float readyAt = qReadyAt;
                TryQ();
                if (qReadyAt != readyAt) qWantUntil = 0f;
            }

            if (moveCancelFrom > 0f && Time.time >= moveCancelFrom)
            {
                if (Time.time > moveCancelFrom + 2f) moveCancelFrom = 0f;
                else if (motor.IsMoving && !input.AttackHeld && !charging)
                {
                    motor.CancelAction(moveCancelAction);
                    moveCancelFrom = 0f;
                }
            }
        }

        // ---- 기본 공격 ----
        void TryAttack()
        {
            if (Time.time < nextAttack || ForcedBlock) return;
            motor.EndDash_TEMP(); // TEMP(시험): 구르기의 끝부분이면 구르기를 끝내고 바로 공격한다 (옵션이 꺼져 있으면 아무 일도 없다)
            float interval = Cfg.attackInterval * motor.Bonuses.AttackIntervalMultiplier * GiantSlow;
            nextAttack = Time.time + interval;
            // 지금이 몇 타인지 (GameFeel 3번이 타마다 손맛을 다르게 하려고 읽는다. 별자리 검의 1~3타 세는 법과 같다: 0.8초 쉬면 1타부터)
            BasicStep = BasicStep == 0 || Time.time - lastBasicAt > BasicStepReset ? 1 : BasicStep % 3 + 1;
            lastBasicAt = Time.time;
            Hooks?.OnAttackUsed(false);
            Vector2 aim = motor.Aim;
            moveCancelFrom = Time.time + Cfg.attackHitDelay * GiantSlow + MoveCancelAfterHit_TEMP;
            moveCancelAction = PlayerAction.Attack;
            // TEMP(시험): 켜져 있으면 다음 타가 나갈 수 있는 때를 조금 지날 때까지 공격 동작을 이어 둔다 (타 사이에 달리기 그림과 속도 튐이 끼지 않게).
            motor.PlayAction(PlayerAction.Attack, interval * 0.9f, Cfg.attackMoveMultiplier, motor.MoveAttackFix_TEMP ? interval * 0.1f + 0.04f : 0f);
            float damage = Cfg.attackDamage * GiantDamage * (Hooks != null ? Hooks.BasicDamageMultiplier() : 1f);
            float range = Cfg.attackRange * GiantArea;
            float hitDelay = Cfg.attackHitDelay * GiantSlow;
            StartCoroutine(HitAfter(hitDelay, aim, range, Cfg.attackArc, damage, Cfg.attackKnockback, Cfg.attackHitStop, GiantArea, true, false, 1f));
            // 아이템(쌍둥이별 펜던트): 확률로 한 번 더
            if (Hooks != null && Hooks.RollBasicRepeat())
                StartCoroutine(HitAfter(hitDelay + RepeatDelay, aim, range, Cfg.attackArc, Cfg.attackDamage * GiantDamage, Cfg.attackKnockback, Cfg.attackHitStop, 0.85f * GiantArea, true, itemSlash: true));
            // 키워드(연성): 기본 공격이 이어진다 (R 검기 강화 중이면 이어지는 타격에도 검기가 나간다)
            for (int k = 1; k <= Echoes; k++)
                StartCoroutine(HitAfter(hitDelay + EchoDelay * k, aim, range, Cfg.attackArc, damage * EchoDamage, Cfg.attackKnockback * 0.5f, Cfg.attackHitStop, 0.85f, true, EchoMirror, EchoDamage));
        }

        /// <summary>TEMP: 기본 공격이 한 번 더 나갈 때의 간격 (초).</summary>
        const float RepeatDelay = 0.12f;
        /// <summary>TEMP: 광선 기본 공격의 반폭 (유닛).</summary>
        const float BeamHalfWidth = 0.45f;

        // ---- 강공격: 모아 베기 ----
        void UpdateHeavy(PlayerInputReader input)
        {
            bool wantHeavy = input.HeavyPressed;
            if (motor.ControlFeel_TEMP)
            {
                // TEMP(시험): 못 모으는 순간(공격 뒷동작, 구르는 중)에 눌렀으면 기억해 둔다. 누른 채로 있으면 가능해지는 순간 모으기 시작하고,
                // 눌렀다 바로 뗐어도 0.15초 안에 가능해지면 모으지 않은 강공격이 나간다.
                if (input.HeavyPressed) { heavyWant = true; heavyWantUntil = Time.time + PlayerMotor.InputBuffer_TEMP; }
                if (heavyWant && !input.HeavyHeld && Time.time >= heavyWantUntil) heavyWant = false;
                wantHeavy = heavyWant && !charging;
            }
            if (wantHeavy && !motor.IsForcedMoving && Time.time >= nextAttack)
            {
                charging = true;
                chargeStart = Time.time;
                heavyWant = false;
            }
            if (!charging) return;
            if (motor.MoveAttackFix_TEMP && motor.IsForcedMoving)
            {
                // TEMP(시험): 구르는(밀려 움직이는) 동안에는 모으기가 멈추고, 그동안 버튼을 떼면 강공격 없이 취소된다.
                // (꺼져 있으면 예전대로 구르는 중에도 계속 모이고, 떼면 구르기 그림이 강공격 자세로 바뀐 채 미끄러진다.)
                chargeStart += Time.deltaTime;
                if (input.HeavyReleased || !input.HeavyHeld) charging = false;
                return;
            }
            motor.SlowMove(Cfg.heavyChargeMoveMultiplier, 0.1f);
            // TEMP(시험): 켜져 있고 걷는 중이면 몸은 이동 방향을 본다 (PlayerMotor가 정한다). 서 있으면 조준 쪽.
            if (!(motor.MoveAttackFix_TEMP && motor.IsMoving)) motor.Animator.SetFacing(motor.Aim);
            if (input.HeavyReleased || !input.HeavyHeld)
            {
                float c = Charge01;
                charging = false;
                float recovery = Cfg.heavyRecovery * GiantSlow;
                nextAttack = Time.time + recovery;
                Hooks?.OnAttackUsed(false);
                Vector2 aim = motor.Aim;
                float dmg = Mathf.Lerp(Cfg.heavyMinDamage, Cfg.heavyMaxDamage, c) * GiantDamage * (1f + motor.Bonuses.HeavyDamagePercent / 100f); // 12/8 아이템: 강공격 피해 +%
                bool full = c >= 0.999f; // 가득 모은 강공격 (12/8 아이템: 반드시 치명타, 충격파)
                float range = Mathf.Lerp(Cfg.attackRange, Cfg.heavyRange, c) * (1f + motor.Bonuses.HeavyRangePercent / 100f) * GiantArea;
                float knock = Cfg.heavyKnockback * Mathf.Lerp(0.5f, 1f, c);
                float vfx = Mathf.Lerp(1.1f, 1.6f, c) * (1f + motor.Bonuses.HeavyRangePercent / 100f) * GiantArea; // 아이템(홍염 성냥)으로 늘어난 범위만큼 그림도 키운다
                motor.PlayAction(PlayerAction.Heavy, recovery, Cfg.attackMoveMultiplier);
                moveCancelFrom = Time.time + 0.06f * GiantSlow + MoveCancelAfterHeavy_TEMP;
                moveCancelAction = PlayerAction.Heavy;
                StartCoroutine(HitAfter(0.06f * GiantSlow, aim, range, Cfg.heavyArc, dmg, knock, Cfg.heavyHitStop, vfx, false, full: full));
                // 12/8 아이템(쌍성 대검): 반대쪽도 한 번 더 벤다
                float mirrorPercent = motor.Bonuses.HeavyMirrorPercent;
                if (mirrorPercent > 0f)
                    StartCoroutine(HitAfter(0.06f * GiantSlow + HeavyMirrorDelay, -aim, range, Cfg.heavyArc, dmg * mirrorPercent / 100f, knock * 0.7f, Cfg.heavyHitStop, vfx * 0.9f, false, itemSlash: true));
                // 키워드(연성): 강공격이 이어진다
                for (int k = 1; k <= Echoes; k++)
                    StartCoroutine(HitAfter(0.06f + EchoDelay * 1.2f * k, aim, range, Cfg.heavyArc, dmg * EchoDamage, knock * 0.5f, Cfg.heavyHitStop, vfx * 0.85f, false, EchoMirror));
            }
        }

        /// <summary>
        /// 베기 한 번: 이펙트를 보여 주고 범위 안의 적을 때린다.
        /// basic이면 기본 공격이다 (기본 공격 검기가 있는 형태는 여기서 검기도 나간다).
        /// ultWaveMul이 0보다 크면 R 검기 강화 중일 때 검기가 하나 나간다 (검기 피해에 이 값을 곱한다).
        /// 기본 공격의 첫 타는 1, 키워드(연성)의 이어지는 타격은 이어지는 피해 비율이다. 아이템의 한 번 더에는 나가지 않는다.
        /// itemSlash면 아이템이 더 내는 베기다 (쌍둥이별 펜던트의 한 번 더, 쌍성 대검의 반대쪽 베기).
        /// 캐릭터 동작 그림에는 없는 베기라서, 별의 아이처럼 기본 베기 그림을 숨기는 캐릭터에서도 아이템 색 베기 그림을 보여 준다.
        /// </summary>
        IEnumerator HitAfter(float delay, Vector2 aim, float range, float arc, float damage, float knockback, float hitStop, float vfxScale, bool basic, bool mirror = false, float ultWaveMul = 0f, bool full = false, bool itemSlash = false)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;
            // TEMP(시험): 켜져 있으면, 휘두르다가 구르기로 끊은 기본 공격·강공격은 판정도 나가지 않는다 (구르는 중에 보이지 않는 타격이 나가지 않게).
            if (motor.MoveAttackFix_TEMP && motor.IsDashing) yield break;

            bool spin = arc >= SpinArc;
            Vector2 center = spin ? Body : Body + aim * reachOffset;
            Vector2 waveFrom = Body + aim * reachOffset;
            if (mirror && !spin)
            {
                // 키워드(연성·은하 기사): 맞은편의 분신이 이쪽을 보고 친다 (R 검기도 분신이 쏜다)
                center = Body + aim * (reachOffset + range * 1.5f);
                aim = -aim;
                waveFrom = center;
            }
            if (ultWaveMul > 0f && UltBuffActive) FireUltWave(waveFrom, aim, ultWaveMul);
            bool beam = basic && Hooks != null && Hooks.BeamActive;
            if (beam)
            {
                // 아이템(백색왜성 등잔): 기본 공격이 앞으로 곧게 꿰뚫는 광선
                float length = range * Hooks.BeamRangeMultiplier;
                LineVfx.Spawn(Body, aim, length, BeamHalfWidth * 2f, Cfg.slashColor, 0.15f);
                CastStarted?.Invoke(CastKind.Beam, Body, aim, length, 0);
                Hooks.OnBasicAttack(center, aim);
                FindBeamTargets(Body, aim, length, targets);
                DealToTargets(targets, damage, DamageKind.Physical, knockback, aim, hitStop, true);
                yield break;
            }
            if (spin)
            {
                // 한 바퀴 회전 베기: 몸 중심에서 둥글게. 이펙트는 고리.
                float size = range * 2f;
                RingBurstVfx.Spawn(center, size, Cfg.slashColor, 0.18f);
                CastStarted?.Invoke(CastKind.SpinSlash, center, aim, size, 0);
            }
            else if (itemSlash)
            {
                // 아이템이 더 내는 베기: 동작 그림에 없으니 숨기지 않고 아이템 색(별)으로 그린다
                vfxScale *= Cfg.slashVfxScale;
                SlashVfx.Spawn(center, aim, vfxScale, FxColorOf(FxColor.Star), ItemSlashLife);
                CastStarted?.Invoke(CastKind.ItemSlash, center, aim, vfxScale, (int)FxColor.Star);
            }
            else
            {
                vfxScale *= Cfg.slashVfxScale;
                if (!HideLocalSlashVfx) SlashVfx.Spawn(center, aim, vfxScale, Cfg.slashColor, 0.12f);
                // 강공격 범위가 아이템(홍염 성냥)으로 늘었는데 기본 베기 그림을 숨기는 캐릭터(별의 아이)면, 동작 그림은 늘지 않으니 늘어난 범위를 아이템 색(태양)으로 보여 준다
                else if (!basic && motor.Bonuses.HeavyRangePercent > 0f)
                    SlashVfx.Spawn(center, aim, vfxScale, FxColorOf(FxColor.Sun), ItemSlashLife);
                CastStarted?.Invoke(CastKind.Slash, center, aim, vfxScale, 0);
                if (HideLocalSlashVfx && !basic && motor.Bonuses.HeavyRangePercent > 0f)
                    CastStarted?.Invoke(CastKind.ItemSlash, center, aim, vfxScale, (int)FxColor.Sun);
            }

            if (basic) Hooks?.OnBasicAttack(center, aim);

            if (basic && Cfg.attackWaveDamage > 0f)
            {
                // 기본 공격 검기: 작은 검기 하나가 앞으로 나간다
                float waveAmount = CritTag(Outgoing(Cfg.attackWaveDamage, DamageKind.Physical));
                var wave = CrescentWave.Spawn(center, aim, Cfg.qSpeed, Cfg.attackWaveRange, Cfg.attackWaveRadius,
                    new DamageInfo { Amount = waveAmount, SourceTeam = Team.Player, Source = gameObject },
                    0.2f, hits => Lifesteal(waveAmount * hits), false, Cfg.slashColor, AttackWaveScale);
                Attach(wave, false);
                CastStarted?.Invoke(CastKind.AttackWave, center, aim, AttackWaveScale, 0);
            }

            if (basic && motor.Bonuses.BasicAttackWavePercent > 0f)
            {
                // 아이템(검술교본): 기본 공격 피해의 %만큼 검기가 하나 더 나간다
                float itemWave = CritTag(Outgoing(Cfg.attackDamage * motor.Bonuses.BasicAttackWavePercent / 100f, DamageKind.Physical));
                var wave = CrescentWave.Spawn(center, aim, Cfg.qSpeed, ItemWaveRange, ItemWaveRadius,
                    new DamageInfo { Amount = itemWave, SourceTeam = Team.Player, Source = gameObject },
                    0.2f, hits => Lifesteal(itemWave * hits), false, Cfg.slashColor, ItemWaveScale);
                Attach(wave, false);
                ItemFxArt.DressItemWave(wave, ItemWaveScale, false);
                CastStarted?.Invoke(CastKind.ItemWave, center, aim, ItemWaveScale, 0);
            }

            if (!basic && motor.Bonuses.HeavyIceShardCount > 0)
            {
                // 아이템(고드름): 강공격 피해의 %만큼 얼음을 부채꼴로 쏜다
                int shards = motor.Bonuses.HeavyIceShardCount;
                float iceAmount = damage * motor.Bonuses.HeavyIceShardPercent / 100f;
                for (int i = 0; i < shards; i++)
                {
                    float amount = CritTag(Outgoing(iceAmount, DamageKind.Physical));
                    var shard = IceShard.Spawn(Body, FanDirection(aim, i, shards, IceFanAngle), IceSpeed, IceRange, IceRadius,
                        new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject },
                        0.5f, hits => { GainUlt(hits); Lifesteal(amount * hits); });
                    Attach(shard);
                }
                CastStarted?.Invoke(CastKind.IceShards, Body, aim, shards, 0);
            }

            // 12/8 아이템(초승달 칼끝): 가득 모은 강공격은 반드시 치명타 (+치명타 피해)
            bool fullCrit = !basic && full && motor.Bonuses.HeavyFullCrit;
            if (fullCrit)
            {
                forceCritNow = true;
                forceCritBonus = motor.Bonuses.HeavyFullCritDamagePercent;
            }
            CombatQuery.FindTargets(center, range, aim, arc, Team.Player, targets);
            DealToTargets(targets, damage, DamageKind.Physical, knockback, aim, hitStop, basic);
            forceCritNow = false;
            forceCritBonus = 0f;
            if (!basic && targets.Count > 0) Hooks?.OnHeavyHit(targets, Body);
            // 12/8 아이템(태양 망치): 가득 모은 강공격이 충격파를 일으킨다
            if (!basic && full && motor.Bonuses.HeavyShockwavePercent > 0f) HeavyShockwave(aim);
        }

        /// <summary>TEMP: 쌍성 대검의 반대쪽 베기가 나가는 늦춤 (초).</summary>
        const float HeavyMirrorDelay = 0.1f;
        /// <summary>TEMP: 아이템 베기 그림이 남는 시간 (초). 기본 베기(0.12초)보다 조금 길게 해서 눈에 띄게 한다.</summary>
        const float ItemSlashLife = 0.18f;
        bool forceCritNow;
        float forceCritBonus;
        readonly List<IDamageable> shockTargets = new List<IDamageable>();

        /// <summary>가득 모은 강공격의 충격파 (12/8 아이템 태양 망치): 몸 둘레의 적을 물리공격력 %로 친다.</summary>
        void HeavyShockwave(Vector2 aim)
        {
            var b = motor.Bonuses;
            float r = Mathf.Max(0.5f, b.HeavyShockwaveRadius) * GiantArea;
            CombatQuery.FindTargets(Body, r, aim, 360f, Team.Player, shockTargets);
            RingBurstVfx.SpawnItem(Body, r * 2f, FxColorOf(FxColor.Sun), 0.3f);
            Broadcast(CastKind.ItemRing, Body, aim, r * 2f, (int)FxColor.Sun);
            if (shockTargets.Count > 0)
                DealToTargets(shockTargets, PlayerBonuses.BaseAttack * b.HeavyShockwavePercent / 100f, DamageKind.Physical, 0.8f, aim, 0f, false);
        }

        /// <summary>찾은 대상들을 한 번씩 때린다 (넉백은 몸에서 바깥쪽). R 게이지·흡혈·역경직까지.</summary>
        void DealToTargets(List<IDamageable> list, float damage, DamageKind kind, float knockback, Vector2 aim, float hitStop, bool basic)
        {
            float dealt = 0f;
            bool anyCrit = false;
            foreach (var t in list)
            {
                Vector2 dir = t.HitPoint - Body;
                MeleeHitLanded?.Invoke(t.HitPoint, basic);
                float amount = CritTag(Outgoing(damage, kind) * (Hooks != null ? Hooks.MeleeTargetMultiplier(t) : 1f));
                anyCrit |= LastOutgoingCrit;
                dealt += amount;
                Deal(t, new DamageInfo
                {
                    Amount = amount,
                    Knockback = (dir.sqrMagnitude > 0.001f ? dir.normalized : aim) * knockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                }, basic);
            }
            if (list.Count > 0)
            {
                GainUlt(list.Count);
                Lifesteal(dealt);
                // GameFeel 3·7번: 타마다 멈춤 시간을 다르게 하고, 맞았다는 것을 보여 주기 쪽(EnemyFeel)에 알린다. 꺼져 있으면 예전 그대로.
                int step = basic ? BasicStep : 0;
                DoHitStop(AstralKin.Vfx.GameFeel.TierHitStop(hitStop, basic, step, anyCrit), list);
                AstralKin.Vfx.GameFeel.RaiseMeleeHit(new AstralKin.Vfx.GameFeel.MeleeHitInfo
                {
                    Origin = Body, Aim = aim, First = list[0] as Component, Count = list.Count, Basic = basic, Step = step, Crit = anyCrit
                });
            }
        }

        /// <summary>
        /// 내 공격으로 대상 하나를 때린다. 아이템 효과(처치 확인, 화상, 느리게)가 여기서 알게 된다.
        /// 아이템 효과(ItemEffects)의 피해도 여기로 보낸다.
        /// </summary>
        public void Deal(IDamageable target, in DamageInfo info, bool basic = false)
        {
            if (target == null) return;
            target.TakeDamage(info);
            Hooks?.OnDealtHit(target, info.Amount, basic);
        }

        /// <summary>광선: from에서 dir로 length만큼, 반폭 BeamHalfWidth 안의 대상.</summary>
        void FindBeamTargets(Vector2 from, Vector2 dir, float length, List<IDamageable> results)
        {
            CombatQuery.FindTargets(from + dir * (length * 0.5f), length * 0.5f + BeamHalfWidth, dir, 360f, Team.Player, results);
            for (int i = results.Count - 1; i >= 0; i--)
            {
                Vector2 to = results[i].HitPoint - from;
                float along = Vector2.Dot(to, dir);
                float side = Mathf.Abs(to.x * dir.y - to.y * dir.x);
                if (along < -BeamHalfWidth || along > length || side > BeamHalfWidth + 0.2f) results.RemoveAt(i);
            }
        }

        /// <summary>검기에 아이템 효과를 붙인다 (맞힌 대상 알림, 따라가기).</summary>
        void Attach(CrescentWave wave, bool homing = true)
        {
            if (wave == null) return;
            wave.TargetHit = (t, amount) => Hooks?.OnDealtHit(t, amount, false);
            if (homing && Hooks != null) wave.Homing = Hooks.Homing;
        }

        void Attach(IceShard shard)
        {
            if (shard == null) return;
            shard.TargetHit = (t, amount) => Hooks?.OnDealtHit(t, amount, false);
            if (Hooks != null) shard.Homing = Hooks.Homing;
        }

        /// <summary>기본 공격 검기의 그림 크기 (Q 검기 대비).</summary>
        const float AttackWaveScale = 0.6f;

        // TEMP: 아이템 특수 효과의 날아가는 거리·속도·크기 (기획에 값 없음)
        const float ItemWaveRange = 5f;
        const float ItemWaveRadius = 0.45f;
        const float ItemWaveScale = 0.6f;
        const float IceFanAngle = 30f;
        const float IceSpeed = 9f;
        const float IceRange = 6f;
        const float IceRadius = 0.35f;

        /// <summary>count개를 aim을 가운데로 전체 angle도 안에 고르게 펼친 i번째 방향.</summary>
        static Vector2 FanDirection(Vector2 aim, int i, int count, float angle)
        {
            if (count <= 1) return aim;
            float a = -angle * 0.5f + angle * i / (count - 1);
            return (Vector2)(Quaternion.Euler(0, 0, a) * aim);
        }

        // ---- Q: 초승달 검기 ----
        void TryQ()
        {
            if (Time.time < qReadyAt || ForcedBlock) return;
            if (!SpendStardust(Cfg.qStardustCost)) { StardustShort?.Invoke(SkillSlot.Q); return; }
            motor.EndDash_TEMP(); // TEMP(시험): 구르기의 끝부분이면 구르기를 끝내고 바로 쓴다
            qReadyAt = Time.time + Cfg.qCooldown * CooldownMultiplier;
            Vector2 aim = motor.Aim;
            Vector2 from = Body + aim * reachOffset;
            motor.PlayAction(PlayerAction.SkillQ, 0.3f, 0.3f);
            HoldAttackForCast_TEMP(0.3f);
            var power = Hooks != null ? Hooks.BeginSkill(SkillSlot.Q) : SkillPower.None;
            Hooks?.OnAttackUsed(true);
            if (QFireDelay_TEMP > 0f) StartCoroutine(FireQAfter_TEMP(QFireDelay_TEMP, aim, power));
            else FireQ(from, aim, power, 1f);
            // 키워드(연성): Q가 이어진다 (은하 기사는 검기가 닿는 끝에서 분신이 되받아친다)
            for (int k = 1; k <= Echoes; k++) StartCoroutine(QEcho(EchoDelay * 1.5f * k, aim, power));
            Hooks?.OnSkillUsed(SkillSlot.Q, from + aim * (Cfg.qRange * power.RangeMul * 0.6f), power);
        }

        /// <summary>TEMP(시험): Q 검기를 조금 늦게 쏜다 (QFireDelay_TEMP). 그 사이 쓰러지면 나가지 않는다.</summary>
        IEnumerator FireQAfter_TEMP(float delay, Vector2 aim, SkillPower power)
        {
            yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;
            FireQ(Body + aim * reachOffset, aim, power, 1f);
        }

        /// <summary>Q 검기를 쏜다. 키워드(거성): 크고 느린 검기.</summary>
        void FireQ(Vector2 from, Vector2 aim, SkillPower power, float damageMul)
        {
            float qAmount = CritTag(Outgoing(Cfg.qDamage + power.AddDamage, DamageKind.Magic) * power.DamageMul * GiantDamage * damageMul);
            float size = power.RangeMul * GiantArea;
            int count = Mathf.Max(1, Cfg.qWaveCount);
            for (int i = 0; i < count; i++)
            {
                var wave = CrescentWave.Spawn(from, WaveDirection(aim, i, count), Cfg.qSpeed / GiantSlow, Cfg.qRange * power.RangeMul, Cfg.qRadius * size,
                    new DamageInfo { Amount = qAmount, SourceTeam = Team.Player, Source = gameObject },
                    Cfg.qKnockback, hits => { GainUlt(hits); Lifesteal(qAmount * hits); }, false, Cfg.skillColor, size);
                Attach(wave);
                WaveSpawned?.Invoke(wave, CastKind.CrescentWave);
            }
            CastStarted?.Invoke(CastKind.CrescentWave, from, aim, 1f, 0);
        }

        IEnumerator QEcho(float delay, Vector2 aim, SkillPower power)
        {
            yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;
            Vector2 from = Body + aim * reachOffset;
            if (EchoMirror)
            {
                from = Body + aim * (Cfg.qRange * power.RangeMul);
                aim = -aim;
            }
            FireQ(from, aim, power, EchoDamage);
        }

        /// <summary>검기가 여러 개일 때 i번째 검기의 방향 (가운데를 기준으로 부채꼴).</summary>
        Vector2 WaveDirection(Vector2 aim, int index, int count)
        {
            float angle = (index - (count - 1) * 0.5f) * Cfg.qSpreadAngle;
            return Quaternion.Euler(0f, 0f, angle) * aim;
        }

        // ---- E: 회복 (기획서 12/3 Q9) ----
        void TryE()
        {
            if (Cfg.eKind == SkillEKind.DashSlash) TryEDash();
            else TryEHeal();
        }

        /// <summary>
        /// E 회복: 최대 체력의 eHealPercent%를 회복한다. 쿨타임과 스타더스트를 둘 다 쓴다.
        /// TEMP 규칙(미정): 체력이 가득이면 쓰지 않는다 (쿨타임·스타더스트도 쓰지 않는다). 시너지 강화 배율은 회복량에 넣지 않는다.
        /// </summary>
        void TryEHeal()
        {
            if (EChargesLeft <= 0 || ForcedBlock) return;
            if (health == null || health.Health >= health.MaxHealth) return;
            if (!SpendStardust(Cfg.eStardustCost)) { StardustShort?.Invoke(SkillSlot.E); return; }
            motor.EndDash_TEMP(); // TEMP(시험): 구르기의 끝부분이면 구르기를 끝내고 바로 쓴다
            eUsed = 1;
            eRechargeLeft = Cfg.eCooldown * CooldownMultiplier;
            var power = Hooks != null ? Hooks.BeginSkill(SkillSlot.E) : SkillPower.None;
            Hooks?.OnAttackUsed(true);
            motor.PlayAction(PlayerAction.SkillE, Cfg.eHealCastTime, HealMoveMultiplier);
            health.Heal(health.MaxHealth * Cfg.eHealPercent / 100f);
            if (!HideLocalHealVfx) RingBurstVfx.Spawn(Body, HealRingSize, HealColor, HealRingLife);
            CastStarted?.Invoke(CastKind.Heal, Body, motor.Aim, HealRingSize, 0);
            Hooks?.OnSkillUsed(SkillSlot.E, Body, power);
        }

        // TEMP: 회복 이펙트(도형)와 동작 중 이동 속도 배율 (기획에 값 없음). 색은 공용 팔레트의 금색 #f2d768
        static readonly Color HealColor = new Color(0.949f, 0.843f, 0.408f, 0.9f);
        const float HealRingSize = 2.4f;
        const float HealRingLife = 0.35f;
        const float HealMoveMultiplier = 0.3f;

        // ---- E: 별빛 돌진 베기 (예전 구성. eKind가 DashSlash일 때만) ----
        void TryEDash()
        {
            if (EChargesLeft <= 0 || motor.IsForcedMoving) return;
            if (!SpendStardust(Cfg.eStardustCost)) { StardustShort?.Invoke(SkillSlot.E); return; }
            if (eUsed == 0) eRechargeLeft = Cfg.eCooldown * CooldownMultiplier;
            eUsed++;
            ePower = Hooks != null ? Hooks.BeginSkill(SkillSlot.E) : SkillPower.None;
            Hooks?.OnAttackUsed(true);
            Vector2 aim = motor.Aim;
            Vector2 mid = Body + aim * (Cfg.eDistance * 0.5f);
            eHitOnce.Clear();
            eActive = true;
            eStartedAt = Body;
            float eTime = Cfg.eDuration * GiantSlow; // 키워드(거성): 돌진이 느리다
            motor.StartForcedMove(aim, Cfg.eDistance, eTime, eTime + 0.1f, OnEDashEnded);
            motor.PlayAction(PlayerAction.SkillE, eTime + 0.15f, 0f);
            SlashVfx.Spawn(mid, aim, 2.2f, Cfg.skillColor, 0.2f);
            CastStarted?.Invoke(CastKind.DashSlash, mid, aim, 2.2f, 0);
        }

        /// <summary>쓴 E 횟수를 eCooldown마다 하나씩 되돌린다.</summary>
        void RechargeE()
        {
            if (eUsed <= 0) return;
            eRechargeLeft -= Time.deltaTime;
            if (eRechargeLeft > 0f) return;
            eUsed--;
            eRechargeLeft = eUsed > 0 ? Cfg.eCooldown * CooldownMultiplier : 0f;
        }

        /// <summary>돌진이 끝났을 때. 폭발이 있는 형태(eBurstRadius &gt; 0)는 멈춘 자리에서 주변을 한 번 더 때린다.</summary>
        void OnEDashEnded()
        {
            eActive = false;
            var power = ePower;
            ePower = SkillPower.None;
            if (health == null || !health.IsDown) Hooks?.OnSkillUsed(SkillSlot.E, Body, power);
            // 키워드(연성): 돌진이 끝난 자리에서 한 번 더 벤다 (은하 기사는 돌진을 시작한 자리에서 분신이 벤다)
            if (health == null || !health.IsDown)
                for (int k = 1; k <= Echoes; k++)
                    StartCoroutine(EchoBurst(EchoDelay * k, EchoMirror ? eStartedAt : Body, EchoMirror, Cfg.eRadius * 1.6f * power.RangeMul,
                        (Cfg.eDamage + power.AddDamage) * power.DamageMul * EchoDamage, Cfg.eKnockback * 0.5f));
            if (Cfg.eBurstRadius <= 0f || (health != null && health.IsDown)) return;
            Vector2 at = Body;
            float burstRadius = Cfg.eBurstRadius * power.RangeMul;
            float size = burstRadius * 2f;
            ItemFxArt.PlayBurst(at, size, Cfg.skillColor, 0.25f);
            CastStarted?.Invoke(CastKind.Burst, at, motor.Aim, size, 0);
            CombatQuery.FindTargets(at, burstRadius, motor.Aim, 360f, Team.Player, targets);
            float dealt = 0f;
            foreach (var t in targets)
            {
                Vector2 away = t.HitPoint - at;
                float amount = CritTag(Outgoing(Cfg.eBurstDamage + power.AddDamage, DamageKind.Magic) * power.DamageMul);
                dealt += amount;
                Deal(t, new DamageInfo
                {
                    Amount = amount,
                    Knockback = (away.sqrMagnitude > 0.001f ? away.normalized : motor.Aim) * Cfg.eBurstKnockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
            }
            if (targets.Count > 0)
            {
                GainUlt(targets.Count);
                Lifesteal(dealt);
                DoHitStop(Cfg.heavyHitStop, targets);
            }
        }

        /// <summary>키워드(연성)의 이어지는 E: 둥글게 한 번 더 벤다. fixedPoint가 아니면 그때의 몸 위치에서.</summary>
        IEnumerator EchoBurst(float delay, Vector2 at, bool fixedPoint, float radius, float damage, float knockback)
        {
            yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;
            if (!fixedPoint) at = Body;
            float size = radius * 2f;
            ItemFxArt.PlayBurst(at, size, Cfg.skillColor, 0.2f);
            CastStarted?.Invoke(CastKind.Burst, at, motor.Aim, size, 0);
            CombatQuery.FindTargets(at, radius, motor.Aim, 360f, Team.Player, targets);
            DealToTargets(targets, damage, DamageKind.Magic, knockback, motor.Aim, Cfg.attackHitStop, false);
        }

        // ---- 대시(Space) 피해: 대시로 지나간 적을 때리는 형태 ----
        void OnDashed(Vector2 dir)
        {
            if (motor.IsRemote || DashDamage <= 0f) return;
            dashHitOnce.Clear();
            Vector2 mid = Body + dir * (Cfg.dashDistance * 0.5f);
            SlashVfx.Spawn(mid, dir, DashSlashScale, Cfg.skillColor, 0.18f);
            CastStarted?.Invoke(CastKind.DashSlash, mid, dir, DashSlashScale, 0);
        }

        /// <summary>대시 피해 이펙트의 크기.</summary>
        const float DashSlashScale = 1.6f;

        void FixedUpdate()
        {
            if (motor.IsRemote) return;
            if (eActive) Sweep(Cfg.eRadius * ePower.RangeMul * GiantArea, Cfg.eDamage + ePower.AddDamage, DamageKind.Magic, Cfg.eKnockback, eHitOnce, ePower.DamageMul * GiantDamage);
            else if (DashDamage > 0f && motor.IsDashing) Sweep(Cfg.dashHitRadius, DashDamage, DamageKind.Physical, Cfg.dashKnockback, dashHitOnce);
        }

        /// <summary>대시 피해: 형태 수치 + 아이템(혜성의 심장, 물리공격력 기본값의 %).</summary>
        float DashDamage => Cfg.dashDamage + PlayerBonuses.BaseAttack * (motor.Bonuses.DashPiercePercent + motor.Bonuses.SynergyDashDamagePercent) / 100f;

        /// <summary>움직이는 동안 몸 주변의 적을 때린다. 한 번 움직일 때 같은 적은 한 번만 맞는다.</summary>
        void Sweep(float radius, float damage, DamageKind kind, float knockback, HashSet<IDamageable> hitOnce, float damageMul = 1f)
        {
            CombatQuery.FindTargets(Body, radius, motor.Aim, 360f, Team.Player, targets);
            int hits = 0;
            float dealt = 0f;
            foreach (var t in targets)
            {
                if (!hitOnce.Add(t)) continue;
                Vector2 side = t.HitPoint - Body;
                float amount = CritTag(Outgoing(damage, kind) * damageMul);
                dealt += amount;
                Deal(t, new DamageInfo
                {
                    Amount = amount,
                    Knockback = (side.sqrMagnitude > 0.001f ? side.normalized : motor.Aim) * knockback,
                    SourceTeam = Team.Player,
                    Source = gameObject
                });
                hits++;
            }
            if (hits > 0)
            {
                GainUlt(hits);
                Lifesteal(dealt);
                DoHitStop(Cfg.attackHitStop, targets);
            }
        }

        // ---- R: 검기 강화 (기획서 12/3 Q9) ----
        void TryUlt()
        {
            if (Cfg.ultKind == UltKind.Meteors) TryUltMeteors();
            else TryUltBuff();
        }

        /// <summary>
        /// R 검기 강화: ultBuffDuration초 동안 기본 공격을 할 때마다 검기가 나가 추가 피해를 준다.
        /// 키워드 규칙도 검기에 적용된다 (NK 12/3): 연성은 이어지는 타격에도 검기가 나가고, 거성은 검기가 크고 세고 느리다.
        /// TEMP 규칙(미정): 강화 중에는 R 게이지가 차지 않는다. 쓰러지면 강화가 끝난다.
        /// </summary>
        void TryUltBuff()
        {
            if (!UltReady || ForcedBlock) return;
            motor.EndDash_TEMP(); // TEMP(시험): 구르기의 끝부분이면 구르기를 끝내고 바로 쓴다
            UltGauge = 0f;
            motor.PlayAction(PlayerAction.Ult, UltBuffCastTime, UltBuffMoveMultiplier);
            HoldAttackForCast_TEMP(UltBuffCastTime);
            var power = Hooks != null ? Hooks.BeginSkill(SkillSlot.R) : SkillPower.None;
            Hooks?.OnAttackUsed(true);
            Vector2 center = transform.position;
            StartUltBuff(Cfg.ultBuffDuration);
            ultPower = power;
            CastStarted?.Invoke(CastKind.UltBuff, Body, motor.Aim, Cfg.ultBuffDuration, 0);
            Hooks?.OnUlt(center, motor.Aim);
            Hooks?.OnSkillUsed(SkillSlot.R, center, power);
        }

        /// <summary>검기 강화를 켠다 (시작 이펙트 포함). 다른 PC의 복사본에서도 표시용으로 부른다.</summary>
        void StartUltBuff(float duration)
        {
            ultBuffUntil = Time.time + Mathf.Max(0f, duration);
            nextUltAuraAt = Time.time + UltAuraInterval;
            ultPower = SkillPower.None;
            if (!HideLocalUltVfx && !RemoteFxHidden) RingBurstVfx.Spawn(Body, UltStartRingSize, RemoteDim(Cfg.skillColor), 0.35f);
        }

        /// <summary>검기 강화 중: 몸 주변에 고리를 주기적으로 그려 켜져 있음을 보여 준다 (모든 PC). 시간이 다 되거나 쓰러지면 끝낸다.</summary>
        void TickUltBuff()
        {
            if (ultBuffUntil <= 0f) return;
            if (Time.time >= ultBuffUntil || (health != null && health.IsDown))
            {
                ultBuffUntil = 0f;
                ultPower = SkillPower.None;
                return;
            }
            if (Time.time < nextUltAuraAt) return;
            nextUltAuraAt = Time.time + UltAuraInterval;
            if (!HideLocalUltVfx && !RemoteFxHidden) RingBurstVfx.Spawn(Body, UltAuraRingSize, RemoteDim(Cfg.skillColor), UltAuraInterval);
        }

        /// <summary>
        /// 검기 강화 중 기본 공격에서 나가는 검기 하나. R이라서 피해는 마법공격력에 비례한다.
        /// damageMul: 첫 타는 1, 키워드(연성)의 이어지는 타격은 이어지는 피해 비율. 키워드(거성): 크고 세고 느린 검기.
        /// </summary>
        void FireUltWave(Vector2 from, Vector2 aim, float damageMul)
        {
            var power = ultPower.RangeMul > 0f ? ultPower : SkillPower.None;
            float amount = CritTag(Outgoing(Cfg.ultWaveDamage + power.AddDamage, DamageKind.Magic) * power.DamageMul * GiantDamage * damageMul);
            float size = UltWaveScale * power.RangeMul * GiantArea;
            var wave = CrescentWave.Spawn(from, aim, Cfg.qSpeed / GiantSlow, Cfg.ultWaveRange * power.RangeMul, Cfg.ultWaveRadius * power.RangeMul * GiantArea,
                new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject },
                UltWaveKnockback, hits => Lifesteal(amount * hits), false, Cfg.skillColor, size);
            Attach(wave, false);
            WaveSpawned?.Invoke(wave, CastKind.UltWave);
            CastStarted?.Invoke(CastKind.UltWave, from, aim, size, 0);
        }

        // TEMP: 검기 강화의 동작 시간과 이펙트(도형) 크기 (기획에 값 없음)
        const float UltBuffCastTime = 0.4f;
        const float UltBuffMoveMultiplier = 0.3f;
        const float UltStartRingSize = 3.2f;
        const float UltAuraRingSize = 1.6f;
        const float UltAuraInterval = 0.5f;
        const float UltWaveScale = 0.8f;
        const float UltWaveKnockback = 0.2f;

        // ---- R: 유성우 (예전 구성. ultKind가 Meteors일 때만) ----
        void TryUltMeteors()
        {
            if (!UltReady || motor.IsForcedMoving) return;
            UltGauge = 0f;
            motor.PlayAction(PlayerAction.Ult, 0.5f, 0f);
            motor.AddInvulnerable(0.5f);
            int seed = Random.Range(int.MinValue, int.MaxValue);
            Vector2 center = transform.position;
            var power = Hooks != null ? Hooks.BeginSkill(SkillSlot.R) : SkillPower.None;
            Hooks?.OnAttackUsed(true);
            SpawnMeteors(center, seed, false, power);
            CastStarted?.Invoke(CastKind.Meteors, center, motor.Aim, 1f, seed);
            // 키워드(연성): 유성우가 한 차례 더 쏟아진다
            for (int k = 1; k <= Echoes; k++) StartCoroutine(UltEcho((Cfg.ultDuration + 0.2f) * k, center, unchecked(seed + k * 7919), power));
            Hooks?.OnUlt(center, motor.Aim);
            Hooks?.OnSkillUsed(SkillSlot.R, center, power);
        }

        IEnumerator UltEcho(float delay, Vector2 center, int seed, SkillPower power)
        {
            yield return new WaitForSeconds(delay);
            if (health != null && health.IsDown) yield break;
            if (power.RangeMul <= 0f) power = SkillPower.None;
            if (EchoMirror) center = Body; // 은하 기사: 분신의 유성우는 지금 내 자리에 쏟아진다
            power.DamageMul *= EchoDamage;
            SpawnMeteors(center, seed, false, power);
            CastStarted?.Invoke(CastKind.Meteors, center, motor.Aim, 1f, seed);
        }

        /// <summary>같은 씨앗이면 모든 PC에서 같은 자리에 유성이 떨어진다. 키워드(거성): 유성이 적고 크고 세다.</summary>
        void SpawnMeteors(Vector2 center, int seed, bool cosmetic, SkillPower power = default)
        {
            if (power.RangeMul <= 0f) power = SkillPower.None;
            var rng = new System.Random(seed);
            float amount = cosmetic ? 0f : CritTag(Outgoing(Cfg.ultDamage + power.AddDamage, DamageKind.Magic) * power.DamageMul * GiantDamage);
            var dmg = new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject };
            System.Action<int> onHit = null;
            if (!cosmetic) onHit = hits => Lifesteal(amount * hits);
            int meteors = Mathf.Max(1, Mathf.RoundToInt(Cfg.ultMeteorCount / GiantDamage));
            for (int i = 0; i < meteors; i++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = Mathf.Sqrt((float)rng.NextDouble()) * Cfg.ultArea * power.RangeMul;
                Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                float delay = Cfg.ultDuration * i / Mathf.Max(1, meteors);
                var meteor = MeteorStrike.Spawn(p, delay, Cfg.ultTelegraph * GiantSlow, Cfg.ultMeteorRadius * power.RangeMul * GiantArea, dmg, Cfg.ultKnockback, Cfg.ultHitStop, cosmetic, onHit);
                if (!cosmetic) meteor.TargetHit = (t, a) => Hooks?.OnDealtHit(t, a, false);
            }
        }

        /// <summary>다른 사람의 플레이어(복사본)이고, 옵션 '다른 사람 이펙트'가 꺼져 있는지.</summary>
        bool RemoteFxHidden => motor != null && motor.IsRemote && OtherPlayerFx.Hidden;

        /// <summary>다른 사람의 플레이어(복사본)면 옵션 '다른 사람 이펙트'에 맞춰 이펙트 색을 옅게 한다.</summary>
        Color RemoteDim(Color c) => motor != null && motor.IsRemote ? OtherPlayerFx.Dim(c) : c;

        /// <summary>
        /// 다른 사람이 쓴 공격의 이펙트만 보여 준다 (피해 없음). PlayerNetwork가 부른다.
        /// 옵션 '다른 사람 이펙트'가 '끔'이면 그리지 않고, '줄임'이면 옅게 그린다. R 강화 상태(UltBuff)는 그래도 켠다.
        /// </summary>
        public void PlayCastVisual(CastKind kind, Vector2 position, Vector2 aim, float scale, int seed)
        {
            if (OtherPlayerFx.Hidden && kind != CastKind.UltBuff) return;
            Color F(Color c) => OtherPlayerFx.Dim(c);
            switch (kind)
            {
                case CastKind.Slash:
                    // 다른 이펙트(별의 아이 별자리 검 등)가 대신 그리면 기본 베기는 그리지 않는다.
                    if (!HideLocalSlashVfx) SlashVfx.Spawn(position, aim, scale, F(Cfg.slashColor), 0.12f);
                    break;
                case CastKind.CrescentWave:
                    int count = Mathf.Max(1, Cfg.qWaveCount);
                    for (int i = 0; i < count; i++)
                    {
                        var qWave = CrescentWave.Spawn(position, WaveDirection(aim, i, count), Cfg.qSpeed, Cfg.qRange, Cfg.qRadius,
                            new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, F(Cfg.skillColor));
                        WaveSpawned?.Invoke(qWave, CastKind.CrescentWave);
                    }
                    break;
                case CastKind.DashSlash:
                    SlashVfx.Spawn(position, aim, scale, F(Cfg.skillColor), 0.2f);
                    break;
                case CastKind.ItemSlash:
                    SlashVfx.Spawn(position, aim, scale, F(FxColorOf((FxColor)seed)), ItemSlashLife);
                    break;
                case CastKind.Meteors:
                    SpawnMeteors(position, seed, true);
                    break;
                case CastKind.Burst:
                    ItemFxArt.PlayBurst(position, scale, F(Cfg.skillColor), 0.25f);
                    break;
                case CastKind.SpinSlash:
                    RingBurstVfx.Spawn(position, scale, F(Cfg.slashColor), 0.18f);
                    break;
                case CastKind.AttackWave:
                    CrescentWave.Spawn(position, aim, Cfg.qSpeed, Cfg.attackWaveRange, Cfg.attackWaveRadius,
                        new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, F(Cfg.slashColor), scale);
                    break;
                case CastKind.ItemWave:
                    var iWave = CrescentWave.Spawn(position, aim, Cfg.qSpeed, ItemWaveRange, ItemWaveRadius,
                        new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, F(Cfg.slashColor), scale);
                    ItemFxArt.DressItemWave(iWave, ItemWaveScale, true);
                    break;
                case CastKind.IceShards:
                    int shards = Mathf.Max(1, Mathf.RoundToInt(scale));
                    for (int i = 0; i < shards; i++)
                        IceShard.Spawn(position, FanDirection(aim, i, shards, IceFanAngle), IceSpeed, IceRange, IceRadius,
                            new DamageInfo { SourceTeam = Team.Player }, 0f, null, true);
                    break;
                case CastKind.StarBurst:
                    SpawnStarBurst(position, Mathf.Max(1, Mathf.RoundToInt(scale)), 0f, null);
                    break;
                case CastKind.Beam:
                    LineVfx.Spawn(position, aim, scale, BeamHalfWidth * 2f, F(Cfg.slashColor), 0.15f);
                    break;
                case CastKind.ItemMeteor:
                    MeteorStrike.Spawn(position, 0f, Mathf.Max(0.05f, seed / 1000f), scale, new DamageInfo { SourceTeam = Team.Player }, 0f, 0f, true);
                    break;
                case CastKind.Area:
                    AreaVfx.Spawn(position, scale, F(FxColorOf((FxColor)(seed / 100000))), (seed % 100000) / 1000f);
                    break;
                case CastKind.ItemRing:
                    RingBurstVfx.SpawnItem(position, scale, F(FxColorOf((FxColor)seed)), 0.25f);
                    break;
                case CastKind.Heal:
                    if (!HideLocalHealVfx) RingBurstVfx.Spawn(position, scale, F(HealColor), HealRingLife);
                    break;
                case CastKind.UltBuff:
                    StartUltBuff(scale);
                    break;
                case CastKind.UltWave:
                    var uWave = CrescentWave.Spawn(position, aim, Cfg.qSpeed / GiantSlow, Cfg.ultWaveRange, Cfg.ultWaveRadius,
                        new DamageInfo { SourceTeam = Team.Player }, 0f, null, true, F(Cfg.skillColor), scale);
                    WaveSpawned?.Invoke(uWave, CastKind.UltWave);
                    break;
            }
        }

        /// <summary>
        /// 별 count개를 사방으로 고르게 쏜다 (아이템 북두칠성 검집). amount가 0이면 보여 주기만 한다.
        /// </summary>
        public void SpawnStarBurst(Vector2 from, int count, float amount, System.Action<IDamageable, float> onTarget)
        {
            bool cosmetic = amount <= 0f;
            // 12/8 그림: 시작 섬광 + 혜성 별 (ItemFxArt, 별 폭발 C). 그림이 없으면 예전 코드 별.
            var comet = ItemFxArt.Comet;
            ItemFxArt.PlayStarFlash(from);
            for (int i = 0; i < count; i++)
            {
                float a = 90f + 360f * i / count;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                var star = IceShard.Spawn(from, dir, StarSpeed, StarRange, IceRadius,
                    new DamageInfo { Amount = amount, SourceTeam = Team.Player, Source = gameObject }, 0.3f, null, cosmetic);
                if (comet != null) star.SetLook(comet, Color.white);
                else star.SetLook(ProceduralSprites.Star(11), FxColorOf(FxColor.Star));
                if (!cosmetic)
                {
                    star.TargetHit = onTarget;
                    if (Hooks != null) star.Homing = Hooks.Homing;
                }
            }
        }

        // TEMP: 아이템 별의 속도·거리 (기획에 값 없음)
        const float StarSpeed = 8f;
        const float StarRange = 4.5f;

        /// <summary>아이템 효과의 이펙트를 다른 PC에도 보낸다 (ItemEffects가 부른다).</summary>
        public void Broadcast(CastKind kind, Vector2 position, Vector2 aim, float scale, int seed) => CastStarted?.Invoke(kind, position, aim, scale, seed);

        /// <summary>
        /// 아이템 보너스를 넣은 피해: 공격력(물리·마법) 배율, 공격 축 %, 피해증폭을 곱하고, 치명타 확률로 치명타 배율을 곱한다.
        /// </summary>
        public float Outgoing(float baseDamage, DamageKind kind)
        {
            var b = motor.Bonuses;
            float amount = baseDamage * (kind == DamageKind.Magic ? b.MagicMultiplier : b.PhysicalMultiplier);
            amount *= 1f + b.DamagePercent / 100f;
            amount *= 1f + (b.DamageAmpPercent + b.TempDamageAmpPercent) / 100f;
            amount *= 1f + b.SynergyDamageAmpPercent / 100f; // 시너지(공허): 주는 피해 +%
            bool crit = forceCritNow || (Hooks != null && Hooks.ConsumeForcedCrit()); // forceCritNow: 가득 모은 강공격 (12/8 아이템)
            if (!crit && b.CritChancePercent > 0f && Random.value * 100f < b.CritChancePercent) crit = true;
            if (crit)
            {
                amount *= b.TotalCritMultiplier * (forceCritNow ? 1f + forceCritBonus / 100f : 1f);
                Hooks?.OnCrit();
            }
            LastOutgoingCrit = crit;
            return Mathf.Max(0f, amount);
        }

        /// <summary>바로 전 Outgoing이 치명타였는지 (피해 숫자용).</summary>
        public bool LastOutgoingCrit { get; private set; }

        /// <summary>
        /// 피해 숫자: 바로 전 Outgoing이 치명타면, 배율을 다 곱한 최종 피해값을 적어 둔다.
        /// 적이 이 값으로 맞으면 치명타 숫자로 띄운다 (공용 DamageInfo를 바꾸지 않으려고 값으로 맞춘다). 값은 그대로 돌려준다.
        /// </summary>
        float CritTag(float amount)
        {
            if (LastOutgoingCrit) DamageNumbers.MarkCrit(amount);
            return amount;
        }

        /// <summary>아이템 발동 피해: 공격력의 percent%. (예: 마법공격력 40%)</summary>
        public float ProcAmount(float percent, DamageKind kind) => CritTag(Outgoing(PlayerBonuses.BaseAttack * percent / 100f, kind));

        /// <summary>흡혈: 준 피해의 일부만큼 체력을 회복한다.</summary>
        void Lifesteal(float dealt)
        {
            float percent = motor.Bonuses.LifestealPercent + motor.Bonuses.TempLifestealPercent;
            if (percent > 0f && health != null) health.Heal(dealt * percent / 100f);
        }

        // ---- 스타더스트 ----

        void RegenStardust()
        {
            if (stardust < 0f) stardust = StardustMax;
            float regen = Cfg.stardustRegen * (1f + motor.Bonuses.StardustRegenPercent / 100f);
            stardust = Mathf.Min(StardustMax, stardust + regen * Time.deltaTime);
        }

        /// <summary>Q·E를 눌렀는데 스타더스트가 모자라서 나가지 않았을 때 (HUD가 별가루 칸을 깜빡인다, 12/5 NK).</summary>
        public event Action<SkillSlot> StardustShort;

        /// <summary>스타더스트를 쓴다. 모자라면 쓰지 않고 false.</summary>
        bool SpendStardust(float cost)
        {
            if (stardust < 0f) stardust = StardustMax;
            if (stardust < cost) return false;
            stardust -= cost;
            return true;
        }

        /// <summary>스타더스트를 더한다 (아이템 효과).</summary>
        public void AddStardust(float amount)
        {
            if (stardust < 0f) stardust = StardustMax;
            stardust = Mathf.Clamp(stardust + amount, 0f, StardustMax);
        }

        /// <summary>다른 스킬의 재사용 대기시간을 seconds만큼 줄인다 (시너지 성운 4단). except 칸은 빼고.</summary>
        public void ReduceSkillCooldowns(float seconds, SkillSlot except)
        {
            if (seconds <= 0f) return;
            if (except != SkillSlot.Q) qReadyAt -= seconds;
            if (except != SkillSlot.E && eUsed > 0) eRechargeLeft -= seconds;
        }

        /// <summary>스타더스트를 가득 채운다 (아이템 효과, 새 판).</summary>
        public void FillStardust() => stardust = StardustMax;

        /// <summary>
        /// 판이 시작하거나 끝날 때 (마을로 돌아옴): 스킬 상태를 처음으로 돌린다. 스타더스트 가득, R 게이지 0, R 검기 강화 끝,
        /// Q·E 재사용 대기시간 없음, 모으던 강공격 취소. 12/9 NK "던전을 다 돌고 마을로 오면 초기화가 제대로 안 된다":
        /// 예전에는 R 게이지와 대기시간이 마을과 다음 판까지 그대로 남았다.
        /// </summary>
        public void ResetRun()
        {
            stardust = StardustMax;
            UltGauge = 0f;
            ultBuffUntil = 0f;
            ultPower = SkillPower.None;
            qReadyAt = 0f;
            eUsed = 0;
            eRechargeLeft = 0f;
            charging = false;
            heavyWant = false;
            qWantUntil = eWantUntil = ultWantUntil = attackWantUntil = heavyWantUntil = 0f;
        }

        /// <summary>R 게이지를 최대치의 percent%만큼 채운다 (소모품). 이미 가득 차 있으면 false.</summary>
        public bool AddUltGaugePercent(float percent)
        {
            if (UltGauge >= Cfg.ultGaugeMax) return false;
            UltGauge = Mathf.Min(Cfg.ultGaugeMax, UltGauge + Cfg.ultGaugeMax * percent / 100f);
            return true;
        }

        void GainUlt(int hits)
        {
            if (UltBuffActive) return; // TEMP 규칙(미정): 검기 강화 중에는 R 게이지가 차지 않는다
            UltGauge = Mathf.Min(Cfg.ultGaugeMax, UltGauge + hits * Cfg.ultGainPerHit);
        }

        void OnDrawGizmosSelected()
        {
            if (motor == null || motor.Config == null) return;
            Gizmos.color = Color.red;
            Vector2 aim = Application.isPlaying ? motor.Aim : Vector2.right;
            Gizmos.DrawWireSphere(Body + aim * reachOffset, motor.Config.attackRange);
        }
    }
}
