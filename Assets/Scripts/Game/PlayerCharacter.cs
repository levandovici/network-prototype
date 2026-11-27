using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Player character. Owner-authoritative by design (see README): the owner
    /// simulates a CharacterController locally for zero input latency, streams
    /// unreliable snapshots at ~20 Hz through the host, and every other peer
    /// renders the character through a jitter buffer. The host keeps the latest
    /// reported position (_serverPos) purely for validation (grab distance etc.),
    /// not for correcting the owner — acceptable for a co-op prototype.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacter : NetworkBehaviour
    {
        const float MoveSpeed = 5f;
        const float JumpSpeed = 6f;
        const float Gravity = -18f;
        const float LookSensitivity = 0.14f;
        const float SendInterval = 1f / 20f;
        const float InteractRange = 3.5f;
        const float ThrowSpeed = 9f;
        const float ThrowUp = 2.5f;
        const float ItemSpawnDistance = 2.0f;

        CharacterController _cc;
        Transform _head;
        Camera _cam;
        Transform _holdSocket;
        MeshRenderer _bodyRenderer;
        MaterialPropertyBlock _mpb;

        GameInput _input;
        SnapshotBuffer _snap;
        float _sendTimer;
        float _pitch;
        float _yaw;
        float _verticalVelocity;
        float _autoSpawnTimer;
        float _demoTime;
        float _demoStageTime;
        int _demoStage;
        Vector3 _serverPos; // host-side: latest position reported by the owner

        public Transform HoldSocket => _holdSocket;
        public Vector3 ServerPos => _serverPos;
        public Camera ViewCamera => _cam;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _bodyRenderer = GetComponentInChildren<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
            BuildHead();
        }

        void BuildHead()
        {
            var headGo = new GameObject("Head");
            _head = headGo.transform;
            _head.SetParent(transform, false);
            _head.localPosition = new Vector3(0f, 1.55f, 0f);

            var camGo = new GameObject("ViewCamera");
            _cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            _cam.nearClipPlane = 0.05f;
            var camT = camGo.transform;
            camT.SetParent(_head, false);
            camT.localPosition = Vector3.zero;
            camT.localRotation = Quaternion.identity;
            camGo.SetActive(false);

            var holdGo = new GameObject("HoldSocket");
            _holdSocket = holdGo.transform;
            _holdSocket.SetParent(_head, false);
            _holdSocket.localPosition = new Vector3(0.35f, -0.3f, 1.1f);
        }

        public override void OnNetworkSpawn()
        {
            _serverPos = transform.position;
            _yaw = transform.eulerAngles.y;

            if (IsOwner)
            {
                _input = new GameInput();
                _input.Enable();
                _cam.gameObject.SetActive(true);
                if (_bodyRenderer != null) _bodyRenderer.enabled = false; // first-person: hide own capsule
                SetCursorLocked(true);
            }
            else
            {
                _snap = new SnapshotBuffer();
            }

            PlayerStateObject.Changed += OnPlayerStateChanged;
            ApplyColor();
        }

        public override void OnNetworkDespawn()
        {
            PlayerStateObject.Changed -= OnPlayerStateChanged;
            if (IsOwner)
            {
                SetCursorLocked(false);
                _input?.Dispose();
                _input = null;
            }
        }

        void OnPlayerStateChanged(PlayerStateObject state)
        {
            if (state.OwnerClientId == OwnerClientId) ApplyColor();
        }

        void ApplyColor()
        {
            var state = PlayerStateObject.Find(OwnerClientId);
            if (state == null || _bodyRenderer == null) return;
            _mpb.SetColor("_Color", state.CurrentColor);
            _bodyRenderer.SetPropertyBlock(_mpb);
        }

        void Update()
        {
            if (IsOwner) UpdateOwner();
            else _snap?.Apply(transform);
        }

        // ---------------------------------------------------------------- owner side

        void UpdateOwner()
        {
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            if (!cursorLocked && !Automation.DemoActions)
            {
                // Pause menu open: keep streaming so others still see us idle.
                StreamSnapshot();
                return;
            }

            var look = _input.Look.ReadValue<UnityEngine.Vector2>() * LookSensitivity;
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -80f, 80f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            var mv = _input.Move.ReadValue<UnityEngine.Vector2>();
            if (Automation.DemoActions && _demoStage >= 4)
                mv = DemoMoveVector();
            Vector3 planar = transform.TransformDirection(new Vector3(mv.x, 0f, mv.y));
            if (planar.sqrMagnitude > 1f) planar.Normalize();

            if (_cc.isGrounded)
            {
                _verticalVelocity = -1f;
                if (_input.Jump.WasPressedThisFrame()) _verticalVelocity = JumpSpeed;
            }
            else
            {
                _verticalVelocity += Gravity * Time.deltaTime;
            }
            _cc.Move((planar * MoveSpeed + Vector3.up * _verticalVelocity) * Time.deltaTime);

            if (_input.Interact.WasPressedThisFrame()) TryInteractOrRelease();
            if (_input.Throw.WasPressedThisFrame()) TryThrow();
            if (_input.Delete.WasPressedThisFrame()) RequestDeleteRpc();
            if (_input.SpawnItem.WasPressedThisFrame())
            {
                Vector3 dir = LookDirection();
                RequestSpawnItemRpc(transform.position + Vector3.up * 1.2f + dir * ItemSpawnDistance);
            }
            if (_input.CycleColor.WasPressedThisFrame())
            {
                var state = PlayerStateObject.Find(OwnerClientId);
                if (state != null) state.CycleColorRpc();
            }

            if (Automation.ItemSpawnInterval > 0f)
            {
                _autoSpawnTimer += Time.deltaTime;
                if (_autoSpawnTimer >= Automation.ItemSpawnInterval)
                {
                    _autoSpawnTimer = 0f;
                    RequestSpawnItemRpc(transform.position + Vector3.up * 1.2f + LookDirection() * ItemSpawnDistance);
                }
            }

            if (Automation.DemoActions) UpdateDemoActions();

            StreamSnapshot();
        }

        // Deterministic recordable smoke/demo script: spawn, grab, throw, recolor,
        // then walk a small square. Enabled only by the -demo CLI flag.
        void UpdateDemoActions()
        {
            _demoTime += Time.deltaTime;
            _demoStageTime += Time.deltaTime;

            switch (_demoStage)
            {
                case 0:
                    Vector3 toCenter = -transform.position;
                    toCenter.y = 0f;
                    if (toCenter.sqrMagnitude > 0.001f)
                        _yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
                    _pitch = 20f;
                    if (_demoStageTime >= 1.2f)
                    {
                        RequestSpawnItemRpc(transform.position + Vector3.up * 1.2f + LookDirection() * ItemSpawnDistance);
                        SetDemoStage(1);
                    }
                    break;
                case 1:
                    if (_demoStageTime >= 1.5f)
                    {
                        var item = FindNearestFreeItem(4f);
                        if (item != null)
                        {
                            FaceItem(item);
                            RequestGrabRpc(item.NetworkObjectId);
                            SetDemoStage(2);
                        }
                        else if (_demoStageTime >= 5f)
                        {
                            SetDemoStage(2);
                        }
                    }
                    break;
                case 2:
                    if (FindHeldItem() != null && _demoStageTime >= 1f)
                    {
                        _pitch = -5f;
                        TryThrow();
                        SetDemoStage(3);
                    }
                    else if (_demoStageTime >= 7f)
                    {
                        SetDemoStage(3);
                    }
                    break;
                case 3:
                    if (_demoStageTime >= 1f)
                    {
                        var state = PlayerStateObject.Find(OwnerClientId);
                        if (state != null) state.CycleColorRpc();
                        SetDemoStage(4);
                    }
                    break;
            }
        }

        void SetDemoStage(int stage)
        {
            _demoStage = stage;
            _demoStageTime = 0f;
        }

        NetworkItem FindNearestFreeItem(float maxDistance)
        {
            NetworkItem best = null;
            float bestDistance = maxDistance;
            foreach (var item in NetworkItem.All)
            {
                if (item.IsHeld) continue;
                float distance = Vector3.Distance(transform.position, item.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }
            return best;
        }

        void FaceItem(NetworkItem item)
        {
            Vector3 flat = item.transform.position - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f)
                _yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }

        Vector2 DemoMoveVector()
        {
            float phase = _demoStageTime % 8f;
            if (phase < 2f) return new Vector2(0f, 1f);
            if (phase < 4f) return new Vector2(1f, 0f);
            if (phase < 6f) return new Vector2(0f, -1f);
            return new Vector2(-1f, 0f);
        }

        Vector3 LookDirection()
        {
            Quaternion q = Quaternion.Euler(_pitch, _yaw, 0f);
            return q * Vector3.forward;
        }

        void TryInteractOrRelease()
        {
            var held = FindHeldItem();
            if (held != null)
            {
                RequestReleaseRpc();
                return;
            }
            Ray ray = new Ray(_cam.transform.position, _cam.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, InteractRange, ~0, QueryTriggerInteraction.Ignore))
            {
                var item = hit.collider.GetComponentInParent<NetworkItem>();
                if (item != null && !item.IsHeld)
                    RequestGrabRpc(item.NetworkObjectId);
            }
        }

        void TryThrow()
        {
            if (FindHeldItem() == null) return;
            Vector3 vel = LookDirection() * ThrowSpeed + Vector3.up * ThrowUp;
            RequestThrowRpc(vel);
        }

        NetworkItem FindHeldItem()
        {
            ulong local = NetworkManager.LocalClientId;
            foreach (var item in NetworkItem.All)
                if (item.Holder == local) return item;
            return null;
        }

        void StreamSnapshot()
        {
            _sendTimer += Time.deltaTime;
            if (_sendTimer < SendInterval) return;
            _sendTimer = 0f;

            if (IsServer)
            {
                _serverPos = transform.position;
                BroadcastSnapshotRpc(transform.position, _yaw);
            }
            else
            {
                SubmitSnapshotRpc(transform.position, _yaw);
            }
        }

        // ---------------------------------------------------------------- replication

        /// <summary>Owner (a client) -> host. Unreliable: stale snapshots are useless.</summary>
        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        void SubmitSnapshotRpc(Vector3 pos, float yaw)
        {
            _serverPos = pos;
            BroadcastSnapshotRpc(pos, yaw);
        }

        /// <summary>Host -> everyone but the owner (and the host, via its own buffer).</summary>
        [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        void BroadcastSnapshotRpc(Vector3 pos, float yaw)
        {
            _snap?.Add(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        // ---------------------------------------------------------------- item requests (server-validated)

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RequestSpawnItemRpc(Vector3 position)
        {
            // Sanity: spawn point must be near the requester's real position.
            if (Vector3.Distance(position, _serverPos) > InteractRange + ItemSpawnDistance + 1f) return;
            ItemServer.Spawn(position);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RequestGrabRpc(ulong itemNetworkId)
        {
            var item = NetworkItem.Find(itemNetworkId);
            if (item == null) return;
            item.ServerTryGrab(OwnerClientId, _serverPos);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RequestReleaseRpc()
        {
            var item = FindHeldItemOnServer();
            item?.ServerRelease(OwnerClientId, Vector3.zero, false);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RequestThrowRpc(Vector3 velocity)
        {
            var item = FindHeldItemOnServer();
            item?.ServerRelease(OwnerClientId, velocity, true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RequestDeleteRpc()
        {
            var item = FindHeldItemOnServer();
            item?.ServerDelete(OwnerClientId);
        }

        NetworkItem FindHeldItemOnServer()
        {
            foreach (var item in NetworkItem.All)
                if (item.Holder == OwnerClientId) return item;
            return null;
        }

        // ---------------------------------------------------------------- misc

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
