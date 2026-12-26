# Stuck Entity Cleaner

Stuck Entity Cleaner is a Cities: Skylines II mod that periodically detects and safely marks stuck citizens, vehicles, and hearses for engine cleanup.

## Features

- Detects vehicles and hearses with failed or obsolete paths.
- Tracks stationary entities and cleans them after repeated updates without significant movement. Trains (which wait at signals, depots, and stations) and vehicles that are boarding passengers or loading cargo are never cleaned for being stationary; they are cleaned only for failed or obsolete paths or orphaned attachments.
- Detects citizens stuck in transport for too long.
- Marks trailers and child vehicles linked by `Attached` or `Owner` for cleanup with a stuck truck or vehicle.
- Cleans orphaned trailer entities and trailer-prefab props across trailer types, not only box trailers: missing or deleted explicit parents and unlinked `CarTrailer` entities are cleaned, while vehicle-backed trailers without an explicit relationship are left alone. Deleted and temporary entities are excluded. Parked cars and trains remain excluded from general vehicle cleanup.
- Provides English and Spanish localization.
- Cleans orphaned train units (`Vehicle` + `Train` + `Controller`) whose controller is null, missing, or deleted immediately, and units whose controller does not list them in its `LayoutElement` buffer (or is parked while they are not) after 2 consecutive scans. Deleting any vehicle also marks every unit in its `LayoutElement` buffer and every non-parked train unit whose `Controller` points at it. Parked trains are never touched by this rule.
- Includes a manual **Clean now** action in the mod settings.

## Settings

All cleanup options are enabled by default:

- **Enable cleaner**: Enables or disables automatic cleanup.
- **Clean vehicles**: Allows stuck vehicles to be cleaned.
- **Clean hearses**: Allows stuck hearses to be cleaned.
- **Clean citizens**: Allows stuck citizens to be cleaned.
- **Clean now**: Requests an immediate cleanup pass.
- **Enable debug logs**: Adds settings-state, stuck-detection, and cleanup entries to the mod log. Disabled by default.
- **Export object (debug)**: When debug logs are on, left-click any object in the city to open its info panel; a **Stuck Entity Cleaner (debug)** section with an **Export object** button appears there. It exports the object's prefab, components, and trailer relationships to a text file on the Desktop for diagnostics.

**Enable cleaner** is the master switch. When it is off, no automatic or manual cleanup runs, and the entity-type options below it are ignored. For example:

- If **Enable cleaner** is on but all entity-type options are off, cleanup is enabled but no entities are cleaned.
- If **Enable cleaner** is off but **Clean vehicles** is on, vehicles are not cleaned.
- If **Clean vehicles** is on, stuck vehicles are cleaned only when **Enable cleaner** is also on.

## How it works

The ECS system runs in the game simulation update phase. It caches separate queries for vehicles, attached or owner-linked trailers and child vehicles, unlinked trailers, and citizens. Trailer linkage checks do not depend solely on the `CarTrailer` component, because some attached child vehicles may lack that marker. Each eligible vehicle or citizen receives a `StuckTracker` component that stores its last position and stationary strike count. The system checks every 512 game-simulation frames; an entity reaches the stationary threshold after 8 consecutive checks without significant movement (about 4,096 game-simulation frames). This is a frame count, not a fixed duration in seconds, so elapsed real time depends on simulation speed. Vehicles and hearses with failed or obsolete paths can be cleaned immediately without waiting for the stationary threshold. The stationary threshold does not apply to trains or to vehicles whose `CargoTransport` or `PublicTransport` state has the `Boarding` flag; their strike count is reset while boarding. With debug logs on, detection entries include the vehicle kind (train, hearse, vehicle) and prefab name.

Cleanup is performed by adding `Game.Common.Deleted` to an eligible entity. The mod does not call `EntityManager.DestroyEntity()` directly.

When a vehicle or hearse meets the stuck criteria, the system marks it and any trailer or child vehicle linked to it through `Attached` or `Owner`. A stuck vehicle without a trailer is still cleaned normally. The trailer pass removes orphaned entities across trailer types whose referenced parent is missing or marked `Deleted`, unlinked `CarTrailer` entities without a `Vehicle` component, and trailer-prefab props with no live vehicle parent. This is not restricted to box trailers. Vehicle-backed trailers without explicit relationship components are not assumed orphaned, protecting normal truck-and-trailer combinations. Parked cars and trains remain excluded from root vehicle cleanup.

The cleanup system performs a new pass every 512 game-simulation frames.

## Logs

The mod uses the game's logger. On Windows, mod entries are available at:

```text
%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\StuckEntityCleaner.Mod.log
```

The general game log, `Player.log`, is in:

```text
%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Player.log
```

Enable **Debug logs** in the mod settings for detailed scan and cleanup messages. This option is off by default.

## Requirements

- Cities: Skylines II
- A compatible Colossal Order modding SDK and .NET build environment
- Unity/Colossal assemblies referenced by `StuckEntityCleaner.csproj`

## Building

Build the mod in Release configuration:

```powershell
dotnet build -c Release
```

Run unit tests and collect coverage:

```powershell
dotnet test Tests\StuckEntityCleaner.Tests.csproj -c Release -p:ModPublisherCommand=Update --collect:"XPlat Code Coverage"
```

The Cobertura report is written under `Tests\TestResults`.

## Mod Store Media

The listing currently uses these media files:

- `Properties/Thumbnail.png`
- `Properties/Screenshots/Placeholder-Settings.png`

A screenshot of the mod's settings page is appropriate; the mod has no separate in-game HUD. The other captures, `Placeholder-Cleanup.png` and `Placeholder-Logs.png`, are not currently listed in the publish configuration.
