using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Ralphy.Tests.Contract;

/// <summary>
/// Uses the API the way its clients do, start to finish, and writes down each
/// status and response shape. Later steps use ids returned by earlier ones.
/// </summary>
public sealed class ApiWalkthrough(HttpClient client, StringBuilder log)
{
    private const string Password = "Str0ng!pass";

    private string _adminRefresh = "";
    private string _workerRefresh = "";
    private string _workerId = "";
    private string _organizerRefresh = "";

    public string Admin { get; private set; } = "";
    public string Worker { get; private set; } = "";
    public string Organizer { get; private set; } = "";

    public async Task RunAsync()
    {
        await SignInAsync();
        await SessionsAsync();
        await PortfolioAsync();
        await AboutAndContactAsync();
        await ShoppingListAsync();
        await WorkAsync();
        await WorkUsersAsync();
        await TournamentSetupAsync();
        await TournamentPlayAsync();
        await TournamentSignUpAsync();
        await TournamentScoringAsync();
        await RefusalsAsync();
    }

    public async Task SignInAsync()
    {
        await Send("POST", "/api/auth/register", new
        {
            username = "ralph", email = "ralph@example.com",
            password = Password, confirmPassword = Password,
        });
        var admin = await Send("POST", "/api/auth/login",
            new { email = "ralph@example.com", password = Password });
        Admin = Text(admin, "accessToken");
        _adminRefresh = Text(admin, "refreshToken");

        var user = await Send("POST", "/api/work/admin/users",
            new { username = "worker", email = "worker@example.com", password = Password }, Admin);
        _workerId = Text(user, "publicId");

        var worker = await Send("POST", "/api/work/auth/login",
            new { email = "worker@example.com", password = Password });
        Worker = Text(worker, "accessToken");
        _workerRefresh = Text(worker, "refreshToken");

        await Send("POST", "/api/tournaments/admin/organizers",
            new { name = "Organizer", email = "organizer@example.com", password = Password }, Admin);
        var organizer = await Send("POST", "/api/tournaments/auth/login",
            new { email = "organizer@example.com", password = Password });
        Organizer = Text(organizer, "accessToken");
        _organizerRefresh = Text(organizer, "refreshToken");
    }

    public async Task<string> CreateTokenAsync(params string[] scopes) =>
        Text(await Send("POST", "/api/work/tokens", new { name = "token", scopes }, Worker), "token");

    private async Task SessionsAsync()
    {
        await Send("GET", "/api/auth/me", token: Admin);
        var admin = await Send("POST", "/api/auth/refresh", new { refreshToken = _adminRefresh });
        await Send("POST", "/api/auth/revoke",
            new { refreshToken = Text(admin, "refreshToken") }, Admin);

        await Send("GET", "/api/work/auth/me", token: Worker);
        var worker = await Send("POST", "/api/work/auth/refresh", new { refreshToken = _workerRefresh });
        await Send("POST", "/api/work/auth/revoke",
            new { refreshToken = Text(worker, "refreshToken") });
    }

