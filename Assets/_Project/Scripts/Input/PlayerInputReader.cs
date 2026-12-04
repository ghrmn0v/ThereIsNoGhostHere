
using UnityEngine;
using UnityEngine.InputSystem;

namespace ThereIsNoGhostHere.Input
{
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset controls;

        private InputActionAsset _runtimeControls;
        private InputActionMap _playerMap;

        private InputAction _move;
        private InputAction _look;
        private InputAction _crouch;

        private InputAction _interactPress;
        private InputAction _interactHold;
        private InputAction _throwInventory;
        private InputAction _selectPocket1;
        private InputAction _selectPocket2;
        private InputAction _selectPocket3;
        private InputAction _throwPocketItem;

        private int _cursorLockFrame = -1;

        public bool GameplayInputEnabled =>
            isActiveAndEnabled &&
            Cursor.lockState == CursorLockMode.Locked &&
            Time.frameCount != _cursorLockFrame &&
            !CursorUnlockPressed;

        public Vector2 Move =>
            GameplayInputEnabled
                ? _move.ReadValue<Vector2>()
                : Vector2.zero;

        public Vector2 Look =>
            GameplayInputEnabled
                ? _look.ReadValue<Vector2>()
                : Vector2.zero;

        public bool CrouchHeld =>
            GameplayInputEnabled &&
            _crouch.IsPressed();

        public bool InteractPressed =>
            GameplayInputEnabled &&
            _interactPress.WasPressedThisFrame();

        public bool ThrowInventoryPressed =>
            GameplayInputEnabled &&
            _throwInventory.WasPressedThisFrame();

        public bool SelectPocket1Pressed => GameplayInputEnabled && _selectPocket1.WasPressedThisFrame();
        public bool SelectPocket2Pressed => GameplayInputEnabled && _selectPocket2.WasPressedThisFrame();
        public bool SelectPocket3Pressed => GameplayInputEnabled && _selectPocket3.WasPressedThisFrame();
        public bool ThrowPocketItemPressed => GameplayInputEnabled && _throwPocketItem.WasPressedThisFrame();

        public bool InteractHeld =>
            GameplayInputEnabled &&
            _interactHold.IsPressed();

        public bool InteractReleased =>
            GameplayInputEnabled &&
            _interactHold.WasReleasedThisFrame();

        public bool CursorUnlockPressed =>
            isActiveAndEnabled &&
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame;

        public bool CursorLockPressed =>
            isActiveAndEnabled &&
            Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame;

        public Vector2 MousePosition =>
            Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : Vector2.zero;

        public void NotifyCursorLocked()
        {
            _cursorLockFrame = Time.frameCount;
        }

        private void Awake()
        {
            if (controls == null)
            {
                Debug.LogError(
                    "PlayerInputReader: Controls asset is not assigned.",
                    this
                );

                enabled = false;
                return;
            }

            _runtimeControls = Instantiate(controls);

            _playerMap =
                _runtimeControls.FindActionMap("Player", true);

            _move = _playerMap.FindAction("Move", true);
            _look = _playerMap.FindAction("Look", true);
            _crouch = _playerMap.FindAction("Crouch", true);

            _interactPress =
                _playerMap.FindAction("InteractPress", true);

            _interactHold =
                _playerMap.FindAction("InteractHold", true);
            _throwInventory = _playerMap.FindAction("ThrowInventory", true);
            _selectPocket1 = _playerMap.FindAction("SelectPocket1", true);
            _selectPocket2 = _playerMap.FindAction("SelectPocket2", true);
            _selectPocket3 = _playerMap.FindAction("SelectPocket3", true);
            _throwPocketItem = _playerMap.FindAction("ThrowPocketItem", true);
        }

        private void OnEnable()
        {
            _playerMap?.Enable();
        }

        private void OnDisable()
        {
            _playerMap?.Disable();
        }

        private void OnDestroy()
        {
            if (_runtimeControls != null)
                Destroy(_runtimeControls);
        }
    }
}
