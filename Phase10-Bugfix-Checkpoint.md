# Phase 10 Bugfix Checkpoint

## BUG-01 — Immediate defeat

The round counted only Dead Field players. The approved Phase 10 rule now ends an active round on the first server round tick with at least one assigned Field and every assigned Field confirmed Downed or Dead. Kam is excluded. The 120-second revival window applies while a Field remains Alive. A missing Field only counts if the server had already recorded that player's death under the existing policy. The existing outcome guard and timeout precedence apply.

Changed `Assets/_Project/Scripts/Network/RoundPreparation.Lifecycle.cs` and `Assets/_Project/Scripts/Network/RoundLobbyView.cs`.

## BUG-02 — Unlock Door

The existing test panel could activate Unlock Door without a physical door target. Task completion could then clear the task and award a point while the Ghost completion callback had no door to restore. The natural disruption path also ignored task activation failure after locking the door. Both paths now register a task only as part of a successful physical lock, with KamTasks retaining the exact door through retries. Successful completion clears the server-owned lock to the closed/unlocked state, then marks the task Inactive and grants its existing one-point reward. Field can open it with E. The exact trigger of the owner's original session was not captured.

Changed `Assets/_Project/Scripts/Kam/KamTasks.cs`, `Assets/_Project/Scripts/Ghost/GhostAbilities.cs`, and `Assets/_Project/Editor/GhostManualTestPanel.cs`.

## BUG-02 follow-up — Unlock Door inactive after Host restart

Reproduced in Gameplay on the previous code. A Phase 2 Ghost locked Study Door and activated Unlock Door. After shutting down and starting Host again in the same Play Mode session, KamTasks reset its task list and lost the target. The in-scene Study Door retained its server lock. The next in-range Ghost check rejected the already locked door before registering it, leaving Unlock Door Inactive. With a fresh door, the same Ghost path locked it, registered it and activated the task in that order.

Changed `Assets/_Project/Scripts/Ghost/GhostDoor.cs` so that a server-side network spawn resets the door to its round-start state. The existing Ghost path still requires a physical lock and stores its exact target before publishing Active.

Targeted Host test **PASS**. The same scene door stayed locked through teardown and reset to open on the next Host startup. The fixture advanced the round to Phase 2, positioned the live Ghost near Study Door and ran the production disruption update. Unlock Door became Active only after Study Door was physically locked and registered. Kam used the book and sent the normal puzzle requests. A wrong key preserved the lock, target and score. A correct input cleared the lock while leaving the door closed, set the task Inactive and awarded one point. A repeated input awarded no extra points. A later Ghost disruption locked Study Door and activated the task again. The fixture controlled puzzle timing. It did not inject a Kam task.

Unity compilation and domain reload succeeded. The Console contained no errors or warnings after the Host test. Unity returned to Edit Mode. Standalone Client replication is pending owner acceptance.

Regression release rebuilds **PASS**. Windows Client and Dedicated Server each produced one successful Windows x64 release build from Gameplay with zero errors and zero warnings. Both are published in the `Phase10_Final_*` directories listed below. The first Client attempt could not overwrite a Burst DLL held open by Windows. A clean staging build succeeded and replaced the whole Client output directory. The superseded output moved to `Builds/Phase10_WindowsClient_Before_Bug02_Recovery`.

## BUG-02 — Door relocks at completion

Reproduced on the previous code with a real Phase 2 Ghost. The server completed Unlock Door, unlocked the closed Study Door and awarded one point. With the Ghost near Study Door and its next lock check due, the same server tick relocked the door and reactivated Unlock Door. The Ghost now restarts its existing 23-second door disruption interval when Kam completes Unlock Door, giving Field time to interact. The affected-door binding and new-Host reset remain in place. The Clone prefab has no physics collider. Host ray probes hit the unlocked Study Door from both sides at standing and crouching heights.

Changed `Assets/_Project/Scripts/Ghost/GhostAbilities.cs`. The standalone results are recorded below.

## BUG-03 — Clone replay stalls and contact attacks

The previous replay waited indefinitely for outstanding NavMesh paths and could stand still in a passage after exhausting its replay samples. Contact could down a player without a warning. Clone replay now detects lack of progress and blocked routes, and moves along a complete path to a clear alternative after about 2 seconds. Failed destinations are skipped during retries. The warning lasts 1.5 seconds and uses a 0.8 m range. The server cancels it if the target moves out of range, loses line of sight or becomes ineligible or protected. Clone identity, item behavior, counts and replay remain in use.

Changed `Assets/_Project/Scripts/Ghost/GhostClone.cs` and the Ghost tuning files below.

## Ghost behavior and tuning

Read the original Ruh V1.1 design in the owner-provided `files.zip`. Phase 1 retains its appearances. From Phase 2 onward, the Ghost uses a 120-degree vision cone and 1.2 m omnidirectional proximity. In Phase 2, it makes one server roll per encounter, with an 85% threatening approach for up to 3 seconds or 15% moving pursuit for up to 5 seconds, followed by disappearance and the existing cooldown. Phase 2 retains the existing throw and disruption paths, without direct contact attacks from the primary Ghost. Phases 3 and 4 use their normal warning and chase. During chase, direct attacks require line of sight and facing within 0.9 m and a separate 0.75-second warning. Phase 4 keeps the first-ritual and 15-minute gates. Settings are in `Assets/_Project/Scripts/Ghost/GhostTuning.cs` and `Assets/_Project/Data/Ghost/GhostTuning.asset`. Ghost behavior is in `Assets/_Project/Scripts/Ghost/GhostBrain.cs`.

