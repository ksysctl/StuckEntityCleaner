using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using StuckEntityCleaner.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Game;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Objects;
using Game.Pathfind;
using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using Game.Vehicles;

namespace StuckEntityCleaner.Systems
{
    /// <summary>
    /// Detects and safely marks stuck vehicles, hearses, and citizens for engine cleanup.
    /// </summary>
    public partial class StuckEntityCleanerSystem : GameSystemBase
    {
        // Requires 8 consecutive stationary checks; each game-simulation check is 512 frames.
        private const int StuckThreshold = 8;

        private EntityQuery m_VehicleQuery;
        private EntityQuery m_TrailerQuery;
        private EntityQuery m_OwnerTrailerQuery;
        private EntityQuery m_UnlinkedTrailerQuery;
        private EntityQuery m_VehicleTrailerQuery;
        private EntityQuery m_AttachedVehicleQuery;
        private EntityQuery m_OwnerVehicleQuery;
        private EntityQuery m_TrailerPropQuery;
        private EntityQuery m_CitizenQuery;
        private PrefabSystem m_PrefabSystem;
        private ToolSystem m_ToolSystem;
        private SelectedInfoUISystem m_SelectedInfoUISystem;
        private readonly Dictionary<Entity, bool> m_TrailerPrefabCache = new Dictionary<Entity, bool>();
        private bool m_ForceCleanRequested;

