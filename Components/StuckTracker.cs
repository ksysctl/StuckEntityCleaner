using Unity.Entities;
using Unity.Mathematics;

namespace StuckEntityCleaner.Components
{
    /// <summary>
    /// Tracks the position and stationary strike count of an entity.
    /// </summary>
    public struct StuckTracker : IComponentData
    {
        public float3 LastPosition;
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
