using Unity.Entities;
using Unity.Mathematics;

namespace StuckEntityCleaner.Components
{
    /// <summary>
    /// Tracks the position and stationary strike count of an entity.
    /// </summary>
    public struct StuckTracker : IComponentData
    {
        /// <summary>
        /// Stores the last observed position used to measure stationarity.
        /// </summary>
        public float3 LastPosition;

        /// <summary>
        /// Counts consecutive updates with negligible entity movement.
        /// </summary>
        public int StuckCount;

        /// <summary>
        /// Updates a tracker from a current entity position.
        /// </summary>
        public static void Update(ref StuckTracker tracker, float3 currentPosition, float movementThresholdSquared)
        {
            if (math.distancesq(tracker.LastPosition, currentPosition) < movementThresholdSquared)
                tracker.StuckCount++;
            else
                tracker.StuckCount = 0;

            tracker.LastPosition = currentPosition;
        }
    }
}
