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
    }
}