    private async Task PortfolioAsync()
    {
        var place = Id(await Send("POST", "/api/locations", new
        {
            placeName = "Apo Reef", latitude = 12.66, longitude = 120.42, description = "A reef",
        }, Admin));
        await Send("PUT", $"/api/locations/{place}", new
        {
            placeName = "Apo Reef", latitude = 12.67, longitude = 120.42, description = "A reef",
        }, Admin);

        var post = Id(await Send("POST", "/api/posts",
            new { title = "Diving", content = "<p>Blue</p>", locationId = place }, Admin));
        await Send("PUT", $"/api/posts/{post}",
            new { title = "Diving again", content = "<p>Blue</p>", locationId = place }, Admin);

        var photo = Id(await Upload($"/api/photos/upload/{post}", "file", "image/jpeg", Admin,
            ("caption", "A turtle"), ("takenAt", "2026-01-05T09:00:00Z"),
            ("latitude", "12.66"), ("longitude", "120.42"), ("sortOrder", "0"),
            ("camera", "X-T5"), ("lens", "23mm"), ("fNumber", "2.8"),
            ("exposureTime", "0.01"), ("iso", "200"), ("focalLength", "23"),
            ("editedWith", "Lightroom")));
        await Send("PATCH", $"/api/photos/{photo}", new { caption = "Two turtles" }, Admin);
        await Send("PUT", $"/api/photos/{photo}/camera", new { camera = "X-T5", iso = 400 }, Admin);
        await Send("PUT", $"/api/photos/post/{post}/order",
            new { photoIds = new[] { int.Parse(photo) } }, Admin);
        await Send("GET", "/api/photos/dimensions/status", token: Admin);
        await Send("POST", "/api/photos/dimensions/backfill", token: Admin);
        var video = Id(await Upload($"/api/videos/upload/{post}", "file", "video/mp4", Admin));

        await Send("POST", "/api/tags", new { name = "sea" }, Admin);
        await Send("POST", $"/api/tags/assign/{post}", new { tags = new[] { "sea", "reef" } }, Admin);
        await Send("PUT", $"/api/posts/{post}/publish", token: Admin);
        var comment = Id(await Send("POST", $"/api/comments/post/{post}", new
        {
            authorName = "A reader", authorEmail = "reader@example.com", content = "Nice shot",
        }));

        await Send("GET", "/api/posts");
        await Send("GET", "/api/posts?tag=sea");
        await Send("GET", $"/api/posts/{post}");
        await Send("GET", $"/api/posts/location/{place}");
        await Send("GET", "/api/posts/all", token: Admin);
        await Send("GET", "/api/locations");
        await Send("GET", "/api/locations/all", token: Admin);
        await Send("GET", $"/api/locations/{place}");
        await Send("GET", $"/api/photos/post/{post}");
        await Send("GET", "/api/photos/random?count=3");
        await Send("GET", $"/api/videos/post/{post}");
        await Send("GET", "/api/tags");
        var tag = Id(await Send("GET", "/api/tags/all", token: Admin));
        await Send("GET", "/api/tags/sea/posts");
        await Send("GET", $"/api/comments/post/{post}");
        await Send("GET", "/api/sitemap.xml");

        await Send("DELETE", $"/api/comments/{comment}", token: Admin);
        await Send("DELETE", $"/api/videos/{video}", token: Admin);
        await Send("DELETE", $"/api/photos/{photo}", token: Admin);
        await Send("DELETE", $"/api/tags/remove/{post}", token: Admin);
        await Send("DELETE", $"/api/tags/{tag}", token: Admin);
        await Send("PUT", $"/api/posts/{post}/unpublish", token: Admin);
        await Send("DELETE", $"/api/locations/{place}", token: Admin);
        await Send("DELETE", $"/api/posts/{post}", token: Admin);
        await Send("DELETE", $"/api/locations/{place}", token: Admin);
    }

    private async Task AboutAndContactAsync()
    {
        await Send("PUT", "/api/about", new
        {
            displayName = "Ralph", headline = "Developer", bio = "Hello",
            instagramUrl = "https://example.com/i", linkedInUrl = "https://example.com/l",
            gitHubUrl = "https://example.com/g", youTubeUrl = "https://example.com/y",
        }, Admin);

        var job = new
        {
            role = "Developer", company = "Somewhere", period = "2020-2024",
            description = "Work", tags = new[] { "dotnet" }, displayOrder = 1,
        };
        var experience = Id(await Send("POST", "/api/about/experience", job, Admin));
        await Send("PUT", $"/api/about/experience/{experience}", job, Admin);

        var csharp = new { name = "C#", percentage = 90, category = 0, displayOrder = 1 };
        var skill = Id(await Send("POST", "/api/about/skills", csharp, Admin));
        await Send("PUT", $"/api/about/skills/{skill}", csharp, Admin);

        await Upload("/api/about/cv", "file", "application/pdf", Admin);
        await Upload("/api/about/profile-image", "file", "image/jpeg", Admin);
        await Upload("/api/about/cover-image", "file", "image/jpeg", Admin);
        await Send("GET", "/api/about");

        await Send("DELETE", "/api/about/cv", token: Admin);
        await Send("DELETE", $"/api/about/skills/{skill}", token: Admin);
        await Send("DELETE", $"/api/about/experience/{experience}", token: Admin);

        var message = Id(await Send("POST", "/api/contact", new
        {
            authorName = "A visitor", authorEmail = "visitor@example.com",
            subject = "Hello", message = "Nice site",
        }));
        await Send("GET", "/api/contact/messages", token: Admin);
        await Send("GET", "/api/contact/messages/unread-count", token: Admin);
        await Send("PATCH", $"/api/contact/messages/{message}/read", token: Admin);
        await Send("DELETE", $"/api/contact/messages/{message}", token: Admin);
    }

