# Phase 11A Checkpoint

Phase 10 remains **IMPLEMENTED — MANUAL ACCEPTANCE PENDING**. Its owner-approved immediate defeat rule and Phase 10 fixes remain in place.

## Field disconnect and round lifecycle

GDD v4 §11 and the Implementation Handbook §§3 and 12 specify that a disconnected Field counts as dead. The server now records an active-round disconnect against the assigned Field's roster entry after NGO despawns the player. The existing round tick uses that confirmed death and retains its existing timeout precedence and single-outcome guard. A missing player without a disconnect or a confirmed death still follows the existing rule. Lobby and countdown disconnect behavior remains in use. A disconnect during content preparation or while waiting for first house entry resets the unstarted round through the existing return-to-lobby path. A disconnect after Victory or Defeat leaves the outcome and roster intact and updates the leader.

Changed `Assets/_Project/Scripts/Network/RoundPreparation.cs`. Existing player pre-despawn hooks recover carried items and cancel both ends of revival. AI eligibility and spectator selection already exclude despawned targets.

## Q17 — Kam disconnect

GDD v4 §§11 and 17.1 say the book becomes unreadable and leave the round response open. The Implementation Handbook §7 lists Q-17 as unresolved. Player V2.1 §6 recommends ending the demo game as an open-question proposal and separately suggests fallback tools. The owner needs to decide whether an active round continues or ends when Kam disconnects, the player-facing result and lobby flow if it ends, and whether any fallback is approved. No new Kam-specific gameplay behavior was added.

## Server authority

The player-owned gameplay RPCs relied on ownership and the player NetworkObject lifetime. Unlike the scene lobby RPCs, they had no round ID, and this project enables delayed NetworkObject ID reuse. Movement, interaction, pocket selection and throws, Sacred Milk use, revival, Kam puzzle and book actions, and Astral requests now carry the current round ID. The server rejects a mismatched ID or blocked gameplay alongside the existing ownership, role, state, geometry and attempt validation. Pocket throws also require the index selected on the server, matching the existing lighter-selection rule. Book pre-despawn now closes active book, task and Astral sessions using the existing cleanup. Revival now rechecks whether gameplay is blocked before advancing or completing.

Reviewed server-owned role/state transitions, item pickup and ritual placement, Kam points and task reservation, Astral cost and restrictions, ritual results, Ghost and Clone attacks, and round outcomes. Existing authority and gameplay rules remain in those paths.

Changed `Assets/_Project/Scripts/Player/PlayerMovement.cs`, `Assets/_Project/Scripts/Player/PlayerInteractor.cs`, `Assets/_Project/Scripts/Items/PlayerItemStorage.cs`, `Assets/_Project/Scripts/Player/MedkitRevival.cs`, `Assets/_Project/Scripts/Kam/BookReadingSession.cs`, `Assets/_Project/Scripts/Kam/AstralSession.cs` and the round request guard in `Assets/_Project/Scripts/Network/RoundPreparation.cs`.

## Targeted technical results

| Check | Result |
| --- | --- |
| Field disconnect, recovery and defeat | **PASS**. The Phase 10 standalone was used only to establish the connection. On the Phase 11A Editor Host, a connected Field with a Medkit and flashlight started reviving the Downed Host Field. NGO disconnected and despawned the reviver. Both items returned to the world, incoming revival cleared without consuming the Medkit, the assigned Field counted as dead, and the existing defeat rule ended the round. |
| Remaining Alive Field | **PASS**. The server fixture recorded a departing assigned Field and kept the round active while another Field remained Alive. |
| Countdown, pre-entry and return to lobby | **PASS**. Countdown cancellation and pre-entry reset returned to a live roster with a new round ID. The surviving Host returned from Defeat to a fresh player object. |
| Stale and current owner requests | **PASS**. Previous-round movement and pocket-selection intents made no server changes. Current-round requests passed the existing validation. |
| Pocket throw selection | **PASS**. The server rejected a throw from an unselected pocket and accepted the selected flashlight throw from clear space. The first selected throw at the fixture spawn did not release the item. |
| Repeated Host start | **PASS**. The new session returned to Waiting for Players with normal capacity, a fresh roster and no previous outcome. |
| Unity compilation and Console | **PASS**. Unity compiled and reloaded the scripts, and the targeted test Console had no errors or warnings. |
| Current-build remote RPCs and multi-Client behavior | **NOT TESTED**. The compatible Phase 11A standalone was not built for this checkpoint. |

Unity returned to Edit Mode and the temporary disconnect probe was closed. No release builds were made.

## Remaining acceptance and next checkpoint

- Use matching Phase 11A builds to verify Field disconnects before entry, during play and after outcome, including both ends of revival, item recovery, survivor spectator switching, AI target changes and defeat replication.
- Verify the changed gameplay requests from a standalone Client and repeat Host sessions through the normal UI.
- Resolve Q17 before implementing a Kam-specific outcome or fallback. Next checkpoint should capture the approved policy and its targeted verification. Extensive Phase 10 acceptance remains deferred.