        /// <summary>
        /// Initializes cached ECS queries and subscribes to the manual-clean event.
        /// </summary>
        protected override void OnCreate()
        {
            base.OnCreate();

            ModSettings.ForceCleanRequested += ForceClean;
            ModSettings.CaptureSelectedObjectRequested += CaptureSelectedObject;
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_ToolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            m_SelectedInfoUISystem = World.GetOrCreateSystemManaged<SelectedInfoUISystem>();

            m_VehicleQuery = GetEntityQuery(
                ComponentType.ReadOnly<Vehicle>(),
                ComponentType.ReadOnly<PathOwner>(),
                ComponentType.ReadOnly<Transform>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>(),
                ComponentType.Exclude<ParkedCar>(),
                ComponentType.Exclude<ParkedTrain>());

            m_TrailerQuery = GetEntityQuery(
                ComponentType.ReadOnly<CarTrailer>(),
                ComponentType.ReadOnly<Attached>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_OwnerTrailerQuery = GetEntityQuery(
                ComponentType.ReadOnly<CarTrailer>(),
                ComponentType.ReadOnly<Owner>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_UnlinkedTrailerQuery = GetEntityQuery(
                ComponentType.ReadOnly<CarTrailer>(),
                ComponentType.Exclude<Vehicle>(),
                ComponentType.Exclude<Attached>(),
                ComponentType.Exclude<Owner>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_VehicleTrailerQuery = GetEntityQuery(
                ComponentType.ReadOnly<CarTrailer>(),
                ComponentType.ReadOnly<Vehicle>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>(),
                ComponentType.Exclude<ParkedCar>(),
                ComponentType.Exclude<ParkedTrain>());

            m_AttachedVehicleQuery = GetEntityQuery(
                ComponentType.ReadOnly<Vehicle>(),
                ComponentType.ReadOnly<Attached>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_OwnerVehicleQuery = GetEntityQuery(
                ComponentType.ReadOnly<Vehicle>(),
                ComponentType.ReadOnly<Owner>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_TrailerPropQuery = GetEntityQuery(
                ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.ReadOnly<Transform>(),
                ComponentType.Exclude<Vehicle>(),
                ComponentType.Exclude<Building>(),
                ComponentType.Exclude<Game.Net.Node>(),
                ComponentType.Exclude<Game.Net.Edge>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            m_CitizenQuery = GetEntityQuery(
                ComponentType.ReadOnly<Citizen>(),
                ComponentType.ReadOnly<Transform>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

        }

        /// <summary>
        /// Unsubscribes from the manual-clean event and releases system resources.
        /// </summary>
        protected override void OnDestroy()
        {
            ModSettings.ForceCleanRequested -= ForceClean;
            ModSettings.CaptureSelectedObjectRequested -= CaptureSelectedObject;
            m_TrailerPrefabCache.Clear();
            base.OnDestroy();
        }

        /// <summary>
        /// Controls update frequency for game simulation while returning normal frequency for other phases.
        /// </summary>
        public override int GetUpdateInterval(SystemUpdatePhase phase)
        {
            return phase == SystemUpdatePhase.GameSimulation ? 512 : 1;
        }

        /// <summary>
        /// Requests an eligible stuck-entity cleanup on the next game-simulation update.
        /// </summary>
        public void ForceClean()
        {
            m_ForceCleanRequested = true;
            if (ModSettings.Current != null && ModSettings.Current.DebugLogs)
                Mod.log.Info("Stuck Entity Cleaner force-clean requested");
        }

        /// <summary>
        /// Arms a one-shot dump for the next newly selected in-game entity.
        /// </summary>
        public void CaptureSelectedObject()
        {
            if (ModSettings.Current == null || !ModSettings.Current.DebugLogs)
            {
                Mod.log.Warn("Entity diagnostic requires Debug logs to be enabled");
                return;
            }

            Entity infoSelected = m_SelectedInfoUISystem.selectedEntity;
            Entity toolSelected = m_ToolSystem.selected;
            Entity selected = EntityManager.Exists(infoSelected) ? infoSelected : toolSelected;
            if (selected == Entity.Null || !EntityManager.Exists(selected))
            {
                Mod.log.Warn("Entity diagnostic requested, but there is no valid selected object. Select an object first and try again.");
                return;
            }

            ExportSelectedObject(selected, infoSelected, toolSelected);
        }

        /// <summary>
        /// Validates settings and dispatches enabled cleanup passes to vehicle and citizen queries.
        /// </summary>
        protected override void OnUpdate()
        {
            ModSettings settings = ModSettings.Current;
            if (settings == null)
            {
                Mod.log.Warn("Stuck Entity Cleaner settings are not available");
                m_ForceCleanRequested = false;
                return;
            }

            if (!settings.EnableCleaner)
            {
                if (settings.DebugLogs)
                    Mod.log.Info("Stuck Entity Cleaner is disabled by settings");
                m_ForceCleanRequested = false;
                return;
            }

            bool forceClean = m_ForceCleanRequested;
            m_ForceCleanRequested = false;

            if (settings.DebugLogs)
            {
                string vehicleQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_VehicleQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string trailerQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_TrailerQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string ownerTrailerQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_OwnerTrailerQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string unlinkedTrailerQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_UnlinkedTrailerQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string vehicleTrailerQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_VehicleTrailerQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string attachedVehicleQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_AttachedVehicleQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string ownerVehicleQuery = settings.CleanVehicles || settings.CleanHearses
                    ? m_OwnerVehicleQuery.CalculateEntityCount().ToString()
                    : "disabled";
                string citizenQuery = settings.CleanCitizens
                    ? m_CitizenQuery.CalculateEntityCount().ToString()
                    : "disabled";
                Mod.log.Info($"Stuck Entity Cleaner scan started: EnableCleaner={settings.EnableCleaner}, CleanVehicles={settings.CleanVehicles}, CleanHearses={settings.CleanHearses}, CleanCitizens={settings.CleanCitizens}, VehicleQueryMatches={vehicleQuery}, AttachedTrailerQueryMatches={trailerQuery}, OwnerTrailerQueryMatches={ownerTrailerQuery}, UnlinkedTrailerQueryMatches={unlinkedTrailerQuery}, VehicleTrailerQueryMatches={vehicleTrailerQuery}, AttachedVehicleQueryMatches={attachedVehicleQuery}, OwnerVehicleQueryMatches={ownerVehicleQuery}, CitizenQueryMatches={citizenQuery}, ForceClean={forceClean}");
            }

            if (settings.CleanVehicles || settings.CleanHearses)
            {
                ProcessVehicleQuery(forceClean, settings);
                ProcessTrailerPropQuery(settings);
            }
            if (settings.CleanCitizens)
                ProcessCitizenQuery(forceClean, settings);
        }

        private void ExportSelectedObject(Entity entity, Entity infoSelected, Entity toolSelected)
        {
            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktopPath))
            {
                Mod.log.Error("Could not export entity diagnostic: the Desktop folder could not be resolved.");
                return;
            }

            StringBuilder output = new StringBuilder(2048);
            output.AppendLine("Stuck Entity Cleaner temporary entity diagnostic");
            output.AppendLine($"Captured: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            output.AppendLine($"SelectedInfoUISystem entity: {infoSelected.Index}:{infoSelected.Version}");
            output.AppendLine($"ToolSystem entity: {toolSelected.Index}:{toolSelected.Version}");
            AppendEntityDetails(output, "Selected entity", entity);

            if (EntityManager.HasComponent<Attached>(entity))
            {
                Attached attached = EntityManager.GetComponentData<Attached>(entity);
                AppendEntityDetails(output, "Attached parent", attached.m_Parent);
            }

            if (EntityManager.HasComponent<Owner>(entity))
            {
                Owner owner = EntityManager.GetComponentData<Owner>(entity);
                AppendEntityDetails(output, "Owner", owner.m_Owner);
            }

            string fileName = $"StuckEntityCleaner-Entity-{entity.Index}-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
            string filePath = Path.Combine(desktopPath, fileName);
            try
            {
                File.WriteAllText(filePath, output.ToString());
                Mod.log.Info($"Entity diagnostic exported: {filePath}");
            }
            catch (IOException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (UnauthorizedAccessException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (ArgumentException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (NotSupportedException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (SecurityException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
        }

        private void AppendEntityDetails(StringBuilder output, string label, Entity entity)
        {
            output.AppendLine();
            output.AppendLine($"[{label}]");
            output.AppendLine($"Entity: {entity.Index}:{entity.Version}");
            output.AppendLine($"Exists: {EntityManager.Exists(entity)}");

            if (!EntityManager.Exists(entity))
                return;

            NativeArray<ComponentType> componentTypes = EntityManager.GetComponentTypes(entity, Allocator.Temp);
            try
            {
                output.AppendLine("Components:");
                for (int i = 0; i < componentTypes.Length; i++)
                    output.AppendLine($"- {componentTypes[i].GetManagedType().FullName}");
            }
            finally
            {
                componentTypes.Dispose();
            }

            output.AppendLine($"Vehicle: {EntityManager.HasComponent<Vehicle>(entity)}");
            output.AppendLine($"CarTrailer: {EntityManager.HasComponent<CarTrailer>(entity)}");
            output.AppendLine($"Deleted: {EntityManager.HasComponent<Deleted>(entity)}");
            output.AppendLine($"Temp: {EntityManager.HasComponent<Temp>(entity)}");

            if (EntityManager.HasComponent<PrefabRef>(entity))
            {
                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(entity);
                string prefabName = EntityManager.Exists(prefabRef.m_Prefab)
                    ? m_PrefabSystem.GetPrefabName(prefabRef.m_Prefab)
                    : "<missing prefab>";
                output.AppendLine($"Prefab: {prefabName} ({prefabRef.m_Prefab.Index}:{prefabRef.m_Prefab.Version})");
            }

            if (EntityManager.HasComponent<Attached>(entity))
            {
                Attached attached = EntityManager.GetComponentData<Attached>(entity);
                output.AppendLine($"Attached parent: {attached.m_Parent.Index}:{attached.m_Parent.Version}");
            }

            if (EntityManager.HasComponent<Owner>(entity))
            {
                Owner owner = EntityManager.GetComponentData<Owner>(entity);
                output.AppendLine($"Owner: {owner.m_Owner.Index}:{owner.m_Owner.Version}");
            }

            if (EntityManager.HasComponent<Controller>(entity))
            {
                Controller controller = EntityManager.GetComponentData<Controller>(entity);
                AppendEntityReference(output, "Controller.m_Controller", controller.m_Controller);
            }

            if (EntityManager.HasComponent<CarTrailerLane>(entity))
            {
                CarTrailerLane trailerLane = EntityManager.GetComponentData<CarTrailerLane>(entity);
                output.AppendLine($"CarTrailerLane: Distance={trailerLane.m_Distance}, Duration={trailerLane.m_Duration}, CurvePosition={trailerLane.m_CurvePosition}, NextPosition={trailerLane.m_NextPosition}");
                AppendEntityReference(output, "CarTrailerLane.m_Lane", trailerLane.m_Lane);
                AppendEntityReference(output, "CarTrailerLane.m_NextLane", trailerLane.m_NextLane);
            }

            if (EntityManager.HasBuffer<Game.Objects.SubObject>(entity))
            {
                DynamicBuffer<Game.Objects.SubObject> subObjects = EntityManager.GetBuffer<Game.Objects.SubObject>(entity, true);
                output.AppendLine($"SubObject buffer entries: {subObjects.Length}");
                int entryCount = Math.Min(subObjects.Length, 64);
                for (int i = 0; i < entryCount; i++)
                    AppendEntityReference(output, $"SubObject[{i}].m_SubObject", subObjects[i].m_SubObject);
                if (entryCount < subObjects.Length)
                    output.AppendLine($"SubObject entries omitted: {subObjects.Length - entryCount}");
            }
        }

        private void AppendEntityReference(StringBuilder output, string label, Entity entity)
        {
            bool exists = entity != Entity.Null && EntityManager.Exists(entity);
            output.AppendLine($"{label}: {entity.Index}:{entity.Version}; Exists={exists}");
            if (!exists)
                return;

            output.AppendLine($"  Vehicle={EntityManager.HasComponent<Vehicle>(entity)}, CarTrailer={EntityManager.HasComponent<CarTrailer>(entity)}, WorkVehicle={EntityManager.HasComponent<Game.Vehicles.WorkVehicle>(entity)}, Deleted={EntityManager.HasComponent<Deleted>(entity)}");
            if (EntityManager.HasComponent<PrefabRef>(entity))
            {
                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(entity);
                string prefabName = EntityManager.Exists(prefabRef.m_Prefab)
                    ? m_PrefabSystem.GetPrefabName(prefabRef.m_Prefab)
                    : "<missing prefab>";
                output.AppendLine($"  Prefab: {prefabName} ({prefabRef.m_Prefab.Index}:{prefabRef.m_Prefab.Version})");
            }
        }

        /// <summary>
        /// Processes eligible vehicles and hearses using failed paths and stationary strike counts.
        /// </summary>
        private void ProcessVehicleQuery(bool forceClean, ModSettings settings)
        {
            NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp);
            NativeArray<Entity> trailers = default;
            NativeArray<Entity> ownerTrailers = default;
            NativeArray<Entity> unlinkedTrailers = default;
            NativeArray<Entity> vehicleTrailers = default;
            NativeArray<Entity> attachedVehicles = default;
            NativeArray<Entity> ownerVehicles = default;
            try
            {
                trailers = m_TrailerQuery.ToEntityArray(Allocator.Temp);
                ownerTrailers = m_OwnerTrailerQuery.ToEntityArray(Allocator.Temp);
                unlinkedTrailers = m_UnlinkedTrailerQuery.ToEntityArray(Allocator.Temp);
                vehicleTrailers = m_VehicleTrailerQuery.ToEntityArray(Allocator.Temp);
                attachedVehicles = m_AttachedVehicleQuery.ToEntityArray(Allocator.Temp);
                ownerVehicles = m_OwnerVehicleQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];
                    // Skip stale or already-scheduled entities before reading components.
                    if (!EntityManager.Exists(entity) || EntityManager.HasComponent<Deleted>(entity))
                        continue;

                    bool hasAttachment = EntityManager.HasComponent<Attached>(entity);
                    bool orphanedAttachment = false;
                    if (hasAttachment)
                    {
                        Attached attached = EntityManager.GetComponentData<Attached>(entity);
                        orphanedAttachment = !EntityManager.Exists(attached.m_Parent)
                            || EntityManager.HasComponent<Deleted>(attached.m_Parent);
                        if (!orphanedAttachment)
                            continue;
                    }

                    Transform transform = EntityManager.GetComponentData<Transform>(entity);
                    StuckTracker tracker = GetOrInitializeTracker(entity, transform.m_Position);
                    StuckTracker.Update(ref tracker, transform.m_Position, 0.25f);

                    PathOwner pathOwner = EntityManager.GetComponentData<PathOwner>(entity);
                    PathFlags failedFlags = PathFlags.Failed | PathFlags.Obsolete;
                    bool hasFailedPath = (pathOwner.m_State & failedFlags) != 0;
                    bool isHearse = EntityManager.HasComponent<Game.Vehicles.Hearse>(entity);
                    if ((isHearse && !settings.CleanHearses) ||
                        (!isHearse && !settings.CleanVehicles))
                        continue;
                    bool eligible = orphanedAttachment || hasFailedPath || tracker.StuckCount >= StuckThreshold;

                    EntityManager.SetComponentData(entity, tracker);

                    if (eligible)
                    {
                        if (settings.DebugLogs)
                        {
                            string entityType = isHearse ? "hearse" : "vehicle";
                            string reason = orphanedAttachment
                                ? "orphaned attachment"
                                : hasFailedPath ? "failed or obsolete path" : "stationary threshold";
                            Mod.log.Info($"Stuck {entityType} detected: Entity={entity.Index}, Reason={reason}, StuckCount={tracker.StuckCount}");
                        }

                        // Deleted is an engine-owned cleanup signal; this mod never destroys entities directly.
                        MarkDeleted(entity);
                        int deletedTrailers = MarkAttachedTrailersDeleted(entity, trailers)
                            + MarkOwnedTrailersDeleted(entity, ownerTrailers)
                            + MarkAttachedTrailersDeleted(entity, attachedVehicles)
                            + MarkOwnedTrailersDeleted(entity, ownerVehicles);
                        if (settings.DebugLogs)
                        {
                            Mod.log.Info($"Stuck { (isHearse ? "hearse" : "vehicle") } cleaned: Entity={entity.Index}");
                            if (deletedTrailers > 0)
                                Mod.log.Info($"Attached trailers cleaned: Parent={entity.Index}, Count={deletedTrailers}");
                        }
                    }
                }

                int orphanedTrailers = MarkOrphanedTrailersDeleted(trailers)
                    + MarkOrphanedOwnerTrailersDeleted(ownerTrailers)
                    + MarkUnlinkedTrailersDeleted(unlinkedTrailers)
                    + MarkOrphanedVehicleTrailersDeleted(vehicleTrailers);
                if (settings.DebugLogs && orphanedTrailers > 0)
                    Mod.log.Info($"Orphaned trailers cleaned: Count={orphanedTrailers}");
            }
            finally
            {
                // Temporary native allocations must be released even if component access throws.
                entities.Dispose();
                if (trailers.IsCreated)
                    trailers.Dispose();
                if (ownerTrailers.IsCreated)
                    ownerTrailers.Dispose();
                if (unlinkedTrailers.IsCreated)
                    unlinkedTrailers.Dispose();
                if (vehicleTrailers.IsCreated)
                    vehicleTrailers.Dispose();
                if (attachedVehicles.IsCreated)
                    attachedVehicles.Dispose();
                if (ownerVehicles.IsCreated)
                    ownerVehicles.Dispose();
            }
        }

        /// <summary>
        /// Processes eligible citizens and marks transport-stuck or force-clean eligible entities for cleanup.
        /// </summary>
        private void ProcessCitizenQuery(bool forceClean, ModSettings settings)
        {
            NativeArray<Entity> entities = m_CitizenQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];
                    if (!EntityManager.Exists(entity) || EntityManager.HasComponent<Deleted>(entity))
                        continue;

                    Transform transform = EntityManager.GetComponentData<Transform>(entity);
                    StuckTracker tracker = GetOrInitializeTracker(entity, transform.m_Position);
                    StuckTracker.Update(ref tracker, transform.m_Position, 0.25f);
                    EntityManager.SetComponentData(entity, tracker);

                    bool stuckInTransport = EntityManager.HasComponent<CurrentTransport>(entity)
                        && tracker.StuckCount >= StuckThreshold;

                    if (stuckInTransport || (forceClean && tracker.StuckCount >= StuckThreshold))
                    {
                        if (settings.DebugLogs)
                            Mod.log.Info($"Stuck citizen detected: Entity={entity.Index}, StuckCount={tracker.StuckCount}, CurrentTransport={stuckInTransport}");

                        MarkDeleted(entity);
                        if (settings.DebugLogs)
                            Mod.log.Info($"Stuck citizen cleaned: Entity={entity.Index}");
                    }
                }
            }
            finally
            {
                entities.Dispose();
            }
        }

        /// <summary>
        /// Removes trailer-prefab props that have no live vehicle parent.
        /// </summary>
        private void ProcessTrailerPropQuery(ModSettings settings)
        {
            NativeArray<Entity> entities = m_TrailerPropQuery.ToEntityArray(Allocator.Temp);
            int trailerPrefabMatches = 0;
            int orphanedPropsCleaned = 0;
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];
                    if (!EntityManager.Exists(entity) || EntityManager.HasComponent<Deleted>(entity))
                        continue;

                    PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(entity);
                    if (!EntityManager.Exists(prefabRef.m_Prefab) || !IsTrailerPrefab(prefabRef.m_Prefab))
                        continue;

                    trailerPrefabMatches++;
                    if (HasLiveVehicleParent(entity))
                        continue;

                    MarkDeleted(entity);
                    orphanedPropsCleaned++;
                    if (settings.DebugLogs)
                        Mod.log.Info($"Orphaned trailer prop cleaned: Entity={entity.Index}");
                }
            }
            finally
            {
                entities.Dispose();
            }

            if (settings.DebugLogs)
                Mod.log.Info($"Trailer prop scan: TrailerPrefabMatches={trailerPrefabMatches}, OrphanedTrailerPropsCleaned={orphanedPropsCleaned}");
        }

        /// <summary>
        /// Returns whether an entity's attachment or owner points to a live vehicle.
        /// </summary>
        private bool HasLiveVehicleParent(Entity entity)
        {
            if (EntityManager.HasComponent<Attached>(entity))
            {
                Attached attached = EntityManager.GetComponentData<Attached>(entity);
                if (EntityManager.Exists(attached.m_Parent)
                    && EntityManager.HasComponent<Vehicle>(attached.m_Parent)
                    && !EntityManager.HasComponent<Deleted>(attached.m_Parent))
                    return true;
            }

            if (EntityManager.HasComponent<Owner>(entity))
            {
                Owner owner = EntityManager.GetComponentData<Owner>(entity);
                if (EntityManager.Exists(owner.m_Owner)
                    && EntityManager.HasComponent<Vehicle>(owner.m_Owner)
                    && !EntityManager.HasComponent<Deleted>(owner.m_Owner))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Checks and caches whether a prefab name identifies a trailer.
        /// </summary>
        private bool IsTrailerPrefab(Entity prefab)
        {
            if (m_TrailerPrefabCache.TryGetValue(prefab, out bool isTrailer))
                return isTrailer;

            string prefabName = m_PrefabSystem.GetPrefabName(prefab);
            isTrailer = TrailerCleanupPolicy.IsTrailerPrefabName(prefabName);
            m_TrailerPrefabCache.Add(prefab, isTrailer);
            return isTrailer;
        }

        /// <summary>
        /// Returns an existing position tracker or creates one at the entity's current position.
        /// </summary>
        private StuckTracker GetOrInitializeTracker(Entity entity, float3 position)
        {
            if (EntityManager.HasComponent<StuckTracker>(entity))
                return EntityManager.GetComponentData<StuckTracker>(entity);

            StuckTracker tracker = new StuckTracker
            {
                LastPosition = position,
                StuckCount = 0
            };
            EntityManager.AddComponent<StuckTracker>(entity);
            EntityManager.SetComponentData(entity, tracker);
            return tracker;
        }

        /// <summary>
        /// Safely schedules an entity for cleanup unless it is already marked deleted.
        /// </summary>
        private void MarkDeleted(Entity entity)
        {
            if (!EntityManager.HasComponent<Deleted>(entity))
                EntityManager.AddComponent<Deleted>(entity);
        }

        /// <summary>
        /// Marks trailer entities attached to a cleaned vehicle for engine cleanup.
        /// </summary>
        private int MarkAttachedTrailersDeleted(Entity parent, NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (!EntityManager.Exists(trailer) || EntityManager.HasComponent<Deleted>(trailer))
                    continue;

                Attached attached = EntityManager.GetComponentData<Attached>(trailer);
                if (!TrailerCleanupPolicy.IsLinkedToParent(parent, attached.m_Parent, Entity.Null))
                    continue;

                MarkDeleted(trailer);
                deletedCount++;
            }

            return deletedCount;
        }

        /// <summary>
        /// Marks owner-linked trailers for cleanup when their vehicle is marked for cleanup.
        /// </summary>
        private int MarkOwnedTrailersDeleted(Entity parent, NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (!EntityManager.Exists(trailer) || EntityManager.HasComponent<Deleted>(trailer))
                    continue;

                Owner owner = EntityManager.GetComponentData<Owner>(trailer);
                if (!TrailerCleanupPolicy.IsLinkedToParent(parent, Entity.Null, owner.m_Owner))
                    continue;

                MarkDeleted(trailer);
                deletedCount++;
            }

            return deletedCount;
        }

        /// <summary>
        /// Marks trailers for cleanup when their parent is missing or already scheduled for cleanup.
        /// </summary>
        private int MarkOrphanedTrailersDeleted(NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (MarkOrphanedTrailerForDeletion(EntityManager, trailer))
                    deletedCount++;
            }

            return deletedCount;
        }

        /// <summary>
        /// Marks owner-linked trailers for cleanup when their owner is missing or already scheduled for cleanup.
        /// </summary>
        private int MarkOrphanedOwnerTrailersDeleted(NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (!EntityManager.Exists(trailer) || EntityManager.HasComponent<Deleted>(trailer))
                    continue;

                Owner owner = EntityManager.GetComponentData<Owner>(trailer);
                bool ownerExists = EntityManager.Exists(owner.m_Owner);
                bool ownerDeleted = ownerExists && EntityManager.HasComponent<Deleted>(owner.m_Owner);
                if (!TrailerCleanupPolicy.IsOrphaned(ownerExists, ownerDeleted))
                    continue;

                MarkDeleted(trailer);
                deletedCount++;
            }

            return deletedCount;
        }

