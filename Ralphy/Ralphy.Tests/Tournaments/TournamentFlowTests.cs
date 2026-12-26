using FluentAssertions;
using Ralphy.Tests.Contract;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests.Tournaments;

/// <summary>Tournaments run through the real API, the way the site uses it.</summary>
public sealed class TournamentFlowTests : IAsyncLifetime
{
    private const string Password = "a-long-password";

    private readonly ApiHost _api = new();
    private HttpClient _client = null!;
    private string _admin = "";
    private string _organizer = "";
    private string _slug = "";
    private int _tournament;
    private int _named;

    public async Task InitializeAsync()
    {
        _client = _api.CreateClient();
        var walkthrough = new ApiWalkthrough(_client, new StringBuilder());
        await walkthrough.SignInAsync();
        _admin = walkthrough.Admin;
        _organizer = await OrganizerAsync("one@example.com");

        var tournament = await Ok("POST", "", new
        {
            name = "Mindoro Open", startDate = "2027-02-06", endDate = "2027-02-07", venue = "Mamburao Gym",
        });
        (_tournament, _slug) = (tournament.GetProperty("id").GetInt32(), tournament.GetProperty("slug").GetString()!);
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _api.Dispose();
        return Task.CompletedTask;
    }

    // ── Accounts ─────────────────────────────────────────────────────

