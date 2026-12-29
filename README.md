# friendshroud

Server-only [Kiln](https://github.com/frostdev-ops/kiln) mod **Solo Penalty** (`solo-penalty`) for an Enshrouded dedicated server.

## About

Solo Penalty watches how many players are in game. The solo penalty applies only when exactly 1 player is online **and** that player is the highest level recorded on the server. While that is true, it raises enemy combat factors and lowers loot and XP factors through `Kiln.Settings`. Bosses deal 2x damage and have 4x health from the captured baseline, and `shroudTimeFactor` is capped so the flame-base Shroud timer is at most 1 minute. If the solo player is below the highest recorded level, the solo penalty stays off and the normal enemy, loot, XP, boss, and shroud settings are restored. A player exactly 1 level behind is below the highest, so they get neither catch-up XP nor the solo penalty. At 2 or more players, boss health returns to the baseline and bosses deal more damage from that baseline: `min(cap, 1 + step * (playerCount - 1))` with defaults `step = 0.15` and `cap = 2.0`. The solo boss multipliers and the group scale never stack. At 0 players, and at 2 or more players, `shroudTimeFactor` goes back to the captured baseline. At 0 players every other managed setting also goes back to the baseline.

A player more than 1 level behind the highest level this mod has recorded gets double XP. Quest XP is not doubled. The extra amount is granted with `Progression.AddExperience` (`sendEvent: false`). Catch-up does not raise the world XP factors. A lagging solo player is not under the solo XP cut, so catch-up doubles the normal rate. In a group, a lagging player also gets double the normal rate. Seen levels and the highest level are saved in `kiln/data/solo-penalty/catch-up-levels.json`, so logoff does not reset them. If that file has no higher level yet, the highest recorded level starts at 6. A solo player at level 6 then gets the solo penalty. A player more than 1 level below 6 gets catch-up XP. Once a player above 6 is seen, the saved highest level rises and does not fall back to 6. A player who has never been online since recording started is unknown until they join. On login, a lagging player is told they are receiving catch-up XP. When they catch up, they are told they are no longer receiving it. There is no notice on each XP grant.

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

The Release output folder is the mod folder (`SoloPenalty.dll` + generated `kiln.mod.json`). `KilnPack` writes `solo-penalty-0.7.0.kiln` next to that output.

Offline tests cover the state machine, multiplier math, journal restore, the highest-level solo rule, catch-up level records, quest skip, catch-up notices, and chat notices. `kiln.settings` and `kiln.progression` have no TestKit fake, so real setting changes and live XP grants need a live server.

## Install on a server

Copy the Release output folder to `<server>/kiln/mods/solo-penalty/`, or drop `solo-penalty-0.7.0.kiln` into `<server>/kiln/mods/`. Kiln writes `kiln/config/solo-penalty.json` on first load. An existing `solo-penalty.json` keeps the values already in that file, including the old 1.5 boss multipliers.

Hot reload after replacing files:

```bash
echo "reload solo-penalty" > <server>/kiln/control/reload-solo-penalty.cmd
```

Or rebuild with `dotnet build SoloPenalty/SoloPenalty.csproj -t:KilnDeploy -p:KilnServer=<server folder> -p:KilnReload=true`.

`/solopenalty` (admin) reports state, player count, and the current managed setting values.

## Config

Defaults live in `kiln/config/solo-penalty.json` (JSONC). Multipliers are relative to the world's captured baseline: `new = baseline * multiplier`. While solo, bosses use `combat.bossDamageMultiplier` (default 2.0) and `combat.bossHealthMultiplier` (default 4.0). Group boss damage uses `groupBossDamage.enabled`, `groupBossDamage.perPlayerStep` (default 0.15) and `groupBossDamage.cap` (default 2.0). At 2 or more players, boss health returns to the baseline and only the group damage scale applies.

`bossHealthFactor` is documented as 0.2–5. A 4x baseline above 1.25 can land outside that range. Kiln still accepts a mod's value outside the game range (`Settings.TrySet`); this mod does not clamp it.

`shroudTimeFactor` is a factor (game range 0.5–2, default 1), not minutes. Vanilla flame-base time is 240 seconds plus 60 per flame level, and max flame is 20, so 1440 seconds unscaled. A 1 minute cap is the factor `60 / 1440`. That value is outside the game's 0.5–2 range; Kiln still accepts it. The cap applies only at exactly 1 player when that player is the highest recorded level. If that solo player is below the highest recorded level, or at 2 or more players, the captured baseline is restored, so the timer is not limited to 60 seconds. Gear and skill bonuses can still add seconds on top of the flame base. The game also floors max Shroud time at 60 seconds. Config: `shroudTimer.enabled` (default true) and `shroudTimer.maxMinutes` (default 1). The player-count rule is in the mod, not in `solo-penalty.json`. An existing config keeps saved values. Kiln adds missing `shroudTimer` keys with the defaults above.

## Live checks still needed

Kill XP may ignore `experienceCombatFactor`. Loot sources (corpse bags, chests, harvested/mined/chopped resources) may not all follow `resourceDropStackAmountFactor`. Catch-up needs `kiln.progression`, `players.xp_gained`, a finished quest labeled `ExperienceSource.Quest`, and text chat on so `Chat.Tell` reaches a vanilla client. Those checks need the live dedicated server.

## License

MIT, see `LICENSE`.

## Attribution

Built on [Kiln](https://github.com/frostdev-ops/kiln), the mod framework and launcher for Enshrouded. Kiln is unofficial.

Solo Penalty is unofficial and is not affiliated with or endorsed by Keen Games GmbH. Enshrouded is a trademark of Keen Games GmbH.
