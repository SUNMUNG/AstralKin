using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 아이템 주고받기용 네트워크 메시지. 특정 오브젝트에 묶이지 않는 메시지라 NGO의 이름 붙은 메시지(CustomMessagingManager)를 쓴다.
    /// - 참가자 → 방장: "이 아이템을 내 발밑에 내려놓아 줘" (동료에게 주기)
    /// - 방장 → 주운 사람: "이 아이템을 네가 주웠다"
    /// 방을 열거나 참가하면 알아서 메시지를 받을 준비를 한다 (씬에 따로 놓을 것 없음).
    /// </summary>
    public static class LootNet
    {
        const string DropMessage = "AstralKin.Loot.Drop";
        const string GrantMessage = "AstralKin.Loot.Grant";

        /// <summary>방장이 아닌 PC에서 내려놓기를 요청할 때, 내 플레이어에서 이 거리보다 먼 곳은 받지 않는다 (유닛).</summary>
        const float MaxDropDistance = 3f;

        static CustomMessagingManager registeredOn;

        /// <summary>방장: 주운 사람에게 아이템을 준다. 방장 자신이면 바로 준다.</summary>
        internal static void ServerGrant(ulong clientId, FixedString64Bytes itemId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (clientId == nm.LocalClientId)
            {
                WorldItem.RaiseLocalPickedUp(itemId.ToString());
                return;
            }
            Ensure(nm);
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe(itemId);
            nm.CustomMessagingManager.SendNamedMessage(GrantMessage, clientId, writer, NetworkDelivery.Reliable);
        }

        /// <summary>이 PC의 플레이어가 아이템을 내려놓는다. 방장이면 바로 놓고, 참가자면 방장에게 부탁한다.</summary>
        internal static bool RequestDrop(string itemId, Vector2 position)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return false;
            if (nm.IsServer)
            {
                return WorldItem.ServerSpawn(itemId, position, WorldItem.Anyone, nm.LocalClientId) != null;
            }
            Ensure(nm);
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe(new FixedString64Bytes(itemId));
            writer.WriteValueSafe(position);
            nm.CustomMessagingManager.SendNamedMessage(DropMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.Reliable);
            return true;
        }

        /// <summary>메시지 받을 준비. 방을 열거나 참가할 때마다 새로 해야 해서 Hook이 매 프레임 확인한다.</summary>
        static void Ensure(NetworkManager nm)
        {
            var cmm = nm.CustomMessagingManager;
            if (cmm == null || cmm == registeredOn) return;
            registeredOn = cmm;
            if (nm.IsServer) cmm.RegisterNamedMessageHandler(DropMessage, OnDropRequested);
            else cmm.RegisterNamedMessageHandler(GrantMessage, OnGranted);
        }

        static void OnDropRequested(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out FixedString64Bytes itemId);
            reader.ReadValueSafe(out Vector2 position);
            // 보낸 사람 플레이어 근처에만 놓는다 (엉뚱한 곳에 놓이지 않게).
            foreach (var p in AstralKin.Player.PlayerNetwork.All)
            {
                if (p.OwnerClientId != sender) continue;
                Vector2 at = p.transform.position;
                if (Vector2.Distance(at, position) <= MaxDropDistance) at = position;
                WorldItem.ServerSpawn(itemId.ToString(), at, WorldItem.Anyone, sender);
                return;
            }
        }

        static void OnGranted(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out FixedString64Bytes itemId);
            WorldItem.RaiseLocalPickedUp(itemId.ToString());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => registeredOn = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateHook()
        {
            var go = new GameObject("LootNet (자동 생성)") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Hook>();
        }

        /// <summary>네트워크가 시작되면 메시지 받을 준비를 한다.</summary>
        sealed class Hook : MonoBehaviour
        {
            void Update()
            {
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.IsListening) Ensure(nm);
            }
        }
    }
}