        /// <summary>
        /// Marks trailer entities with no vehicle or parent link for engine cleanup.
        /// </summary>
        private int MarkUnlinkedTrailersDeleted(NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (!EntityManager.Exists(trailer) || EntityManager.HasComponent<Deleted>(trailer))
                    continue;

                MarkDeleted(trailer);
                deletedCount++;
            }

            return deletedCount;
        }

        /// <summary>
        /// Marks vehicle-backed trailer entities with missing or deleted controller links for cleanup.
        /// </summary>
        private int MarkOrphanedVehicleTrailersDeleted(NativeArray<Entity> trailers)
        {
            int deletedCount = 0;
            for (int i = 0; i < trailers.Length; i++)
            {
                Entity trailer = trailers[i];
                if (!EntityManager.Exists(trailer) || EntityManager.HasComponent<Deleted>(trailer))
                    continue;

                bool hasController = EntityManager.HasComponent<Controller>(trailer);
                bool isWorkVehicle = EntityManager.HasComponent<Game.Vehicles.WorkVehicle>(trailer);
                if (!hasController || isWorkVehicle || !EntityManager.HasComponent<PrefabRef>(trailer))
                    continue;

                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(trailer);
                bool hasTrailerPrefabData = EntityManager.Exists(prefabRef.m_Prefab)
                    && EntityManager.HasComponent<CarTrailerData>(prefabRef.m_Prefab);

                Controller controller = EntityManager.GetComponentData<Controller>(trailer);
                bool controllerExists = EntityManager.Exists(controller.m_Controller);
                bool controllerDeleted = controllerExists
                    && EntityManager.HasComponent<Deleted>(controller.m_Controller);

                bool hasLiveParentLink = HasLiveParentLink(trailer);

                if (!TrailerCleanupPolicy.IsOrphanedVehicleTrailer(
                        hasTrailerPrefabData,
                        hasController,
                        isWorkVehicle,
                        controllerExists,
                        controllerDeleted,
                        hasLiveParentLink))
                    continue;

                MarkDeleted(trailer);
                deletedCount++;
            }

            return deletedCount;
        }

