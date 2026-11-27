using System.Collections.Generic;
using System.Linq;
using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Shared physics item. Two authority states, tracked in HolderId:
    ///   Free  -> host owns it and simulates the Rigidbody; clients stay kinematic
    ///            and render via the snapshot buffer (a thrown item therefore flies
    ///            identically for everyone and never teleports on landing).
    ///   Held  -> ownership is transferred to the holder, who drives the transform
    ///            at their hand socket and streams snapshots; the host relays them
    ///            and keeps _lastWriterPos for a clean release.
    /// Every mutating request is validated on the host (distance, holder identity),
    /// so a grab race is serialized server-side: first valid request wins.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NetworkItem : NetworkBehaviour
    {
        public const ulong FreeHolder = ulong.MaxValue;
        const float SendInterval = 1f / 20f;
        const float GrabRange = 4.0f;        // interact range + latency slack
        const float MaxThrowSpeed = 15f;

        static readonly List<NetworkItem> _all = new List<NetworkItem>();
        public static IReadOnlyList<NetworkItem> All => _all;

        public readonly NetworkVariable<ulong> HolderId =
            new NetworkVariable<ulong>(FreeHolder, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> TintIndex =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        Rigidbody _rb;
        SnapshotBuffer _snap;
        MaterialPropertyBlock _mpb;
        MeshRenderer _renderer;
        float _sendTimer;
        Vector3 _lastWriterPos; // host: authoritative position while held

        public ulong Holder => HolderId.Value;
        public bool IsHeld => HolderId.Value != FreeHolder;

        public static NetworkItem Find(ulong networkObjectId)
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i].NetworkObjectId == networkObjectId) return _all[i];
            return null;
        }

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _renderer = GetComponentInChildren<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
            _snap = new SnapshotBuffer();
            _lastWriterPos = transform.position;
            HolderId.OnValueChanged += OnHolderChanged;
            TintIndex.OnValueChanged += OnTintChanged;
            ApplyKinematic();
            OnTintChanged(0, TintIndex.Value);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
            HolderId.OnValueChanged -= OnHolderChanged;
            TintIndex.OnValueChanged -= OnTintChanged;
        }

        bool IsWriter => IsHeld ? IsOwner : IsServer;

        void ApplyKinematic()
        {
            // Clients never simulate; the host simulates only while free.
            _rb.isKinematic = !IsServer || IsHeld;
        }

        void OnHolderChanged(ulong prev, ulong cur)
        {
            ApplyKinematic();
            _snap?.Clear();
        }

        void OnTintChanged(int prev, int cur)
        {
            if (_renderer == null) return;
            var palette = PlayerStateObject.Palette;
            _mpb.SetColor("_Color", palette[((cur % palette.Length) + palette.Length) % palette.Length]);
            _renderer.SetPropertyBlock(_mpb);
        }

        void FixedUpdate()
        {
            if (IsServer && !IsHeld)
                _lastWriterPos = _rb.position;
        }

        void Update()
        {
            if (IsWriter)
            {
                if (IsHeld && IsOwner) DriveAtHoldSocket();
                _sendTimer += Time.deltaTime;
                if (_sendTimer >= SendInterval)
                {
                    _sendTimer = 0f;
                    if (IsServer) BroadcastTransformRpc(transform.position, transform.rotation);
                    else SubmitTransformRpc(transform.position, transform.rotation);
                }
            }
            else
            {
                _snap.Apply(transform);
            }
        }

        void DriveAtHoldSocket()
        {
            var playerObj = NetworkManager.SpawnManager.GetPlayerNetworkObject(NetworkManager.LocalClientId);
            if (playerObj == null) return;
            var character = playerObj.GetComponent<PlayerCharacter>();
            if (character == null || character.HoldSocket == null) return;
            transform.position = character.HoldSocket.position;
            transform.rotation = character.HoldSocket.rotation;
        }

        // ---------------------------------------------------------------- replication

        /// <summary>Holder -> host while carrying the item.</summary>
        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        void SubmitTransformRpc(Vector3 pos, Quaternion rot)
        {
            _lastWriterPos = pos;
            BroadcastTransformRpc(pos, rot);
        }

        /// <summary>Authority -> everyone; the writer ignores its own echo.</summary>
        [Rpc(SendTo.Everyone, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        void BroadcastTransformRpc(Vector3 pos, Quaternion rot)
        {
            if (IsWriter) return;
            _snap?.Add(pos, rot);
        }

        // ---------------------------------------------------------------- host-side commands

        /// <summary>Host only. First valid request wins; losers see HolderId change.</summary>
        public void ServerTryGrab(ulong clientId, Vector3 clientPosition)
        {
            if (!IsServer || IsHeld) return;
            if (Vector3.Distance(clientPosition, transform.position) > GrabRange) return;
            if (!NetworkManager.Singleton.ConnectedClientsIds.Contains(clientId)) return;

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
            _lastWriterPos = transform.position;
            HolderId.Value = clientId;
            NetworkObject.ChangeOwnership(clientId);
        }

        /// <summary>Host only. Release (drop) or throw; holder check included.</summary>
        public void ServerRelease(ulong clientId, Vector3 velocity, bool isThrow)
        {
            if (!IsServer || HolderId.Value != clientId) return;

            if (velocity.magnitude > MaxThrowSpeed)
                velocity = velocity.normalized * MaxThrowSpeed;

            HolderId.Value = FreeHolder;
            NetworkObject.ChangeOwnership(NetworkManager.ServerClientId);

            transform.position = _lastWriterPos;
            _rb.position = _lastWriterPos;
            _rb.isKinematic = false;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Vector3.zero;

            if (isThrow && Services.TryGet<IStatsService>(out var stats))
            {
                stats.AddStat("items_thrown", 1);
                stats.StoreStats();
            }
        }

        /// <summary>Host only. Only the current holder may delete.</summary>
        public void ServerDelete(ulong clientId)
        {
            if (!IsServer || HolderId.Value != clientId) return;
            NetworkObject.Despawn();
        }

        /// <summary>Host only. Frees everything a leaving client held (drop in place).</summary>
        public static void ReleaseAllFor(ulong clientId)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var item = _all[i];
                if (item.HolderId.Value == clientId)
                    item.ServerRelease(clientId, Vector3.zero, false);
            }
        }
    }
}
