using FluentAssertions;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;
using Xunit;

namespace Ralphy.Tests.Tournaments;

public class DrawMakerTests
{
    private static Division Division(DrawType type, int entries, int seeds = 0, Func<int, string?>? club = null) => new()
    {
        DrawType = type,
        Entries = Enumerable.Range(1, entries).Select(i => new Entry
        {
            Id = i,
            Seed = i <= seeds ? i : null,
            Players = [new Player { Name = $"P{i}", Club = club?.Invoke(i) }],
        }).ToList(),
    };

    private static List<Match> Make(Division division, int random = 7)
    {
        var matches = DrawMaker.Make(division, new Random(random));
        matches.ForEach(division.Matches.Add);
        Progress.Refresh(division);
        return matches;
    }

    [Fact]
    public void Bracket_order_keeps_the_best_apart_the_longest()
    {
        DrawMaker.BracketOrder(4).Should().Equal(1, 4, 3, 2);
        DrawMaker.BracketOrder(8).Should().Equal(1, 8, 5, 4, 3, 6, 7, 2);
    }

    [Fact]
    public void Every_knockout_size_places_everyone_once_and_ends_in_one_final()
    {
        for (var n = 2; n <= 128; n++)
        {
            var matches = Make(Division(DrawType.Knockout, n, seeds: Math.Min(n, 4)));
            var first = matches.Where(m => m.Round == 1).ToList();
            var size = first.Count * 2;

            first.SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId }).OfType<int>()
                .Should().BeEquivalentTo(Enumerable.Range(1, n));
            size.Should().BeGreaterThanOrEqualTo(n).And.BeLessThan(Math.Max(n * 2, 3));
            matches.Should().HaveCount(size - 1);
            matches.Count(m => m.Round == matches.Max(x => x.Round)).Should().Be(1);

            // Byes: one side only, and never two in one match.
            first.Count(m => m.IsBye).Should().Be(size - n);
            first.Where(m => m.IsBye).Should().NotContain(m => m.WinnerSide == null);
        }
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(6, 2)]
    [InlineData(11, 5)]
    [InlineData(13, 3)]
    public void Byes_go_to_the_highest_seeds(int entries, int byes)
    {
        var matches = Make(Division(DrawType.Knockout, entries, seeds: byes));

        matches.Where(m => m.IsBye).Select(Progress.WinnerId)
            .Should().BeEquivalentTo(Enumerable.Range(1, byes));
        // They are already in the second round.
        matches.Where(m => m.Round == 2).SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId })
            .OfType<int>().Should().BeEquivalentTo(Enumerable.Range(1, byes));
    }

    [Fact]
    public void The_top_two_seeds_are_in_opposite_halves()
    {
        var first = Make(Division(DrawType.Knockout, 16, seeds: 4)).Where(m => m.Round == 1).ToList();
        int Half(int id) => first.Single(m => m.HomeEntryId == id || m.AwayEntryId == id).Position / 4;
        Half(1).Should().NotBe(Half(2));
        Half(3).Should().Be(Half(2));
        Half(4).Should().Be(Half(1));
    }

    [Fact]
    public void Clubmates_do_not_meet_in_the_first_round_when_that_is_possible()
    {
        for (var random = 0; random < 25; random++)
        {
            var division = Division(DrawType.Knockout, 8, club: i => i <= 4 ? "Picklers" : $"Club {i}");
            Make(division, random).Where(m => m.Round == 1)
                .Should().OnlyContain(m => !(m.HomeEntryId <= 4 && m.AwayEntryId <= 4));
        }
    }

    [Fact]
    public void A_round_robin_is_everyone_against_everyone_with_nobody_twice_in_a_round()
    {
        for (var n = 2; n <= 24; n++)
        {
            var matches = Make(Division(DrawType.RoundRobin, n));

            matches.Should().HaveCount(n * (n - 1) / 2);
            matches.Select(m => (Math.Min(m.HomeEntryId!.Value, m.AwayEntryId!.Value),
                Math.Max(m.HomeEntryId!.Value, m.AwayEntryId!.Value))).Should().OnlyHaveUniqueItems();
            foreach (var round in matches.GroupBy(m => m.Round))
                round.SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId }).Should().OnlyHaveUniqueItems();
        }
    }

    [Fact]
    public void Groups_differ_by_at_most_one_and_two_from_a_group_meet_no_earlier_than_needed()
    {
        for (var groups = 2; groups <= 16; groups++)
            for (var advance = 1; advance <= 4; advance++)
            {
                var division = Division(DrawType.GroupsThenKnockout, groups * Math.Max(advance, 2) + 1);
                (division.GroupCount, division.AdvancePerGroup) = (groups, advance);
                var matches = Make(division);

                var sizes = matches.Where(m => m.Stage == MatchStage.Group).GroupBy(m => m.GroupNumber)
                    .Select(g => g.SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId }).Distinct().Count()).ToList();
                sizes.Should().HaveCount(groups);
                (sizes.Max() - sizes.Min()).Should().BeLessThanOrEqualTo(1);

                var first = matches.Where(m => m is { Stage: MatchStage.Knockout, Round: 1 }).ToList();
                first.SelectMany(m => new[] { m.HomeSource, m.AwaySource }).OfType<string>()
                    .Should().HaveCount(groups * advance).And.OnlyHaveUniqueItems();
                first.Where(m => !m.IsBye).Should().OnlyContain(
                    m => m.HomeSource![0] != m.AwaySource![0], $"{groups} groups, {advance} through");
            }
    }

    [Fact]
    public void Group_winners_and_runners_up_are_in_opposite_halves()
    {
        foreach (var groups in new[] { 2, 4, 8 })
        {
            var division = Division(DrawType.GroupsThenKnockout, groups * 4);
            (division.GroupCount, division.AdvancePerGroup) = (groups, 2);
            var first = Make(division).Where(m => m is { Stage: MatchStage.Knockout, Round: 1 }).ToList();

            foreach (var half in first.GroupBy(m => m.Position / Math.Max(first.Count / 2, 1)))
                half.SelectMany(m => new[] { m.HomeSource![0], m.AwaySource![0] }).Should().OnlyHaveUniqueItems();
        }
    }

    [Fact]
    public void Too_few_entries_for_the_groups_is_refused()
    {
        var division = Division(DrawType.GroupsThenKnockout, 5);
        (division.GroupCount, division.AdvancePerGroup) = (3, 1);
        var act = () => Make(division);
        act.Should().Throw<InvalidOperationException>();
    }
}
