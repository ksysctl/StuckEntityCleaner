using StuckEntityCleaner.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Game;
using Game.Citizens;
using Game.Common;
using Game.Objects;
using Game.Pathfind;
using Game.Tools;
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
        private EntityQuery m_CitizenQuery;
        private bool m_ForceCleanRequested;

        /// <summary>
        /// Initializes cached ECS queries and subscribes to the manual-clean event.
        /// </summary>
        protected override void OnCreate()
        {
            base.OnCreate();

            ModSettings.ForceCleanRequested += ForceClean;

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
                ComponentType.Exclude<Temp>(),
                ComponentType.Exclude<ParkedCar>(),
                ComponentType.Exclude<ParkedTrain>());

            m_CitizenQuery = GetEntityQuery(
                ComponentType.ReadOnly<Citizen>(),
                ComponentType.ReadOnly<Target>(),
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

            if (settings.DebugLogs)
                Mod.log.Info($"Stuck Entity Cleaner settings loaded: EnableCleaner={settings.EnableCleaner}, CleanVehicles={settings.CleanVehicles}, CleanHearses={settings.CleanHearses}, CleanCitizens={settings.CleanCitizens}");

            if (!settings.EnableCleaner)
            {
                if (settings.DebugLogs)
                    Mod.log.Info("Stuck Entity Cleaner is disabled by settings");
                m_ForceCleanRequested = false;
                return;
            }

            bool forceClean = m_ForceCleanRequested;
            m_ForceCleanRequested = false;

            if (settings.CleanVehicles || settings.CleanHearses)
                ProcessVehicleQuery(forceClean, settings);
            if (settings.CleanCitizens)
                ProcessCitizenQuery(forceClean, settings);
        }

        /// <summary>
        /// Processes eligible vehicles and hearses using failed paths and stationary strike counts.
        /// </summary>
        private void ProcessVehicleQuery(bool forceClean, ModSettings settings)
        {
            NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp);
            NativeArray<Entity> trailers = default;
            try
            {
                trailers = m_TrailerQuery.ToEntityArray(Allocator.Temp);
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
                    bool isHearse = EntityManager.HasComponent<Hearse>(entity);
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
                        int deletedTrailers = MarkAttachedTrailersDeleted(entity, trailers);
                        if (settings.DebugLogs)
                        {
                            Mod.log.Info($"Stuck { (isHearse ? "hearse" : "vehicle") } cleaned: Entity={entity.Index}");
                            if (deletedTrailers > 0)
                                Mod.log.Info($"Attached trailers cleaned: Parent={entity.Index}, Count={deletedTrailers}");
                        }
                    }
                }

                int orphanedTrailers = MarkOrphanedTrailersDeleted(trailers);
                if (settings.DebugLogs && orphanedTrailers > 0)
                    Mod.log.Info($"Orphaned trailers cleaned: Count={orphanedTrailers}");
            }
            finally
            {
                // Temporary native allocations must be released even if component access throws.
                entities.Dispose();
                if (trailers.IsCreated)
                    trailers.Dispose();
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
                if (attached.m_Parent != parent)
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
