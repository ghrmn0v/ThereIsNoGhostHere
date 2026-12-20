# Phase 11B Checkpoint

Phase 10 and 11A remain implemented with consolidated manual acceptance pending. Their gameplay and authority changes are preserved.

## Q17 — Owner-approved round cancellation

A remote Kam disconnect during an active round immediately cancels the round while the authoritative server is still running. The replicated state displays **Round Cancelled — Kam disconnected** and returns remaining players to the lobby after a configurable five seconds. Cancellation has no Victory or Defeat result. It uses the existing gameplay suspension and reset, which stop the clock, AI, pending attacks, revival and Kam/Astral sessions, block gameplay and clear round content. The existing reset increments the round ID and rebuilds the roster and player objects. Committed Victory or Defeat remains in place if Kam leaves afterward.

Changed `Assets/_Project/Scripts/Network/RoundPreparation.cs`, `Assets/_Project/Scripts/Network/RoundPreparation.Lifecycle.cs` and `Assets/_Project/Scripts/Network/RoundLobbyView.cs`.

## Authoritative server loss

The existing connection menu now shows **Connection lost. The server is no longer available.** when an established remote Client session ends unexpectedly. Intentional disconnects return to the menu without a connection-lost message. The existing Dedicated Server startup, connection approval, scene management and transport settings are in use.

Changed `Assets/_Project/Scripts/Network/NetworkBootstrapUI.cs` and the disconnect entry point in `Assets/_Project/Scripts/Network/RoundLobbyView.cs`.

## Verification

| Targeted check | Result |
| --- | --- |
| Remote Kam leaves during active gameplay | **PASS**. NGO despawned a connected remote Kam and the Editor Host entered Cancelled. The probe used the previous standalone only to connect. |
| Distinct outcome and notice | **PASS on Host state**. Cancellation set neither Victory nor Defeat, scheduled a five-second notice and kept the original deadline when the departure callback was repeated. |
| Gameplay and reset | **PASS**. Clock, AI navigation and gameplay requests stopped. The existing reset cleared round content, door lock, Kam tasks and points, respawned remaining players and published a new round ID. A subsequent two-player development round initialized through role selection and preparation. |
| Field departures and committed outcomes | **PASS**. A departing Field counted as dead. Play continued with an Alive Field. Kam leaving after Victory or Defeat preserved the committed result. |
| Stale cancelled-round request | **PASS**. Rejected after reset, while the same current-round input was accepted. |
| Unity compilation and Console | **PASS**. The targeted Host run had zero Console errors or warnings. |
| Notice on a remaining standalone Client | **PASS**. Matching release Client showed the cancellation notice and returned to the lobby. |

## Release builds

| Target | Result | Executable |
| --- | --- | --- |
| Windows Client | **PASS**, 0 errors, 1 build warning | `Builds/Phase11_Final_WindowsClient/ThereIsNoGhostHere.exe` |
| Dedicated Server | **PASS**, 0 errors, 0 warnings | `Builds/Phase11_Final_DedicatedServer/ThereIsNoGhostHere_Server.exe` |

Built each Windows x64 release target once. The Phase 10 build folders were retained.

## Dedicated Server smoke test

The release server started on UDP 7777. The initial restricted launch listened but the desktop Client timed out before the server logged a connection. The test was retried once with the server launched in the desktop Windows environment. The release Client connected and displayed the synchronized Gameplay lobby. Server log recorded client 1, total 1. The matching Client log recorded client 1 as its local player. No transport, firewall, or scene configuration was changed.

The standalone release Client displayed the cancellation notice and countdown, then returned to the live lobby. The observer check used the Editor Host's existing disconnect handler with a fixture roster. A separate NGO test used an actual connected Kam departure.

Stopping the Dedicated Server returned the release Client to the connection menu with the expected connection-lost message. The smoke test also caught a stale lobby frame behind the menu after the player camera despawned. The connection menu now clears that frame.  
## 2026-12-15 — Connection menu verification

- **PASS** — The existing Windows Client Assembly-CSharp.dll contains the full-screen opaque GUI.DrawTexture call before GUILayout.BeginArea in NetworkBootstrapUI.OnGUI. The compiled Editor method contains the same draw sequence. Both release builds were retained. This client-only correction required no server change.
- **PASS** — Editor Play Mode with connectedAsClient set for the test and OnClientStopped(false) invoked. The 1320 × 832 Game view showed the complete connection-lost message and menu over a uniform dark background. Evidence is saved in the Codex workspace at outputs/Phase11B-ConnectionLost.png.
- **PASS** — Script compilation completed, scriptCompilationFailed=False, Console showed zero errors and warnings. Gameplay returned to clean Edit Mode. No source, scene or prefab edits in this verification.
- **NOT TESTED** — A fresh live server-loss transition in the corrected standalone Client and extensive manual multiplayer acceptance. The earlier smoke test above covers the original live disconnect.
