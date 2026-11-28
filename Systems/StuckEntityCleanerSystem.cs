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
        private const int StuckThreshold = 8;

        private EntityQuery m_VehicleQuery;
        private EntityQuery m_CitizenQuery;
        private bool m_ForceCleanRequested;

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

            m_CitizenQuery = GetEntityQuery(
                ComponentType.ReadOnly<Citizen>(),
                ComponentType.ReadOnly<Target>(),
                ComponentType.ReadOnly<Transform>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());

            RequireForUpdate(m_VehicleQuery);
            RequireForUpdate(m_CitizenQuery);
        }

        protected override void OnDestroy()
        {
            ModSettings.ForceCleanRequested -= ForceClean;
            base.OnDestroy();
        }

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
        }

        protected override void OnUpdate()
        {
            ModSettings settings = ModSettings.Current;
            if (settings != null && !settings.EnableCleaner)
                return;

            bool forceClean = m_ForceCleanRequested;
            m_ForceCleanRequested = false;

            if (settings == null || settings.CleanVehicles || settings.CleanHearses)
                ProcessVehicleQuery(forceClean, settings);
            if (settings == null || settings.CleanCitizens)
                ProcessCitizenQuery(forceClean);
        }

        private void ProcessVehicleQuery(bool forceClean, ModSettings settings)
        {
            NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];
                    if (!EntityManager.Exists(entity) || EntityManager.HasComponent<Deleted>(entity))
                        continue;

                    Transform transform = EntityManager.GetComponentData<Transform>(entity);
                    StuckTracker tracker = GetOrInitializeTracker(entity, transform.m_Position);

                    if (math.distancesq(tracker.LastPosition, transform.m_Position) < 0.25f)
                        tracker.StuckCount++;
                    else
                        tracker.StuckCount = 0;

                    tracker.LastPosition = transform.m_Position;

                    PathOwner pathOwner = EntityManager.GetComponentData<PathOwner>(entity);
                    PathFlags failedFlags = PathFlags.Failed | PathFlags.Obsolete;
                    bool hasFailedPath = (pathOwner.m_State & failedFlags) != 0;
                    bool isHearse = EntityManager.HasComponent<Hearse>(entity);
                    if (settings != null && ((isHearse && !settings.CleanHearses) ||
                        (!isHearse && !settings.CleanVehicles)))
                        continue;
                    bool eligible = hasFailedPath || tracker.StuckCount >= StuckThreshold;

                    EntityManager.SetComponentData(entity, tracker);

                    if ((eligible && (forceClean || !isHearse)) || (isHearse && eligible))
                        MarkDeleted(entity);
                }
            }
            finally
            {
                entities.Dispose();
            }
        }

        private void ProcessCitizenQuery(bool forceClean)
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

                    if (math.distancesq(tracker.LastPosition, transform.m_Position) < 0.25f)
                        tracker.StuckCount++;
                    else
                        tracker.StuckCount = 0;

                    tracker.LastPosition = transform.m_Position;
                    EntityManager.SetComponentData(entity, tracker);

                    bool stuckInTransport = EntityManager.HasComponent<CurrentTransport>(entity)
                        && tracker.StuckCount >= StuckThreshold;

                    if (stuckInTransport || (forceClean && tracker.StuckCount >= StuckThreshold))
                        MarkDeleted(entity);
                }
            }
            finally
            {
                entities.Dispose();
            }
        }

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

        private void MarkDeleted(Entity entity)
        {
            if (!EntityManager.HasComponent<Deleted>(entity))
                EntityManager.AddComponent<Deleted>(entity);
        }
    }
}
