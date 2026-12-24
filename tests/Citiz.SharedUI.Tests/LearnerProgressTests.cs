using Citiz.Learning;
using Citiz.Localization;
using Citiz.SharedUI.Services;

namespace Citiz.SharedUI.Tests;

/// <summary>
/// There is no server copy of what a learner has practised: if this browser loses it, it is gone. Each
/// test here is a way in which it used to be lost without a word.
/// </summary>
public sealed class LearnerProgressTests
{
    private const string Key = "citiz.progress";
    private const string KeptKey = "citiz.progress.kept";

    private readonly FakeBrowser _browser = new();

    [Theory]
    [InlineData("newer")]
    [InlineData("cut")]
    [InlineData("null items")]
    public async Task Progress_that_cannot_be_read_is_set_aside_and_never_written_over(string kind)
    {
        var original = kind switch
        {
            "newer" => Saved(120).Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal),
            "cut" => Saved(120)[..^20],
            _ => """{ "version": 1, "items": null }""",
        };
        _browser.Storage[Key] = original;

        var learner = await OpenAsync();
        await learner.RecordAsync("2025-001", true);

        Assert.True(learner.HasKeptProgress);
        Assert.Equal(original, _browser.Storage[KeptKey]);
        Assert.Equal(original, await learner.ExportKeptAsync());
        Assert.Equal(1, Stored().Items.Count);
        Assert.False(learner.ProgressNotSaved);

        // Told once; the next visit only offers the copy in Settings.
        Assert.True(learner.SetProgressAsideNow);
        var nextVisit = await OpenAsync();
        Assert.True(nextVisit.HasKeptProgress);
        Assert.False(nextVisit.SetProgressAsideNow);
    }

    [Fact]
    public async Task What_was_set_aside_comes_back_as_soon_as_it_can_be_read()
    {
        _browser.Storage[Key] = Saved(1);
        _browser.Storage[KeptKey] = Saved(120);

        var learner = await OpenAsync();

        Assert.Equal(120, learner.Progress.SeenCount);
        Assert.Equal(120, Stored().Items.Count);
        Assert.False(learner.HasKeptProgress);
        Assert.False(_browser.Storage.ContainsKey(KeptKey));
    }

    [Fact]
    public async Task Two_tabs_keep_what_each_one_practised()
    {
        var first = await OpenAsync();
        var second = await OpenAsync();

        await first.RecordAsync("2025-001", true);
        await first.RecordAsync("2025-002", true);
        await second.RecordAsync("2025-003", false);

        Assert.Equal(["2025-001", "2025-002", "2025-003"], Stored().Items.Select(i => i.ItemId));
    }

    [Fact]
    public async Task Deleting_everything_in_one_tab_is_not_undone_by_another()
    {
        _browser.Storage[Key] = Saved(5);
        var first = await OpenAsync();
        var second = await OpenAsync();

        await first.ClearAllAsync();
        await second.RecordAsync("2025-100", true);

        Assert.Equal("2025-100", Assert.Single(Stored().Items).ItemId);
    }

    [Fact]
    public async Task A_full_store_is_reported_and_the_page_keeps_the_progress()
    {
        var learner = await OpenAsync();
        _browser.Capacity = 10;

        await learner.RecordAsync("2025-001", true);

        Assert.True(learner.ProgressNotSaved);
        Assert.Equal(1, ProgressSnapshot.Read(learner.Export()).Snapshot.Items.Count);

        _browser.Capacity = int.MaxValue;
        await learner.RecordAsync("2025-002", true);

        Assert.False(learner.ProgressNotSaved);
        Assert.Equal(2, Stored().Items.Count);
    }

    [Fact]
    public async Task Unreadable_progress_with_no_room_for_a_copy_stays_where_it_is()
    {
        var original = Saved(120)[..^20];
        _browser.Storage[Key] = original;
        _browser.Capacity = original.Length + 50;

        var learner = await OpenAsync();
        await learner.RecordAsync("2025-001", true);

        Assert.Equal(original, _browser.Storage[Key]);
        Assert.True(learner.ProgressNotSaved);
    }

    [Fact]
    public async Task A_downloaded_file_restores_on_a_new_device_and_adds_to_what_is_there()
    {
        var file = Saved(120);
        var learner = await OpenAsync();
        await learner.RecordAsync("w-citizen", true);

        var (status, items) = await learner.RestoreAsync(file);

        Assert.Equal((ProgressReadStatus.Read, 120), (status, items));
        Assert.Equal(121, Stored().Items.Count);
    }

    [Theory]
    [InlineData("""{ "name": "something else" }""", ProgressReadStatus.Unreadable)]
    [InlineData("""{ "version": 99, "items": [] }""", ProgressReadStatus.NewerVersion)]
    [InlineData("", ProgressReadStatus.Nothing)]
    public async Task A_file_that_is_not_progress_changes_nothing(string file, ProgressReadStatus expected)
    {
        _browser.Storage[Key] = Saved(3);
        var learner = await OpenAsync();

        var (status, _) = await learner.RestoreAsync(file);

        Assert.Equal(expected, status);
        Assert.Equal(3, Stored().Items.Count);
        Assert.False(_browser.Storage.ContainsKey(KeptKey));
    }

    [Fact]
    public async Task Deleting_everything_includes_the_copy_that_was_set_aside()
    {
        _browser.Storage[Key] = "not json";
        var learner = await OpenAsync();
        Assert.True(learner.HasKeptProgress);

        await learner.ClearAllAsync();

        Assert.Empty(_browser.Storage);
        Assert.False(learner.HasKeptProgress);
    }

    private ProgressSnapshot Stored() => ProgressSnapshot.Read(_browser.Storage[Key]).Snapshot;

    private static string Saved(int items)
    {
        var ledger = new ProgressLedger();
        foreach (var number in Enumerable.Range(1, items))
        {
            ledger.Record($"2025-{number:000}", true, new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        }

        return ledger.ToSnapshot().ToJson();
    }

    private async Task<LearnerState> OpenAsync()
    {
        var learner = new LearnerState(new BrowserStorage(_browser), new LocalizationService(new NoTranslations()));
        await learner.InitializeAsync();
        return learner;
    }

    private sealed class NoTranslations : ITranslationCatalogLoader
    {
        public Task<TranslationCatalog?> LoadAsync(string culture, CancellationToken cancellationToken = default) => Task.FromResult<TranslationCatalog?>(null);
    }
}
