namespace Citiz.Learning.Tests;

public sealed class ProgressLedgerTests
{
    private static readonly DateTimeOffset Day0 = new(2026, 8, 25, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 14)]
    [InlineData(9, 14)]
    public void Interval_grows_with_the_streak_and_caps(int streak, int days) =>
        Assert.Equal(TimeSpan.FromDays(days), ReviewScheduler.IntervalFor(streak));

    [Fact]
    public void A_miss_resets_the_streak_and_brings_the_item_back_tomorrow()
    {
        var ledger = new ProgressLedger();

        ledger.Record("2025-002", correct: true, Day0);
        ledger.Record("2025-002", correct: true, Day0.AddDays(2));
        var after = ledger.Record("2025-002", correct: false, Day0.AddDays(6));

        Assert.Equal(3, after.Attempts);
        Assert.Equal(2, after.Correct);
        Assert.Equal(0, after.Streak);
        Assert.Equal(Day0.AddDays(7), after.NextReviewAt);
        Assert.False(after.IsMastered);
    }

    [Fact]
    public void Three_in_a_row_is_mastery()
    {
        var ledger = new ProgressLedger();

        ledger.Record("q", true, Day0);
        ledger.Record("q", true, Day0.AddDays(2));
        var third = ledger.Record("q", true, Day0.AddDays(6));

        Assert.True(third.IsMastered);
        Assert.Equal(1, ledger.MasteredCount);
        Assert.Equal(Day0.AddDays(14), third.NextReviewAt);
    }

    [Fact]
    public void Due_and_weakest_are_ordered_usefully()
    {
        var ledger = new ProgressLedger();
        ledger.Record("late", false, Day0.AddDays(-10));
        ledger.Record("soon", true, Day0.AddDays(-3));
        ledger.Record("future", true, Day0);
        ledger.Record("strong", true, Day0);
        ledger.Record("strong", true, Day0);
        ledger.Record("strong", true, Day0);

        var due = ledger.Due(Day0);
        var weakest = ledger.Weakest(2);

        Assert.Equal(["late", "soon"], due.Select(i => i.ItemId));
        Assert.Equal("late", weakest[0].ItemId);
        Assert.DoesNotContain(weakest, i => i.ItemId == "strong");
    }

    [Fact]
    public void Snapshot_round_trips_through_json()
    {
        var ledger = new ProgressLedger();
        ledger.Record("a", true, Day0);
        ledger.Record("b", false, Day0);

        var json = ledger.ToSnapshot().ToJson();
        var restored = new ProgressLedger(ProgressSnapshot.FromJson(json));

        Assert.Equal(2, restored.SeenCount);
        Assert.Equal(ledger.Get("a"), restored.Get("a"));
        Assert.Equal(ledger.Get("b"), restored.Get("b"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{ "version": 99, "items": [] }""")]
    public void Unreadable_snapshots_become_an_empty_ledger_rather_than_an_exception(string? json)
    {
        var snapshot = ProgressSnapshot.FromJson(json);

        Assert.Empty(snapshot.Items);
        Assert.Equal(0, new ProgressLedger(snapshot).SeenCount);
    }

    [Theory]
    [InlineData(null, ProgressReadStatus.Nothing)]
    [InlineData("  ", ProgressReadStatus.Nothing)]
    [InlineData("""{ "version": 1, "items": [] }""", ProgressReadStatus.Read)]
    [InlineData("""{ "version": 99, "items": [] }""", ProgressReadStatus.NewerVersion)]
    [InlineData("not json", ProgressReadStatus.Unreadable)]
    [InlineData("null", ProgressReadStatus.Unreadable)]
    [InlineData("""{ "items": [] }""", ProgressReadStatus.Unreadable)]
    [InlineData("""{ "version": 1, "items": null }""", ProgressReadStatus.Unreadable)]
    [InlineData("""{ "version": 1, "items": [null] }""", ProgressReadStatus.Unreadable)]
    [InlineData("""{ "version": 1, "items": [{ "itemId": "q", "attempts": 1, "correct": 1, "streak": -1, "lastPracticedAt": "2026-12-01T00:00:00Z", "nextReviewAt": "2026-12-02T00:00:00Z" }] }""", ProgressReadStatus.Unreadable)]
    public void Reading_says_whether_there_was_nothing_or_something_it_could_not_read(string? json, ProgressReadStatus expected)
    {
        var result = ProgressSnapshot.Read(json);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected is ProgressReadStatus.Unreadable or ProgressReadStatus.NewerVersion, result.MustBeKept);
    }

    [Fact]
    public void Merging_another_copy_keeps_the_latest_practice_of_each_item_and_removes_nothing()
    {
        var mine = new ProgressLedger();
        mine.Record("both, mine is newer", true, Day0.AddDays(2));
        mine.Record("both, theirs is newer", true, Day0);
        mine.Record("only mine", true, Day0);
        var theirs = new ProgressLedger();
        theirs.Record("both, mine is newer", false, Day0);
        theirs.Record("both, theirs is newer", false, Day0.AddDays(2));
        theirs.Record("only theirs", true, Day0);

        var changed = mine.Merge(theirs.ToSnapshot());

        Assert.Equal(2, changed);
        Assert.Equal(4, mine.SeenCount);
        Assert.Equal(1, mine.Get("both, mine is newer")!.Streak);
        Assert.Equal(0, mine.Get("both, theirs is newer")!.Streak);
        Assert.Equal(0, mine.Merge(theirs.ToSnapshot()));
    }

    [Fact]
    public void Practising_the_same_cards_every_day_counts_every_day()
    {
        var ledger = new ProgressLedger();
        for (var day = 0; day < 5; day++)
        {
            ledger.Record("2025-001", true, Day0.AddDays(day));
            ledger.Record("2025-002", false, Day0.AddDays(day));
        }

        var today = DateOnly.FromDateTime(Day0.DateTime).AddDays(4);

        Assert.Equal(5, ledger.StreakOn(today));
        Assert.Equal(5, ledger.Days.Count);
        Assert.Equal(5, new ProgressLedger(ProgressSnapshot.FromJson(ledger.ToSnapshot().ToJson())).StreakOn(today));
    }

    [Theory]
    [InlineData(0, 3)] // practised today
    [InlineData(1, 3)] // not yet today: the streak still stands
    [InlineData(2, 0)] // a whole day went by
    public void A_streak_stands_until_a_whole_day_goes_by(int daysLater, int expected)
    {
        var ledger = new ProgressLedger();
        ledger.Record("a", true, Day0.AddDays(-2));
        ledger.Record("b", true, Day0.AddDays(-1));
        ledger.Record("c", true, Day0);

        Assert.Equal(expected, ledger.StreakOn(DateOnly.FromDateTime(Day0.DateTime).AddDays(daysLater)));
    }

    [Fact]
    public void The_day_is_the_learners_own_not_the_one_in_utc()
    {
        var ledger = new ProgressLedger();

        ledger.Record("a", true, new DateTimeOffset(2026, 12, 24, 22, 30, 0, TimeSpan.FromHours(-5)));

        Assert.Equal(new DateOnly(2026, 12, 24), Assert.Single(ledger.Days));
    }

    [Fact]
    public void Progress_saved_before_days_were_kept_starts_from_the_last_practice_of_each_item()
    {
        var ledger = new ProgressLedger();
        ledger.Record("a", true, Day0.AddDays(-1));
        ledger.Record("b", true, Day0);
        var old = ledger.ToSnapshot() with { Days = null };

        Assert.Equal(2, new ProgressLedger(old).StreakOn(DateOnly.FromDateTime(Day0.DateTime)));
    }

    [Fact]
    public void Merging_joins_the_days_of_both_copies()
    {
        var mine = new ProgressLedger();
        mine.Record("a", true, Day0);
        var theirs = new ProgressLedger();
        theirs.Record("a", true, Day0.AddDays(-1));

        mine.Merge(theirs.ToSnapshot());

        Assert.Equal(2, mine.StreakOn(DateOnly.FromDateTime(Day0.DateTime)));
    }

    [Fact]
    public void Clear_forgets_everything()
    {
        var ledger = new ProgressLedger();
        ledger.Record("a", true, Day0);

        ledger.Clear();

        Assert.Equal(0, ledger.SeenCount);
        Assert.Empty(ledger.Days);
        Assert.Null(ledger.Get("a"));
    }
}
