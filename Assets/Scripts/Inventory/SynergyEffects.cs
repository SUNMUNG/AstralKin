using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 시너지 6종의 효과 (12/2 NK, 네이밍 시안 2절).
    /// - 시너지 번호: 0 별, 1 달, 2 오로라, 3 성운, 4 태양, 5 공허 (= 태그 번호 - 1). 줄기 위치와는 상관없다 (12/2).
    /// - 지름 한 줄(마주 보는 두 줄기 + 핵 = 9칸)에 같은 시너지 아이템이 몇 개 모였는지로 단계(2~9단)가 정해진다 (12/8 NK, OrbitInventory.SynergyTier).
    /// - 효과는 9단이 예전 5단이 되게 너프했다. 아래 수치 배열과 설명은 예전 단계(2~5) 기준이고, StageOf로 바꿔 읽는다.
    /// - 시너지는 한 번에 하나만 켜진다 (12/4 NK): 먼저 켜진 시너지가 꺼질 때까지 나머지는 잠겨서 단계가 0으로 들어온다.
    /// - 인벤토리가 궤도가 바뀔 때마다 Rebuild로 단계를 넣는다. 전투·체력·이동에는 ItemEffects(전투 끼어들기)와 PlayerHealth·PlayerMotor의 연결 지점으로 끼어든다.
    /// 이 PC가 조종하는 플레이어에서만 돈다. 다른 PC에는 PlayerCombat.Broadcast로 이펙트만 보낸다.
    /// TEMP: 문서에 없는 거리·크기·화상 피해·지속 시간은 미정이라 임시값이다. 그림은 코드로 그린 도형이다 (최종 이펙트 그림은 SH).
    /// </summary>
    public class SynergyEffects : MonoBehaviour
    {
        /// <summary>이 PC가 조종하는 플레이어의 시너지.</summary>
        public static SynergyEffects Local => PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<SynergyEffects>() : null;

        /// <summary>시너지 이름 (시너지 번호 순서).</summary>
        public static readonly string[] Names = { "별", "달", "오로라", "성운", "태양", "공허" };

        public const int Star = 0, Moon = 1, Aurora = 2, Nebula = 3, Sun = 4, Void = 5;

        /// <summary>단계별 설명 [시너지][단계 - 2]. 인벤토리 화면에서 시너지 이름을 누르면 보인다.</summary>
        public static readonly string[][] Descriptions =
        {
            new[]
            {
                "근접 적중 때 작은 별 2개가 4초 동안 주위를 돈다 (공격력 20%)",
                "별 3개, 30%. 계속 때리면 별이 빨라진다 (최대 1.5배)",
                "별 4개, 40%. 별에 닿은 적은 표식 (내 근접 피해 +15%), 별이 적 탄을 하나씩 막는다",
                "별 6개, 50%. 강공격이 맞으면 별이 터지며 범위 피해 (150%)",
            },
            new[]
            {
                "5초 동안 맞지 않으면 은신 (적이 노리지 않는다). 은신 중 첫 공격은 치명타",
                "4초. 은신 중 이동속도 +20%",
                "3초. 은신 공격 치명타 피해 +50%, 1.5초 둔화. 처치하면 1초 만에 다시 은신",
                "2초. 은신 공격이 주변 적 모두를 벤다 (120%). 풀린 뒤 2초 동안 받는 피해 -30%",
            },
            new[]
            {
                "맞아도 경직이 없다. 대시 거리 +20%, 대시로 통과한 적에게 40%",
                "대시 거리 +35%, 60%. 대시 대기시간 -20%, 대시 중 투사체 통과",
                "대시 3회. 대시가 지나간 길에 별빛 자국 1.5초",
                "대시 거리 +50%, 100%. 끝난 자리의 적을 0.8초 띄운다. 1초 동안 받는 피해 -40%",
            },
            new[]
            {
                "스킬마다 마력 +1, 5칸이 차면 다음 스킬 강화 (범위 +30%, 마법공격력 30% 추가). 마법공격력 +5%",
                "마력 4칸, 범위 +40%, 50%. 강화 스킬 자리에 성운 구름 2초",
                "마법공격력 +10%. 강화 스킬이 다른 스킬 대기시간 -1초. 기본 공격 적중 15%로 마력 +1",
                "마력 3칸, 범위 +60%, 80%. 강화 스킬 뒤 성운 폭발 (100%)",
            },
            new[]
            {
                "25초마다 최대 체력 10% 보호막. 깨지면 주변 적에게 열기 피해 (최대 체력 15%)",
                "22초, 15%. 보호막이 있는 동안 받는 피해 -10%. 열기 25% + 화상 2초",
                "18초, 20%, 2겹까지. 깨지면 0.5초 무적",
                "15초, 25%. 열기 40% (넓게) + 화상 3초. 체력 30% 아래면 바로 2겹 (방마다 1번)",
            },
            new[]
            {
                "공격 때 최대 체력 1%, 스킬 때 3%를 쓴다. 주는 피해 +20%",
                "피해 +35%. 체력 50% 아래면 +15% 더",
                "피해 +50%. 쓴 체력이 최대 체력 30%만큼 쌓이면 다음 스킬 피해 2배",
                "쓰는 체력 2%·5%, 피해 +80%. 체력 25% 아래면 피해 증가 2배, 처치 때 최대 체력 5% 회복",
            },
        };

        // ---- 단계별 수치 (배열 번호 = 단계, 0·1은 쓰지 않음). 문서 값 그대로, 문서에 없는 칸은 TEMP ----
        // 별
        static readonly int[] StarCount = { 0, 0, 2, 3, 4, 6 };
        static readonly float[] StarDamage = { 0, 0, 20, 30, 40, 50 };       // 물리공격력 %
        const float StarSeconds = 4f;
        const float StarHitCooldown = 0.5f;
        const float StarRadius = 1.2f;            // TEMP
        const float StarRadiusWide = 1.6f;        // TEMP: 5단 "조금 넓어짐"
        const float StarDegreesPerSecond = 200f;  // TEMP
        const float StarSize = 0.3f;              // TEMP
        const float StarMaxSpeedUp = 1.5f;
        const float StarSpeedUpPerHit = 0.1f;     // TEMP: 근접 적중마다 +0.1배
        const float StarMarkSeconds = 3f;         // TEMP
        const float StarMarkBonus = 15f;          // 표식 있는 적에게 근접 피해 +15%
        const float StarBlockRespawn = 2f;
        const float StarBurstDamage = 150f;       // 물리공격력 %
        const float StarBurstRadius = 2.6f;       // TEMP
        const float StarRegatherSeconds = 1f;
        // 달
        static readonly float[] MoonDelay = { 0, 0, 5, 4, 3, 2 };
        const float MoonStealthSpeed = 20f;       // 3단부터 은신 중 이동속도 +%
        const float MoonCritBonus = 50f;          // 4단부터 은신 공격 치명타 피해 +%
        const float MoonSlowSeconds = 1.5f;
        const float MoonSlowStrength = 0.4f;      // TEMP: 둔화 40%
        const float MoonRestealthSeconds = 1f;
        const float MoonSlashDamage = 120f;       // 5단 달빛 베기 (물리공격력 %, 치명타)
        const float MoonSlashRadius = 2.2f;       // TEMP
        const float MoonGuardSeconds = 2f;
        const float MoonGuardPercent = 30f;
        const float MoonStrikeWindow = 0.35f;     // TEMP: 은신 공격 한 번이 이어지는 시간 (기본 공격 판정까지)
        const float StealthAlpha = 0.35f;
        // 오로라
        static readonly float[] AuroraDashDistance = { 0, 0, 20, 35, 35, 50 };   // % (4단은 문서에 없어 3단 값 유지, TEMP)
        static readonly float[] AuroraPassDamage = { 0, 0, 40, 60, 60, 100 };    // 물리공격력 % (4단 TEMP)
        const float AuroraCooldownCut = 20f;      // 3단부터 대시 재사용 -20%
        const int AuroraDashCharges = 3;          // 4단부터
        const float AuroraTrailSeconds = 1.5f;
        const float AuroraTrailDamage = 30f;      // TEMP: 별빛 자국 초당 마법공격력 %
        const float AuroraTrailRadius = 0.6f;     // TEMP
        const float AuroraBurstRadius = 2.2f;     // TEMP
        const float AuroraLiftSeconds = 0.8f;
        const float AuroraGuardSeconds = 1f;
        const float AuroraGuardPercent = 40f;
        // 성운
        static readonly int[] NebulaManaMax = { 0, 0, 5, 4, 4, 3 };
        static readonly float[] NebulaRange = { 0, 0, 30, 40, 40, 60 };         // 강화 스킬 범위 +% (4단 TEMP)
        static readonly float[] NebulaBonus = { 0, 0, 30, 50, 50, 80 };         // 강화 스킬 피해 + 마법공격력 % (4단 TEMP)
        static readonly float[] NebulaMagic = { 0, 0, 5, 5, 10, 10 };           // 마법공격력 +% (3단·5단 TEMP)
        const float NebulaCloudSeconds = 2f;
        const float NebulaCloudDamage = 20f;      // 초당 마법공격력 %
        const float NebulaCloudRadius = 1.2f;     // TEMP
        const float NebulaCooldownCut = 1f;       // 4단부터 다른 스킬 대기시간 -1초
        const float NebulaBasicChance = 15f;      // 4단부터 기본 공격 적중 때 마력 +1 확률
        const float NebulaBlastDamage = 100f;     // 5단 마무리 폭발 (마법공격력 %)
        const float NebulaBlastRadius = 2.2f;     // TEMP
        const float NebulaBlastDelay = 0.4f;      // TEMP: 강화 스킬이 끝난 뒤
        // 태양
        static readonly float[] SunInterval = { 0, 0, 25, 22, 18, 15 };
        static readonly float[] SunShield = { 0, 0, 10, 15, 20, 25 };           // 최대 체력 %
        static readonly int[] SunLayers = { 0, 0, 1, 1, 2, 2 };
        static readonly float[] SunHeat = { 0, 0, 15, 25, 25, 40 };             // 열기 피해 = 최대 체력 % (4단 TEMP)
        static readonly float[] SunHeatRadius = { 0, 0, 2f, 2f, 2f, 3f };       // TEMP (5단 "더 넓은 범위")
        static readonly float[] SunBurnSeconds = { 0, 0, 0, 2, 2, 3 };
        const float SunBurnDamage = 20f;          // TEMP: 화상 초당 마법공격력 %
        const float SunGuardPercent = 10f;        // 3단부터 보호막이 있는 동안 받는 피해 -10%
        const float SunBreakInvulnerable = 0.5f;  // 4단부터
        const float SunEmergencyHealth = 30f;     // 5단: 체력 30% 아래
        // 공허
        static readonly float[] VoidAttackCost = { 0, 0, 1, 1, 1, 2 };          // 최대 체력 %
        static readonly float[] VoidSkillCost = { 0, 0, 3, 3, 3, 5 };
        static readonly float[] VoidDamage = { 0, 0, 20, 35, 50, 80 };          // 주는 피해 +%
        const float VoidLowBonus = 15f;           // 3단부터 체력 50% 아래 피해 +15%
        const float VoidGaugeFull = 30f;          // 4단부터 소모한 체력이 최대 체력 30%만큼 쌓이면 다음 스킬 2배
        const float VoidKillHeal = 5f;            // 5단: 체력 25% 아래에서 처치하면 최대 체력 5%

        PlayerMotor motor;
        PlayerCombat combat;
        PlayerHealth health;
        SpriteRenderer bodySprite;
        readonly int[] tier = new int[OrbitInventory.SynergyCount];   // 보이는 단계 (2~9)
        readonly List<IDamageable> scratch = new List<IDamageable>();

        bool Active => motor != null && !motor.IsRemote && PlayerMotor.Local == motor;

        /// <summary>그 시너지의 보이는 단계 (0 = 없음, 2~9). 화면에 쓰는 값이다.</summary>
        public int DisplayTier(int synergy) => synergy >= 0 && synergy < tier.Length ? tier[synergy] : 0;

        /// <summary>
        /// 그 시너지 효과의 단계 (0 = 없음, 2~5 = 예전 단계 기준). 효과가 새로 붙는 문턱(≥3, ≥4, ≥5)은 이 값으로 본다.
        /// 12/8 NK: 단계가 9단까지 늘면서 효과를 너프했다. 보이는 2·4·6·9단이 예전 2·3·4·5단 효과다 (StageOf).
        /// </summary>
        public int Tier(int synergy) => Mathf.FloorToInt(StageOf(DisplayTier(synergy)));

        // ---- 9단 너프 (12/8 NK: "9단이 됐을 때 지금 5단 정도", TEMP) ----
        // 보이는 단계 → 예전 단계 (소수). 2단 = 예전 2단, 4단 = 3단, 6단 = 4단, 9단 = 5단. 사이 단계는 수치만 비례해서 오른다.
        // 같은 아이템 수로 보면 전체가 약해졌다 (예: 5개면 예전 5단 → 이제 예전 3.5단 정도).
        static readonly float[] StageByTier = { 0f, 0f, 2f, 2.5f, 3f, 3.5f, 4f, 4.33f, 4.67f, 5f };

        /// <summary>보이는 단계(0~9)를 예전 단계(0, 2~5, 소수)로 바꾼다.</summary>
        public static float StageOf(int displayTier) =>
            displayTier < OrbitInventory.MinSynergyTier ? 0f : StageByTier[Mathf.Min(displayTier, StageByTier.Length - 1)];

        /// <summary>예전 단계별 수치 배열(번호 = 예전 단계 0~5)을 지금 단계로 읽는다. 예전 단계 사이는 선형으로 잇는다.</summary>
        float L(float[] byStage, int synergy)
        {
            float st = StageOf(DisplayTier(synergy));
            if (st < OrbitInventory.MinSynergyTier) return byStage[0];
            int lo = Mathf.FloorToInt(st);
            int hi = Mathf.Min(lo + 1, byStage.Length - 1);
            return Mathf.Lerp(byStage[lo], byStage[hi], st - lo);
        }

        /// <summary>보이는 단계(2~9)의 설명. 예전 단계 문턱(2·4·6·9단)은 그 단계 설명, 사이 단계는 아래 문턱 설명 + 수치가 다음 쪽으로 오른다는 말.</summary>
        public static string Describe(int synergy, int displayTier)
        {
            if (synergy < 0 || synergy >= Descriptions.Length || displayTier < OrbitInventory.MinSynergyTier) return "";
            float st = StageOf(displayTier);
            int lo = Mathf.FloorToInt(st);
            string line = Descriptions[synergy][lo - OrbitInventory.MinSynergyTier];
            float frac = st - lo;
            return frac > 0.01f ? $"{line} (수치는 다음 효과 쪽으로 {frac * 100f:0}%)" : line;
        }

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            combat = GetComponent<PlayerCombat>();
            health = GetComponent<PlayerHealth>();
            if (motor != null && motor.Animator != null) bodySprite = motor.Animator.GetComponent<SpriteRenderer>();
            if (health != null)
            {
                health.Absorb = AbsorbHit;
                health.Hurt += OnHurt;
            }
            if (motor != null) motor.Dashed += OnDashed;
        }

        void OnDestroy()
        {
            if (health != null)
            {
                if (health.Absorb == (System.Func<float, float>)AbsorbHit) health.Absorb = null;
                health.Hurt -= OnHurt;
            }
            if (motor != null) motor.Dashed -= OnDashed;
            ClearStars();
            if (sunVfx != null) Destroy(sunVfx.gameObject);
        }

        /// <summary>궤도가 바뀌었을 때 인벤토리가 부른다.</summary>
        public void Rebuild(OrbitInventory orbit)
        {
            for (int s = 0; s < tier.Length; s++) tier[s] = orbit.SynergyTier(s);
            if (Tier(Sun) == 0) sunLayers.Clear();
            if (Tier(Nebula) == 0) mana = 0;
            nebulaMax = Mathf.Max(1, NebulaManaMax[Tier(Nebula)]);
            if (mana > nebulaMax) mana = nebulaMax;
            if (Tier(Moon) == 0) EndStealth();
        }

        /// <summary>새 판: 쌓인 값을 처음으로 돌린다.</summary>
        public void ResetRun()
        {
            mana = 0;
            voidGauge = 0f;
            voidDouble = false;
            sunLayers.Clear();
            sunTimer = 0f;
            sunEmergencyUsed = false;
            EndStealth();
            moonTimer = 0f;
        }

        void Update()
        {
            if (!Active) return;
            float now = Time.time;
            var b = motor.Bonuses;
            bool down = health != null && health.IsDown;

            // 오로라: 무게 없는 몸 (맞아도 경직 없음), 대시 거리·대기시간·횟수, 대시 통과 피해
            int au = Tier(Aurora);
            b.NoHurtStagger = au >= 2;
            b.DashDistancePercent = L(AuroraDashDistance, Aurora);
            b.DashCooldownReductionPercent = au >= 3 ? AuroraCooldownCut : 0f;
            b.MinDashCharges = au >= 4 ? AuroraDashCharges : 0;
            b.SynergyDashDamagePercent = L(AuroraPassDamage, Aurora);
            b.DashFullInvulnerable = au >= 3;

            // 성운: 마법공격력 +%
            b.SynergyMagicAttackPercent = L(NebulaMagic, Nebula);

            // 공허: 주는 피해 +%
            b.SynergyDamageAmpPercent = VoidAmp();

            // 달: 은신 중 이동속도, 은신 공격 치명타 피해, 은신이 풀린 뒤 받는 피해 감소
            b.SynergyMoveSpeedPercent = stealthed && Tier(Moon) >= 3 ? MoonStealthSpeed : 0f;
            b.SynergyCritDamagePercent = now < strikeUntil && strikeTier >= 4 ? MoonCritBonus : 0f;
            float guard = 0f;
            if (now < moonGuardUntil) guard = Mathf.Max(guard, MoonGuardPercent);
            if (now < auroraGuardUntil) guard = Mathf.Max(guard, AuroraGuardPercent);
            if (SunShieldLeft > 0f && Tier(Sun) >= 3) guard = Mathf.Max(guard, SunGuardPercent);
            b.SynergyDamageTakenReductionPercent = guard;

            UpdateMoon(now, down);
            UpdateStars(now, down);
            UpdateSun(down);
        }

        // =====================================================================
        // 전투 끼어들기 (ItemEffects가 PlayerCombat.ICombatHooks에서 넘겨준다)
        // =====================================================================

        /// <summary>은신 공격: 반드시 치명타. 은신 공격 한 번(MoonStrikeWindow) 동안의 모든 타격에 적용된다.</summary>
        public bool ForcedCrit() => Time.time < strikeUntil;

        /// <summary>공격(기본·강공격) 또는 스킬(Q·E·R)을 썼을 때.</summary>
        public void OnAttackUsed(bool skill)
        {
            if (!Active) return;
            // 공허: 쓸 때마다 최대 체력의 일부를 소모
            int vt = Tier(Void);
            if (vt >= 2 && health != null && !health.IsDown)
            {
                float cost = health.MaxHealth * (skill ? L(VoidSkillCost, Void) : L(VoidAttackCost, Void)) / 100f;
                float spent = health.Spend(cost);
                if (vt >= 4 && !voidDouble)
                {
                    voidGauge += spent;
                    if (voidGauge >= health.MaxHealth * VoidGaugeFull / 100f)
                    {
                        voidGauge = 0f;
                        voidDouble = true;
                        Ring(Body, 1.6f, PlayerCombat.FxColor.Void);
                    }
                }
            }
            // 달: 은신 중 첫 공격
            if (stealthed) StealthStrike();
        }

        /// <summary>스킬을 쓰기 직전: 성운 강화와 공허 2배를 정한다 (물어보면 소모된다).</summary>
        public PlayerCombat.SkillPower BeginSkill(PlayerCombat.SkillSlot slot)
        {
            var p = PlayerCombat.SkillPower.None;
            if (!Active) return p;
            int nt = Tier(Nebula);
            if (nt >= 2)
            {
                if (mana >= nebulaMax)
                {
                    mana = 0;
                    p.Empowered = true;
                    p.RangeMul = 1f + L(NebulaRange, Nebula) / 100f;
                    p.BonusMagicPercent = L(NebulaBonus, Nebula);
                }
                else mana++;
            }
            if (voidDouble)
            {
                voidDouble = false;
                p.DamageMul *= 2f;
            }
            return p;
        }

        /// <summary>스킬이 효과를 낸 자리 (Q 날아간 곳, E 끝난 곳, R 가운데).</summary>
        public void OnSkillUsed(PlayerCombat.SkillSlot slot, Vector2 at, PlayerCombat.SkillPower power)
        {
            if (!Active || !power.Empowered) return;
            int nt = Tier(Nebula);
            Ring(at, 2.4f, PlayerCombat.FxColor.Nebula);
            if (nt >= 3) StartCoroutine(Cloud(at, NebulaCloudSeconds, NebulaCloudRadius, NebulaCloudDamage));
            if (nt >= 4) combat.ReduceSkillCooldowns(NebulaCooldownCut, slot);
            if (nt >= 5) StartCoroutine(NebulaBlast(at));
        }

        /// <summary>근접 공격(기본·강공격)이 대상에게 주는 피해 배율 (별 표식).</summary>
        public float MeleeTargetMultiplier(IDamageable target)
        {
            if (target == null || Tier(Star) < 4) return 1f;
            return marks.TryGetValue(target, out var until) && Time.time < until ? 1f + StarMarkBonus / 100f : 1f;
        }

        /// <summary>내 공격이 대상을 맞혔을 때. basic이면 기본 공격.</summary>
        public void OnDealtHit(IDamageable target, float amount, bool basic)
        {
            if (!Active || target == null || target.Team != Team.Enemy) return;
            if (basic) OnMeleeHit(false);
            if (basic && Tier(Nebula) >= 4 && mana < nebulaMax && Random.value * 100f < NebulaBasicChance) mana++;
            // 달 4단: 은신 공격에 맞은 적은 둔화
            if (Time.time < strikeUntil && strikeTier >= 4)
                EnemyStatus.Apply(target, EnemyStatus.Kind.Slow, MoonSlowSeconds, MoonSlowStrength, Vector2.zero);
        }

        /// <summary>강공격이 적을 맞혔을 때 (근접 적중, 별 5단 마무리).</summary>
        public void OnHeavyHit()
        {
            if (!Active) return;
            OnMeleeHit(true);
        }

        /// <summary>내가 적을 처치했을 때 (ItemEffects가 처치를 확인한다).</summary>
        public void OnKill(Vector2 where)
        {
            if (!Active) return;
            // 달 4단: 은신 공격으로 처치하면 1초 만에 다시 은신
            if (Tier(Moon) >= 4 && Time.time - lastStrikeAt < 2f) moonTimer = Mathf.Max(moonTimer, L(MoonDelay, Moon) - MoonRestealthSeconds);
            // 공허 5단: 체력 25% 아래에서 처치하면 최대 체력 5% 회복
            if (Tier(Void) >= 5 && health != null && !health.IsDown && health.Health <= health.MaxHealth * 0.25f)
                health.Heal(health.MaxHealth * VoidKillHeal / 100f);
        }

        // =====================================================================
        // 별: 쌍성·삼중성·성단·항성계
        // =====================================================================

        class OrbitStar
        {
            public Transform T;
            public SpriteRenderer R;
            public float BlockedUntil;
        }

        readonly List<OrbitStar> stars = new List<OrbitStar>();
        readonly Dictionary<IDamageable, float> starHitAt = new Dictionary<IDamageable, float>();
        readonly Dictionary<IDamageable, float> marks = new Dictionary<IDamageable, float>();
        float starsUntil;
        float starAngle;
        float starSpeed = 1f;
        float starsHiddenUntil;

        void OnMeleeHit(bool finisher)
        {
            int st = Tier(Star);
            if (st < 2) return;
            float now = Time.time;
            bool wasOn = now < starsUntil;
            starsUntil = now + StarSeconds;
            starSpeed = st >= 3 ? Mathf.Min(StarMaxSpeedUp, (wasOn ? starSpeed : 1f) + StarSpeedUpPerHit) : 1f;
            // 5단: 콤보 마무리(TEMP: 강공격 적중)면 별이 바깥으로 튕겨 나가며 폭발하고 1초 뒤 다시 모인다
            if (finisher && st >= 5 && now >= starsHiddenUntil && stars.Count > 0)
            {
                Vector2 c = Body;
                Ring(c, StarBurstRadius * 2f, PlayerCombat.FxColor.Star);
                if (combat != null) combat.SpawnStarBurst(c, stars.Count, 0f, null);
                combat.Broadcast(PlayerCombat.CastKind.StarBurst, c, Vector2.up, stars.Count, 0);
                AreaHit(c, StarBurstRadius, StarBurstDamage, PlayerCombat.DamageKind.Physical);
                starsHiddenUntil = now + StarRegatherSeconds;
            }
        }

        void UpdateStars(float now, bool down)
        {
            int st = Tier(Star);
            bool on = st >= 2 && !down && now < starsUntil;
            int want = on ? StarCount[st] : 0;
            while (stars.Count > want) { var s = stars[stars.Count - 1]; if (s.T != null) Destroy(s.T.gameObject); stars.RemoveAt(stars.Count - 1); }
            while (stars.Count < want) stars.Add(MakeStar());
            if (!on) { starSpeed = 1f; return; }

            float radius = st >= 5 ? StarRadiusWide : StarRadius;
            starAngle = (starAngle + StarDegreesPerSecond * starSpeed * Time.deltaTime) % 360f;
            Vector2 center = Body;
            bool hidden = now < starsHiddenUntil;
            float damage = L(StarDamage, Star);
            for (int i = 0; i < stars.Count; i++)
            {
                var s = stars[i];
                bool visible = !hidden && now >= s.BlockedUntil;
                s.R.enabled = visible;
                float a = (starAngle + 360f * i / stars.Count) * Mathf.Deg2Rad;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                s.T.position = p;
                if (!visible) continue;

                CombatQuery.FindTargets(p, StarSize, Vector2.right, 360f, Team.Player, scratch);
                foreach (var t in scratch)
                {
                    if (starHitAt.TryGetValue(t, out var last) && now - last < StarHitCooldown) continue;
                    starHitAt[t] = now;
                    combat.Deal(t, new DamageInfo { Amount = combat.ProcAmount(damage, PlayerCombat.DamageKind.Physical), SourceTeam = Team.Player, Source = gameObject });
                    if (st >= 4) marks[t] = now + StarMarkSeconds;
                }
                // 4단: 별 하나가 적 탄환을 하나 막고 2초 뒤 다시 생긴다
                if (st >= 4 && ClearableBullets.ClearAround(p, StarSize + 0.05f) > 0) s.BlockedUntil = now + StarBlockRespawn;
            }
            if (starHitAt.Count > 48) starHitAt.Clear();
            if (marks.Count > 48) marks.Clear();
        }

        OrbitStar MakeStar()
        {
            var go = new GameObject("SynergyStar");
            var sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            sr.sprite = ProceduralSprites.Star(11);
            sr.color = PlayerCombat.FxColorOf(PlayerCombat.FxColor.Star);
            sr.sortingOrder = 5000;
            go.transform.localScale = Vector3.one * (StarSize * 2.4f);
            return new OrbitStar { T = go.transform, R = sr };
        }

        void ClearStars()
        {
            foreach (var s in stars) if (s.T != null) Destroy(s.T.gameObject);
            stars.Clear();
        }

        // =====================================================================
        // 달: 초승달·반달·보름달 그림자, 월식
        // =====================================================================

        bool stealthed;
        float moonTimer;          // 맞지 않고 지난 시간
        float strikeUntil;        // 은신 공격이 이어지는 끝 시각
        int strikeTier;
        float lastStrikeAt = -10f;
        float moonGuardUntil;

        void UpdateMoon(float now, bool down)
        {
            int mt = Tier(Moon);
            if (mt < 2 || down)
            {
                if (stealthed) EndStealth();
                moonTimer = 0f;
                return;
            }
            if (!stealthed)
            {
                moonTimer += Time.deltaTime;
                if (moonTimer >= L(MoonDelay, Moon) && now >= strikeUntil) StartStealth();
            }
            UpdateStealthLook();
        }

        void StartStealth()
        {
            stealthed = true;
            motor.HiddenFromEnemies = true;
            Ring(Body, 1.4f, PlayerCombat.FxColor.Moon);
        }

        void EndStealth()
        {
            if (!stealthed) { if (motor != null) motor.HiddenFromEnemies = false; return; }
            stealthed = false;
            moonTimer = 0f;
            if (motor != null) motor.HiddenFromEnemies = false;
            UpdateStealthLook();
        }

        /// <summary>은신 중 첫 공격: 반드시 치명타, 그 뒤 은신이 풀린다. 5단은 주변 적 모두를 달빛으로 벤다.</summary>
        void StealthStrike()
        {
            int mt = Tier(Moon);
            float now = Time.time;
            strikeUntil = now + MoonStrikeWindow;
            strikeTier = mt;
            lastStrikeAt = now;
            EndStealth();
            if (mt >= 5)
            {
                Vector2 c = Body;
                Ring(c, MoonSlashRadius * 2f, PlayerCombat.FxColor.Moon);
                AreaHit(c, MoonSlashRadius, MoonSlashDamage, PlayerCombat.DamageKind.Physical);
                moonGuardUntil = now + MoonGuardSeconds;
            }
        }

        /// <summary>지금 은신 중인지 (ItemEffects가 몸을 반투명하게 할 때 같이 본다).</summary>
        public bool IsStealthed => stealthed;

        void UpdateStealthLook()
        {
            if (bodySprite == null) return;
            var c = bodySprite.color;
            float want = stealthed ? StealthAlpha : 1f;
            // ItemEffects의 투명(달의 뒷면 열쇠 등)이 켜져 있으면 그쪽이 반투명을 맡는다
            if (!stealthed && ItemEffectsStealthed()) return;
            if (!Mathf.Approximately(c.a, want))
            {
                c.a = want;
                bodySprite.color = c;
                // HitFlash가 매 프레임 원래 색으로 되돌리므로 그쪽 기준색도 같이 바꾼다
                var flash = GetComponent<AstralKin.Combat.HitFlash>();
                if (flash != null) flash.SetBaseColor(c);
            }
        }

        bool ItemEffectsStealthed()
        {
            var fx = GetComponent<ItemEffects>();
            return fx != null && fx.IsStealthed;
        }

        void OnHurt(float amount)
        {
            if (!Active) return;
            moonTimer = 0f;
            if (stealthed) EndStealth(); // 은신 중에 맞으면 바로 풀린다
        }

        // =====================================================================
        // 오로라: 미세 중력·무중력 유영·은하 질주·은하 횡단
        // =====================================================================

        float auroraGuardUntil;
        readonly List<Collider2D> myColliders = new List<Collider2D>();
        readonly List<(Collider2D a, Collider2D b)> ignored = new List<(Collider2D, Collider2D)>();

        void OnDashed(Vector2 dir)
        {
            if (!Active) return;
            int au = Tier(Aurora);
            if (au < 2) return;
            float dashTime = motor.Config.dashDuration;
            if (motor.Bonuses.DashFullInvulnerable) motor.AddInvulnerable(dashTime + 0.05f); // 3단: 대시 중에는 적 투사체도 통과
            IgnoreEnemies(true);
            StartCoroutine(AfterDash((Vector2)transform.position, dir, dashTime, au));
        }

        /// <summary>대시 동안 적과 부딪히지 않고 통과한다 (모든 것이 기본 레이어라 대시 동안만 충돌을 끈다).</summary>
        void IgnoreEnemies(bool on)
        {
            if (on)
            {
                myColliders.Clear();
                GetComponentsInChildren(false, myColliders);
                foreach (var e in Enemy.Alive)
                {
                    if (e == null) continue;
                    foreach (var ec in e.GetComponentsInChildren<Collider2D>())
                        foreach (var mc in myColliders)
                        {
                            if (ec == null || mc == null || ec.isTrigger || mc.isTrigger) continue;
                            Physics2D.IgnoreCollision(mc, ec, true);
                            ignored.Add((mc, ec));
                        }
                }
            }
            else
            {
                foreach (var (a, b) in ignored)
                    if (a != null && b != null) Physics2D.IgnoreCollision(a, b, false);
                ignored.Clear();
            }
        }

        IEnumerator AfterDash(Vector2 from, Vector2 dir, float dashTime, int au)
        {
            yield return new WaitForSeconds(dashTime);
            IgnoreEnemies(false);
            Vector2 to = transform.position;
            if (au >= 4)
            {
                // 은하 질주: 지나간 길에 별빛 자국 (1.5초, 그 위 적에게 지속 피해)
                float length = Vector2.Distance(from, to);
                int n = Mathf.Clamp(Mathf.CeilToInt(length / (AuroraTrailRadius * 1.5f)) + 1, 2, 7);
                var spots = new List<Vector2>();
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(from, to, i / (float)(n - 1)) + Vector2.up * 0.3f;
                    spots.Add(p);
                    AreaVfx.Spawn(p, AuroraTrailRadius, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Moon), AuroraTrailSeconds);
                    combat.Broadcast(PlayerCombat.CastKind.Area, p, dir, AuroraTrailRadius, (int)PlayerCombat.FxColor.Moon * 100000 + Mathf.RoundToInt(AuroraTrailSeconds * 1000f));
                }
                StartCoroutine(Patches(spots, AuroraTrailRadius, AuroraTrailSeconds, AuroraTrailDamage));
            }
            if (au >= 5)
            {
                // 은하 횡단: 끝난 자리에서 은하가 퍼지며 주변 적을 띄운다(무력화), 1초 동안 받는 피해 -40%
                Vector2 c = to + Vector2.up * 0.5f;
                Ring(c, AuroraBurstRadius * 2f, PlayerCombat.FxColor.Nebula);
                CombatQuery.FindTargets(c, AuroraBurstRadius, dir, 360f, Team.Player, scratch);
                foreach (var t in scratch) EnemyStatus.Apply(t, EnemyStatus.Kind.Stun, AuroraLiftSeconds, 0f, Vector2.zero);
                auroraGuardUntil = Time.time + AuroraGuardSeconds;
            }
        }

        // =====================================================================
        // 성운: 숨결·빛나는 성운·별의 요람·성운 폭발
        // =====================================================================

        int mana;
        int nebulaMax = 5;

        /// <summary>성운 마력 (지금, 최대). 성운 시너지가 없으면 (0, 0).</summary>
        public (int now, int max) Mana => Tier(Nebula) >= 2 ? (mana, nebulaMax) : (0, 0);

        IEnumerator NebulaBlast(Vector2 at)
        {
            yield return new WaitForSeconds(NebulaBlastDelay);
            Ring(at, NebulaBlastRadius * 2f, PlayerCombat.FxColor.Nebula);
            AreaHit(at, NebulaBlastRadius, NebulaBlastDamage, PlayerCombat.DamageKind.Magic);
        }

        IEnumerator Cloud(Vector2 at, float seconds, float radius, float percentPerSecond)
        {
            AreaVfx.Spawn(at, radius, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Nebula), seconds);
            combat.Broadcast(PlayerCombat.CastKind.Area, at, Vector2.up, radius, (int)PlayerCombat.FxColor.Nebula * 100000 + Mathf.RoundToInt(seconds * 1000f));
            yield return Patches(new List<Vector2> { at }, radius, seconds, percentPerSecond);
        }

        // =====================================================================
        // 태양: 여명·한낮·일광·태양 폭발
        // =====================================================================

        readonly List<float> sunLayers = new List<float>();
        float sunTimer;
        bool sunEmergencyUsed;
        AreaVfx sunVfx;
        Rooms.Room sunRoom;

        float SunShieldLeft { get { float s = 0f; foreach (var l in sunLayers) s += l; return s; } }

        /// <summary>햇빛 보호막 (지금 남은 양). HUD 등에서 볼 수 있다.</summary>
        public float SunShieldAmount => SunShieldLeft;

        void UpdateSun(bool down)
        {
            int su = Tier(Sun);
            if (su < 2 || down)
            {
                sunTimer = 0f;
                if (su < 2) sunLayers.Clear();
                ShowSun(false);
                return;
            }
            // 5단: 방마다 한 번 (방이 바뀌면 다시 쓸 수 있다)
            if (Rooms.Room.Current != sunRoom) { sunRoom = Rooms.Room.Current; sunEmergencyUsed = false; }

            float max = health.MaxHealth;
            if (sunLayers.Count < SunLayers[su])
            {
                sunTimer += Time.deltaTime;
                if (sunTimer >= L(SunInterval, Sun))
                {
                    sunTimer = 0f;
                    sunLayers.Add(max * L(SunShield, Sun) / 100f);
                    Ring(Body, 1.6f, PlayerCombat.FxColor.Sun);
                }
            }
            else sunTimer = 0f;

            // 5단: 체력이 30% 아래인데 보호막이 없으면 즉시 2겹
            if (su >= 5 && !sunEmergencyUsed && sunLayers.Count == 0 && health.Health <= max * SunEmergencyHealth / 100f)
            {
                sunEmergencyUsed = true;
                for (int i = 0; i < SunLayers[su]; i++) sunLayers.Add(max * L(SunShield, Sun) / 100f);
                Ring(Body, 2.2f, PlayerCombat.FxColor.Sun);
            }
            ShowSun(sunLayers.Count > 0);
        }

        void ShowSun(bool on)
        {
            if (!on)
            {
                if (sunVfx != null) { Destroy(sunVfx.gameObject); sunVfx = null; }
                return;
            }
            if (sunVfx == null)
            {
                var col = PlayerCombat.FxColorOf(PlayerCombat.FxColor.Sun);
                col.a = 0.2f;
                sunVfx = AreaVfx.Spawn(transform.position, 0.7f, col, 0f, transform);
            }
            sunVfx.SetRadius(sunLayers.Count >= 2 ? 0.85f : 0.7f);
        }

        /// <summary>
        /// 피해를 받을 때 PlayerHealth가 부른다 (받는 피해 감소를 넣은 뒤, 기본 방어막보다 먼저). 남은 피해를 돌려준다.
        /// 햇빛 보호막이 위 겹부터 흡수하고, 한 겹이 깨지면 열기 피해를 낸다.
        /// </summary>
        float AbsorbHit(float damage)
        {
            if (!Active || damage <= 0f || sunLayers.Count == 0) return damage;
            int su = Tier(Sun);
            // 보호막에 맞은 것도 "맞은 것"이라 달 은신 시간은 처음부터 다시 센다
            moonTimer = 0f;
            if (stealthed) EndStealth();
            while (damage > 0f && sunLayers.Count > 0)
            {
                int top = sunLayers.Count - 1;
                float take = Mathf.Min(sunLayers[top], damage);
                sunLayers[top] -= take;
                damage -= take;
                if (sunLayers[top] <= 0.001f)
                {
                    sunLayers.RemoveAt(top);
                    SunBreak(su);
                }
            }
            return damage;
        }

        void SunBreak(int su)
        {
            Vector2 c = Body;
            float radius = L(SunHeatRadius, Sun);
            Ring(c, radius * 2f, PlayerCombat.FxColor.Sun);
            // 열기 피해: 내 최대 체력의 %
            float heat = health.MaxHealth * L(SunHeat, Sun) / 100f;
            CombatQuery.FindTargets(c, radius, Vector2.right, 360f, Team.Player, scratch);
            var hit = new List<IDamageable>(scratch);
            foreach (var t in hit)
            {
                combat.Deal(t, new DamageInfo { Amount = heat, SourceTeam = Team.Player, Source = gameObject });
                if (L(SunBurnSeconds, Sun) > 0f) StartCoroutine(Burn(t, L(SunBurnSeconds, Sun), SunBurnDamage));
            }
            if (su >= 4) motor.AddInvulnerable(SunBreakInvulnerable);
        }

        IEnumerator Burn(IDamageable target, float seconds, float percentPerSecond)
        {
            var c = target as Component;
            for (float t = 0f; t < seconds; t += 1f)
            {
                if (c != null) AreaVfx.Spawn(target.HitPoint, 0.35f, PlayerCombat.FxColorOf(PlayerCombat.FxColor.Fire), 0.5f);
                yield return new WaitForSeconds(1f);
                if (c == null || !target.CanBeHit) yield break;
                combat.Deal(target, new DamageInfo { Amount = combat.ProcAmount(percentPerSecond, PlayerCombat.DamageKind.Magic), SourceTeam = Team.Player, Source = gameObject });
            }
        }

        // =====================================================================
        // 공허: 균열·잠식·심연·공허 그 자체
        // =====================================================================

        float voidGauge;
        bool voidDouble;

        /// <summary>공허 게이지 (0~1). 4단부터.</summary>
        public float VoidGauge01 => Tier(Void) >= 4 && health != null ? (voidDouble ? 1f : Mathf.Clamp01(voidGauge / (health.MaxHealth * VoidGaugeFull / 100f))) : 0f;

        float VoidAmp()
        {
            int vt = Tier(Void);
            if (vt < 2 || health == null) return 0f;
            float amp = L(VoidDamage, Void);
            float ratio = health.MaxHealth > 0f ? health.Health / health.MaxHealth : 1f;
            if (vt >= 5 && ratio < 0.25f) amp *= 2f;           // 5단: 체력 25% 아래면 피해 증가 2배 (160%)
            if (vt >= 3 && ratio < 0.5f) amp += VoidLowBonus;  // 3단부터: 체력 50% 아래면 +15%
            return amp;
        }

        // =====================================================================
        // 도우미
        // =====================================================================

        Vector2 Body => (Vector2)transform.position + Vector2.up * 0.5f;

        void Ring(Vector2 at, float diameter, PlayerCombat.FxColor color)
        {
            RingBurstVfx.SpawnItem(at, diameter, PlayerCombat.FxColorOf(color), 0.3f);
            if (combat != null) combat.Broadcast(PlayerCombat.CastKind.ItemRing, at, Vector2.up, diameter, (int)color);
        }

        void AreaHit(Vector2 center, float radius, float percent, PlayerCombat.DamageKind kind)
        {
            CombatQuery.FindTargets(center, radius, Vector2.right, 360f, Team.Player, scratch);
            var hit = new List<IDamageable>(scratch);
            foreach (var t in hit)
                combat.Deal(t, new DamageInfo { Amount = combat.ProcAmount(percent, kind), SourceTeam = Team.Player, Source = gameObject });
        }

        IEnumerator Patches(List<Vector2> spots, float radius, float seconds, float percentPerSecond)
        {
            const float tick = 0.5f;
            var hitThisTick = new HashSet<IDamageable>();
            for (float t = 0f; t < seconds; t += tick)
            {
                yield return new WaitForSeconds(tick);
                hitThisTick.Clear();
                foreach (var p in spots)
                {
                    CombatQuery.FindTargets(p, radius, Vector2.right, 360f, Team.Player, scratch);
                    foreach (var e in scratch)
                    {
                        if (!hitThisTick.Add(e)) continue;
                        combat.Deal(e, new DamageInfo { Amount = combat.ProcAmount(percentPerSecond * tick, PlayerCombat.DamageKind.Magic), SourceTeam = Team.Player, Source = gameObject });
                    }
                }
            }
        }
    }
}
