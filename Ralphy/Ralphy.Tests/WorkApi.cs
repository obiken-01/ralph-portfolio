using Ralphy.Infrastructure.Data;
using Ralphy.Tests.Contract;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Ralphy.Tests;

/// <summary>A signed-in Work user. Every call goes through the real API.</summary>
public sealed record WorkPerson(HttpClient Client, string PublicId, string Token)
{
    public Task<Answer> Get(string url) => Send("GET", url);
    public Task<Answer> Post(string url, object body) => Send("POST", url, body);
    public Task<Answer> Put(string url, object body) => Send("PUT", url, body);
    public Task<Answer> Patch(string url, object body) => Send("PATCH", url, body);
    public Task<Answer> Delete(string url) => Send("DELETE", url);

    public async Task<Answer> Send(string method, string url, object? body = null)
    {
        using var response = await SendRaw(method, url, body);
        var text = await response.Content.ReadAsStringAsync();

        // Refused before it reaches a controller, a request gets a status and no body.
        return new Answer(response.StatusCode, text == "" ? default : JsonSerializer.Deserialize<JsonElement>(text));
    }

    /// <summary>For the answers that are a file rather than JSON.</summary>
    public async Task<string> Download(string url)
    {
        using var response = await SendRaw("GET", url);
        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
    }

    private async Task<HttpResponseMessage> SendRaw(string method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        if (Token != "")
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return await Client.SendAsync(request);
    }
}

public sealed record Answer(HttpStatusCode Status, JsonElement Body)
{
    public JsonElement Data => Body.GetProperty("data");
    public string? Message => Body.GetProperty("message").GetString();

    public IEnumerable<string?> BadFields => Body.GetProperty("errors").EnumerateArray()
        .Select(e => e.GetProperty("field").GetString());
}

/// <summary>
/// The real API with as many Work users as a test needs, because the rules worth
/// testing are about what one person may see of another's.
/// </summary>
public sealed class WorkApi : IDisposable
{
    public const string Password = "Str0ng!pass";

    private readonly ApiHost _host = new();
    private readonly HttpClient _client;
    private WorkPerson? _admin;

    public WorkApi() => _client = _host.CreateClient();

    /// <summary>The owner of the portfolio, who manages the Work accounts but isn't one.</summary>
    public async Task<WorkPerson> Admin()
    {
        if (_admin is null)
        {
            var walkthrough = new ApiWalkthrough(_client, new StringBuilder());
            await walkthrough.SignInAsync();
            _admin = new WorkPerson(_client, "", walkthrough.Admin);
        }

        return _admin;
    }

    /// <summary>Someone who isn't signed in, or whose credential is the thing being tested.</summary>
    public WorkPerson Holding(string token = "") => new(_client, "", token);

    public async Task<WorkPerson> AddPerson(string username)
    {
        var email = $"{username}@example.com";
        var user = await (await Admin())
            .Post("/api/work/admin/users", new { username, email, password = Password });
        var login = await Holding().Post("/api/work/auth/login", new { email, password = Password });

        return new WorkPerson(
            _client,
            user.Data.GetProperty("publicId").GetString()!,
            login.Data.GetProperty("accessToken").GetString()!);
    }

    /// <summary>For what no endpoint can create.</summary>
    public async Task Seed(Func<AppDbContext, Task> seed)
    {
        using var scope = _host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await seed(db);
        await db.SaveChangesAsync();
    }

    public void Dispose()
    {
        _client.Dispose();
        _host.Dispose();
    }
}
