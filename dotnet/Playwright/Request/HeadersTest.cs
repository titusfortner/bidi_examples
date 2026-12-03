using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class HeadersTest : BrowserTest
{
    private const string CallHeaders = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())";

    [TestMethod]
    public async Task AddHeader()
    {
        static Task AddToken(IRoute route) =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["authorization"] = "Bearer token-123" } });

        await Page.RouteAsync("https://httpbin.org/headers", AddToken);

        await Page.GotoAsync("https://httpbin.org/html");
        var headers = (await Page.EvaluateAsync<JsonElement>(CallHeaders)).GetProperty("headers");

        Assert.AreEqual("Bearer token-123", headers.GetProperty("Authorization").GetString());
    }

    [TestMethod]
    public async Task RemoveHeader()
    {
        static Task RemoveVersion(IRoute route)
        {
            var headers = new Dictionary<string, string>(route.Request.Headers);
            headers.Remove("x-app-version");
            return route.ContinueAsync(new() { Headers = headers });
        }

        await Page.RouteAsync("https://httpbin.org/headers", RemoveVersion);

        await Page.GotoAsync("https://httpbin.org/html");
        var headers = (await Page.EvaluateAsync<JsonElement>(CallHeaders)).GetProperty("headers");

        Assert.IsFalse(headers.TryGetProperty("X-App-Version", out _));
    }

    [TestMethod]
    public async Task ReplaceHeader()
    {
        static Task ReplaceVersion(IRoute route) =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-app-version"] = "2.0" } });

        await Page.RouteAsync("https://httpbin.org/headers", ReplaceVersion);

        await Page.GotoAsync("https://httpbin.org/html");
        var headers = (await Page.EvaluateAsync<JsonElement>(CallHeaders)).GetProperty("headers");

        Assert.AreEqual("2.0", headers.GetProperty("X-App-Version").GetString());
    }
}
