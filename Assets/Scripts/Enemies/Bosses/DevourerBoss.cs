using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 4맵 보스 후보 C: 소행성 포식자 (패턴 암기). 시안 m4c_devourer.
    /// - 삼켰다 뱉기: 입을 벌렸다가 속도가 제각각인 산탄을 뱉는다.
    /// - 숨 들이마시기: 약하게 끌어당긴 뒤(밀어내기 없음) 노리는 사람 쪽으로 돌진한다.
    /// - 입을 벌린 동안(몸이 붉어짐) 입안이 약점이라 더 아프게 맞고, 다문 동안은 덜 아프다.
    /// 수치 TEMP.
    /// </summary>
    public class DevourerBoss : BossBase
    {
        [SerializeField] int spitBullets = 11;
        [SerializeField] float spitSpread = 70f;
        [SerializeField] float pullSpeed = 1.8f;
        [SerializeField] float inhaleTime = 1.8f;
        [SerializeField] float chargeWidth = 2f;
        [SerializeField] float chargeDamage = 18f;
        [SerializeField] float chargeSpeed = 13f;
        [SerializeField] float openDamageTaken = 1.6f;
        [SerializeField] float closedDamageTaken = 0.7f;

        readonly Unity.Netcode.NetworkVariable<bool> netMouth = new Unity.Netcode.NetworkVariable<bool>(false);
        bool mouthOpen, busy, charging;
        Vector2 chargeTo;
        Vector2 home;

        protected override bool Mobile => true;
        protected override bool Busy => busy;
        protected override float HitHeight => 1.2f;

        protected override void Awake()
        {
            base.Awake();
            home = transform.position;
        }

        protected override void ThinkMove()
        {
            Vector2 pos = transform.position;
            if (charging)
            {
                Vector2 to = chargeTo - pos;
                if (to.magnitude < 0.3f) { charging = false; body.linearVelocity = Vector2.zero; }
                else body.linearVelocity = to.normalized * chargeSpeed;
                return;
            }
            if (busy || !CanWalk) { body.linearVelocity = Vector2.zero; return; }
            Vector2 back = home - pos;
            body.linearVelocity = back.magnitude > 0.3f ? back.normalized * 2.5f : Vector2.zero;
        }

        protected override void DefinePatterns()
        {
            // 가까우면 산탄, 멀면 들이마신 뒤 돌진해서 거리를 좁힌다
            Add("삼켰다 뱉기", Spit).Range(0f, 7f).Weight(1.2f);
            Add("숨 들이마시기 돌진", Inhale).Range(3.5f).Cooldown(4f);
        }

        float Spit()
        {
            busy = true;
            SetMouth(true);
            After(0.9f, () =>
            {
                int n = spitBullets + (Enraged ? 4 : 0);
                var a = new float[n];
                var s = new float[n];
                float c = AngleOf(TargetPos - HitPoint);
                for (int i = 0; i < n; i++) { a[i] = c + Random.Range(-spitSpread / 2f, spitSpread / 2f); s[i] = Random.Range(0.6f, 1.3f); }
                Shots(HitPoint, a, s);
            });
            After(1.8f, () => { SetMouth(false); busy = false; });
            return 1.8f;
        }

        float Inhale()
        {
            busy = true;
            SetMouth(true);
            Vector2 mouth = HitPoint;
            if (IsSpawned) InhaleRpc(mouth, inhaleTime, pullSpeed);
            else ShowInhale(mouth, inhaleTime, pullSpeed);
            PatternFx("devourer_inhale", mouth, 0f, inhaleTime, TargetPos.x < mouth.x); // 그림은 입이 왼쪽 기준점, 먼지가 오른쪽에서 빨려 듦
            After(inhaleTime, () =>
            {
                SetMouth(false);
                Vector2 start = transform.position;
                Vector2 end = ClampBody(start + (TargetPos - start).normalized * 9f);
                Line(start, end, chargeWidth, 0.7f, 0.25f, chargeDamage);
                After(0.7f, () => { chargeTo = end; charging = true; });
                After(1.8f, () => { charging = false; busy = false; });
            });
            return inhaleTime + 1.8f;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        void InhaleRpc(Vector2 mouth, float seconds, float speed) => ShowInhale(mouth, seconds, speed);

        void ShowInhale(Vector2 mouth, float seconds, float speed) =>
            BossPull.Spawn(seconds, p => (mouth - p).sqrMagnitude > 1f ? (mouth - p).normalized * speed : Vector2.zero);

        void SetMouth(bool open)
        {
            mouthOpen = open;
            if (IsSpawned && IsServer) netMouth.Value = open;
            SetBossTint(open ? new Color(1f, 0.72f, 0.66f) : Color.white);
        }

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (IsInvulnerable) return 0f;
            return amount * (mouthOpen ? openDamageTaken : closedDamageTaken);
        }
    }
}
