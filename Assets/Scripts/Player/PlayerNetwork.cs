using System;
using System.Collections.Generic;
using AstralKin.Shared;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 플레이어 한 명의 네트워크 동기화.
    /// - 위치: NetworkTransform (조종하는 사람 기준)
    /// - 바라보는 방향, 달리는 중인지, 체력·방어막: 조종하는 사람이 값을 올리고 나머지가 받는다
    /// - 공격·대시·스킬: 조종하는 사람이 "이 동작을 했다"를 보내면 나머지 화면에서 같은 동작과 이펙트를 보여 준다 (피해 계산은 조종하는 사람 쪽에서만)
    /// - 쓰러짐·일으키기: 동료가 옆에서 F를 누르고 있으면 방장이 시간을 재고, 다 차면 일으킨다
    /// - 형태(진화): 조종하는 사람이 형태 번호를 올리고 나머지가 같은 형태로 바꾼다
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

        /// <summary>동료가 준 아이템을 받았을 때 (아이템 번호). 인벤토리가 듣는다.</summary>
        public event Action<int> ItemReceived;
        /// <summary>새 판이 시작돼 이 플레이어를 처음 상태로 되돌릴 때. 인벤토리 등이 듣는다.</summary>
        public event Action RunReset;

        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerHealth health;
        [SerializeField] PlayerCombat combat;
        [SerializeField] PlayerForm form;

        // 조종하는 사람이 쓰는 값. -1은 "아직 받은 적 없음".
        readonly NetworkVariable<float> netHealth = new NetworkVariable<float>(-1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> netShield = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<Vector2> netAim = new NetworkVariable<Vector2>(Vector2.down, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> netMoving = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // 형태 번호 (CharacterDefinition.forms의 순서). -1은 "아직 받은 적 없음".
        readonly NetworkVariable<int> netForm = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // 방장이 쓰는 값: 이 플레이어를 일으키는 진행도 0~1
        readonly NetworkVariable<float> reviveProgress = new NetworkVariable<float>(0f);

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
        /// <summary>이 플레이어가 일으켜지고 있는 진행도 0~1 (HUD용).</summary>
        public float ReviveProgress01 => reviveProgress.Value;
        /// <summary>내가 지금 일으키고 있는 동료 (없으면 null).</summary>
        public PlayerNetwork ReviveTarget => reviveTarget;

        void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (form == null) form = GetComponent<PlayerForm>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            motor.SetNetworkRole(IsOwner);
            if (IsOwner)
            {
                LocalPlayer = this;
                health.Changed += PushHealth;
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
                netShield.OnValueChanged += OnNetHealthChanged;
                netForm.OnValueChanged += OnNetFormChanged;
                if (form != null && netForm.Value >= 0) form.ApplyFromNetwork(netForm.Value, false);
                ApplyNetHealth();
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (LocalPlayer == this) LocalPlayer = null;
            health.Changed -= PushHealth;
            motor.ActionPlayed -= OnActionPlayed;
            combat.CastStarted -= OnCastStarted;
            netHealth.OnValueChanged -= OnNetHealthChanged;
            netShield.OnValueChanged -= OnNetHealthChanged;
            netForm.OnValueChanged -= OnNetFormChanged;
            if (form != null) form.FormChanged -= OnFormChanged;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerTick();
            else motor.SetRemoteState(netAim.Value, netMoving.Value);
            if (IsServer) ServerTick();
        }

        // ---- 조종하는 사람 쪽 ----

        void PushHealth()
        {
            netHealth.Value = health.Health;
            netShield.Value = health.Shield;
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
            health.ApplyNetState(netHealth.Value, netShield.Value);
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        void PlayActionRpc(PlayerAction action, Vector2 facing, float duration)
        {
            motor.PlayRemoteAction(action, facing, duration);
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

        // ---- 아이템 주기: 받는 사람의 PC로 아이템 번호를 보낸다 ----

        /// <summary>이 플레이어에게 아이템을 보낸다 (주는 사람 쪽에서 부른다).</summary>
        public void SendItem(int itemIndex)
        {
            ReceiveItemRpc(itemIndex);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        void ReceiveItemRpc(int itemIndex)
        {
            ItemReceived?.Invoke(itemIndex);
        }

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
