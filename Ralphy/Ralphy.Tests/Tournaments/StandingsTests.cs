using FluentAssertions;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Entities.Enums.Tournaments;
using Xunit;

namespace Ralphy.Tests.Tournaments;

public class StandingsTests
{
    private static TableResult Match(int home, int away, int homeGames, int awayGames, int homePoints, int awayPoints) =>
        new(home, away, homeGames > awayGames ? Side.Home : Side.Away,
            homeGames, awayGames, homePoints, awayPoints);

    private static List<TableRow> Rank(int entries, params TableResult[] results) =>
        Standings.Rank(Enumerable.Range(1, entries).Select(i => (i, (int?)null)).ToList(), results);

    [Fact]
    public void Wins_come_first_and_the_totals_count_every_match()
    {
        var table = Rank(3, Match(3, 1, 2, 0, 30, 10), Match(3, 2, 2, 1, 40, 38), Match(2, 1, 2, 0, 30, 20));

        table.Select(r => r.EntryId).Should().Equal(3, 2, 1);
        table[0].Should().Be(new TableRow(3, 2, 0, 3, 22, false));
        table[2].Should().Be(new TableRow(1, 0, 2, -4, -30, false));
    }

    [Fact]
    public void Two_level_entries_are_split_by_the_match_between_them_not_by_the_totals()
    {
        // 1 and 2 both win twice. 2 has far better totals, but 1 beat 2.
        var table = Rank(4,
            Match(1, 2, 2, 1, 45, 44), Match(1, 3, 2, 1, 45, 44), Match(4, 1, 2, 0, 30, 0),
            Match(2, 3, 2, 0, 30, 0), Match(2, 4, 2, 0, 30, 0), Match(3, 4, 2, 0, 30, 0));

        table.Take(2).Select(r => r.EntryId).Should().Equal(1, 2);
    }

    [Fact]
    public void Three_level_entries_are_split_by_games_among_themselves_only()
    {
        // 1, 2 and 3 beat each other in a circle. 3 thrashed 4, which must not help.
        var table = Rank(4,
            Match(1, 2, 2, 0, 30, 20), Match(2, 3, 2, 1, 40, 40), Match(3, 1, 2, 1, 40, 40),
            Match(1, 4, 2, 1, 40, 39), Match(2, 4, 2, 1, 40, 39), Match(3, 4, 2, 0, 30, 0));

        // Among the three: 1 is +1, 3 is 0, 2 is -1.
        table.Select(r => r.EntryId).Should().Equal(1, 3, 2, 4);
    }

    [Fact]
    public void Once_a_three_way_tie_leaves_two_level_their_own_match_decides()
    {
        // Games among the three: 1 is +2, 2 and 3 are both -1. 3 beat 2.
        var table = Rank(3,
            Match(1, 2, 3, 0, 33, 0), Match(3, 2, 3, 1, 44, 40), Match(3, 1, 3, 2, 50, 50));
        table.Select(r => r.EntryId).Should().Equal(3, 1, 2);

        var circle = Rank(3,
            Match(1, 2, 2, 0, 22, 10), Match(2, 3, 2, 1, 30, 30), Match(3, 1, 2, 1, 30, 30));
        circle.Select(r => r.EntryId).Should().Equal(1, 3, 2);
    }

    [Fact]
    public void Points_decide_when_games_are_level()
    {
        var table = Rank(3,
            Match(1, 2, 1, 0, 11, 9), Match(2, 3, 1, 0, 11, 2), Match(3, 1, 1, 0, 11, 8));

        // 1: 11-9, 8-11 = -1.  2: 9-11, 11-2 = +7.  3: 2-11, 11-8 = -6.
        table.Select(r => r.EntryId).Should().Equal(2, 1, 3);
        table.Should().OnlyContain(r => !r.NeedsLot);
    }

    [Fact]
    public void Entries_level_on_everything_need_lots_and_lots_then_order_them()
    {
        TableResult[] circle =
            [Match(1, 2, 1, 0, 11, 5), Match(2, 3, 1, 0, 11, 5), Match(3, 1, 1, 0, 11, 5)];

        Rank(3, circle).Should().OnlyContain(r => r.NeedsLot);

        var drawn = Standings.Rank([(1, 3), (2, 1), (3, 2)], circle);
        drawn.Select(r => r.EntryId).Should().Equal(2, 3, 1);
        drawn.Should().OnlyContain(r => !r.NeedsLot);
    }
}