    private async Task ShoppingListAsync()
    {
        await Upload("/api/shopping-list/parse", "image", "image/jpeg", token: null);

        client.DefaultRequestHeaders.Add("X-Api-Key", ApiHost.ShoppingListKey);
        await Upload("/api/shopping-list/parse", "image", "image/jpeg", token: null);
        client.DefaultRequestHeaders.Remove("X-Api-Key");
    }

    private async Task WorkAsync()
    {
        var label = Id(await Send("POST", "/api/work/labels",
            new { name = "Urgent", colorHex = "#FF0000" }, Worker));
        await Send("PUT", $"/api/work/labels/{label}",
            new { name = "Soon", colorHex = "#FFAA00" }, Worker);
        await Send("GET", "/api/work/labels", token: Worker);

        var helper = Text(await Send("POST", "/api/work/admin/users",
            new { username = "helper", email = "helper@example.com", password = Password }, Admin), "publicId");
        await Send("GET", "/api/work/users/directory", token: Worker);

        var plan = new
        {
            name = "Website", description = "A site", colorHex = "#00AAFF", status = "Active",
            startDate = "2026-01-01", targetEndDate = "2026-02-01",
        };
        var project = Text(await Send("POST", "/api/work/projects", plan, Worker), "publicId");
        await Send("PUT", $"/api/work/projects/{project}", plan, Worker);
        await Send("POST", $"/api/work/projects/{project}/members",
            new { userPublicId = helper, role = "Member" }, Worker);
        await Send("PATCH", $"/api/work/projects/{project}/members/{helper}",
            new { role = "Viewer" }, Worker);
        await Send("GET", $"/api/work/projects/{project}/members", token: Worker);

        object Task(string title) => new
        {
            title, summary = "Short", description = "Long", status = "Todo", priority = "High",
            startDate = "2026-01-02", dueDate = "2026-01-20",
            projectPublicId = project, assigneePublicId = _workerId,
            labelIds = new[] { int.Parse(label) },
        };
        var task = Text(await Send("POST", "/api/work/tasks", Task("Build it"), Worker), "publicId");
        await Send("PUT", $"/api/work/tasks/{task}", Task("Build it well"), Worker);
        await Send("PATCH", $"/api/work/tasks/{task}/move",
            new { status = "InProgress", newIndex = 0 }, Worker);
        await Send("PATCH", $"/api/work/tasks/{task}/status",
            new { status = "Done", completedAt = "2026-01-10T08:00:00Z" }, Worker);
        await Send("PATCH", $"/api/work/tasks/{task}/assignee",
            new { assigneePublicId = _workerId }, Worker);

        // The API refuses time logs older than 90 days, so these follow the clock.
        var yesterday = DateTime.UtcNow.Date.AddDays(-1).AddHours(2);
        var entry = new
        {
            taskDescription = "Built it", loggedAt = yesterday,
            duration = 1.5, workItemId = task,
        };
        var time = Id(await Send("POST", "/api/work/logs", entry, Worker));
        await Send("PUT", $"/api/work/logs/{time}", entry, Worker);

        await Send("GET", "/api/work/logs", token: Worker);
        await Send("GET", "/api/work/logs/export", token: Worker);
        await Send("GET", "/api/work/accomplishments?tz=Asia/Manila"
            + $"&from={yesterday.AddDays(-2):yyyy-MM-dd}&to={yesterday.AddDays(2):yyyy-MM-dd}",
            token: Worker);
        await Send("GET", "/api/work/tasks", token: Worker);
        await Send("GET", "/api/work/tasks/board", token: Worker);
        await Send("GET", $"/api/work/tasks/{task}", token: Worker);
        await Send("GET", "/api/work/tasks/export", token: Worker);
        await Send("GET", "/api/work/projects", token: Worker);
        await Send("GET", $"/api/work/projects/{project}", token: Worker);
        await Send("GET", $"/api/work/projects/{project}/timeline", token: Worker);

        // An edit made offline against an old copy: 409 plus the current record.
        await Send("PUT", $"/api/work/logs/{time}", new
        {
            taskDescription = "Built it", loggedAt = yesterday,
            duration = 2, expectedUpdatedAt = "2020-01-01T00:00:00Z",
        }, Worker);

        await Send("DELETE", $"/api/work/logs/{time}", token: Worker);
        await Send("DELETE", $"/api/work/tasks/{task}", token: Worker);
        await Send("DELETE", $"/api/work/projects/{project}/members/{helper}", token: Worker);
        await Send("DELETE", $"/api/work/projects/{project}", token: Worker);
        await Send("DELETE", $"/api/work/labels/{label}", token: Worker);

        await Send("POST", "/api/work/tokens",
            new { name = "Claude", scopes = new[] { "tasks:read" } }, Worker);
        var token = Id(await Send("GET", "/api/work/tokens", token: Worker));
        await Send("DELETE", $"/api/work/tokens/{token}", token: Worker);
    }

