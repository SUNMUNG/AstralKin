using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 1층 보스 (별빛 고목, TEMP: 아트 에셋 목록의 임시 컨셉 "패턴 암기"). 방 가운데 위쪽에 서서 움직이지 않는다.
    /// 기획서 4단계 "보스 패턴은 탄막·패턴 암기·기믹을 섞는다"에 맞춰 패턴을 섞었다. 수치는 모두 TEMP.
    /// - 패턴 암기: 뿌리 찌르기(바닥에 줄 3개 예고 → 찌르기), 열매 떨구기(플레이어 발밑과 둘레에 원 예고 → 떨어짐),
    ///   가지 휘두르기(가까이 붙은 사람이 있을 때만, 둘레 원 예고 → 휘두름).
    /// - 탄막: 체력이 절반 아래면 둥글게 빛 탄을 3번 퍼뜨린다.
    /// - 기믹(페이즈): 체력이 2/3, 1/3이 되면 보호막을 두르고 방에 빛 열매 3개를 맺는다. 열매를 다 부숴야 보호막이 풀린다.
    ///   보호막 동안은 패턴 사이 빈틈이 짧다.
    /// 12/9: 보스 공통 AI(BossBase)로 옮겼다. 예고 동작 → 공격 → 빈틈, 페이즈 선에서 멈춤, 멀티 노릴 사람 고르기는 BossBase.
    ///   전에는 뿌리·열매·휘두르기에 약한 밀어내기가 있었는데, 넉백 없음 규칙(12/2)에 맞춰 뺐다.
    /// 멀티: 패턴과 위치는 방장이 정해서 모두에게 보내고, 맞았는지는 각자 자기 화면에서 정한다 (EnemyHazard, EnemyProjectile).
    /// </summary>
    public class StarTreeBoss : BossBase
    {
        [Tooltip("보호막 기믹 때 맺는 열매 (네트워크 프리팹 목록에 있어야 한다)")]
        [SerializeField] Enemy fruitPrefab;
        [SerializeField] int fruitCount = 3;
        [SerializeField] float rootLength = 9f;
        [SerializeField] float rootWidth = 1.2f;
        [SerializeField] float rootDamage = 16f;
        [SerializeField] float fruitDropRadius = 0.9f;
        [SerializeField] float fruitDropDamage = 12f;
        [SerializeField] float swingRadius = 3.2f;
        [SerializeField] float swingDamage = 14f;
        [SerializeField] int ringBullets = 14;

        static readonly float[] ShieldLines = { 2f / 3f, 1f / 3f };
        static readonly Color ShieldColor = new Color(0.57f, 0.91f, 0.98f, 1f);

        bool shielded;
        readonly List<Enemy> fruits = new List<Enemy>();

        protected override float HitHeight => 1.0f;
        protected override float[] PhaseLines => ShieldLines;
        /// <summary>보호막 동안은 빈틈이 짧다 (열매를 부수는 동안 압박).</summary>
        protected override float TempoMul => shielded ? 0.6f : 1f;

        protected override void DefinePatterns()
        {
            Add("가지 휘두르기", Swing).Range(0f, swingRadius + 0.5f).Weight(2.5f).Target(Aim.Nearest).Windup(0.3f);
            Add("뿌리 찌르기", RootStab).Weight(1.5f);
            Add("열매 떨구기", FruitDrop).Cooldown(3f);
            Add("빛 고리", RingVolleys).Cooldown(5f).When(() => Health <= MaxHealth * 0.5f);
        }

        // ---- 패턴 ----

        float RootStab()
        {
            Vector2 origin = transform.position;
            float baseAngle = AngleOf(TargetPos - origin);
            float spread = Random.Range(25f, 40f);
            Lines(origin, new[] { baseAngle - spread, baseAngle, baseAngle + spread }, config.bodyRadius + rootLength, rootWidth, 0.9f, 0.25f, rootDamage);
            return 1.15f;
        }

        float FruitDrop()
        {
            var points = PlayerPositions();
            int extra = shielded ? 6 : 4;
            for (int i = 0; i < extra; i++) points.Add(RandomPoint(1f));
            Circles(points.ToArray(), fruitDropRadius, 1.0f, 0.2f, fruitDropDamage);
            return 1.2f;
        }

        float Swing()
        {
            Circle(transform.position, swingRadius, 0.7f, 0.2f, swingDamage);
            PatternFx("tree_circle", transform.position, 0.7f);
            return 0.9f;
        }

        float RingVolleys()
        {
            float angle = Random.Range(0f, 360f);
            for (int i = 0; i < 3; i++)
            {
                float a = angle + i * 180f / Mathf.Max(1, ringBullets);
                After(0.3f + i * 0.45f, () => Ring(HitPoint, ringBullets, a));
            }
            return 0.3f + 2 * 0.45f + 0.2f;
        }

        // ---- 기믹: 보호막과 빛 열매 (페이즈 2, 3이 시작될 때) ----

        protected override void OnPhaseStart(int newPhase)
        {
            if (fruitPrefab == null) return;
            shielded = true;
            SetInvulnerable(true);
            SetBossTint(ShieldColor);
            Vector2 c = (Vector2)transform.position + Vector2.down * 4f;
            for (int i = 0; i < fruitCount; i++)
            {
                float a = (90f + 360f * i / fruitCount + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
                var fruit = SpawnAdd(fruitPrefab, c + new Vector2(Mathf.Cos(a) * 6f, Mathf.Sin(a) * 2.5f));
                if (fruit != null) fruits.Add(fruit);
            }
            Debug.Log($"[Boss] {DisplayName} 보호막 (체력 {Health:0}/{MaxHealth:0}), 열매 {fruits.Count}개");
        }

        protected override void ServerTick()
        {
            // 열매를 다 부쉈는지는 매 프레임 본다 (노릴 사람이 없어도: 은신·모두 쓰러짐).
            if (!shielded) return;
            fruits.RemoveAll(f => f == null || f.IsDead);
            if (fruits.Count > 0) return;
            shielded = false;
            SetInvulnerable(false);
            SetBossTint(Color.white);
            Debug.Log($"[Boss] {DisplayName} 보호막 풀림");
        }
    }
}
