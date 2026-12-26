namespace StuckEntityCleaner.Systems
{
    /// <summary>
    /// Why a vehicle was (or was not) selected for cleanup.
    /// </summary>
    internal enum VehicleStuckReason
    {
        /// <summary>The vehicle is not eligible.</summary>
        None,

        /// <summary>The vehicle's attachment parent is missing or deleted.</summary>
        OrphanedAttachment,

        /// <summary>The vehicle's path is failed or obsolete.</summary>
        FailedPath,

        /// <summary>The vehicle stayed stationary for the threshold number of checks.</summary>
        StationaryThreshold,
    }

    /// <summary>
    /// Pure decision logic for vehicle stuck eligibility.
    /// </summary>
    internal static class VehicleStuckPolicy
    {
        /// <summary>
        /// Determines the cleanup reason for a vehicle. Trains and boarding vehicles are legitimately stationary
        /// (signals, depots, loading), so they never qualify through the stationary threshold.
        /// </summary>
        /// <param name="orphanedAttachment">Whether the attachment parent is missing or deleted.</param>
        /// <param name="hasFailedPath">Whether the path state is failed or obsolete.</param>
        /// <param name="isTrain">Whether the vehicle is a train unit.</param>
        /// <param name="isBoarding">Whether the vehicle is currently boarding or loading.</param>
        /// <param name="stuckCount">Consecutive stationary checks.</param>
        /// <param name="threshold">Stationary checks required for cleanup.</param>
        /// <returns>The eligibility reason, or <see cref="VehicleStuckReason.None"/>.</returns>
        internal static VehicleStuckReason Evaluate(
            bool orphanedAttachment,
            bool hasFailedPath,
            bool isTrain,
            bool isBoarding,
            int stuckCount,
            int threshold)
        {
            if (orphanedAttachment)
                return VehicleStuckReason.OrphanedAttachment;
            if (hasFailedPath)
                return VehicleStuckReason.FailedPath;
            if (!isTrain && !isBoarding && stuckCount >= threshold)
                return VehicleStuckReason.StationaryThreshold;
            return VehicleStuckReason.None;
        }

        /// <summary>
        /// Determines whether a vehicle is eligible for cleanup.
        /// </summary>
        /// <returns><see langword="true"/> when <see cref="Evaluate"/> yields a reason.</returns>
        internal static bool IsEligible(
            bool orphanedAttachment,
            bool hasFailedPath,
            bool isTrain,
            bool isBoarding,
            int stuckCount,
            int threshold)
        {
            return Evaluate(orphanedAttachment, hasFailedPath, isTrain, isBoarding, stuckCount, threshold)
                != VehicleStuckReason.None;
        }

        /// <summary>
        /// Returns the log text for a reason.
        /// </summary>
        internal static string Describe(VehicleStuckReason reason)
        {
            switch (reason)
            {
                case VehicleStuckReason.OrphanedAttachment: return "orphaned attachment";
                case VehicleStuckReason.FailedPath: return "failed or obsolete path";
                case VehicleStuckReason.StationaryThreshold: return "stationary threshold";
                default: return "none";
            }
        }
    }
}
