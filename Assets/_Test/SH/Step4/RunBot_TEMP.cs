using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 4단계 테스트용 자동 조종 (실행 인자 -shbot). 사람 없이 한 층을 끝까지 돌려 보는 용도.
    /// 쓰러진 동료 일으키기 → 가장 가까운 적 공격 → 안 연 보상 상자·진화의 방·상점 들르기 → 방을 깨면 열린 문 앞 자기 자리로 걸어가기 순서로 움직인다.
    /// 고르기 화면(진화·보상)은 ChoiceView.AutoPick으로 자동으로 고른다 (RunTest_TEMP가 켠다).
    /// 갈림길에서는 모든 봇이 같은 문(번호가 가장 작은 쪽: 위, 오른쪽, 아래, 왼쪽 순)으로 가서 같은 길을 고른다.
    /// 장애물에 막혀 움직이지 못하면 잠깐 옆으로 비켜 간다.
    /// </summary>
    public class RunBot_TEMP : MonoBehaviour
    {
        PlayerMotor attached;

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor != null && motor != attached)
            {
                attached = motor;
                motor.OverrideInput(new BotInput(motor));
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
            readonly HashSet<Object> gaveUp = new HashSet<Object>();
            Object visiting;
            float visitStarted;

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
                    if (e.IsDead || e.IsInvulnerable) continue; // 보호막 중인 보스는 두고 열매부터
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

                // 3) 안 연 보상 상자, 아직 안 쓴 진화의 방에 들른다 (6초 안에 못 가면 포기).
                if (VisitTarget(me, out Vector2 spot, out Object what))
                {
                    if (visiting != what) { visiting = what; visitStarted = Time.time; }
                    if (Time.time - visitStarted > 6f) { gaveUp.Add(what); visiting = null; }
                    else
                    {
                        AimWorld = spot;
                        Steer(me, (spot - me).normalized);
                        return;
                    }
                }

                // 4) 방을 깼으면 열린 문으로. 사람마다 문 앞 다른 자리로 가서 서로 막지 않게 한다.
                var room = Room.Current;
                if (room != null && room.CurrentState == Room.State.Cleared)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var side = (Room.Side)i;
                        var door = room.DoorAt(side);
                        if (door == null || !door.isActiveAndEnabled || !door.IsOpen) continue;
                        var mine = PlayerNetwork.LocalPlayer;
                        int slot = mine != null ? (int)(mine.OwnerClientId % 4) : 0;
                        Vector2 inward = -(Vector2)Room.StepOf(side);
                        Vector2 lateral = new Vector2(inward.y, -inward.x);
                        Vector2 target = (Vector2)door.transform.position + inward * 1.0f + lateral * ((slot - 1.5f) * 0.9f);
                        Vector2 to = target - me;
                        AimWorld = door.transform.position;
                        if (to.magnitude > 0.25f) Steer(me, to.normalized);
                        break;
                    }
                }
            }

            bool VisitTarget(Vector2 me, out Vector2 spot, out Object what)
            {
                spot = default; what = null;
                float best = float.MaxValue;
                foreach (var c in RewardChest.All)
                {
                    if (c == null || c.Opened || gaveUp.Contains(c)) continue;
                    float d = Vector2.Distance(c.transform.position, me);
                    if (d < best) { best = d; spot = c.transform.position; what = c; }
                }
                foreach (var sh in ShopStation.All)
                {
                    if (sh == null || sh.Visited || gaveUp.Contains(sh)) continue;
                    float d = Vector2.Distance(sh.transform.position, me);
                    if (d < best) { best = d; spot = sh.transform.position; what = sh; }
                }
                foreach (var e in Object.FindObjectsByType<EvolutionRoom>())
                {
                    if (e == null || e.UsedByLocalPlayer || gaveUp.Contains(e)) continue;
                    float d = Vector2.Distance(e.transform.position, me);
                    if (d < best) { best = d; spot = e.transform.position; what = e; }
                }
                return what != null && best > 0.05f;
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
