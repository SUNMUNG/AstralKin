using AstralKin.Inventory;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: 멀티 시험용 자동 조종. 사람 없이 두 번째 창을 움직이게 하려고 만들었다 (실행 인자 -nkbot).
    /// 쓰러진 동료가 있으면 다가가서 F를 누르고, 없으면 가장 가까운 가짜 적에게 다가가 공격한다.
    /// GoEvolve가 켜져 있으면(-nkevolve) 적이 없을 때 진화의 방으로 걸어간다 (1층 방에서 2단, 2층 방에서 3단까지).
    /// 적이 없을 때 주울 수 있는 바닥 아이템이 있으면 주우러 간다.
    /// UseSkills가 켜져 있으면(-nkskills) 체력이 깎였을 때 E(회복)를, 게이지가 차면 R(검기 강화)을 쓰고,
    /// 이 창에서 보이는 모든 플레이어의 체력과 검기 강화 남은 시간을 1초마다 기록한다 (다른 PC에 보이는지 확인용).
    /// </summary>
    public class NetTestBot : MonoBehaviour
    {
        public static bool GoEvolve;
        public static bool UseSkills;

        PlayerMotor attached;

        float nextLog;
        float nextSkillLog;

        void Update()
        {
            if (UseSkills && Time.unscaledTime >= nextSkillLog)
            {
                // 자동 시험용 기록: 이 창에서 보이는 모든 플레이어의 체력과 검기 강화 남은 시간
                nextSkillLog = Time.unscaledTime + 1f;
                var skills = new System.Text.StringBuilder("[NKBOT] skills:");
                foreach (var p in PlayerNetwork.All)
                    skills.Append($" P{p.OwnerClientId}{(p.IsOwner ? "(me)" : "")} HP {p.Health.Health:0}/{p.Health.MaxHealth:0} waves {p.Combat.UltBuffLeft:0.0}s");
                Debug.Log(skills.ToString());
            }
            if (GoEvolve && Time.unscaledTime >= nextLog)
            {
                // 자동 시험용 기록: 이 창에서 보이는 모든 플레이어의 형태
                nextLog = Time.unscaledTime + 2f;
                var sb = new System.Text.StringBuilder("[NKBOT] forms:");
                foreach (var p in PlayerNetwork.All)
                    sb.Append(" P" + p.OwnerClientId + "=" + (p.Form != null && p.Form.Current != null ? p.Form.Current.displayName : "?") + " maxHP " + p.Health.MaxHealth);
                Debug.Log(sb.ToString());
            }
            var motor = PlayerMotor.Local;
            if (motor == null || motor == attached) return;
            attached = motor;
            motor.OverrideInput(new BotInput(motor));
            var inventory = motor.GetComponent<PlayerInventory>();
            if (inventory != null) inventory.Acquired += item => OnItem(inventory, item);
        }

        /// <summary>
        /// 자동 시험용: 아이템을 받으면(보관함으로 들어온다) 기록한다. 바깥 고리에 빈 칸이 있으면 거기에 넣고,
        /// 넣을 수 없으면 발밑에 다시 내려놓는다 (양쪽 방향 주기 시험).
        /// </summary>
        static void OnItem(PlayerInventory inventory, ItemData item)
        {
            if (item.kind != ItemKind.Passive)
            {
                Debug.Log($"[NKBOT] got {item.KindName}: {item.displayName}, consumable slot1 x{inventory.ConsumableCount(0)}, stones {inventory.EvolutionStones}");
                return;
            }
            int index = inventory.Stash.Count - 1;
            for (int s = 0; s < OrbitInventory.Spokes; s++)
            {
                if (!inventory.PlaceFromStash(index, OrbitRing.Outer, s)) continue;
                Debug.Log($"[NKBOT] item placed: {item.displayName} spoke {s} synergy tier {inventory.SynergyTier(OrbitInventory.SynergyIndex(item.tag))}");
                return;
            }
            bool ok = inventory.DropForTeammate(index);
            Debug.Log($"[NKBOT] item kept in stash: {item.displayName}, dropped back: {ok}, stash now {inventory.Stash.Count}");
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
                SkillEPressed = false;
                UltPressed = false;
                if (UseSkills)
                {
                    // E: 체력이 깎였고 쓸 수 있으면 회복. R: 게이지가 차면 검기 강화
                    var hp = motor.GetComponent<PlayerHealth>();
                    var combat = motor.GetComponent<PlayerCombat>();
                    if (hp != null && combat != null && !hp.IsDown)
                    {
                        if (hp.Health < hp.MaxHealth * 0.8f && combat.ECooldownLeft <= 0f && combat.Stardust >= motor.Config.eStardustCost)
                        {
                            SkillEPressed = true;
                            Debug.Log($"[NKBOT] press E (heal) at HP {hp.Health:0}/{hp.MaxHealth:0}");
                        }
                        if (combat.UltReady && !combat.UltBuffActive)
                        {
                            UltPressed = true;
                            Debug.Log("[NKBOT] press R (blade waves)");
                        }
                    }
                }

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
                if (enemy == null)
                {
                    // 주울 수 있는 바닥 아이템이 있으면 그리로 걸어간다 (동료가 내려놓은 아이템 받기 시험)
                    foreach (var w in AstralKin.Shop.WorldItem.All)
                    {
                        if (!w.IsForLocalPlayer) continue;
                        Vector2 toItem = (Vector2)w.transform.position - me;
                        AimWorld = w.transform.position;
                        if (toItem.magnitude > 0.2f) Move = toItem.normalized;
                        return;
                    }
                    if (!GoEvolve) return;
                    var form = motor.GetComponent<PlayerForm>();
                    // 지금 단계에 맞는 층의 진화의 방으로 간다 (1단이면 1층 방, 2단이면 2층 방)
                    EvolutionRoom room = null;
                    if (form != null)
                        foreach (var r in Object.FindObjectsByType<EvolutionRoom>(FindObjectsSortMode.None))
                            if (r.floor == form.Tier && !r.UsedByLocalPlayer) room = r;
                    if (room == null) return;
                    Vector2 toRoom = (Vector2)room.transform.position - me;
                    AimWorld = room.transform.position;
                    if (toRoom.magnitude > 0.3f) Move = toRoom.normalized;
                    return;
                }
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
