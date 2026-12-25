using Citiz.Core.Content;
using Citiz.Core.Exams;

namespace Citiz.Core.Tests;

/// <summary>
/// The names of officeholders are the only official answers that go wrong by themselves. The next
/// change is usually on the calendar years ahead; these tests are the rule that uses it.
/// </summary>
public sealed class DynamicAnswerTests
{
    private static readonly DateOnly NewCongress = new(2027, 1, 3);

    private static DynamicAnswer Speaker(DateOnly? verifiedOn, DateOnly? changeExpectedOn) => new(
        "speaker-of-the-house", "Speaker of the House of Representatives", DynamicAnswerScope.Federal, "A. Speaker", ["A. Speaker", "Speaker"],
        new DateOnly(2023, 10, 25), verifiedOn, null, ReviewStatus.Approved, [], changeExpectedOn);

    [Theory]
    [InlineData("2027-01-02", true)]
    [InlineData("2027-01-03", false)]
    [InlineData("2027-06-01", false)]
    public void An_answer_is_stated_only_until_the_day_it_can_change(string today, bool stated)
    {
        var answer = Speaker(new DateOnly(2026, 9, 1), NewCongress).AsOf(Date(today));

        Assert.Equal(stated, answer.IsResolved);
        Assert.Equal(stated ? ReviewStatus.Approved : ReviewStatus.Outdated, answer.ReviewStatus);
        Assert.Equal(stated ? null : "A. Speaker", answer.LastVerifiedHolder);
    }

    [Fact]
    public void Verifying_it_on_or_after_the_day_states_it_again()
    {
        var answer = Speaker(NewCongress, NewCongress);

        Assert.False(answer.IsOverdue(new DateOnly(2027, 1, 10)));
        Assert.True(answer.AsOf(new DateOnly(2027, 1, 10)).IsResolved);
    }

    [Fact]
    public void An_answer_without_a_known_date_does_not_expire()
    {
        var answer = Speaker(new DateOnly(2026, 9, 1), null);

        Assert.Same(answer, answer.AsOf(new DateOnly(2036, 1, 1)));
    }

    [Fact]
    public void An_overdue_answer_is_not_graded_against_the_old_name()
    {
        var question = new CivicsQuestion("2025-030", "2025", 30, "C", "S", "What is the name of the Speaker of the House of Representatives now?", [], "speaker-of-the-house");
        var answers = new Dictionary<string, DynamicAnswer> { ["speaker-of-the-house"] = Speaker(new DateOnly(2026, 9, 1), NewCongress) };

        Assert.NotEmpty(question.ResolveAnswers(answers.AsOf(new DateOnly(2027, 1, 2))));
        Assert.Empty(question.ResolveAnswers(answers.AsOf(new DateOnly(2027, 1, 3))));
    }

    [Theory]
    [InlineData("2026-11-03", false)]
    [InlineData("2026-11-04", true)]
    [InlineData("2027-01-02", true)]
    [InlineData("2027-01-03", false)]
    public void The_learner_is_told_in_the_weeks_before(string today, bool told) =>
        Assert.Equal(told, Speaker(new DateOnly(2026, 9, 1), NewCongress).ChangesWithin(Date(today), 60));

    private static DateOnly Date(string value) => DateOnly.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
