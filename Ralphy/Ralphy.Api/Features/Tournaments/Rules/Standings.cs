using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Rules;

/// <summary>
/// One finished match, seen by the table. For a group battle, "games" are the
/// matches inside it.
/// </summary>
public sealed record TableResult(
    int HomeId, int AwayId, Side Winner,
    int HomeGames, int AwayGames, int HomePoints, int AwayPoints)
{
    public bool Between(int a, int b) =>
        (HomeId == a && AwayId == b) || (HomeId == b && AwayId == a);

    public int WinnerId => Winner == Side.Home ? HomeId : AwayId;
}

public sealed record TableRow(
    int EntryId, int Won, int Lost, int GameDifference, int PointDifference, bool NeedsLot);

public static class Standings
{
    /// <summary>
    /// Matches won; then, among those level: the match between them if they are
    /// two, game difference, point difference, and last the drawing of lots.
    /// Whenever a step separates some of them, those still level start again.
    /// </summary>
    public static List<TableRow> Rank(
        IReadOnlyList<(int Id, int? Lot)> entries, IReadOnlyList<TableResult> results)
    {
        var lots = entries.ToDictionary(e => e.Id, e => e.Lot);

        return entries.Select(e => e.Id)
            .GroupBy(id => results.Count(r => r.WinnerId == id))
            .OrderByDescending(g => g.Key)
            .SelectMany(g => Separate(g.ToList(), results, lots))
            .Select(r =>
            {
                var own = results.Where(x => x.HomeId == r.Id || x.AwayId == r.Id).ToList();
                var won = own.Count(x => x.WinnerId == r.Id);
                return new TableRow(r.Id, won, own.Count - won,
                    Games(r.Id, own), Points(r.Id, own), r.NeedsLot);
            })
            .ToList();
    }

    private static IEnumerable<(int Id, bool NeedsLot)> Separate(
        List<int> level, IReadOnlyList<TableResult> results, Dictionary<int, int?> lots)
    {
        if (level.Count == 1)
            return [(level[0], false)];

        if (level.Count == 2
            && results.FirstOrDefault(r => r.Between(level[0], level[1])) is { } met)
        {
            return level.OrderByDescending(id => id == met.WinnerId).Select(id => (id, false));
        }

        var among = results.Where(r => level.Contains(r.HomeId) && level.Contains(r.AwayId)).ToList();

        foreach (var measure in new Func<int, IReadOnlyList<TableResult>, int>[] { Games, Points })
        {
            var split = level.GroupBy(id => measure(id, among)).OrderByDescending(g => g.Key).ToList();
            if (split.Count > 1)
                return split.SelectMany(g => Separate(g.ToList(), results, lots));
        }

        var drawn = level.All(id => lots[id] is not null)
            && level.Select(id => lots[id]).Distinct().Count() == level.Count;

        return level.OrderBy(id => drawn ? lots[id] : id).Select(id => (id, !drawn));
    }

    private static int Games(int id, IReadOnlyList<TableResult> results) =>
        results.Sum(r => r.HomeId == id ? r.HomeGames - r.AwayGames
            : r.AwayId == id ? r.AwayGames - r.HomeGames : 0);

    private static int Points(int id, IReadOnlyList<TableResult> results) =>
        results.Sum(r => r.HomeId == id ? r.HomePoints - r.AwayPoints
            : r.AwayId == id ? r.AwayPoints - r.HomePoints : 0);
}
