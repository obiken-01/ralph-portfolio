using FluentAssertions;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Tasks through the real API: who may see and change one, what a write does to
/// its project, status and place on the board, and what an app that was offline
/// can rely on when it syncs.
/// </summary>
public sealed class TaskTests : IAsyncLifetime
{
    private const string Tasks = "/api/work/tasks";
    private const string NeedsMember = "This action requires the Member role on the project.";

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Someone_who_may_not_see_a_task_gets_not_found_everywhere(bool inProject)
    {
        var task = await Add(new { title = "Secret", projectPublicId = inProject ? await Project() : null });

        var answers = new[]
        {
            await _other.Get(task),
            await _other.Put(task, new { title = "Mine now" }),
            await _other.Patch($"{task}/move", new { status = "Done", newIndex = 0 }),
            await _other.Patch($"{task}/status", new { status = "Done" }),
            await _other.Patch($"{task}/assignee", new { assigneePublicId = _other.PublicId }),
            await _other.Delete(task),
        };

        // The same words as for a task that does not exist, so nothing leaks.
        answers.Should().OnlyContain(a =>
            a.Status == HttpStatusCode.NotFound && a.Message == "Work item not found");

        var list = (await _other.Get(Tasks)).Data;
        list.GetProperty("totalCount").GetInt32().Should().Be(0, "the total must not count what it cannot show");
        Titles(list.GetProperty("items")).Should().BeEmpty();
        (await Column(_other, "Todo")).Should().BeEmpty();
        (await _other.Download($"{Tasks}/export")).Should().NotContain("Secret");

        Text((await _owner.Get(task)).Data, "title").Should().Be("Secret");
    }

    [Fact]
    public async Task A_viewer_can_read_a_task_but_not_change_or_add_one()
    {
        var project = await Project(otherRole: "Viewer");
        var task = await Add(new { title = "Shared", projectPublicId = project });

        (await _other.Get(task)).Status.Should().Be(HttpStatusCode.OK);
        (await List(_other)).Should().Equal("Shared");
        (await Column(_other, "Todo")).Should().Equal("Shared");

        var answers = new[]
        {
            await _other.Post(Tasks, new { title = "New", projectPublicId = project }),
            await _other.Put(task, new { title = "Mine now" }),
            await _other.Patch($"{task}/move", new { status = "Done", newIndex = 0 }),
            await _other.Patch($"{task}/status", new { status = "Done" }),
            await _other.Patch($"{task}/assignee", new { assigneePublicId = _other.PublicId }),
            await _other.Delete(task),
        };

        answers.Should().OnlyContain(a =>
            a.Status == HttpStatusCode.Unauthorized && a.Message == NeedsMember);
    }

