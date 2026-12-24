using Citiz.Core.Content;

namespace Citiz.Core.Exams;

/// <summary>Who an answer depends on: a federal officeholder, or something that varies per state or congressional district.</summary>
public enum DynamicAnswerScope
{
    /// <summary>One answer for everyone, e.g. the President.</summary>
    Federal,

    /// <summary>Depends on the learner's state, e.g. the governor or a senator.</summary>
    State,

    /// <summary>Depends on the learner's congressional district, e.g. their representative.</summary>
    District,
}

/// <summary>
/// The current answer to a question whose official answer changes with elections and appointments.
/// Kept apart from the question bank so it can be re-verified on its own cadence, and so the bank
/// itself never has to change when an office changes hands.
/// </summary>
/// <param name="Key">Identifier referenced by <see cref="CivicsQuestion.DynamicAnswerKey"/>, e.g. <c>president</c>.</param>
/// <param name="Office">The office, as the learner would name it.</param>
/// <param name="Scope">Whether the answer is federal, per state or per district.</param>
/// <param name="Holder">Current officeholder for federal scope; <c>null</c> when the answer varies by learner.</param>
/// <param name="AcceptedAnswers">Forms of the name that would be accepted, most complete first.</param>
/// <param name="Since">When the current holder took office.</param>
/// <param name="VerifiedOn">When a maintainer last confirmed the holder against the source.</param>
/// <param name="LookupHint">For state and district scope: where the learner can find their own answer.</param>
/// <param name="ReviewStatus">Editorial state of this entry.</param>
/// <param name="Sources">Official sources for the current holder.</param>
/// <param name="ChangeExpectedOn">The next date on which the office is filled again, when the calendar already says so (a new Congress, an inauguration); <c>null</c> when no date is known. From that date on, an entry verified before it no longer states an answer; see <see cref="AsOf"/>.</param>
/// <param name="LastVerifiedHolder">Set only by <see cref="AsOf"/>: the holder this entry stated until its date passed, so the interface can say what was last verified without presenting it as the answer.</param>
public sealed record DynamicAnswer(
    string Key,
    string Office,
    DynamicAnswerScope Scope,
    string? Holder,
    IReadOnlyList<string> AcceptedAnswers,
    DateOnly? Since,
    DateOnly? VerifiedOn,
    string? LookupHint,
    ReviewStatus ReviewStatus,
    IReadOnlyList<SourceReference> Sources,
    DateOnly? ChangeExpectedOn = null,
    string? LastVerifiedHolder = null)
{
    /// <summary>Whether Citiz can state the answer itself rather than pointing the learner to a lookup.</summary>
    public bool IsResolved => Holder is not null && AcceptedAnswers.Count > 0;

    /// <summary>
    /// Whether the office was due to be filled again and nobody has verified this entry since. The
    /// holder may well be the same person; the point is that nobody has checked.
    /// </summary>
    public bool IsOverdue(DateOnly today) =>
        ChangeExpectedOn is { } change && today >= change && (VerifiedOn is null || VerifiedOn < change);

    /// <summary>Whether the office is due to be filled again after <paramref name="today"/> but within <paramref name="days"/> days.</summary>
    public bool ChangesWithin(DateOnly today, int days) =>
        ChangeExpectedOn is { } change && change > today && change.DayNumber - today.DayNumber <= days;

    /// <summary>
    /// This entry as it can honestly be stated on <paramref name="today"/>. An overdue entry comes back
    /// unresolved and marked <see cref="ReviewStatus.Outdated"/>, so every caller that already handles
    /// "Citiz cannot check this one" handles this too: no grading against an old name, no multiple
    /// choice built on it, and a pointer to the official source instead.
    /// </summary>
    public DynamicAnswer AsOf(DateOnly today) => IsOverdue(today)
        ? this with { Holder = null, AcceptedAnswers = [], ReviewStatus = ReviewStatus.Outdated, LastVerifiedHolder = Holder }
        : this;
}

/// <summary>Helpers for the whole set of dynamic answers.</summary>
public static class DynamicAnswerExtensions
{
    /// <summary>Every entry as it can be stated on <paramref name="today"/>; see <see cref="DynamicAnswer.AsOf"/>.</summary>
    public static IReadOnlyDictionary<string, DynamicAnswer> AsOf(this IReadOnlyDictionary<string, DynamicAnswer> answers, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(answers);
        return answers.ToDictionary(a => a.Key, a => a.Value.AsOf(today), StringComparer.Ordinal);
    }
}
