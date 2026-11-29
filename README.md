# Stuck Entity Cleaner

Stuck Entity Cleaner is a Cities: Skylines II mod that periodically detects and safely marks stuck citizens, vehicles, and hearses for engine cleanup.

## Features

- Detects vehicles and hearses with failed or obsolete paths.
- Tracks stationary entities and cleans them after repeated updates without significant movement.
- Detects citizens stuck in transport for too long.
- Marks attached trailers for cleanup when their parent is missing or already marked for cleanup.
- Excludes deleted entities, temporary entities, parked cars, and parked trains.
- Provides English and Spanish localization.
- Includes a manual **Clean now** action in the mod settings.

## Settings

All cleanup options are enabled by default:

- **Enable cleaner**: Enables or disables automatic cleanup.
- **Clean vehicles**: Allows stuck vehicles to be cleaned.
- **Clean hearses**: Allows stuck hearses to be cleaned.
- **Clean citizens**: Allows stuck citizens to be cleaned.
- **Clean now**: Requests an immediate cleanup pass.
- **Enable debug logs**: Adds settings-state, stuck-detection, and cleanup entries to the mod log. Disabled by default.

**Enable cleaner** is the master switch. When it is off, no automatic or manual cleanup runs, and the entity-type options below it are ignored. For example:

- If **Enable cleaner** is on but all entity-type options are off, cleanup is enabled but no entities are cleaned.
- If **Enable cleaner** is off but **Clean vehicles** is on, vehicles are not cleaned.
- If **Clean vehicles** is on, stuck vehicles are cleaned only when **Enable cleaner** is also on.

## How it works

The ECS system runs in the game simulation update phase. It caches separate queries for vehicles, attached trailers, and citizens, and each eligible entity receives a `StuckTracker` component that stores its last position and stationary strike count. The system checks every 512 game-simulation frames; an entity reaches the stationary threshold after 8 consecutive checks without significant movement (about 4,096 game-simulation frames). This is a frame count, not a fixed duration in seconds, so elapsed real time depends on simulation speed. Vehicles and hearses with failed or obsolete paths can be cleaned immediately without waiting for the stationary threshold.

Cleanup is performed by adding `Game.Common.Deleted` to an eligible entity. The mod does not call `EntityManager.DestroyEntity()` directly.

When vehicle or hearse cleanup is enabled, the vehicle pass also checks attached `CarTrailer` entities independently of the vehicle query. This catches trailers whose parent is already missing or marked `Deleted`, including trailers that do not match the main vehicle query.

## Workflow

### Mod lifecycle

```mermaid
flowchart LR
    A[Game starts mod] --> B[Mod.OnLoad]
    B --> C[Register StuckEntityCleanerSystem]
    C --> D[Load and register settings]
    D --> E[Register English localization]
    D --> F[Register Spanish localization]
    E --> G[Ready]
    F --> G
```

### Simulation cleanup process

The cleanup system performs a new pass every 512 game-simulation frames.

```mermaid
flowchart TD
    A[Simulation update] --> B{Cleaner enabled?}
    B -- No --> Z[Wait for next interval]
    B -- Yes --> C{Manual clean requested?}
    C -- Yes --> D[Enable force-clean flag]
    C -- No --> E[Use automatic detection]
    D --> F[Process vehicle and trailer queries]
    E --> F
    F --> G[Process citizen query]
    G --> Z
```

### Vehicle and hearse workflow

```mermaid
flowchart TD
    A[Get eligible vehicle entities] --> B{Deleted, Temp,<br/>or parked?}
    B -- Yes --> Z[Skip entity]
    B -- No --> C[Get Transform position]
    C --> D{Tracker exists?}
    D -- No --> E[Create tracker]
    D -- Yes --> F[Update tracker]
    E --> F
    F --> G{Position moved<br/>less than 0.25 squared units?}
    G -- Yes --> H[Increase StuckCount]
    G -- No --> I[Reset StuckCount]
    H --> J{Failed or obsolete path<br/>or stuck threshold reached?}
    I --> J
    J -- No --> Z
    J -- Yes --> K{Entity is a hearse and<br/>hearse cleanup disabled?}
    K -- Yes --> Z
    K -- No --> L[Add Game.Common.Deleted]
```

### Citizen workflow

```mermaid
flowchart TD
    A[Get eligible citizen entities] --> B{Deleted or Temp?}
    B -- Yes --> Z[Skip entity]
    B -- No --> C[Get Transform position]
    C --> D[Get or create StuckTracker]
    D --> E{Position moved<br/>less than 0.25 squared units?}
    E -- Yes --> F[Increase StuckCount]
    E -- No --> G[Reset StuckCount]
    F --> H{In CurrentTransport and<br/>threshold reached?}
    G --> H
    H -- Yes --> I[Add Game.Common.Deleted]
    H -- No --> J{Manual clean and<br/>threshold reached?}
    J -- Yes --> I
    J -- No --> Z
```

### Main components

```mermaid
classDiagram
    class Mod {
        +OnLoad(UpdateSystem)
        +OnDispose()
    }

    class ModSettings {
        +bool EnableCleaner
        +bool CleanVehicles
        +bool CleanHearses
        +bool CleanCitizens
        +bool CleanNow
        +ForceClean()
    }

    class StuckEntityCleanerSystem {
        -EntityQuery m_VehicleQuery
        -EntityQuery m_TrailerQuery
        -EntityQuery m_CitizenQuery
        -bool m_ForceCleanRequested
        +ForceClean()
        +GetUpdateInterval()
    }

    class StuckTracker {
        +float3 LastPosition
        +int StuckCount
    }

    class TrailerCleanupPolicy

    class LocaleEN
    class LocaleES

    Mod --> ModSettings : creates and registers
    Mod --> StuckEntityCleanerSystem : registers
    Mod --> LocaleEN : registers
    Mod --> LocaleES : registers
    ModSettings --> StuckEntityCleanerSystem : requests manual cleanup
    StuckEntityCleanerSystem --> StuckTracker : reads and updates
    StuckEntityCleanerSystem --> TrailerCleanupPolicy : checks parent state
```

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

Placeholder artwork is included under `Properties/`; replace these files before publishing:

- `Properties/Thumbnail.png`
- `Properties/Screenshots/Placeholder-Settings.png`
- `Properties/Screenshots/Placeholder-Cleanup.png`
- `Properties/Screenshots/Placeholder-Logs.png`
