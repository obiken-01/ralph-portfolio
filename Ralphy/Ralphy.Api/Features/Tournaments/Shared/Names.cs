using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Shared;

/// <summary>What the draw and the scoreboard call an entry.</summary>
public static class Names
{
    private static readonly HashSet<string> Particles = new(StringComparer.OrdinalIgnoreCase)
        { "de", "del", "dela", "delos", "la", "los", "las", "san", "santa", "sta", "sta.", "sto", "sto.", "santo", "van", "von" };

    private static readonly HashSet<string> Suffixes = new(StringComparer.OrdinalIgnoreCase)
        { "jr", "jr.", "sr", "sr.", "ii", "iii", "iv" };

    public static string Of(Entry entry, DivisionType type) => type switch
    {
        DivisionType.GroupBattle => entry.TeamName ?? "Team",
        DivisionType.Singles => entry.Players.FirstOrDefault()?.Name ?? "Player",
        _ => string.Join(" / ", entry.Players.OrderBy(p => p.Id).Select(p => Surname(p.Name))),
    };

    /// <summary>"Marco Dela Rosa Jr." is "Dela Rosa". A single name stays as it is.</summary>
    public static string Surname(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Suffixes.Contains(words[^1]))
            words.RemoveAt(words.Count - 1);

        var start = words.Count - 1;
        while (start > 1 && Particles.Contains(words[start - 1]))
            start--;

        return string.Join(' ', words.Skip(Math.Max(start, 0)));
    }
}
