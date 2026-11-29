namespace StuckEntityCleaner.Systems
{
    internal static class TrailerCleanupPolicy
    {
        /// <summary>
        /// Determines whether an attached trailer's parent is missing or scheduled for cleanup.
        /// </summary>
        /// <param name="parentExists">Whether the parent entity still exists.</param>
        /// <param name="parentDeleted">Whether the existing parent is scheduled for cleanup.</param>
        /// <returns><see langword="true"/> when the trailer is orphaned.</returns>
        internal static bool IsOrphaned(bool parentExists, bool parentDeleted)
        {
            return !parentExists || parentDeleted;
        }
    }
}