    [Fact]
    public async Task A_member_can_work_on_someone_elses_task()
    {
        var project = await Project(otherRole: "Member");
        var task = await Add(new { title = "Shared", projectPublicId = project });

        var edited = await _other.Put(task, new { title = "Edited by a teammate" });
        Text(edited.Data, "title").Should().Be("Edited by a teammate");
        Text(edited.Data, "projectPublicId").Should().Be(project);
        Text(edited.Data, "createdByDisplayName").Should().Be("olive");

        (await _other.Delete(task)).Status.Should().Be(HttpStatusCode.OK);
        (await _owner.Get(task)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_shared_task_shows_only_your_own_hours()
    {
        var task = await Add(new { title = "Shared", projectPublicId = await Project(otherRole: "Member") });
        await LogTime(_owner, task, "Mine", 1.5m);
        await LogTime(_owner, task, "Mine too", 2m);
        await LogTime(_other, task, "Theirs", 4m);

        var detail = (await _owner.Get(task)).Data;

        detail.GetProperty("totalHoursLogged").GetDecimal().Should().Be(3.5m);
        detail.GetProperty("timeLogs").EnumerateArray().Select(l => Text(l, "taskDescription"))
            .Should().BeEquivalentTo("Mine", "Mine too");
    }

    // ── what is stored and returned ──────────────────────────────────

    [Fact]
    public async Task A_new_task_comes_back_with_everything_it_was_given()
    {
        var project = await Project(name: "Garden");
        var red = await Label("red");
        var blue = await Label("blue");

        var created = (await _owner.Post(Tasks, new
        {
            title = "  Dig  ",
            summary = "Short",
            description = "Long",
            status = "InProgress",
            priority = "High",
            startDate = "2026-01-02",
            dueDate = "2026-01-04",
            projectPublicId = project,
            assigneePublicId = _owner.PublicId,
            labelIds = new[] { red, blue, red },
        })).Data;

        Text(created, "title").Should().Be("Dig");
        Text(created, "summary").Should().Be("Short");
        Text(created, "description").Should().Be("Long");
        Text(created, "status").Should().Be("InProgress");
        Text(created, "priority").Should().Be("High");
        Text(created, "startDate").Should().Be("2026-01-02");
        Text(created, "dueDate").Should().Be("2026-01-04");
        Text(created, "projectPublicId").Should().Be(project);
        Text(created, "projectName").Should().Be("Garden");
        Text(created, "projectColorHex").Should().Be("#00AAFF");
        Text(created, "assigneePublicId").Should().Be(_owner.PublicId);
        Text(created, "assigneeDisplayName").Should().Be("olive");
        Text(created, "createdByPublicId").Should().Be(_owner.PublicId);
        Text(created, "completedAt").Should().BeNull();
        LabelNames(created).Should().Equal("blue", "red");
    }

    [Fact]
    public async Task Editing_replaces_the_labels_with_the_ones_sent()
    {
        var red = await Label("red");
        var blue = await Label("blue");
        var task = await Add(new { title = "A", labelIds = new[] { red } });

        LabelNames((await _owner.Put(task, new { title = "A", labelIds = new[] { blue } })).Data)
            .Should().Equal("blue");
        LabelNames((await _owner.Put(task, new { title = "A" })).Data).Should().BeEmpty();

        var unknown = await _owner.Put(task, new { title = "B", labelIds = new[] { blue, 998, 999 } });
        unknown.Status.Should().Be(HttpStatusCode.NotFound);
        unknown.Message.Should().Be("Unknown label id(s): 998, 999");
        Text((await _owner.Get(task)).Data, "title").Should().Be("A", "a refused edit changes nothing");
    }

    [Theory]
    [InlineData("title", "")]
    [InlineData("summary", "long")]
    [InlineData("dueDate", "2026-01-01")]
    [InlineData("publicId", "00000000-0000-0000-0000-000000000000")]
    public async Task A_bad_value_is_refused_and_named_on_create_and_edit(string field, string value)
    {
        var task = await Add(new { title = "Fine" });
        var body = new Dictionary<string, object?>
        {
            ["title"] = "Fine",
            ["startDate"] = "2026-01-02",
            [field] = value == "long" ? new string('x', 281) : value,
        };

        foreach (var answer in new[] { await _owner.Post(Tasks, body), await _owner.Put(task, body) })
        {
            answer.Status.Should().Be(HttpStatusCode.BadRequest);
            answer.BadFields.Should().ContainSingle().Which.Should().BeEquivalentTo(field);
        }
    }

    // ── the project a task belongs to ────────────────────────────────

    [Fact]
    public async Task A_write_that_says_nothing_about_the_project_leaves_it_alone()
    {
        var project = await Project();
        var task = await Add(new { title = "A", projectPublicId = project });

        // Silence used to unlink the task, which made it vanish from its board.
        Text((await _owner.Put(task, new { title = "B" })).Data, "projectPublicId").Should().Be(project);
        Text((await Move(task, "InProgress")).Data, "projectPublicId").Should().Be(project);

        var standalone = await Add(new { title = "Alone" });
        Text((await Move(standalone, "Done")).Data, "projectPublicId").Should().BeNull();
    }

    [Fact]
    public async Task A_task_can_be_attached_moved_to_another_project_and_detached()
    {
        var from = await Project(name: "From");
        var to = await Project(name: "To");
        var task = await Add(new { title = "A" });

        Text((await _owner.Put(task, new { title = "A", projectPublicId = from })).Data, "projectName")
            .Should().Be("From");
        Text((await _owner.Patch($"{task}/move", new { status = "Todo", newIndex = 0, projectPublicId = to })).Data,
            "projectName").Should().Be("To");
        Text((await _owner.Patch($"{task}/move", new { status = "Todo", newIndex = 0, clearProject = true })).Data,
            "projectPublicId").Should().BeNull();

        await _owner.Put(task, new { title = "A", projectPublicId = from });
        Text((await _owner.Put(task, new { title = "A", clearProject = true })).Data, "projectPublicId")
            .Should().BeNull();
    }

    [Fact]
    public async Task Only_the_creator_can_detach_a_task()
    {
        var task = await Add(new { title = "Shared", projectPublicId = await Project(otherRole: "Member") });

        // Standalone means private to its creator, so this would hide it from the rest.
        foreach (var refused in new[]
        {
            await _other.Put(task, new { title = "Shared", clearProject = true }),
            await _other.Patch($"{task}/move", new { status = "Todo", newIndex = 0, clearProject = true }),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.Unauthorized);
            refused.Message.Should().Be("Only the creator can detach this task from its project.");
        }
    }

    [Fact]
    public async Task A_task_cannot_be_put_in_a_project_you_may_not_write_to()
    {
        var hidden = await Project();
        var readOnly = await Project(otherRole: "Viewer");
        var task = await Add(new { title = "Ben's" }, _other);

        foreach (var (project, status, message) in new[]
        {
            (hidden, HttpStatusCode.NotFound, "Project not found"),
            (readOnly, HttpStatusCode.Unauthorized, NeedsMember),
        })
        {
            foreach (var refused in new[]
            {
                await _other.Post(Tasks, new { title = "New", projectPublicId = project }),
                await _other.Put(task, new { title = "Ben's", projectPublicId = project }),
                await _other.Patch($"{task}/move", new { status = "Todo", newIndex = 0, projectPublicId = project }),
            })
            {
                refused.Status.Should().Be(status);
                refused.Message.Should().Be(message);
            }
        }
    }

    // ── assignment ───────────────────────────────────────────────────

    [Fact]
    public async Task A_task_can_be_assigned_and_unassigned()
    {
        var task = await Add(new { title = "Shared", projectPublicId = await Project(otherRole: "Viewer") });

        var assigned = await _owner.Patch($"{task}/assignee", new { assigneePublicId = _other.PublicId });
        Text(assigned.Data, "assigneeDisplayName").Should().Be("ben");

        var cleared = await _owner.Patch($"{task}/assignee", new { assigneePublicId = (string?)null });
        Text(cleared.Data, "assigneePublicId").Should().BeNull();
        Text(cleared.Data, "assigneeDisplayName").Should().BeNull();
    }

    [Fact]
    public async Task Someone_outside_the_project_or_unknown_cannot_be_assigned()
    {
        var project = await Project();
        var task = await Add(new { title = "A", projectPublicId = project });

        foreach (var refused in new[]
        {
            await _owner.Patch($"{task}/assignee", new { assigneePublicId = _other.PublicId }),
            await _owner.Put(task, new { title = "A", assigneePublicId = _other.PublicId }),
            await _owner.Post(Tasks, new { title = "B", projectPublicId = project, assigneePublicId = _other.PublicId }),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.BadRequest);
            refused.Message.Should().Be("That person is not a member of this project.");
        }

        var unknown = await _owner.Patch($"{task}/assignee", new { assigneePublicId = Guid.NewGuid() });
        unknown.Status.Should().Be(HttpStatusCode.NotFound);
        unknown.Message.Should().Be("Assignee not found");
    }

    // ── status and completion time ───────────────────────────────────

    /// <summary>
    /// The menu, a drag and the edit form must agree. If one of them did not stamp
    /// the time, the task would look finished and be missing from the report.
    /// </summary>
    [Theory]
    [InlineData("status")]
    [InlineData("move")]
    [InlineData("edit")]
    public async Task Done_stamps_the_completion_time_and_leaving_Done_clears_it(string route)
    {
        var task = await Add(new { title = "A" });

        (await SetStatus(route, task, "Done")).Status.Should().Be(HttpStatusCode.OK);
        var completedAt = await CompletedAt(task);
        completedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));

        await SetStatus(route, task, "Done");
        (await CompletedAt(task)).Should().Be(completedAt, "saving again must not walk the date forward");

        await SetStatus(route, task, "InProgress");
        (await CompletedAt(task)).Should().BeNull();
        Text((await _owner.Get(task)).Data, "status").Should().Be("InProgress");
    }

