using System;
using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Rooms;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 맵 보스 공통 (12/7 보스 후보 15+1종). 12/9 보스 AI 정리.
    ///
    /// 자식 클래스는 DefinePatterns()에서 Add("이름", 함수)로 패턴을 등록만 한다. 고르고 돌리는 일은 여기서 한다.
    /// - 한 패턴 = 예고 동작(몸이 달아오름) → 공격(장판·탄, 등록한 함수가 '공격이 끝날 때까지 걸리는 초'를 돌려준다) → 빈틈(몸이 어두워지고 멈춤).
    /// - 패턴 고르기: 페이즈·쿨타임·조건·거리(노릴 사람과의 거리)를 보고, 가중치로 뽑는다. 같은 패턴은 3번 연속 나오지 않는다.
    /// - 노릴 사람(멀티): 패턴마다 고른다. 기본(Focus)은 최근에 많이 때린 사람을 더 노리되, 한 사람만 연속으로 노리지 않는다.
    ///   가까운 사람(Nearest)·먼 사람(Farthest)·아무나(Random)도 패턴별로 고를 수 있다. 은신(달 시너지)·쓰러진 사람은 노리지 않는다.
    /// - 페이즈: 체력 선(PhaseLines, 기본 50%)에 닿으면 큰 피해로 한 번에 넘지 않고 선에서 멈춘다.
    ///   하던 공격이 끝나면 멈춰서 울부짖고(그동안 맞지 않음) 다음 페이즈가 된다. 페이즈가 오르면 빈틈이 짧아지고 패턴을 이어 쓴다.
    /// 여기에는 모든 PC에 똑같이 보여 줘야 하는 것(예고 장판, 탄, 감속 구역)을 방장이 보내는 도구도 모여 있다.
    /// - 판단·시간 예약(After)은 방장(혼자일 때는 자기 PC)에서만 돈다. 몸 상태(예고·빈틈·페이즈 전환)는 모든 PC에 보낸다.
    /// - 장판·탄은 RPC로 모든 PC가 각자 만들고, 맞았는지는 맞는 사람 PC에서 정한다 (EnemyHazard, EnemyProjectile과 같은 방식).
    /// - 넉백은 쓰지 않는다 (12/2 규칙). 보스는 정면 한 방향 그림 (Q34).
    /// 수치는 모두 TEMP (기획서에 보스별 수치가 아직 없다).
    /// </summary>
    public abstract class BossBase : Enemy
    {
        [SerializeField] protected EnemyProjectile projectilePrefab;
        [Tooltip("패턴이 끝난 뒤 빈틈 (초, 1페이즈 기준). 페이즈가 오를수록 짧아진다.")]
        [SerializeField] protected float patternGap = 1.2f;
        [Tooltip("소환하는 졸개 (없으면 소환 패턴을 건너뛴다). 네트워크 프리팹 목록에 있어야 한다.")]
        [SerializeField] protected Enemy minionPrefab;
        [Tooltip("부숴야 하는 물체 (꽃봉오리·알 주머니·렌즈·별 등, TEMP: 빛 열매 프리팹)")]
        [SerializeField] protected Enemy objectPrefab;

        [Header("AI (TEMP)")]
        [Tooltip("패턴 앞 예고 동작 (초). 몸이 달아오르고 살짝 커진다.")]
        [SerializeField] protected float windupTime = 0.45f;
        [Tooltip("페이즈가 바뀔 때 멈춰서 울부짖는 시간 (초, 그동안 맞지 않는다)")]
        [SerializeField] protected float phaseChangeTime = 1.6f;
        [Tooltip("2페이즈부터 빈틈 없이 다음 패턴을 이어 쓸 확률")]
        [SerializeField, Range(0f, 1f)] protected float comboChance = 0.35f;

        readonly NetworkVariable<Color> netTint = new NetworkVariable<Color>(Color.white);
        readonly NetworkVariable<bool> netInvulnerable = new NetworkVariable<bool>(false);
        readonly NetworkVariable<float> netVisualScale = new NetworkVariable<float>(1f);
        readonly NetworkVariable<float> netVisualAlpha = new NetworkVariable<float>(1f);
        readonly NetworkVariable<byte> netState = new NetworkVariable<byte>(0);

        Color tint = Color.white;
        bool invulnerable;
        float visualScale = 1f, visualAlpha = 1f;
        Vector3 baseVisualScale = Vector3.one;
        BossBodyAnim bodyAnim;

        bool deathHandled;
        readonly List<(float time, Action action)> scheduled = new List<(float, Action)>();
        readonly List<Enemy> adds = new List<Enemy>();

        public override bool IsBoss => true;
        public override bool IsInvulnerable => IsSpawned && !IsServer ? netInvulnerable.Value : invulnerable || state == BossState.PhaseChange;
        public override Vector2 HitPoint => (Vector2)transform.position + Vector2.up * HitHeight;
        /// <summary>몸 가운데 높이 (맞는 자리, 탄이 나오는 자리).</summary>
        protected virtual float HitHeight => 1.2f;
        /// <summary>2페이즈 이상 (패턴이 세진다). 페이즈 전환 연출이 시작된 순간부터 true.</summary>
        protected bool Enraged => phase >= 2;
        /// <summary>지금 페이즈 (1부터). 방장·혼자일 때만 의미가 있다.</summary>
        protected int Phase => phase;
        protected float SpeedMul => AstralKin.Shared.RunModifiers.EnemyProjectileSpeedMultiplier;
        /// <summary>움직이는 보스면 true (Think에서 멈춰 세우지 않는다).</summary>
        protected virtual bool Mobile => false;

        protected override void Awake()
        {
            base.Awake();
            body.bodyType = RigidbodyType2D.Kinematic; // 밀리지 않는다. 움직이는 보스도 속도로만 움직인다.
            if (visual != null) baseVisualScale = visual.transform.localScale;
            bodyAnim = BossBodyAnim.TryCreate(visual); // 대기·시전 그림이 있으면 상태에 맞춰 바꾼다 (12/9)
            PlaceInside(); // 보스 방 자리가 그림보다 위에 있으면 머리가 윗벽에 가리므로 처음부터 안쪽에 둔다
            battleStartAt = Time.time + 1.8f;
            idleSince = Time.time;
        }

        // ================= AI: 패턴 등록 =================

        /// <summary>노릴 사람을 고르는 방법 (패턴마다).</summary>
        protected enum Aim
        {
            /// <summary>최근에 많이 때린 사람을 더 노리되 같은 사람을 연속으로 노리지 않는다 (기본).</summary>
            Focus,
            /// <summary>가장 가까운 사람 (근접 공격).</summary>
            Nearest,
            /// <summary>가장 먼 사람 (뒤에 있는 사람 압박, 거리 좁히기).</summary>
            Farthest,
            /// <summary>아무나.</summary>
            Random,
        }

        /// <summary>패턴 하나. Add()로 만들고 이어서 조건을 붙인다: Add("찌르기", Thrust).Range(0, 5).Target(Aim.Nearest)</summary>
        protected sealed class Pattern
        {
            public readonly string Name;
            internal readonly Func<float> Run;
            internal float weight = 1f, cooldown, minRange, maxRange = 999f, windup = -1f, recover = 1f;
            internal int minPhase = 1, maxPhase = 99;
            internal Func<bool> when;
            internal Aim aim = Aim.Focus;
            internal bool chain = true, priority;
            internal float readyAt;

            internal Pattern(string name, Func<float> run) { Name = name; Run = run; }

            /// <summary>뽑힐 비율 (기본 1).</summary>
            public Pattern Weight(float w) { weight = w; return this; }
            /// <summary>한 번 쓰고 다시 쓸 수 있을 때까지 (초, 예고 시작부터).</summary>
            public Pattern Cooldown(float seconds) { cooldown = seconds; return this; }
            /// <summary>노릴 사람이 이 거리 안에 있을 때만 쓴다. 움직이는 보스는 2.5초 동안 맞는 패턴이 없으면 거리를 무시한다.</summary>
            public Pattern Range(float min, float max = 999f) { minRange = min; maxRange = max; return this; }
            /// <summary>이 페이즈 사이에서만 쓴다.</summary>
            public Pattern Phase(int min, int max = 99) { minPhase = min; maxPhase = max; return this; }
            /// <summary>추가 조건 (졸개가 적을 때 등).</summary>
            public Pattern When(Func<bool> condition) { when = condition; return this; }
            public Pattern Target(Aim a) { aim = a; return this; }
            /// <summary>예고 동작 시간을 따로 정한다 (바닥 예고가 이미 긴 패턴은 짧게).</summary>
            public Pattern Windup(float seconds) { windup = seconds; return this; }
            /// <summary>빈틈 배율 (큰 공격 뒤는 길게).</summary>
            public Pattern Recover(float mul) { recover = mul; return this; }
            /// <summary>다른 패턴에 이어 쓰지 않는다 (소환·기믹 등).</summary>
            public Pattern NoChain() { chain = false; return this; }
            /// <summary>조건이 맞으면 무조건 이것부터 (울부짖기 등).</summary>
            public Pattern Priority() { priority = true; return this; }
        }

        readonly List<Pattern> patterns = new List<Pattern>();
        bool patternsDefined;

        /// <summary>패턴을 등록한다 (DefinePatterns 안에서). run은 공격을 시작하고, 마지막 판정이 끝날 때까지의 초를 돌려준다.</summary>
        protected Pattern Add(string name, Func<float> run)
        {
            var p = new Pattern(name, run);
            patterns.Add(p);
            return p;
        }

        /// <summary>이 보스의 패턴을 Add()로 등록한다. 처음 패턴을 고를 때 한 번 불린다 (방장·혼자일 때).</summary>
        protected abstract void DefinePatterns();
        /// <summary>매 물리 프레임 움직임 (Mobile 보스). 방장·혼자일 때만.</summary>
        protected virtual void ThinkMove() { }
        /// <summary>true면 다음 패턴을 시작하지 않는다 (돌진·점프·기절 중 등). 공격 단계도 이게 풀릴 때까지 끝나지 않는다.</summary>
        protected virtual bool Busy => false;
        /// <summary>매 프레임 (방장·혼자일 때, 노릴 사람이 없어도 돈다).</summary>
        protected virtual void ServerTick() { }
        /// <summary>매 프레임 (모든 PC).</summary>
        protected virtual void ClientTick() { }
        /// <summary>죽는 순간 한 번 (방장·혼자일 때). 마지막 탄막 등.</summary>
        protected virtual void OnBossDeath() { }
        /// <summary>첫 패턴을 고르기 직전 한 번 (렌즈·기둥 놓기 등). 방장·혼자일 때.</summary>
        protected virtual void OnBattleStart() { }
        /// <summary>체력 선을 넘어 페이즈 전환 연출이 시작될 때 (newPhase = 2, 3...). 방장·혼자일 때.</summary>
        protected virtual void OnPhaseStart(int newPhase) { }
        /// <summary>페이즈 전환 연출이 끝나 다시 움직일 때. 방장·혼자일 때.</summary>
        protected virtual void OnPhaseReady(int newPhase) { }
        /// <summary>페이즈가 바뀌는 체력 비율 (높은 것부터). 기본 50% 한 번 = 2페이즈까지.</summary>
        protected virtual float[] PhaseLines => HalfLine;
        static readonly float[] HalfLine = { 0.5f };
        /// <summary>페이즈 전환 연출 시간.</summary>
        protected virtual float PhaseChangeTime => phaseChangeTime;
        /// <summary>빈틈 배율 (작아질수록 빨라지는 보스 등). 기본 1.</summary>
        protected virtual float TempoMul => 1f;

        // ================= AI: 상태 =================

        /// <summary>보스 몸 상태. 모든 PC에 보내서 몸 연출(예고·빈틈·전환)을 맞춘다.</summary>
        protected enum BossState : byte { Idle, Windup, Active, Recover, PhaseChange }

        BossState state = BossState.Idle;
        float stateUntil, idleSince, battleStartAt;
        bool battleStarted;
        Pattern current, last;
        int repeatCount;
        int phase = 1;
        bool phasePending;
        float phasePendingSince;

        /// <summary>지금 몸 상태 (방장·혼자일 때 정확, 참가자 PC는 받은 값).</summary>
        protected BossState State => IsSpawned && !IsServer ? (BossState)netState.Value : state;
        /// <summary>패턴 사이 빈 시간이라 걸어도 되는지 (예고·공격·빈틈·전환 중에는 멈춘다).</summary>
        protected bool CanWalk => state == BossState.Idle && !Busy && !phasePending;

        protected sealed override void Think()
        {
            if (!Mobile) body.linearVelocity = Vector2.zero;
            ThinkMove();
            if (state != BossState.Idle || Busy || phasePending || Time.time < battleStartAt) return;
            if (!patternsDefined) { patternsDefined = true; DefinePatterns(); }
            if (!battleStarted) { battleStarted = true; OnBattleStart(); }
            var pick = Pick(false, out var who);
            if (pick != null) StartWindup(pick, who, pick.windup >= 0f ? pick.windup : windupTime);
        }

        void StartWindup(Pattern p, Candidate who, float windup)
        {
            repeatCount = p == last ? repeatCount + 1 : 0;
            last = p;
            current = p;
            if (who.t != null)
            {
                sameFocus = who.id == focusId && focus != null ? sameFocus + 1 : 0;
                focus = who.t;
                focusNet = who.net;
                focusId = who.id;
            }
            p.readyAt = Time.time + windup + p.cooldown;
            SetState(BossState.Windup, windup);
            if (Debug.isDebugBuild) Debug.Log($"[BossAI] {DisplayName} {p.Name} (페이즈 {phase}, 대상 {focusId}, 예고 {windup:0.00}초)");
        }

        void AdvanceState()
        {
            float now = Time.time;
            switch (state)
            {
                case BossState.Windup:
                    if (now < stateUntil) break;
                    if (Target == null && !FocusValid)
                    {
                        SetState(BossState.Recover, 0.4f); // 노릴 사람이 없어졌다 (모두 쓰러짐·은신)
                        break;
                    }
                    SetState(BossState.Active, Mathf.Max(0.1f, current.Run()));
                    break;
                case BossState.Active:
                    if (now < stateUntil || Busy) break;
                    if (!phasePending && phase >= 2 && current != null && current.chain && UnityEngine.Random.value < comboChance)
                    {
                        var next = Pick(true, out var who);
                        if (next != null) { StartWindup(next, who, Mathf.Min(windupTime, 0.25f)); break; }
                    }
                    SetState(BossState.Recover, RecoverTime(current));
                    break;
                case BossState.Recover:
                    if (now >= stateUntil) SetState(BossState.Idle, 0f);
                    break;
                case BossState.PhaseChange:
                    if (now < stateUntil) break;
                    SetState(BossState.Idle, 0f);
                    OnPhaseReady(phase);
                    break;
            }
            // 페이즈 선에 닿았다: 하던 공격이 끝나면(빈틈이면 바로) 전환. 너무 오래 걸리면(3초) 하던 것을 끊고 전환.
            if (phasePending && state != BossState.PhaseChange
                && (state == BossState.Idle || state == BossState.Recover || now - phasePendingSince > 3f))
                BeginPhaseChange();
        }

        float RecoverTime(Pattern p)
        {
            float tempo = phase <= 1 ? 1f : phase == 2 ? 0.7f : 0.55f;
            return Mathf.Max(0.15f, patternGap * (p != null ? p.recover : 1f) * tempo * TempoMul);
        }

        void SetState(BossState s, float duration)
        {
            state = s;
            stateUntil = Time.time + duration;
            if (s == BossState.Idle) idleSince = Time.time;
            if (IsSpawned && IsServer)
            {
                netState.Value = (byte)s;
                netInvulnerable.Value = invulnerable || s == BossState.PhaseChange;
            }
        }

        // ================= AI: 페이즈 =================

        void CheckPhase()
        {
            if (phasePending || state == BossState.PhaseChange) return;
            var lines = PhaseLines;
            if (lines == null || phase - 1 >= lines.Length) return;
            if (Health > MaxHealth * lines[phase - 1] + 0.001f) return;
            phasePending = true;
            phasePendingSince = Time.time;
        }

        /// <summary>다음 페이즈 선을 한 번에 넘지 않게 선에서 멈춘다. 전환을 기다리는 동안은 피해가 들어가지 않는다.</summary>
        protected sealed override float LimitIncomingDamage(float amount)
        {
            if (amount <= 0f) return amount;
            var lines = PhaseLines;
            if (lines == null || phase - 1 >= lines.Length) return amount;
            float line = MaxHealth * lines[phase - 1];
            if (Health <= line + 0.001f) return 0f;
            return Health - amount < line ? Health - line : amount;
        }

        void BeginPhaseChange()
        {
            phasePending = false;
            phase++;
            current = null;
            SetState(BossState.PhaseChange, PhaseChangeTime);
            // 울부짖는 고리 (피해 없음, 보는 표시만)
            Marks(new[] { (Vector2)transform.position }, 3f, PhaseChangeTime * 0.6f, PhaseMarkColor);
            Debug.Log($"[Boss] {DisplayName} {phase}페이즈 (체력 {Health:0}/{MaxHealth:0})");
            OnPhaseStart(phase);
        }

        static readonly Color PhaseMarkColor = new Color(1f, 0.85f, 0.6f, 0.30f);

        // ================= AI: 패턴·노릴 사람 고르기 =================

        struct Candidate
        {
            public Transform t;
            public PlayerNetwork net;
            public ulong id;
        }

        readonly List<Candidate> cands = new List<Candidate>();
        readonly List<(Pattern p, float w, Candidate who)> pool = new List<(Pattern, float, Candidate)>();
        readonly Dictionary<ulong, float> threat = new Dictionary<ulong, float>();
        readonly List<ulong> threatKeys = new List<ulong>();
        Transform focus;
        PlayerNetwork focusNet;
        ulong focusId = ulong.MaxValue;
        int sameFocus;

        /// <summary>노릴 수 있는 사람 (쓰러지지 않고 숨지 않은 사람).</summary>
        void CollectCandidates()
        {
            cands.Clear();
            foreach (var p in PlayerNetwork.All)
                if (p != null && !p.IsDown && !p.HiddenFromEnemies) cands.Add(new Candidate { t = p.transform, net = p, id = p.OwnerClientId });
            if (PlayerNetwork.All.Count == 0 && PlayerMotor.Local != null && !PlayerMotor.Local.HiddenFromEnemies)
            {
                var hp = PlayerMotor.Local.GetComponent<PlayerHealth>();
                if (hp == null || !hp.IsDown) cands.Add(new Candidate { t = PlayerMotor.Local.transform, id = 0UL });
            }
        }

        Pattern Pick(bool chainOnly, out Candidate who)
        {
            who = default;
            CollectCandidates();
            Candidate focusPick = ChooseFocus();
            // 1차: 모든 조건. 2차(1차에 없으면): 거리·연속 제한을 무시한다 (움직이는 보스는 2.5초 걸어 본 뒤).
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && (chainOnly || (Mobile && Time.time - idleSince < 2.5f))) break;
                pool.Clear();
                float total = 0f;
                foreach (var p in patterns)
                {
                    if (phase < p.minPhase || phase > p.maxPhase || Time.time < p.readyAt) continue;
                    if (chainOnly && (!p.chain || p == current)) continue;
                    if (p.when != null && !p.when()) continue;
                    Candidate c;
                    switch (p.aim)
                    {
                        case Aim.Nearest: c = ByDistance(false); break;
                        case Aim.Farthest: c = ByDistance(true); break;
                        case Aim.Random: c = cands.Count > 0 ? cands[UnityEngine.Random.Range(0, cands.Count)] : default; break;
                        default: c = focusPick; break;
                    }
                    if (pass == 0 && c.t != null)
                    {
                        float d = Vector2.Distance(c.t.position, transform.position);
                        if (d < p.minRange || d > p.maxRange) continue;
                    }
                    float w = p.weight;
                    if (pass == 0 && p == last) w *= repeatCount >= 1 ? 0f : 0.3f; // 같은 패턴은 3번 연속 나오지 않는다
                    if (w <= 0f) continue;
                    if (p.priority) { who = c; return p; }
                    pool.Add((p, w, c));
                    total += w;
                }
                if (total <= 0f) continue;
                float r = UnityEngine.Random.value * total;
                foreach (var e in pool)
                {
                    r -= e.w;
                    if (r <= 0f) { who = e.who; return e.p; }
                }
                who = pool[pool.Count - 1].who;
                return pool[pool.Count - 1].p;
            }
            return null;
        }

        Candidate ByDistance(bool farthest)
        {
            Candidate best = default;
            float bestD = farthest ? -1f : float.MaxValue;
            foreach (var c in cands)
            {
                float d = ((Vector2)c.t.position - (Vector2)transform.position).sqrMagnitude;
                if (farthest ? d > bestD : d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>기본 노릴 사람: 최근 피해 비율 + 바꿔 노리기 보너스 + 약간의 운. 같은 사람을 3번 연속 노리지 않는다.</summary>
        Candidate ChooseFocus()
        {
            if (cands.Count == 0) return default;
            if (cands.Count == 1) return cands[0];
            float total = 0f;
            foreach (var c in cands) total += Threat(c.id);
            Candidate best = default;
            float bestScore = float.MinValue;
            foreach (var c in cands)
            {
                float s = (total > 0f ? Threat(c.id) / total : 0f) + UnityEngine.Random.Range(0f, 0.3f);
                if (c.id != focusId) s += 0.35f;
                else if (sameFocus >= 1) s -= 10f;
                if (s > bestScore) { bestScore = s; best = c; }
            }
            return best;
        }

        float Threat(ulong id) => threat.TryGetValue(id, out var v) ? v : 0f;

        protected override void OnHurtBy(ulong attacker, float amount) => threat[attacker] = Threat(attacker) + amount;

        /// <summary>최근 피해는 8초 정도에 걸쳐 잊힌다.</summary>
        void DecayThreat()
        {
            if (threat.Count == 0) return;
            float k = Mathf.Exp(-Time.deltaTime / 8f);
            threatKeys.Clear();
            threatKeys.AddRange(threat.Keys);
            foreach (var id in threatKeys) threat[id] *= k;
        }

        bool FocusValid
        {
            get
            {
                if (focus == null) return false;
                if (focusNet != null) return !focusNet.IsDown && !focusNet.HiddenFromEnemies;
                var m = PlayerMotor.Local;
                if (m == null || m.transform != focus || m.HiddenFromEnemies) return false;
                var hp = m.GetComponent<PlayerHealth>();
                return hp == null || !hp.IsDown;
            }
        }

        /// <summary>빈 시간(Idle)에만 노리는 사람 쪽으로 걷는다. 예고·공격·빈틈 중에는 멈춘다 (빈틈이 보이도록).</summary>
        protected void WalkToward(float speed, float stopDistance)
        {
            if (!CanWalk) { body.linearVelocity = Vector2.zero; return; }
            Vector2 d = TargetPos - (Vector2)transform.position;
            body.linearVelocity = d.magnitude > stopDistance ? d.normalized * speed : Vector2.zero;
        }

        // ================= 매 프레임 =================

        float cueWindup, cueTired;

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
                    DecayThreat();
                    CheckPhase();
                    AdvanceState();
                    ServerTick();
                    if (Mobile) PlaceInside();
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
                float alpha = c.a * (remote ? netVisualAlpha.Value : visualAlpha);
                float scale = remote ? netVisualScale.Value : visualScale;
                ApplyStateCue(ref c, ref scale);
                c.a = alpha;
                SetTint(c);
                visual.transform.localScale = baseVisualScale * scale;
                if (bodyAnim != null)
                {
                    var st = State;
                    bodyAnim.Tick(st == BossState.Windup || st == BossState.Active || st == BossState.PhaseChange, Time.deltaTime);
                }
            }
        }

        static readonly Color WindupColor = new Color(1f, 0.48f, 0.36f); // 예고 색 #ed967d 쪽으로 달아오른다 (곱하는 색이라 진하게)
        static readonly Color TiredColor = new Color(0.62f, 0.64f, 0.78f); // 빈틈: 어둡고 푸르게

        /// <summary>몸 상태 연출 (모든 PC, TEMP: 색·크기만): 예고 = 달아오르며 살짝 커짐, 빈틈 = 어두워지며 살짝 눌림, 전환 = 번쩍임.</summary>
        void ApplyStateCue(ref Color c, ref float scale)
        {
            var s = State;
            cueWindup = Mathf.MoveTowards(cueWindup, s == BossState.Windup ? 1f : 0f, Time.deltaTime / 0.08f);
            cueTired = Mathf.MoveTowards(cueTired, s == BossState.Recover ? 1f : 0f, Time.deltaTime / 0.25f);
            if (cueWindup > 0f)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 28f); // 화면 캡처에서 거의 하얗게 보여 세게 (TEMP)
                c = Color.Lerp(c, WindupColor, cueWindup * pulse);
                scale *= 1f + 0.07f * cueWindup;
            }
            if (cueTired > 0f)
            {
                c = new Color(c.r * Mathf.Lerp(1f, TiredColor.r, cueTired), c.g * Mathf.Lerp(1f, TiredColor.g, cueTired), c.b * Mathf.Lerp(1f, TiredColor.b, cueTired), c.a);
                scale *= 1f - 0.03f * cueTired;
            }
            if (s == BossState.PhaseChange)
            {
                bool on = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f;
                c = Color.Lerp(c, Color.white, on ? 0.7f : 0.2f);
                scale *= 1f + 0.07f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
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
            if (IsSpawned && IsServer) netInvulnerable.Value = on || state == BossState.PhaseChange;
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

        bool InRoom
        {
            get
            {
                Vector2 pos = transform.position;
                foreach (var room in Room.FloorRooms)
                    if (room != null && room.WorldRect.Contains(pos)) return true;
                return Room.Current != null;
            }
        }

        /// <summary>몸 그림 높이 (유닛).</summary>
        protected float BodyHeight => visual != null && visual.sprite != null ? visual.sprite.bounds.size.y * baseVisualScale.y : 2f;

        /// <summary>몸 그림 반 너비 (유닛).</summary>
        protected float BodyHalfWidth => visual != null && visual.sprite != null ? visual.sprite.bounds.extents.x * Mathf.Abs(baseVisualScale.x) : 1.5f;

        /// <summary>발(자리)에서 그림 맨 위까지 높이 (유닛).</summary>
        float HeadAbove => visual != null && visual.sprite != null ? visual.transform.localPosition.y + visual.sprite.bounds.max.y * baseVisualScale.y : 2f;

        /// <summary>
        /// 보스 몸 그림이 벽 안에 다 보이게 자리를 누른다: 옆은 그림 반 너비만큼 비워 문·옆벽과 겹치지 않고,
        /// 위는 윗벽 앞면 아래로 머리가 들어오게 한다 (머리 끝 0.3유닛까지는 가려져도 된다).
        /// </summary>
        protected Vector2 ClampBody(Vector2 p)
        {
            Rect r = Area();
            float side = Mathf.Max(1.2f, BodyHalfWidth * 0.85f);
            float top = r.yMax - TopWallFace - HeadAbove + 0.3f;
            float bottom = r.yMin + 0.5f;
            float x = r.width > side * 2f ? Mathf.Clamp(p.x, r.xMin + side, r.xMax - side) : r.center.x;
            float y = top > bottom ? Mathf.Clamp(p.y, bottom, top) : bottom; // 방이 너무 낮으면 바닥 쪽에 둔다
            return new Vector2(x, y);
        }

        void PlaceInside()
        {
            if (!InRoom) return; // 방 밖(미리보기 등)에서는 기준이 없어 건드리지 않는다
            Vector2 p = transform.position;
            Vector2 c = ClampBody(p);
            if ((c - p).sqrMagnitude < 0.0001f) return;
            transform.position = c;
            if (body != null) body.position = c;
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
                if (p != null && !p.IsDown && !p.HiddenFromEnemies) list.Add(p.transform.position); // 은신한 사람 발밑은 노리지 않는다
            if (list.Count == 0 && Target != null) list.Add(Target.position);
            return list;
        }

        /// <summary>이번 패턴이 노리는 사람의 발 위치 (그 사람이 쓰러지거나 숨으면 가장 가까운 사람, 아무도 없으면 보스 앞).</summary>
        protected Vector2 TargetPos => FocusValid ? (Vector2)focus.position : Target != null ? (Vector2)Target.position : (Vector2)transform.position + Vector2.down * 3f;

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

        // ---- 패턴 이펙트 그림 (모든 PC, 보기만 한다. 12/9 임시 적용) ----

        /// <summary>BossPatternFx 이펙트를 points마다 재생한다. impactIn = 지금부터 장판이 터질 때까지(초), loopSeconds = 반복 이펙트가 도는 시간.</summary>
        protected void PatternFx(string key, Vector2[] points, float impactIn, float loopSeconds = 0f, bool flipX = false)
        {
            if (points == null || points.Length == 0) return;
            var k = new Unity.Collections.FixedString32Bytes(key);
            if (IsSpawned) PatternFxRpc(k, points, impactIn, loopSeconds, flipX);
            else ShowPatternFx(key, points, impactIn, loopSeconds, flipX);
        }

        protected void PatternFx(string key, Vector2 at, float impactIn, float loopSeconds = 0f, bool flipX = false) =>
            PatternFx(key, new[] { at }, impactIn, loopSeconds, flipX);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void PatternFxRpc(Unity.Collections.FixedString32Bytes key, Vector2[] points, float impactIn, float loopSeconds, bool flipX) =>
            ShowPatternFx(key.ToString(), points, impactIn, loopSeconds, flipX);

        void ShowPatternFx(string key, Vector2[] points, float impactIn, float loopSeconds, bool flipX)
        {
            int layer = visual != null ? visual.sortingLayerID : 0;
            int order = visual != null ? visual.sortingOrder : 0;
            bool standing = key == "knight_flame" || key == "knight_fireloop"; // 서 있는 불기둥: 보스보다 위(뒤)에 있으면 보스 뒤에 그린다
            foreach (var p in points)
            {
                int o = standing ? order + Mathf.RoundToInt(-(p.y - transform.position.y) * 32f) : order;
                BossPatternFx.Play(key, p, impactIn, loopSeconds, flipX, layer, o);
            }
        }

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
            netInvulnerable.Value = invulnerable || state == BossState.PhaseChange;
            netState.Value = (byte)state;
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
