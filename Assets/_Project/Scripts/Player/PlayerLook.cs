
using UnityEngine;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Networking;

namespace ThereIsNoGhostHere.Player
{
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float sensitivity = 0.1f;
        [SerializeField] private float maxPitch = 85f;

        private PlayerInputReader _input;
        private NetworkBootstrapUI _networkUI;
        private float _pitch;

        public float Pitch => _pitch;
        public float MaxPitch => maxPitch;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
        }

        private void Start()
        {
            _networkUI =
                FindFirstObjectByType<NetworkBootstrapUI>();

            SetCursorLocked(true);
        }

        private void Update()
        {
            HandleCursorToggle();

            if (!_input.GameplayInputEnabled)
                return;

            float lookY = _input.Look.y * sensitivity;

            _pitch = Mathf.Clamp(
                _pitch - lookY,
                -maxPitch,
                maxPitch
            );

            cameraTransform.localRotation =
                Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleCursorToggle()
        {
            if (_input.CursorUnlockPressed)
            {
                SetCursorLocked(false);
            }
            else if (
                _input.CursorLockPressed &&
                Cursor.lockState != CursorLockMode.Locked
            )
            {
                if (IsPointerOverNetworkUI())
                    return;

                SetCursorLocked(true);
            }
        }

        private bool IsPointerOverNetworkUI()
        {
            return _networkUI != null &&
                   _networkUI.ContainsScreenPoint(
                       _input.MousePosition
                   );
        }

        private void SetCursorLocked(bool locked)
        {
            if (locked)
                _input.NotifyCursorLocked();

            Cursor.lockState = locked
                ? CursorLockMode.Locked
                : CursorLockMode.None;

            Cursor.visible = !locked;
        }
    }
}
