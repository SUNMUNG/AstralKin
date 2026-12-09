using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 3맵 보스 후보 A: 성운 고래 (탄막). 시안 m3a_whale.
    /// - 물결 탄막: 방 한쪽 벽에서 틈이 물결처럼 움직이는 탄 줄이 방을 가로지른다.
    /// - 헤엄: 가로 줄 예고 뒤 몸으로 방을 가로지른다 (피해만, 밀지 않음). 반대편이 새 자리가 된다.
    /// - 별빛 물방울 비: 작은 원 예고 여러 개.
    /// - 협동: 배 속 은하가 빛나는 동안(몸이 밝아짐) 정해진 만큼 때리면 잠깐 기절하고 더 아프게 맞는다.
    /// 수치 TEMP.
    /// </summary>
    public class NebulaWhaleBoss : BossBase
    {
        [SerializeField] int waveRows = 14;
        [SerializeField] int waveVolleys = 6;
        [SerializeField] float swimWidth = 2.4f;
        [SerializeField] float swimDamage = 18f;
        [SerializeField] float swimSpeed = 14f;
        [SerializeField] int rainDrops = 9;
        [SerializeField] float rainRadius = 0.9f;
        [SerializeField] float rainDamage = 10f;
        [SerializeField] float glowEvery = 16f;
        [SerializeField] float glowTime = 4f;
        [Tooltip("빛나는 동안 이만큼(최대 체력 비율) 맞으면 기절")]
        [SerializeField] float glowBreak = 0.06f;
        [SerializeField] float stunTime = 3f;
        [SerializeField] float stunDamageTaken = 1.5f;

        bool busy, swimming;
        Vector2 swimTo;
        float nextGlow, glowUntil, glowTaken, stunUntil;

        protected override bool Mobile => true;
        protected override bool Busy => busy || Time.time < stunUntil;
        protected override float HitHeight => 1.2f;

        protected override void Awake()
        {
            base.Awake();
            nextGlow = Time.time + glowEvery;
        }

        protected override void ThinkMove()
        {
            if (!swimming) { body.linearVelocity = Vector2.zero; return; }
            Vector2 to = swimTo - (Vector2)transform.position;
            if (to.magnitude < 0.3f) { swimming = false; body.linearVelocity = Vector2.zero; return; }
            body.linearVelocity = to.normalized * swimSpeed;
        }

        protected override void DefinePatterns()
        {
            Add("물결 탄막", Wave).Cooldown(4f);
            Add("헤엄", Swim).Weight(1.2f);
            Add("별빛 물방울 비", Rain).Weight(1.2f);
        }

        float Wave()
        {
            Rect r = Area();
            bool fromLeft = Random.value < 0.5f;
            float x = fromLeft ? r.xMin + 0.2f : r.xMax - 0.2f;
            float angle = fromLeft ? 0f : 180f;
            float phase = Random.Range(0f, Mathf.PI * 2f);
            int volleys = waveVolleys + (Enraged ? 2 : 0);
            for (int v = 0; v < volleys; v++)
            {
                int vi = v;
                After(v * 0.55f, () =>
                {
                    // 틈 두 칸이 사인 물결처럼 위아래로 움직인다
                    float gap = (Mathf.Sin(phase + vi * 0.8f) * 0.5f + 0.5f) * (waveRows - 3) + 1f;
                    for (int i = 0; i < waveRows; i++)
                    {
                        if (Mathf.Abs(i - gap) < 1.6f) continue;
                        float y = Mathf.Lerp(r.yMin + 0.4f, r.yMax - 0.4f, i / (float)(waveRows - 1));
                        Shots(new Vector2(x, y), new[] { angle }, new[] { 0.75f });
                    }
                });
            }
            return (volleys - 1) * 0.55f + 0.6f;
        }

        float Swim()
        {
            busy = true;
            Rect r = Area();
            float y = Mathf.Clamp(TargetPos.y, r.yMin + 1f, r.yMax - 1.5f);
            bool goRight = transform.position.x < r.center.x;
            Vector2 start = ClampBody(new Vector2(goRight ? r.xMin + 1f : r.xMax - 1f, y));
            Vector2 end = ClampBody(new Vector2(goRight ? r.xMax - 1.5f : r.xMin + 1.5f, y));
            Line(new Vector2(r.xMin, y + 0.6f), new Vector2(r.xMax, y + 0.6f), swimWidth, 1.1f, 0.6f, swimDamage);
            SetVisualAlpha(0.25f);
            After(0.5f, () => { transform.position = start; body.position = start; SetVisualAlpha(1f); });
            After(1.1f, () => { swimTo = end; swimming = true; });
            After(2.2f, () => { swimming = false; busy = false; if (Enraged) Ring(HitPoint, 14, Random.Range(0f, 360f), 0.7f); });
            return 2.3f;
        }

        float Rain()
        {
            var pts = PlayerPositions();
            for (int i = 0; i < rainDrops + (Enraged ? 4 : 0); i++) pts.Add(RandomPoint(0.8f));
            var drops = pts.ToArray();
            Circles(drops, rainRadius, 1.0f, 0.2f, rainDamage);
            PatternFx("whale_drop", drops, 1.0f);
            return 1.2f;
        }

        protected override void ServerTick()
        {
            if (Time.time >= nextGlow && Time.time >= stunUntil && !busy)
            {
                nextGlow = Time.time + glowEvery;
                glowUntil = Time.time + glowTime;
                glowTaken = 0f;
                Debug.Log($"[Boss] {DisplayName} 배 속 은하가 빛난다");
            }
            bool glowing = Time.time < glowUntil;
            bool stunned = Time.time < stunUntil;
            SetBossTint(stunned ? new Color(0.6f, 0.6f, 0.75f) : glowing ? new Color(1f, 0.85f, 1f) : Color.white);
            if (stunned) body.linearVelocity = Vector2.zero;
        }

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (IsInvulnerable) return 0f;
            if (Time.time < stunUntil) return amount * stunDamageTaken;
            if (Time.time < glowUntil)
            {
                glowTaken += amount;
                if (glowTaken >= MaxHealth * glowBreak)
                {
                    glowUntil = 0f;
                    stunUntil = Time.time + stunTime;
                    swimming = false;
                    Debug.Log($"[Boss] {DisplayName} 기절");
                }
            }
            return amount;
        }
    }
}
