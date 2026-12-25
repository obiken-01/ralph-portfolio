using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Ralphy.Tests.Contract;

/// <summary>
/// Records what the outside world sees of the API: every address, who may call it,
/// and the shape of every answer. The portfolio, the tools app, its offline outbox
/// and personal access tokens all depend on these, and none of them can be
/// recompiled when the code behind an endpoint moves.
///
/// Nothing here names a controller or a service, so the code can be rearranged
/// freely as long as these files do not change.
/// </summary>
public class ApiContractTests
{
    [Fact]
    public void Routes_and_their_rules_are_unchanged()
    {
        using var api = new ApiHost();

        var lines = Endpoints(api).Select(e =>
        {
            var policies = e.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(a => a.Policy ?? "(any token)").Distinct().ToList();
            var limit = e.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

            return $"{Name(e)}  access: {(policies.Count == 0 ? "public" : string.Join(" + ", policies))}"
                + (limit is null ? "" : $"  rate limit: {limit}");
        });

        Snapshot.Match("routes", string.Join("\n", lines));
    }

    [Fact]
    public async Task Each_kind_of_caller_is_let_in_or_refused_as_before()
    {
        using var api = new ApiHost();
        using var client = api.CreateClient();
        var callers = await Callers.CreateAsync(client);

        var lines = new List<string>();

        foreach (var endpoint in Endpoints(api)
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is not null))
        {
            // Ids that match nothing: past the login rules, there is nothing to change.
            var url = Regex.Replace(endpoint.RoutePattern.RawText!, @"\{(\w+)(:\w+)?\}", m =>
                m.Value.Contains(":guid") || m.Value.Contains("ublicId")
                    ? Guid.Empty.ToString()
                    : "999999");

            var results = new List<string>();
            foreach (var (who, token) in callers.All)
            {
                var status = await StatusAsync(client, Method(endpoint), url, token);
                results.Add($"{who}: " + status switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"{(int)status}",
                    _ => "in",
                });
            }

            lines.Add($"{Name(endpoint)}  {string.Join(", ", results)}");
        }

        Snapshot.Match("access", string.Join("\n", lines));
    }

    [Fact]
    public async Task Every_endpoint_answers_with_the_same_shape()
    {
        using var api = new ApiHost();
        using var client = api.CreateClient();
        var log = new StringBuilder();

        await new ApiWalkthrough(client, log).RunAsync();

        Endpoints(api).Select(Name)
            .Where(n => !n.Contains("api/timekeeping/")) // the same actions under their old address
            .Except(api.Reached)
            .Should().BeEmpty("the walkthrough should call every endpoint, new ones included");

        Snapshot.Match("responses", log.ToString());
    }

    private static List<RouteEndpoint> Endpoints(ApiHost api) =>
        api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .OrderBy(e => e.RoutePattern.RawText, StringComparer.Ordinal)
            .ThenBy(Method, StringComparer.Ordinal)
            .ToList();

    private static string Method(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods.Single();

    private static string Name(RouteEndpoint endpoint) =>
        $"{Method(endpoint)} {endpoint.RoutePattern.RawText}";

    private static async Task<HttpStatusCode> StatusAsync(
        HttpClient client, string method, string url, string? token)
    {
        // Upload addresses turn JSON away before looking at who is asking.
        var asForm = false;

        while (true)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (method != "GET")
                request.Content = asForm
                    ? new MultipartFormDataContent { { new StringContent(""), "caption" } }
                    : JsonContent.Create(new { });

            using var response = await client.SendAsync(request);

            if (response.StatusCode == HttpStatusCode.UnsupportedMediaType && !asForm)
                asForm = true;
            else if (response.StatusCode == HttpStatusCode.TooManyRequests)
                await Task.Delay(500); // The Work limiter refills 20 a second.
            else
                return response.StatusCode;
        }
    }

    private sealed record Callers(IReadOnlyList<(string Who, string? Token)> All)
    {
        public static async Task<Callers> CreateAsync(HttpClient client)
        {
            var walkthrough = new ApiWalkthrough(client, new StringBuilder());
            await walkthrough.SignInAsync();

            return new Callers(
            [
                ("nobody", null),
                ("admin", walkthrough.Admin),
                ("work user", walkthrough.Worker),
                ("organizer", walkthrough.Organizer),
                ("read token", await walkthrough.CreateTokenAsync("tasks:read")),
                ("write token", await walkthrough.CreateTokenAsync("tasks:read", "tasks:write")),
            ]);
        }
    }
}
