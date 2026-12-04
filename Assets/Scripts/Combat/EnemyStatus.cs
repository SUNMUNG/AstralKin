using AstralKin.Shared;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 적에게 거는 상태 이상: 느리게, 기절(멈춤), 끌어당기기(음수면 밀치기). 아이템 효과가 건다.
    /// SH의 적 코드를 고치지 않으려고, 적이 움직임을 정한 뒤(실행 순서 1000) 속도만 고친다.
    /// 그래서 기절은 움직임만 멈춘다 (TEMP: 공격 예고는 그대로 진행된다).
    /// 멀티: 적은 방장이 움직이므로 방장 PC에서만 효과가 있다. 참가자가 걸면 PlayerNetwork가 방장에게 보낸다.
    /// SH의 적(Enemy)과 NK 시험용 적(StubEnemy) 모두에 쓸 수 있게, Rigidbody2D가 있는 적 편 대상이면 건다.
    /// 끌어당기기·밀치기는 밀리는 적(Dynamic 몸)에게만 듣는다.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class EnemyStatus : MonoBehaviour
    {
        public enum Kind : byte { Slow, Stun, Pull }

        /// <summary>참가자 PC에서 걸 때 방장에게 보내는 곳 (PlayerNetwork가 채운다).</summary>
        public static System.Action<NetworkObject, Kind, float, float, Vector2> SendToServer;

        IDamageable target;
        NetworkObject netObj;
        Rigidbody2D body;
        float slowUntil;
        float slowFactor = 1f;
        float stunUntil;
        float pullUntil;
        float pullSpeed;
        Vector2 pullPoint;

        static bool NetActive
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        /// <summary>
        /// 상태 이상을 건다. strength: 느리게면 줄어드는 비율(0~1), 끌어당기기면 초당 유닛(음수면 밀치기), 기절이면 쓰지 않는다.
        /// point: 끌어당기는 곳.
        /// </summary>
        public static void Apply(IDamageable target, Kind kind, float duration, float strength, Vector2 point)
        {
            var c = target as Component;
            if (c == null || target.Team != Team.Enemy || !target.CanBeHit || duration <= 0f) return;
            var no = c.GetComponentInParent<NetworkObject>();
            bool runsHere = no != null && no.IsSpawned ? NetworkManager.Singleton.IsServer : !NetActive;
            if (runsHere) ApplyLocal(c.gameObject, kind, duration, strength, point);
            else if (no != null && no.IsSpawned) SendToServer?.Invoke(no, kind, duration, strength, point);
        }

        /// <summary>이 PC에서 바로 건다 (방장·혼자일 때).</summary>
        public static void ApplyLocal(GameObject enemy, Kind kind, float duration, float strength, Vector2 point)
        {
            if (enemy == null) return;
            var body = enemy.GetComponentInParent<Rigidbody2D>();
            if (body == null) return;
            var s = body.GetComponent<EnemyStatus>();
            if (s == null) s = body.gameObject.AddComponent<EnemyStatus>();
            float until = Time.time + duration;
            switch (kind)
            {
                case Kind.Slow:
                    // 더 센 느리게가 이긴다
                    float factor = 1f - Mathf.Clamp01(strength);
                    if (Time.time >= s.slowUntil || factor <= s.slowFactor) s.slowFactor = factor;
                    s.slowUntil = Mathf.Max(s.slowUntil, until);
                    break;
                case Kind.Stun:
                    s.stunUntil = Mathf.Max(s.stunUntil, until);
                    break;
                case Kind.Pull:
                    s.pullUntil = until;
                    s.pullSpeed = strength;
                    s.pullPoint = point;
                    break;
            }
        }

        void Awake()
        {
            target = GetComponentInChildren<IDamageable>();
            netObj = GetComponent<NetworkObject>();
            body = GetComponent<Rigidbody2D>();
        }

        void FixedUpdate()
        {
            if (body == null || (target != null && !target.CanBeHit)) return;
            if (netObj != null && netObj.IsSpawned && !NetworkManager.Singleton.IsServer) return;
            float now = Time.time;
            if (now < stunUntil)
            {
                body.linearVelocity = Vector2.zero;
            }
            else if (now < slowUntil)
            {
                body.linearVelocity *= slowFactor;
            }
            // 움직이지 않는 적(보스, 보스 기믹의 빛 열매 등 Kinematic 몸)은 끌거나 밀지 않는다.
            // Kinematic 몸에 속도를 주면 벽을 뚫고 지나가서, 열매가 방 밖으로 나가 보호막이 안 풀리는 버그가 있었다.
            if (now < pullUntil && body.bodyType == RigidbodyType2D.Dynamic)
            {
                Vector2 to = pullPoint - (Vector2)transform.position;
                if (pullSpeed < 0f || to.sqrMagnitude > 0.09f)
                    body.linearVelocity += (to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.up) * pullSpeed;
            }
        }
    }
}
