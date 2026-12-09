using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 4맵 보스 후보 B: 고리 집행자 (기믹). 시안 m4b_ringwarden.
    /// - 고리 내리기: 금빛 고리 3개를 바닥에 내린다. 잠시 뒤 고리 안쪽만 안전하고 바깥은 아프다.
    ///   고리가 모두 몸에서 떨어진 동안만 핵이 드러나 맞는다 (그 밖에는 맞지 않음).
    /// - 고리 원반 던지기: 노리는 쪽으로 원반 탄이 나갔다가 되돌아온다.
    /// 수치 TEMP.
    /// </summary>
    public class RingWardenBoss : BossBase
    {
        [SerializeField] int ringCount = 3;
        [SerializeField] float ringRadius = 1.8f;
        [SerializeField] float ringWarn = 2.2f;
        [SerializeField] float ringActive = 3.5f;
        [SerializeField] float outsideTickDamage = 10f;
        [SerializeField] float exposedTime = 6f;
        [SerializeField] int discCount = 3;

        static readonly Color Shielded = new Color(0.62f, 0.66f, 0.82f);
        float exposedUntil;
        BossOverlay danger;
        readonly List<(Vector2, float)> safe = new List<(Vector2, float)>();
        float safeUntil;

        protected override float HitHeight => 1.4f;

        protected override void Awake()
        {
            base.Awake();
            SetInvulnerable(true);
            SetBossTint(Shielded);
        }

        protected override void DefinePatterns()
        {
            // 고리를 내린 동안만 핵이 드러난다 (이 보스의 빈틈). 핵이 가려진 동안 고리 내리기를 자주 고른다.
            Add("고리 내리기", DropRings).Cooldown(8f).NoChain().Weight(2f).Windup(0.6f);
            Add("고리 원반", Discs);
            Add("부채 탄", FanShot);
        }

        float FanShot()
        {
            Fan(HitPoint, AngleOf(TargetPos - HitPoint), Enraged ? 9 : 7, 80f, 0.9f);
            return 0.3f;
        }

        float DropRings()
        {
            var pts = new Vector2[ringCount + (Enraged ? 0 : 1)];
            var players = PlayerPositions();
            for (int i = 0; i < pts.Length; i++)
                pts[i] = i < players.Count && i < 2 ? ClampToArea(players[i] + Random.insideUnitCircle * 3f, 2f) : RandomPoint(2f);
            exposedUntil = Time.time + ringWarn + exposedTime;
            SetInvulnerable(false);
            SetBossTint(Color.white); // 핵이 드러남 (가려진 동안은 몸이 어둡다, TEMP)
            if (IsSpawned) RingsRpc(pts, ringRadius, ringWarn, ringActive);
            else ShowRings(pts, ringRadius, ringWarn, ringActive);
            PatternFx("warden_ring", pts, ringWarn);
            Debug.Log($"[Boss] {DisplayName} 고리 {pts.Length}개 내림, 핵 노출");
            return ringWarn + 0.3f;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        void RingsRpc(Vector2[] pts, float radius, float warn, float active) => ShowRings(pts, radius, warn, active);

        void ShowRings(Vector2[] pts, float radius, float warn, float active)
        {
            safe.Clear();
            foreach (var p in pts)
            {
                safe.Add((p, radius));
                BossSlowZone.Spawn(p, radius, warn + active, 1f, false, new Color(0.94f, 0.75f, 0.33f, 0.30f));
            }
            safeUntil = Time.time + warn + active;
            if (danger != null) Destroy(danger.gameObject);
            danger = BossOverlay.Spawn("Boss_RingDanger", Area(), new Color(0.70f, 0.34f, 0.33f, 0.18f), -30990, () => safe, outsideTickDamage, 0.5f, gameObject);
            danger.ArmedAt = Time.time + warn;
        }

        float Discs()
        {
            Vector2 from = HitPoint;
            float baseA = AngleOf(TargetPos - from);
            float speed = config.projectileSpeed * SpeedMul * 1.1f;
            float outTime = 1.1f;
            var ends = new List<Vector2>();
            var angles = new float[discCount];
            for (int i = 0; i < discCount; i++)
            {
                angles[i] = baseA + (i - (discCount - 1) / 2f) * 22f;
                ends.Add(from + Dir(angles[i]) * speed * outTime);
            }
            Shots(from, angles, new[] { 1.1f, 1.1f, 1.1f, 1.1f, 1.1f });
            After(outTime, () =>
            {
                foreach (var e in ends) Shots(e, new[] { AngleOf((Vector2)HitPoint - e) }, new[] { 1.1f });
            });
            return outTime * 2f;
        }

        protected override void ServerTick()
        {
            if (exposedUntil > 0f && Time.time >= exposedUntil)
            {
                exposedUntil = 0f;
                SetInvulnerable(true);
                SetBossTint(Shielded);
            }
        }

        protected override void ClientTick()
        {
            if (danger != null && (Time.time >= safeUntil || IsDead))
            {
                Destroy(danger.gameObject);
                danger = null;
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (danger != null) Destroy(danger.gameObject);
        }
    }
}
