using System.Text.Json;
using System.Text.Json.Serialization;
using Citiz.Learning;
using Citiz.Localization;

namespace Citiz.SharedUI.Services;

/// <summary>What the learner told Citiz about their exam. All optional; nothing here identifies a person.</summary>
/// <param name="FilingDate">When they filed Form N-400, if they know it.</param>
/// <param name="VersionId">An explicit version choice, which wins over the filing date.</param>
/// <param name="SeniorConsideration">Whether they qualify for the 65/20 special consideration.</param>
/// <param name="InterviewDate">When their naturalization interview is, if USCIS already scheduled it. Only used for the countdown on Home — never the exam version, which is decided by <paramref name="FilingDate"/>.</param>
public sealed record ExamSettings(DateOnly? FilingDate, string? VersionId, bool SeniorConsideration, DateOnly? InterviewDate = null)
{
    /// <summary>No choices made yet.</summary>
    public static ExamSettings Empty { get; } = new(null, null, false, null);
}

/// <summary>Source-generated serializer metadata for the settings kept in localStorage.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ExamSettings))]
[JsonSerializable(typeof(LanguageProfile))]
public sealed partial class WebJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Everything Citiz remembers about the learner, kept in the browser's localStorage: language
/// profile, exam settings and the progress ledger. The learner can export it as a file or delete
/// it, and nothing in it ever leaves the device.
/// </summary>
public sealed class LearnerState(BrowserStorage storage, LocalizationService localization)
{
    private const string ProfileKey = "citiz.profile";
    private const string ExamKey = "citiz.exam";
    private const string ProgressKey = "citiz.progress";
    private const string KeptProgressKey = "citiz.progress.kept";
    private const string NameKey = "citiz.name";
    private const string ThemeKey = "citiz.theme";
    private const string AudioOfferKey = "citiz.audio.offer";

    // The packs whose one-time offer the learner answered "Not now", kept comma-separated under AudioOfferKey.
    private HashSet<string> dismissedAudioOffers = new(StringComparer.Ordinal);

    // Whether storage held progress the last time this page looked. If it did and now it does not, the
    // learner deleted it from another tab, and this one must not bring it back.
    private bool progressIsStored;

    /// <summary>Raised after settings or progress change.</summary>
    public event Action? Changed;

    /// <summary>The learner's exam settings.</summary>
    public ExamSettings Exam { get; private set; } = ExamSettings.Empty;

    /// <summary>The learner's progress.</summary>
    public ProgressLedger Progress { get; private set; } = new();

    /// <summary>Whether the last attempt to save progress was refused by the browser. Everything practised since is only in this page.</summary>
    public bool ProgressNotSaved { get; private set; }

    /// <summary>Whether there is stored progress this version could not read, set aside instead of written over.</summary>
    public bool HasKeptProgress { get; private set; }

    /// <summary>Whether that happened since the app was opened. The learner is told once; the copy stays available in Settings.</summary>
    public bool SetProgressAsideNow { get; private set; }

    /// <summary>What the learner wants to be called, for the Home greeting. Never sent anywhere.</summary>
    public string? Name { get; private set; }

    /// <summary>The chosen appearance: <c>"light"</c>, <c>"dark"</c>, or <c>null</c> to follow the system.</summary>
    public string? Theme { get; private set; }

    /// <summary>Whether <see cref="InitializeAsync"/> has completed.</summary>
    public bool IsInitialized { get; private set; }

    /// <summary>Whether the learner declined the one-time offer to download <paramref name="packId"/>.</summary>
    public bool IsAudioOfferDismissed(string packId) => dismissedAudioOffers.Contains(packId);

    /// <summary>Remembers that the learner declined the offer to download <paramref name="packId"/> (it stays available in Settings).</summary>
    public async Task DismissAudioOfferAsync(string packId)
    {
        dismissedAudioOffers.Add(packId);
        await storage.SetAsync(AudioOfferKey, string.Join(',', dismissedAudioOffers.Order(StringComparer.Ordinal)));
        Changed?.Invoke();
    }