        private bool HasLiveParentLink(Entity trailer)
        {
            if (EntityManager.HasComponent<Attached>(trailer))
            {
                Entity attachedParent = EntityManager.GetComponentData<Attached>(trailer).m_Parent;
                if (EntityManager.Exists(attachedParent)
                    && !EntityManager.HasComponent<Deleted>(attachedParent))
                    return true;
            }

            if (EntityManager.HasComponent<Owner>(trailer))
            {
                Entity owner = EntityManager.GetComponentData<Owner>(trailer).m_Owner;
                if (EntityManager.Exists(owner) && !EntityManager.HasComponent<Deleted>(owner))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Marks an attached trailer for cleanup when its parent is missing or already deleted.
        /// </summary>
        /// <param name="entityManager">The entity manager used to inspect and mark entities.</param>
        /// <param name="trailer">The trailer entity to inspect.</param>
        /// <returns><see langword="true"/> if the trailer was newly marked for cleanup.</returns>
        private static bool MarkOrphanedTrailerForDeletion(EntityManager entityManager, Entity trailer)
        {
            if (!entityManager.Exists(trailer) || entityManager.HasComponent<Deleted>(trailer))
                return false;

            Attached attached = entityManager.GetComponentData<Attached>(trailer);
            bool parentExists = entityManager.Exists(attached.m_Parent);
            bool parentDeleted = parentExists && entityManager.HasComponent<Deleted>(attached.m_Parent);
            if (!TrailerCleanupPolicy.IsOrphaned(parentExists, parentDeleted))
                return false;

            entityManager.AddComponent<Deleted>(trailer);
            return true;
        }
    }
}
