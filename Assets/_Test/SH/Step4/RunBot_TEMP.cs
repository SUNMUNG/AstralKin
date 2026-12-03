using AstralKin.Enemies;
using AstralKin.Map;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 테스트 기획 맵 시험용 자동 조종 (실행 인자 -shbot). 사람 없이 한 판을 끝까지 돌려 보는 용도.
    /// 쓰러진 동료 일으키기 → 지금 방의 가장 가까운 적 공격 → 지금 방의 안 연 보상 상자·진화의 방·상점 들르기
    /// → 가장 가까운 안 가 본 방으로 문을 걸어서 지나가기 → 다 돌았으면 보스 문 앞에 모이기 → 보스를 깨면 포털로 순서로 움직인다.
    /// 고르기 화면(진화·보상)은 ChoiceView.AutoPick으로 자동으로 고른다 (RunTest_TEMP가 켠다).
    /// 엘리트 방(선택 방)도 들른다. 봇끼리는 같은 순서로 방을 고르고, 3초 따라가기로 한 방에 모인다.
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

                // 2) 지금 방의 가장 가까운 적 공격 (방이 모두 놓여 있어서 다른 방의 적은 벽 너머다)
                var here = Room.Current;
                bool inFloorRoom = here != null && here.IsFloorRoom;
                Rect hereRect = inFloorRoom ? here.WorldRect : default;
                Enemy enemy = null;
                best = float.MaxValue;
                foreach (var e in Enemy.Alive)
                {
                    if (e.IsDead || e.IsInvulnerable) continue; // 보호막 중인 보스는 두고 열매부터
                    if (inFloorRoom && !hereRect.Contains(e.HitPoint)) continue;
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
                if (VisitTarget(me, inFloorRoom, hereRect, out Vector2 spot, out Object what))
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

                // 4) 싸움이 없으면 다음 갈 곳으로: 포털 → 가장 가까운 안 가 본 방 → 보스 문
                var run = RunDirector.Instance;
                if (run == null || run.Layout == null || !inFloorRoom || here.CurrentState == Room.State.Fighting) return;
                var mine = PlayerNetwork.LocalPlayer;
                int slot = mine != null ? (int)(mine.OwnerClientId % 4) : 0;
                if (run.PortalOpen)
                {
                    Vector2 toPortal = run.PortalPosition - me;
                    AimWorld = run.PortalPosition;
                    if (toPortal.magnitude > 0.4f) Steer(me, toPortal.normalized);
                    return;
                }
                int index = here.FloorIndex;
                if (index < 0 || index >= run.Layout.Rooms.Count) return;
                int door = NextDoor(run, index, out bool bossDoor);
                if (door < 0 || door >= here.FloorDoorCount) return;

                Vector2 doorPos = here.FloorDoorPosition(door);
                Vector2 outward = Room.StepOf(here.FloorDoorSpec(door).side);
                Vector2 lateral = new Vector2(outward.y, -outward.x);
                Vector2 rel = me - doorPos;
                float off = Vector2.Dot(rel, lateral);
                float depth = -Vector2.Dot(rel, outward); // 문에서 방 안쪽으로 얼마나 들어와 있는지
                Vector2 target;
                if (bossDoor) target = doorPos - outward * 0.9f + lateral * ((slot - 1.5f) * 0.5f); // 보스 문은 앞에 모여 선다
                else if (Mathf.Abs(off) > 0.35f && depth > 0.2f) target = doorPos - outward * 1.2f; // 먼저 문 앞에 줄을 맞춘다
                else target = doorPos + outward * 2.2f; // 문을 지나 옆방 안까지
                Vector2 toTarget = target - me;
                AimWorld = doorPos;
                if (toTarget.magnitude > 0.25f) Steer(me, toTarget.normalized);
            }

            /// <summary>
            /// 지금 방(here)에서 나갈 문 번호. 가 본 방들을 지나 가장 가까운 안 가 본 방(보스 제외)으로 가는 첫 문이고,
            /// 다 가 봤으면 보스 방 쪽 문이다. bossDoor는 그 문이 바로 보스 문일 때 참. 갈 곳이 없으면 -1.
            /// </summary>
            static int NextDoor(RunDirector run, int here, out bool bossDoor)
            {
                bossDoor = false;
                var layout = run.Layout;
                int n = layout.Rooms.Count;
                var first = new int[n];
                var seen = new bool[n];
                var queue = new Queue<int>();
                seen[here] = true;
                queue.Enqueue(here);
                int bossVia = -1;
                bool bossNext = false;
                while (queue.Count > 0)
                {
                    int r = queue.Dequeue();
                    var doors = layout.Rooms[r].Doors;
                    for (int i = 0; i < doors.Count; i++)
                    {
                        int t = doors[i].Target;
                        if (t < 0 || t >= n || seen[t]) continue;
                        seen[t] = true;
                        int via = r == here ? i : first[r];
                        first[t] = via;
                        if (t == layout.BossIndex)
                        {
                            bossVia = via;
                            bossNext = r == here;
                            continue;
                        }
                        if (!run.IsVisited(t)) return via;
                        queue.Enqueue(t);
                    }
                }
                if (bossVia < 0 || run.IsVisited(layout.BossIndex)) return -1;
                bossDoor = bossNext;
                return bossVia;
            }

            bool VisitTarget(Vector2 me, bool inFloorRoom, Rect rect, out Vector2 spot, out Object what)
            {
                spot = default; what = null;
                float best = float.MaxValue;
                foreach (var c in RewardChest.All)
                {
                    if (c == null || c.Opened || gaveUp.Contains(c)) continue;
                    if (inFloorRoom && !rect.Contains(c.transform.position)) continue;
                    float d = Vector2.Distance(c.transform.position, me);
                    if (d < best) { best = d; spot = c.transform.position; what = c; }
                }
                foreach (var sh in ShopStation.All)
                {
                    if (sh == null || sh.Visited || gaveUp.Contains(sh)) continue;
                    if (inFloorRoom && !rect.Contains(sh.transform.position)) continue;
                    float d = Vector2.Distance(sh.transform.position, me);
                    if (d < best) { best = d; spot = sh.transform.position; what = sh; }
                }
                foreach (var e in Object.FindObjectsByType<EvolutionRoom>())
                {
                    if (e == null || e.UsedByLocalPlayer || gaveUp.Contains(e)) continue;
                    if (inFloorRoom && !rect.Contains(e.transform.position)) continue;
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
