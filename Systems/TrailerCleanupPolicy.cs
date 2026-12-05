using System;
using Unity.Entities;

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

        /// <summary>
        /// Determines whether an attached or owner-linked trailer belongs to a vehicle being cleaned.
        /// </summary>
        /// <param name="parent">The vehicle scheduled for cleanup.</param>
        /// <param name="attachedParent">The entity referenced by the trailer's attachment, if any.</param>
        /// <param name="owner">The entity referenced by the trailer's owner, if any.</param>
        /// <returns><see langword="true"/> when either relationship points to the vehicle.</returns>
        internal static bool IsLinkedToParent(Entity parent, Entity attachedParent, Entity owner)
        {
            return attachedParent == parent || owner == parent;
        }

        /// <summary>
        /// Determines whether a prefab name identifies a trailer prop.
        /// </summary>
        /// <param name="prefabName">The prefab name to inspect.</param>
        /// <returns><see langword="true"/> when the name contains "trailer", ignoring case.</returns>
        internal static bool IsTrailerPrefabName(string prefabName)
        {
            return !string.IsNullOrEmpty(prefabName)
                && prefabName.IndexOf("trailer", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
