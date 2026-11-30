using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 3단계 테스트용 자동 조종 (실행 인자 -shbot). 사람 없이 두 번째 창을 움직이게 한다.
    /// 쓰러진 동료가 있으면 다가가서 F를 누르고, 적이 있으면 가장 가까운 적에게 다가가 공격하고,
    /// 적이 없으면 내가 주울 수 있는 아이템에게 걸어간다. GiveItems가 켜져 있으면 주운 아이템을 2초 뒤 내려놓고,
    /// 동료가 주울 수 있게 잠깐 옆으로 비켜선다 (플레이어끼리 부딪혀서 발밑 아이템에 닿지 못하므로).
    /// </summary>
    public class NetRoomBot_TEMP : MonoBehaviour
    {
        public static bool GiveItems;
        static float stepAwayUntil;

        PlayerMotor attached;
        NetRoomTest_TEMP test;
        int lastBagCount;
        float dropAt = -1f;

        void Awake() => test = GetComponent<NetRoomTest_TEMP>();

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor != null && motor != attached)
            {
                attached = motor;
                motor.OverrideInput(new BotInput(motor));
            }

            if (!GiveItems || test == null) return;
            int count = test.Bag.Count;
            if (count > lastBagCount) dropAt = Time.time + 2f;
            lastBagCount = count;
            if (dropAt > 0f && Time.time >= dropAt)
            {
                dropAt = -1f;
                if (test.DropLast()) stepAwayUntil = Time.time + 1.5f;
                lastBagCount = test.Bag.Count;
            }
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

                // 1) 쓰러진 동료 일으키기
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

                // 2) 가장 가까운 적 공격
                Enemy enemy = null;
                best = float.MaxValue;
                foreach (var e in Enemy.Alive)
                {
                    if (e.IsDead) continue;
                    float d = Vector2.Distance(e.HitPoint, me);
                    if (d < best) { best = d; enemy = e; }
                }
                if (enemy != null)
                {
                    Vector2 toEnemy = enemy.HitPoint - me;
                    AimWorld = enemy.HitPoint;
                    if (toEnemy.magnitude > 1.2f) Move = toEnemy.normalized;
                    AttackHeld = toEnemy.magnitude < 1.8f;
                    if (toEnemy.magnitude < 6f && Time.time >= nextQ)
                    {
                        nextQ = Time.time + 5f;
                        SkillQPressed = true;
                    }
                    return;
                }

                // 3) 내려놓은 뒤에는 동료 반대쪽 옆으로 비켜선다.
                if (Time.time < stepAwayUntil)
                {
                    Vector2 away = Vector2.left;
                    foreach (var p in PlayerNetwork.All)
                    {
                        if (p.Motor == motor) continue;
                        Vector2 d = me - (Vector2)p.transform.position;
                        if (d.sqrMagnitude > 0.001f) away = new Vector2(-d.y, d.x).normalized;
                        break;
                    }
                    Move = away;
                    return;
                }

                // 4) 아이템 줍기. GiveItems면 내 몫만 줍고, 누구나 주울 수 있는 것(내려놓은 것)은 동료에게 남긴다.
                WorldItem item = null;
                best = float.MaxValue;
                foreach (var w in WorldItem.All)
                {
                    if (!w.IsForLocalPlayer) continue;
                    if (GiveItems && w.Owner == WorldItem.Anyone) continue;
                    float d = Vector2.Distance(w.transform.position, me);
                    if (d < best) { best = d; item = w; }
                }
                if (item != null)
                {
                    Vector2 to = (Vector2)item.transform.position - me;
                    AimWorld = item.transform.position;
                    if (to.magnitude > 0.2f) Move = to.normalized;
                }
            }
        }
    }
}
