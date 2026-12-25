using Ralphy.Api.Features.Tournaments.Entries;
using Ralphy.Domain.Entities.Tournaments;
using System.Text.Json;

namespace Ralphy.Api.Features.Tournaments.SignUps;

internal static class SignUpPeople
{
    public static List<PlayerRequest> People(this SignUp signUp) =>
        JsonSerializer.Deserialize<List<PlayerRequest>>(signUp.People)!;

    public static void SetPeople(this SignUp signUp, List<PlayerRequest> people) =>
        signUp.People = JsonSerializer.Serialize(people);

    /// <summary>So that extra spaces or capitals don't make someone a different person.</summary>
    public static string Key(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
