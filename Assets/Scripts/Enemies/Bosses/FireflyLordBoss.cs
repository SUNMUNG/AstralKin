using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 1맵 보스 후보 C: 반딧별 군주 (탄막 입문). 시안 m1c_firefly.
    /// - 방이 어두워져 군주, 플레이어, 반딧별(졸개) 둘레만 보인다 (모든 PC가 각자 그린다).
    /// - 원형 탄·나선 탄 (첫 맵이라 느리고 성기게).
    /// - 반딧별 무리 소환. 한 마리 잡을 때마다 방이 잠깐 밝아진다.
    /// - 협동: 플레이어 발밑 빛이 서로 주변을 비춰 준다.
    /// 수치 TEMP.
    /// </summary>
    public class FireflyLordBoss : BossBase
    {
        [SerializeField] float darkness = 0.82f;
        [SerializeField] float playerLight = 3.2f;
        [SerializeField] float bossLight = 2.6f;
        [SerializeField] float minionLight = 1.6f;
        [SerializeField] float flashTime = 1.5f;
        [SerializeField] int ringBullets = 10;
        [SerializeField] int summonCount = 2;
        [SerializeField] int maxMinions = 4;
        [SerializeField] float driftSpeed = 0.8f;

        BossOverlay dark;
        float brightUntil;
        int lastMinionCount;
        Vector2 home;
        Vector2 driftTo;

        protected override bool Mobile => true;
        protected override float HitHeight => 1.4f;

        protected override void Awake()
        {
            base.Awake();
            home = transform.position;
            driftTo = home;
        }

        protected override void ThinkMove()
        {
            Vector2 pos = transform.position;
            if ((driftTo - pos).magnitude < 0.2f)
                driftTo = home + new Vector2(Random.Range(-3f, 3f), Random.Range(-1.5f, 0.5f));
            body.linearVelocity = (driftTo - pos).normalized * driftSpeed;
        }

        protected override void DefinePatterns()
        {
            Add("빛 고리", Rings).Weight(1.5f);
            Add("나선 빛", Spiral);
            Add("반딧별 부르기", Summon).Cooldown(8f).NoChain().When(() => minionPrefab != null && AliveAdds(minionPrefab) < maxMinions);
        }

        float Rings()
        {
            int n = ringBullets + (Enraged ? 4 : 0);
            Ring(HitPoint, n, Random.Range(0f, 360f), 0.7f);
            PatternFx("firefly_ring", HitPoint, 0f);
            After(0.7f, () => { Ring(HitPoint, n, Random.Range(0f, 360f), 0.7f); PatternFx("firefly_ring", HitPoint, 0f); });
            return 1.0f;
        }

        float Spiral()
        {
            float start = Random.Range(0f, 360f);
            for (int s = 0; s < 14; s++)
            {
                float a = start + s * 22f;
                After(s * 0.15f, () => Shots(HitPoint, new[] { a, a + 180f }, new[] { 0.65f, 0.65f }));
            }
            return 14 * 0.15f;
        }

        float Summon()
        {
            for (int i = 0; i < summonCount; i++) SpawnAdd(minionPrefab, (Vector2)transform.position + Random.insideUnitCircle * 3f + Vector2.down * 2f);
            return 0.4f;
        }

        protected override void ClientTick()
        {
            if (IsDead)
            {
                if (dark != null) Destroy(dark.gameObject);
                return;
            }
            if (dark == null)
                dark = BossOverlay.Spawn("Boss_Darkness", Area().Expand(4f), new Color(0.01f, 0.02f, 0.06f, darkness), 20000, Lights);
            // 반딧별을 잡으면 잠깐 밝아진다 (모든 PC에서 같은 수를 본다)
            int count = 0;
            foreach (var e in Enemy.Alive)
                if (e != null && !e.IsDead && e != this && minionPrefab != null && e.Config == minionPrefab.Config) count++;
            if (count < lastMinionCount) brightUntil = Time.time + flashTime;
            lastMinionCount = count;
            var c = dark.Color;
            float target = Time.time < brightUntil ? darkness * 0.35f : darkness;
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 2f);
            dark.Color = c;
        }

        List<(Vector2, float)> Lights()
        {
            var list = new List<(Vector2, float)>();
            list.Add(((Vector2)transform.position + Vector2.up * 1f, bossLight));
            foreach (var p in PlayerNetwork.All)
                if (p != null) list.Add((p.transform.position, p.IsDown ? playerLight * 0.6f : playerLight));
            if (PlayerNetwork.All.Count == 0 && PlayerMotor.Local != null) list.Add((PlayerMotor.Local.transform.position, playerLight));
            foreach (var e in Enemy.Alive)
                if (e != null && !e.IsDead && e != this) list.Add((e.transform.position, minionLight));
            return list;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (dark != null) Destroy(dark.gameObject);
        }
    }

    static class RectExt
    {
        public static Rect Expand(this Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + by * 2f, r.height + by * 2f);
    }
}
