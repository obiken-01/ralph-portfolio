using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Projects through the real API, so the tests hold wherever the code behind it
/// lives. The contract tests record the shape of each answer; these check what is
/// in it, and who is allowed to get it.
/// </summary>
public sealed class ProjectTests : IAsyncLifetime
{
    private const string Projects = "/api/work/projects";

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

    // ── who sees what ────────────────────────────────────────────────

    [Fact]
    public async Task Someone_outside_the_project_gets_not_found_everywhere()
    {
        var project = await Create("Secret");
        var member = $"{project}/members/{_owner.PublicId}";

        var answers = new[]
        {
            await _other.Get(project),
            await _other.Get($"{project}/timeline"),
            await _other.Get($"{project}/members"),
            await _other.Put(project, new { name = "Mine now" }),
            await _other.Delete(project),
            await _other.Post($"{project}/members", new { userPublicId = _other.PublicId, role = "Admin" }),
            await _other.Patch(member, new { role = "Viewer" }),
            await _other.Delete(member),
        };

        // The same words as for a project that does not exist, so nothing leaks.
        answers.Should().OnlyContain(a =>
            a.Status == HttpStatusCode.NotFound && a.Message == "Project not found");
        (await Names(_other)).Should().BeEmpty();
        (await Names(_owner)).Should().Equal("Secret");
    }

    [Theory]
    [InlineData("Viewer")]
    [InlineData("Member")]
    public async Task Below_admin_a_member_can_read_the_project_but_not_run_it(string role)
    {
        var project = await Create("Shared");
        await AddOther(project, role);
        var self = $"{project}/members/{_other.PublicId}";

        (await _other.Get(project)).Data.GetProperty("myRole").GetString().Should().Be(role);
        (await _other.Get($"{project}/timeline")).Status.Should().Be(HttpStatusCode.OK);
        (await _other.Get($"{project}/members")).Status.Should().Be(HttpStatusCode.OK);

        foreach (var refused in new[]
        {
            await _other.Put(project, new { name = "Mine now" }),
            await _other.Post($"{project}/members", new { userPublicId = _owner.PublicId }),
            await _other.Patch(self, new { role = "Admin" }),
            await _other.Delete(self),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.Unauthorized);
            refused.Message.Should().Be("This action requires the Admin role on the project.");
        }
    }

    [Fact]
    public async Task An_admin_who_is_not_the_owner_can_edit_but_not_delete()
    {
        var project = await Create("Shared");
        await AddOther(project, "Admin");

        (await _other.Put(project, new { name = "Renamed" })).Status.Should().Be(HttpStatusCode.OK);

        var deleted = await _other.Delete(project);
        deleted.Status.Should().Be(HttpStatusCode.Unauthorized);
        deleted.Message.Should().Be("Only the project owner can delete it.");
        (await Names(_owner)).Should().Equal("Renamed");
    }

    // ── the list ─────────────────────────────────────────────────────

    [Fact]
    public async Task The_list_follows_the_display_order_then_newest_first()
    {
        var last = await Create("Last");
        await Create("Older");
        await Create("Newer");
        await _owner.Put(last, new { name = "Last", displayOrder = 5 });

        (await Names(_owner)).Should().Equal("Newer", "Older", "Last");
    }

    [Fact]
    public async Task The_list_counts_tasks_without_the_cancelled_ones()
    {
        var project = await Create("Counted");
        await AddTask(project, "Open");
        await AddTask(project, "Finished", "Done");
        await AddTask(project, "Dropped", "Cancelled");

        var row = (await _owner.Get(Projects)).Data[0];

        row.GetProperty("totalItems").GetInt32().Should().Be(2);
        row.GetProperty("completedItems").GetInt32().Should().Be(1);
        row.GetProperty("myRole").GetString().Should().Be("Admin");

        var detail = (await _owner.Get(project)).Data;
        detail.GetProperty("totalItems").GetInt32().Should().Be(2);
        detail.GetProperty("completedItems").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData("?search=GARDEN", "Garden wall", "Shed")] // one by name, one by description
    [InlineData("?search=%20wall%20", "Garden wall")]
    [InlineData("?status=Active", "Shed")]
    [InlineData("?status=Active&search=wall")]
    public async Task The_list_can_be_searched_and_filtered(string query, params string[] expected)
    {
        await _owner.Post(Projects, new { name = "Garden wall", status = "Planned" });
        await _owner.Post(Projects, new { name = "Shed", description = "Behind the garden", status = "Active" });

        (await Names(_owner, query)).Should().BeEquivalentTo(expected);
    }

