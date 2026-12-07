using System;
using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Rooms;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 맵 보스 공통 (12/7 보스 후보 15+1종). 자식 클래스는 NextPattern()에서 다음 패턴 하나를 고르고 쉬는 시간을 돌려준다.
    /// 여기에는 모든 PC에 똑같이 보여 줘야 하는 것(예고 장판, 탄, 감속 구역)을 방장이 보내는 도구가 모여 있다.
    /// - 판단·시간 예약(After)은 방장(혼자일 때는 자기 PC)에서만 돈다.
    /// - 장판·탄은 RPC로 모든 PC가 각자 만들고, 맞았는지는 맞는 사람 PC에서 정한다 (EnemyHazard, EnemyProjectile과 같은 방식).
    /// - 넉백은 쓰지 않는다 (12/2 규칙). 보스는 정면 한 방향 그림 (Q34).
    /// 수치는 모두 TEMP (기획서에 보스별 수치가 아직 없다).
    /// </summary>
    public abstract class BossBase : Enemy
    {
        [SerializeField] protected EnemyProjectile projectilePrefab;
        [Tooltip("패턴 사이 기본 쉬는 시간 (초)")]
        [SerializeField] protected float patternGap = 1.2f;
        [Tooltip("소환하는 졸개 (없으면 소환 패턴을 건너뛴다). 네트워크 프리팹 목록에 있어야 한다.")]
        [SerializeField] protected Enemy minionPrefab;
        [Tooltip("부숴야 하는 물체 (꽃봉오리·알 주머니·렌즈·별 등, TEMP: 빛 열매 프리팹)")]
        [SerializeField] protected Enemy objectPrefab;

        readonly NetworkVariable<Color> netTint = new NetworkVariable<Color>(Color.white);
        readonly NetworkVariable<bool> netInvulnerable = new NetworkVariable<bool>(false);
        readonly NetworkVariable<float> netVisualScale = new NetworkVariable<float>(1f);
        readonly NetworkVariable<float> netVisualAlpha = new NetworkVariable<float>(1f);

        Color tint = Color.white;
        bool invulnerable;
        float visualScale = 1f, visualAlpha = 1f;
        Vector3 baseVisualScale = Vector3.one;
        float spawnY = float.NaN;

        float nextPattern;
        int step;
        bool deathHandled;
        readonly List<(float time, Action action)> scheduled = new List<(float, Action)>();
        readonly List<Enemy> adds = new List<Enemy>();

        public override bool IsBoss => true;
        public override bool IsInvulnerable => IsSpawned && !IsServer ? netInvulnerable.Value : invulnerable;
        public override Vector2 HitPoint => (Vector2)transform.position + Vector2.up * HitHeight;
        /// <summary>몸 가운데 높이 (맞는 자리, 탄이 나오는 자리).</summary>
        protected virtual float HitHeight => 1.2f;
        /// <summary>체력 절반 아래 (패턴이 세진다).</summary>
        protected bool Enraged => Health <= MaxHealth * 0.5f;
        protected float SpeedMul => AstralKin.Shared.RunModifiers.EnemyProjectileSpeedMultiplier;
        /// <summary>움직이는 보스면 true (Think에서 멈춰 세우지 않는다).</summary>
        protected virtual bool Mobile => false;

        protected override void Awake()
        {
            base.Awake();
            body.bodyType = RigidbodyType2D.Kinematic; // 밀리지 않는다. 움직이는 보스도 속도로만 움직인다.
            if (visual != null) baseVisualScale = visual.transform.localScale;
            spawnY = transform.position.y;
            nextPattern = Time.time + 1.8f;
        }

        protected sealed override void Think()
        {
            if (!Mobile) body.linearVelocity = Vector2.zero;
            ThinkMove();
            if (Time.time < nextPattern || Busy) return;
            float rest = NextPattern(step++);
            nextPattern = Time.time + Mathf.Max(0.2f, patternGap + rest);
        }

        /// <summary>다음 패턴을 하나 시작하고, 기본 쉬는 시간에 더할 시간(초)을 돌려준다. 방장·혼자일 때만.</summary>
        protected abstract float NextPattern(int step);
        /// <summary>매 물리 프레임 움직임 (Mobile 보스). 방장·혼자일 때만.</summary>
        protected virtual void ThinkMove() { }
        /// <summary>true면 다음 패턴을 시작하지 않는다 (돌진·점프 중 등).</summary>
        protected virtual bool Busy => false;
        /// <summary>매 프레임 (방장·혼자일 때, 노릴 사람이 없어도 돈다).</summary>
        protected virtual void ServerTick() { }
        /// <summary>매 프레임 (모든 PC).</summary>
        protected virtual void ClientTick() { }
        /// <summary>죽는 순간 한 번 (방장·혼자일 때). 마지막 탄막 등.</summary>
        protected virtual void OnBossDeath() { }

        protected override void Update()
        {
            base.Update();
            if (RunsLogic)
            {
                if (!IsDead)
                {
                    for (int i = 0; i < scheduled.Count; i++)
                    {
                        if (Time.time < scheduled[i].time) continue;
                        var a = scheduled[i].action;
                        scheduled.RemoveAt(i--);
                        a?.Invoke();
                    }
                    adds.RemoveAll(e => e == null || e.IsDead);
                    ServerTick();
                    if (Mobile) KeepInside();
                }
                else if (!deathHandled)
                {
                    deathHandled = true;
                    scheduled.Clear();
                    OnBossDeath();
                }
            }
            // 플레이어 몸은 그 사람 PC에서 물리로 움직이므로 모든 PC에서 한다 (새로 들어온 사람도 잡도록 가끔 다시 본다)
            if (Time.time >= nextIgnoreCheck) { nextIgnoreCheck = Time.time + 0.5f; IgnorePlayerCollisions(); }
            ClientTick();
            if (visual != null && !IsDead)
            {
                bool remote = IsSpawned && !IsServer;
                Color c = remote ? netTint.Value : tint;
                c.a *= remote ? netVisualAlpha.Value : visualAlpha;
                SetTint(c);
                visual.transform.localScale = baseVisualScale * (remote ? netVisualScale.Value : visualScale);
            }
        }

        // ---- 상태 (방장이 정하고 모두에게) ----

        protected void After(float delay, Action action) => scheduled.Add((Time.time + delay, action));

        protected void SetBossTint(Color c)
        {
            tint = c;
            if (IsSpawned && IsServer) netTint.Value = c;
        }

        protected void SetInvulnerable(bool on)
        {
            invulnerable = on;
            if (IsSpawned && IsServer) netInvulnerable.Value = on;
        }

        protected void SetVisualScale(float s)
        {
            visualScale = s;
            if (IsSpawned && IsServer && !Mathf.Approximately(netVisualScale.Value, s)) netVisualScale.Value = s;
        }

        protected void SetVisualAlpha(float a)
        {
            visualAlpha = a;
            if (IsSpawned && IsServer && !Mathf.Approximately(netVisualAlpha.Value, a)) netVisualAlpha.Value = a;
        }

        // ---- 자리 ----

        /// <summary>보스가 있는 방의 안쪽 (벽 안).</summary>
        protected Rect Area()
        {
            Vector2 pos = transform.position;
            foreach (var room in Room.FloorRooms)
                if (room != null && room.WorldRect.Contains(pos)) return room.InnerRect;
            if (Room.Current != null) return Room.Current.InnerRect;
            return new Rect(pos.x - 10f, pos.y - 9f, 20f, 11f);
        }

        /// <summary>몸 그림 높이 (유닛).</summary>
        protected float BodyHeight => visual != null && visual.sprite != null ? visual.sprite.bounds.size.y * baseVisualScale.y : 2f;

        /// <summary>
        /// 움직이는 보스가 벽이나 미니맵 쪽으로 몸이 넘어가지 않게 한다. 위쪽은 몸 높이만큼 비우되,
        /// 처음 놓인 자리(보스 방이 정한 자리)보다 낮게 누르지는 않는다.
        /// </summary>
        protected Vector2 ClampBody(Vector2 p)
        {
            Rect r = Area();
            if (float.IsNaN(spawnY)) spawnY = transform.position.y;
            float top = Mathf.Max(Mathf.Min(spawnY, r.yMax - 0.5f), r.yMax - BodyHeight * 0.9f);
            return new Vector2(Mathf.Clamp(p.x, r.xMin + 1.2f, r.xMax - 1.2f), Mathf.Clamp(p.y, r.yMin + 0.5f, Mathf.Max(r.yMin + 0.5f, top)));
        }

        readonly HashSet<Collider2D> ignored = new HashSet<Collider2D>();

        /// <summary>보스 몸이 플레이어를 물리로 밀지 않게 한다 (넉백 없음 규칙, 움직이는 보스에 끼어 밀리던 문제).</summary>
        void IgnorePlayerCollisions()
        {
            if (myColliders == null) myColliders = GetComponentsInChildren<Collider2D>();
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null) continue;
                foreach (var pc in p.GetComponentsInChildren<Collider2D>())
                {
                    if (pc == null || !ignored.Add(pc)) continue;
                    foreach (var mc in myColliders) if (mc != null) Physics2D.IgnoreCollision(mc, pc, true);
                }
            }
            if (PlayerNetwork.All.Count == 0 && PlayerMotor.Local != null)
                foreach (var pc in PlayerMotor.Local.GetComponentsInChildren<Collider2D>())
                {
                    if (pc == null || !ignored.Add(pc)) continue;
                    foreach (var mc in myColliders) if (mc != null) Physics2D.IgnoreCollision(mc, pc, true);
                }
        }

        Collider2D[] myColliders;
        float nextIgnoreCheck;

        void KeepInside()
        {
            Vector2 p = transform.position;
            Vector2 c = ClampBody(p);
            if ((c - p).sqrMagnitude < 0.0001f) return;
            transform.position = c;
            body.position = c;
        }

        protected Vector2 RandomPoint(float margin = 1f)
        {
            Rect r = Area();
            return new Vector2(UnityEngine.Random.Range(r.xMin + margin, r.xMax - margin), UnityEngine.Random.Range(r.yMin + margin, r.yMax - margin));
        }

        protected Vector2 ClampToArea(Vector2 p, float margin = 0.8f)
        {
            Rect r = Area();
            return new Vector2(Mathf.Clamp(p.x, r.xMin + margin, r.xMax - margin), Mathf.Clamp(p.y, r.yMin + margin, r.yMax - margin));
        }

        /// <summary>쓰러지지 않은 플레이어들의 발 위치 (혼자 테스트면 그 한 명).</summary>
        protected List<Vector2> PlayerPositions()
        {
            var list = new List<Vector2>();
            foreach (var p in PlayerNetwork.All)
                if (p != null && !p.IsDown) list.Add(p.transform.position);
            if (list.Count == 0 && Target != null) list.Add(Target.position);
            return list;
        }

        protected Vector2 TargetPos => Target != null ? (Vector2)Target.position : (Vector2)transform.position + Vector2.down * 3f;

        protected static float AngleOf(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        protected static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        // ---- 예고 장판 (모든 PC) ----

        /// <summary>원 장판 여러 개. tick이 0보다 크면 지속 장판.</summary>
        protected void Circles(Vector2[] points, float radius, float warn, float active, float damage, float tick = 0f, bool spore = false)
        {
            if (points == null || points.Length == 0) return;
            if (IsSpawned) CirclesRpc(points, radius, warn, active, damage, tick, spore);
            else ShowCircles(points, radius, warn, active, damage, tick, spore);
        }

        protected void Circle(Vector2 at, float radius, float warn, float active, float damage, float tick = 0f, bool spore = false) =>
            Circles(new[] { at }, radius, warn, active, damage, tick, spore);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void CirclesRpc(Vector2[] points, float radius, float warn, float active, float damage, float tick, bool spore) =>
            ShowCircles(points, radius, warn, active, damage, tick, spore);

        void ShowCircles(Vector2[] points, float radius, float warn, float active, float damage, float tick, bool spore)
        {
            foreach (var p in points)
                EnemyHazard.Spawn(EnemyHazard.Shape.Circle, p, new Vector2(radius, 0f), 0f, warn, active, damage, 0f, tick, gameObject, spore);
        }

        /// <summary>from에서 angle 방향으로 길이 length, 폭 width인 줄 장판 여러 개 (같은 시작점). 방 벽에서 잘린다.</summary>
        protected void Lines(Vector2 from, float[] angles, float length, float width, float warn, float active, float damage, float tick = 0f)
        {
            if (angles == null || angles.Length == 0) return;
            Rect r = Area();
            r.yMax -= TopWallFace; // 윗벽은 앞면이 방 안쪽으로 내려와 그려진다
            var lengths = new float[angles.Length];
            for (int i = 0; i < angles.Length; i++) lengths[i] = Mathf.Max(0.5f, Mathf.Min(length, DistanceToEdge(r, from, Dir(angles[i]))));
            if (IsSpawned) LinesRpc(from, angles, lengths, width, warn, active, damage, tick);
            else ShowLines(from, angles, lengths, width, warn, active, damage, tick);
        }

        protected void Line(Vector2 from, Vector2 to, float width, float warn, float active, float damage, float tick = 0f)
        {
            Vector2 d = to - from;
            Lines(from, new[] { AngleOf(d) }, Mathf.Max(0.1f, d.magnitude), width, warn, active, damage, tick);
        }

        /// <summary>윗벽 앞면이 방 안쪽(InnerRect)으로 내려와 보이는 높이 (유닛, 32px 타일 기준 약 34px).</summary>
        protected const float TopWallFace = 1.1f;

        /// <summary>from에서 dir로 가면 방 안쪽 가장자리까지 얼마나 되는지 (from이 방 밖이면 큰 값).</summary>
        static float DistanceToEdge(Rect r, Vector2 from, Vector2 dir)
        {
            if (!r.Contains(from)) return 999f;
            float t = 999f;
            if (dir.x > 0.0001f) t = Mathf.Min(t, (r.xMax - from.x) / dir.x);
            if (dir.x < -0.0001f) t = Mathf.Min(t, (r.xMin - from.x) / dir.x);
            if (dir.y > 0.0001f) t = Mathf.Min(t, (r.yMax - from.y) / dir.y);
            if (dir.y < -0.0001f) t = Mathf.Min(t, (r.yMin - from.y) / dir.y);
            return t;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void LinesRpc(Vector2 from, float[] angles, float[] lengths, float width, float warn, float active, float damage, float tick) =>
            ShowLines(from, angles, lengths, width, warn, active, damage, tick);

        void ShowLines(Vector2 from, float[] angles, float[] lengths, float width, float warn, float active, float damage, float tick)
        {
            for (int i = 0; i < angles.Length; i++)
            {
                float len = i < lengths.Length ? lengths[i] : 1f;
                EnemyHazard.Spawn(EnemyHazard.Shape.Box, from + Dir(angles[i]) * (len / 2f), new Vector2(len, width), angles[i], warn, active, damage, 0f, tick, gameObject);
            }
        }

        // ---- 탄 (모든 PC) ----

        /// <summary>각도·속도 배율 목록대로 탄을 쏜다 (speeds가 null이면 모두 1).</summary>
        protected void Shots(Vector2 from, float[] angles, float[] speeds = null, float damageMul = 1f)
        {
            if (angles == null || angles.Length == 0) return;
            speeds ??= Array.Empty<float>();
            if (IsSpawned) ShotsRpc(from, angles, speeds, damageMul);
            else ShowShots(from, angles, speeds, damageMul, true);
        }

        protected void Ring(Vector2 from, int count, float startAngle, float speedMul = 1f, float damageMul = 1f)
        {
            var a = new float[count];
            var s = new float[count];
            for (int i = 0; i < count; i++) { a[i] = startAngle + 360f * i / count; s[i] = speedMul; }
            Shots(from, a, s, damageMul);
        }

        protected void Fan(Vector2 from, float centerAngle, int count, float spread, float speedMul = 1f, float damageMul = 1f)
        {
            var a = new float[count];
            var s = new float[count];
            for (int i = 0; i < count; i++)
            {
                float k = count <= 1 ? 0f : i / (float)(count - 1) - 0.5f;
                a[i] = centerAngle + k * spread;
                s[i] = speedMul;
            }
            Shots(from, a, s, damageMul);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ShotsRpc(Vector2 from, float[] angles, float[] speeds, float damageMul) => ShowShots(from, angles, speeds, damageMul, IsServer);

        void ShowShots(Vector2 from, float[] angles, float[] speeds, float damageMul, bool authoritative)
        {
            if (projectilePrefab == null) return;
            for (int i = 0; i < angles.Length; i++)
            {
                Vector2 dir = Dir(angles[i]);
                float sp = i < speeds.Length ? speeds[i] : 1f;
                var p = Instantiate(projectilePrefab, from + dir * 0.3f, Quaternion.identity);
                p.Launch(dir, config.projectileSpeed * sp * SpeedMul, config.projectileDamage * damageMul, 0f, gameObject, authoritative);
            }
        }

        // ---- 감속 구역 (모든 PC, 피해 없음) ----

        /// <summary>밟으면 느려지는 원 (꽃가루·거미줄). breakOnDash면 그 안에서 구르면 이 PC에서 끊긴다.</summary>
        protected void SlowZones(Vector2[] points, float radius, float seconds, float moveMul, bool breakOnDash, Color color)
        {
            if (points == null || points.Length == 0) return;
            if (IsSpawned) SlowRpc(points, radius, seconds, moveMul, breakOnDash, color);
            else ShowSlow(points, radius, seconds, moveMul, breakOnDash, color);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SlowRpc(Vector2[] points, float radius, float seconds, float moveMul, bool breakOnDash, Color color) =>
            ShowSlow(points, radius, seconds, moveMul, breakOnDash, color);

        void ShowSlow(Vector2[] points, float radius, float seconds, float moveMul, bool breakOnDash, Color color)
        {
            foreach (var p in points) BossSlowZone.Spawn(p, radius, seconds, moveMul, breakOnDash, color);
        }

        /// <summary>피해 없는 표시 원 (거울 자리, 자리 바꾸기 예고 등).</summary>
        protected void Marks(Vector2[] points, float radius, float seconds, Color color) =>
            SlowZones(points, radius, seconds, 1f, false, color);

        protected static readonly Color MarkColor = new Color(0.93f, 0.59f, 0.49f, 0.35f); // 예고 색 #ed967d

        // ---- 졸개·물체 ----

        /// <summary>졸개나 부숴야 하는 물체를 만든다 (방장·혼자일 때). 보스가 사라지면 같이 사라진다.</summary>
        protected Enemy SpawnAdd(Enemy prefab, Vector2 at)
        {
            if (prefab == null) return null;
            at = ClampToArea(at);
            Enemy e;
            if (IsSpawned)
            {
                e = Instantiate(prefab, at, Quaternion.identity);
                e.NetworkObject.Spawn(true);
            }
            else e = Instantiate(prefab, at, Quaternion.identity, transform.parent);
            adds.Add(e);
            return e;
        }

        protected int AliveAdds(Enemy prefab = null)
        {
            int n = 0;
            foreach (var e in adds)
                if (e != null && !e.IsDead && (prefab == null || e.Config == prefab.Config)) n++;
            return n;
        }

        protected void RemoveAdd(Enemy e)
        {
            if (e == null) return;
            adds.Remove(e);
            if (e.IsSpawned) e.NetworkObject.Despawn(true);
            else Destroy(e.gameObject);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsServer) return;
            // Awake에서 정한 상태(보호막 등)를 참가자에게도 알린다
            netTint.Value = tint;
            netInvulnerable.Value = invulnerable;
            netVisualScale.Value = visualScale;
            netVisualAlpha.Value = visualAlpha;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            if (!IsServer) return;
            foreach (var e in adds)
                if (e != null && e.IsSpawned) e.NetworkObject.Despawn(true);
            adds.Clear();
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (IsSpawned || NetActive) return;
            foreach (var e in adds)
                if (e != null) Destroy(e.gameObject);
        }
    }
}
