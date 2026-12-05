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
        /// Determines whether a vehicle-backed trailer has no live parent relationship.
        /// </summary>
        /// <param name="hasTrailerPrefabData">Whether the referenced prefab is a trailer prefab.</param>
        /// <param name="hasController">Whether the trailer has a controller component.</param>
        /// <param name="isWorkVehicle">Whether the entity is a self-propelled work vehicle.</param>
        /// <param name="controllerExists">Whether the controller reference points to an existing entity.</param>
        /// <param name="controllerDeleted">Whether the referenced controller is scheduled for cleanup.</param>
        /// <param name="hasLiveParentLink">Whether an attached or owner link points to a live entity.</param>
        /// <returns><see langword="true"/> when the trailer is structurally orphaned.</returns>
        internal static bool IsOrphanedVehicleTrailer(
            bool hasTrailerPrefabData,
            bool hasController,
            bool isWorkVehicle,
            bool controllerExists,
            bool controllerDeleted,
            bool hasLiveParentLink)
        {
            return hasTrailerPrefabData
                && hasController
                && !isWorkVehicle
                && !hasLiveParentLink
                && IsOrphaned(controllerExists, controllerDeleted);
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
