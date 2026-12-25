using FluentAssertions;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Exceptions;
using Ralphy.Tests.Contract;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Labels through the real API, so the tests hold wherever the code behind it lives.
/// </summary>
public sealed class LabelTests : IAsyncLifetime
{
    private readonly ApiHost _api = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _api.CreateClient();
        var walkthrough = new ApiWalkthrough(_client, new StringBuilder());
        await walkthrough.SignInAsync();
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", walkthrough.Worker);
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _api.Dispose();
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData("", "#FF0000", "Name")]
    [InlineData("   ", "#FF0000", "Name")]
    [InlineData("urgent", "red", "ColorHex")]
    [InlineData("urgent", "#FFF", "ColorHex")]
    public async Task Creating_a_label_with_a_bad_value_is_refused_and_names_the_field(
        string name, string colorHex, string field)
    {
        var (status, body) = await Send("POST", "/api/work/labels", new { name, colorHex });

        status.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("errors").EnumerateArray()
            .Select(e => e.GetProperty("field").GetString())
            .Should().Equal(field);
        (await Labels()).Should().BeEmpty();
    }

    [Fact]
    public async Task Updating_a_label_with_a_bad_value_leaves_it_alone()
    {
        var id = await Create("urgent");

        var (status, _) = await Send("PUT", $"/api/work/labels/{id}", new { name = "", colorHex = "red" });

        status.Should().Be(HttpStatusCode.BadRequest);
        (await Labels()).Should().Equal("urgent #FF0000");
    }

    [Fact]
    public async Task Names_are_stored_trimmed_and_lowercase_and_listed_in_order()
    {
        await Create("  Urgent ");
        await Create("Bug");

        (await Labels()).Should().Equal("bug #FF0000", "urgent #FF0000");
    }

    [Fact]
    public async Task A_label_cannot_be_renamed_to_a_name_another_label_has()
    {
        await Create("bug");
        var id = await Create("urgent");

        var (status, body) = await Send("PUT", $"/api/work/labels/{id}",
            new { name = "BUG", colorHex = "#00FF00" });

        status.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("message").GetString().Should().Be("A label named \"bug\" already exists.");
        (await Labels()).Should().Equal("bug #FF0000", "urgent #FF0000");
    }

    [Fact]
    public async Task A_label_can_change_colour_and_keep_its_name()
    {
        var id = await Create("urgent");

        await Send("PUT", $"/api/work/labels/{id}", new { name = "Urgent", colorHex = "#00FF00" });

        (await Labels()).Should().Equal("urgent #00FF00");
    }

    [Fact]
    public async Task Deleting_a_label_keeps_the_tasks_that_carried_it()
    {
        var id = await Create("urgent");
        var (_, task) = await Send("POST", "/api/work/tasks", new { title = "A task", labelIds = new[] { id } });
        var url = $"/api/work/tasks/{task.GetProperty("data").GetProperty("publicId").GetString()}";

        await Send("DELETE", $"/api/work/labels/{id}");

        var (status, after) = await Send("GET", url);
        status.Should().Be(HttpStatusCode.OK);
        after.GetProperty("data").GetProperty("labels").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Two_people_saving_the_same_name_at_once_is_a_conflict_not_a_crash()
    {
        // The losing request passes the name check and is stopped by the database.
        using var db = new TestDb();
        db.Context.Labels.AddRange(new Label { Name = "urgent" }, new Label { Name = "urgent" });

        var save = () => db.Context.SaveChangesAsync();

        await save.Should().ThrowAsync<DuplicateKeyException>();
    }

    private async Task<int> Create(string name)
    {
        var (_, body) = await Send("POST", "/api/work/labels", new { name, colorHex = "#FF0000" });
        return body.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<List<string>> Labels()
    {
        var (_, body) = await Send("GET", "/api/work/labels");
        return body.GetProperty("data").EnumerateArray()
            .Select(l => $"{l.GetProperty("name").GetString()} {l.GetProperty("colorHex").GetString()}")
            .ToList();
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> Send(
        string method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }
}
