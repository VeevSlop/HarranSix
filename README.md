# Harran Six

An experimental six-survivor campaign launcher for **Dying Light 1.55 on Steam, Windows x64, build 24076292**. One host controls street crowd scaling. Up to five guests use a smaller launcher.

**Playtest 0.1** · Six simultaneous human players, online relay availability, quest progression and enemy sync across PCs still need testing. Back up your saves or use a test campaign. Use private LAN sessions only. Keep public matchmaking and invasions off.

## Downloads

| Who | File | Open after extracting |
| --- | --- | --- |
| Host | [Host and guest ZIP](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-0.1.zip) | `Harran Six - Host.exe` |
| Guest | [Guest-only ZIP](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-Guest-0.1.zip) | `Harran Six - Join.exe` |

[Release notes](https://github.com/VeevSlop/HarranSix/releases/tag/v0.1.0) · [SHA-256 checksums](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Checksums.txt) · [Detailed instructions](play/Start%20here.txt) · [Test results](docs/TESTING.md)

## Start a private session

1. **Everyone** needs a compatible Steam copy with campaign co-op unlocked. Start Steam, close the game and extract your ZIP to a separate folder. The launchers are unsigned. Keep your security protections enabled.
2. **Host** — Choose **LAN / virtual LAN** for a trusted shared network, or **Internet relay** for a mixed group. Set the crowd target and use **Copy invite**. Send the invite privately. A relay operator can see session codes and game traffic. Only use a relay you trust.
3. **Host** — Choose **Install and launch**. Load your campaign and check **Options → Online**. Select **LAN**, allow human co-op and turn off invasions. Wait until you are in the world before guests join.
4. **Guests** — Paste the host’s invite, check the destination and choose **Install and launch**. Select **LAN** in the game, even over a relay. Use **Quick Match** or **Quick Join**. Everyone should keep their launcher open.
5. **Finish** — Exit the game normally and wait for the launcher to finish cleanup. After a crash, reopen the same launcher with the game closed to recover before returning to normal Steam play.

If a session stays solo, check that everyone has reached the co-op unlock in First Assignment. Some missions force solo play. Relay connections can include players still in menus.

## What changes

The launchers use [Gyom03’s DLCoop 1.3.10](https://github.com/Gyom03/DLCoop/releases/tag/v1.3.10) for up to six human survivors. Its health and damage adjustments remain active. At the default crowd setting, the host targets 20% more eligible street crowd positions with five survivors and 40% more with six. This applies in selected Slums and Old Town areas. The game decides how many zombies appear. Set the crowd target to zero to turn off the extra crowd scaling.

## How installation works

Each PC needs a launcher because the game loads the co-op component on every player’s machine. This project targets the main campaign executable. Steam’s separate **Custom Game** launch option cannot run this setup by subscription.

On first use the launcher downloads DLCoop directly from its author, verifies its archive and file hashes, checks the installed game build and stages temporary mod files. The host also loads the crowd plugin. Close the game before switching launchers. Existing conflicting files and unsupported game versions stop setup. Diagnostic logs can remain after exit. Keep logs and invites private.

[Build and verification instructions](docs/BUILD.md) · [DLCoop documentation](https://github.com/Gyom03/DLCoop)

Independent community playtest. The downloads contain no game assets, saves or bundled DLCoop distribution.