    [Theory]
    [InlineData("status")]
    [InlineData("move")]
    [InlineData("edit")]
    [InlineData("create")]
    public async Task A_task_finished_offline_reports_when_it_was_finished(string route)
    {
        var finishedAt = DateTime.UtcNow.AddDays(-2);
        string task;

        if (route == "create")
        {
            task = await Add(new { title = "A", status = "Done", completedAt = finishedAt });
        }
        else
        {
            task = await Add(new { title = "A" });
            await SetStatus(route, task, "Done", finishedAt);
        }

        (await CompletedAt(task)).Should().BeCloseTo(finishedAt, TimeSpan.FromSeconds(1));
    }

    // ── the board ────────────────────────────────────────────────────

    [Fact]
    public async Task The_board_has_a_column_for_every_status_but_Cancelled()
    {
        await Add(new { title = "Dropped", status = "Cancelled" });
        await Add(new { title = "Doing", status = "InProgress", projectPublicId = await Project(name: "Garden") });

        var columns = (await _owner.Get($"{Tasks}/board")).Data.GetProperty("columns").EnumerateArray().ToList();

        columns.Select(c => $"{Text(c, "status")}|{Text(c, "displayName")}|{c.GetProperty("count").GetInt32()}")
            .Should().Equal("Backlog|Backlog|0", "Todo|Todo|0", "InProgress|In Progress|1",
                "Blocked|Blocked|0", "Done|Done|0");

        Text(columns[2].GetProperty("items")[0], "projectName").Should().Be("Garden");
    }

