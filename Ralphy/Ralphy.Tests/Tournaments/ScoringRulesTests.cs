using FluentAssertions;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Entities.Enums.Tournaments;
using Xunit;

namespace Ralphy.Tests.Tournaments;

public class ScoringRulesTests
{
    private static Side Win(string rule, string scores) =>
        ScoringRules.Winner(ScoringRules.Get(rule), ScoringRules.Parse(scores));

    [Theory]
    [InlineData("badminton-3x15", "15-11 13-15 15-9", Side.Home)]
    [InlineData("badminton-3x15", "17-15 11-15 19-21", Side.Away)]
    [InlineData("badminton-3x15", "21-20 15-0", Side.Home)] // the cap ends it one point clear
    [InlineData("badminton-3x21", "21-19 30-29", Side.Home)]
    [InlineData("badminton-3x21", "28-30 21-23", Side.Away)]
    [InlineData("badminton-1x21", "21-0", Side.Home)]
    [InlineData("tabletennis-5x11", "11-9 11-13 11-4 14-12", Side.Home)]
    [InlineData("tabletennis-7x11", "9-11 9-11 9-11 9-11", Side.Away)]
    [InlineData("pickleball-1x11", "11-9", Side.Home)]
    [InlineData("pickleball-1x11", "15-17", Side.Away)]
    [InlineData("pickleball-3x11", "11-3 5-11 11-13", Side.Away)]
    [InlineData("pickleball-1x21", "21-19", Side.Home)]
    [InlineData("tennis-3sets", "6-4 6-7 7-5", Side.Home)]
    [InlineData("tennis-1set", "6-7", Side.Away)]
    [InlineData("tennis-2sets-tiebreak", "6-4 4-6 10-8", Side.Home)]
    [InlineData("tennis-2sets-tiebreak", "6-4 4-6 11-13", Side.Away)]
    public void A_final_score_gives_the_winner(string rule, string scores, Side winner) =>
        Win(rule, scores).Should().Be(winner);

    [Theory]
    [InlineData("badminton-3x15", "15-14 15-9")]   // not two clear
    [InlineData("badminton-3x15", "18-15 15-9")]   // over by three
    [InlineData("badminton-3x15", "22-20 15-9")]   // past the cap
    [InlineData("badminton-3x15", "21-18 15-9")]   // would have ended at 20-18
    [InlineData("badminton-3x15", "15-11")]        // only one game
    [InlineData("badminton-3x15", "15-11 11-15")]  // one each
    [InlineData("badminton-3x15", "15-11 15-9 15-3")] // already won
    [InlineData("badminton-1x15", "14-12")]
    [InlineData("pickleball-1x11", "11-10")]
    [InlineData("pickleball-1x11", "11-11")]
    [InlineData("pickleball-1x11", "12-9")]
    [InlineData("tennis-1set", "6-5")]
    [InlineData("tennis-1set", "7-4")]
    [InlineData("tennis-1set", "7-7")]
    [InlineData("tennis-1set", "8-6")]
    [InlineData("tennis-3sets", "6-4 4-6 10-8")]   // a tiebreak is not this division's last set
    [InlineData("tennis-2sets-tiebreak", "6-4 4-6 6-4")]
    [InlineData("tennis-2sets-tiebreak", "10-8 6-4")]
    [InlineData("tennis-3sets", "")]
    public void Anything_that_could_not_be_a_final_score_is_refused(string rule, string scores)
    {
        var act = () => Win(rule, scores);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void The_refusal_says_which_game_and_what_the_rule_is()
    {
        var act = () => Win("badminton-3x15", "15-9 15-14");
        act.Should().Throw<InvalidOperationException>().WithMessage(
            "Game 2: 15-14 is not a final score. A game goes to 15, win by 2, and stops at 21.");
    }

    [Theory]
    [InlineData("badminton-3x15", "15-11 4-7", true)]
    [InlineData("badminton-3x15", "", true)]
    [InlineData("badminton-3x15", "15-11", true)]
    [InlineData("tennis-3sets", "6-4 5-6", true)]
    [InlineData("badminton-3x15", "4-7 15-11", false)] // the open game must be the last
    [InlineData("badminton-3x15", "15-11 15-9", false)] // that is a finished match
    [InlineData("badminton-3x15", "19-3", false)]
    [InlineData("pickleball-1x11", "4-7 1-0", false)]
    public void A_retirement_keeps_the_score_reached(string rule, string scores, bool accepted)
    {
        var act = () => ScoringRules.CheckRetired(ScoringRules.Get(rule), ScoringRules.Parse(scores));
        if (accepted) act.Should().NotThrow();
        else act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Every_sport_has_rules_and_every_key_is_unique()
    {
        ScoringRules.All.Select(r => r.Key).Should().OnlyHaveUniqueItems();
        ScoringRules.All.Select(r => r.Sport).Distinct().Should().BeEquivalentTo(Enum.GetValues<Sport>());
    }
}
