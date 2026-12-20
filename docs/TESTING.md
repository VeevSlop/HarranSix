# What has been tested

**0.1 is a playtest.** The actual campaign test had one human player. No other player joined during that test.

| Check | Observed result |
| --- | --- |
| Game startup | The host and guest launchers started separately. The initial lobby reported six survivor slots plus a Night Hunter slot. |
| Slums campaign | The campaign loaded into a solo session. The lobby count alone did not establish that guests could join. |
| Crowd scaling | A separate test build simulated 4 → 5 → 6 → 4 survivors using real Slums placement checks. Eight zone changes were restored. We did not count additional zombies. The release contains no simulated players. |
| Local relay | One real adapter exchanged 42 loopback round trips with simulated peers, including a disconnect and rejoin. This did not establish internet connectivity. |
| Launcher and recovery | Tests covered invite handling, file verification, interrupted installations, existing mods, recovery and both launcher roles. |
| Map selection | Local parsing identified 164 eligible Slums markers and 217 in Old Town. Live Old Town play remains unverified. |

## First group test

Use backed-up saves with co-op unlocked. Try joining in stages from four to six people. Confirm that everyone can see the group, fight the same enemies, revive players five and six, turn in a quest and travel together. Drop to four, check that the host's crowd target returns to baseline and rejoin. Stop if enemies or quest progress disagree across PCs.

The relay count includes connected PCs even at the menu. Confirm the human roster in the game. Some AI and HUD behavior may still assume fewer players.

For a bug report, include the game build, map, number of humans and the action that failed. Omit names, invites, network addresses, saves and raw logs.
