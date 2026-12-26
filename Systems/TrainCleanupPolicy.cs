namespace StuckEntityCleaner.Systems
{
    /// <summary>
    /// Pure decision logic for detecting orphaned train units.
    /// </summary>
    internal static class TrainCleanupPolicy
    {
        /// <summary>
        /// Consecutive scans a membership mismatch must persist before the unit is cleaned.
        /// </summary>
        internal const int RequiredOrphanStrikes = 2;

        /// <summary>
        /// Determines whether a controller reference is unusable (null, missing, or scheduled for cleanup).
        /// </summary>
        /// <param name="controllerExists">Whether the controller is non-null and exists.</param>
        /// <param name="controllerDeleted">Whether the existing controller carries Deleted.</param>
        /// <returns><see langword="true"/> when the unit has no live controller.</returns>
        internal static bool IsControllerInvalid(bool controllerExists, bool controllerDeleted)
        {
            return !controllerExists || controllerDeleted;
        }

        /// <summary>
        /// Determines whether a unit with a live, different controller is not a member of that controller's train.
        /// </summary>
        /// <param name="controllerHasLayout">Whether the controller has a LayoutElement buffer.</param>
        /// <param name="layoutContainsUnit">Whether that buffer lists this unit.</param>
        /// <param name="controllerParked">Whether the controller is a parked train.</param>
        /// <param name="unitParked">Whether this unit is a parked train.</param>
        /// <returns><see langword="true"/> when the membership evidence is inconsistent.</returns>
        internal static bool IsMembershipMismatch(
            bool controllerHasLayout,
            bool layoutContainsUnit,
            bool controllerParked,
            bool unitParked)
        {
            return !controllerHasLayout
                || !layoutContainsUnit
                || (controllerParked && !unitParked);
        }

        /// <summary>
        /// Determines whether a unit must be cleaned together with a deleted parent through its controller link.
        /// </summary>
        /// <param name="parent">The vehicle scheduled for cleanup.</param>
        /// <param name="unit">The candidate unit.</param>
        /// <param name="unitController">The candidate's Controller.m_Controller.</param>
        /// <returns><see langword="true"/> when the unit is a different entity controlled by the parent.</returns>
        internal static bool IsControlledBy(Unity.Entities.Entity parent, Unity.Entities.Entity unit, Unity.Entities.Entity unitController)
        {
            return parent != Unity.Entities.Entity.Null && unit != parent && unitController == parent;
        }

        /// <summary>
        /// Evaluates one scan of a train unit and updates the consecutive-mismatch strike count.
        /// </summary>
        /// <param name="controllerExists">Whether the controller is non-null and exists.</param>
        /// <param name="controllerDeleted">Whether the existing controller carries Deleted.</param>
        /// <param name="controllerIsSelf">Whether the unit controls itself (a lead unit).</param>
        /// <param name="mismatch">Result of <see cref="IsMembershipMismatch"/>; ignored for invalid controllers or self.</param>
        /// <param name="strikes">Persistent strike count, updated in place.</param>
        /// <returns><see langword="true"/> when the unit should be marked for cleanup.</returns>
        internal static bool Evaluate(
            bool controllerExists,
            bool controllerDeleted,
            bool controllerIsSelf,
            bool mismatch,
            ref int strikes)
        {
            if (IsControllerInvalid(controllerExists, controllerDeleted))
                return true;

            if (controllerIsSelf || !mismatch)
            {
                strikes = 0;
                return false;
            }

            strikes++;
            return strikes >= RequiredOrphanStrikes;
        }
    }
}
