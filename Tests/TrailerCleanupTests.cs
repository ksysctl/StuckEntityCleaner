using StuckEntityCleaner.Systems;
using Unity.Entities;
using Xunit;

namespace StuckEntityCleaner.Tests
{
    public class TrailerCleanupTests
    {
        /// <summary>
        /// Verifies missing and deleted parents are considered orphaned, while live parents are not.
        /// </summary>
        [Theory]
        [InlineData(false, false, true)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        public void IsOrphaned_ReflectsParentExistenceAndDeletion(
            bool parentExists,
            bool parentDeleted,
            bool expected)
        {
            Assert.Equal(expected, TrailerCleanupPolicy.IsOrphaned(parentExists, parentDeleted));
        }

        [Theory]
        [InlineData(true, true, false, false, false, false, true)]
        [InlineData(true, true, false, true, true, false, true)]
        [InlineData(true, true, false, true, false, false, false)]
        [InlineData(true, true, false, false, false, true, false)]
        [InlineData(true, true, true, false, false, false, false)]
        [InlineData(false, true, false, false, false, false, false)]
        [InlineData(true, false, false, false, false, false, false)]
        public void IsOrphanedVehicleTrailer_RequiresTrailerPrefabAndMissingParent(
            bool hasTrailerPrefabData,
            bool hasController,
            bool isWorkVehicle,
            bool controllerExists,
            bool controllerDeleted,
            bool hasLiveParentLink,
            bool expected)
        {
            Assert.Equal(
                expected,
                TrailerCleanupPolicy.IsOrphanedVehicleTrailer(
                    hasTrailerPrefabData,
                    hasController,
                    isWorkVehicle,
                    controllerExists,
                    controllerDeleted,
                    hasLiveParentLink));
        }

        [Fact]
        public void IsLinkedToParent_MatchesAttachedOrOwnerRelationship()
        {
            Entity vehicle = new Entity { Index = 1, Version = 1 };
            Entity other = new Entity { Index = 2, Version = 1 };

            Assert.True(TrailerCleanupPolicy.IsLinkedToParent(vehicle, vehicle, other));
            Assert.True(TrailerCleanupPolicy.IsLinkedToParent(vehicle, other, vehicle));
            Assert.False(TrailerCleanupPolicy.IsLinkedToParent(vehicle, other, Entity.Null));
        }

        [Theory]
        [InlineData("CargoTrailer01", true)]
        [InlineData("trailer_intermodal", true)]
        [InlineData("CargoTruck01", false)]
        [InlineData("", false)]
        public void IsTrailerPrefabName_MatchesTrailerNamesIgnoringCase(
            string prefabName,
            bool expected)
        {
            Assert.Equal(expected, TrailerCleanupPolicy.IsTrailerPrefabName(prefabName));
        }

    }
}
