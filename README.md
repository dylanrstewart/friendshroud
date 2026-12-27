# friendshroud

Server-only Kiln mod **Solo Penalty** (`solo-penalty`) for an Enshrouded dedicated server. It watches how many players are in game. While the count is solo (`1 .. MinPlayers-1`), it raises enemy/boss combat factors and lowers loot and XP factors through `Kiln.Settings`. When a group is online, or the server is empty, it puts the captured baseline back.

Vanilla clients can join (`side: server`, `clients: none`). The mod never calls `Settings.Save()`, so penalty values are not written into `enshrouded_server.json`.

## Requirements

- .NET 10 SDK
- Kiln **0.2.0-dev.33.36** packages (not on nuget.org)

## Restore Kiln packages

The packages stay out of git. From the repo root:

```bash
./scripts/restore-kiln-feed.sh
```

That fills `.kiln-feed/` with `Kiln.Sdk`, `Kiln.Api`, `Kiln.Templates`, and `Kiln.TestKit`. `nuget.config` points `Kiln.*` at that folder.

## Build, test, pack

```bash
dotnet build SoloPenalty/SoloPenalty.csproj -c Release
dotnet test SoloPenalty.Tests/SoloPenalty.Tests.csproj -c Release
dotnet build SoloPenalty/SoloPenalty.csproj -c Release -t:KilnPack
```

The Release output folder is the mod folder (`SoloPenalty.dll` + generated `kiln.mod.json`). `KilnPack` writes `solo-penalty-0.1.0.kiln` next to that output.

Offline tests cover the state machine, multiplier math, journal restore, and chat notices. `kiln.settings` has no TestKit fake, so real setting changes need a live server.

## Install on a server

Copy the Release output folder to `<server>/kiln/mods/solo-penalty/`, or drop `solo-penalty-0.1.0.kiln` into `<server>/kiln/mods/`. Kiln writes `kiln/config/solo-penalty.json` on first load.

Hot reload after replacing files:

```bash
echo "reload solo-penalty" > <server>/kiln/control/reload-solo-penalty.cmd
```

Or rebuild with `dotnet build SoloPenalty/SoloPenalty.csproj -t:KilnDeploy -p:KilnServer=<server folder> -p:KilnReload=true`.

`/solopenalty` (admin) reports state, player count, and the current managed setting values.

## Config

Defaults live in `kiln/config/solo-penalty.json` (JSONC). Multipliers are relative to the world's current values: `new = baseline * multiplier`.

## Live checks still needed

Kill XP may ignore `experienceCombatFactor`. Loot sources (corpse bags, chests, harvested/mined/chopped resources) may not all follow `resourceDropStackAmountFactor`. Those checks need the live dedicated server.
