namespace Citiz.Learning;

/// <summary>
/// The learner's progress across every item, in memory. Hosts persist it through
/// <see cref="ToSnapshot"/> and restore it through the snapshot constructor; in the browser that is
/// <c>localStorage</c>, and nothing leaves the device.
/// </summary>
public sealed class ProgressLedger
{
    private readonly Dictionary<string, ItemProgress> _items = new(StringComparer.Ordinal);

    // Kept apart from the items: an item only remembers the last time it was practised, so practising
    // it again today would erase yesterday from any count of days taken from the items.
    private readonly SortedSet<DateOnly> _days = [];

    /// <summary>Creates an empty ledger.</summary>
    public ProgressLedger()
    {
    }

    /// <summary>Restores a ledger from a snapshot.</summary>
    public ProgressLedger(ProgressSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        foreach (var item in snapshot.Items)
        {
            _items[item.ItemId] = item;
        }

        _days.UnionWith(DaysOf(snapshot));
    }

    /// <summary>Every item practised at least once.</summary>
    public IReadOnlyCollection<ItemProgress> Items => _items.Values;

    /// <summary>The days on which something was practised, by the learner's own calendar, oldest first.</summary>
    public IReadOnlyCollection<DateOnly> Days => _days;

    /// <summary>Items practised at least once.</summary>
    public int SeenCount => _items.Count;

    /// <summary>Items answered correctly <see cref="ItemProgress.MasteryStreak"/> times in a row.</summary>
    public int MasteredCount => _items.Values.Count(i => i.IsMastered);

    /// <summary>Progress for one item, or <c>null</c> if never practised.</summary>
    public ItemProgress? Get(string itemId) => _items.GetValueOrDefault(itemId);

    /// <summary>
    /// Days in a row with practice, counting back from <paramref name="today"/>. A day that has not been
    /// practised yet does not break the streak: until it ends, yesterday's still stands.
    /// </summary>
    public int StreakOn(DateOnly today)
    {
        var day = _days.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (_days.Contains(day))
        {
            streak++;
            day = day.AddDays(-1);
        }

        return streak;
    }

    /// <summary>Records one attempt and reschedules the item.</summary>
    /// <param name="itemId">Content id of the item.</param>
    /// <param name="correct">Whether the answer was accepted.</param>
    /// <param name="now">The learner's own clock: its date is the day that counts as practised.</param>
    public ItemProgress Record(string itemId, bool correct, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);

        var previous = _items.GetValueOrDefault(itemId);
        var streak = correct ? (previous?.Streak ?? 0) + 1 : 0;

        var updated = new ItemProgress(
            itemId,
            (previous?.Attempts ?? 0) + 1,
            (previous?.Correct ?? 0) + (correct ? 1 : 0),
            streak,
            now,
            ReviewScheduler.Next(now, streak));

        _items[itemId] = updated;
        _days.Add(DateOnly.FromDateTime(now.DateTime));
        return updated;
    }

    /// <summary>
    /// Adds another copy of the same learner's progress to this one: a second tab, or a file they saved.
    /// Per item, the copy practised last wins; nothing is ever removed. Returns how many items changed.
    /// </summary>
    public int Merge(ProgressSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var changed = 0;
        foreach (var item in other.Items)
        {
            if (!_items.TryGetValue(item.ItemId, out var mine)
                || item.LastPracticedAt > mine.LastPracticedAt
                || (item.LastPracticedAt == mine.LastPracticedAt && item.Attempts > mine.Attempts))
            {
                _items[item.ItemId] = item;
                changed++;
            }
        }

        _days.UnionWith(DaysOf(other));
        return changed;
    }

    /// <summary>Items due for review at <paramref name="now"/>, most overdue first.</summary>
    public IReadOnlyList<ItemProgress> Due(DateTimeOffset now) =>
        _items.Values.Where(i => i.IsDue(now)).OrderBy(i => i.NextReviewAt).ToList();

    /// <summary>Items the learner has missed more often than not, weakest first.</summary>
    public IReadOnlyList<ItemProgress> Weakest(int count) =>
        _items.Values.Where(i => i.Attempts > 0 && !i.IsMastered).OrderBy(i => i.Accuracy).ThenByDescending(i => i.Attempts).Take(count).ToList();

    /// <summary>Forgets everything. The learner owns their data; this is the delete button.</summary>
    public void Clear()
    {
        _items.Clear();
        _days.Clear();
    }

    /// <summary>A serializable copy of the ledger.</summary>
    public ProgressSnapshot ToSnapshot() => new(ProgressSnapshot.CurrentVersion, _items.Values.OrderBy(i => i.ItemId, StringComparer.Ordinal).ToList(), [.. _days]);

    // Before days were kept, the last time each item was practised is all there is to go by.
    private static IEnumerable<DateOnly> DaysOf(ProgressSnapshot snapshot) =>
        snapshot.Days ?? snapshot.Items.Select(i => DateOnly.FromDateTime(i.LastPracticedAt.LocalDateTime));
}
