using AstralKin.Enemies;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 4단계 테스트용 자동 조종 (실행 인자 -shbot). 사람 없이 한 층을 끝까지 돌려 보는 용도.
    /// 쓰러진 동료 일으키기 → 가장 가까운 적 공격 → 방을 깨면 문 옆 자기 자리로 걸어가기 순서로 움직인다.
    /// 장애물에 막혀 움직이지 못하면 잠깐 옆으로 비켜 간다. 방장이면 갈림길에서 1초 뒤 아무 길이나 고른다.
    /// </summary>
    public class RunBot_TEMP : MonoBehaviour
    {
        PlayerMotor attached;
        float chooseAt = -1f;

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor != null && motor != attached)
            {
                attached = motor;
                motor.OverrideInput(new BotInput(motor));
            }

            var run = RunDirector.Instance;
            var nm = NetworkManager.Singleton;
            if (run == null || nm == null || !nm.IsServer) return;
            if (run.CurrentPhase != RunDirector.Phase.Choosing)
            {
                chooseAt = -1f;
                return;
            }
            if (chooseAt < 0f) chooseAt = Time.time + 1f;
            else if (Time.time >= chooseAt)
            {
                chooseAt = -1f;
                run.Choose(Random.Range(0, 2));
            }
        }

        class BotInput : PlayerInputReader
        {
            readonly PlayerMotor motor;
            float nextQ;
            Vector2 lastPos;
            float lastMoveCheck;
            float sidestepUntil;
            Vector2 sidestep;
            int sidestepSign = 1;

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
                    if (to.magnitude > 0.8f) Steer(me, to.normalized);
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
                    if (toEnemy.magnitude > 1.2f) Steer(me, toEnemy.normalized);
                    AttackHeld = toEnemy.magnitude < 1.8f;
                    if (toEnemy.magnitude < 6f && Time.time >= nextQ)
                    {
                        nextQ = Time.time + 5f;
                        SkillQPressed = true;
                    }
                    return;
                }

                // 3) 방을 깼으면 열린 문으로. 사람마다 문 옆 다른 자리로 가서 서로 막지 않게 한다.
                var room = Room.Current;
                if (room != null && room.CurrentState == Room.State.Cleared)
                {
                    foreach (var door in room.GetComponentsInChildren<RoomDoor>())
                    {
                        if (!door.IsOpen) continue;
                        var mine = PlayerNetwork.LocalPlayer;
                        int slot = mine != null ? (int)(mine.OwnerClientId % 4) : 0;
                        Vector2 target = (Vector2)door.transform.position + new Vector2((slot - 1.5f) * 0.9f, -1.0f);
                        Vector2 to = target - me;
                        AimWorld = door.transform.position;
                        if (to.magnitude > 0.25f) Steer(me, to.normalized);
                        break;
                    }
                }
            }

            /// <summary>가려는 방향으로 움직이되, 0.4초 동안 거의 못 움직였으면 0.8초 옆으로 비켜 간다 (옆도 막히면 반대쪽).</summary>
            void Steer(Vector2 me, Vector2 dir)
            {
                if (Time.time - lastMoveCheck > 0.4f)
                {
                    bool stuck = Vector2.Distance(me, lastPos) < 0.1f;
                    lastPos = me;
                    lastMoveCheck = Time.time;
                    if (stuck)
                    {
                        if (Time.time < sidestepUntil) sidestepSign = -sidestepSign;
                        sidestep = new Vector2(-dir.y, dir.x) * sidestepSign;
                        sidestepUntil = Time.time + 0.8f;
                    }
                }
                Move = Time.time < sidestepUntil ? (sidestep + dir * 0.3f).normalized : dir;
            }
        }
    }
}
