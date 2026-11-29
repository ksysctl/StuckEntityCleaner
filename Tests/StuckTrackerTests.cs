using StuckEntityCleaner.Components;
using Unity.Mathematics;
using Xunit;

namespace StuckEntityCleaner.Tests
{
    public class StuckTrackerTests
    {
        /// <summary>
        /// Verifies stationary positions increase the stuck strike count.
        /// </summary>
        [Fact]
        public void Update_IncreasesStuckCountForStationaryPosition()
        {
            StuckTracker tracker = new StuckTracker
            {
                LastPosition = new float3(10f, 0f, 10f),
                StuckCount = 2
            };

            StuckTracker.Update(ref tracker, new float3(10f, 0f, 10f), 0.25f);

            Assert.Equal(3, tracker.StuckCount);
        }

        /// <summary>
        /// Verifies movement clears the accumulated stuck strike count.
        /// </summary>
        [Fact]
        public void Update_ResetsStuckCountWhenEntityMoves()
        {
            StuckTracker tracker = new StuckTracker
            {
                LastPosition = new float3(0f, 0f, 0f),
                StuckCount = 7
            };

            StuckTracker.Update(ref tracker, new float3(5f, 0f, 5f), 0.25f);

            Assert.Equal(0, tracker.StuckCount);
        }

        /// <summary>
        /// Verifies the tracker reaches the cleanup threshold after repeated stationary updates.
        /// </summary>
        [Fact]
        public void Update_ReachesThresholdAtConfiguredCount()
        {
            StuckTracker tracker = new StuckTracker
            {
                LastPosition = new float3(1f, 0f, 1f),
                StuckCount = 7
            };

            StuckTracker.Update(ref tracker, tracker.LastPosition, 0.25f);

            Assert.True(tracker.StuckCount >= 8);
        }
    }
}