    private async Task WorkUsersAsync()
    {
        await Send("GET", "/api/work/admin/users", token: Admin);
        await Send("PUT", $"/api/work/admin/users/{_workerId}",
            new { username = "worker2", email = "worker2@example.com" }, Admin);
        await Send("POST", $"/api/work/admin/users/{_workerId}/reset-password",
            new { newPassword = Password }, Admin);
        await Send("PATCH", $"/api/work/admin/users/{_workerId}/deactivate", token: Admin);
        await Send("PATCH", $"/api/work/admin/users/{_workerId}/activate", token: Admin);
    }

    private static object Player(string name) => new
    {
        name, municipality = "Mamburao", province = "Occidental Mindoro", club = "Picklers", level = "Beginner",
    };

    private static object Entries(int count) => new
    {
        entries = Enumerable.Range(1, count).Select(i => new { players = new[] { Player($"Player {i}") } }),
    };

    private async Task TournamentSetupAsync()
    {
        const string root = "/api/tournaments";

        await Send("GET", $"{root}/auth/me", token: Organizer);
        var session = await Send("POST", $"{root}/auth/refresh", new { refreshToken = _organizerRefresh });
        await Send("POST", $"{root}/auth/revoke", new { refreshToken = Text(session, "refreshToken") });
        await Send("PUT", $"{root}/auth/password",
            new { currentPassword = Password, newPassword = Password + "2" }, Organizer);

        var organizer = Id(await Send("GET", $"{root}/admin/organizers", token: Admin));
        await Send("PUT", $"{root}/admin/organizers/{organizer}",
            new { name = "Organizer", isActive = true, newPassword = Password }, Admin);

        await Send("GET", $"{root}/scoring-rules", token: Organizer);
        var plan = new { name = "Open", startDate = "2027-02-06", endDate = "2027-02-06", venue = "Gym" };
        var tournament = Id(await Send("POST", root, plan, Organizer));
        await Send("PUT", $"{root}/{tournament}", plan, Organizer);
        await Send("PUT", $"{root}/{tournament}/logo", new { name = "Net Setters", preset = "shuttle" }, Organizer);
        await Upload($"{root}/{tournament}/logo/upload", "file", "image/png", Organizer);
        await Send("POST", $"{root}/{tournament}/finish", token: Organizer);
        await Send("DELETE", $"{root}/{tournament}/finish", token: Organizer);

        var doubles = new
        {
            name = "Doubles", sport = "Pickleball", type = "Doubles", pairing = "SetByOrganizer",
            scoring = "pickleball-1x11",
        };
        var division = Id(await Send("POST", $"{root}/{tournament}/divisions", doubles, Organizer));
        await Send("PUT", $"{root}/divisions/{division}", doubles, Organizer);
        await Send("GET", root, token: Organizer);
        await Send("GET", $"{root}/{tournament}", token: Organizer);

        var waiting = (await Send("POST", $"{root}/divisions/{division}/entries", Entries(4), Organizer))
            .GetProperty("data").GetProperty("waitingPlayers").EnumerateArray()
            .Select(p => p.GetProperty("id").GetInt32()).ToList();
        await Send("PUT", $"{root}/players/{waiting[0]}", Player("Player One"), Organizer);
        await Send("POST", $"{root}/divisions/{division}/pairs",
            new { player1Id = waiting[0], player2Id = waiting[1] }, Organizer);
        await Send("POST", $"{root}/divisions/{division}/pairs/swap",
            new { player1Id = waiting[0], player2Id = waiting[2] }, Organizer);
        var pairs = await Send("POST", $"{root}/divisions/{division}/pairs/random", token: Organizer);
        var pair = pairs.GetProperty("data").GetProperty("entries")[0].GetProperty("id");
        await Send("PUT", $"{root}/entries/{pair}", new { seed = 1 }, Organizer);
        var split = await Send("DELETE", $"{root}/entries/{pair}", token: Organizer);
        await Send("DELETE",
            $"{root}/players/{split.GetProperty("data").GetProperty("waitingPlayers")[0].GetProperty("id")}",
            token: Organizer);

        await Send("DELETE", $"{root}/divisions/{division}", token: Organizer); // asks first
        await Send("DELETE", $"{root}/divisions/{division}?force=true", token: Organizer);
        await Send("DELETE", $"{root}/{tournament}", token: Organizer);
    }