    // ── saving ───────────────────────────────────────────────────────

    [Fact]
    public async Task Everything_sent_in_an_update_is_saved()
    {
        var project = await Create("Before");

        await _owner.Put(project, new
        {
            name = "  After  ", description = "Why", colorHex = "#00aaFF", status = "Completed",
            startDate = "2026-01-05", targetEndDate = "2026-02-01", actualEndDate = "2026-02-03",
        });

        var saved = (await _owner.Get(project)).Data;
        new[] { "name", "description", "colorHex", "status", "startDate", "targetEndDate", "actualEndDate", "ownerDisplayName" }
            .Select(field => saved.GetProperty(field).GetString())
            .Should().Equal("After", "Why", "#00aaFF", "Completed", "2026-01-05", "2026-02-01", "2026-02-03", "olive");
    }

    [Theory]
    [InlineData("""{"name":"  "}""", "Name")]
    [InlineData("""{"name":"A","colorHex":"red"}""", "ColorHex")]
    [InlineData("""{"name":"A","startDate":"2026-02-01","targetEndDate":"2026-01-01"}""", "TargetEndDate")]
    public async Task A_bad_value_is_refused_on_create_and_on_update(string json, string field)
    {
        var project = await Create("Kept");
        var body = JsonDocument.Parse(json).RootElement;

        foreach (var answer in new[] { await _owner.Post(Projects, body), await _owner.Put(project, body) })
        {
            answer.Status.Should().Be(HttpStatusCode.BadRequest);
            answer.BadFields.Should().Equal(field);
        }

        (await Names(_owner)).Should().Equal("Kept");
    }

    [Fact]
    public async Task A_project_cannot_have_ended_before_it_started()
    {
        var project = await Create("Kept");

        var answer = await _owner.Put(project,
            new { name = "Kept", startDate = "2026-02-01", actualEndDate = "2026-01-01" });

        answer.Status.Should().Be(HttpStatusCode.BadRequest);
        answer.BadFields.Should().Equal("ActualEndDate");
    }

