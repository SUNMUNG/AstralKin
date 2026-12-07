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
    /// 방 안에서는 장애물을 피해 가는 길찾기(0.25유닛 격자)로 움직인다. 그래도 3초쯤 못 움직이면 아무 쪽으로나 빠져나와 보고,
    /// 12초가 넘으면 방 가운데 근처의 빈 자리로 옮기고 로그("[RunBot] 끼임")를 남긴다 (시험이 멈추지 않게 하려는 것).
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

        /// <summary>TEMP(밸런스 시험 -shbalance): E(회복)·R(검기 강화)도 쓰게 한다. 사람에 가까운 피해·생존을 재려고.</summary>
        public static bool UseAllSkills;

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
            Room waitRoom;
            float waitSince;

            public BotInput(PlayerMotor motor)
            {
                this.motor = motor;
            }

            /// <summary>E는 체력이 70% 아래이고 쓸 수 있으면, R은 게이지가 차 있고 적이 가까우면 누른다.</summary>
            void UseSkills(float enemyDistance)
            {
                var hp = motor.GetComponent<PlayerHealth>();
                var combat = motor.GetComponent<PlayerCombat>();
                if (hp == null || combat == null || hp.IsDown) return;
                if (hp.Health < hp.MaxHealth * 0.7f && combat.ECooldownLeft <= 0f && combat.Stardust >= motor.Config.eStardustCost)
                    SkillEPressed = true;
                if (combat.UltReady && !combat.UltBuffActive && enemyDistance < 4f)
                    UltPressed = true;
            }

            public override void Read(Camera cam)
            {
                Vector2 me = motor.transform.position;
                Move = Vector2.zero;
                AttackHeld = false;
                ReviveHeld = false;
                SkillQPressed = false;
                SkillEPressed = false;
                UltPressed = false;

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
                    if (to.magnitude > 0.8f) Go(me, downed.transform.position);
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
                    if (toEnemy.magnitude > 1.2f) Go(me, enemy.HitPoint);
                    AttackHeld = toEnemy.magnitude < 1.8f;
                    if (toEnemy.magnitude < 6f && Time.time >= nextQ)
                    {
                        nextQ = Time.time + 5f;
                        SkillQPressed = true;
                    }
                    if (UseAllSkills) UseSkills(toEnemy.magnitude);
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
                        Go(me, spot);
                        return;
                    }
                }

                // 4) 싸움이 없으면 다음 갈 곳으로: 포털 → 가장 가까운 안 가 본 방 → 보스 문
                var run = RunDirector.Instance;
                if (run == null || run.Layout == null || !inFloorRoom || here.CurrentState == Room.State.Fighting) return;
                // 적이 있는 방에 들어왔는데 싸움이 아직 시작 전이면 나가지 않고 기다린다 (최대 5초).
                // 여기서 나가 버리면 남은 사람만 싸우는 방에 갇히고 나는 문 밖에 남는다.
                if (here.CurrentState == Room.State.Idle && here.HasEnemies && !here.SealedUntilFight)
                {
                    if (waitRoom != here) { waitRoom = here; waitSince = Time.time; }
                    if (Time.time - waitSince < 5f) return;
                }
                else waitRoom = null;
                var mine = PlayerNetwork.LocalPlayer;
                int slot = mine != null ? (int)(mine.OwnerClientId % 4) : 0;
                if (run.PortalOpen)
                {
                    Vector2 toPortal = run.PortalPosition - me;
                    AimWorld = run.PortalPosition;
                    if (toPortal.magnitude > 0.4f) Go(me, run.PortalPosition);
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
                // 먼저 문 앞에 줄을 맞춘다. 방금 들어온 문틀 안에 서 있을 때도 마찬가지다: 같은 벽의 다른 문으로 갈 때
                // 곧장 벽 너머를 겨누면 들어온 문으로 도로 나가 두 방 사이를 끝없이 오가게 된다.
                else if (Mathf.Abs(off) > 0.35f || depth > 1.6f) target = doorPos - outward * 1.2f;
                else target = doorPos + outward * 2.2f; // 문을 지나 옆방 안까지
                Vector2 toTarget = target - me;
                AimWorld = doorPos;
                if (toTarget.magnitude > 0.25f) Go(me, target);
            }

            // ---- 길찾기 (지금 방 안에서만. 문을 지나는 구간은 문 앞에 줄을 맞춘 뒤 곧장 간다) ----

            const float Cell = 0.25f;
            const float Body = 0.36f; // 캐릭터 반지름 0.3 + 여유
            Room gridRoom;
            int gridVersion = -1;
            int gw, gh;
            Vector2 gridMin;
            bool[] blocked;
            int[] dist;
            Room fieldRoom;
            Vector2 fieldTarget;
            float fieldAt = -10f;
            readonly Queue<int> open = new Queue<int>();
            static readonly int[] StepX = { 1, -1, 0, 0 };
            static readonly int[] StepY = { 0, 0, 1, -1 };

            /// <summary>목표로 간다. 목표가 지금 방 안(벽 안쪽)이면 장애물을 돌아가는 길로, 아니면 곧장.</summary>
            void Go(Vector2 me, Vector2 target)
            {
                Vector2 dir = target - me;
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.zero;
                var room = Room.Current;
                // 나는 문틀(벽 두께 안)에 서 있어도 된다: 길찾기가 먼저 가까운 빈 칸으로 데리고 나온다
                if (room != null && room.IsFloorRoom && room.WorldRect.Contains(me) && InsideWalls(room, target) && PathDir(room, me, target, out Vector2 path))
                    dir = path;
                Steer(me, dir);
            }

            static bool InsideWalls(Room room, Vector2 p)
            {
                var rect = room.WorldRect;
                float wall = room.WallUnits;
                return p.x > rect.xMin + wall && p.x < rect.xMax - wall && p.y > rect.yMin + wall && p.y < rect.yMax - wall;
            }

            Vector2 CellCenter(int cell) => gridMin + new Vector2((cell % gw + 0.5f) * Cell, (cell / gw + 0.5f) * Cell);

            int CellAt(Vector2 p)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt((p.x - gridMin.x) / Cell), 0, gw - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt((p.y - gridMin.y) / Cell), 0, gh - 1);
                return y * gw + x;
            }

            void BuildGrid(Room room)
            {
                gridRoom = room;
                gridVersion = room.LayoutVersion;
                var rect = room.WorldRect;
                gridMin = rect.min;
                gw = Mathf.Max(1, Mathf.CeilToInt(rect.width / Cell));
                gh = Mathf.Max(1, Mathf.CeilToInt(rect.height / Cell));
                blocked = new bool[gw * gh];
                dist = new int[gw * gh];
                float inset = room.WallUnits + Body;
                for (int i = 0; i < blocked.Length; i++)
                {
                    Vector2 c = CellCenter(i);
                    blocked[i] = c.x < rect.xMin + inset || c.x > rect.xMax - inset || c.y < rect.yMin + inset || c.y > rect.yMax - inset
                                 || room.InsideObstacle(c, Body);
                }
                fieldRoom = null;
            }

            /// <summary>그 자리에서 가장 가까운 지나갈 수 있는 칸 (2유닛 안에 없으면 -1).</summary>
            int FreeCell(Vector2 p)
            {
                int start = CellAt(p);
                if (!blocked[start]) return start;
                int sx = start % gw, sy = start / gw, best = -1;
                float bestSq = float.MaxValue;
                for (int dy = -8; dy <= 8; dy++)
                    for (int dx = -8; dx <= 8; dx++)
                    {
                        int x = sx + dx, y = sy + dy;
                        if (x < 0 || y < 0 || x >= gw || y >= gh || blocked[y * gw + x]) continue;
                        float sq = (CellCenter(y * gw + x) - p).sqrMagnitude;
                        if (sq < bestSq) { bestSq = sq; best = y * gw + x; }
                    }
                return best;
            }

            /// <summary>목표 칸에서 퍼져 나가며 칸마다 목표까지의 걸음 수를 적는다 (0.3초마다, 또는 목표가 움직였을 때).</summary>
            bool BuildField(Room room, Vector2 target)
            {
                if (fieldRoom == room && Time.time - fieldAt < 0.3f && (fieldTarget - target).sqrMagnitude < 0.09f) return true;
                int goal = FreeCell(target);
                if (goal < 0) { fieldRoom = null; return false; }
                fieldRoom = room;
                fieldTarget = target;
                fieldAt = Time.time;
                for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
                open.Clear();
                dist[goal] = 0;
                open.Enqueue(goal);
                while (open.Count > 0)
                {
                    int c = open.Dequeue();
                    int cx = c % gw, cy = c / gw, d = dist[c] + 1;
                    for (int k = 0; k < 4; k++)
                    {
                        int x = cx + StepX[k], y = cy + StepY[k];
                        if (x < 0 || y < 0 || x >= gw || y >= gh) continue;
                        int n = y * gw + x;
                        if (blocked[n] || dist[n] <= d) continue;
                        dist[n] = d;
                        open.Enqueue(n);
                    }
                }
                return true;
            }

            /// <summary>두 점 사이에 막힌 칸이 없는지.</summary>
            bool Clear(Vector2 a, Vector2 b)
            {
                float length = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / (Cell * 0.5f)));
                for (int i = 1; i <= steps; i++)
                    if (blocked[CellAt(Vector2.Lerp(a, b, i / (float)steps))]) return false;
                return true;
            }

            /// <summary>장애물을 돌아 목표로 가는 방향. 길이 없으면 false (그때는 곧장 가 본다).</summary>
            bool PathDir(Room room, Vector2 me, Vector2 target, out Vector2 dir)
            {
                dir = Vector2.zero;
                if (gridRoom != room || gridVersion != room.LayoutVersion) BuildGrid(room);
                if (!BuildField(room, target)) return false;
                int start = FreeCell(me);
                if (start < 0 || dist[start] == int.MaxValue) return false;
                // 내가 장애물에 바짝 붙어 막힌 칸 위에 있으면 먼저 가까운 빈 칸으로 나온다
                if (blocked[CellAt(me)])
                {
                    dir = (CellCenter(start) - me).normalized;
                    return true;
                }
                // 걸음 수가 줄어드는 쪽으로 따라가며, 곧장 갈 수 있는 가장 먼 칸을 겨눈다
                int cur = start;
                Vector2 aim = CellCenter(start);
                for (int step = 0; step < 24 && dist[cur] > 0; step++)
                {
                    int cx = cur % gw, cy = cur / gw, next = -1;
                    for (int k = 0; k < 4; k++)
                    {
                        int x = cx + StepX[k], y = cy + StepY[k];
                        if (x < 0 || y < 0 || x >= gw || y >= gh) continue;
                        int n = y * gw + x;
                        if (dist[n] < dist[cur] && (next < 0 || dist[n] < dist[next])) next = n;
                    }
                    if (next < 0) break;
                    Vector2 c = CellCenter(next);
                    if (step > 0 && !Clear(me, c)) break;
                    cur = next;
                    aim = c;
                }
                if (dist[cur] == 0 && Clear(me, target)) aim = target;
                Vector2 to = aim - me;
                if (to.sqrMagnitude < 0.0004f) to = target - me;
                dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.zero;
                return true;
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
                        if (layout.Rooms[t].Type == NodeType.Hidden && !run.HiddenOpen) continue; // 숨겨진 벽이 열리기 전에는 갈 수 없다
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

            int stuckChecks;

            /// <summary>
            /// 가려는 방향으로 움직이되, 0.4초 동안 거의 못 움직였으면 0.8초 옆으로 비켜 간다 (옆도 막히면 반대쪽).
            /// 3초쯤 계속 못 움직이면 아무 쪽으로나 가 보고, 12초가 넘으면 방 가운데 근처의 빈 자리로 옮긴다.
            /// </summary>
            void Steer(Vector2 me, Vector2 dir)
            {
                if (Time.time - lastMoveCheck > 1.5f)
                {
                    // 한동안 움직이려 하지 않았다 (제자리에서 싸우는 중 등): 끼임 세기를 새로 시작한다
                    lastPos = me;
                    lastMoveCheck = Time.time;
                    stuckChecks = 0;
                }
                else if (Time.time - lastMoveCheck > 0.4f)
                {
                    bool stuck = Vector2.Distance(me, lastPos) < 0.1f;
                    lastPos = me;
                    lastMoveCheck = Time.time;
                    stuckChecks = stuck ? stuckChecks + 1 : 0;
                    if (stuck)
                    {
                        if (Time.time < sidestepUntil) sidestepSign = -sidestepSign;
                        sidestep = new Vector2(-dir.y, dir.x) * sidestepSign;
                        sidestepUntil = Time.time + 0.8f;
                    }
                    if (stuckChecks == 8 || stuckChecks == 16 || stuckChecks == 24)
                    {
                        var room = Room.Current;
                        Debug.Log($"[RunBot] 끼임 {stuckChecks * 0.4f:0.#}초: {(room != null ? room.name : "방 없음")} 위치 {me.x:0.00},{me.y:0.00}" +
                                  (room != null ? $" (방 가운데에서 {me.x - room.Center.x:0.00},{me.y - room.Center.y:0.00})" : "") + " → 아무 쪽으로나 빠져나와 본다");
                        float angle = Random.value * Mathf.PI * 2f;
                        sidestep = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        sidestepUntil = Time.time + 0.8f;
                    }
                    else if (stuckChecks >= 30)
                    {
                        stuckChecks = 0;
                        var room = Room.Current;
                        if (room != null && room.IsFloorRoom)
                        {
                            if (gridRoom != room || gridVersion != room.LayoutVersion) BuildGrid(room);
                            int free = FreeCell(room.Center);
                            Vector2 spot = free >= 0 ? CellCenter(free) : room.Center;
                            Debug.Log($"[RunBot] 끼임 12초: {room.name} 위치 {me.x:0.00},{me.y:0.00} → 방 가운데 근처 {spot.x:0.00},{spot.y:0.00}(으)로 옮김");
                            RunDirector.TeleportLocal(spot);
                        }
                    }
                }
                Move = Time.time < sidestepUntil ? (sidestep + dir * 0.3f).normalized : dir;
            }
        }
    }
}
