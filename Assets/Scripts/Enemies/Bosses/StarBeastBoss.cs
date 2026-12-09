using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 5맵 보스 후보 C: 별을 삼키는 짐승 (기믹). 시안 m5c_beast.
    /// - 중력 흐름: 방 전체가 한쪽으로 천천히 끌린다 (방향이 번갈아 바뀜). 기둥 뒤(흐름 반대쪽)에 서면 버틴다.
    /// - 삼킨 별 뱉기: 큰 원 예고 뒤 떨어져 터지고, 그 자리에서 탄이 퍼진다.
    /// - 울부짖기: 가슴 별빛이 다 차면(몸이 점점 밝아짐) 방 전체 광역기. 짐승에서 봤을 때 기둥 뒤만 안전하다.
    /// - 협동: 숨을 기둥이 적어서 자리를 나눠 쓴다.
    /// TEMP: 기둥은 코드로 그린 네모 (막히지 않고 그림만, 안전 자리만 정한다).
    /// 수치 TEMP.
    /// </summary>
    public class StarBeastBoss : BossBase
    {
        [SerializeField] int pillarCount = 3;
        [SerializeField] float shelterRadius = 1.1f;
        [SerializeField] float flowSpeed = 1.4f;
        [SerializeField] float flowSwap = 10f;
        [SerializeField] float spitRadius = 2f;
        [SerializeField] float spitDamage = 16f;
        [SerializeField] float roarCharge = 18f;
        [SerializeField] float roarWarn = 2.5f;
        [SerializeField] float roarDamage = 30f;

        readonly NetworkVariable<int> netFlow = new NetworkVariable<int>(0);
        readonly List<Vector2> pillars = new List<Vector2>();
        readonly List<SpriteRenderer> pillarViews = new List<SpriteRenderer>();
        int flow; // -1 왼쪽, 1 오른쪽, 0 없음
        float nextFlowSwap, chargeStart, roarAt;
        BossPull pull;
        BossOverlay roarOverlay;

        protected override float HitHeight => 1.3f;
        int Flow => IsSpawned && !IsServer ? netFlow.Value : flow;

        protected override void Awake()
        {
            base.Awake();
            nextFlowSwap = Time.time + 4f;
            chargeStart = Time.time;
        }

        protected override void OnBattleStart()
        {
            if (pillars.Count == 0) PlacePillars();
        }

        protected override bool Busy => roarAt > 0f;

        protected override void DefinePatterns()
        {
            // 가슴 별빛이 다 차면 무조건 울부짖기 (다른 패턴에 이어 쓰지 않는다)
            Add("울부짖기", Roar).Priority().NoChain().Recover(1.5f).Windup(0.2f).When(() => roarAt <= 0f && Time.time - chargeStart >= roarCharge);
            Add("삼킨 별 뱉기", Spit).Target(Aim.Random);
            Add("부채 탄", FanShot);
        }

        float FanShot()
        {
            Fan(HitPoint, AngleOf(TargetPos - HitPoint), Enraged ? 9 : 7, 60f, 0.8f);
            return 0.3f;
        }

        void PlacePillars()
        {
            Rect r = Area();
            var pts = new Vector2[pillarCount];
            for (int i = 0; i < pillarCount; i++)
                pts[i] = new Vector2(Mathf.Lerp(r.xMin + 3f, r.xMax - 3f, (i + 0.5f) / pillarCount) + Random.Range(-1f, 1f), r.yMin + r.height * Random.Range(0.25f, 0.55f));
            if (IsSpawned) PillarsRpc(pts);
            else SetPillars(pts);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PillarsRpc(Vector2[] pts) => SetPillars(pts);

        void SetPillars(Vector2[] pts)
        {
            pillars.Clear();
            pillars.AddRange(pts);
            foreach (var v in pillarViews) if (v != null) Destroy(v.gameObject);
            pillarViews.Clear();
            foreach (var p in pts)
            {
                var v = BossSprites.NewRenderer("Beast_Pillar_TEMP", BossSprites.Pixel, new Color(0.24f, 0.14f, 0.16f, 1f), Mathf.RoundToInt(-p.y * 32f));
                v.transform.position = p + Vector2.up * 0.9f;
                v.transform.localScale = new Vector3(0.9f, 1.8f, 1f);
                pillarViews.Add(v);
            }
        }

        /// <summary>기둥 뒤 안전 자리: 기둥에서 'away' 쪽으로 조금 떨어진 원.</summary>
        List<(Vector2, float)> Shelters(System.Func<Vector2, Vector2> away)
        {
            var list = new List<(Vector2, float)>();
            foreach (var p in pillars) list.Add((p + away(p) * (shelterRadius + 0.3f), shelterRadius));
            return list;
        }

        float Spit()
        {
            var pts = PlayerPositions();
            if (Enraged) pts.Add(RandomPoint(2f));
            var arr = pts.ToArray();
            Circles(arr, spitRadius, 1.3f, 0.25f, spitDamage);
            After(1.4f, () => { foreach (var p in arr) Ring(p, 8, Random.Range(0f, 45f), 0.7f, 0.8f); });
            return 1.5f;
        }

        float Roar()
        {
            roarAt = Time.time + roarWarn;
            Vector2 me = transform.position;
            if (IsSpawned) RoarRpc(me, roarWarn, roarDamage);
            else ShowRoar(me, roarWarn, roarDamage);
            PatternFx("beast_roar", HitPoint, roarWarn);
            After(roarWarn + 0.4f, () => { roarAt = 0f; chargeStart = Time.time; });
            Debug.Log($"[Boss] {DisplayName} 울부짖기 예고");
            return roarWarn + 0.4f;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RoarRpc(Vector2 from, float warn, float damage) => ShowRoar(from, warn, damage);

        void ShowRoar(Vector2 from, float warn, float damage)
        {
            if (roarOverlay != null) Destroy(roarOverlay.gameObject);
            var shelters = Shelters(p => (p - from).normalized);
            roarOverlay = BossOverlay.Spawn("Boss_Roar", Area(), new Color(0.93f, 0.59f, 0.49f, 0.22f), -30990, () => shelters, damage, 5f, gameObject);
            roarOverlay.ArmedAt = Time.time + warn;
            Destroy(roarOverlay.gameObject, warn + 0.35f);
        }

        protected override void ServerTick()
        {
            if (Time.time >= nextFlowSwap)
            {
                nextFlowSwap = Time.time + flowSwap;
                flow = flow == 0 ? (Random.value < 0.5f ? -1 : 1) : -flow;
                if (IsSpawned) netFlow.Value = flow;
                Debug.Log($"[Boss] {DisplayName} 중력 흐름 → {(flow < 0 ? "왼쪽" : "오른쪽")}");
            }
            float charge = Mathf.Clamp01((Time.time - chargeStart) / roarCharge);
            SetBossTint(Color.Lerp(Color.white, new Color(1f, 0.9f, 0.55f), charge));
        }

        protected override void ClientTick()
        {
            if (IsDead)
            {
                if (pull != null) Destroy(pull.gameObject);
                return;
            }
            int f = Flow;
            if (f == 0) return;
            if (pull == null)
                pull = BossPull.Spawn(1f, p => new Vector2(Flow * flowSpeed, 0f),
                    p => BossOverlay.Inside(Shelters(q => new Vector2(-Flow, 0f)), p));
            pull.Extend(0.5f);
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            foreach (var v in pillarViews) if (v != null) Destroy(v.gameObject);
            if (pull != null) Destroy(pull.gameObject);
            if (roarOverlay != null) Destroy(roarOverlay.gameObject);
        }
    }
}
