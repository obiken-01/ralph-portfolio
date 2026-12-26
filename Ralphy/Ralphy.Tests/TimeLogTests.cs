using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Time logs and the accomplishment report through the real API: hours stay
/// private, keep the date they were worked on, and are never booked twice.
/// </summary>
public sealed class TimeLogTests : IAsyncLifetime
{
    private const string Logs = "/api/work/logs";

    /// <summary>7:30 in the morning of 26 October in Manila, which is still the 25th in UTC.</summary>
    private static readonly DateTime EarlyMorningManila = new(2026, 10, 25, 23, 30, 0, DateTimeKind.Utc);

    private readonly WorkApi _api = new();
    private WorkPerson _owner = null!;
    private WorkPerson _other = null!;

    public async Task InitializeAsync()
    {
        _owner = await _api.AddPerson("olive");
        _other = await _api.AddPerson("ben");
    }

    public Task DisposeAsync()
    {
        _api.Dispose();
        return Task.CompletedTask;
    }

    // ── hours are private ────────────────────────────────────────────

    [Fact]
    public async Task Nobody_else_can_reach_your_hours()
    {
        var log = await Add(Body("Olive's"));

        foreach (var refused in new[]
        {
            await _other.Put(log, Body("Mine now")),
            await _other.Put(log, Body("Mine now", expectedUpdatedAt: DateTime.UtcNow.AddDays(-1))),
            await _other.Delete(log),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.NotFound);
            refused.Message.Should().Be("Time log not found");
        }

        (await List(_other)).Should().BeEmpty();
        (await _other.Download($"{Logs}/export")).Should().NotContain("Olive's");
        (await List(_owner)).Should().Equal("Olive's");
    }

    [Fact]
    public async Task Hours_can_only_be_booked_on_a_task_you_can_see()
    {
        var task = await AddTask("Build it");
        var booked = await _owner.Post(Logs, Body("Mine", workItemId: task));
        Text(booked.Data, "workItemId").Should().Be(task);
        Text(booked.Data, "workItemTitle").Should().Be("Build it");

        var own = await Add(Body("Ben's"), _other);
        foreach (var refused in new[]
        {
            await _other.Post(Logs, Body("Ben's", workItemId: task)),
            await _other.Put(own, Body("Ben's", workItemId: task)),
            await _other.Get($"{Logs}?workItemId={task}"),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.NotFound);
            refused.Message.Should().Be("Work item not found");
        }
    }

    // ── create, edit, delete ─────────────────────────────────────────

