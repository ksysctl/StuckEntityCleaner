using StuckEntityCleaner.Systems;
using Xunit;

namespace StuckEntityCleaner.Tests
{
    public class VehicleStuckPolicyTests
    {
        private const int Threshold = 8;

        [Fact]
        public void OrphanedAttachment_WinsOverEverything()
        {
            Assert.Equal(VehicleStuckReason.OrphanedAttachment,
                VehicleStuckPolicy.Evaluate(true, true, true, true, 0, Threshold));
        }

        [Fact]
        public void FailedPath_IsEligibleEvenForTrainsAndBoarding()
        {
            Assert.Equal(VehicleStuckReason.FailedPath,
                VehicleStuckPolicy.Evaluate(false, true, true, true, 0, Threshold));
        }

        [Fact]
        public void Stationary_PlainVehicleAtThreshold_IsEligible()
        {
            Assert.Equal(VehicleStuckReason.StationaryThreshold,
                VehicleStuckPolicy.Evaluate(false, false, false, false, Threshold, Threshold));
            Assert.True(VehicleStuckPolicy.IsEligible(false, false, false, false, Threshold + 1, Threshold));
        }

        [Fact]
        public void Stationary_BelowThreshold_IsNotEligible()
        {
            Assert.False(VehicleStuckPolicy.IsEligible(false, false, false, false, Threshold - 1, Threshold));
        }

        [Fact]
        public void Stationary_Train_IsNeverEligible()
        {
            Assert.False(VehicleStuckPolicy.IsEligible(false, false, true, false, 100, Threshold));
        }

        [Fact]
        public void Stationary_Boarding_IsNeverEligible()
        {
            Assert.False(VehicleStuckPolicy.IsEligible(false, false, false, true, 100, Threshold));
        }

        [Fact]
        public void Describe_CoversAllReasons()
        {
            Assert.Equal("orphaned attachment", VehicleStuckPolicy.Describe(VehicleStuckReason.OrphanedAttachment));
            Assert.Equal("failed or obsolete path", VehicleStuckPolicy.Describe(VehicleStuckReason.FailedPath));
            Assert.Equal("stationary threshold", VehicleStuckPolicy.Describe(VehicleStuckReason.StationaryThreshold));
            Assert.Equal("none", VehicleStuckPolicy.Describe(VehicleStuckReason.None));
        }
    }
}
