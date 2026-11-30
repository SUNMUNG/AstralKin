using AstralKin.Combat;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 HUD가 나오면 교체. 체력·방어막·대시·쿨타임·궁극기 게이지를 화면 왼쪽 위에 글자로 보여 준다.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public StubRoom room;
        GUIStyle style;

        void OnGUI()
        {
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            var hp = motor.GetComponent<PlayerHealth>();
            var combat = motor.GetComponent<PlayerCombat>();
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };

            float y = 10f;
            Line(ref y, $"HP {hp.Health:0}/{hp.MaxHealth:0}   Shield {hp.Shield:0}/{hp.MaxShield:0}");
            Bar(ref y, hp.Health / hp.MaxHealth, new Color(0.9f, 0.3f, 0.35f));
            Bar(ref y, hp.MaxShield > 0 ? hp.Shield / hp.MaxShield : 0f, new Color(0.45f, 0.75f, 1f));
            Line(ref y, $"Dash {motor.DashCharges}/{motor.Config.dashCharges}" + (motor.DashCharges < motor.Config.dashCharges ? $"  ({motor.DashRechargeProgress * 100f:0}%)" : ""));
            Line(ref y, $"Q {(combat.QCooldownLeft > 0 ? combat.QCooldownLeft.ToString("0.0") + "s" : "READY")}   E {(combat.ECooldownLeft > 0 ? combat.ECooldownLeft.ToString("0.0") + "s" : "READY")}");
            Line(ref y, $"R {combat.UltGauge:0}/{combat.UltGaugeMax:0}" + (combat.UltReady ? "  READY" : ""));
            Bar(ref y, combat.UltGauge / combat.UltGaugeMax, new Color(1f, 0.85f, 0.35f));
            if (combat.Charge01 > 0f) Line(ref y, $"Charge {combat.Charge01 * 100f:0}%");
            if (room != null)
            {
                Line(ref y, room.Cleared ? $"ROOM CLEAR  {room.Elapsed:0.0}s" : $"Wave {room.WaveNumber}/{room.WaveCount}  {room.Elapsed:0.0}s  enemies {StubEnemy.Alive.Count}");
            }
            if (hp.IsDown) Line(ref y, "DOWN (TEMP: 2s respawn)");
            y += 6f;
            Line(ref y, $"[F2] Hit flash {(HitFlash.Enabled ? "ON" : "OFF")}   [F3] Hit stop {(HitStop.Enabled ? "ON" : "OFF")}   [Backspace] Restart");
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