    [Fact]
    public async Task The_board_can_be_narrowed_to_a_project_or_a_person()
    {
        var project = await Project(otherRole: "Member");
        await Add(new { title = "Alone" });
        await Add(new { title = "Nobody's", projectPublicId = project });
        await Add(new { title = "Ben's", projectPublicId = project, assigneePublicId = _other.PublicId });

        (await Column(_owner, "Todo")).Should().BeEquivalentTo("Alone", "Nobody's", "Ben's");
        (await Column(_owner, "Todo", $"?projectId={project}")).Should().Equal("Nobody's", "Ben's");
        (await Column(_owner, "Todo", $"?assignee={_other.PublicId}")).Should().Equal("Ben's");
        (await Column(_other, "Todo", "?assignee=me")).Should().Equal("Ben's");
        (await Column(_owner, "Todo", "?assignee=unassigned")).Should().BeEquivalentTo("Alone", "Nobody's");

        (await _owner.Get($"{Tasks}/board?projectId={Guid.NewGuid()}")).Message.Should().Be("Project not found");
    }

    [Fact]
    public async Task A_dragged_card_lands_where_it_was_dropped_and_the_column_renumbers()
    {
        await Add(new { title = "a" });
        await Add(new { title = "b" });
        var c = await Add(new { title = "c" });

        (await Move(c, "Todo", 0)).Data.GetProperty("boardOrder").GetInt32().Should().Be(0);
        (await Column(_owner, "Todo")).Should().Equal("c", "a", "b");

        await Move(c, "Todo", 99);
        (await Column(_owner, "Todo")).Should().Equal("a", "b", "c");
    }

    [Fact]
    public async Task A_new_status_puts_the_card_last_in_its_column()
    {
        await Add(new { title = "first", status = "Blocked" });
        var task = await Add(new { title = "second" });

        await _owner.Patch($"{task}/status", new { status = "Blocked" });

        (await Column(_owner, "Blocked")).Should().Equal("first", "second");
    }

    [Fact]
    public async Task Your_board_order_never_touches_anyone_elses()
    {
        // Tasks without a project all share "no project", so an unscoped renumber
        // would reach across people.
        var theirs = new List<string>();
        foreach (var title in new[] { "x", "y", "z" })
            theirs.Add(await Add(new { title }, _other));

        var first = await Add(new { title = "a" });
        (await _owner.Get(first)).Data.GetProperty("boardOrder").GetInt32()
            .Should().Be(0, "an empty column starts at 0 whatever others have");

        var second = await Add(new { title = "b" });
        await Move(second, "Todo", 0);

        foreach (var (task, order) in theirs.Select((t, i) => (t, i)))
            (await _other.Get(task)).Data.GetProperty("boardOrder").GetInt32().Should().Be(order);
    }

    // ── the list and its export ──────────────────────────────────────