    private async Task TournamentPlayAsync()
    {
        const string root = "/api/tournaments";
        var tournament = await Send("POST", root,
            new { name = "Open", startDate = "2027-02-06", endDate = "2027-02-06", venue = "Gym" }, Organizer);

        async Task<string> Division(object settings) => Id(await Send(
            "POST", $"{root}/{Id(tournament)}/divisions", settings, Organizer));
        static JsonElement FirstMatch(JsonElement division) =>
            division.GetProperty("data").GetProperty("matches")[0];

        object Played(int home, int away) =>
            new { outcome = "Played", scores = new[] { new { home, away } } };

        // Three players who each beat one other by the same score: only lots order them.
        var group = await Division(new
        {
            name = "Singles", sport = "Pickleball", type = "Singles", drawType = "RoundRobin",
            scoring = "pickleball-1x11",
        });
        await Send("POST", $"{root}/divisions/{group}/entries", Entries(3), Organizer);
        await Send("POST", $"{root}/divisions/{group}/draw", token: Organizer);
        await Send("DELETE", $"{root}/divisions/{group}/draw", token: Organizer);
        var draw = await Send("POST", $"{root}/divisions/{group}/draw", token: Organizer);
        var ids = draw.GetProperty("data").GetProperty("entries").EnumerateArray()
            .Select(e => e.GetProperty("id").GetInt32()).ToList();
        await Send("POST", $"{root}/divisions/{group}/draw/swap",
            new { entry1Id = ids[0], entry2Id = ids[1] }, Organizer);
        draw = await Send("POST", $"{root}/divisions/{group}/draw/publish", token: Organizer);
        foreach (var match in draw.GetProperty("data").GetProperty("matches").EnumerateArray())
        {
            int Place(string side) => ids.IndexOf(match.GetProperty(side).GetProperty("entryId").GetInt32());
            var homeWins = (Place("home") + 1) % 3 == Place("away");
            await Send("PUT", $"{root}/matches/{match.GetProperty("id")}/result",
                homeWins ? Played(11, 5) : Played(5, 11), Organizer);
        }
        await Send("PUT", $"{root}/divisions/{group}/lots", new { entryIds = ids }, Organizer);
        await Send("DELETE", $"{root}/matches/{FirstMatch(draw).GetProperty("id")}/result", token: Organizer);

        var battle = await Division(new
        {
            name = "Battle", sport = "Tennis", type = "GroupBattle", scoring = "tennis-1set",
            teamMin = 2, teamMax = 3, battleDoubles = 1,
        });
        var teams = await Send("POST", $"{root}/divisions/{battle}/entries", new
        {
            entries = new[] { "Net Setters", "Baseline Barkada" }.Select(teamName => new
            {
                teamName, players = new[] { Player("Ana Reyes"), Player("Joy Cruz") },
            }),
        }, Organizer);
        await Send("POST", $"{root}/entries/{teams.GetProperty("data").GetProperty("entries")[0].GetProperty("id")}/players",
            Player("Leo Santos"), Organizer);
        await Send("POST", $"{root}/divisions/{battle}/draw", token: Organizer);
        teams = await Send("POST", $"{root}/divisions/{battle}/draw/publish", token: Organizer);

        var tie = FirstMatch(teams);
        var tieUrl = $"{root}/matches/{tie.GetProperty("id")}";
        List<int> Members(string side) => teams.GetProperty("data").GetProperty("entries").EnumerateArray()
            .Single(e => e.GetProperty("id").GetInt32() == tie.GetProperty(side).GetProperty("entryId").GetInt32())
            .GetProperty("players").EnumerateArray().Take(2).Select(p => p.GetProperty("id").GetInt32()).ToList();
        await Send("PUT", $"{tieUrl}/lineups", new
        {
            lines = new[] { new { homePlayerIds = Members("home"), awayPlayerIds = Members("away") } },
            publish = true,
        }, Organizer);
        await Send("PUT", $"{tieUrl}/lines/1/result", Played(6, 3), Organizer);
        await Send("GET", $"{root}/divisions/{battle}", token: Organizer);
        await Send("GET", $"{root}/public/{Text(tournament, "slug")}");
        await Send("DELETE", $"{tieUrl}/lines/1/result", token: Organizer);
        await Send("PUT", $"{tieUrl}/result", Played(6, 5), Organizer); // refused
    }

