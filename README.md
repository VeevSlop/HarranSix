# Harran Six

**Everyone needs their own Steam copy of Dying Light and one launcher.** One person starts the game. Up to five friends can join. Only the host changes the settings.

| Are you starting the game? | Did a friend invite you? |
| --- | --- |
| **[Download Host for Windows](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-Host.exe)** | **[Download Join for Windows](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-Join.exe)** |
| Open `Harran-Six-Host.exe` | Open `Harran-Six-Join.exe` |

Open your file from **Downloads**. No ZIP to extract and no files to move. Keep the launcher for next time.

**Before you play** — Start Steam and close Dying Light. You need internet the first time and a save with co-op unlocked. Back up your save or use a test campaign. The launchers are unsigned. If Windows blocks one, stop and leave your protection on.

**Playtest 0.1** supports Dying Light 1.55 on Steam for Windows x64, build 24076292. Six people playing together, internet connections and shared quest progress still need testing.

## Joining a friend

1. Wait for your friend to load their game. Copy the **whole invite** they sent you.
2. Open **Harran-Six-Join.exe**. Click **Paste invite**. Check that the connection matches what your friend sent, then click **Install and launch**.
3. Leave Join open. In Dying Light, load a co-op save and choose **Options → Online → LAN**, even if your friend lives far away.
4. Choose **Quick Match** or **Quick Join**. Stay out of public matchmaking.

## Hosting a game

1. Open **Harran-Six-Host.exe**. If everyone is on the same home network, choose **LAN / virtual LAN**.
2. If anyone is playing from another home, choose **Internet relay** for the whole group. **Use public relay** fills in the address for you. Only use a relay you trust. Its operator can see your invite code and game traffic.
3. Leave the crowd setting at **20**. Click **Copy invite** and send it privately to your friends along with the [guest instructions](https://github.com/VeevSlop/HarranSix/blob/main/JOIN.md).
4. Click **Install and launch**. Leave Host open. Load your campaign. Under **Options → Online**, choose **LAN**, allow human co-op and turn off invasions. Tell your friends when you’re in the game.

## When you finish

Exit the game first and let the launcher finish cleanup. If the game crashes, close it and reopen the same launcher before starting the game normally.

## Need help?

- **Can’t click Install and launch?** The host needs to pick a connection. Guests need to paste an invite. If the game file box is empty, click **Browse** and select `DyingLightGame.exe` in your Steam game folder.
- **Still playing alone?** Everyone needs to finish the first night in **First Assignment** and reach the co-op prompt. Check that the host is in the game, everyone is using **LAN** and the invite is current. Some missions are solo only.
- **Windows blocked the file?** Keep protection on. Stop and ask for help. Keep invites, network addresses, saves and logs private.

## Downloads and checksums

The individual launchers are identical to the ones in the ZIPs, with shorter file names. The ZIPs are still available for copying to a USB drive.

[Launcher checksums](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Launcher-checksums.txt) · [Host and guest ZIP](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-0.1.zip) · [Guest ZIP](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Harran-Six-Guest-0.1.zip) · [ZIP checksums](https://github.com/VeevSlop/HarranSix/releases/download/v0.1.0/Checksums.txt) · [Release notes](https://github.com/VeevSlop/HarranSix/releases/tag/v0.1.0) · [Detailed ZIP instructions](play/Start%20here.txt) · [Test results](docs/TESTING.md)

## What changes

The launchers use [Gyom03’s DLCoop 1.3.10](https://github.com/Gyom03/DLCoop/releases/tag/v1.3.10) for up to six human survivors. Its health and damage adjustments remain active. At the default crowd setting, the host targets 20% more eligible street crowd positions with five survivors and 40% more with six. This applies in selected Slums and Old Town areas. The game decides how many zombies appear. Set the crowd target to zero to turn off the extra crowd scaling.

## How installation works

Each PC needs a launcher because the game loads the co-op component on every player’s machine. This project targets the main campaign executable. Steam’s separate **Custom Game** launch option cannot run this setup by subscription.

On first use the launcher downloads DLCoop directly from its author, verifies its archive and file hashes, checks the installed game build and stages temporary mod files. The host also loads the crowd plugin. Close the game before switching launchers. Existing conflicting files and unsupported game versions stop setup. Diagnostic logs can remain after exit. Keep logs and invites private.

[Build and verification instructions](docs/BUILD.md) · [DLCoop documentation](https://github.com/Gyom03/DLCoop)

Independent community playtest. The downloads contain no game assets, saves or bundled DLCoop distribution.