    [Fact]
    public async Task The_list_can_be_filtered_searched_sorted_and_paged()
    {
        var project = await Project(otherRole: "Member");
        var red = await Label("red");
        await Add(new { title = "Dig", summary = "the POND", priority = "Low", startDate = "2026-01-02", dueDate = "2026-01-04", projectPublicId = project, assigneePublicId = _other.PublicId });
        await Add(new { title = "Paint", priority = "High", status = "Done", dueDate = "2026-02-10", labelIds = new[] { red } });
        await Add(new { title = "Call", priority = "Normal", startDate = "2026-03-01" });

        (await List(_owner)).Should().Equal("Call", "Paint", "Dig");
        (await List(_owner, $"?projectPublicId={project}")).Should().Equal("Dig");
        (await List(_owner, "?status=Done")).Should().Equal("Paint");
        (await List(_owner, "?priority=High")).Should().Equal("Paint");
        (await List(_owner, $"?labelId={red}")).Should().Equal("Paint");
        (await List(_owner, $"?assignee={_other.PublicId}")).Should().Equal("Dig");
        (await List(_other, "?assignee=ME")).Should().Equal("Dig");
        (await List(_owner, "?assignee=unassigned")).Should().Equal("Call", "Paint");
        (await List(_owner, "?from=2026-02-01")).Should().Equal("Call", "Paint");
        (await List(_owner, "?to=2026-02-10")).Should().Equal("Paint", "Dig");
        (await List(_owner, "?search=pond")).Should().Equal("Dig");
        (await List(_owner, "?sortBy=title&sortDir=asc")).Should().Equal("Call", "Dig", "Paint");
        (await List(_owner, "?sortBy=title")).Should().Equal("Paint", "Dig", "Call");
        (await List(_owner, "?sortBy=priority&sortDir=asc")).Should().Equal("Dig", "Call", "Paint");
        (await List(_owner, "?status=Done&sortBy=dueDate&sortDir=asc")).Should().Equal("Paint");

        var page = (await _owner.Get($"{Tasks}?page=2&pageSize=2")).Data;
        Titles(page.GetProperty("items")).Should().Equal("Dig");
        page.GetProperty("totalCount").GetInt32().Should().Be(3);
        page.GetProperty("totalPages").GetInt32().Should().Be(2);

        var outOfRange = (await _owner.Get($"{Tasks}?page=0&pageSize=999")).Data;
        outOfRange.GetProperty("page").GetInt32().Should().Be(1);
        outOfRange.GetProperty("pageSize").GetInt32().Should().Be(25);
    }

    [Fact]
    public async Task A_filter_that_names_nobody_or_nothing_says_so()
    {
        var nonsense = await _owner.Get($"{Tasks}?assignee=someone");
        nonsense.Status.Should().Be(HttpStatusCode.BadRequest);
        nonsense.Message.Should().Be("Assignee must be \"me\", \"unassigned\", or a user id.");

        (await _owner.Get($"{Tasks}?assignee={Guid.NewGuid()}")).Message.Should().Be("Assignee not found");

        var hidden = await Project();
        (await _other.Get($"{Tasks}?projectPublicId={hidden}")).Message.Should().Be("Project not found");
    }

    [Fact]
    public async Task The_export_holds_the_whole_filtered_set_and_quotes_it()
    {
        await Add(new { title = "Say \"hi\", twice", dueDate = "2026-01-04", projectPublicId = await Project(name: "Garden"), assigneePublicId = _owner.PublicId, labelIds = new[] { await Label("red") } });
        await Add(new { title = "Done", status = "Done" });

        var csv = await _owner.Download($"{Tasks}/export?status=Todo&page=5&pageSize=1");

        csv.ReplaceLineEndings("\n").Should().Be(
            "Title,Status,Priority,Project,Assignee,StartDate,DueDate,Labels\n"
            + "\"Say \"\"hi\"\", twice\",\"Todo\",\"Normal\",\"Garden\",\"olive\",\"\",\"2026-01-04\",\"red\"\n");
    }

    // ── an app that was offline ──────────────────────────────────────

    [Fact]
    public async Task Sending_the_same_new_task_twice_stores_it_once()
    {
        var publicId = Guid.NewGuid().ToString();

        var first = await _owner.Post(Tasks, new { publicId, title = "Queued" });
        var second = await _owner.Post(Tasks, new { publicId, title = "Edited in the queue" });

        Text(first.Data, "publicId").Should().Be(publicId, "the app already refers to the task by this id");
        second.Status.Should().Be(HttpStatusCode.OK);
        Text(second.Data, "title").Should().Be("Queued");
        (await List(_owner)).Should().Equal("Queued");
    }

    [Fact]
    public async Task An_id_someone_else_uses_is_refused_without_showing_their_task()
    {
        var publicId = Guid.NewGuid().ToString();
        await Add(new { publicId, title = "Olive's" });

        var refused = await _other.Post(Tasks, new { publicId, title = "Ben's" });

        refused.Status.Should().Be(HttpStatusCode.Conflict);
        refused.Message.Should().Be("That identifier is already in use.");
        (await List(_owner)).Should().Equal("Olive's");
    }

