using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ordered, stable-ID objective copy used by desktop notifications.
/// </summary>
[CreateAssetMenu(fileName = "ObjectivesCatalog", menuName = "Desktop/Objectives Catalog")]
public sealed class ObjectivesCatalog : ScriptableObject
{
    [Header("Objectives")]
    [Tooltip("Objectives in notification order. Entries with a missing ID, title, or message are ignored.")]
    [SerializeField] private List<ObjectiveEntry> objectives = new List<ObjectiveEntry>();

    /// <summary>
    /// Gets the number of serialized objective entries, including invalid entries.
    /// </summary>
    public int Count => objectives == null ? 0 : objectives.Count;

    /// <summary>
    /// Gets the valid objective at the requested catalog index.
    /// </summary>
    /// <param name="index">Zero-based position in the authored notification order.</param>
    /// <param name="objective">The objective when the index contains a valid entry; otherwise null.</param>
    /// <returns>True when a valid objective exists at the index.</returns>
    public bool TryGetObjectiveAt(int index, out ObjectiveEntry objective)
    {
        objective = null;
        if (objectives == null || index < 0 || index >= objectives.Count)
        {
            return false;
        }

        ObjectiveEntry candidate = objectives[index];
        if (candidate == null || !candidate.IsValid)
        {
            return false;
        }

        objective = candidate;
        return true;
    }

    /// <summary>
    /// Finds the first valid objective with the requested stable ID.
    /// </summary>
    /// <param name="stableId">The stable ID to find.</param>
    /// <param name="objective">The matching objective, or null when none is found.</param>
    /// <returns>True when a valid objective with that ID exists.</returns>
    public bool TryGetObjective(string stableId, out ObjectiveEntry objective)
    {
        objective = null;
        if (objectives == null || string.IsNullOrWhiteSpace(stableId))
        {
            return false;
        }

        string requestedId = stableId.Trim();
        for (int index = 0; index < objectives.Count; index++)
        {
            ObjectiveEntry candidate = objectives[index];
            if (candidate != null && candidate.IsValid &&
                string.Equals(candidate.StableId, requestedId, StringComparison.Ordinal))
            {
                objective = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A single notification entry with a stable database ID and display copy.
    /// </summary>
    [Serializable]
    public sealed class ObjectiveEntry
    {
        [Header("Identity")]
        [Tooltip("Stable, unique ID persisted for this objective across game updates.")]
        [SerializeField] private string stableId;

        [Header("Notification Copy")]
        [Tooltip("Title displayed when this objective notification is opened.")]
        [SerializeField] private string title;

        [Tooltip("Message displayed when this objective notification is opened.")]
        [TextArea(2, 5)]
        [SerializeField] private string message;

        /// <summary>
        /// Gets the trimmed stable database ID, or an empty string when unset.
        /// </summary>
        public string StableId => string.IsNullOrWhiteSpace(stableId) ? string.Empty : stableId.Trim();

        /// <summary>
        /// Gets the authored title, or an empty string when unset.
        /// </summary>
        public string Title => title ?? string.Empty;

        /// <summary>
        /// Gets the authored message, or an empty string when unset.
        /// </summary>
        public string Message => message ?? string.Empty;

        /// <summary>
        /// Indicates whether this entry has a stable ID and non-empty display copy.
        /// </summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(StableId) &&
                               !string.IsNullOrWhiteSpace(Title) &&
                               !string.IsNullOrWhiteSpace(Message);
    }
}
