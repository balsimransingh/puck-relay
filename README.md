# Puck Relay

A Puck plugin that can send your game connection through a relay in Toronto. It only lowers ping on some routes, so compare both settings.

Based on the idea of Johndi's Universal Relay Mod.

## Players

1. Subscribe on the Steam Workshop and enable the plugin in Puck's mods menu.
2. Press **F7** and choose a relay or **Direct**. Direct is the default.
3. Join a server. A change applies the next time you join.

While the relay is selected, the relay operator can see your IP address and your game traffic. If the relay can't be reached, you connect directly.

## Relay host

Copy `setup-relay.sh` to the server and run `bash setup-relay.sh`.

- No token: anyone can use it, within limits set at the top of the Python code in the script (40 players, 5 game servers each, 1000 packets a second per connection).
- It only forwards for players who registered, to public addresses on ports 1024 and up.
- The menu is built from `mod/relays.txt` (`name|host|ip`). To add or change a relay, edit it on GitHub. The mod downloads it each time the plugin starts, so no Workshop update is needed. The repo must be public, and `ListUrl` in `mod/RelayPatched.cs` must hold your username (rebuild once after setting it). Each relay needs its own server set up with the script.
- Watch data transfer in the Linode dashboard. To switch the relay off: `systemctl stop puckrelay`
- Logs: `journalctl -u puckrelay`. Update the server with `apt update && apt upgrade`.

## Building

Put `Puck.dll` in `lib/`, install `mono-devel` (Linux or WSL), then run `bash mod/build.sh`.

The build is written to `build/PuckRelay/B1692/`. Puck only shows a mod as supported when this folder matches the game's build number. After a game update, run `GAME_BUILD=1700 bash mod/build.sh` with the new number, or change the default in `mod/build.sh`.

### Building on Windows

No WSL or `lib/Puck.dll` needed. Install the SDK once (`winget install Microsoft.DotNet.SDK.8`), reopen PowerShell, then from the repo folder:

    powershell -ExecutionPolicy Bypass -File mod\build.ps1 -Puck "E:\Steam\steamapps\common\Puck"

Add `-GameBuild 1700` after a game update.
