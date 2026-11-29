using StuckEntityCleaner.Systems;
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
    }
}
