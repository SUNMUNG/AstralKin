using System;
using System.Collections.Generic;
using AstralKin.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 바닥에 놓인 아이템 (네트워크 오브젝트, 방장이 소환한다). 질답지 9-5 "각자 드랍, 드랍으로 친구한테 템 주기 가능".
    /// - 각자 드랍: ServerSpawnForEachPlayer가 접속한 사람마다 하나씩, 그 사람만 보고 주울 수 있게 놓는다.
    /// - 동료에게 주기: DropFromLocalPlayer로 내 발밑에 내려놓으면 누구나 주울 수 있는 아이템이 된다.
    ///   내려놓은 사람은 한 번 멀어졌다 와야 다시 주울 수 있다 (발밑에서 바로 다시 주워지지 않게).
    /// - 누가 주울지는 방장이 정한다. 두 사람이 동시에 닿아도 한 사람만 받는다.
    /// 주우면 그 사람 PC에서 LocalPickedUp이 불린다. 인벤토리(NK 담당)가 이 이벤트를 받아서 넣으면 된다.
    /// TEMP: 아이템 데이터 형식(NK 담당)이 나오기 전이라 아이템은 문자열 id로만 다룬다. 정해지면 그 형식으로 바꾼다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class WorldItem : NetworkBehaviour
    {
        /// <summary>누구나 주울 수 있음.</summary>
        public const ulong Anyone = ulong.MaxValue;

        [SerializeField] SpriteRenderer spriteRenderer;
        [Tooltip("플레이어가 이 거리 안에 오면 줍는다 (유닛)")]
        [SerializeField] float pickupRadius = 0.5f;
        [Tooltip("내려놓은 사람은 이 거리 밖으로 한 번 나갔다 와야 다시 주울 수 있다 (유닛). 발밑에 둔 채로 다시 주워지지 않게.")]
        [SerializeField] float dropperLeaveDistance = 1f;

        /// <summary>바닥에 있는 아이템 전부 (모든 PC).</summary>
        public static readonly List<WorldItem> All = new List<WorldItem>();

        /// <summary>이 PC의 플레이어가 아이템을 주웠을 때 (아이템 id). 인벤토리가 받아서 넣는다.</summary>
        public static event Action<string> LocalPickedUp;

        readonly NetworkVariable<FixedString64Bytes> netItemId = new NetworkVariable<FixedString64Bytes>();
        readonly NetworkVariable<ulong> netOwner = new NetworkVariable<ulong>(Anyone);
        readonly NetworkVariable<ulong> netDroppedBy = new NetworkVariable<ulong>(Anyone);

        // 방장이 소환하기 전에 넣어 두는 값
        FixedString64Bytes pendingId;
        ulong pendingOwner = Anyone;
        ulong pendingDroppedBy = Anyone;

        bool dropperLeft;
        bool requested;
        bool taken; // 방장만

        public string ItemId => netItemId.Value.ToString();
        /// <summary>주울 수 있는 사람 (Anyone이면 누구나).</summary>
        public ulong Owner => netOwner.Value;
        /// <summary>이 PC의 플레이어가 보고 주울 수 있는 아이템인지.</summary>
        public bool IsForLocalPlayer => IsSpawned && (Owner == Anyone || Owner == NetworkManager.LocalClientId);

        void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.enabled = false;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                netItemId.Value = pendingId;
                netOwner.Value = pendingOwner;
                netDroppedBy.Value = pendingDroppedBy;
            }
            dropperLeft = false;
        }

        void Update()
        {
            if (!IsSpawned) return;
            bool mine = IsForLocalPlayer;
            // 방장 PC에는 다른 사람 몫도 있으므로 내 몫이 아니면 숨긴다.
            if (spriteRenderer != null && spriteRenderer.enabled != mine) spriteRenderer.enabled = mine;
            if (!mine || requested) return;
            var player = PlayerMotor.Local;
            if (player == null) return;
            float dist = Vector2.Distance(player.transform.position, transform.position);
            if (netDroppedBy.Value == NetworkManager.LocalClientId && !dropperLeft)
            {
                if (dist > dropperLeaveDistance) dropperLeft = true;
                return;
            }
            var hp = player.GetComponent<PlayerHealth>();
            if (hp != null && hp.IsDown) return;
            if (dist > pickupRadius) return;
            requested = true;
            PickupServerRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void PickupServerRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (taken || !IsSpawned) return;
            if (Owner != Anyone && Owner != sender) return;
            taken = true;
            Debug.Log($"[WorldItem] {sender}번 플레이어에게 줌: {netItemId.Value} (주인 {(Owner == Anyone ? "누구나" : Owner.ToString())}, 내려놓은 사람 {(netDroppedBy.Value == Anyone ? "없음" : netDroppedBy.Value.ToString())})");
            LootNet.ServerGrant(sender, netItemId.Value);
            NetworkObject.Despawn(true);
        }

        internal static void RaiseLocalPickedUp(string itemId)
        {
            Debug.Log($"[WorldItem] 아이템을 주웠습니다: {itemId}");
            LocalPickedUp?.Invoke(itemId);
        }

        // ---- 소환 (방장) ----

        /// <summary>
        /// 방장 전용: 아이템 하나를 바닥에 놓는다. owner를 정하면 그 사람만 보고 줍는다 (Anyone이면 누구나).
        /// 프리팹은 NetworkManager의 네트워크 프리팹 목록에서 WorldItem이 붙은 것을 찾아 쓴다.
        /// </summary>
        public static WorldItem ServerSpawn(string itemId, Vector2 position, ulong owner = Anyone, ulong droppedBy = Anyone)
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                Debug.LogWarning("[WorldItem] 아이템은 방장만 놓을 수 있습니다.");
                return null;
            }
            var prefab = FindPrefab(nm);
            if (prefab == null)
            {
                Debug.LogWarning("[WorldItem] 네트워크 프리팹 목록에 WorldItem 프리팹이 없습니다.");
                return null;
            }
            var item = Instantiate(prefab, position, Quaternion.identity);
            item.pendingId = new FixedString64Bytes(itemId);
            item.pendingOwner = owner;
            item.pendingDroppedBy = droppedBy;
            item.NetworkObject.Spawn(true);
            return item;
        }

        /// <summary>방장 전용: 접속한 사람마다 같은 아이템을 하나씩, 그 사람 몫으로 놓는다 (각자 드랍).</summary>
        public static void ServerSpawnForEachPlayer(string itemId, Vector2 position)
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            foreach (var clientId in nm.ConnectedClientsIds)
            {
                Vector2 scatter = UnityEngine.Random.insideUnitCircle * 0.3f;
                ServerSpawn(itemId, position + scatter, clientId);
            }
        }

        /// <summary>
        /// 이 PC의 플레이어가 아이템을 발밑에 내려놓는다. 누구나 주울 수 있게 된다 (동료에게 주기).
        /// 인벤토리에서 아이템을 뺀 뒤에 부른다. 네트워크가 돌고 있지 않으면 아무것도 하지 않고 false.
        /// </summary>
        public static bool DropFromLocalPlayer(string itemId)
        {
            var player = PlayerMotor.Local;
            if (player == null || string.IsNullOrEmpty(itemId)) return false;
            return LootNet.RequestDrop(itemId, player.transform.position);
        }

        static WorldItem FindPrefab(Unity.Netcode.NetworkManager nm)
        {
            var prefabs = nm.NetworkConfig?.Prefabs?.Prefabs;
            if (prefabs == null) return null;
            foreach (var p in prefabs)
            {
                if (p?.Prefab != null && p.Prefab.TryGetComponent<WorldItem>(out var item)) return item;
            }
            return null;
        }
    }
}