    [Fact]
    public async Task An_edit_replaces_everything_including_the_task()
    {
        var log = await Add(Body("Before", workItemId: await AddTask("Build it")));
        var loggedAt = DateTime.UtcNow.AddDays(-2);

        var edited = (await _owner.Put(log, Body("After", loggedAt, 2.25m))).Data;

        Text(edited, "taskDescription").Should().Be("After");
        edited.GetProperty("duration").GetDecimal().Should().Be(2.25m);
        LoggedAt(edited).Should().BeCloseTo(loggedAt, TimeSpan.FromSeconds(1));
        Text(edited, "workItemId").Should().BeNull();
        Text(edited, "updatedAt").Should().NotBeNull();

        (await _owner.Delete(log)).Message.Should().Be("Time log deleted successfully");
        (await List(_owner)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("taskDescription", "")]
    [InlineData("duration", 0)]
    [InlineData("duration", 24.5)]
    [InlineData("loggedAt", "+2d")]
    [InlineData("loggedAt", "+365d")]
    public async Task A_bad_value_is_refused_and_named_on_create_and_edit(string field, object value)
    {
        var log = await Add(Body("Fine"));
        var body = new Dictionary<string, object?>
        {
            ["taskDescription"] = "Fine",
            ["duration"] = 1,
            ["loggedAt"] = DateTime.UtcNow,
        };
        body[field] = value is string s && s.StartsWith('+')
            ? DateTime.UtcNow.AddDays(int.Parse(s[1..^1]))
            : value;

        foreach (var answer in new[] { await _owner.Post(Logs, body), await _owner.Put(log, body) })
        {
            answer.Status.Should().Be(HttpStatusCode.BadRequest);
            answer.BadFields.Should().ContainSingle().Which.Should().BeEquivalentTo(field);
        }
    }

    /// <summary>
    /// The limit is for a device with a wrong clock. Filling in today's hours ahead
    /// of time, or catching up on last month's, is ordinary.
    /// </summary>
    [Theory]
    [InlineData(-24 * 89)]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(23)]
    public async Task A_plausible_date_is_kept_exactly(int hoursFromNow)
    {
        var loggedAt = DateTime.UtcNow.AddHours(hoursFromNow);

        var created = await _owner.Post(Logs, Body("Work", loggedAt));

        created.Status.Should().Be(HttpStatusCode.OK);
        LoggedAt(created.Data).Should().BeCloseTo(loggedAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task A_very_old_date_is_refused_for_a_new_log_but_not_for_an_edit()
    {
        var old = DateTime.UtcNow.AddDays(-120);
        (await _owner.Post(Logs, Body("Ancient", old))).BadFields.Should().Equal("LoggedAt");

        // The site sends the date back on every edit, so the limit would lock old logs.
        var log = await Add(Body("Typo"));
        (await _owner.Put(log, Body("Fixed", old))).Status.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>The words are part of the contract with the site (docs/pwa-offline/FRONTEND_CONTRACT.md).</summary>
    [Fact]
    public async Task A_refused_date_says_what_is_allowed()
    {
        var log = await Add(Body("Fine"));
        var bad = Body("Bad clock", DateTime.UtcNow.AddDays(30));

        Reason(await _owner.Post(Logs, bad)).Should().Be(
            "loggedAt must be within the last 90 days and no more than 24 hours ahead. Check the device clock.");
        Reason(await _owner.Put(log, bad)).Should().Be(
            "loggedAt cannot be more than 24 hours ahead. Check the device clock.");

        static string? Reason(Answer answer) =>
            Text(answer.Body.GetProperty("errors").EnumerateArray().Single(), "message");
    }

    [Fact]
    public async Task A_time_without_a_zone_is_read_as_UTC_and_one_with_a_zone_is_converted()
    {
        var day = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-dd");

        var bare = await _owner.Post(Logs, new { taskDescription = "Bare", duration = 1, loggedAt = $"{day}T09:00:00" });
        Text(bare.Data, "loggedAt").Should().Be($"{day}T09:00:00Z");

        var manila = await _owner.Post(Logs, new { taskDescription = "Manila", duration = 1, loggedAt = $"{day}T17:00:00+08:00" });
        LoggedAt(manila.Data).Should().Be(LoggedAt(bare.Data));
    }

    // ── the list and its export ──────────────────────────────────────

    [Fact]
    public async Task The_list_can_be_searched_sorted_paged_and_narrowed_to_a_task()
    {
        var task = await AddTask("Build it");
        await Add(Body("Middle", DateTime.UtcNow.AddDays(-2), workItemId: task));
        await Add(Body("Newest", DateTime.UtcNow.AddDays(-1)));
        await Add(Body("OLDEST", DateTime.UtcNow.AddDays(-3)));

        (await List(_owner)).Should().Equal("Newest", "Middle", "OLDEST");
        (await List(_owner, "?sortDir=asc")).Should().Equal("OLDEST", "Middle", "Newest");
        (await List(_owner, "?sortBy=createdAt")).Should().Equal("OLDEST", "Newest", "Middle");
        (await List(_owner, "?search=oldest")).Should().Equal("OLDEST");
        (await List(_owner, $"?workItemId={task}")).Should().Equal("Middle");

        var page = (await _owner.Get($"{Logs}?page=2&pageSize=2")).Data;
        Descriptions(page).Should().Equal("OLDEST");
        page.GetProperty("totalCount").GetInt32().Should().Be(3);
        page.GetProperty("totalPages").GetInt32().Should().Be(2);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    public async Task An_impossible_page_falls_back_to_the_usual_one(string query)
    {
        await Add(Body("Work"));

        var page = (await _owner.Get(Logs + query)).Data;

        Descriptions(page).Should().Equal("Work");
        page.GetProperty("page").GetInt32().Should().Be(1);
        page.GetProperty("pageSize").GetInt32().Should().Be(20);
    }

    [Theory]
    [InlineData("2026-10-26", "&tz=Asia/Manila", true)]
    [InlineData("2026-10-26", "", true)]
    [InlineData("2026-10-26", "&tz=Not/AZone", true)]
    [InlineData("2026-10-25", "", false)]
    [InlineData("2026-10-25", "&tz=America/New_York", true)]
    public async Task The_date_filter_means_the_day_where_the_person_is(string day, string zone, bool found)
    {
        await Seed(EarlyMorningManila, "Standup");

        (await List(_owner, $"?from={day}&to={day}{zone}")).Should().HaveCount(found ? 1 : 0);
    }

    [Fact]
    public async Task The_export_prints_local_time_and_quotes_the_text()
    {
        await Seed(EarlyMorningManila, "Say \"hi\", twice", 1.5m);
        await Seed(EarlyMorningManila.AddDays(5), "Later");

        var csv = await _owner.Download($"{Logs}/export?from=2026-10-26&to=2026-10-26&pageSize=1&page=9");

        csv.ReplaceLineEndings("\n").Should().Be(
            "LoggedAt,Duration (hrs),TaskDescription\n\"2026-10-26 07:30\",\"1.5\",\"Say \"\"hi\"\", twice\"\n");
    }

    // ── an app that was offline ──────────────────────────────────────

    [Fact]
    public async Task Sending_the_same_new_log_twice_books_the_hours_once()
    {
        var publicId = Guid.NewGuid();

        var first = await _owner.Post(Logs, Body("Queued", publicId: publicId));
        var second = await _owner.Post(Logs, Body("Edited in the queue", publicId: publicId));

        Text(first.Data, "publicId").Should().Be(publicId.ToString());
        second.Status.Should().Be(HttpStatusCode.OK);
        Text(second.Data, "taskDescription").Should().Be("Queued");
        (await List(_owner)).Should().Equal("Queued");

        await Add(Body("No id"));
        await Add(Body("No id"));
        (await List(_owner)).Should().HaveCount(3, "without an id every request is a new log");
    }

    [Fact]
    public async Task An_id_someone_else_uses_is_refused_without_showing_their_log()
    {
        var publicId = Guid.NewGuid();
        await Add(Body("Olive's", publicId: publicId));

        var refused = await _other.Post(Logs, Body("Ben's", publicId: publicId));

        refused.Status.Should().Be(HttpStatusCode.Conflict);
        refused.Message.Should().Be("That identifier is already in use.");
        (await _owner.Post(Logs, Body("Empty", publicId: Guid.Empty))).BadFields.Should().Equal("PublicId");
    }

    [Fact]
    public async Task An_edit_of_an_outdated_copy_is_refused_with_the_current_log()
    {
        var log = await Add(Body("On the server"));

        // Never edited, so its creation time has to stand in for the last change.
        var refused = await _owner.Put(log, Body("Offline", expectedUpdatedAt: DateTime.UtcNow.AddHours(-2)));
        refused.Status.Should().Be(HttpStatusCode.Conflict);
        refused.Message.Should().Be("This time log was changed since you last saw it.");
        Text(refused.Data, "taskDescription").Should().Be("On the server");
        (await List(_owner)).Should().Equal("On the server");

        // Databases and .NET round times differently, so a fraction of a second is fine.
        var first = await _owner.Put(log, Body("First edit"));
        var seen = first.Data.GetProperty("updatedAt").GetDateTime();
        var second = await _owner.Put(log, Body("Second edit", expectedUpdatedAt: seen.AddMilliseconds(-300)));
        Text(second.Data, "taskDescription").Should().Be("Second edit");
    }

    [Fact]
    public async Task A_log_that_is_gone_is_not_found_rather_than_outdated()
    {
        var log = await Add(Body("Gone"));
        await _owner.Delete(log);

        // A 404 tells the app to drop the queued change instead of retrying it.
        (await _owner.Delete(log)).Status.Should().Be(HttpStatusCode.NotFound);
        (await _owner.Put(log, Body("x", expectedUpdatedAt: DateTime.UtcNow.AddDays(-1))))
            .Status.Should().Be(HttpStatusCode.NotFound);
    }

    // ── the accomplishment report ────────────────────────────────────

    [Fact]
    public async Task The_report_merges_a_days_logs_on_one_task_and_keeps_the_rest_apart()
    {
        var project = Text((await _owner.Post("/api/work/projects", new { name = "Portal" })).Data, "publicId");
        var task = await AddTask("Rollout", project);
        var monday = new DateTime(2026, 1, 5, 1, 0, 0, DateTimeKind.Utc);
        await Seed(monday, "Drafted the schema", 2m, task);
        await Seed(monday.AddHours(3), "Reviewed it", 3m, task);
        await Seed(monday.AddHours(4), "Reviewed it", 1m, task);
        await Seed(monday.AddHours(5), "Answered email", 1m);
        await Seed(monday.AddHours(6), "Filed the report", 1.5m);
        await Seed(monday.AddDays(-2), "Weekend work", 4m);
        await Seed(monday.AddMonths(1), "Outside the range", 8m);

        var report = await Report("2026-01-01", "2026-01-31");

        report.GetProperty("totalHours").GetDecimal().Should().Be(12.5m);
        var days = report.GetProperty("days").EnumerateArray().ToList();
        days.Select(d => $"{Text(d, "date")} {Text(d, "dayOfWeek")} {d.GetProperty("isWeekend").GetBoolean()} {d.GetProperty("totalHours").GetDecimal():0.0}")
            .Should().Equal("2026-01-03 Saturday True 4.0", "2026-01-05 Monday False 8.5");

        var entries = days[1].GetProperty("entries").EnumerateArray().ToList();
        entries.Select(e => $"{Text(e, "title")} {e.GetProperty("hours").GetDecimal():0.0}")
            .Should().Equal("Rollout 6.0", "Filed the report 1.5", "Answered email 1.0");

        Text(entries[0], "workItemPublicId").Should().Be(task);
        Text(entries[0], "projectName").Should().Be("Portal");
        Text(entries[0], "status").Should().Be("Todo");
        entries[0].GetProperty("descriptions").EnumerateArray().Select(d => d.GetString())
            .Should().Equal("Drafted the schema", "Reviewed it");
        Text(entries[1], "workItemPublicId").Should().BeNull();
    }

    [Fact]
    public async Task The_report_holds_only_your_own_hours_even_on_a_shared_task()
    {
        var project = Text((await _owner.Post("/api/work/projects", new { name = "Shared" })).Data, "publicId");
        await _owner.Post($"/api/work/projects/{project}/members", new { userPublicId = _other.PublicId, role = "Member" });
        var task = await AddTask("Shared", project);
        await Seed(EarlyMorningManila, "Olive's", 1m, task);
        await Seed(EarlyMorningManila, "Ben's", 8m, task, _other);

        (await Report("2026-10-26", "2026-10-26")).GetProperty("totalHours").GetDecimal().Should().Be(1m);
    }

    [Theory]
    [InlineData("", "2026-10-26")]
    [InlineData("&tz=America/New_York", "2026-10-25")]
    public async Task The_report_uses_the_day_where_the_person_is(string zone, string day)
    {
        await Seed(EarlyMorningManila, "Standup");

        var report = await Report("2026-10-25", $"2026-10-26{zone}");

        report.GetProperty("days").EnumerateArray().Select(d => Text(d, "date")).Should().Equal(day);
    }

    [Fact]
    public async Task A_report_that_ends_before_it_starts_is_refused()
    {
        var refused = await _owner.Get("/api/work/accomplishments?from=2026-01-31&to=2026-01-01");

        refused.Status.Should().Be(HttpStatusCode.BadRequest);
        refused.Message.Should().Be("The end of the range cannot precede its start.");
    }

    // --- helpers ---

    private static object Body(
        string taskDescription, DateTime? loggedAt = null, decimal duration = 1m, string? workItemId = null,
        Guid? publicId = null, DateTime? expectedUpdatedAt = null) =>
        new
        {
            taskDescription, duration, loggedAt = loggedAt ?? DateTime.UtcNow.AddHours(-1), workItemId, publicId,
            expectedUpdatedAt,
        };

    /// <summary>Adds a log and returns its address.</summary>
    private async Task<string> Add(object body, WorkPerson? person = null)
    {
        var created = await (person ?? _owner).Post(Logs, body);
        return $"{Logs}/{created.Data.GetProperty("id").GetInt32()}";
    }

    private async Task<string> AddTask(string title, string? projectPublicId = null) =>
        Text((await _owner.Post("/api/work/tasks", new { title, projectPublicId })).Data, "publicId")!;

    /// <summary>Straight into the database, for dates the API no longer accepts for a new log.</summary>
    private Task Seed(
        DateTime loggedAt, string description, decimal duration = 1m, string? task = null, WorkPerson? person = null) =>
        _api.Seed(async db =>
        {
            var userId = Guid.Parse((person ?? _owner).PublicId);
            db.TimeLogs.Add(new TimeLog
            {
                TaskDescription = description,
                Duration = duration,
                LoggedAt = loggedAt,
                WorkUserId = (await db.WorkUsers.SingleAsync(u => u.PublicId == userId)).Id,
                WorkItemId = task is null
                    ? null
                    : (await db.WorkItems.SingleAsync(w => w.PublicId == Guid.Parse(task))).Id,
            });
        });

    private async Task<JsonElement> Report(string from, string to) =>
        (await _owner.Get($"/api/work/accomplishments?from={from}&to={to}")).Data;

    private static async Task<List<string?>> List(WorkPerson person, string query = "") =>
        Descriptions((await person.Get(Logs + query)).Data);

    private static List<string?> Descriptions(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(l => Text(l, "taskDescription")).ToList();

    private static DateTime LoggedAt(JsonElement log) => log.GetProperty("loggedAt").GetDateTime().ToUniversalTime();

    private static string? Text(JsonElement item, string property) => item.GetProperty(property).GetString();
}
