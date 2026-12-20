
using UnityEngine;
using UnityEngine.InputSystem;

namespace ThereIsNoGhostHere.Input
{
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset controls;

        private InputActionAsset _runtimeControls;
        public InputActionAsset Template => controls;
        public InputActionAsset RuntimeControls => _runtimeControls;
        public InputAction ProximityVoice { get; private set; }
        public InputAction RadioVoice { get; private set; }
        private InputActionMap _playerMap;
        private InputAction pause;
        public bool PauseOpen { get; private set; }

        public void SetPause(bool open)
        {
            if (PauseOpen && !open) _pauseClosedFrame = Time.frameCount;
            PauseOpen = open;
            NotifyCursorLocked();
        }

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
        private int _pauseClosedFrame = -1;

        public bool ModalInputBlocked { get; private set; }
        public bool RevivalInputBlocked { get; private set; }
        public bool AnyModalInputBlocked => ModalInputBlocked || RevivalInputBlocked || PauseOpen;

        public void SetRevivalInputBlocked(bool blocked)
        {
            RevivalInputBlocked = blocked;
            NotifyCursorLocked();
        }

        public void SetModalInputBlocked(bool blocked)
        {
            ModalInputBlocked = blocked;
            NotifyCursorLocked();
        }

        public bool GameplayInputEnabled =>
            !AnyModalInputBlocked &&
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
                ? Vector2.Scale(_look.ReadValue<Vector2>(), new Vector2(1, LocalPlayerSettings.Current.invertY ? -1 : 1))
                    * LocalPlayerSettings.Current.lookSpeed
                : Vector2.zero;

        public bool CrouchHeld =>
            GameplayInputEnabled &&
            _crouch.IsPressed();

        public bool InteractPressed =>
            GameplayInputEnabled &&
            _interactPress.WasPressedThisFrame();

        public bool GeneralInteractPressed =>
            GameplayInputEnabled && _interactHold.WasPressedThisFrame();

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
            // Resume already handled this press before PlayerLook.Update.
            Time.frameCount != _pauseClosedFrame &&
            pause != null && (pause.WasPressedThisFrame() || Keyboard.current?.escapeKey.wasPressedThisFrame == true);

        public string Hint(string action) => _playerMap[action].GetBindingDisplayString(0);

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
            LocalPlayerSettings.Current.Apply(_runtimeControls);

            _playerMap =
                _runtimeControls.FindActionMap("Player", true);

            pause = _playerMap.FindAction("Pause", true);
            ProximityVoice = _playerMap.FindAction("ProximityVoice", true);
            RadioVoice = _playerMap.FindAction("RadioVoice", true);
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
