using System;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Shared;
using AstralKin.Vfx;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 한 명의 네트워크 동기화.
    /// - 위치: NetworkTransform (조종하는 사람 기준)
    /// - 바라보는 방향, 달리는 중인지, 체력: 조종하는 사람이 값을 올리고 나머지가 받는다
    /// - 공격·대시·스킬: 조종하는 사람이 "이 동작을 했다"를 보내면 나머지 화면에서 같은 동작과 이펙트를 보여 준다 (피해 계산은 조종하는 사람 쪽에서만)
    /// - 쓰러짐·일으키기: 동료가 옆에서 F를 누르고 있으면 방장이 시간을 재고, 다 차면 일으킨다
    /// - 형태(진화): 조종하는 사람이 형태 번호를 올리고 나머지가 같은 형태로 바꾼다
    /// - 자리 번호(P1~P4): 방장이 들어온 순서대로 정한다
    /// - 핑: 조종하는 사람이 마우스 휠을 클릭하면 그 자리를 보내고, 모든 PC에서 찍은 사람의 자리 색과 이름으로 핑을 띄운다
    /// - 이름: 조종하는 사람이 스팀 이름을 올린다 (스팀이 없으면 비워 두고 P1~P4로 부른다). 핑·동료 이름표가 쓴다
    /// - 적 상태 이상(아이템 효과의 느리게·기절·끌어당기기): 참가자가 걸면 방장에게 보낸다 (적은 방장이 움직인다)
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerNetwork : NetworkBehaviour
    {
        /// <summary>지금 접속해 있는 모든 플레이어 (모든 PC에서 같다).</summary>
        public static readonly List<PlayerNetwork> All = new List<PlayerNetwork>();
        /// <summary>이 PC에서 조종하는 플레이어.</summary>
        public static PlayerNetwork LocalPlayer { get; private set; }
        /// <summary>모든 플레이어가 쓰러졌을 때 (모든 PC에서 한 번씩). 그 뒤에 무엇을 할지는 방·판 흐름 쪽에서 정한다.</summary>
        public static event Action AllPlayersDown;

        /// <summary>새 판이 시작돼 이 플레이어를 처음 상태로 되돌릴 때. 인벤토리 등이 듣는다.</summary>
        public event Action RunReset;

        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [SerializeField] PlayerCombat combat;
        [SerializeField] PlayerForm form;

        // 조종하는 사람이 쓰는 값. -1은 "아직 받은 적 없음".
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(-1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<Vector2> netAim = new NetworkVariable<Vector2>(Vector2.down, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> netMoving = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // 적이 노리지 않는 상태 (시너지 달 은신). 방장의 적이 다른 사람의 은신을 알아야 해서 보낸다.
        readonly NetworkVariable<bool> netHidden = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // 형태 번호 (CharacterDefinition.forms의 순서). -1은 "아직 받은 적 없음".
        readonly NetworkVariable<int> netForm = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // 방장이 쓰는 값: 이 플레이어를 일으키는 진행도 0~1
        readonly NetworkVariable<float> reviveProgress = new NetworkVariable<float>(0f);
        // 방장이 정하는 값: 플레이어 자리 번호 0~3 (P1~P4). 들어온 순서대로 비어 있는 가장 앞 자리를 준다. -1은 "아직 받은 적 없음".
        readonly NetworkVariable<int> netSlot = new NetworkVariable<int>(-1);
        // 조종하는 사람이 쓰는 값: 스팀 이름 (UTF-8 61바이트까지). 비어 있으면 P1~P4로 부른다.
        readonly NetworkVariable<FixedString64Bytes> netName = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // 방장만 쓰는 값
        bool hasReviver;
        ulong reviverClientId;
        static bool allDownAnnounced;

        // 조종하는 사람만 쓰는 값
        PlayerNetwork reviveTarget;

        public PlayerMotor Motor => motor;
        public PlayerHealth Health => health;
        public PlayerCombat Combat => combat;
        public PlayerForm Form => form;
        public bool IsDown => health.IsDown;
        /// <summary>적이 이 플레이어를 노리지 않는지 (시너지 달 은신). 내 플레이어는 바로, 다른 사람은 받은 값으로.</summary>
        public bool HiddenFromEnemies => IsSpawned && !IsOwner ? netHidden.Value : motor.HiddenFromEnemies;
        /// <summary>이 플레이어가 일으켜지고 있는 진행도 0~1 (HUD용).</summary>
        public float ReviveProgress01 => reviveProgress.Value;
        /// <summary>내가 지금 일으키고 있는 동료 (없으면 null).</summary>
        public PlayerNetwork ReviveTarget => reviveTarget;
        /// <summary>플레이어 자리 번호 0~3 (P1~P4). 실루엣·쓰러짐 표시 색이 이 번호를 따른다.</summary>
        public int Slot => netSlot.Value >= 0 ? netSlot.Value : 0;
        /// <summary>이 플레이어의 자리 색이다.</summary>
        public Color SlotColor => PlayerColors.Get(Slot);
        /// <summary>
        /// 화면에 쓰는 이 플레이어 이름: 스팀 이름(8글자가 넘으면 줄임), 없으면 자리 이름 P1~P4.
        /// 핑 위 글씨와 동료 이름표·카드가 같은 이름을 써서 누가 누구인지 맞춰 볼 수 있다.
        /// </summary>
        public string NameTag
        {
            get
            {
                string n = netName.Value.ToString();
                if (string.IsNullOrWhiteSpace(n)) return PlayerColors.Label(Slot);
                n = n.Trim();
                return n.Length > MaxTagChars ? n.Substring(0, MaxTagChars) + ".." : n;
            }
        }
        const int MaxTagChars = 8;
        // FixedString64Bytes에 들어가는 UTF-8 바이트 수
        const int MaxNameBytes = 61;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (form == null) form = GetComponent<PlayerForm>();
            // 실루엣·림라이트·쓰러짐 표시 (프리팹을 고치지 않으려고 여기서 붙인다)
            if (GetComponent<PlayerVisibility>() == null) gameObject.AddComponent<PlayerVisibility>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsServer) netSlot.Value = FreeSlot();
            motor.SetNetworkRole(IsOwner);
            if (IsOwner)
            {
                LocalPlayer = this;
                PushName();
                EnemyStatus.SendToServer = SendEnemyStatus;
                health.Changed += PushHealth;
                health.Hurt += OnHurt;
                motor.ActionPlayed += OnActionPlayed;
                combat.CastStarted += OnCastStarted;
                PushHealth();
                if (form != null)
                {
                    form.FormChanged += OnFormChanged;
                    PushForm();
                }
            }
            else
            {
                netHealth.OnValueChanged += OnNetHealthChanged;
                netForm.OnValueChanged += OnNetFormChanged;
                if (form != null && netForm.Value >= 0) form.ApplyFromNetwork(netForm.Value, false);
                ApplyNetHealth();
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (LocalPlayer == this) LocalPlayer = null;
            if (IsOwner && EnemyStatus.SendToServer == (Action<NetworkObject, EnemyStatus.Kind, float, float, Vector2>)SendEnemyStatus) EnemyStatus.SendToServer = null;
            health.Changed -= PushHealth;
            health.Hurt -= OnHurt;
            motor.ActionPlayed -= OnActionPlayed;
            combat.CastStarted -= OnCastStarted;
            netHealth.OnValueChanged -= OnNetHealthChanged;
            netForm.OnValueChanged -= OnNetFormChanged;
            if (form != null) form.FormChanged -= OnFormChanged;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerTick();
            else
            {
                motor.SetRemoteState(netAim.Value, netMoving.Value);
                ShowRemoteHidden(netHidden.Value);
            }
            if (IsServer) ServerTick();
        }

        /// <summary>다른 사람이 은신 중이면 내 화면에서도 반투명하게 보인다.</summary>
        void ShowRemoteHidden(bool hidden)
        {
            var sr = motor.Animator != null ? motor.Animator.GetComponent<SpriteRenderer>() : null;
            if (sr == null) return;
            float want = hidden ? 0.35f : 1f;
            var c = sr.color;
            if (!Mathf.Approximately(c.a, want))
            {
                c.a = want;
                sr.color = c;
                // HitFlash가 매 프레임 원래 색으로 되돌리므로 그쪽 기준색도 같이 바꾼다
                var flash = GetComponent<AstralKin.Combat.HitFlash>();
                if (flash != null) flash.SetBaseColor(c);
            }
        }

        // ---- 조종하는 사람 쪽 ----

        void PushHealth()
        {
            netHealth.Value = health.Health;
        }

        void OnFormChanged(CharacterForm previous, CharacterForm current) => PushForm();

        void PushForm()
        {
            if (form == null || form.Character == null) return;
            netForm.Value = form.Character.IndexOf(form.Current);
        }

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration) => PlayActionRpc(action, facing, duration);

        void OnCastStarted(PlayerCombat.CastKind kind, Vector2 position, Vector2 aim, float scale, int seed) => CastRpc(kind, position, aim, scale, seed);

        void OwnerTick()
        {
            if (Vector2.Angle(motor.Aim, netAim.Value) > 3f) netAim.Value = motor.Aim;
            bool moving = motor.IsMoving;
            if (moving != netMoving.Value) netMoving.Value = moving;
            if (motor.HiddenFromEnemies != netHidden.Value) netHidden.Value = motor.HiddenFromEnemies;
            // 스팀이 늦게 붙었으면 그때 이름을 올린다
            if (netName.Value.Length == 0 && AstralKin.Net.SteamNet.Available) PushName();

            // 마우스 휠 클릭: 핑. 인벤토리·메뉴·상점 같은 창이 열려 있으면 입력이 꺼져 있어서 찍히지 않는다.
            if (motor.InputEnabled && motor.Input.PingPressed && PingMarkers.TryConsumeLocalCooldown())
            {
                Vector2 at = motor.Input.AimWorld;
                PingMarkers.Show(at, Slot, SlotColor, NameTag);
                PingRpc(at);
            }

            // F를 누르고 있는 동안 가까운 쓰러진 동료를 일으킨다
            PlayerNetwork want = null;
            if (!health.IsDown && motor.InputEnabled && motor.Input.ReviveHeld)
            {
                want = CanRevive(reviveTarget) ? reviveTarget : FindDownedAllyInRange();
            }
            if (want != reviveTarget)
            {
                if (reviveTarget != null && reviveTarget.IsSpawned) reviveTarget.SetReviverRpc(false);
                reviveTarget = want;
                if (want != null) want.SetReviverRpc(true);
            }
        }

        bool CanRevive(PlayerNetwork target)
        {
            return target != null && target != this && target.IsSpawned && target.IsDown
                && Vector2.Distance(target.transform.position, transform.position) <= motor.Config.reviveRange;
        }

        /// <summary>일으킬 수 있는 거리 안에 있는 가장 가까운 쓰러진 동료 (HUD 안내용으로도 쓴다).</summary>
        public PlayerNetwork FindDownedAllyInRange()
        {
            PlayerNetwork best = null;
            float bestDist = float.MaxValue;
            foreach (var p in All)
            {
                if (!CanRevive(p)) continue;
                float d = Vector2.Distance(p.transform.position, transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        // ---- 받는 쪽 ----

        void OnNetHealthChanged(float previous, float current) => ApplyNetHealth();

        void OnNetFormChanged(int previous, int current)
        {
            // 처음 받는 값(-1에서 바뀜)은 연출 없이, 그 뒤 진화는 연출과 함께
            if (form != null && current >= 0) form.ApplyFromNetwork(current, previous >= 0);
        }

        void ApplyNetHealth()
        {
            if (netHealth.Value < 0f) return;
            health.ApplyNetState(netHealth.Value);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        void PlayActionRpc(PlayerAction action, Vector2 facing, float duration)
        {
            motor.PlayRemoteAction(action, facing, duration);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        void PingRpc(Vector2 position)
        {
            PingMarkers.Show(position, Slot, SlotColor, NameTag);
        }

        /// <summary>내 스팀 이름을 올린다. 61바이트(UTF-8)에 들어가게 글자 단위로 자른다.</summary>
        void PushName()
        {
            string n = AstralKin.Net.SteamNet.MyName ?? "";
            var utf8 = System.Text.Encoding.UTF8;
            while (n.Length > 0 && utf8.GetByteCount(n) > MaxNameBytes)
                n = n.Substring(0, n.Length - (char.IsLowSurrogate(n[n.Length - 1]) && n.Length >= 2 ? 2 : 1));
            var value = new FixedString64Bytes(n);
            if (!netName.Value.Equals(value)) netName.Value = value;
        }

        // ---- 피해 숫자: 내가 맞은 양을 다른 PC에도 띄운다 (체력 동기화로 추측하면 공허 대가·진화도 피해처럼 보여서 따로 보낸다) ----
        void OnHurt(float taken)
        {
            if (taken >= 0.5f) HurtNumberRpc(taken);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        void HurtNumberRpc(float taken)
        {
            DamageNumbers.Show(DamageNumbers.HeadOf(health), taken, DamageNumbers.Kind.Hurt, false);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        void CastRpc(PlayerCombat.CastKind kind, Vector2 position, Vector2 aim, float scale, int seed)
        {
            combat.PlayCastVisual(kind, position, aim, scale, seed);
        }

        // ---- 피해: 복사본이 맞으면 조종하는 사람에게 넘긴다 ----

        public void ForwardDamageToOwner(in DamageInfo info)
        {
            DamageOwnerRpc(info.Amount, info.Knockback, info.SourceTeam);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        void DamageOwnerRpc(float amount, Vector2 knockback, Team sourceTeam)
        {
            health.TakeDamage(new DamageInfo { Amount = amount, Knockback = knockback, SourceTeam = sourceTeam });
        }

        // ---- 적 상태 이상 (아이템 효과): 참가자 → 방장 ----

        void SendEnemyStatus(NetworkObject enemy, EnemyStatus.Kind kind, float duration, float strength, Vector2 point)
        {
            if (enemy == null || !enemy.IsSpawned || !IsSpawned) return;
            EnemyStatusRpc(enemy, (byte)kind, duration, strength, point);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void EnemyStatusRpc(NetworkObjectReference target, byte kind, float duration, float strength, Vector2 point)
        {
            if (!target.TryGet(out var obj)) return;
            var victim = obj.GetComponentInChildren<IDamageable>();
            if (victim == null || victim.Team != Team.Enemy || !victim.CanBeHit) return;
            EnemyStatus.ApplyLocal(obj.gameObject, (EnemyStatus.Kind)kind, Mathf.Min(duration, 10f), Mathf.Clamp(strength, -20f, 20f), point);
        }

        // ---- 아이템 주기: 받는 사람의 PC로 아이템 번호를 보낸다 ----

        // ---- 일으키기 (방장이 시간을 잰다) ----

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetReviverRpc(bool reviving, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (reviving)
            {
                if (!hasReviver)
                {
                    hasReviver = true;
                    reviverClientId = sender;
                }
            }
            else if (hasReviver && reviverClientId == sender)
            {
                hasReviver = false;
                reviveProgress.Value = 0f; // 손을 떼면 처음부터
            }
        }

        void ServerTick()
        {
            if (!health.IsDown)
            {
                hasReviver = false;
                if (reviveProgress.Value != 0f) reviveProgress.Value = 0f;
            }
            else if (hasReviver)
            {
                var reviver = FindByClient(reviverClientId);
                if (reviver == null)
                {
                    // 일으키던 사람이 나갔다
                    hasReviver = false;
                    reviveProgress.Value = 0f;
                }
                else if (reviver.IsDown || Vector2.Distance(reviver.transform.position, transform.position) > motor.Config.reviveRange * 1.5f)
                {
                    // 방장 화면에서는 다른 사람의 위치가 조금 늦게 보이므로 거리를 넉넉하게 본다.
                    // 조건이 안 맞는 동안은 진행도만 0으로 두고, F를 떼기 전까지는 계속 기다린다.
                    if (reviveProgress.Value != 0f) reviveProgress.Value = 0f;
                }
                else
                {
                    float p = reviveProgress.Value + Time.deltaTime / Mathf.Max(0.1f, motor.Config.reviveHoldTime);
                    if (p >= 1f)
                    {
                        hasReviver = false;
                        reviveProgress.Value = 0f;
                        ReviveOwnerRpc(motor.Config.reviveHealthRatio);
                    }
                    else reviveProgress.Value = p;
                }
            }

            if (All.Count > 0 && All[0] == this) CheckAllDown();
        }

        /// <summary>방장 전용: 다른 플레이어가 쓰지 않는 가장 앞 자리 번호.</summary>
        int FreeSlot()
        {
            for (int slot = 0; slot < PlayerColors.MaxPlayers; slot++)
            {
                bool used = false;
                foreach (var p in All) if (p != this && p.netSlot.Value == slot) { used = true; break; }
                if (!used) return slot;
            }
            return (All.Count - 1) % PlayerColors.MaxPlayers;
        }

        static PlayerNetwork FindByClient(ulong clientId)
        {
            foreach (var p in All) if (p.OwnerClientId == clientId) return p;
            return null;
        }

        void CheckAllDown()
        {
            bool allDown = true;
            foreach (var p in All) if (!p.IsDown) { allDown = false; break; }
            if (allDown && !allDownAnnounced)
            {
                allDownAnnounced = true;
                AllDownRpc();
            }
            else if (!allDown) allDownAnnounced = false;
        }

        /// <summary>
        /// 방장 전용: 쓰러져 있으면 최대 체력의 healthRatio만큼으로 일으킨다.
        /// 테스트 기획 Q31: 방을 깨면 쓰러진 동료가 다시 일어난다 (RunDirector가 부른다).
        /// </summary>
        public void ServerRevive(float healthRatio)
        {
            if (IsServer && IsDown) ReviveOwnerRpc(healthRatio);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ReviveOwnerRpc(float healthRatio)
        {
            health.Revive(healthRatio);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ResetOwnerRpc(bool resetForm)
        {
            if (resetForm && form != null) form.ResetToBase();
            health.ResetFull();
            if (resetForm && combat != null) combat.ResetRun(); // R 게이지·대기시간 (12/9 NK)
            if (resetForm) RunReset?.Invoke();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void AllDownRpc()
        {
            AllPlayersDown?.Invoke();
        }

        /// <summary>
        /// 방장 전용: 이 플레이어의 체력을 가득 채우고 일으킨다 (다음 방 시작, 다시 하기 같은 때).
        /// resetForm이 true면 1단 형태로도 되돌린다 (새 판 시작).
        /// </summary>
        public void ServerResetFull(bool resetForm = false)
        {
            if (IsServer) ResetOwnerRpc(resetForm);
        }
    }
}
