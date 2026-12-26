using StuckEntityCleaner.Systems;
using Unity.Entities;
using Xunit;

namespace StuckEntityCleaner.Tests
{
    public class TrainCleanupTests
    {
        [Theory]
        [InlineData(false, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        public void IsControllerInvalid_ReflectsExistenceAndDeletion(bool exists, bool deleted, bool expected)
        {
            Assert.Equal(expected, TrainCleanupPolicy.IsControllerInvalid(exists, deleted));
        }

        [Theory]
        [InlineData(false, false, false, false, true)]
        [InlineData(false, true, false, false, true)]
        [InlineData(true, false, false, false, true)]
        [InlineData(true, true, true, false, true)]
        [InlineData(true, true, true, true, false)]
        [InlineData(true, true, false, false, false)]
        [InlineData(true, true, false, true, false)]
        public void IsMembershipMismatch_CoversEveryBranch(bool hasLayout, bool contains, bool ctrlParked, bool unitParked, bool expected)
        {
            Assert.Equal(expected, TrainCleanupPolicy.IsMembershipMismatch(hasLayout, contains, ctrlParked, unitParked));
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public void Evaluate_InvalidControllerIsImmediate(bool exists, bool deleted)
        {
            int strikes = 0;
            Assert.True(TrainCleanupPolicy.Evaluate(exists, deleted, false, false, ref strikes));
        }

        [Fact]
        public void Evaluate_SelfControlledLeadIsNotOrphanAndResetsStrikes()
        {
            int strikes = 1;
            Assert.False(TrainCleanupPolicy.Evaluate(true, false, true, true, ref strikes));
            Assert.Equal(0, strikes);
        }

        [Fact]
        public void Evaluate_ConsistentMembershipResetsStrikes()
        {
            int strikes = 1;
            Assert.False(TrainCleanupPolicy.Evaluate(true, false, false, false, ref strikes));
            Assert.Equal(0, strikes);
        }

        [Fact]
        public void Evaluate_MismatchNeedsTwoConsecutiveScans()
        {
            int strikes = 0;
            Assert.False(TrainCleanupPolicy.Evaluate(true, false, false, true, ref strikes));
            Assert.Equal(1, strikes);
            Assert.True(TrainCleanupPolicy.Evaluate(true, false, false, true, ref strikes));
            Assert.Equal(TrainCleanupPolicy.RequiredOrphanStrikes, strikes);
        }

        [Fact]
        public void Evaluate_TransientMismatchIsForgiven()
        {
            int strikes = 0;
            TrainCleanupPolicy.Evaluate(true, false, false, true, ref strikes);
            TrainCleanupPolicy.Evaluate(true, false, false, false, ref strikes);
            Assert.False(TrainCleanupPolicy.Evaluate(true, false, false, true, ref strikes));
        }

        [Fact]
        public void IsControlledBy_MatchesOnlyOtherUnitsControlledByParent()
        {
            Entity parent = new Entity { Index = 5, Version = 1 };
            Entity unit = new Entity { Index = 6, Version = 1 };
            Entity other = new Entity { Index = 7, Version = 1 };
            Assert.True(TrainCleanupPolicy.IsControlledBy(parent, unit, parent));
            Assert.False(TrainCleanupPolicy.IsControlledBy(parent, parent, parent));
            Assert.False(TrainCleanupPolicy.IsControlledBy(parent, unit, other));
            Assert.False(TrainCleanupPolicy.IsControlledBy(Entity.Null, unit, Entity.Null));
        }
    }
}