    [Fact]
    public async Task Deleting_a_project_leaves_its_tasks_with_whoever_made_them()
    {
        var project = await Create("Going");
        var task = await AddTask(project, "Staying");

        (await _owner.Delete(project)).Status.Should().Be(HttpStatusCode.OK);

        (await _owner.Get(project)).Status.Should().Be(HttpStatusCode.NotFound);
        var kept = await _owner.Get(task);
        kept.Status.Should().Be(HttpStatusCode.OK);
        kept.Data.GetProperty("projectPublicId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    // ── members ──────────────────────────────────────────────────────

    [Fact]
    public async Task Members_are_listed_by_role_and_the_detail_puts_the_owner_first()
    {
        var project = await Create("Team");
        await AddOther(project, "Admin");
        var amy = await _api.AddPerson("amy");
        await _owner.Post($"{project}/members", new { userPublicId = amy.PublicId, role = "Viewer" });

        Members((await _owner.Get($"{project}/members")).Data)
            .Should().Equal("ben Admin", "olive Admin owner", "amy Viewer");
        Members((await _owner.Get(project)).Data.GetProperty("members"))
            .Should().Equal("olive Admin owner", "amy Viewer", "ben Admin");
    }

    [Fact]
    public async Task Adding_and_removing_a_member_opens_and_closes_the_project_to_them()
    {
        var project = await Create("Door");

        var added = await _owner.Post($"{project}/members", new { userPublicId = _other.PublicId });
        added.Data.GetProperty("role").GetString().Should().Be("Member");
        added.Data.GetProperty("displayName").GetString().Should().Be("ben");
        (await Names(_other)).Should().Equal("Door");

        await _owner.Delete($"{project}/members/{_other.PublicId}");
        (await Names(_other)).Should().BeEmpty();
    }

    [Fact]
    public async Task Members_who_cannot_be_added_or_found_are_refused_with_a_reason()
    {
        var project = await Create("Team");
        await AddOther(project, "Member");
        var amy = await _api.AddPerson("amy");

        var twice = await _owner.Post($"{project}/members", new { userPublicId = _other.PublicId });
        twice.Status.Should().Be(HttpStatusCode.BadRequest);
        twice.Message.Should().Be("That person is already a member.");

        var nobody = await _owner.Post($"{project}/members", new { userPublicId = Guid.NewGuid() });
        nobody.Status.Should().Be(HttpStatusCode.NotFound);
        nobody.Message.Should().Be("User not found");

        var outsider = await _owner.Patch($"{project}/members/{amy.PublicId}", new { role = "Admin" });
        outsider.Status.Should().Be(HttpStatusCode.NotFound);
        outsider.Message.Should().Be("That person is not a member of this project.");
    }

    [Fact]
    public async Task The_owner_stays_an_admin_member()
    {
        var project = await Create("Team");
        var owner = $"{project}/members/{_owner.PublicId}";

        var demoted = await _owner.Patch(owner, new { role = "Member" });
        demoted.Status.Should().Be(HttpStatusCode.BadRequest);
        demoted.Message.Should().Be("The project owner must remain an Admin.");

        var removed = await _owner.Delete(owner);
        removed.Status.Should().Be(HttpStatusCode.BadRequest);
        removed.Message.Should().Be("The project owner cannot be removed.");

        Members((await _owner.Get($"{project}/members")).Data).Should().Equal("olive Admin owner");
    }

    // ── the timeline ─────────────────────────────────────────────────

    [Fact]
    public async Task The_timeline_covers_the_project_its_tasks_and_its_milestones()
    {
        var project = await Create("Plan", new
        {
            name = "Plan", colorHex = "#00AAFF", startDate = "2026-01-10", targetEndDate = "2026-01-20",
        });
        await AddTask(project, "Late", dueDate: "2026-02-05");
        await AddTask(project, "Early", "Done", startDate: "2026-01-02", dueDate: "2026-01-04");
        await AddTask(project, "Someday");
        await AddTask(project, "Dropped", "Cancelled", dueDate: "2027-01-01");
        await _api.Seed(async db => db.Milestones.AddRange(
            new Milestone { Name = "Launch", Date = new(2026, 3, 1), ProjectId = (await db.Projects.SingleAsync()).Id },
            new Milestone { Name = "Demo", Date = new(2026, 1, 15), ProjectId = (await db.Projects.SingleAsync()).Id }));

        var timeline = (await _owner.Get($"{project}/timeline")).Data;

        timeline.GetProperty("rangeStart").GetString().Should().Be("2026-01-02");
        timeline.GetProperty("rangeEnd").GetString().Should().Be("2026-03-01");
        Bars(timeline, "items").Should().Equal(
            "Early 2026-01-02 2026-01-04 100% #00AAFF",
            "Late 2026-02-05 2026-02-05 0% #00AAFF"); // one date makes a one-day bar
        timeline.GetProperty("undatedItems").EnumerateArray()
            .Select(i => i.GetProperty("title").GetString()).Should().Equal("Someday");
        timeline.GetProperty("milestones").EnumerateArray()
            .Select(m => m.GetProperty("name").GetString()).Should().Equal("Demo", "Launch");
    }

    // --- helpers ---

    private async Task<string> Create(string name, object? body = null)
    {
        var created = await _owner.Post(Projects, body ?? new { name });
        return $"{Projects}/{created.Data.GetProperty("publicId").GetString()}";
    }

    private Task<Answer> AddOther(string project, string role) =>
        _owner.Post($"{project}/members", new { userPublicId = _other.PublicId, role });

    private async Task<string> AddTask(
        string project, string title, string status = "Todo", string? startDate = null, string? dueDate = null)
    {
        var projectPublicId = project[(project.LastIndexOf('/') + 1)..];
        var task = await _owner.Post("/api/work/tasks", new { title, status, startDate, dueDate, projectPublicId });
        return $"/api/work/tasks/{task.Data.GetProperty("publicId").GetString()}";
    }

    private static async Task<List<string?>> Names(WorkPerson person, string query = "") =>
        (await person.Get(Projects + query)).Data.EnumerateArray()
            .Select(p => p.GetProperty("name").GetString()).ToList();

    private static List<string> Members(JsonElement members) => members.EnumerateArray()
        .Select(m => $"{m.GetProperty("displayName").GetString()} {m.GetProperty("role").GetString()}"
            + (m.GetProperty("isOwner").GetBoolean() ? " owner" : ""))
        .ToList();

    private static List<string> Bars(JsonElement timeline, string list) => timeline.GetProperty(list).EnumerateArray()
        .Select(i => $"{i.GetProperty("title").GetString()} {i.GetProperty("startDate").GetString()} "
            + $"{i.GetProperty("endDate").GetString()} {i.GetProperty("progressPercent").GetInt32()}% "
            + i.GetProperty("colorHex").GetString())
        .ToList();
}
