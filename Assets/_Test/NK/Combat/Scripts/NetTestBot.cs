using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: 멀티 시험용 자동 조종. 사람 없이 두 번째 창을 움직이게 하려고 만들었다 (실행 인자 -nkbot).
    /// 쓰러진 동료가 있으면 다가가서 F를 누르고, 없으면 가장 가까운 가짜 적에게 다가가 공격한다.
    /// </summary>
    public class NetTestBot : MonoBehaviour
    {
        PlayerMotor attached;

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor == null || motor == attached) return;
            attached = motor;
            motor.OverrideInput(new BotInput(motor));
        }

        class BotInput : PlayerInputReader
        {
            readonly PlayerMotor motor;
            float nextQ;

            public BotInput(PlayerMotor motor)
            {
                this.motor = motor;
            }

            public override void Read(Camera cam)
            {
                Vector2 me = motor.transform.position;
                Move = Vector2.zero;
                AttackHeld = false;
                ReviveHeld = false;
                SkillQPressed = false;

                PlayerNetwork downed = null;
                float best = float.MaxValue;
                foreach (var p in PlayerNetwork.All)
                {
                    if (p.Motor == motor || !p.IsDown) continue;
                    float d = Vector2.Distance(p.transform.position, me);
                    if (d < best) { best = d; downed = p; }
                }
                if (downed != null)
                {
                    Vector2 to = (Vector2)downed.transform.position - me;
                    AimWorld = downed.transform.position;
                    if (to.magnitude > 0.8f) Move = to.normalized;
                    ReviveHeld = to.magnitude <= motor.Config.reviveRange;
                    return;
                }

                StubEnemy enemy = null;
                best = float.MaxValue;
                foreach (var e in StubEnemy.Alive)
                {
                    float d = Vector2.Distance(e.HitPoint, me);
                    if (d < best) { best = d; enemy = e; }
                }
                if (enemy == null) return;
                Vector2 toEnemy = enemy.HitPoint - me;
                AimWorld = enemy.HitPoint;
                if (toEnemy.magnitude > 1.2f) Move = toEnemy.normalized;
                AttackHeld = toEnemy.magnitude < 1.8f;
                if (toEnemy.magnitude < 6f && Time.time >= nextQ)
                {
                    nextQ = Time.time + 5f;
                    SkillQPressed = true;
                }
            }
        }
    }
}
