using ThereIsNoGhostHere.Player;
using ThereIsNoGhostHere.Kam;
using Unity.Netcode;
using UnityEngine;
using static ThereIsNoGhostHere.Networking.MenuStyle;

namespace ThereIsNoGhostHere.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoundPreparation))]
    public sealed class RoundLobbyView : MonoBehaviour
    {
        private RoundPreparation preparation;
        private MenuStyle menu;
        private NetworkBootstrapUI bootstrap;
        private GUIStyle participantLabel;

        private void Awake()
        {
            preparation = GetComponent<RoundPreparation>();
            bootstrap = NetworkManager.Singleton != null ? NetworkManager.Singleton.GetComponent<NetworkBootstrapUI>() : null;
        }

        private void LateUpdate()
        {
            if (!preparation.IsClient || !RoundPreparation.GameplayBlocked) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            if (Application.isBatchMode || !preparation.IsSpawned || !preparation.IsClient) return;
            if (bootstrap == null) bootstrap = NetworkManager.Singleton.GetComponent<NetworkBootstrapUI>();
            if (!RoundPreparation.GameplayBlocked)
            {
                participantLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 16 };
                DrawProgress();
                return;
            }
            GUI.depth = -10;
            menu ??= new MenuStyle();
            menu.Begin(preparation.Stage.ToString(), bootstrap.Artwork, false);
            if (preparation.Stage == PreparationStage.Cancelled)
                menu.Heading("Round Cancelled", $"Kam disconnected. Returning to lobby in {Mathf.CeilToInt((float)preparation.CancellationSecondsRemaining)}");
            else if (preparation.HasOutcome) DrawOutcome();
            else DrawRoster();
            menu.End();
        }

        private void DrawRoster()
        {
            int count = preparation.ParticipantCount;
            ulong id = NetworkManager.Singleton.LocalClientId;
            bool leader = preparation.Leader == id;
            bool choosing = preparation.Stage == PreparationStage.RoleSelection;
            string status = preparation.Stage switch
            {
                PreparationStage.WaitingForPlayers => count < preparation.MinimumPlayers ?
                    "Waiting for players" : leader ? "Everyone is connected" : "Waiting for the leader",
                PreparationStage.RoleSelection => "Choose your preferred role",
                PreparationStage.Countdown => $"Starting in {Mathf.CeilToInt((float)preparation.SecondsRemaining)}",
                _ => "Preparing the yard"
            };
            menu.Heading(choosing ? "Role selection" : "Lobby", $"Connected   /   {count} of 4      ·      {status}");
            PlayerRole choice = PlayerRole.Unassigned;
            for (int i = 0; i < 4; i++)
            {
                float y = 247 + i * 48;
                Fill(new Rect(104, y, 560, 1), new Color(1, 1, 1, .17f));
                if (i >= count)
                {
                    menu.Label(108, y + 10, "Open slot", 18, Muted);
                    continue;
                }
                var person = preparation.ParticipantAt(i);
                bool local = person.ClientId == id;
                if (local) choice = person.Preference;
                string name = $"Player {person.ClientId}" + (local ? "  (you)" : "");
                menu.Label(108, y + 9, name, 20, Paper);
                if (person.ClientId == preparation.Leader) menu.Label(325, y + 11, "LEADER", 16, Accent, true);
                var role = person.Role == PlayerRole.Unassigned ? person.Preference : person.Role;
                menu.Label(476, y + 10, role == PlayerRole.Unassigned ? "Undecided" : role.ToString(), 18, Muted);
            }

            if (preparation.Stage == PreparationStage.WaitingForPlayers && leader &&
                count >= preparation.MinimumPlayers && menu.Button(462, "Start Game"))
                preparation.RequestStart();
            if (choosing)
            {
                if (menu.Button(455, choice == PlayerRole.Kam ? "Kam  (selected)" : "Kam", 104, 230))
                    preparation.RequestRole(PlayerRole.Kam);
                if (menu.Button(455, choice == PlayerRole.Field ? "Field  (selected)" : "Field", 350, 230))
                    preparation.RequestRole(PlayerRole.Field);
                if (leader && menu.Button(511, "Confirm Roles")) preparation.RequestFinalize();
            }
            if (menu.Button(575, "Leave Lobby")) bootstrap.Disconnect();
        }

        private void DrawOutcome()
        {
            bool victory = preparation.Stage == PreparationStage.Victory;
            bool expired = preparation.Defeat == DefeatReason.TimeExpired;
            menu.Heading(victory ? "VICTORY" : expired ? "TIME EXPIRED" : "MISSION FAILED",
                victory ? "Both rituals completed." : expired ? "The Devil has arrived." : "No Field players remain alive.");
            if (preparation.Leader == NetworkManager.Singleton.LocalClientId && menu.Button(310, "Return to Lobby"))
                preparation.RequestReturnToLobby();
            if (menu.Button(370, "Main Menu")) bootstrap.Disconnect();
        }

        private void DrawProgress()
        {
            var player = NetworkManager.Singleton.LocalClient?.PlayerObject;
            if (player == null || !player.GetComponent<PlayerStateController>().IsAlive ||
                player.GetComponent<BookReadingSession>().IsModalActive || player.GetComponent<MedkitRevival>().IsReviving)
                return;
            GUI.Label(new Rect(Screen.width - 154, 18, 136, 27), $"Rituals  {preparation.RitualProgress}/2", participantLabel);
        }

    }
}