    [Fact]
    public async Task One_organizer_cannot_see_or_change_the_tournament_of_another()
    {
        var division = await DivisionAsync(new { type = "Singles" });
        division = await AddPlayers(division, 2);
        division = await Draw(division);
        var other = await OrganizerAsync("two@example.com");

        var entry = division.GetProperty("entries")[0].GetProperty("id");
        var player = division.GetProperty("entries")[0].GetProperty("players")[0].GetProperty("id");
        var match = division.GetProperty("matches")[0].GetProperty("id");
        var someone = new { name = "X", municipality = "Y", province = "Z", level = "Novice" };
        var played = new { outcome = "Played", scores = new[] { new { home = 11, away = 1 } } };

        foreach (var (method, url, body) in new (string, string, object?)[]
        {
            ("GET", $"/{_tournament}", null),
            ("DELETE", $"/{_tournament}?force=true", null),
            ("POST", $"/{_tournament}/finish?force=true", null),
            ("DELETE", $"/{_tournament}/finish", null),
            ("GET", $"/divisions/{Id(division)}", null),
            ("DELETE", $"/divisions/{Id(division)}?force=true", null),
            ("DELETE", $"/divisions/{Id(division)}/draw", null),
            ("PUT", $"/entries/{entry}", new { seed = 1 }),
            ("PUT", $"/players/{player}", someone),
            ("PUT", $"/matches/{match}/result", played),
            ("POST", $"/matches/{match}/scorer", null),
            ("DELETE", $"/matches/{match}/scorer", null),
            ("PUT", $"/divisions/{Id(division)}/sign-up", new { isOpen = false }),
        })
        {
            var (status, _) = await Send(method, url, body, other);
            status.Should().Be(HttpStatusCode.NotFound, $"{method} {url}");
        }

        (await Ok("GET", "", token: other)).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task A_deactivated_organizer_can_neither_sign_in_nor_stay_signed_in()
    {
        var (_, session) = await Send("POST", "/auth/login", new { email = "ONE@example.com ", password = Password }, null);
        var refresh = session.GetProperty("data").GetProperty("refreshToken").GetString();
        var id = session.GetProperty("data").GetProperty("organizer").GetProperty("id").GetInt32();

        await Ok("PUT", $"/admin/organizers/{id}", new { name = "One", isActive = false }, _admin);

        (await Send("POST", "/auth/refresh", new { refreshToken = refresh }, null)).Status
            .Should().Be(HttpStatusCode.Unauthorized);
        (await Send("POST", "/auth/login", new { email = "one@example.com", password = Password }, null)).Status
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_session_token_works_once()
    {
        var (_, session) = await Send("POST", "/auth/login", new { email = "one@example.com", password = Password }, null);
        var refresh = session.GetProperty("data").GetProperty("refreshToken").GetString();

        (await Send("POST", "/auth/refresh", new { refreshToken = refresh }, null)).Status.Should().Be(HttpStatusCode.OK);
        (await Send("POST", "/auth/refresh", new { refreshToken = refresh }, null)).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Signing_in_to_the_blog_leaves_the_organizer_with_the_same_number_signed_in()
    {
        var (_, session) = await Send("POST", "/auth/login", new { email = "one@example.com", password = Password }, null);
        using var blog = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "ralph@example.com", password = "Str0ng!pass" });
        blog.StatusCode.Should().Be(HttpStatusCode.OK);

        (await Send("POST", "/auth/refresh",
            new { refreshToken = session.GetProperty("data").GetProperty("refreshToken").GetString() }, null))
            .Status.Should().Be(HttpStatusCode.OK);
    }

    // ── Knockout ─────────────────────────────────────────────────────

    [Fact]
    public async Task Winners_move_on_and_correcting_a_result_asks_before_it_removes_a_later_one()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4));
        division = await Win(division, Match(division, 1, 0), "Home");
        division = await Win(division, Match(division, 1, 1), "Home");

        var final = Match(division, 2, 0);
        EntryId(final, "home").Should().Be(EntryId(Match(division, 1, 0), "home"));
        EntryId(final, "away").Should().Be(EntryId(Match(division, 1, 1), "home"));
        division = await Win(division, final, "Home");

        // The same winner with another score touches nothing else.
        division = await Win(division, Match(division, 1, 0), "Home", loser: 9);
        Winner(Match(division, 2, 0)).Should().Be("Home");

        // Another winner would replace a finalist.
        var url = $"/matches/{Id(Match(division, 1, 0))}/result";
        var other = new { outcome = "Played", scores = new[] { new { home = 3, away = 11 } } };
        var (status, refusal) = await Send("PUT", url, other);
        status.Should().Be(HttpStatusCode.Conflict);
        refusal.GetProperty("data").GetProperty("needsConfirmation").GetBoolean().Should().BeTrue();
        Winner(Match(await Reload(division), 1, 0)).Should().Be("Home", "a refusal changes nothing");

        division = await Ok("PUT", url + "?force=true", other);
        Winner(Match(division, 2, 0)).Should().BeNull();
        EntryId(Match(division, 2, 0), "home").Should().Be(EntryId(Match(division, 1, 0), "away"));
    }

    [Fact]
    public async Task A_match_waits_for_the_draw_to_be_published_and_for_both_sides()
    {
        var division = await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4);
        division = await Ok("POST", $"/divisions/{Id(division)}/draw");
        var played = new { outcome = "Played", scores = new[] { new { home = 11, away = 3 } } };

        (await Send("PUT", $"/matches/{Id(Match(division, 1, 0))}/result", played)).Status
            .Should().Be(HttpStatusCode.BadRequest);
        division = await Ok("POST", $"/divisions/{Id(division)}/draw/publish");
        (await Send("PUT", $"/matches/{Id(Match(division, 2, 0))}/result", played)).Status
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Entries_are_locked_by_the_draw_and_removing_a_played_draw_needs_a_yes()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 3));
        var entry = division.GetProperty("entries")[0];

        (await Send("DELETE", $"/entries/{Id(entry)}")).Status.Should().Be(HttpStatusCode.BadRequest);
        division = await Win(division, division.GetProperty("matches").EnumerateArray()
            .First(m => !m.GetProperty("isBye").GetBoolean()), "Away");

        (await Send("DELETE", $"/divisions/{Id(division)}/draw")).Status.Should().Be(HttpStatusCode.Conflict);
        (await Send("POST", $"/divisions/{Id(division)}/draw")).Status.Should().Be(HttpStatusCode.Conflict);
        division = await Ok("DELETE", $"/divisions/{Id(division)}/draw?force=true");
        division.GetProperty("matches").GetArrayLength().Should().Be(0);
        await Ok("DELETE", $"/entries/{Id(entry)}");
    }

    [Fact]
    public async Task Two_entries_can_change_places_and_a_bye_moves_with_its_place()
    {
        var division = await AddPlayers(await DivisionAsync(new { type = "Singles" }), 3);
        division = await Ok("POST", $"/divisions/{Id(division)}/draw");
        var matches = division.GetProperty("matches").EnumerateArray().ToList();
        var bye = matches.Single(m => m.GetProperty("isBye").GetBoolean());
        var played = matches.Single(m => m.GetProperty("round").GetInt32() == 1 && !m.GetProperty("isBye").GetBoolean());
        var resting = EntryId(bye, "home") ?? EntryId(bye, "away");
        var playing = EntryId(played, "home");

        division = await Ok("POST", $"/divisions/{Id(division)}/draw/swap",
            new { entry1Id = resting, entry2Id = playing });

        var final = Match(division, 2, 0);
        new[] { EntryId(final, "home"), EntryId(final, "away") }.Should().Contain(playing).And.NotContain(resting);
    }

    // ── Groups ───────────────────────────────────────────────────────

    [Fact]
    public async Task Groups_fill_the_knockout_once_their_order_is_settled()
    {
        var division = await DivisionAsync(new
        {
            type = "Singles", drawType = "GroupsThenKnockout", groupCount = 2, advancePerGroup = 2,
        });
        division = await Draw(await AddPlayers(division, 6));

        // Group A: everyone beats one other by the same score, so only lots can order them.
        var groupA = Group(division, 0);
        var ids = groupA.SelectMany(m => new[] { EntryId(m, "home"), EntryId(m, "away") }).Distinct().ToList();
        foreach (var match in groupA)
        {
            var (home, away) = (ids.IndexOf(EntryId(match, "home")), ids.IndexOf(EntryId(match, "away")));
            division = await Win(division, match, (home + 1) % 3 == away ? "Home" : "Away");
        }

        var table = division.GetProperty("groups")[0];
        table.GetProperty("needsLots").GetBoolean().Should().BeTrue();
        division.GetProperty("matches").EnumerateArray().Where(m => m.GetProperty("stage").GetString() == "Knockout")
            .SelectMany(m => new[] { EntryId(m, "home"), EntryId(m, "away") }).Should().OnlyContain(id => id == null);

        division = await Ok("PUT", $"/divisions/{Id(division)}/lots", new { entryIds = new[] { ids[2], ids[0], ids[1] } });
        division.GetProperty("groups")[0].GetProperty("rows").EnumerateArray()
            .Select(r => (int?)r.GetProperty("entryId").GetInt32()).Should().Equal(ids[2], ids[0], ids[1]);

        foreach (var match in Group(division, 1))
            division = await Win(division, match, EntryId(match, "home") < EntryId(match, "away") ? "Home" : "Away");

        var semifinals = new[] { Match(division, 1, 0), Match(division, 1, 1) };
        var through = semifinals.SelectMany(m => new[] { EntryId(m, "home"), EntryId(m, "away") }).ToList();
        through.Should().HaveCount(4).And.NotContainNulls().And.Contain([ids[2], ids[0]]).And.NotContain(ids[1]);
        semifinals.Should().OnlyContain(m => !(ids.Contains(EntryId(m, "home")) && ids.Contains(EntryId(m, "away"))));
    }

    // ── Doubles ──────────────────────────────────────────────────────

    [Fact]
    public async Task Random_pairs_use_everyone_once_and_partners_can_be_swapped()
    {
        var division = await DivisionAsync(new { pairing = "Random" });
        division = await AddPlayers(division, 5);
        var id = Id(division);

        (await Send("POST", $"/divisions/{id}/pairs/random")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Send("POST", $"/divisions/{id}/draw")).Status.Should().Be(HttpStatusCode.BadRequest);

        division = await AddPlayers(division, 1);
        for (var i = 0; i < 2; i++) // drawing again replaces the pairs
        {
            division = await Ok("POST", $"/divisions/{id}/pairs/random");
            division.GetProperty("entries").GetArrayLength().Should().Be(3);
            division.GetProperty("waitingPlayers").GetArrayLength().Should().Be(0);
            Players(division).Should().HaveCount(6).And.OnlyHaveUniqueItems();
        }

        var (first, second) = (division.GetProperty("entries")[0], division.GetProperty("entries")[1]);
        var (a, b) = (Id(first.GetProperty("players")[0]), Id(second.GetProperty("players")[1]));
        division = await Ok("POST", $"/divisions/{id}/pairs/swap", new { player1Id = a, player2Id = b });
        division.GetProperty("entries").EnumerateArray().Single(e => Id(e) == Id(second))
            .GetProperty("players").EnumerateArray().Select(Id).Should().Contain(a);
        Players(division).Should().HaveCount(6).And.OnlyHaveUniqueItems();

        // Splitting a pair keeps its players, and they can be paired by hand.
        division = await Ok("DELETE", $"/entries/{Id(first)}");
        var waiting = division.GetProperty("waitingPlayers").EnumerateArray().Select(Id).ToList();
        waiting.Should().HaveCount(2);
        division = await Ok("POST", $"/divisions/{id}/pairs", new { player1Id = waiting[0], player2Id = waiting[1] });
        division.GetProperty("entries").GetArrayLength().Should().Be(3);
    }

    // ── Group battles ────────────────────────────────────────────────

    [Fact]
    public async Task A_battle_goes_to_the_team_with_most_matches_and_line_ups_follow_the_rules()
    {
        var (division, match) = await BattleAsync(new { });
        var (home, away) = (Team(division, match, "home"), Team(division, match, "away"));
        var url = $"/matches/{Id(match)}/lineups";

        object Lineups(int[][] h, int[][] a, bool publish = true) => new
        {
            lines = h.Zip(a, (x, y) => new
            {
                homePlayerIds = x.Select(i => home[i]), awayPlayerIds = y.Select(i => away[i]),
            }),
            publish,
        };
        int[][] good = [[0, 1], [2, 3], [0, 4]];

        async Task Refused(int[][] h, string because)
        {
            var (status, body) = await Send("PUT", url, Lineups(h, good));
            status.Should().Be(HttpStatusCode.BadRequest);
            body.GetProperty("message").GetString().Should().Contain(because);
        }
        await Refused([[0, 1], [0, 2], [0, 3]], "is in 3 matches");
        await Refused([[0, 1], [2, 3], [1, 0]], "paired twice");
        await Refused([[0, 0], [2, 3], [1, 4]], "two different players");
        await Refused([[0, 1], [2, 3]], "has 3 matches");

        // Saved but not published: the public page keeps quiet.
        await Ok("PUT", url, Lineups(good, good, publish: false));
        var hidden = (await Public()).GetProperty("matches")[0].GetProperty("battle");
        hidden.GetProperty("lineupsPublished").GetBoolean().Should().BeFalse();
        hidden.GetProperty("lines").GetArrayLength().Should().Be(0);

        await Ok("PUT", url, Lineups(good, good));
        (await Public()).GetProperty("matches")[0].GetProperty("battle").GetProperty("lines").GetArrayLength().Should().Be(3);

        await Line(match, 1, 11, 5);
        division = await Line(match, 2, 5, 11);
        Winner(Match(division, 1, 0)).Should().BeNull();
        division = await Line(match, 3, 11, 9);

        var battle = Match(division, 1, 0);
        Winner(battle).Should().Be("Home");
        battle.GetProperty("battle").GetProperty("homeWon").GetInt32().Should().Be(2);

        // Players of a match with a result stay as they were.
        (await Send("PUT", url, Lineups([[1, 2], [3, 4], [0, 4]], good))).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_level_battle_goes_to_total_points_then_to_a_deciding_match()
    {
        var (division, match) = await BattleAsync(new { battleDoubles = 1, battleSingles = 1 });
        var (home, away) = (Team(division, match, "home"), Team(division, match, "away"));
        var url = $"/matches/{Id(match)}/lineups";
        List<object> lines =
        [
            new { homePlayerIds = new[] { home[0], home[1] }, awayPlayerIds = new[] { away[0], away[1] } },
            new { homePlayerIds = new[] { home[2] }, awayPlayerIds = new[] { away[2] } },
        ];
        await Ok("PUT", url, new { lines, publish = true });

        await Line(match, 1, 11, 9);
        division = await Line(match, 2, 5, 11);
        Winner(Match(division, 1, 0)).Should().Be("Away", "20 points to 16");

        division = await Line(match, 2, 9, 11);
        Winner(Match(division, 1, 0)).Should().BeNull();
        Match(division, 1, 0).GetProperty("battle").GetProperty("needsDecider").GetBoolean().Should().BeTrue();

        // The deciding match may bring back a pair that already played.
        lines.Add(lines[0]);
        await Ok("PUT", url, new { lines, publish = true });
        division = await Line(match, 3, 11, 6);
        Winner(Match(division, 1, 0)).Should().Be("Home");

        // Once a correction breaks the tie, there is no deciding match any more.
        division = await Line(match, 2, 11, 9);
        Match(division, 1, 0).GetProperty("battle").GetProperty("lines").GetArrayLength().Should().Be(2);
        Winner(Match(division, 1, 0)).Should().Be("Home");
    }

    // ── Online sign-up ───────────────────────────────────────────────

    [Fact]
    public async Task Sign_ups_beyond_the_limit_wait_and_move_up_when_a_place_frees()
    {
        var division = await SignUpDivisionAsync(new { type = "Singles" }, limit: 2);
        var codes = new List<string>();
        for (var i = 0; i < 4; i++)
            codes.Add(await SignUp(division, Someone()));

        (await StatusAsync(codes[1])).Should().Be(("Pending", null));
        (await StatusAsync(codes[2])).Should().Be(("Waitlisted", 1));
        (await StatusAsync(codes[3])).Should().Be(("Waitlisted", 2));

        division = await Decide(division, codes[0], "decline");
        (await StatusAsync(codes[0])).Should().Be(("Declined", null));
        (await StatusAsync(codes[2])).Should().Be(("Pending", null));
        (await StatusAsync(codes[3])).Should().Be(("Waitlisted", 1));

        division = await Decide(division, codes[1], "approve");
        division = await Decide(division, codes[2], "approve");
        division.GetProperty("entries").GetArrayLength().Should().Be(2);
        (await StatusAsync(codes[3])).Should().Be(("Waitlisted", 1));

        // Going over the limit is the organizer's choice, and so is changing their mind.
        var last = SignUpId(division, codes[3]);
        (await Send("POST", $"/sign-ups/{last}/approve")).Status.Should().Be(HttpStatusCode.Conflict);
        division = await Ok("POST", $"/sign-ups/{last}/approve?force=true");
        division = await Ok("POST", $"/sign-ups/{SignUpId(division, codes[0])}/approve?force=true");
        division.GetProperty("entries").GetArrayLength().Should().Be(4);
        division.GetProperty("signUps").GetArrayLength().Should().Be(0);
        (await StatusAsync(codes[0])).Should().Be(("Approved", null));

        // Removing the entry shows on the link too.
        await Ok("DELETE", $"/entries/{Id(division.GetProperty("entries")[0])}");
        (await StatusAsync(codes[1])).Should().Be(("Declined", null));
    }

    [Fact]
    public async Task Sign_up_closes_by_hand_after_its_date_and_once_there_is_a_draw()
    {
        var division = await DivisionAsync(new { type = "Singles" });
        var url = $"/divisions/{Id(division)}/sign-up";
        await Refused(division, "closed", Someone());

        (await Send("PUT", url, new { isOpen = true, closesOn = "2020-01-01" })).Status
            .Should().Be(HttpStatusCode.BadRequest);
        (await Send("PUT", url, new { isOpen = true, limit = 0 })).Status.Should().Be(HttpStatusCode.BadRequest);

        division = await Ok("PUT", url, new { isOpen = true, closesOn = "2099-01-01" });
        await SignUp(division, Someone());

        await Ok("PUT", url, new { isOpen = false, closesOn = "2020-01-01" });
        await Refused(division, "closed", Someone());

        await Ok("PUT", url, new { isOpen = true });
        division = await AddPlayers(division, 2);
        division = await Ok("POST", $"/divisions/{Id(division)}/draw");
        division.GetProperty("signUp").GetProperty("isOpen").GetBoolean().Should().BeFalse();
        await Refused(division, "closed", Someone());

        var waiting = Id(division.GetProperty("signUps")[0]);
        (await Send("POST", $"/sign-ups/{waiting}/approve")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Send("POST", $"/sign-ups/{waiting}/decline")).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pairs_sign_up_together_and_nobody_signs_up_twice()
    {
        var division = await SignUpDivisionAsync(new { pairing = "OwnPartner" }, limit: 1);
        object Named(string name) => new { name, municipality = "Mamburao", province = "Occidental Mindoro", level = "Novice" };

        await Refused(division, "both players", Named("Ana Reyes"));
        await Refused(division, "already signed up", Named("Ana Reyes"), Named(" ana  reyes"));
        var code = await SignUp(division, Named("Ana Reyes"), Named("Joy Cruz"));
        await Refused(division, "already signed up", Named("Leo Santos"), Named("JOY CRUZ"));

        // Until the organizer decides, nothing of it is on the public page.
        var shown = await Public();
        shown.GetProperty("signUps").GetArrayLength().Should().Be(0);
        shown.ToString().Should().NotContain("Ana Reyes").And.NotContain(code);

        division = await Decide(division, code, "approve");
        division.GetProperty("entries")[0].GetProperty("players").GetArrayLength().Should().Be(2);
        division.GetProperty("signUp").GetProperty("taken").GetInt32().Should().Be(1);
        await Refused(division, "already signed up", Named("Ana Reyes"), Named("Leo Santos"));

        // Someone who was declined may try again.
        code = await SignUp(division, Named("Leo Santos"), Named("Mia Tan"));
        await Decide(division, code, "decline");
        await SignUp(division, Named("Leo Santos"), Named("Mia Tan"));
    }

    [Fact]
    public async Task Whole_teams_sign_up_or_the_organizer_forms_them()
    {
        var battle = new { type = "GroupBattle", battleDoubles = 1, teamMin = 2, teamMax = 3 };
        var division = await SignUpDivisionAsync(battle);
        var url = $"/public/{_slug}/divisions/{Id(division)}/sign-ups";
        object Team(string? teamName) => new { teamName, players = new[] { Someone(), Someone() } };

        (await Send("POST", url, Team(null), null)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Send("POST", url, Team("Net Setters"), null)).Status.Should().Be(HttpStatusCode.OK);
        (await Send("POST", url, Team("net setters "), null)).Status.Should().Be(HttpStatusCode.BadRequest);

        var settings = new Dictionary<string, object>
        {
            ["name"] = "Battle", ["sport"] = "Pickleball", ["scoring"] = "pickleball-1x11", ["type"] = "GroupBattle",
            ["battleDoubles"] = 1, ["teamMin"] = 2, ["teamMax"] = 3, ["pairing"] = "SetByOrganizer",
        };
        (await Send("PUT", $"/divisions/{Id(division)}", settings)).Status.Should()
            .Be(HttpStatusCode.BadRequest, "a whole team is still waiting for an answer");
        await Ok("POST", $"/sign-ups/{Id((await Reload(division)).GetProperty("signUps")[0])}/decline");
        division = await Ok("PUT", $"/divisions/{Id(division)}", settings);
        division.GetProperty("signUp").GetProperty("kind").GetString().Should().Be("Player");

        for (var i = 0; i < 5; i++)
            division = await Decide(division, await SignUp(division, Someone()), "approve");
        var waiting = division.GetProperty("waitingPlayers").EnumerateArray().Select(Id).ToList();
        waiting.Should().HaveCount(5);

        var teams = $"/divisions/{Id(division)}/teams";
        (await Send("POST", teams, new { teamName = "A", playerIds = waiting.Take(1) })).Status
            .Should().Be(HttpStatusCode.BadRequest);
        division = await Ok("POST", teams, new { teamName = "A", playerIds = waiting.Take(2) });
        (await Send("POST", teams, new { teamName = "B", playerIds = waiting.Skip(1).Take(2) })).Status
            .Should().Be(HttpStatusCode.BadRequest, "one of them is in team A");
        division = await Ok("POST", teams, new { teamName = "B", playerIds = waiting.Skip(2).Take(2) });

        var draw = $"/divisions/{Id(division)}/draw";
        (await Send("POST", draw)).Status.Should().Be(HttpStatusCode.BadRequest, "one player has no team");
        await Ok("POST", $"/entries/{Id(division.GetProperty("entries")[0])}/players/{waiting[4]}");
        await Ok("POST", draw);
        await Ok("DELETE", draw);

        division = await Ok("DELETE", $"/entries/{Id(division.GetProperty("entries")[0])}");
        division.GetProperty("waitingPlayers").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public async Task One_visitor_cannot_flood_the_form()
    {
        var division = await SignUpDivisionAsync(new { type = "Singles" });
        for (var i = 0; i < 30; i++)
            await SignUp(division, Someone());

        async Task<HttpStatusCode> From(string? address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"/api/tournaments/public/{_slug}/divisions/{Id(division)}/sign-ups")
            {
                Content = JsonContent.Create(new { players = new[] { Someone() } }),
            };
            if (address is not null)
                request.Headers.Add("X-Real-IP", address);
            using var response = await _client.SendAsync(request);
            return response.StatusCode;
        }
        (await From(null)).Should().Be(HttpStatusCode.TooManyRequests);
        (await From("203.0.113.9")).Should().Be(HttpStatusCode.OK, "someone else is not held back");
    }

    [Fact]
    public async Task Only_its_own_organizer_decides_a_sign_up()
    {
        var division = await SignUpDivisionAsync(new { type = "Singles" });
        await SignUp(division, Someone());
        var id = Id((await Reload(division)).GetProperty("signUps")[0]);
        var other = await OrganizerAsync("two@example.com");

        foreach (var what in new[] { "approve", "decline" })
            (await Send("POST", $"/sign-ups/{id}/{what}", null, other)).Status.Should().Be(HttpStatusCode.NotFound);
        (await Send("GET", "/public/sign-ups/not-a-code", null, null)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // ── Keeping score ────────────────────────────────────────────────

    private async Task<string> ScorerAsync(JsonElement match, int line = 0) =>
        "/public/scoresheets/" + (await Ok("POST", $"/matches/{Id(match)}/scorer?line={line}"))
            .GetProperty("code").GetString();

    private Task<(HttpStatusCode Status, JsonElement Body)> Tap(
        string sheet, int version, int home, int away, string? points = null) =>
        Send("PUT", sheet, new
        {
            version, log = new { events = new string('H', version + 1) }, scores = new[] { new { home, away } }, points,
        }, null);

    private static object Played(int home, int away) =>
        new { outcome = "Played", scores = new[] { new { home, away } } };

    [Fact]
    public async Task A_second_phone_goes_on_where_the_first_stopped()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 2));
        var match = Match(division, 1, 0);
        var sheet = await ScorerAsync(match);
        (await ScorerAsync(match)).Should().Be(sheet, "asking again gives the same link");

        (await Tap(sheet, 0, 1, 0)).Status.Should().Be(HttpStatusCode.OK);
        (await Tap(sheet, 1, 2, 0)).Body.GetProperty("data").GetProperty("version").GetInt32().Should().Be(2);

        var (_, second) = await Send("GET", sheet, null, null);
        second.GetProperty("data").GetProperty("version").GetInt32().Should().Be(2);
        second.GetProperty("data").GetProperty("log").GetProperty("events").GetString().Should().Be("HH");

        (await Tap(sheet, 2, 3, 0)).Status.Should().Be(HttpStatusCode.OK);
        (await Tap(sheet, 2, 2, 1)).Status.Should().Be(HttpStatusCode.Conflict, "the first phone is behind now");

        var live = (await Public()).GetProperty("matches")[0].GetProperty("live");
        live.GetProperty("scores")[0].GetProperty("home").GetInt32().Should().Be(3);

        (await Tap(sheet, 3, -1, 0)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Tap(sheet, 3, 1, 0, "<b>")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Finishing_enters_the_result_once_and_only_the_organizer_changes_it()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4));
        var match = Match(division, 1, 0);
        var sheet = await ScorerAsync(match);
        await Tap(sheet, 0, 10, 4);

        (await Send("POST", $"{sheet}/finish", Played(10, 4), null)).Status.Should().Be(HttpStatusCode.BadRequest);
        for (var i = 0; i < 2; i++) // the phone may not have heard the first answer
            (await Send("POST", $"{sheet}/finish", Played(11, 4), null)).Status.Should().Be(HttpStatusCode.OK);
        (await Send("POST", $"{sheet}/finish", Played(4, 11), null)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Tap(sheet, 1, 0, 0)).Status.Should().Be(HttpStatusCode.BadRequest);

        division = await Reload(division);
        EntryId(Match(division, 2, 0), "home").Should().Be(EntryId(match, "home"), "the winner goes through");
        Match(division, 1, 0).GetProperty("live").ValueKind.Should().Be(JsonValueKind.Null);

        // The organizer takes it back, and the scorer can go on.
        division = await Ok("DELETE", $"/matches/{Id(match)}/result");
        Match(division, 1, 0).GetProperty("live").ValueKind.Should().Be(JsonValueKind.Null);
        (await Tap(sheet, 1, 10, 5)).Status.Should().Be(HttpStatusCode.OK);

        await Ok("DELETE", $"/matches/{Id(match)}/scorer");
        (await Send("GET", sheet, null, null)).Status.Should().Be(HttpStatusCode.NotFound);
        (await ScorerAsync(match)).Should().NotBe(sheet);
    }

    [Fact]
    public async Task Other_players_start_with_an_empty_sheet()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4));
        var match = Match(division, 1, 0);
        var sheet = await ScorerAsync(match);
        await Tap(sheet, 0, 1, 0);

        await Ok("POST", $"/divisions/{Id(division)}/draw/swap", new
        {
            entry1Id = EntryId(match, "home"), entry2Id = EntryId(Match(division, 1, 1), "home"),
        });
        var (_, body) = await Send("GET", sheet, null, null);
        body.GetProperty("data").GetProperty("log").ValueKind.Should().Be(JsonValueKind.Null);
        (await Public()).GetProperty("matches")[0].GetProperty("live").ValueKind.Should().Be(JsonValueKind.Null);
        (await Tap(sheet, 1, 1, 0)).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Each_match_in_a_battle_has_its_own_link()
    {
        var (division, match) = await BattleAsync(new { battleDoubles = 1, battleSingles = 1 });
        var (home, away) = (Team(division, match, "home"), Team(division, match, "away"));
        (await Send("POST", $"/matches/{Id(match)}/scorer?line=1")).Status.Should().Be(HttpStatusCode.BadRequest);
        await Ok("PUT", $"/matches/{Id(match)}/lineups", new
        {
            lines = new object[]
            {
                new { homePlayerIds = home.Take(2), awayPlayerIds = away.Take(2) },
                new { homePlayerIds = home.Skip(2).Take(1), awayPlayerIds = away.Skip(2).Take(1) },
            },
            publish = true,
        });
        (await Send("POST", $"/matches/{Id(match)}/scorer")).Status.Should().Be(HttpStatusCode.NotFound);

        var (one, two) = (await ScorerAsync(match, 1), await ScorerAsync(match, 2));
        one.Should().NotBe(two);
        var (_, body) = await Send("GET", one, null, null);
        body.GetProperty("data").GetProperty("home").GetProperty("players").GetArrayLength().Should().Be(2);

        await Tap(two, 0, 3, 2);
        await Send("POST", $"{one}/finish", Played(11, 5), null);
        var lines = Match(await Reload(division), 1, 0).GetProperty("battle").GetProperty("lines");
        lines[0].GetProperty("winner").GetString().Should().Be("Home");
        lines[1].GetProperty("live").GetProperty("scores")[0].GetProperty("away").GetInt32().Should().Be(2);
    }

    // ── Public page ──────────────────────────────────────────────────

    [Fact]
    public async Task The_public_page_hides_drafts_levels_and_places_the_organizer_hid()
    {
        var division = await AddPlayers(await DivisionAsync(new { type = "Singles", hidePlaces = true }), 2);
        await Ok("POST", $"/divisions/{Id(division)}/draw");

        (await Public()).GetProperty("matches").GetArrayLength().Should().Be(0);
        await Ok("POST", $"/divisions/{Id(division)}/draw/publish");

        var shown = await Public();
        shown.GetProperty("matches").GetArrayLength().Should().Be(1);
        var player = shown.GetProperty("entries")[0].GetProperty("players")[0];
        player.GetProperty("name").GetString().Should().NotBeEmpty();
        foreach (var field in new[] { "level", "club", "municipality", "province" })
            player.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Null, field);

        (await Send("GET", "/public/no-such-event", null, null)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_a_tournament_with_results_takes_everything_with_it()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4));
        await Win(division, Match(division, 1, 0), "Home");

        (await Send("DELETE", $"/{_tournament}")).Status.Should().Be(HttpStatusCode.Conflict);
        (await Send("DELETE", $"/{_tournament}?force=true")).Status.Should().Be(HttpStatusCode.OK);
        (await Send("GET", $"/public/{_slug}", null, null)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // ── Finishing ────────────────────────────────────────────────────

    [Fact]
    public async Task Finishing_asks_first_while_matches_have_no_result()
    {
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 2));

        var (status, body) = await Send("POST", $"/{_tournament}/finish");
        status.Should().Be(HttpStatusCode.Conflict);
        body.GetProperty("message").GetString().Should().StartWith("1 match has no result yet");
        body.GetProperty("data").GetProperty("needsConfirmation").GetBoolean().Should().BeTrue();

        await Win(division, Match(division, 1, 0), "Home");
        await Ok("POST", $"/{_tournament}/finish");

        var (_, page) = await Send("GET", $"/public/{_slug}", null, null);
        page.GetProperty("data").GetProperty("finishedAt").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Fact]
    public async Task A_finished_tournament_refuses_changes_until_it_is_reopened()
    {
        var open = await SignUpDivisionAsync(new { type = "Singles" });
        var division = await Draw(await AddPlayers(await DivisionAsync(new { type = "Singles" }), 4));
        var match = Match(division, 1, 0);
        var link = $"/public/scoresheets/{(await Ok("POST", $"/matches/{Id(match)}/scorer")).GetProperty("code")}";
        var rally = new { version = 0, log = new { }, scores = new[] { new { home = 1, away = 0 } } };
        var won = new { outcome = "Played", scores = new[] { new { home = 11, away = 5 } } };
        await Ok("POST", $"/{_tournament}/finish?force=true");

        foreach (var (method, url, body) in new (string, string, object?)[]
        {
            ("PUT", $"/matches/{Id(match)}/result", won),
            ("PUT", link, rally),
            ("POST", $"{link}/finish", won),
            ("DELETE", $"/matches/{Id(match)}/scorer", null),
            ("POST", $"/matches/{Id(Match(division, 1, 1))}/scorer", null),
            ("DELETE", $"/divisions/{Id(division)}/draw?force=true", null),
            ("DELETE", $"/divisions/{Id(division)}?force=true", null),
            ("POST", $"/divisions/{Id(open)}/entries", new { entries = new[] { new { players = new[] { Someone() } } } }),
            ("PUT", $"/divisions/{Id(open)}/sign-up", new { isOpen = true }),
            ("POST", $"/{_tournament}/divisions", new
            {
                name = "Late", sport = "Pickleball", type = "Singles", scoring = "pickleball-1x11",
            }),
        })
        {
            var (status, answer) = await Send(method, url, body);
            status.Should().Be(HttpStatusCode.BadRequest, $"{method} {url}");
            answer.GetProperty("message").GetString().Should().Contain("finished", $"{method} {url}");
        }
        await Refused(open, "closed", Someone());
        (await Ok("GET", link)).GetProperty("isLocked").GetBoolean().Should().BeTrue();

        await Ok("DELETE", $"/{_tournament}/finish");

        await Ok("PUT", link, rally); // the rallies are still there to go on from
        await Win(division, match, "Home");
    }

    // ── Logos ────────────────────────────────────────────────────────

    private const string Picture = "https://res.cloudinary.com/demo/image/upload/new.jpg";

    [Fact]
    public async Task The_tournament_and_its_clubs_can_each_have_a_ready_made_or_an_uploaded_logo()
    {
        await AddPlayers(await DivisionAsync(new { type = "Singles" }), 2); // club Picklers

        await UploadLogo(null);
        await Logo("picklers", "ball-blue");
        var saved = await Logo("Not in this event", "star-navy");
        saved.GetProperty("logo").GetString().Should().Be(Picture);
        saved.GetProperty("logos").GetArrayLength().Should().Be(2);

        var shown = await PublicLogos();
        shown.Should().Equal(("picklers", "ball-blue"));

        (await Logo(null, null)).GetProperty("logo").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task A_name_has_one_logo_however_it_is_typed()
    {
        await Logo("Picklers", "ball-blue");
        var saved = await UploadLogo(" PICKLERS ");

        var logo = saved.GetProperty("logos").EnumerateArray().Should().ContainSingle().Subject;
        logo.GetProperty("logo").GetString().Should().Be(Picture);
    }

    [Fact]
    public async Task A_hidden_club_does_not_come_out_through_its_logo()
    {
        await AddPlayers(await DivisionAsync(new { type = "Singles", hidePlaces = true }), 2);
        await Logo("Picklers", "ball-blue");

        (await PublicLogos()).Should().BeEmpty();
    }

    [Fact]
    public async Task A_renamed_team_keeps_its_logo()
    {
        var (division, _) = await BattleAsync(new { });
        await Logo("Net Setters", "ball-blue");
        var team = division.GetProperty("entries").EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == "Net Setters");

        await Ok("PUT", $"/entries/{Id(team)}", new { teamName = "Net Getters" });

        (await PublicLogos()).Should().Equal(("Net Getters", "ball-blue"));
    }

    [Theory]
    [InlineData("https://example.com/a.png")]
    [InlineData("Ball Blue")]
    public async Task A_chosen_logo_must_be_a_key_and_not_an_address(string preset)
    {
        var (status, _) = await Send("PUT", $"/{_tournament}/logo", new { preset });
        status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Another_organizer_cannot_change_a_logo()
    {
        var other = await OrganizerAsync("two@example.com");
        var (status, _) = await Send("PUT", $"/{_tournament}/logo", new { preset = "ball-blue" }, other);
        status.Should().Be(HttpStatusCode.NotFound);
    }

    private Task<JsonElement> Logo(string? name, string? preset) =>
        Ok("PUT", $"/{_tournament}/logo", new { name, preset });

    private async Task<JsonElement> UploadLogo(string? name)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "logo.png" } };
        if (name is not null)
            form.Add(new StringContent(name), "name");
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/tournaments/{_tournament}/logo/upload") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _organizer);

        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private async Task<List<(string?, string?)>> PublicLogos()
    {
        var (_, body) = await Send("GET", $"/public/{_slug}", null, null);
        return body.GetProperty("data").GetProperty("logos").EnumerateArray()
            .Select(l => (l.GetProperty("name").GetString(), l.GetProperty("logo").GetString())).ToList();
    }

    // ── Helpers ──────────────────────────────────────────────────────

    private async Task<string> OrganizerAsync(string email)
    {
        await Ok("POST", "/admin/organizers", new { name = email, email, password = Password }, _admin);
        var (_, session) = await Send("POST", "/auth/login", new { email, password = Password }, null);
        return session.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private Task<JsonElement> DivisionAsync(object settings)
    {
        var body = new Dictionary<string, object>
        {
            ["name"] = "Pickleball", ["sport"] = "Pickleball", ["scoring"] = "pickleball-1x11",
        };
        foreach (var property in settings.GetType().GetProperties())
            body[property.Name] = property.GetValue(settings)!;
        return Ok("POST", $"/{_tournament}/divisions", body);
    }

    private async Task<JsonElement> SignUpDivisionAsync(object settings, int? limit = null) =>
        await Ok("PUT", $"/divisions/{Id(await DivisionAsync(settings))}/sign-up", new { isOpen = true, limit });

    private async Task<string> SignUp(JsonElement division, params object[] players)
    {
        var (status, body) = await Send("POST", $"/public/{_slug}/divisions/{Id(division)}/sign-ups", new { players }, null);
        status.Should().Be(HttpStatusCode.OK, body.ToString());
        return body.GetProperty("data").GetProperty("code").GetString()!;
    }

    private async Task Refused(JsonElement division, string because, params object[] players)
    {
        var (status, body) = await Send("POST", $"/public/{_slug}/divisions/{Id(division)}/sign-ups", new { players }, null);
        status.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("message").GetString().Should().Contain(because);
    }

    private async Task<(string? State, int? Place)> StatusAsync(string code)
    {
        var (_, body) = await Send("GET", $"/public/sign-ups/{code}", null, null);
        var place = body.GetProperty("data").GetProperty("waitlistPlace");
        return (body.GetProperty("data").GetProperty("state").GetString(),
            place.ValueKind == JsonValueKind.Number ? place.GetInt32() : null);
    }

    private static int SignUpId(JsonElement division, string code) => Id(division.GetProperty("signUps")
        .EnumerateArray().Single(s => s.GetProperty("code").GetString() == code));

    private async Task<JsonElement> Decide(JsonElement division, string code, string what) =>
        await Ok("POST", $"/sign-ups/{SignUpId(await Reload(division), code)}/{what}");

    private object Someone() => new
    {
        name = $"Player N{++_named}", municipality = "Mamburao", province = "Occidental Mindoro",
        club = "Picklers", level = "Beginner",
    };

    private Task<JsonElement> AddPlayers(JsonElement division, int count) =>
        Ok("POST", $"/divisions/{Id(division)}/entries", new
        {
            entries = Enumerable.Range(0, count).Select(_ => new { players = new[] { Someone() } }).ToList(),
        });

    private async Task<(JsonElement Division, JsonElement Match)> BattleAsync(object settings)
    {
        var division = await Ok("POST", $"/{_tournament}/divisions", new
        {
            name = "Battle", sport = "Pickleball", scoring = "pickleball-1x11", type = "GroupBattle",
            battleDoubles = settings.GetType().GetProperty("battleDoubles")?.GetValue(settings) ?? 3,
            battleSingles = settings.GetType().GetProperty("battleSingles")?.GetValue(settings) ?? 0,
        });
        division = await Ok("POST", $"/divisions/{Id(division)}/entries", new
        {
            entries = new[] { "Net Setters", "Baseline Barkada" }.Select(teamName => new
            {
                teamName, players = Enumerable.Range(0, 5).Select(_ => Someone()).ToList(),
            }).ToList(),
        });
        division = await Draw(division);
        return (division, Match(division, 1, 0));
    }

    private async Task<JsonElement> Draw(JsonElement division)
    {
        await Ok("POST", $"/divisions/{Id(division)}/draw");
        return await Ok("POST", $"/divisions/{Id(division)}/draw/publish");
    }

    private Task<JsonElement> Reload(JsonElement division) => Ok("GET", $"/divisions/{Id(division)}");

    private Task<JsonElement> Win(JsonElement division, JsonElement match, string side, int loser = 5) =>
        Ok("PUT", $"/matches/{Id(match)}/result", new
        {
            outcome = "Played",
            scores = new[] { side == "Home" ? new { home = 11, away = loser } : new { home = loser, away = 11 } },
        });

    private Task<JsonElement> Line(JsonElement match, int number, int home, int away) =>
        Ok("PUT", $"/matches/{Id(match)}/lines/{number}/result",
            new { outcome = "Played", scores = new[] { new { home, away } } });

    private async Task<JsonElement> Public()
    {
        var (status, body) = await Send("GET", $"/public/{_slug}", null, null);
        status.Should().Be(HttpStatusCode.OK);
        return body.GetProperty("data").GetProperty("divisions")[0];
    }

    private static int Id(JsonElement element) => element.GetProperty("id").GetInt32();

    private static JsonElement Match(JsonElement division, int round, int position) =>
        division.GetProperty("matches").EnumerateArray().Single(m =>
            m.GetProperty("stage").GetString() == "Knockout"
            && m.GetProperty("round").GetInt32() == round && m.GetProperty("position").GetInt32() == position);

    private static List<JsonElement> Group(JsonElement division, int number) =>
        division.GetProperty("matches").EnumerateArray().Where(m =>
            m.GetProperty("stage").GetString() == "Group"
            && m.GetProperty("groupNumber").GetInt32() == number).ToList();

    private static int? EntryId(JsonElement match, string side) =>
        match.GetProperty(side).GetProperty("entryId") is { ValueKind: JsonValueKind.Number } id ? id.GetInt32() : null;

    private static string? Winner(JsonElement match) => match.GetProperty("winner").GetString();

    private static List<int> Players(JsonElement division) => division.GetProperty("entries").EnumerateArray()
        .SelectMany(e => e.GetProperty("players").EnumerateArray()).Select(Id).ToList();

    private static List<int> Team(JsonElement division, JsonElement match, string side) =>
        division.GetProperty("entries").EnumerateArray().Single(e => Id(e) == EntryId(match, side))
            .GetProperty("players").EnumerateArray().Select(Id).ToList();

    private Task<(HttpStatusCode Status, JsonElement Body)> Send(string method, string url, object? body = null) =>
        Send(method, url, body, _organizer);

    private async Task<(HttpStatusCode Status, JsonElement Body)> Send(
        string method, string url, object? body, string? token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/tournaments" + url)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private async Task<JsonElement> Ok(string method, string url, object? body = null, string? token = null)
    {
        var (status, answer) = await Send(method, url, body, token ?? _organizer);
        status.Should().Be(HttpStatusCode.OK, $"{method} {url}: {answer}");
        return answer.GetProperty("data");
    }
}
