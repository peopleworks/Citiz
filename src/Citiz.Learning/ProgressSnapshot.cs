using System.Text.Json;
using System.Text.Json.Serialization;

namespace Citiz.Learning;

/// <summary>
/// The persisted form of a <see cref="ProgressLedger"/>. Versioned so a future change to
/// <see cref="ItemProgress"/> can migrate old browser data instead of discarding it. This is also
/// the export format: the learner can download it and take it elsewhere.
/// </summary>
/// <param name="Version">Schema version; currently <see cref="CurrentVersion"/>.</param>
/// <param name="Items">Progress per item.</param>
/// <param name="Days">The days on which the learner practised, by their own calendar. <c>null</c> in snapshots written before days were kept.</param>
public sealed record ProgressSnapshot(int Version, IReadOnlyList<ItemProgress> Items, IReadOnlyList<DateOnly>? Days = null)
{
    /// <summary>The schema version written by this build.</summary>
    public const int CurrentVersion = 1;

    /// <summary>An empty snapshot.</summary>
    public static ProgressSnapshot Empty { get; } = new(CurrentVersion, []);

    /// <summary>Serializes to JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, LearningJsonContext.Default.ProgressSnapshot);

    /// <summary>Parses JSON written by <see cref="ToJson"/>. Returns <see cref="Empty"/> for null, blank or unreadable input rather than throwing. A caller that is going to write over what it read must use <see cref="Read"/>, which says which of those it was.</summary>
    public static ProgressSnapshot FromJson(string? json) => Read(json).Snapshot;

    /// <summary>
    /// Parses JSON written by <see cref="ToJson"/> and says how it went. "Nothing was stored" and "there
    /// is something here I cannot read" are different answers: after the second one, saving over it
    /// would delete a learner's progress.
    /// </summary>
    public static ProgressReadResult Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new(ProgressReadStatus.Nothing, Empty);
        }

        ProgressSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize(json, LearningJsonContext.Default.ProgressSnapshot);
        }
        catch (JsonException)
        {
            return new(ProgressReadStatus.Unreadable, Empty);
        }

        if (snapshot?.Version > CurrentVersion)
        {
            return new(ProgressReadStatus.NewerVersion, Empty);
        }

        return snapshot is { Version: > 0, Items: not null } && snapshot.Items.All(IsSound)
            ? new(ProgressReadStatus.Read, snapshot)
            : new(ProgressReadStatus.Unreadable, Empty);
    }

    // The file can come from outside (the learner restores it), so the values the scheduler relies on are checked.
    private static bool IsSound(ItemProgress? item) =>
        item is { Attempts: >= 0, Streak: >= 0, Correct: >= 0 } && item.Correct <= item.Attempts && !string.IsNullOrWhiteSpace(item.ItemId);
}

/// <summary>How reading a <see cref="ProgressSnapshot"/> went.</summary>
public enum ProgressReadStatus
{
    /// <summary>There was nothing to read: a new learner, or progress that was deleted.</summary>
    Nothing,

    /// <summary>The snapshot was read.</summary>
    Read,

    /// <summary>There is something, but it is not a progress snapshot this build understands: cut short, damaged, or another kind of file.</summary>
    Unreadable,

    /// <summary>It was written by a newer version of Citiz.</summary>
    NewerVersion,
}

/// <summary>The outcome of <see cref="ProgressSnapshot.Read"/>.</summary>
/// <param name="Status">How it went.</param>
/// <param name="Snapshot">What was read; <see cref="ProgressSnapshot.Empty"/> unless <paramref name="Status"/> is <see cref="ProgressReadStatus.Read"/>.</param>
public sealed record ProgressReadResult(ProgressReadStatus Status, ProgressSnapshot Snapshot)
{
    /// <summary>Whether there is something stored that this build cannot read, and must not write over.</summary>
    public bool MustBeKept => Status is ProgressReadStatus.Unreadable or ProgressReadStatus.NewerVersion;
}

/// <summary>Source-generated serializer metadata for progress data.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ProgressSnapshot))]
public sealed partial class LearningJsonContext : JsonSerializerContext
{
}