### Targeted verification

| Check | Result |
| --- | --- |
| Door lock, failed input, unlock and one point | PASS — the due Ghost check left the door unlocked after success and a later disruption could lock it again |
| Field E, server RPC, leaf collider and NavMesh obstacle | PASS in Host Play Mode with a queued Unity Keyboard E event through the normal player interaction path |
| Clone stalled in Study Door | PASS — after the two-second threshold, replay selected a complete escape path without warping |
| Clone warning and cancellation | PASS — warned at 0.65 m, stayed Alive during warning and cancelled beyond range |
| Phase 1 | PASS — appeared and disappeared without hunting |
| Phase 2 85/15 branches | PASS — deterministic rolls exercised both timed branches. The approach kept its initial destination and the brief pursuit followed the moving target. Neither rerolled or downed by contact |
| Phase 3 and 4 | PASS — detection started warning and chase at each phase's speed. Phase 4 still required ritual one after 15 minutes |
| Proximity, vision and direct attacks | PASS — rear proximity detected the player, the cone excluded a farther rear target and a solid wall blocked detection and cancelled a close attack during its warning |
| Compilation and Console | PASS — Unity scripts compiled and the gameplay test Console had no errors or warnings |

### Standalone verification and final builds

- Standalone open-state replication — **PASS**. A rebuilt Windows Client connected to the isolated Editor Host. It showed Study Door closed after Kam finished Unlock Door and open after Field used the Host gameplay E input path. The server accepted the interaction and the Client showed the open doorway.
- Physical standalone E — **NOT TESTED**. Desktop-generated E produced no interaction RPC, and the separate pocket selection key also did not register as a gameplay action in that session. The owner will verify hardware E on a Field Client.
- Windows Client — **PASS**, zero errors and warnings. `Builds/Phase10_Final_WindowsClient/ThereIsNoGhostHere.exe`
- Dedicated Server — **PASS**, zero errors and warnings. `Builds/Phase10_Final_DedicatedServer/ThereIsNoGhostHere_Server.exe`

Each release target built once after the fixes. The Client built in staging and was moved to the usual output path. The previous output was retained at `Builds/Phase10_WindowsClient_Before_AI_Update` because existing Client processes had used it. Unity returned to Edit Mode and the temporary test Clients were closed.

## Targeted tests

A local Unity Play Mode Host fixture used Gameplay scene objects and injected roster state and minigame timing. This exercised server behavior without standalone Clients.

| Check | Result |
| --- | --- |
| Last Alive Field becomes Downed | PASS — immediate Defeat on the next round tick with the revival timer still above 119 seconds |
| Another Field remains Alive | PASS — Alive + previously confirmed Dead kept the round active |
| Kam does not prevent Defeat | PASS — an assigned Kam was ignored |
| Outcome commits once | PASS — a second tick and a competing timeout could not replace or repeat Defeat |
| Missing Field with unknown state | PASS — missing Field did not count toward defeat |
| Successful door minigame clears the affected lock | PASS — targeted door was closed/unlocked, an Alive Field passed validation and opened it, and a later Ghost disruption locked it again |
| Failed door minigame preserves the lock | PASS — incorrect input restarted the attempt without changing the lock or points |
| Success awards exactly one point | PASS — task became Inactive and duplicate completion awarded no additional point |
| Compilation and Console | PASS — Unity compiled and reloaded the scripts. The Console contained no errors or warnings after the successful fixture run. An initial Host start during the Play Mode transition produced NGO startup errors and succeeded after restarting Play Mode |

## Manual verification

- Defeat replication and live revival flow — **NOT TESTED**. In an active round with Kam and three Field players, down two Fields and confirm the round continues and the medkit window is available. Down the last Alive Field and confirm every Client displays Mission Failed immediately.
- Original run — remote lock replication and physical E input were **NOT TESTED**. Trigger a Ghost lock on Study Door or use the Editor panel's **Activate Unlock Door** with the doorway clear. Miss a minigame input and verify the lock remains and points stay unchanged. Complete the retry and verify the task is Inactive, the score rose by one and Study Door is still closed. On a Field Client, aim at Study Door and press E to open it. Confirm another Client sees it open.
- Full multiplayer and LAN acceptance — owner pending.

## Release builds

| Target | Result | Executable |
| --- | --- | --- |
| Windows Client | PASS — 0 errors, 0 warnings | `Builds/Phase10_Final_WindowsClient/ThereIsNoGhostHere.exe` |
| Dedicated Server | PASS — 0 errors, 0 warnings | `Builds/Phase10_Final_DedicatedServer/ThereIsNoGhostHere_Server.exe` |

Built both Windows x64 release targets once from Gameplay using Unity 6000.3.28f1 and the existing Unity MCP build workflow. Both output directories contain the executable and updated gameplay assembly. The assemblies contain the new defeat reason and omit the Editor-only door test entry point. Unity is in Edit Mode and no game test processes remain.

The previous local MCP port 8080 did not respond. The active Unity MCP connection worked. The previous reports directory was readable and denied writing this checkpoint, so the checkpoint is saved at the project root.

## Next unfinished task

Owner manual acceptance of physical E input from a Field Client and the approved Ghost and Clone balance. The owner already verified BUG-01 and multiplayer defeat synchronization.

