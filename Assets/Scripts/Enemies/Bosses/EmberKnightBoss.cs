using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 5맵 보스 후보 B: 잿불 별지기 (패턴 암기). 시안 m5b_knight.
    /// - 대검 3연격: 앞쪽 원 예고 3번, 마지막은 바닥에 불길(지속 장판).
    /// - 막기 자세: 노리는 쪽(정면)에서 오는 공격을 막는다. 등 뒤에서 때리면 더 아프다.
    /// - 체력 절반 아래면 남은 별빛을 태워 공격 범위가 넓어진다.
    /// 수치 TEMP.
    /// </summary>
    public class EmberKnightBoss : BossBase
    {
        [SerializeField] float walkSpeed = 1.6f;
        [SerializeField] float slashRadius = 2.0f;
        [SerializeField] float slashDamage = 15f;
        [SerializeField] float fireLength = 7f;
        [SerializeField] float fireWidth = 1.4f;
        [SerializeField] float fireTick = 4f;
        [SerializeField] float guardTime = 3.5f;
        [SerializeField] float backDamageTaken = 1.5f;
        [SerializeField] float enragedRange = 1.4f;

        readonly Unity.Netcode.NetworkVariable<bool> netGuard = new Unity.Netcode.NetworkVariable<bool>(false);
        bool busy, guarding;
        Vector2 guardFacing = Vector2.down;
        float guardUntil;

        protected override bool Mobile => true;
        protected override bool Busy => busy;
        protected override float HitHeight => 1.1f;
        float Range => Enraged ? enragedRange : 1f;

        protected override void ThinkMove()
        {
            if (busy || guarding) { body.linearVelocity = Vector2.zero; return; }
            WalkToward(walkSpeed, 2f);
        }

        protected override void DefinePatterns()
        {
            // 가까이 붙으면 3연격, 막기 자세는 거리 상관없이 가끔. 멀면 걸어서 다가온다.
            Add("대검 3연격", Combo).Range(0f, 4.5f).Weight(2f).Target(Aim.Nearest);
            Add("막기 자세", Guard).Cooldown(9f).NoChain().Recover(0.5f);
        }

        float Combo()
        {
            busy = true;
            for (int i = 0; i < 3; i++)
            {
                bool last = i == 2;
                After(i * 0.65f, () =>
                {
                    Vector2 pos = transform.position;
                    Vector2 dir = (TargetPos - pos).normalized;
                    if (!last)
                    {
                        Circle(pos + dir * 1.6f * Range, slashRadius * Range, 0.55f, 0.15f, slashDamage);
                    }
                    else
                    {
                        Lines(pos, new[] { AngleOf(dir) }, fireLength * Range, fireWidth * Range, 0.7f, 0.15f, slashDamage);
                        var spots = FireSpots(pos, dir, fireLength * Range);
                        PatternFx("knight_flame", spots, 0.7f); // 줄 판정을 따라 불기둥이 솟는다 (몸을 가리지 않게 발밑 조금 앞부터)
                        After(0.85f, () =>
                        {
                            Lines(pos, new[] { AngleOf(dir) }, fireLength * Range, fireWidth * Range, 0f, 3f, fireTick, 0.5f);
                            PatternFx("knight_fireloop", spots, 0f, 3f);
                        });
                    }
                });
            }
            After(3 * 0.65f + 0.5f, () => busy = false);
            return 3 * 0.65f + 0.5f;
        }

        /// <summary>불길 줄 위에 이펙트를 놓을 자리 (0.8칸마다, 방 안쪽까지).</summary>
        Vector2[] FireSpots(Vector2 from, Vector2 dir, float length)
        {
            Rect r = Area();
            r.yMax -= TopWallFace;
            var list = new System.Collections.Generic.List<Vector2>();
            for (float d = 0.9f; d <= length; d += 0.8f)
            {
                Vector2 p = from + dir * d;
                if (!r.Contains(p)) break;
                list.Add(p);
            }
            return list.ToArray();
        }

        float Guard()
        {
            guarding = true;
            guardFacing = (TargetPos - (Vector2)transform.position).normalized;
            guardUntil = Time.time + guardTime;
            if (IsSpawned) netGuard.Value = true;
            SetBossTint(new Color(0.7f, 0.75f, 0.95f));
            Debug.Log($"[Boss] {DisplayName} 막기 자세");
            return guardTime + 0.8f; // 자세를 풀며 베는 것까지
        }

        protected override void ServerTick()
        {
            if (guarding && Time.time >= guardUntil)
            {
                guarding = false;
                if (IsSpawned) netGuard.Value = false;
                SetBossTint(Enraged ? new Color(1f, 0.75f, 0.6f) : Color.white);
                // 자세를 풀며 둘레를 벤다
                Circle(transform.position, slashRadius * 1.3f * Range, 0.6f, 0.15f, slashDamage);
            }
        }

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (IsInvulnerable) return 0f;
            if (!guarding) return amount;
            Vector2 toAttacker = from - (Vector2)transform.position;
            return Vector2.Dot(toAttacker, guardFacing) > 0f ? 0f : amount * backDamageTaken;
        }
    }
}
