using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using ThereIsNoGhostHere.Ghosts;
using ThereIsNoGhostHere.Player;
using ThereIsNoGhostHere.Networking;
using ThereIsNoGhostHere.Kam;

public class GhostManualTestPanel : EditorWindow
{
    private int partySize = 1;
    private string status = "Ready";
    private Vector2 scroll;

    [MenuItem("Ghost/Manual Test Panel")]
    public static void Open()
    {
        GetWindow<GhostManualTestPanel>("Ghost Test");
    }

    private void OnInspectorUpdate()
    {
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField(
            "GHOST MANUAL TEST PANEL",
            EditorStyles.boldLabel);

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Start Play Mode and Host first.",
                MessageType.Info);
            return;
        }

        var manager = NetworkManager.Singleton;

        if (manager == null || !manager.IsServer)
        {
            EditorGUILayout.HelpBox(
                "Host is required.",
                MessageType.Warning);
            return;
        }

        var round = FindFirstObjectByType<RoundPreparation>();
        var tasks = FindFirstObjectByType<KamTasks>();
        var ghost = FindFirstObjectByType<GhostAbilities>();

        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField(
            "LOBBY", EditorStyles.boldLabel);

        partySize = EditorGUILayout.IntSlider(
            "Required Players", partySize, 1, 4);

        if (round != null)
        {
            if (GUILayout.Button("Apply Player Limit"))
                SetStatus(round.TryAllowReducedParty(partySize));

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(
                "ROUND CLOCK", EditorStyles.boldLabel);

            double seconds = round.DebugRemainingSeconds;

            EditorGUILayout.LabelField(
                "Remaining",
                $"{(int)(seconds / 60):00}:{(int)(seconds % 60):00}");

            if (GUILayout.Button("+ 1 Minute"))
                SetStatus(round.TryDebugAdvanceRound(60d));

            if (GUILayout.Button("+ 5 Minutes"))
                SetStatus(round.TryDebugAdvanceRound(300d));

            if (GUILayout.Button("+ 10 Minutes"))
                SetStatus(round.TryDebugAdvanceRound(600d));

            if (GUILayout.Button("Expire Round"))
                SetStatus(round.TryDebugAdvanceRound(1200d));
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField(
            "KAM TASKS", EditorStyles.boldLabel);

        if (tasks != null && tasks.IsSpawned)
        {
            EditorGUILayout.LabelField(
                "Points", tasks.Points.ToString());

            EditorGUILayout.LabelField(
                "Difficulty Tier", tasks.DifficultyTier.ToString());

            DrawTaskState(tasks, KamTaskType.RestoreLights);
            DrawTaskState(tasks, KamTaskType.UnlockDoor);
            DrawTaskState(tasks, KamTaskType.RemoveRadioStatic);

            if (GUILayout.Button("Activate Restore Lights"))
                SetStatus(tasks.ReportPowerOutage());

            if (GUILayout.Button("Activate Unlock Door"))
                SetStatus(ghost != null && ghost.TryDebugLockDoor());

            if (GUILayout.Button("Activate Radio Static"))
                SetStatus(tasks.ReportRadioInterference());

            if (GUILayout.Button("Activate All Tasks"))
            {
                bool a = tasks.ReportPowerOutage();
                bool b = ghost != null && ghost.TryDebugLockDoor();
                bool c = tasks.ReportRadioInterference();

                status = $"Lights: {a} | Door: {b} | Radio: {c}";
            }
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField(
            "PLAYER ROLES", EditorStyles.boldLabel);

        foreach (var client in manager.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            var role = client.PlayerObject
                .GetComponent<PlayerRoleController>();

            if (role == null)
                continue;

            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.LabelField(
                $"Player {client.ClientId} - {role.CurrentRole}");

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Kam"))
                SetStatus(role.TrySetRole(PlayerRole.Kam));

            if (GUILayout.Button("Field"))
                SetStatus(role.TrySetRole(PlayerRole.Field));

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.HelpBox(status, MessageType.Info);

        EditorGUILayout.EndScrollView();
    }

    private void DrawTaskState(KamTasks tasks, KamTaskType task)
    {
        EditorGUILayout.LabelField(
            task.ToString(),
            tasks.GetState(task).ToString());
    }

    private void SetStatus(bool result)
    {
        status = result ? "SUCCESS" : "REJECTED";
    }
}