    private async Task TournamentSignUpAsync()
    {
        const string root = "/api/tournaments";
        var tournament = await Send("POST", root,
            new { name = "Open", startDate = "2027-02-06", endDate = "2027-02-06", venue = "Gym" }, Organizer);
        var page = $"{root}/public/{Text(tournament, "slug")}";

        // Players sign up alone, and the organizer forms the teams.
        var division = Id(await Send("POST", $"{root}/{Id(tournament)}/divisions", new
        {
            name = "Battle", sport = "Tennis", type = "GroupBattle", pairing = "SetByOrganizer",
            scoring = "tennis-1set", teamMin = 2, teamMax = 3, battleDoubles = 1,
        }, Organizer));
        await Send("PUT", $"{root}/divisions/{division}/sign-up",
            new { isOpen = true, closesOn = "2099-01-31", limit = 3 }, Organizer);

        var code = "";
        for (var i = 1; i <= 5; i++)
            code = Text(await Send("POST", $"{page}/divisions/{division}/sign-ups",
                new { players = new[] { Player($"Player {i}") } }), "code");
        await Send("GET", $"{page}/sign-up");
        await Send("GET", $"{root}/public/sign-ups/{code}");

        var view = await Send("GET", $"{root}/divisions/{division}", token: Organizer);
        var signUps = view.GetProperty("data").GetProperty("signUps").EnumerateArray()
            .Select(s => s.GetProperty("id").GetInt32()).ToList();
        await Send("POST", $"{root}/sign-ups/{signUps[4]}/decline", token: Organizer);
        foreach (var signUp in signUps.Take(3))
            view = await Send("POST", $"{root}/sign-ups/{signUp}/approve", token: Organizer);
        await Send("POST", $"{root}/sign-ups/{signUps[3]}/approve", token: Organizer); // full, so it asks

        var waiting = view.GetProperty("data").GetProperty("waitingPlayers").EnumerateArray()
            .Select(p => p.GetProperty("id").GetInt32()).ToList();
        var team = (await Send("POST", $"{root}/divisions/{division}/teams",
                new { teamName = "Net Setters", playerIds = waiting.Take(2) }, Organizer))
            .GetProperty("data").GetProperty("entries")[0].GetProperty("id");
        await Send("POST", $"{root}/entries/{team}/players/{waiting[2]}", token: Organizer);
    }

