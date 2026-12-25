using FluentAssertions;
using Ralphy.Api.Features.Tournaments.Setup;
using Ralphy.Api.Features.Tournaments.Shared;
using Xunit;

namespace Ralphy.Tests.Tournaments;

public class NamesTests
{
    [Theory]
    [InlineData("Ana Reyes", "Reyes")]
    [InlineData("Marco Dela Rosa Jr.", "Dela Rosa")]
    [InlineData("Jose Miguel de los Santos", "de los Santos")]
    [InlineData("Juan San Jose III", "San Jose")]
    [InlineData("Boyet", "Boyet")]
    [InlineData("Dela Cruz", "Cruz")] // two words: the first is taken as a given name
    public void Pairs_are_called_by_surname(string name, string surname) =>
        Names.Surname(name).Should().Be(surname);

    [Theory]
    [InlineData("Mindoro Racket Open", "mindoro-racket-open-")]
    [InlineData("  Año Nuevo: Smash!! ", "ano-nuevo-smash-")]
    [InlineData("🏸", "")]
    public void The_address_is_made_from_the_name(string name, string start)
    {
        var slug = CreateTournament.MakeSlug(name);
        slug.Should().StartWith(start).And.MatchRegex("^[a-z0-9-]+$");
        slug.Length.Should().Be(start.Length + 5);
    }
}
