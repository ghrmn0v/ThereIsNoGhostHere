
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Items;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Networking;

namespace ThereIsNoGhostHere.Player
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerMovement : NetworkBehaviour
    {
        [Header("Speed")]
        [SerializeField] private float walkSpeed = 3f;
        [SerializeField] private float crouchSpeed = 1.5f;

        [Header("Gravity")]
        [SerializeField] private float gravity = -20f;

        [Header("Crouch")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchingHeight = 1.0f;
        [SerializeField] private float crouchTransitionSpeed = 8f;

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.1f;

        [Header("Camera")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float standingCameraY = 1.6f;
        [SerializeField] private float crouchingCameraY = 0.8f;

        [Header("Network")]
        [SerializeField] private float inputTimeout = 0.25f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private PlayerLook _look;
        private BookReadingSession _bookReading;
        private PlayerItemStorage _itemStorage;
        private WorldItem _boundaryPendingItem;
        private float _nextBoundaryDropRetry;
        private PlayerRoleController _role;
        private PlayerStateController _state;
        private MedkitRevival _revival;
        private NetworkTransform _networkTransform;
        private KamHouseRestriction _kamRestriction;
        private float _nextKamRecoveryTime;

        private float _verticalVelocity;
        private float _lastInputTime;
        private float _nextPitchReplication;
        private readonly NetworkVariable<short> _observerPitch = new();

        private Vector2 _serverMoveInput;
        private float _serverPendingLookX;
        private bool _serverCrouchHeld;

        private readonly NetworkVariable<bool> _isCrouching =
            new NetworkVariable<bool>(
                false,
                NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server
            );

        public bool IsCrouching => _isCrouching.Value;
        internal Vector3 ObserverEyePosition => cameraTransform.position;
        internal float ObserverPitch => IsOwner ? _look.Pitch : _observerPitch.Value * .5f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
            _look = GetComponent<PlayerLook>();
            _bookReading = GetComponent<BookReadingSession>();
            _itemStorage = GetComponent<PlayerItemStorage>();
            _role = GetComponent<PlayerRoleController>();
            _state = GetComponent<PlayerStateController>();
            _revival = GetComponent<MedkitRevival>();
            _networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            Debug.Log(
                $"Player spawned | OwnerClientId: {OwnerClientId} | LocalClientId: {NetworkManager.LocalClientId} | IsOwner: {IsOwner} | IsServer: {IsServer}"
            );

            bool isLocalPlayer = IsOwner;

            if (_input != null)
                _input.enabled = isLocalPlayer;

            if (_look != null)
                _look.enabled = isLocalPlayer;

            if (cameraTransform != null)
            {
                Camera playerCamera =
                    cameraTransform.GetComponent<Camera>();

                AudioListener listener =
                    cameraTransform.GetComponent<AudioListener>();

                if (playerCamera != null)
                    playerCamera.enabled = isLocalPlayer;

                if (listener != null)
                    listener.enabled = isLocalPlayer;
            }

            _state.StateChanged += OnPlayerStateChanged;
            if (IsServer)
            {
                _lastInputTime = Time.time;
                _serverPendingLookX = 0f;
            }
        }

        protected override void OnNetworkPostSpawn()
        {
            base.OnNetworkPostSpawn();
            if (!IsServer || _role == null)
                return;

            _kamRestriction = FindFirstObjectByType<KamHouseRestriction>();
            _role.RoleChanged += OnRoleChanged;
            OnRoleChanged(PlayerRole.Unassigned, _role.CurrentRole);
        }

        public override void OnNetworkDespawn()
        {
            _state.StateChanged -= OnPlayerStateChanged;
            if (_role != null)
                _role.RoleChanged -= OnRoleChanged;
            _kamRestriction = null;
            _boundaryPendingItem = null;
            base.OnNetworkDespawn();
        }

        private void OnRoleChanged(PlayerRole previous, PlayerRole current)
        {
            if (current != PlayerRole.Kam || NetworkManager.ShutdownInProgress)
                return;

            if (_kamRestriction == null)
            {
                Debug.LogError("[KamHouseRestriction] Scene restriction is missing. Kam movement is held.", this);
                return;
            }

            _nextKamRecoveryTime = 0f;
            if (_kamRestriction.ContainsInterior(transform.position) && !TryRecoverKam())
                Debug.LogError("[KamHouseRestriction] No safe recovery destination. Kam movement is held while retrying.", this);
        }

        private bool TryRecoverKam()
        {
            _nextKamRecoveryTime = Time.time + 1f;
            if (_networkTransform == null || !_networkTransform.CanCommitToTransform ||
                !_kamRestriction.TryGetRecoveryPosition(_controller, out Vector3 destination))
                return false;

            _serverMoveInput = Vector2.zero;
            _serverPendingLookX = 0f;
            _verticalVelocity = 0f;
            _lastInputTime = Time.time;

            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            _networkTransform.Teleport(destination, transform.rotation, transform.localScale);
            _controller.enabled = wasEnabled;
            return true;
        }

        private void Update()
        {
            if (!IsSpawned)
                return;

            if (ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked)
            {
                if (IsServer) ClearModalMovementInput();
                return;
            }

            if (IsOwner && _state.IsAlive && !IsGameplayModalActive)
                SendLocalInput();

            if (IsServer)
            {
                if (_state.IsAlive)
                    ServerMovementUpdate();
                else
                    SettleOnGround();
            }

            UpdateCrouchTransition();
        }

        private void OnPlayerStateChanged(PlayerState previous, PlayerState current)
        {
            ClearModalMovementInput();
            _verticalVelocity = 0f;
        }

        private void SettleOnGround()
        {
            if (_controller.isGrounded)
                return;

            _verticalVelocity += gravity * Time.deltaTime;
            _controller.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
        }

        private bool IsGameplayModalActive => ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked || (_bookReading != null && _bookReading.IsModalActive) ||
            (_revival != null && _revival.IsReviving);

        internal void ClearModalMovementInput()
        {
            _serverMoveInput = Vector2.zero;
            _serverPendingLookX = 0f;
            _serverCrouchHeld = false;
        }

        private void SendLocalInput()
        {
            Vector2 move = _input.Move;
            float lookX = _input.Look.x;
            bool crouchHeld = _input.CrouchHeld;

            SubmitInputRpc(RoundPreparation.GameplayRequestRoundId, move, lookX, crouchHeld, _look.Pitch);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value);
        }

        [Rpc(
            SendTo.Server,
            Delivery = RpcDelivery.Unreliable,
            InvokePermission = RpcInvokePermission.Owner
        )]
        private void SubmitInputRpc(
            ulong roundId,
            Vector2 move,
            float lookX,
            bool crouchHeld,
            float pitch,
            RpcParams rpcParams = default)
        {
            if (!IsServer || !IsSpawned || !_state.IsAlive || NetworkManager.ShutdownInProgress ||
                !RoundPreparation.IsCurrentGameplayRequest(roundId) ||
                rpcParams.Receive.SenderClientId != OwnerClientId || IsGameplayModalActive)
                return;

            if (!IsFinite(move.x) ||
                !IsFinite(move.y) ||
                !IsFinite(lookX) || !IsFinite(pitch))
            {
                return;
            }

            move.x = Mathf.Clamp(move.x, -1f, 1f);
            move.y = Mathf.Clamp(move.y, -1f, 1f);

            _serverMoveInput =
                Vector2.ClampMagnitude(move, 1f);

            _serverPendingLookX +=
                Mathf.Clamp(lookX, -100f, 100f);

            _serverCrouchHeld = crouchHeld;
            _lastInputTime = Time.time;
            if (_lastInputTime >= _nextPitchReplication)
            {
                _nextPitchReplication = _lastInputTime + 1f / 15f;
                _observerPitch.Value = (short)Mathf.RoundToInt(Mathf.Clamp(pitch, -_look.MaxPitch, _look.MaxPitch) * 2f);
            }
        }

        private void ServerMovementUpdate()
        {
            if (Time.time - _lastInputTime > inputTimeout)
            {
                _serverMoveInput = Vector2.zero;
                _serverPendingLookX = 0f;
                _serverCrouchHeld = false;
            }

            if (!IsGameplayModalActive)
                UpdateServerCrouchState();

            float lookX = _serverPendingLookX;
            _serverPendingLookX = 0f;

            transform.Rotate(
                Vector3.up * (lookX * lookSensitivity)
            );

            Vector3 direction =
                transform.right * _serverMoveInput.x +
                transform.forward * _serverMoveInput.y;

            float speed = _isCrouching.Value
                ? crouchSpeed
                : walkSpeed;

            if (_controller.isGrounded &&
                _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = direction * speed;
            velocity.y = _verticalVelocity;

            Vector3 movement = velocity * Time.deltaTime;
            if (_role != null && _role.IsKam)
            {
                if (_kamRestriction == null)
                    movement = Vector3.up * movement.y;
                else if (_kamRestriction.ContainsInterior(transform.position))
                {
                    if (Time.time >= _nextKamRecoveryTime && TryRecoverKam())
                        return;

                    movement = Vector3.up * movement.y;
                }
                else
                {
                    movement = _kamRestriction.ConstrainMovement(transform.position, movement, _controller.radius);
                }
            }

            Vector3 beforeMove = transform.position;
            _controller.Move(ConstrainInventoryExit(movement));
            ThereIsNoGhostHere.Rituals.RitualCircle.Active?.RecordMovement(NetworkObject, beforeMove, transform.position);
        }

        private Vector3 ConstrainInventoryExit(Vector3 movement)
        {
            Vector3 start = transform.position;
            if (_role == null || !_role.IsField || _kamRestriction == null ||
                _itemStorage == null || !_itemStorage.HasInventoryItem ||
                !_kamRestriction.ContainsFootprint(start))
            {
                _boundaryPendingItem = null;
                return movement;
            }

            Vector3 end = start + movement;
            if (!_kamRestriction.TryLimitInventoryExit(start, end, out Vector3 inside))
            {
                _boundaryPendingItem = null;
                return movement;
            }

            WorldItem carried = _itemStorage.InventoryItem;
            if (_boundaryPendingItem != carried || Time.time >= _nextBoundaryDropRetry)
            {
                Vector3 feet = start;
                feet.y = _controller.bounds.min.y;
                _kamRestriction.ReportItemContact(end + Vector3.up, 0f);
                if (_itemStorage.TryReleaseInventoryAtBoundary(feet))
                {
                    _boundaryPendingItem = null;
                    return movement;
                }

                _boundaryPendingItem = carried;
                _nextBoundaryDropRetry = Time.time + .35f;
            }

            // Keep the player on the protected side while the carried item cannot be released.
            Vector3 limited = inside - start;
            limited.y = movement.y;
            return limited;
        }

        private void UpdateServerCrouchState()
        {
            if (_serverCrouchHeld)
            {
                if (!_isCrouching.Value)
                    _isCrouching.Value = true;
            }
            else if (_isCrouching.Value && CanStandUp())
            {
                _isCrouching.Value = false;
            }
        }

        private bool CanStandUp()
        {
            float radius = _controller.radius * 0.9f;

            Vector3 origin =
                transform.position +
                Vector3.up * (_controller.height - radius);

            float distance =
                standingHeight - _controller.height;

            if (distance <= 0.01f)
                return true;

            return !Physics.SphereCast(
                origin,
                radius,
                Vector3.up,
                out _,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore
            );
        }

        private void UpdateCrouchTransition()
        {
            float targetHeight = _isCrouching.Value
                ? crouchingHeight
                : standingHeight;

            float t =
                crouchTransitionSpeed * Time.deltaTime;

            _controller.height = Mathf.Lerp(
                _controller.height,
                targetHeight,
                t
            );

            _controller.center = new Vector3(
                0f,
                _controller.height * 0.5f,
                0f
            );

            // Phase 3.4:
            // Update camera height for both owner and server.
            if (cameraTransform != null)
            {
                float targetCameraY = _isCrouching.Value
                    ? crouchingCameraY
                    : standingCameraY;

                if (!_state.IsAlive)
                    targetCameraY = .48f;

                Vector3 cameraPosition =
                    cameraTransform.localPosition;

                cameraPosition.y = Mathf.Lerp(
                    cameraPosition.y,
                    targetCameraY,
                    t
                );

                cameraTransform.localPosition =
                    cameraPosition;
            }
        }
    }
}
