using System.Collections.Generic;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 3맵 보스 후보 B: 신기루 여왕 (기믹). 시안 m3b_mirage.
    /// - 분신: 여왕이 자리를 옮기며 분신 3개를 세운다. 분신은 그림뿐이라 맞지 않고, 진짜만 바닥 그림자가 있다.
    ///   분신도 탄을 쏴서 공격만 보고는 진짜를 알 수 없다.
    /// - 거울 조각: 방에 거울 자리가 생기고, 탄이 거울에 닿으면 가장 가까운 사람 쪽으로 튕겨 온다.
    /// - 자리 바꾸기: 한 사람과 분신 하나의 자리를 바꾼다.
    /// 수치 TEMP.
    /// </summary>
    public class MirageQueenBoss : BossBase
    {
        [SerializeField] int cloneCount = 3;
        [SerializeField] int fanBullets = 5;
        [SerializeField] float fanSpread = 50f;
        [SerializeField] int mirrorCount = 3;

        readonly NetworkVariable<bool> netClonesOn = new NetworkVariable<bool>(false);
        readonly List<Vector2> clonePositions = new List<Vector2>();
        readonly List<SpriteRenderer> cloneViews = new List<SpriteRenderer>();
        SpriteRenderer shadow;
        bool clonesOn;

        protected override float HitHeight => 1.3f;

        protected override void DefinePatterns()
        {
            // 처음엔 분신부터 세운다. 분신이 서 있으면 자리 바꾸기도 쓴다.
            Add("분신", Shuffle).Cooldown(9f).NoChain().Priority().When(() => !clonesOn);
            Add("분신", Shuffle).Cooldown(9f).NoChain().Weight(0.7f).When(() => clonesOn);
            Add("부채 탄", Volley).Weight(1.5f);
            Add("거울 조각", Mirrors);
            Add("자리 바꾸기", Swap).Cooldown(7f).Target(Aim.Random).When(() => clonesOn && clonePositions.Count > 0 && PlayerNetwork.All.Count > 0);
        }

        float Shuffle()
        {
            Rect r = Area();
            var spots = new List<Vector2>();
            for (int i = 0; i <= cloneCount; i++)
                spots.Add(new Vector2(Mathf.Lerp(r.xMin + 2.5f, r.xMax - 2.5f, i / (float)cloneCount), r.yMax - Random.Range(2.5f, 4.5f)));
            int real = Random.Range(0, spots.Count);
            Vector2 me = ClampBody(spots[real]);
            spots.RemoveAt(real);
            transform.position = me;
            body.position = me;
            clonesOn = true;
            if (IsSpawned) netClonesOn.Value = true;
            var arr = spots.ToArray();
            if (IsSpawned) ClonesRpc(arr);
            else SetClones(arr);
            return 0.4f;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ClonesRpc(Vector2[] spots) => SetClones(spots);

        void SetClones(Vector2[] spots)
        {
            clonePositions.Clear();
            clonePositions.AddRange(spots);
        }

        float Volley()
        {
            Fan(HitPoint, AngleOf(TargetPos - HitPoint), fanBullets, fanSpread);
            if (!clonesOn) return 0.3f;
            foreach (var c in clonePositions)
            {
                Vector2 from = c + Vector2.up * HitHeight;
                Fan(from, AngleOf(TargetPos - from), fanBullets - 2, fanSpread * 0.7f, 0.9f, 0.7f);
            }
            return 0.3f;
        }

        float Mirrors()
        {
            float longest = 0f;
            for (int i = 0; i < mirrorCount + (Enraged ? 1 : 0); i++)
            {
                Vector2 mirror = RandomPoint(2f);
                Vector2 from = HitPoint;
                float dist = (mirror - from).magnitude;
                float travel = dist / Mathf.Max(0.1f, config.projectileSpeed * SpeedMul);
                longest = Mathf.Max(longest, travel);
                Marks(new[] { mirror }, 0.6f, travel + 0.2f, new Color(0.75f, 0.93f, 1f, 0.45f)); // 거울 자리 표시 (피해 없음)
                PatternFx("mirage_mirror", mirror, 0f);
                Shots(from, new[] { AngleOf(mirror - from) }, new[] { 1f });
                After(travel, () =>
                {
                    var players = PlayerPositions();
                    if (players.Count == 0) return;
                    Vector2 best = players[0];
                    foreach (var p in players) if ((p - mirror).sqrMagnitude < (best - mirror).sqrMagnitude) best = p;
                    Fan(mirror, AngleOf(best - mirror), 3, 20f, 1.2f);
                });
            }
            return longest + 0.3f;
        }

        float Swap()
        {
            var players = new List<PlayerNetwork>();
            foreach (var p in PlayerNetwork.All) if (p != null && !p.IsDown && !p.HiddenFromEnemies) players.Add(p);
            if (players.Count == 0) return Volley();
            var who = players[Random.Range(0, players.Count)];
            int ci = Random.Range(0, clonePositions.Count);
            Vector2 clonePos = clonePositions[ci];
            Vector2 playerPos = who.transform.position;
            Marks(new[] { clonePos, playerPos }, 0.8f, 0.9f, MarkColor);
            After(0.9f, () =>
            {
                if (who == null) return;
                clonePositions[ci] = ClampToArea(playerPos);
                var arr = clonePositions.ToArray();
                if (IsSpawned) SwapRpc(who.OwnerClientId, clonePos, arr);
                else { SetClones(arr); AstralKin.Map.RunDirector.TeleportLocal(clonePos); }
            });
            return 0.9f;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SwapRpc(ulong clientId, Vector2 to, Vector2[] clones)
        {
            SetClones(clones);
            var me = PlayerNetwork.LocalPlayer;
            if (me != null && me.OwnerClientId == clientId) AstralKin.Map.RunDirector.TeleportLocal(to);
        }

        // ---- 그림 (모든 PC) ----

        protected override void ClientTick()
        {
            bool on = !IsDead && (IsSpawned && !IsServer ? netClonesOn.Value : clonesOn);
            if (shadow == null && visual != null)
            {
                shadow = BossSprites.NewRenderer("Shadow", BossSprites.Circle, new Color(0f, 0f, 0.05f, 0.45f), -30500, transform);
                shadow.transform.localScale = new Vector3(1.6f, 0.5f, 1f);
            }
            if (shadow != null) shadow.enabled = !IsDead;
            while (cloneViews.Count < clonePositions.Count)
                cloneViews.Add(BossSprites.NewRenderer("Mirage_Clone", null, Color.white, 0));
            for (int i = 0; i < cloneViews.Count; i++)
            {
                var v = cloneViews[i];
                bool show = on && i < clonePositions.Count && visual != null;
                v.enabled = show;
                if (!show) continue;
                v.sprite = visual.sprite;
                v.color = visual.color;
                v.sortingOrder = visual.sortingOrder;
                v.transform.position = (Vector3)clonePositions[i] + visual.transform.localPosition;
                v.transform.localScale = visual.transform.lossyScale;
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            foreach (var v in cloneViews) if (v != null) Destroy(v.gameObject);
        }
    }
}
