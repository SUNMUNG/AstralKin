using AstralKin.Combat;
using AstralKin.Net;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 HUD·메뉴가 나오면 교체.
    /// 접속 전: 방 열기(혼자 하기 포함) / IP로 참가 버튼. 접속 후: 체력·방어막·대시·쿨타임·궁극기 게이지,
    /// 접속한 플레이어 목록, 일으키기 안내를 화면 왼쪽 위에 글자로 보여 준다.
    /// 실행 인자(시험용): -nkhost 방 열기, -nkjoin 주소 참가, -nkbot 자동 조종, -nkevolve 자동 조종이 진화의 방으로 가서 2번 갈래를 고름,
    /// -nkskills 자동 조종이 E(회복)와 R(검기 강화)을 쓰고 모든 플레이어의 체력과 강화 남은 시간을 기록함.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public StubRoom room;
        GUIStyle style;
        string joinAddress = "127.0.0.1";

        void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            var session = NetSession.Instance;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-nkbot" && GetComponent<NetTestBot>() == null) gameObject.AddComponent<NetTestBot>();
                if (args[i] == "-nkskills") NetTestBot.UseSkills = true;
                if (args[i] == "-nkevolve")
                {
                    NetTestBot.GoEvolve = true;
                    EvolutionChoiceView_TEMP.AutoPick = true;
                    EvolutionChoiceView_TEMP.AutoPickIndex = 1;
                }
                if (session == null) continue;
                if (args[i] == "-nkhost") session.StartHost();
                if (args[i] == "-nkjoin")
                {
                    if (i + 1 < args.Length) joinAddress = args[i + 1];
                    session.StartClient(joinAddress);
                }
            }
        }

        void OnGUI()
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            float y = 10f;
            var session = NetSession.Instance;
            if (session != null && !session.IsRunning)
            {
                Line(ref y, "Not connected");
                if (GUI.Button(new Rect(12f, y, 220f, 30f), "Host (also for solo play)")) session.StartHost();
                y += 36f;
                joinAddress = GUI.TextField(new Rect(12f, y, 140f, 26f), joinAddress);
                if (GUI.Button(new Rect(158f, y, 74f, 26f), "Join")) session.StartClient(joinAddress);
                y += 32f;
                if (!string.IsNullOrEmpty(session.LastDisconnectReason)) Line(ref y, "Disconnected: " + session.LastDisconnectReason);
                return;
            }
            if (session != null)
            {
                Line(ref y, $"{(session.IsHost ? "HOST" : "CLIENT")}  players {session.PlayerCount}/{NetSession.MaxPlayers}  port {session.Port}");
                if (GUI.Button(new Rect(330f, 8f, 70f, 24f), "Leave")) session.Leave();
            }

            var motor = PlayerMotor.Local;
            if (motor == null)
            {
                Line(ref y, "Connecting...");
                return;
            }
            var hp = motor.GetComponent<PlayerHealth>();
            var combat = motor.GetComponent<PlayerCombat>();
            var me = PlayerNetwork.LocalPlayer;

            var myForm = motor.GetComponent<PlayerForm>();
            if (myForm != null && myForm.Current != null) Line(ref y, $"Form: {myForm.Current.displayName}  (tier {myForm.Tier}, orbit {myForm.UnlockedOrbit})");
            Line(ref y, $"HP {hp.Health:0}/{hp.MaxHealth:0}   Shield {hp.Shield:0}/{hp.MaxShield:0}");
            Bar(ref y, hp.Health / hp.MaxHealth, new Color(0.9f, 0.3f, 0.35f));
            Bar(ref y, hp.MaxShield > 0 ? hp.Shield / hp.MaxShield : 0f, new Color(0.45f, 0.75f, 1f));
            Line(ref y, $"Dash {motor.DashCharges}/{motor.MaxDashCharges}" + (motor.DashCharges < motor.MaxDashCharges ? $"  ({motor.DashRechargeProgress * 100f:0}%)" : ""));
            Line(ref y, $"Q {(combat.QCooldownLeft > 0 ? combat.QCooldownLeft.ToString("0.0") + "s" : "READY")}   E {(combat.ECooldownLeft > 0 ? combat.ECooldownLeft.ToString("0.0") + "s" : "READY")}");
            // TEMP: 스타더스트 게이지는 NK 시험 HUD에만 보인다 (NK 12/1)
            Line(ref y, $"Stardust {combat.Stardust:0}/{combat.StardustMax:0}   (Q {motor.Config.qStardustCost:0} / E {motor.Config.eStardustCost:0})");
            Bar(ref y, combat.Stardust / combat.StardustMax, new Color(0.75f, 0.6f, 1f));
            var bonus = motor.Bonuses;
            Line(ref y, $"PhysAtk {bonus.PhysicalAttack:0}  MagAtk {bonus.MagicAttack:0}  Crit {bonus.CritChancePercent:0}% x{bonus.TotalCritMultiplier:0.##}  Amp {bonus.DamageAmpPercent + bonus.TempDamageAmpPercent:0}%  AtkSpd {bonus.AttackSpeedPercent + bonus.TempAttackSpeedPercent:0}%  Def {bonus.DamageReductionPercent:0}%");
            Line(ref y, $"R {combat.UltGauge:0}/{combat.UltGaugeMax:0}" + (combat.UltReady ? "  READY" : "") + (combat.UltBuffActive ? $"  BLADE WAVES {combat.UltBuffLeft:0.0}s" : ""));
            Bar(ref y, combat.UltGauge / combat.UltGaugeMax, new Color(1f, 0.85f, 0.35f));
            if (combat.Charge01 > 0f) Line(ref y, $"Charge {combat.Charge01 * 100f:0}%");
            if (room != null && room.Running)
            {
                Line(ref y, room.Cleared ? $"ROOM CLEAR  {room.Elapsed:0.0}s" : $"Wave {room.WaveNumber}/{room.WaveCount}  {room.Elapsed:0.0}s  enemies {StubEnemy.Alive.Count}");
            }
            else Line(ref y, $"enemies {StubEnemy.Alive.Count}");

            // 일으키기 안내
            if (me != null)
            {
                if (hp.IsDown)
                {
                    Line(ref y, me.ReviveProgress01 > 0f ? $"DOWN - being revived {me.ReviveProgress01 * 100f:0}%" : "DOWN - a teammate can hold F next to you");
                    Bar(ref y, me.ReviveProgress01, new Color(0.6f, 1f, 0.7f));
                }
                else if (me.ReviveTarget != null)
                {
                    Line(ref y, $"Reviving... {me.ReviveTarget.ReviveProgress01 * 100f:0}%  (keep holding F)");
                    Bar(ref y, me.ReviveTarget.ReviveProgress01, new Color(0.6f, 1f, 0.7f));
                }
                else if (me.FindDownedAllyInRange() != null) Line(ref y, $"Hold F to revive ({motor.Config.reviveHoldTime:0}s)");
            }

            // 접속한 플레이어 목록
            foreach (var p in PlayerNetwork.All)
            {
                if (p == me) continue;
                Line(ref y, $"P{p.OwnerClientId}  HP {p.Health.Health:0}  Shield {p.Health.Shield:0}" + (p.IsDown ? "  DOWN" : "") + (p.Form != null && p.Form.Current != null ? "  " + p.Form.Current.displayName : ""));
            }

            y += 6f;
            Line(ref y, $"[E] Heal {motor.Config.eHealPercent:0}% max HP   [R] Blade waves {motor.Config.ultBuffDuration:0}s (basic attacks fire a wave)");
            Line(ref y, $"[F2] Hit flash {(HitFlash.Enabled ? "ON" : "OFF")}   [F3] Hit stop {(HitStop.Enabled ? (HitStop.SuppressFreeze ? "OFF (multi)" : "ON") : "OFF")}   [Backspace] Restart (host)");
            Line(ref y, $"[I] Inventory   [F5] Random item  [F6] Boss  [F4] Seal/Potion/Stone  [F7/F8] Map theme  [1-4] Use consumable   Currency {AstralKin.Shop.RunCurrency.Amount}");
        }

        void Line(ref float y, string text)
        {
            GUI.Label(new Rect(12f, y, 900f, 24f), text, style);
            y += 22f;
        }

        void Bar(ref float y, float t, Color c)
        {
            var bg = new Rect(12f, y + 2f, 200f, 8f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(bg, Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(new Rect(bg.x, bg.y, bg.width * Mathf.Clamp01(t), bg.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            y += 14f;
        }
    }
}
