
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using static ThereIsNoGhostHere.Networking.MenuStyle;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ThereIsNoGhostHere.Networking
{
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class NetworkBootstrapUI : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        [SerializeField] private string gameTitle = "THERE IS NO GHOST HERE";
        [SerializeField] private Texture2D menuArtwork;
        internal Texture2D Artwork => menuArtwork;
        private enum Page { Main, Connect, Settings, ConfirmLeave }
        private Page page;
        private MenuStyle menu;
        private ClientPresentation presentation;
        private SettingsView settings;

        private void Start()
        {
            if (Application.isBatchMode) return;
            presentation = new ClientPresentation();
            presentation.Initialize();
        }
        private string portText;
        private PlayerInputReader pausedInput;
        private NetworkManager manager;
        private bool connectedAsClient;
        private bool disconnectRequested;
        private string connectionMessage;

        private void Awake()
        {
            portText = port.ToString();
            if (!Application.isBatchMode && menuArtwork == null)
                menuArtwork = Resources.Load<Texture2D>("MenuHouse");
            manager = GetComponent<NetworkManager>();
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientStopped += OnClientStopped;
        }

        private void OnDestroy()
        {
            if (manager == null) return;
            CloseSettings();
            presentation?.Dispose();
            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientStopped -= OnClientStopped;
        }

        private void OnClientConnected(ulong id)
        {
            if (!manager.IsServer && id == manager.LocalClientId)
                connectedAsClient = true;
        }

        private void OnClientStopped(bool wasHost)
        {
            ClosePause(false);
            page = Page.Main;
            if (!wasHost && !disconnectRequested)
            {
                connectionMessage = connectedAsClient
                    ? "Connection lost. The server is no longer available."
                    : "Could not connect to the server.";
                Debug.Log($"[Client] {connectionMessage}");
            }
            connectedAsClient = false;
            disconnectRequested = false;
            ReleaseCursor();
        }

        private void ClearConnectionMessage()
        {
            connectionMessage = null;
            connectedAsClient = false;
            disconnectRequested = false;
        }

        internal void Disconnect()
        {
            ClosePause(false);
            page = Page.Main;
            connectionMessage = null;
            disconnectRequested = true;
            manager.Shutdown();
            ReleaseCursor();
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public bool ContainsScreenPoint(Vector2 point) => pausedInput != null || !manager.IsListening;

        private void Update()
        {
            if (Application.isBatchMode) return;
            if (settings != null)
            {
                if (pausedInput != null && (!manager.IsClient || RoundPreparation.GameplayBlocked))
                    ClosePause(false);
                else if (settings.Tick()) CloseSettings();
                return;
            }
            if (!manager.IsClient || RoundPreparation.GameplayBlocked)
            {
                if (pausedInput != null) ClosePause(false);
                return;
            }
            var player = manager.LocalClient?.PlayerObject;
            if (player == null) return;
            presentation.UpdateCamera(player.gameObject);
            var input = player.GetComponent<PlayerInputReader>();
            if (!input.CursorUnlockPressed || input.ModalInputBlocked || input.RevivalInputBlocked ||
                player.GetComponent<BookReadingSession>().IsModalActive || player.GetComponent<MedkitRevival>().IsReviving)
                return;
            if (pausedInput == null) OpenPause(input);
            else if (page != Page.Main) page = Page.Main;
            else ClosePause(true);
        }

        private void OpenPause(PlayerInputReader input)
        {
            page = Page.Main;
            pausedInput = input;
            input.SetPause(true);
            ReleaseCursor();
        }

        private void ClosePause(bool resume)
        {
            CloseSettings();
            page = Page.Main;
            if (pausedInput == null) return;
            pausedInput.SetPause(false);
            if (resume && !RoundPreparation.GameplayBlocked)
                pausedInput.GetComponent<PlayerLook>().SetModalCursor(pausedInput.AnyModalInputBlocked);
            pausedInput = null;
        }

        private void LateUpdate()
        {
            if (pausedInput != null) ReleaseCursor();
        }

        private void OnGUI()
        {
            if (Application.isBatchMode || manager == null) return;
            bool paused = pausedInput != null && !RoundPreparation.GameplayBlocked;
            if (manager.IsListening && !paused && (manager.IsServer ||
                (manager.IsConnectedClient && RoundPreparation.Current != null && RoundPreparation.Current.IsSpawned)))
                return;

            GUI.depth = -100;
            menu ??= new MenuStyle();
            menu.Begin((paused ? "pause" : "home") + page, menuArtwork, paused);
            if (!paused && manager.IsListening)
            {
                menu.Heading("Connecting", address + ":" + port);
                if (menu.Button(310, "Cancel")) Disconnect();
            }
            else if (page == Page.Settings) { if (settings.Draw(menu)) CloseSettings(); }
            else if (paused) DrawPause();
            else if (page == Page.Connect) DrawConnection();
            else
            {
                Fill(new Rect(106, 158, 54, 3), Accent);
                menu.Label(102, 181, gameTitle, 48, Paper, true);
                menu.Label(106, 270, connectionMessage ?? "", 18, Paper);
                if (menu.Button(350, "Play")) page = Page.Connect;
                if (menu.Button(408, "Settings")) OpenSettings();
                if (menu.Button(466, "Quit")) Application.Quit();
            }
            menu.End();
        }

        private void OpenSettings()
        {
            var template = manager.NetworkConfig.PlayerPrefab.GetComponent<PlayerInputReader>().Template;
            settings = new SettingsView(presentation, template, pausedInput);
            page = Page.Settings;
        }

        private void CloseSettings()
        {
            settings?.Dispose();
            settings = null;
            page = Page.Main;
        }

        private void DrawPause()
        {
            if (page == Page.ConfirmLeave)
            {
                menu.Heading("Leave game?", manager.IsHost ?
                    "Leaving will end the session for everyone." : "You will disconnect and return to the main menu.");
                if (menu.Button(310, "Stay")) page = Page.Main;
                if (menu.Button(368, "Leave Game")) Disconnect();
                return;
            }
            menu.Heading("Game menu", "The round continues while this menu is open.");
            if (menu.Button(290, "Resume")) ClosePause(true);
            if (menu.Button(348, "Settings")) OpenSettings();
            if (menu.Button(406, "Leave Game")) page = Page.ConfirmLeave;
        }

        private void DrawConnection()
        {
            menu.Heading("Play", "Host a game or join a local network server.");
            menu.Label(104, 260, "Server address", 17, Muted);
            menu.Label(436, 260, "Port", 17, Muted);
            address = menu.Field(104, 294, 312, address, 45);
            portText = menu.Field(436, 294, 110, portText, 5);
            menu.Label(105, 357, connectionMessage ?? "", 17, Paper);
            if (menu.Button(415, "Host Game")) Connect(true);
            if (menu.Button(471, "Join Game")) Connect(false);
            if (menu.Button(527, "Back"))
            {
                connectionMessage = null;
                page = Page.Main;
            }
        }

        private void Connect(bool host)
        {
            if (manager.IsListening || manager.ShutdownInProgress) return;
            if (!ushort.TryParse(portText, out var value) || value == 0)
            {
                connectionMessage = "Enter a port from 1 to 65535.";
                return;
            }
            if (!host && !System.Net.IPAddress.TryParse(address.Trim(), out _))
            {
                connectionMessage = "Enter a valid server IP address.";
                return;
            }
            ClearConnectionMessage();
            port = value;
            if (host) ConfigureServer(manager);
            else ConfigureClient(manager);
            if (!(host ? manager.StartHost() : manager.StartClient()))
                connectionMessage = "Connection could not start. Check the address and port.";
        }

        private void ConfigureServer(NetworkManager nm)
        {
            var transport = nm.GetComponent<UnityTransport>();

            transport.SetConnectionData(
                "127.0.0.1",
                port,
                "0.0.0.0"
            );
        }

        private void ConfigureClient(NetworkManager nm)
        {
            var transport = nm.GetComponent<UnityTransport>();

            transport.SetConnectionData(
                address.Trim(),
                port
            );
        }
    }
}