    private async Task TournamentScoringAsync()
    {
        const string root = "/api/tournaments";
        var tournament = await Send("POST", root,
            new { name = "Open", startDate = "2027-02-06", endDate = "2027-02-06", venue = "Gym" }, Organizer);
        var division = Id(await Send("POST", $"{root}/{Id(tournament)}/divisions", new
        {
            name = "Singles", sport = "Tennis", type = "Singles", scoring = "tennis-1set",
        }, Organizer));
        await Send("POST", $"{root}/divisions/{division}/entries", Entries(2), Organizer);
        await Send("POST", $"{root}/divisions/{division}/draw", token: Organizer);
        var draw = await Send("POST", $"{root}/divisions/{division}/draw/publish", token: Organizer);
        var match = $"{root}/matches/{draw.GetProperty("data").GetProperty("matches")[0].GetProperty("id")}";

        var sheet = $"{root}/public/scoresheets/{Text(await Send("POST", $"{match}/scorer", token: Organizer), "code")}";
        await Send("GET", sheet);
        object Save(int version) => new
        {
            version, log = new { events = new[] { "H" } }, scores = new[] { new { home = 0, away = 0 } }, points = "15-0",
        };
        await Send("PUT", sheet, Save(0));
        await Send("PUT", sheet, Save(0)); // a phone that is behind
        await Send("GET", sheet);
        await Send("GET", $"{root}/public/{Text(tournament, "slug")}");
        await Send("POST", $"{sheet}/finish",
            new { outcome = "Played", scores = new[] { new { home = 6, away = 3 } } });
        await Send("DELETE", $"{match}/scorer", token: Organizer);
        await Send("GET", sheet);
    }

    /// <summary>The failures clients read: field errors, not found, wrong login.</summary>
    private async Task RefusalsAsync()
    {
        await Send("POST", "/api/auth/login", new { email = "ralph@example.com", password = "wrong" });
        await Send("POST", "/api/auth/login", new { email = "", password = "" });
        await Send("POST", "/api/work/tasks", new { title = "" }, Worker);
        await Send("POST", "/api/work/tasks", new { title = "A", status = "Nonsense" }, Worker);
        await Send("POST", "/api/work/labels", new { name = "", colorHex = "red" }, Worker);
        await Send("POST", "/api/work/labels", new { name = "Twice", colorHex = "#FF0000" }, Worker);
        await Send("POST", "/api/work/labels", new { name = "twice", colorHex = "#FF0000" }, Worker);
        await Send("PUT", "/api/work/labels/999999", new { name = "Gone", colorHex = "#FF0000" }, Worker);
        await Send("GET", $"/api/work/tasks/{Guid.Empty}", token: Worker);
        await Send("DELETE", $"/api/work/admin/users/{_workerId}", token: Admin);
        await Send("GET", "/api/work/auth/me", token: Worker);
    }

    private Task<JsonElement> Send(
        string method, string url, object? body = null, string? token = null) =>
        SendContent(method, url, body is null ? null : JsonContent.Create(body), token);

    private Task<JsonElement> Upload(
        string url, string field, string contentType, string? token,
        params (string Name, string Value)[] fields)
    {
        var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xD9]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        var form = new MultipartFormDataContent { { file, field, "file" } };
        foreach (var (name, value) in fields)
            form.Add(new StringContent(value), name);

        return SendContent("POST", url, form, token);
    }

    private async Task<JsonElement> SendContent(
        string method, string url, HttpContent? content, string? token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = content };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var type = response.Content.Headers.ContentType?.MediaType;

        log.Append($"{method} {WithoutIds(url)} -> {(int)response.StatusCode} {type}\n");

        if (type != "application/json")
        {
            // Files: the first line is the CSV header or the XML declaration.
            log.Append(text.Split('\n')[0].TrimEnd()).Append("\n\n");
            return default;
        }

        var json = JsonSerializer.Deserialize<JsonElement>(text);
        log.Append($"message: {json.GetProperty("message").GetString()}\n");
        log.Append(Snapshot.Shape(json)).Append("\n\n");
        return json;
    }

    private static string WithoutIds(string url) => string.Join('/', url.Split('?')[0].Split('/')
        .Select((part, i) => url.StartsWith("/api/tournaments/public/") && i == 5
                && url.Split('/')[4] is "sign-ups" or "scoresheets" ? "{code}"
            : url.StartsWith("/api/tournaments/public/") && i == 4 && part is not ("sign-ups" or "scoresheets") ? "{slug}"
            : int.TryParse(part, out _) ? "{id}" : Guid.TryParse(part, out _) ? "{guid}" : part));

    private static string Id(JsonElement response) => Text(response, "id");

    /// <summary>A field of `data`, or of its first item when it is a list.</summary>
    private static string Text(JsonElement response, string name)
    {
        var data = response.GetProperty("data");
        if (data.ValueKind == JsonValueKind.Array)
            data = data[0];

        return data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value)
            ? value.ToString()
            : throw new InvalidOperationException($"No \"{name}\" in {response}");
    }
}