    [Fact]
    public async Task An_edit_of_an_outdated_copy_is_refused_with_the_current_task()
    {
        var task = await Add(new { title = "On the server" });
        var stale = DateTime.UtcNow.AddHours(-2);

        // Never edited, so its creation time has to stand in for the last change.
        var refused = await _owner.Put(task, new { title = "Offline", expectedUpdatedAt = stale });
        refused.Status.Should().Be(HttpStatusCode.Conflict);
        Text(refused.Data, "title").Should().Be("On the server");
        Text((await _owner.Get(task)).Data, "title").Should().Be("On the server");

        var createdAt = Text((await _owner.Get(task)).Data, "createdAt");
        var accepted = await _owner.Put(task, new { title = "Up to date", expectedUpdatedAt = createdAt });
        Text(accepted.Data, "title").Should().Be("Up to date");

        var again = Text(accepted.Data, "updatedAt");
        again.Should().NotBeNull("the next edit has to send it");
        (await _owner.Put(task, new { title = "Again", expectedUpdatedAt = again })).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_task_that_is_gone_is_not_found_rather_than_outdated()
    {
        var task = await Add(new { title = "Gone" });
        await _owner.Delete(task);

        // A 404 tells the app to drop the queued change instead of retrying it.
        (await _owner.Delete(task)).Status.Should().Be(HttpStatusCode.NotFound);
        (await _owner.Put(task, new { title = "x", expectedUpdatedAt = DateTime.UtcNow.AddDays(-1) }))
            .Status.Should().Be(HttpStatusCode.NotFound);
    }

    // --- helpers ---

    private async Task<string> Project(string name = "Project", string? otherRole = null)
    {
        var created = await _owner.Post("/api/work/projects", new { name, colorHex = "#00AAFF" });
        var publicId = Text(created.Data, "publicId")!;

        if (otherRole is not null)
            await _owner.Post($"/api/work/projects/{publicId}/members",
                new { userPublicId = _other.PublicId, role = otherRole });

        return publicId;
    }

    private async Task<int> Label(string name) =>
        (await _owner.Post("/api/work/labels", new { name, colorHex = "#123456" })).Data.GetProperty("id").GetInt32();

    /// <summary>Adds a task and returns its address.</summary>
    private async Task<string> Add(object body, WorkPerson? person = null)
    {
        var created = await (person ?? _owner).Post(Tasks, body);
        return $"{Tasks}/{Text(created.Data, "publicId")}";
    }

    private Task<Answer> Move(string task, string status, int newIndex = 0) =>
        _owner.Patch($"{task}/move", new { status, newIndex });

    private Task<Answer> SetStatus(string route, string task, string status, DateTime? completedAt = null) =>
        route switch
        {
            "status" => _owner.Patch($"{task}/status", new { status, completedAt }),
            "move" => _owner.Patch($"{task}/move", new { status, newIndex = 0, completedAt }),
            _ => _owner.Put(task, new { title = "A", status, completedAt }),
        };

    private static Task<Answer> LogTime(WorkPerson person, string task, string taskDescription, decimal duration) =>
        person.Post("/api/work/logs", new
        {
            taskDescription, duration, loggedAt = DateTime.UtcNow.AddHours(-1), workItemId = task[(Tasks.Length + 1)..],
        });

    private async Task<DateTime?> CompletedAt(string task)
    {
        var value = (await _owner.Get(task)).Data.GetProperty("completedAt");
        return value.ValueKind == JsonValueKind.Null ? null : value.GetDateTime().ToUniversalTime();
    }

    private static async Task<List<string?>> List(WorkPerson person, string query = "") =>
        Titles((await person.Get(Tasks + query)).Data.GetProperty("items"));

    private static async Task<List<string?>> Column(WorkPerson person, string status, string query = "") =>
        Titles((await person.Get($"{Tasks}/board{query}")).Data.GetProperty("columns").EnumerateArray()
            .Single(c => Text(c, "status") == status).GetProperty("items"));

    private static List<string?> Titles(JsonElement items) =>
        items.EnumerateArray().Select(i => Text(i, "title")).ToList();

    private static List<string?> LabelNames(JsonElement task) =>
        task.GetProperty("labels").EnumerateArray().Select(l => Text(l, "name")).ToList();

    private static string? Text(JsonElement item, string property) => item.GetProperty(property).GetString();
}