    /// <summary>Loads everything from localStorage and applies the language profile (browser language on first visit).</summary>
    public async Task InitializeAsync()
    {
        if (IsInitialized)
        {
            return;
        }

        var profileJson = await storage.GetAsync(ProfileKey);
        var profile = Deserialize(profileJson, WebJsonContext.Default.LanguageProfile)
            ?? LanguageProfile.ForInterface(SupportedLanguages.NormalizeBrowserLanguage(await storage.GetBrowserLanguageAsync()));

        await localization.InitializeAsync(profile);
        await ApplyDocumentLanguageAsync();

        Exam = Deserialize(await storage.GetAsync(ExamKey), WebJsonContext.Default.ExamSettings) ?? ExamSettings.Empty;
        await LoadProgressAsync();
        Name = NormalizeName(await storage.GetAsync(NameKey));

        var theme = await storage.GetAsync(ThemeKey);
        Theme = theme is "light" or "dark" ? theme : null;
        dismissedAudioOffers = ParseDismissedAudioOffers(await storage.GetAsync(AudioOfferKey));

        IsInitialized = true;
        Changed?.Invoke();
    }

    /// <summary>Changes the learner's name (used only for the Home greeting) and remembers it.</summary>
    public async Task SetNameAsync(string? name)
    {
        Name = NormalizeName(name);
        if (Name is null)
        {
            await storage.RemoveAsync(NameKey);
        }
        else
        {
            await storage.SetAsync(NameKey, Name);
        }

        Changed?.Invoke();
    }

    /// <summary>Changes the appearance (<c>"light"</c>, <c>"dark"</c>, or <c>null</c> for system) and applies it immediately.</summary>
    public async Task SetThemeAsync(string? theme)
    {
        Theme = theme is "light" or "dark" ? theme : null;
        if (Theme is null)
        {
            await storage.RemoveAsync(ThemeKey);
        }
        else
        {
            await storage.SetAsync(ThemeKey, Theme);
        }

        await storage.ApplyThemeAsync(Theme);
        Changed?.Invoke();
    }

    /// <summary>Changes the language profile and remembers it.</summary>
    public async Task SetLanguageProfileAsync(LanguageProfile profile)
    {
        await localization.SetProfileAsync(profile);
        await storage.SetAsync(ProfileKey, JsonSerializer.Serialize(localization.Profile, WebJsonContext.Default.LanguageProfile));
        await ApplyDocumentLanguageAsync();
        Changed?.Invoke();
    }

    /// <summary>Changes the exam settings and remembers them.</summary>
    public async Task SetExamAsync(ExamSettings settings)
    {
        Exam = settings;
        await storage.SetAsync(ExamKey, JsonSerializer.Serialize(settings, WebJsonContext.Default.ExamSettings));
        Changed?.Invoke();
    }

    /// <summary>Records one practice attempt and persists the ledger.</summary>
    public async Task RecordAsync(string itemId, bool correct)
    {
        await TakeStoredProgressAsync();
        Progress.Record(itemId, correct, DateTimeOffset.UtcNow);
        await SaveProgressAsync();
    }

    /// <summary>The learner's data as a portable JSON document.</summary>
    public string Export() => Progress.ToSnapshot().ToJson();

    /// <summary>The progress that was set aside, exactly as it was found, or <c>null</c>.</summary>
    public ValueTask<string?> ExportKeptAsync() => storage.GetAsync(KeptProgressKey);

    /// <summary>
    /// Adds the progress in a file written by <see cref="Export"/> to what is already here. Nothing is
    /// removed: per item, the copy practised last wins. Returns how reading the file went and how many
    /// items it added or updated.
    /// </summary>
    public async Task<(ProgressReadStatus Status, int Items)> RestoreAsync(string? json)
    {
        var file = ProgressSnapshot.Read(json);
        if (file.Status != ProgressReadStatus.Read)
        {
            return (file.Status, 0);
        }

        await TakeStoredProgressAsync();
        var items = Progress.Merge(file.Snapshot);
        await SaveProgressAsync();
        return (file.Status, items);
    }

    // First load. Progress that a past version set aside comes back by itself once it can be read.
    private async Task LoadProgressAsync()
    {
        Progress = new ProgressLedger();
        await TakeStoredProgressAsync();

        var kept = await storage.GetAsync(KeptProgressKey);
        HasKeptProgress = kept is not null;
        if (ProgressSnapshot.Read(kept) is { Status: ProgressReadStatus.Read } readable)
        {
            Progress.Merge(readable.Snapshot);
            await SaveProgressAsync();
            if (!ProgressNotSaved)
            {
                await storage.RemoveAsync(KeptProgressKey);
                HasKeptProgress = false;
            }
        }
    }

    // Another tab may have saved since this page loaded. Reading before writing keeps both.
    private async Task TakeStoredProgressAsync()
    {
        var json = await storage.GetAsync(ProgressKey);
        if (json is null)
        {
            if (progressIsStored)
            {
                Progress.Clear();
                progressIsStored = false;
            }

            return;
        }

        progressIsStored = true;
        var stored = ProgressSnapshot.Read(json);
        if (!stored.MustBeKept)
        {
            Progress.Merge(stored.Snapshot);
        }
        else if (await SetAsideAsync(json))
        {
            await storage.RemoveAsync(ProgressKey);
            progressIsStored = false;
        }
    }

    // One copy is kept. If there already is one, the longer of the two holds more of the learner's work.
    private async Task<bool> SetAsideAsync(string json)
    {
        var kept = await storage.GetAsync(KeptProgressKey);
        HasKeptProgress = kept?.Length >= json.Length || await storage.SetAsync(KeptProgressKey, json);
        SetProgressAsideNow |= HasKeptProgress;
        return HasKeptProgress;
    }

    private async Task SaveProgressAsync()
    {
        // Something unreadable is still there and could not be set aside: better not saved than deleted.
        var inTheWay = ProgressSnapshot.Read(await storage.GetAsync(ProgressKey)).MustBeKept;
        ProgressNotSaved = inTheWay || !await storage.SetAsync(ProgressKey, Progress.ToSnapshot().ToJson());
        progressIsStored |= !ProgressNotSaved;
        Changed?.Invoke();
    }

    /// <summary>Deletes everything Citiz stored in this browser.</summary>
    public async Task ClearAllAsync()
    {
        await storage.RemoveAsync(ProfileKey);
        await storage.RemoveAsync(ExamKey);
        await storage.RemoveAsync(ProgressKey);
        await storage.RemoveAsync(KeptProgressKey);
        await storage.RemoveAsync(NameKey);
        await storage.RemoveAsync(ThemeKey);
        await storage.RemoveAsync(AudioOfferKey);
        dismissedAudioOffers.Clear();
        Exam = ExamSettings.Empty;
        Progress = new ProgressLedger();
        progressIsStored = false;
        ProgressNotSaved = false;
        HasKeptProgress = false;
        SetProgressAsideNow = false;
        Name = null;
        Theme = null;
        await storage.ApplyThemeAsync(null);
        Changed?.Invoke();
    }

    private ValueTask ApplyDocumentLanguageAsync() =>
        storage.SetDocumentLanguageAsync(localization.Language.Code, localization.Language.HtmlDirection);

    private static string? NormalizeName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    // Until there was more than one offer the key held "dismissed", and the only pack ever offered was
    // the official 2008 recordings: that answer still stands for that pack, and for no other.
    private static HashSet<string> ParseDismissedAudioOffers(string? value) => value == "dismissed"
        ? new HashSet<string>(StringComparer.Ordinal) { "uscis-2008" }
        : new HashSet<string>((value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);

    private static T? Deserialize<T>(string? json, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, typeInfo);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
